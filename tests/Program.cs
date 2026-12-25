using System;
using System.Collections.Generic;
using System.Linq;
using Intercolonial.Core;

class Hub
{
    public Dictionary<ulong, Session> S = new();
    public Queue<(ulong from, ulong to, byte[] d)> Q = new();
    public Func<bool> Drop = () => false; public Action<int> Watch = _ => { };
    public double T;
    class Port : ITransport
    {
        public Hub H; public ulong LocalId { get; set; }
        public void Send(ulong p, byte[] d) { H.Watch(d.Length); if (!H.Drop()) H.Q.Enqueue((LocalId, p, d)); }
    }
    public Session Add(ulong id, string name, string compat = "v1") => S[id] = new Session(new Port { H = this, LocalId = id }, name, compat);
    public void Run(double seconds)
    {
        for (double end = T + seconds; T < end - 1e-9; T += 0.1)
        {
            foreach (var s in S.Values) s.Tick(T);
            for (int n = Q.Count; n > 0; n--) { var m = Q.Dequeue(); if (S.TryGetValue(m.to, out var s)) s.Receive(m.from, m.d); }
        }
    }
}
static class P
{
    static int fails;
    static void Ok(bool c, string what) { lock (typeof(P)) Console.WriteLine((c ? "ok    " : "FALHA ") + what); if (!c) fails++; }
    /// <summary>Um PC que simula o tempo, com um limite de velocidade próprio.</summary>
    static void Play(Hub h, double seconds, Dictionary<Session, (double[] t, double max)> pcs)
    {
        for (double end = h.T + seconds; h.T < end;)
        {
            foreach (var (s, pc) in pcs)
            {
                if (pc.t[0] < 0 && s.ClockKnown) pc.t[0] = s.GroupTime;
                bool stop = s.ClockPaused || s.Waiting == Wait.Menu || s.Waiting == Wait.Entering;
                if (pc.t[0] >= 0 && !stop) pc.t[0] += 0.1 * Math.Min(pc.max, (s.ClockSpeed + 1) * s.Pace(pc.t[0]));
                s.SetLocalClock(false, pc.t[0]);
            }
            h.Run(0.05);
        }
    }

    static void TuningTest()
    {
        const string n = "Toca do Norte";
        Ok(Tuning.Garble(n, 1, 5) == n && Tuning.Garble(n, 0, 5).Length == n.Length && !Tuning.Garble(n, 0, 5).Any(char.IsLetter), "sinal: começa só chiado e termina no nome inteiro");
        bool steady = true; int last = 0;
        for (int i = 0; i <= 100; i++) { string g = Tuning.Garble(n, i / 100f, i); int hit = 0; for (int k = 0; k < n.Length; k++) if (g[k] == n[k]) hit++; steady &= hit >= last; last = hit; }
        Ok(steady && last == n.Length, "sinal: letra captada não some mais");
        Ok(Tuning.Garble(null, 0.5f, -7) == "" && Tuning.Garble(n, 0.5f, int.MaxValue).Length == n.Length, "sinal: nome vazio e contagem enorme não quebram");
        Ok(Enumerable.Range(0, 200).All(i => Tuning.Heard(i % 2 == 0, i / 200f, i, -5) != "" && Tuning.Heard(false, 0, i, 3) != Tuning.Heard(false, 0, i + 1, 3)), "sinal: as transmissões mudam a cada passo");
        Ok(Tuning.Glow(90, 90) == 1 && Tuning.Glow(10, 350) > 0.9f && Tuning.Glow(89, 90) < 0.01f, "radar: o ponto acende quando a varredura passa");

        bool apart = true; var rnd = new Random(5);
        for (int i = 0; i < 3000; i++)
        {
            var ids = new[] { (ulong)rnd.NextInt64(), (ulong)rnd.NextInt64(), (ulong)rnd.NextInt64() }; var at = Tuning.Bearings(ids).Values.ToList();
            for (int x = 0; x < 3; x++) for (int y = 0; y < x; y++) apart &= Math.Abs((at[x] - at[y] + 540) % 360 - 180) >= 63;
        }
        Ok(apart, "radar: três colônias nunca se cobrem");
        var h = new Hub(); var a = h.Add(1, "Ana"); var b = h.Add(2, "Beto"); var c = h.Add(3, "Caio");
        a.SetFace(7); b.SetFace(255); a.Host(); b.Join(1); c.Join(1); h.Run(3);
        Func<Session, ulong, int> face = (s, id) => s.Players.Find(p => p.Id == id).Face;
        Ok(new[] { a, b, c }.All(s => face(s, 1) == 7 && face(s, 2) == 255 && face(s, 3) == 0), "retrato: todos veem o de todos ao entrar");
        b.SetLocal(Place.Colony, "B", true); c.SetFace(12); a.SetFace(3); h.Run(1);
        Ok(new[] { a, b, c }.All(s => face(s, 1) == 3 && face(s, 2) == 255 && face(s, 3) == 12 && s.Players.Find(p => p.Id == 2) is { Online: true, Colony: "B", Place: Place.Colony }), "retrato: trocar vale para todos e não mexe no resto do estado");
    }

    static void Clock()
    {
        var h = new Hub(); var a = h.Add(1, "Ana"); var b = h.Add(2, "Beto"); var c = h.Add(3, "Caio"); var all = new[] { a, b, c };
        a.Host(); b.Join(1); c.Join(1); h.Run(3);
        foreach (var s in all) s.SetLocal(Place.Choosing, "", false);
        a.StartMatch(5); h.Run(1);
        a.SetLocal(Place.Colony, "A", true); b.SetLocal(Place.Colony, "B", true); h.Run(1);
        Ok(all.All(s => s.Waiting == Wait.Entering && s.WaitingFor == 3), "a partida nova espera quem ainda está entrando");
        b.RequestClock(false, 1); h.Run(1); Ok(a.Waiting == Wait.Entering, "mudar só a velocidade não dispensa a espera");
        c.SetLocal(Place.Colony, "C", true); h.Run(1);
        Ok(all.All(s => s.Waiting == Wait.None), "quando o último entra, começa");
        b.RequestClock(true, 2); Ok(b.ClockPaused, "quem pausa não espera a rede"); h.Run(1);
        Ok(all.All(s => s.ClockPaused && s.ClockSpeed == 2 && s.PausedBy == 2), "um pausa e muda a velocidade, e vale para todos");
        c.RequestClock(false, 2); h.Run(1); Ok(all.All(s => !s.ClockPaused), "outro pode despausar");
        c.SetLocalClock(true, 0); h.Run(1); Ok(all.All(s => s.Waiting == Wait.Menu && s.WaitingFor == 3), "menu aberto segura todos");
        c.SetLocalClock(false, 0); h.Run(1); Ok(all.All(s => s.Waiting == Wait.None), "e solta ao fechar");
        c.SetLocalClock(true, 0); h.Run(5); b.RequestClock(false, 2, true); h.Run(1); Ok(a.Waiting == Wait.Menu && !b.CanSkipMenu, "logo de cara, todos esperam quem está no menu");
        h.Run(18); Ok(b.CanSkipMenu, "depois de 20 s, dá para seguir sem ele"); b.RequestClock(false, 2, true); h.Run(1); Ok(all.All(s => s.Waiting == Wait.None), "e o play segue");
        c.SetLocalClock(false, 0); h.Run(1); c.SetLocalClock(true, 0); h.Run(1); Ok(a.Waiting == Wait.Menu, "da próxima vez, ele volta a ser esperado"); c.SetLocalClock(false, 0); h.Run(1);

        var pcs = new Dictionary<Session, (double[] t, double max)> { [a] = (new double[] { 0 }, 9), [b] = (new double[] { 0 }, 1.5), [c] = (new double[] { 0 }, 9) };
        double T(Session s) => pcs[s].t[0];
        Play(h, 60, pcs);
        Ok(T(a) - T(b) < 12 && T(b) > 40, $"PC rápido acompanha o lento (A {T(a):0} B {T(b):0} C {T(c):0})");
        pcs[b] = (pcs[b].t, 9); double t0 = T(a); Play(h, 20, pcs);
        Ok(T(a) - t0 > 58 * 0.95, $"sem ninguém lento, a velocidade é a cheia ({(T(a) - t0) / 20:0.00}x de 3)");

        pcs[b] = (pcs[b].t, 0); Play(h, 6, pcs);
        Ok(all.All(s => s.Waiting == Wait.Slow && s.WaitingFor == 2), "jogo travado de um amigo aparece para todos");
        pcs[b] = (pcs[b].t, 9); Play(h, 6, pcs); Ok(all.All(s => s.Waiting == Wait.None), "e some quando ele volta");

        var d = h.Add(4, "Duda"); d.Join(1); h.Run(1); d.SetLocal(Place.Choosing, "", false); h.Run(1);
        Ok(a.Waiting == Wait.None, "quem chega no meio não para a partida enquanto escolhe a colônia");
        d.SetLocal(Place.Colony, "D", true); pcs[d] = (new double[] { -1 }, 9); t0 = T(a); Play(h, 10, pcs);
        Ok(T(a) - t0 > 27 && Math.Abs(T(d) - T(a)) < 5, "e acerta o relógio ao entrar");

        c.PeerLeft(1); a.PeerLeft(3); h.Run(1); c.Join(1); h.Run(1); c.SetLocal(Place.Choosing, "", false); h.Run(1);
        Ok(a.Waiting == Wait.None, "nem quem saiu e voltou"); c.SetLocal(Place.Colony, "C", true); pcs[c] = (new double[] { -1 }, 9); Play(h, 5, pcs);

        // O anfitrião para de responder.
        h.S.Remove(1); pcs.Remove(a); h.Run(5); Ok(b.Waiting == Wait.Slow && b.WaitingFor == 1 && b.ClockShared, "anfitrião mudo: os outros veem por quem esperam");
        h.Run(12); Ok(!b.ClockShared && !c.ClockShared, "e depois de 15 s cada um segue sozinho");
        h.S[1] = a; h.Run(2); Ok(b.ClockShared && b.Waiting == Wait.None, "quando ele volta, o relógio comum volta"); pcs[a] = (new double[] { T(b) }, 9); Play(h, 5, pcs);

        h.S.Remove(3); pcs.Remove(c); t0 = T(a); Play(h, 14, pcs); double stuck = T(a) - t0; Play(h, 10, pcs);
        Ok(stuck < 14 && T(a) - t0 > 20, $"quem para de responder segura o grupo por pouco tempo ({stuck:0} e depois {T(a) - t0:0})");
    }

    static void Skip()
    {
        var h = new Hub(); var a = h.Add(1, "Ana"); var b = h.Add(2, "Beto"); a.Host(); b.Join(1); h.Run(3);
        a.SetLocal(Place.Choosing, "", false); b.SetLocal(Place.Choosing, "", false); a.StartMatch(5); h.Run(1);
        b.SetLocal(Place.Colony, "B", true); h.Run(1); Ok(b.Waiting == Wait.Entering && b.WaitingFor == 1, "o convidado também espera o anfitrião");
        b.RequestClock(false, 0, true); h.Run(1); Ok(b.Waiting == Wait.None && a.Waiting == Wait.None, "dá para começar sem esperar");
        h = new Hub(); a = h.Add(1, "Ana"); b = h.Add(2, "Beto"); a.Host(); a.SetLocal(Place.Colony, "A", true); a.StartMatch(5, false); a.RequestClock(true, 0); a.MirrorClock(false, 2);
        b.Join(1); h.Run(3); b.SetLocal(Place.Colony, "B", true); h.Run(1);
        Ok(!b.ClockPaused && b.ClockSpeed == 2, "quem entra encontra a pausa e a velocidade de agora, não as antigas");
    }

    static void WorldWatchTest()
    {
        const string W1 = "SNDST-A-1-0-1A-0|00", W1b = "SNDST-A-1-0-ZZ-0|10", W2 = "SNDST-A-2-0-1A-0|00";
        var h = new Hub(); var a = h.Add(1, "Ana"); var b = h.Add(2, "Beto"); var c = h.Add(3, "Caio"); a.Host(); b.Join(1); c.Join(1); h.Run(3);
        var wa = new WorldWatch(); var wb = new WorldWatch(); var wc = new WorldWatch(); string mine = "";
        WorldNews B(bool menu) => wb.Update(b, menu, () => mine); WorldNews C() => wc.Update(c, true, () => "");
        wa.Update(a, true, () => ""); B(true); C();
        a.StartMatch(5, true, W1); h.Run(1);
        Ok(wa.Update(a, false, () => W1) == WorldNews.None && B(true) == WorldNews.Go && C() == WorldNews.Go && B(false) == WorldNews.None, "mundo: a partida começa e os convidados do menu vão uma vez só");
        a.SetWorld(W1b); h.Run(1); mine = W1; Ok(B(false) == WorldNews.None && C() == WorldNews.None, "mundo: mudar só as regras não é outro mapa");
        a.StartMatch(6, true, W2); h.Run(1); mine = "";
        Ok(C() == WorldNews.Go, "mundo: o anfitrião troca de asteroide e quem está no menu vai junto");
        Ok(B(false) == WorldNews.None, "mundo: quem está carregando é avisado só depois"); mine = W1;
        Ok(B(false) == WorldNews.Warn && B(false) == WorldNews.None, "mundo: quem já criou a colônia é avisado, uma vez");
        a.SetWorld(W1); h.Run(1); Ok(B(false) == WorldNews.None, "mundo: voltar ao mapa que eu tenho não gera aviso");
        b.Receive(1, Codec.Encode(new Msg { Type = MsgType.Again })); bool fell = !b.Connected; B(false); a.StartMatch(7, true, W2); h.Run(3);
        Ok(fell && b.Connected && B(false) == WorldNews.Warn, "mundo: trocar durante uma queda do convidado também gera o aviso"); a.SetWorld(W1); h.Run(1);
        var d = h.Add(4, "Duda"); d.Join(1); h.Run(3); Ok(d.World == W1 && new WorldWatch().Update(d, true, () => "") == WorldNews.None, "mundo: quem chega depois conhece o mundo e escolhe quando entrar");
        Ok(WorldWatch.Map("") == "" && WorldWatch.Map("lixo") == "" && WorldWatch.Map(W1) == "SNDST-A-1", "mundo: texto estranho não vira mapa");
        Ok(!WorldWatch.Siblings(W1) && WorldWatch.Siblings(W1 + "1") && !WorldWatch.Siblings(W1 + "0") && !WorldWatch.Siblings(null), "mundo: o anfitrião diz se os mapas são irmãos");
        var seeds = Enumerable.Range(1, 2000).Select(i => WorldWatch.Seed(12345, (ulong)i, 0)).ToList();
        Ok(seeds.Distinct().Count() == 2000 && seeds.All(s => s > 0 && s != 12345) && WorldWatch.Seed(12345, 7, 0) == seeds[6] && WorldWatch.Seed(12345, 7, 1) != seeds[6], "mundo: cada amigo tem a própria semente, sempre válida, e outra se tentar de novo");
    }

    static int Main(string[] args)
    {
        if (args.Length > 2 && args[0].StartsWith("lan-")) { LanTests.Bot(args[0] == "lan-host", args[1], double.Parse(args[2])); return 0; }
        var lan = new System.Threading.Thread(() => LanTests.Run(Ok)); lan.Start(); // espera rede de verdade: corre junto com o resto
        var h = new Hub(); var a = h.Add(1, "Ana"); var b = h.Add(2, "Beto"); var c = h.Add(3, "Caio");
        a.Host(); b.Join(1); c.Join(1); h.Run(3);
        Ok(b.State == SessionState.Joined && c.State == SessionState.Joined, "dois jogadores entram");
        Ok(new[] { a, b, c }.All(s => s.Players.Count == 3), "todos veem os três");
        b.Say("oi"); h.Run(1); Ok(!b.Log.Last().Colony, "conversa do menu fica separada da conversa das centrais");
        Ok(new[] { a, b, c }.All(s => s.Log.Count(l => l.From == "Beto" && l.Text == "oi") == 1), "mensagem chega uma vez para cada um");
        Ok(a.Players[1].LatencyMs >= 0 && b.Players[0].LatencyMs >= 0, "latência medida nos dois sentidos");
        b.SetLocal(Place.Colony, "Toca", true); h.Run(1);
        Ok(new[] { a, b, c }.All(s => { var p = s.Players.Single(x => x.Id == 2); return p.Colony == "Toca" && p.Online && p.Place == Place.Colony; }), "todos veem a colônia do outro");
        Ok(!b.Say("sinal"), "sem ninguém em contato, a mensagem não sai");
        c.SetLocal(Place.Colony, "Vale", false); h.Run(1); int before = b.Log.Count;
        Ok(!c.Say("mudo"), "central desligada não envia");
        c.Receive(1, Codec.Encode(new Msg { Type = MsgType.Ping })); a.Receive(3, Codec.Encode(new Msg { Type = MsgType.Chat, Text = "forjada", Num = 1 })); h.Run(1);
        Ok(b.Log.Count == before, "o anfitrião não repassa conversa de central desligada");
        c.SetLocal(Place.Colony, "Vale", true); h.Run(1); c.Say("agora sim"); h.Run(1);
        Ok(b.Log.Last().Text == "agora sim" && a.Log.Last().Text != "agora sim", "centrais ligadas conversam entre si, e o anfitrião no menu não ouve");
        b.StartMatch(7, true, "X"); a.StartMatch(9, true, "SNDST-A-123-0-0-0|00"); h.Run(1);
        Ok(new[] { a, b, c }.All(s => s.World == "SNDST-A-123-0-0-0|00" && s.FreshMatch), "todos recebem o mundo do anfitrião");
        b.SetWorld("Y"); a.SetWorld("Z|00"); h.Run(1); Ok(new[] { a, b, c }.All(s => s.World == "Z|00"), "só o anfitrião troca o mundo");
        Ok(new[] { a, b, c }.All(s => s.MatchId == 9), "só o anfitrião começa a partida, e ela começa para todos");
        WorldWatchTest();
        a.PeerLeft(3); h.Run(3);
        Ok(c.State == SessionState.Joined && c.MatchId == 9 && a.Players.Count == 3, "quem caiu da lista se reapresenta sozinho");
        h.S.Remove(3); a.PeerLeft(3); h.Run(3);
        Ok(b.Players.Count == 2, "saída é avisada aos demais");
        h.Run(200); Ok(b.State == SessionState.Joined, "sala continua depois de muito tempo");
        b.PeerLeft(1); Ok(b.State == SessionState.Off && b.Problem != "", "saída do anfitrião encerra a sala");

        h = new Hub(); a = h.Add(1, "Ana"); b = h.Add(2, "Beto", "v2"); a.Host(); b.Join(1); h.Run(3);
        Ok(b.State == SessionState.Off && b.Problem.Contains("Versões") && a.Players.Count == 1, "versão diferente é recusada");

        h = new Hub(); a = h.Add(1, "Ana"); a.Host(); for (ulong i = 2; i <= 5; i++) h.Add(i, "J" + i).Join(1); h.Run(3);
        Ok(a.Players.Count == 4 && h.S.Values.Count(s => s.Problem.Contains("cheia")) == 1, "quinto jogador é recusado");

        h = new Hub(); a = h.Add(1, "Ana"); b = h.Add(2, "Beto"); a.Host(); var rnd = new Random(7); h.Drop = () => rnd.Next(2) == 0; b.Join(1); h.Run(60);
        Ok(b.State == SessionState.Joined && a.Players.Count == 2 && a.Log.Count(l => l.Text.Contains("entrou")) == 1, "entra uma vez só, mesmo com metade das mensagens perdidas");

        for (int i = 0; i < 1000; i++) Journal.Add(i < 500 ? "linha " + i : "mesmo erro");
        string rep = Journal.Report("Ana e Toca do Norte", new[] { "Ana", "Toca do Norte" });
        Ok(rep.StartsWith("<nome 1> e <nome 2>") && rep.Contains("linha 499") && rep.Contains("499 vezes") && rep.Split('\n').Length < 410, "o diagnóstico guarda só o fim da história e junta o que se repete");
        rep = Journal.Clean(@"C:\Users\fulano de tal\Documents\x.sav 26.10.20.30:27373 76561198000000123 Anabela Ana, build 744825", new[] { "Ana" });
        Ok(!rep.Contains("fulano") && !rep.Contains("26.10") && !rep.Contains("765611") && rep.Contains("Anabela <nome 1>,") && rep.Contains("744825") && rep.Contains("x.sav"), "e sai sem nome, IP, pasta nem número da Steam: " + rep);

        Journal.Know("Marina <3"); rep = Journal.Report("cabeça", new[] { "Ana" }); Journal.Add("Marina <3 saiu e Marina ‹3 também"); rep = Journal.Report("cabeça", new[] { "Ana" });
        Ok(!rep.Contains("Marina"), "o nome de quem já saiu da sala também não aparece, nem na forma mostrada na tela");
        TuningTest();

        Clock(); Skip();
        LanguageTests.Run(Ok); HostTests.Run(Ok); TradeTests.Run(Ok);

        h = new Hub(); a = h.Add(1, "Ana"); a.Host();
        a.Receive(9, Codec.Encode(new Msg { Type = MsgType.Chat, Text = "intruso" }));
        Ok(!a.Log.Any(l => l.Text.Contains("intruso")), "quem não foi aceito não fala");
        bool crash = false; var good = Codec.Encode(new Msg { Type = MsgType.Hello, Text = "x", Extra = "v1" });
        for (int i = 0; i < 20000; i++)
        {
            byte[] d;
            if (i % 2 == 0) { d = new byte[rnd.Next(80)]; rnd.NextBytes(d); }
            else { d = good.Take(rnd.Next(good.Length + 1)).ToArray(); if (d.Length > 4) d[rnd.Next(4, d.Length)] = (byte)rnd.Next(256); }
            try { a.Receive(9, d); } catch (Exception e) { if (!crash) Console.WriteLine(e); crash = true; }
        }
        Ok(!crash, "dados corrompidos não derrubam a sala");
        lan.Join();
        Console.WriteLine(fails == 0 ? "TUDO CERTO" : fails + " falha(s)");
        return fails;
    }
}
