using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;

namespace Intercolonial.Core
{
    public enum LanEventKind { Up, Data, Down, Failed }

    public struct LanEvent
    {
        public LanEventKind Kind; public ulong Peer; public byte[] Data;
        /// <summary>Down: saiu de propósito, e não por queda.</summary>
        public bool Clean;
        public string Text;
    }

    /// <summary>
    /// Conexão direta por IP: rede local, Radmin VPN e parecidos. O anfitrião escuta numa porta e os outros ligam para ele.
    /// Tudo o que espera pela rede roda em outras linhas de execução; o jogo só lê <see cref="TryNext"/>.
    /// Um sinal de vida sai a cada 2 s mesmo com o jogo travado carregando uma colônia.
    /// </summary>
    public sealed class LanLink
    {
        public const int DefaultPort = 27373;
        const int Alive = 2000, Dead = 15000, ConnectWait = 6000, Retry = 3000, HelloWait = 5000;
        const int MaxPeers = 8, MaxWaiting = 4000;
        const int KeepAlive = 0, Bye = -1;
        static readonly byte[] Magic = { (byte)'I', (byte)'C', (byte)'O', (byte)'L' };

        readonly ulong id; readonly ConcurrentQueue<LanEvent> events = new ConcurrentQueue<LanEvent>();
        readonly Dictionary<ulong, Peer> peers = new Dictionary<ulong, Peer>(); // também serve de trava
        TcpListener listener; volatile bool closed; int greeting;

        sealed class Peer
        {
            public ulong Id; public TcpClient Tcp;
            public readonly BlockingCollection<byte[]> Out = new BlockingCollection<byte[]>();
            public Thread Writer; public volatile bool Ended;
        }

        LanLink(ulong id) { this.id = id; }

        /// <summary>Abre a sala. Lança SocketException se a porta estiver em uso.</summary>
        public static LanLink Host(ulong id, IPAddress at, int port = DefaultPort)
        {
            var link = new LanLink(id) { listener = new TcpListener(at, port) };
            link.listener.Server.ExclusiveAddressUse = true;
            for (int i = 0; ; i++)
                try { link.listener.Start(MaxPeers); break; }
                catch (SocketException) when (i < 5) { Thread.Sleep(100); } // a sala anterior ainda está fechando
            Run(link.AcceptAll);
            return link;
        }

        /// <param name="patience">Por quantos segundos insistir se ainda não há sala nesse endereço.</param>
        public static LanLink Join(ulong id, string host, int port = DefaultPort, int patience = 0)
        {
            var link = new LanLink(id);
            Run(() => link.StayConnected(host, port, patience));
            return link;
        }

        /// <summary>Uma ligação sem ninguém, enquanto não dá para abrir a sala.</summary>
        public static LanLink Idle(ulong id) => new LanLink(id);

        /// <summary>Lê "26.1.2.3" ou "26.1.2.3:27373".</summary>
        public static bool Parse(string text, out string host, out int port)
        {
            host = (text ?? "").Trim(); port = DefaultPort;
            int cut = host.LastIndexOf(':');
            if (cut >= 0)
            {
                if (!int.TryParse(host.Substring(cut + 1), out port) || port < 1 || port > 65535) return false;
                host = host.Substring(0, cut).Trim();
            }
            if (host.Length == 0 || host.Length > 253) return false;
            // Só números e pontos precisa ser um IP completo: "26.1" seria aceito pelo sistema como outro endereço.
            if (host.All(c => char.IsDigit(c) || c == '.')) return host.Split('.').Length == 4 && IPAddress.TryParse(host, out _);
            return host.All(c => char.IsLetterOrDigit(c) || c == '.' || c == '-' || c == '_');
        }

        public bool TryNext(out LanEvent e) => events.TryDequeue(out e);

        public void Send(ulong to, byte[] data)
        {
            Peer p; lock (peers) peers.TryGetValue(to, out p);
            if (p == null || data.Length == 0) return;
            if (p.Out.Count > MaxWaiting) { Drop(p); return; } // do outro lado ninguém lê há muito tempo
            Post(p, data);
        }

        /// <summary>De que IP essa pessoa se conectou, ou null.</summary>
        public string AddressOf(ulong who)
        {
            lock (peers) try { return peers.TryGetValue(who, out var p) ? (p.Tcp.Client.RemoteEndPoint as IPEndPoint)?.Address.ToString() : null; } catch (Exception e) when (Expected(e)) { return null; }
        }

        static void Post(Peer p, byte[] data) { try { p.Out.Add(data); } catch (InvalidOperationException) { } }

        /// <summary>Despede-se e fecha. Espera um pouco para a despedida sair.</summary>
        public void Close(int wait = 0)
        {
            if (closed) return;
            closed = true;
            try { listener?.Stop(); } catch (SocketException) { }
            List<Peer> all; lock (peers) { all = peers.Values.ToList(); peers.Clear(); }
            foreach (var p in all) try { p.Out.CompleteAdding(); } catch (ObjectDisposedException) { }
            foreach (var p in all) if (wait > 0) p.Writer?.Join(wait);
        }

        static void Run(System.Action a) => new Thread(() =>
        {
            try { a(); } catch (Exception e) { Journal.Add("Rede local, erro: " + e); } // sem isto, fecharia o jogo inteiro
        }) { IsBackground = true, Name = "Intercolonial" }.Start();

        static string Short(Exception e) => e.GetType().Name + ((e.InnerException ?? e) is SocketException s ? " " + s.SocketErrorCode : "");
        static bool Expected(Exception e) => e is IOException || e is SocketException || e is ObjectDisposedException || e is InvalidOperationException;

        // ---- anfitrião ----

        void AcceptAll()
        {
            while (!closed)
            {
                TcpClient tcp;
                try { tcp = listener.AcceptTcpClient(); }
                catch (Exception e) when (Expected(e)) { if (closed) return; Thread.Sleep(200); continue; }
                if (Interlocked.Increment(ref greeting) > MaxPeers) { Interlocked.Decrement(ref greeting); tcp.Close(); continue; }
                Run(() => Welcome(tcp));
            }
        }

        void Welcome(TcpClient tcp)
        {
            Peer p = null;
            try
            {
                Tune(tcp, HelloWait);
                var s = tcp.GetStream();
                bool ok = ReadHello(s, out ulong who);
                bool same = who == id;
                lock (peers) if (peers.Count >= MaxPeers && !peers.ContainsKey(who)) ok = false;
                WriteHello(s, id);
                if (!ok || same || who == 0) { tcp.Close(); return; }
                p = Open(who, tcp);
            }
            catch (Exception e) when (Expected(e)) { Journal.Add("Rede local: alguém tentou entrar e a conexão parou. " + Short(e)); tcp.Close(); }
            finally { Interlocked.Decrement(ref greeting); }
            if (p != null) Read(p);
        }

        // ---- convidado ----

        void StayConnected(string host, int port, int patience)
        {
            var since = System.Diagnostics.Stopwatch.StartNew(); bool met = false;
            while (!closed)
            {
                string why = Connect(host, port, out var p, out bool final);
                if (p != null) { met = true; bool bye = Read(p); if (bye) return; }
                else if (final || !met && since.Elapsed.TotalSeconds >= patience) { events.Enqueue(new LanEvent { Kind = LanEventKind.Failed, Text = why }); return; }
                for (int i = 0; i < Retry / 100 && !closed; i++) Thread.Sleep(100);
            }
        }

        string Connect(string host, int port, out Peer p, out bool final)
        {
            p = null; final = false;
            string nobody = L.T("Não achei uma sala nesse IP. Confira o número, se a sala está aberta e se o firewall do Windows do anfitrião liberou o jogo.");
            var tcp = new TcpClient(AddressFamily.InterNetwork);
            try
            {
                var wait = tcp.BeginConnect(host, port, null, null);
                if (!wait.AsyncWaitHandle.WaitOne(ConnectWait)) { tcp.Close(); return nobody; }
                tcp.EndConnect(wait);
                Tune(tcp, HelloWait);
                var s = tcp.GetStream(); WriteHello(s, id);
                if (!ReadHello(s, out ulong who)) { tcp.Close(); final = true; return L.T("Vocês estão com versões diferentes do mod. Instalem o mesmo arquivo."); }
                if (who == id) { tcp.Close(); final = true; return L.T("Esse IP é deste mesmo PC. Digite o IP do anfitrião."); }
                p = Open(who, tcp);
                return null;
            }
            catch (Exception e) when (Expected(e) || e is ArgumentException) { Journal.Add("Rede local: sem resposta. " + Short(e)); tcp.Close(); return nobody; }
        }

        // ---- os dois lados ----

        static void Tune(TcpClient tcp, int wait) { tcp.NoDelay = true; tcp.ReceiveTimeout = wait; tcp.SendTimeout = wait; }

        static void WriteHello(Stream s, ulong id)
        {
            var b = new byte[13]; Magic.CopyTo(b, 0); b[4] = Codec.Protocol; BitConverter.GetBytes(id).CopyTo(b, 5);
            s.Write(b, 0, b.Length);
        }

        static bool ReadHello(Stream s, out ulong id)
        {
            id = 0; var b = new byte[13];
            if (!Fill(s, b, b.Length)) throw new IOException(L.T("Fechou sem responder.")); // caiu no meio da apresentação: não diz nada sobre a versão
            if (!b.Take(4).SequenceEqual(Magic) || b[4] != Codec.Protocol) return false;
            id = BitConverter.ToUInt64(b, 5); return true;
        }

        static bool Fill(Stream s, byte[] b, int n)
        {
            for (int at = 0; at < n;) { int k = s.Read(b, at, n - at); if (k <= 0) return false; at += k; }
            return true;
        }

        Peer Open(ulong who, TcpClient tcp)
        {
            Tune(tcp, Dead);
            var p = new Peer { Id = who, Tcp = tcp }; Peer old;
            p.Writer = new Thread(() => Write(p)) { IsBackground = true, Name = "Intercolonial envio" };
            lock (peers)
            {
                if (closed) { tcp.Close(); throw new ObjectDisposedException("LanLink"); }
                peers.TryGetValue(who, out old); peers[who] = p; // a mesma pessoa voltando de uma queda
                events.Enqueue(new LanEvent { Kind = LanEventKind.Up, Peer = who });
            }
            if (old != null) Drop(old);
            p.Writer.Start();
            return p;
        }

        void Write(Peer p)
        {
            try
            {
                var s = p.Tcp.GetStream();
                while (!p.Out.IsCompleted)
                {
                    if (!p.Out.TryTake(out var data, Alive)) { if (!p.Out.IsAddingCompleted) s.Write(BitConverter.GetBytes(KeepAlive), 0, 4); continue; }
                    var b = new byte[4 + data.Length]; BitConverter.GetBytes(data.Length).CopyTo(b, 0); data.CopyTo(b, 4);
                    s.Write(b, 0, b.Length);
                }
                s.Write(BitConverter.GetBytes(Bye), 0, 4);
                p.Tcp.Client.Shutdown(SocketShutdown.Send);
                for (int i = 0; i < 100 && !p.Ended; i++) Thread.Sleep(10); // fechar com dados por ler faria o outro lado perder a despedida
            }
            catch (Exception e) { if (!closed) Journal.Add("Rede local: o envio parou. " + Short(e)); }
            p.Tcp.Close();
        }

        /// <returns>Verdadeiro se o outro lado se despediu.</returns>
        bool Read(Peer p)
        {
            bool bye = false;
            try
            {
                var s = p.Tcp.GetStream(); var head = new byte[4];
                while (Fill(s, head, 4))
                {
                    int n = BitConverter.ToInt32(head, 0);
                    if (n == KeepAlive) continue;
                    if (n == Bye) { bye = true; break; }
                    if (n < 0 || n > Codec.MaxBytes) break;
                    var data = new byte[n];
                    if (!Fill(s, data, n)) break;
                    while (events.Count > MaxWaiting && !closed) Thread.Sleep(20); // o jogo está travado: a rede espera
                    if (closed) continue; // de saída: só esvazia, até o outro ouvir a despedida
                    // Dentro da trava: nada de uma conexão antiga pode chegar depois da nova.
                    lock (peers) if (peers.TryGetValue(p.Id, out var now) && now == p) events.Enqueue(new LanEvent { Kind = LanEventKind.Data, Peer = p.Id, Data = data }); else break;
                }
            }
            catch (Exception e) when (Expected(e)) { if (!closed) Journal.Add("Rede local: a conexão parou. " + Short(e)); }
            lock (peers)
                if (peers.TryGetValue(p.Id, out var now) && now == p)
                {
                    peers.Remove(p.Id);
                    events.Enqueue(new LanEvent { Kind = LanEventKind.Down, Peer = p.Id, Clean = bye });
                }
            p.Ended = true;
            Drop(p);
            return bye;
        }

        static void Drop(Peer p)
        {
            p.Tcp.Close(); // antes de encerrar a fila: uma queda não pode parecer despedida
            try { p.Out.CompleteAdding(); } catch (ObjectDisposedException) { }
        }
    }
}
