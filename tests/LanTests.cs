using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using Intercolonial.Core;

/// <summary>Um jogador de verdade sobre a conexão direta: mesmas regras do NetRoom, sem o jogo.</summary>
class LanPlayer : ITransport
{
    public ulong LocalId { get; set; }
    public LanLink Link; public Session S; public Trading T; public Shop Goods = new(); public SavePoints SP;
    public string Failed; public int Downs, Ups; public bool Frozen;
    readonly bool host;
    public LanPlayer(ulong id, string name, bool host, int port, string compat = "v1", string address = "127.0.0.1")
    {
        LocalId = id; this.host = host; S = new Session(this, name, compat); ulong n = id * 1000;
        T = new Trading(id * 7 + 1, Goods, S.SendTrade, () => ++n); SP = new(S, new(), () => ++n, (f, d) => T.Receive(f, S.NameOf(f), d));
        S.TradeReceived += SP.Trade; S.SaveWanted += SP.Want;
        Link = host ? LanLink.Host(id, IPAddress.Loopback, port) : LanLink.Join(id, address, port);
        if (host) S.Host();
    }
    public void Send(ulong p, byte[] d) => Link.Send(p, d);
    public void Tick(double now)
    {
        if (Frozen) return;
        S.Tick(now); SP.Pump(now, a => { SP.Begin(true, a); SP.End(true); });
        T.Pump(now, S.Players.Where(p => p.Id != LocalId && p.Place == Place.Colony).Select(p => p.Id).ToList(), true);
        while (Link.TryNext(out var e))
            switch (e.Kind)
            {
                case LanEventKind.Up: Ups++; if (!host && (S.State == SessionState.Off || S.HostId != e.Peer)) S.Join(e.Peer); break;
                case LanEventKind.Data: S.Receive(e.Peer, e.Data); break;
                case LanEventKind.Down: Downs++; if (host || e.Clean) S.PeerLeft(e.Peer); break;
                case LanEventKind.Failed: Failed = e.Text; break;
            }
    }
}

/// <summary>Fio entre os dois que pode ser cortado, como uma internet ruim.</summary>
class Wire
{
    readonly TcpListener l; readonly List<TcpClient> open = new(); public volatile bool Up = true, Mute; readonly int to;
    public Wire(int from, int to) { this.to = to; l = new(IPAddress.Loopback, from); l.Start(); new Thread(Loop) { IsBackground = true }.Start(); }
    void Loop()
    {
        while (true)
        {
            var a = l.AcceptTcpClient(); if (!Up) { a.Close(); continue; }
            var b = new TcpClient(); try { b.Connect(IPAddress.Loopback, to); } catch { a.Close(); continue; }
            lock (open) { open.Add(a); open.Add(b); }
            foreach (var (x, y) in new[] { (a, b), (b, a) })
                new Thread(() => { var buf = new byte[4096]; try { for (int n; (n = x.GetStream().Read(buf)) > 0;) if (!Mute) y.GetStream().Write(buf, 0, n); } catch { } x.Close(); y.Close(); }) { IsBackground = true }.Start();
        }
    }
    public void Cut() { Up = false; lock (open) { foreach (var c in open) c.Close(); open.Clear(); } }
}

static class LanTests
{
    /// <summary>Cada execução usa as próprias portas: duas ao mesmo tempo não se atrapalham.</summary>
    public static readonly int Port = 20000 + Environment.ProcessId / 4 % 290 * 100;
    static readonly Stopwatch clock = Stopwatch.StartNew();
    static double Now => clock.Elapsed.TotalSeconds;
    static bool Until(double max, Func<bool> done, params LanPlayer[] ps)
    {
        for (double end = Now + max; Now < end; Thread.Sleep(5)) { foreach (var p in ps) p.Tick(Now); if (done()) return true; }
        return done();
    }
    static readonly object say = new();

    public static void Run(Action<bool, string> ok0)
    {
        void Ok(bool c, string w) { lock (say) ok0(c, w); }
        Ok(LanLink.Parse(" 26.1.2.3 ", out var h, out var po) && h == "26.1.2.3" && po == LanLink.DefaultPort && LanLink.Parse("26.1.2.3:99", out h, out po) && h == "26.1.2.3" && po == 99 && LanLink.Parse("pc-do-beto", out _, out _), "IP: aceita com e sem porta");
        Ok(new[] { "", "26.1.2", "26.1.2.300", "1.2.3.4:x", "a b", "1.2.3.4:70000", null, "::1" }.All(t => !LanLink.Parse(t, out _, out _)), "IP incompleto ou errado é recusado");
        // Cada caso espera a rede de verdade: rodam juntos, em portas separadas.
        var cases = new Action[] { () => Play(Ok), () => Cut(Ok), () => Freeze(Ok), () => Silent(Ok), () => Refuse(Ok), () => Garbage(Ok), () => Four(Ok), () => Leaving(Ok), () => Find(Ok) };
        var ts = cases.Select(c => new Thread(() => { double t0 = Now; try { c(); if (Environment.GetEnvironmentVariable("TEMPO") != null) Console.WriteLine("tempo " + c.Method.Name + " " + (Now - t0)); } catch (Exception e) { Ok(false, "erro: " + e); } })).ToList();
        ts.ForEach(t => t.Start()); ts.ForEach(t => t.Join());
    }

    static (LanPlayer a, LanPlayer b) Pair(int port, int via = 0)
    {
        var a = new LanPlayer(1, "Ana", true, port); var b = new LanPlayer(2, "Beto", false, via == 0 ? port : via);
        Until(5, () => b.S.Connected && a.S.Players.Count == 2, a, b);
        a.S.StartMatch(9, false); foreach (var p in new[] { a, b }) { p.S.SetLocal(Place.Colony, "C" + p.S.Name, true); p.Goods.Have["a"] = p.Goods.Have["b"] = 100; }
        Until(5, () => a.T.With(2)?.Online == true && b.T.With(1)?.Online == true, a, b);
        return (a, b);
    }

    static bool Trade(LanPlayer from, LanPlayer to, params LanPlayer[] all)
    {
        int n = to.T.Deals.Count;
        string no = from.T.Propose(to.LocalId, "", World.G("a", 10), World.G("b", 5)); if (no != null) return false;
        if (!Until(5, () => to.T.Deals.Count > n, all)) return false;
        to.T.Accept(to.T.Deals.Last());
        return Until(5, () => from.T.Deals.Last().State == DealState.Shipping && to.T.Deals.Last().State == DealState.Shipping, all);
    }

    static void Play(Action<bool, string> Ok)
    {
        var (a, b) = Pair(Port + 1);
        string heard = ""; a.S.ChatReceived += (_, t, _) => heard += t; for (int i = 0; i < 200; i++) b.S.Say(i + ",");
        Ok(Until(5, () => heard == string.Concat(Enumerable.Range(0, 200).Select(i => i + ",")), a, b), "por IP: 200 mensagens seguidas chegam todas e em ordem");
        b.S.RequestClock(true, 2); Ok(Until(5, () => a.S.ClockPaused && a.S.ClockSpeed == 2, a, b), "por IP: pausa e velocidade valem para os dois");
        Ok(Trade(a, b, a, b) && Trade(b, a, a, b), "por IP: trocas fecham nos dois sentidos");
        b.SP.Begin(true, false); var pts = b.SP.End(true); Ok(Until(5, () => a.SP.Points.SequenceEqual(pts) && b.S.SaveHeard, a, b), "por IP: o save em grupo chega e é confirmado");
        a.Link.Close(); b.Link.Close();
    }

    static void Cut(Action<bool, string> Ok)
    {
        var w = new Wire(Port + 12, Port + 2); var (a, b) = Pair(Port + 2, Port + 12); Trade(a, b, a, b);
        a.T.Propose(2, "", World.G("a", 20), new()); w.Cut();
        bool gone = Until(3, () => a.S.Players.Count == 1, a, b); Until(5, () => false, a, b);
        Ok(gone && b.S.State == SessionState.Joined, "queda: o anfitrião tira quem caiu e o convidado continua tentando");
        w.Up = true;
        Ok(Until(10, () => a.S.Players.Count == 2 && b.S.State == SessionState.Joined && b.T.Deals.Count == 2, a, b), "a conexão volta sozinha e a proposta que faltava chega");
        Ok(Trade(b, a, a, b), "e as trocas continuam");
        a.Link.Close(); b.Link.Close();
    }

    static void Freeze(Action<bool, string> Ok)
    {
        var (a, b) = Pair(Port + 3); int d = a.Downs; b.Frozen = true; Until(19, () => false, a);
        Ok(a.Downs == d && a.S.Players.Count == 2, "19 s carregando uma colônia não derrubam a conexão");
        b.Frozen = false; Ok(Trade(a, b, a, b), "e o jogo segue depois");
        a.Link.Close(); b.Link.Close();
    }

    static void Silent(Action<bool, string> Ok)
    {
        var w = new Wire(Port + 14, Port + 4); var (a, b) = Pair(Port + 4, Port + 14); w.Mute = true;
        Ok(Until(17, () => a.S.Players.Count == 1, a, b), "conexão que emudece sem avisar é percebida em 15 s"); w.Mute = false;
        Ok(Until(10, () => a.S.Players.Count == 2 && b.S.State == SessionState.Joined, a, b), "e refeita quando a rede volta");
        a.Link.Close(); b.Link.Close();
    }

    static void Refuse(Action<bool, string> Ok)
    {
        var a = new LanPlayer(1, "Ana", true, Port + 5); var b = new LanPlayer(2, "Beto", false, Port + 5, "v2"); var c = new LanPlayer(1, "Eu", false, Port + 5);
        Until(4, () => b.S.Problem != "" && c.Failed != null, a, b, c);
        Ok(b.S.State == SessionState.Off && b.S.Problem.StartsWith("Versões diferentes"), "versão diferente é recusada com explicação");
        Ok(c.Failed?.Contains("mesmo PC") == true, "entrar no próprio IP é explicado");
        var n = new LanPlayer(3, "Caio", false, Port + 99); Ok(Until(8, () => n.Failed != null, n) && n.Failed.Contains("Não achei"), "IP sem sala é explicado");
        try { LanLink.Host(5, IPAddress.Loopback, Port + 5); Ok(false, "porta em uso é percebida"); } catch (SocketException) { Ok(true, "porta em uso é percebida"); }
        a.Link.Close(); Thread.Sleep(300); var again = LanLink.Host(5, IPAddress.Loopback, Port + 5); Ok(true, "e dá para abrir outra sala logo depois de sair"); again.Close();
    }

    static void Garbage(Action<bool, string> Ok)
    {
        var (a, b) = Pair(Port + 6); var r = new Random(3); var junk = new List<TcpClient>();
        for (int i = 0; i < 40; i++)
        {
            var t = new TcpClient(); t.Connect(IPAddress.Loopback, Port + 6); junk.Add(t); var d = new byte[r.Next(0, 300)]; r.NextBytes(d);
            if (i % 3 == 0) { d = new byte[60]; "ICOL"u8.CopyTo(d); d[4] = Codec.Protocol; d[5] = (byte)(i + 9); r.NextBytes(d.AsSpan(13)); }
            try { t.GetStream().Write(d); } catch { }
        }
        Ok(Trade(a, b, a, b), "lixo na porta não atrapalha quem está jogando"); junk.ForEach(t => t.Close());
        Until(6, () => false, a, b); var c = new LanPlayer(3, "Caio", false, Port + 6);
        Ok(Until(5, () => a.S.Players.Count == 3, a, b, c), "nem impede outro amigo de entrar"); foreach (var p in new[] { a, b, c }) p.Link.Close();
    }

    static void Four(Action<bool, string> Ok)
    {
        var a = new LanPlayer(1, "A", true, Port + 7); var g = Enumerable.Range(2, 4).Select(i => new LanPlayer((ulong)i, "G" + i, false, Port + 7)).ToList(); var all = g.Append(a).ToArray();
        Until(6, () => g.Count(x => x.S.State == SessionState.Joined) == 3 && g.Any(x => x.S.Problem != ""), all);
        Ok(a.S.Players.Count == 4 && g.Count(x => x.S.Problem == "A sala está cheia.") == 1, "quatro entram e o quinto recebe \"sala cheia\"");
        var inside = g.Where(x => x.S.Connected).ToList(); foreach (var p in inside.Append(a)) { p.S.SetLocal(Place.Colony, "C", true); p.Goods.Have["a"] = p.Goods.Have["b"] = 50; }
        Until(5, () => inside[0].T.With(inside[1].LocalId)?.Online == true, all);
        Ok(Trade(inside[0], inside[1], all), "dois convidados trocam entre si, passando pelo anfitrião"); foreach (var p in all) p.Link.Close();
    }

    static void Find(Action<bool, string> Ok)
    {
        int port = Port + 10; var me = new[] { new KeyValuePair<IPAddress, IPAddress>(IPAddress.Loopback, IPAddress.Loopback) };
        LanFinder a = null, f = LanFinder.Search(me, port);
        Thread.Sleep(400); Ok(f.Rooms().Count == 0, "busca: sem sala aberta, a lista fica vazia");
        a = LanFinder.Announce(IPAddress.Loopback, port); a.Describe(9, "Ana", "v1", 2, true); LanPlayer none = null;
        bool Wait(double s, Func<bool> c) { for (double e = Now + s; Now < e; Thread.Sleep(20)) if (c()) return true; return c(); }
        Ok(none == null && Wait(4, () => f.Rooms().Count == 1) && f.Rooms()[0] is { Id: 9, Name: "Ana", Compat: "v1", Players: 2, Playing: true } r && r.Address == "127.0.0.1:" + port, "busca: a sala aberta aparece, com nome e lugares");
        using (var u = new UdpClient()) { var rnd = new Random(1); for (int i = 0; i < 300; i++) { var d = new byte[rnd.Next(1, 400)]; rnd.NextBytes(d); if (i % 2 == 0) "ICOL"u8.CopyTo(d.Length > 4 ? d : new byte[4]); u.Send(d, d.Length, "127.0.0.1", port); } }
        a.Describe(9, "Ana", "v1", 3, true); Ok(Wait(4, () => f.Rooms().Count == 1 && f.Rooms()[0].Players == 3), "busca: lixo não atrapalha e os lugares se atualizam");
        a.Close(); Ok(Wait(9, () => f.Rooms().Count == 0), "busca: sala fechada some da lista"); f.Close();
    }

    static void Leaving(Action<bool, string> Ok)
    {
        // Quem sai se despede mesmo com o outro falando sem parar.
        int missed = 0;
        var tries = Enumerable.Range(0, 12).Select(i => new Thread(() => // cada tentativa na própria porta, seis de cada vez
        {
            var (h, g) = Pair(Port + 20 + i); for (int k = 0; k < 400; k++) g.Link.Send(1, new byte[3000]);
            h.Link.Close(400); bool heard = Until(3, () => g.S.State == SessionState.Off, g); if (!heard) Interlocked.Increment(ref missed); g.Link.Close();
        })).ToList();
        foreach (var some in tries.Chunk(6)) { foreach (var t in some) t.Start(); foreach (var t in some) t.Join(); }
        Ok(missed == 0, $"a despedida chega mesmo com dados a caminho ({missed} perdidas)");
        var (a, b) = Pair(Port + 8); b.Link.Close(400); Ok(Until(3, () => a.S.Players.Count == 1, a), "quem sai é tirado da lista na hora");
        var c = new LanPlayer(3, "Caio", false, Port + 8); Until(5, () => c.S.Connected, a, c);
        a.S.SendTrade(3, new byte[] { 1 }); a.Link.Close(400);
        Ok(Until(3, () => c.S.State == SessionState.Off, c) && c.S.Problem == "O anfitrião saiu da sala.", "se o anfitrião sai, o convidado é avisado e não fica tentando"); c.Link.Close();
    }

    /// <summary>Segundo jogador num processo separado, para testar com o jogo aberto.</summary>
    public static void Bot(bool host, string compat, double seconds)
    {
        var p = new LanPlayer(77, "Marina", host, LanLink.DefaultPort, compat); p.Goods.Have["Algae"] = 500; bool offered = false; string last = ""; double since = -1;
        p.S.Noted += t => Console.WriteLine("sala: " + t); p.S.ChatReceived += (f, t, _) => { if (f != 77) Console.WriteLine("conversa: " + t); };
        p.S.SaveWanted += (x, _) => Console.WriteLine("save em grupo " + x); p.T.Happened += (e, d) => Console.WriteLine("troca: " + e);
        var ann = host ? LanFinder.Announce(IPAddress.Loopback) : null; ann?.Describe(77, p.S.Name, compat, 1, true);
        if (host) p.S.StartMatch(4242, false);
        for (double end = Now + seconds; Now < end; Thread.Sleep(10))
        {
            p.S.SetLocal(Place.Colony, "Toca do Norte", true); p.S.SetLocalClock(false, p.S.GroupTime); p.Tick(Now);
            var o = p.S.Players.Find(x => x.Id != 77); string now = p.S.State + " " + o?.Name + " " + o?.Place + " pausado=" + p.S.ClockPaused + " vel=" + p.S.ClockSpeed + (p.Failed ?? "");
            if (now != last) Console.WriteLine(last = now);
            if (o?.Online == true && p.T.With(o.Id)?.Online == true) { if (since < 0) since = Now; if (!offered && Now - since > 2) { offered = true; p.S.Say("Oi pela rede local!"); Console.WriteLine("proposta: " + (p.T.Propose(o.Id, o.Colony, World.G("Algae", 25), new()) ?? "enviada")); } }
        }
        p.Link.Close(400);
    }
}
