using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace Intercolonial.Core
{
    /// <summary>Uma sala aberta na mesma rede.</summary>
    public sealed class FoundRoom
    {
        public ulong Id; public string Address = "", Name = "", Compat = ""; public int Players; public bool Playing;
        /// <summary>Segundos desde o começo do programa em que respondeu pela última vez.</summary>
        internal double Seen;
    }

    /// <summary>
    /// Procura salas na rede: quem procura pergunta a todos de cada rede deste PC, e só quem tem sala aberta responde.
    /// A resposta volta direto para quem perguntou, então só o firewall do anfitrião precisa liberar o jogo.
    /// </summary>
    public sealed class LanFinder
    {
        const int Every = 1500; const double Forget = 6;
        const int MaxPacket = 512, MaxRooms = 16;
        static readonly byte[] Ask = Encoding.ASCII.GetBytes("ICOL?"), Here = Encoding.ASCII.GetBytes("ICOL!");
        static readonly System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();

        readonly Dictionary<ulong, FoundRoom> rooms = new Dictionary<ulong, FoundRoom>(); // também serve de trava
        readonly List<Socket> sockets = new List<Socket>();
        volatile bool closed; volatile byte[] answer = new byte[0];

        // ---- anfitrião ----

        /// <summary>Responde às procuras. Falhar aqui não impede a sala: ainda dá para entrar pelo IP.</summary>
        public static LanFinder Announce(IPAddress at, int port = LanLink.DefaultPort)
        {
            var f = new LanFinder(); var s = f.Socket(at, port);
            if (s != null) Run(() => f.Answer(s));
            return f;
        }

        public void Describe(ulong id, string name, string compat, int players, bool playing)
        {
            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms, Encoding.UTF8))
            {
                w.Write(Here); w.Write(Codec.Protocol); w.Write(id); w.Write(Codec.Clip(name, 32)); w.Write(Codec.Clip(compat, 80)); w.Write((byte)players); w.Write(playing);
                w.Flush(); answer = ms.ToArray();
            }
        }

        void Answer(Socket s)
        {
            var buf = new byte[MaxPacket];
            while (!closed)
            {
                EndPoint from = new IPEndPoint(IPAddress.Any, 0);
                try
                {
                    int n = s.ReceiveFrom(buf, ref from);
                    var a = answer;
                    if (n == Ask.Length && buf.Take(n).SequenceEqual(Ask) && a.Length > 0) s.SendTo(a, from);
                }
                catch (SocketException) { if (!closed) Thread.Sleep(5); } // no Windows, quem perguntou e já fechou aparece aqui como erro
            }
        }

        // ---- quem procura ----

        /// <param name="from">Cada IP deste PC e o endereço que alcança todos daquela rede.</param>
        public static LanFinder Search(IEnumerable<KeyValuePair<IPAddress, IPAddress>> from, int port = LanLink.DefaultPort)
        {
            var f = new LanFinder(); var asks = new List<KeyValuePair<Socket, IPEndPoint>>();
            foreach (var net in from)
            {
                var s = f.Socket(net.Key, 0); if (s == null) continue;
                asks.Add(new KeyValuePair<Socket, IPEndPoint>(s, new IPEndPoint(net.Value, port)));
                Run(() => f.Listen(s, port));
            }
            Run(() => f.Shout(asks));
            return f;
        }

        void Shout(List<KeyValuePair<Socket, IPEndPoint>> asks)
        {
            while (!closed)
            {
                foreach (var a in asks) try { a.Key.SendTo(Ask, a.Value); } catch (SocketException) { } // rede fora do ar: as outras seguem
                for (int i = 0; i < Every / 100 && !closed; i++) Thread.Sleep(100);
            }
        }

        void Listen(Socket s, int port)
        {
            var buf = new byte[MaxPacket];
            while (!closed)
            {
                EndPoint from = new IPEndPoint(IPAddress.Any, 0);
                try
                {
                    int n = s.ReceiveFrom(buf, ref from); var who = (IPEndPoint)from;
                    var r = who.Port == port ? Read(buf, n) : null;
                    if (r == null) continue;
                    r.Address = port == LanLink.DefaultPort ? who.Address.ToString() : who.Address + ":" + port; r.Seen = clock.Elapsed.TotalSeconds;
                    lock (rooms)
                    {
                        // O mesmo PC pode responder por duas redes: fica com o caminho que já funcionava.
                        if (rooms.TryGetValue(r.Id, out var old) && old.Address != r.Address && r.Seen - old.Seen < Forget) continue;
                        if (old != null || rooms.Count < MaxRooms) rooms[r.Id] = r;
                    }
                }
                catch (SocketException) { if (!closed) Thread.Sleep(5); }
            }
        }

        static FoundRoom Read(byte[] b, int n)
        {
            if (n < Here.Length + 1 || !b.Take(Here.Length).SequenceEqual(Here)) return null;
            // Protocolo diferente: mostra a sala mesmo assim, como versão diferente.
            try
            {
                using (var r = new BinaryReader(new MemoryStream(b, Here.Length, n - Here.Length), Encoding.UTF8))
                {
                    r.ReadByte();
                    return new FoundRoom { Id = r.ReadUInt64(), Name = Codec.Clip(r.ReadString(), 32), Compat = Codec.Clip(r.ReadString(), 80), Players = r.ReadByte(), Playing = r.ReadBoolean() };
                }
            }
            catch (Exception e) when (e is IOException || e is ArgumentException || e is FormatException) { return null; }
        }

        /// <summary>As salas que responderam há pouco, sempre na mesma ordem.</summary>
        public List<FoundRoom> Rooms()
        {
            double now = clock.Elapsed.TotalSeconds;
            lock (rooms)
            {
                foreach (var k in rooms.Where(r => now - r.Value.Seen > Forget).Select(r => r.Key).ToList()) rooms.Remove(k);
                return rooms.Values.OrderBy(r => r.Name, StringComparer.Ordinal).ThenBy(r => r.Id).ToList();
            }
        }

        // ---- comum ----

        Socket Socket(IPAddress at, int port)
        {
            var s = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
            try { s.EnableBroadcast = true; s.Bind(new IPEndPoint(at, port)); lock (sockets) sockets.Add(s); return s; }
            catch (SocketException) { s.Close(); return null; }
        }

        static void Run(System.Action a) => new Thread(() => { try { a(); } catch (Exception) { } }) { IsBackground = true, Name = "Intercolonial busca" }.Start();

        public void Close()
        {
            closed = true;
            lock (sockets) { foreach (var s in sockets) s.Close(); sockets.Clear(); }
        }
    }
}
