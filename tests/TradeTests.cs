using System;
using System.Collections.Generic;
using System.Linq;
using Intercolonial.Core;

/// <summary>Uma colônia de mentira: um dicionário no lugar das docas.</summary>
class Shop : IStock
{
    public Dictionary<string, float> Have = new();
    public double TravelTime { get; set; } = 600; public bool Whole;
    public float Count(string t) => Have.TryGetValue(t, out var v) ? v : 0;
    public List<Good> Shelf() => Have.Where(h => h.Value > 0).Select(h => new Good { Tag = h.Key, Amount = h.Value }).ToList();
    public bool Tradable(string t) => t.Length == 1 || t == "Algae";
    public List<Good> Take(List<Good> w)
    {
        if (w.Any(g => Count(g.Tag) < g.Amount)) return null; // como o jogo com itens que não se dividem
        if (Whole) { var all = w.Select(g => new Good { Tag = g.Tag, Amount = Count(g.Tag), Temp = 300 }).ToList(); foreach (var g in w) Have[g.Tag] = 0; return all; }
        foreach (var g in w) Have[g.Tag] -= g.Amount;
        return w.Select(g => new Good { Tag = g.Tag, Amount = g.Amount, Temp = 300, Rot = 5, Germ = "x", Germs = 3 }).ToList();
    }
    public void Put(List<Good> l) { foreach (var g in l) Have[g.Tag] = Count(g.Tag) + g.Amount; }
}

class World
{
    public Hub H = new(); public Dictionary<ulong, (Session s, Shop shop, Trading t)> P = new();
    public List<(ulong who, TradeEvent e)> Events = new();
    ulong next = 100; readonly Random rnd = new(7);
    // Save em grupo, com as mesmas regras do jogo: quem recebe o pedido segura as trocas novas até salvar.
    public Dictionary<ulong, SavePoints> SP = new();
    public class File { public List<ulong> Exact, Points; public byte[] T; public Dictionary<string, float> Have; }
    public Dictionary<ulong, List<File>> Files = new();
    public Func<bool> Fail = () => false; public int GaveUp;
    public void Save(ulong me, bool auto = true)
    {
        var p = P[me]; SP[me].Begin(true, auto);
        var f = new File { T = p.t.Save(), Have = new(p.shop.Have), Points = new(SP[me].Points) };
        f.Exact = SP[me].End(!Fail()); if (f.Exact != null) Files[me].Add(f);
    }
    /// <summary>O anfitrião abre um save e os outros usam Continuar. Diz se todos acharam o mesmo instante.</summary>
    public bool Restore(File host, bool force = false)
    {
        var pick = new Dictionary<ulong, File> { [1] = host }; bool all = true;
        foreach (var id in P.Keys.Where(k => k != 1))
        {
            int i = SavePoints.Best(host.Points, Files[id].Select(f => f.Exact).ToList(), out bool same);
            if (!same) all = false;
            if (i < 0 || !same && !force) return false;
            pick[id] = Files[id][i];
        }
        H.Q.Clear();
        foreach (var (id, f) in pick) { P[id].t.Load(f.T); P[id].shop.Have = new(f.Have); NewPoints(id, new(f.Points)); }
        return all;
    }
    void NewPoints(ulong me, List<ulong> points)
    {
        SP[me] = new(P[me].s, points, () => ++next, (from, d) => P[me].t.Receive(from, P[me].s.NameOf(from), d)); SP[me].GaveUp += () => GaveUp++;
    }
    public World(int n)
    {
        for (ulong i = 1; i <= (ulong)n; i++)
        {
            ulong me = i; var s = H.Add(i, "J" + i); var shop = new Shop(); var t = new Trading(i * 1000, shop, s.SendTrade, () => ++next);
            s.TradeReceived += (from, d) => SP[me].Trade(from, d);
            s.SaveWanted += (p, auto) => SP[me].Want(p, auto);
            Files[me] = new();
            t.Happened += (e, d) => Events.Add((me, e));
            P[i] = (s, shop, t); NewPoints(i, new());
            if (i == 1) s.Host(); else s.Join(1);
        }
        H.Run(3);
        foreach (var p in P.Values) p.s.SetLocal(Place.Colony, "C", true);
        Run(4);
    }
    public void Run(double sec, double game = 0)
    {
        for (int i = 0; i < sec * 10; i++)
        {
            foreach (var (s, _, t) in P.Values) { t.Pump(H.T, s.Players.Where(p => p.Id != s.Players.First(q => P[q.Id].s == s).Id).Select(p => p.Id).ToList(), true); if (game > 0) t.Travel(game / (sec * 10)); }
            foreach (var id in P.Keys) if (rnd.Next(3) == 0) SP[id].Pump(H.T, auto => Save(id, auto));
            H.Run(0.05);
        }
    }
    public float Total(string tag) => P.Values.Sum(p => p.shop.Count(tag));
    public static List<Good> G(string tag, float a) => new() { new Good { Tag = tag, Amount = a } };
    public Deal Last(ulong who) => P[who].t.Deals.Last();
}

static class TradeTests
{
    public static void Run(Action<bool, string> Ok)
    {
        var none = new List<Good>(); var G = World.G;
        var w = new World(3); var a = w.P[2]; var b = w.P[3];
        a.shop.Have["a"] = 500; b.shop.Have["b"] = 100; w.Run(4);
        Ok(a.t.With(3).Shelf.Single().Amount == 100, "o que está na doca do outro aparece para negociar");
        Ok(a.t.Propose(3, "J3", G("a", 600), G("b", 10)) != null, "não dá para oferecer mais do que há na doca");
        Ok(a.t.Propose(3, "J3", G("a", 300), G("b", 40)) == null && a.t.Free("a") == 200 && a.shop.Count("a") == 500, "a oferta reserva, mas a carga continua na doca");
        Ok(a.t.Propose(3, "J3", G("a", 300), G("b", 1)) != null, "a mesma mercadoria não é prometida duas vezes");
        w.Run(1); Ok(w.Last(3).State == DealState.Open && w.Events.Count(e => e == (3, TradeEvent.Offered)) == 1, "a proposta chega uma vez");
        Ok(b.t.Accept(w.Last(3)) == null, "aceitar funciona"); w.Run(1);
        Ok(w.Last(2).State == DealState.Shipping && w.Last(3).State == DealState.Shipping && a.shop.Count("a") == 200 && b.shop.Count("b") == 60, "as duas cargas saem das docas");
        w.Run(2, 500); Ok(a.shop.Count("b") == 0, "antes da hora, nada chega");
        w.Run(2, 200); Ok(a.shop.Count("b") == 40 && b.shop.Count("a") == 300 && w.Events.Count(e => e.e == TradeEvent.Arrived) == 2, "depois de um ciclo, as duas chegam uma vez");
        Ok(!a.t.With(3).Mismatch && !b.t.With(2).Mismatch, "os registros combinam");

        a.t.Propose(3, "J3", G("a", 50), none); w.Run(1); b.t.Accept(w.Last(3)); w.Run(1); w.Run(1, 700);
        Ok(b.shop.Count("a") == 350 && a.shop.Count("a") == 150, "presente, sem nada em troca, funciona");
        a.t.Propose(3, "J3", G("a", 50), G("b", 1)); w.Run(1); b.t.Refuse(w.Last(3)); w.Run(1);
        Ok(w.Last(2).State == DealState.Ended && a.t.Free("a") == 150 && w.Events.Last() == (2, TradeEvent.Refused), "recusa libera a reserva");
        a.t.Propose(3, "J3", G("a", 50), G("b", 1)); w.Run(1); a.t.Refuse(w.Last(2)); b.t.Accept(w.Last(3)); w.Run(1);
        Ok(w.Last(3).State == DealState.Ended && b.shop.Count("b") == 60, "retirar no mesmo instante em que o outro aceita: a carga dele volta");
        a.t.Propose(3, "J3", G("a", 150), G("b", 1)); w.Run(1); a.shop.Have["a"] = 10; b.t.Accept(w.Last(3)); w.Run(1);
        Ok(w.Last(3).State == DealState.Ended && b.shop.Count("b") == 60 && a.shop.Count("a") == 10, "se a mercadoria sumiu da doca, a troca é desfeita sem prejuízo");
        b.t.Propose(2, "J2", G("b", 5), G("a", 5)); w.Run(1); int c = w.P[1].t.Deals.Count; Ok(c == 0, "o anfitrião repassa, mas não entra na troca dos outros");
        a.t.Accept(w.Last(2)); w.Run(1); w.Run(1, 700);

        a.shop.Have["r"] = 3; a.shop.Whole = true; a.t.Propose(3, "J3", G("r", 1), G("b", 2)); w.Run(1); float had = b.shop.Count("b"); b.t.Accept(w.Last(3)); w.Run(1); a.shop.Whole = false;
        Ok(a.shop.Count("r") == 3 && b.shop.Count("b") == had && w.Last(3).State == DealState.Ended, "se a doca entregar mais que o combinado, a troca é desfeita");

        // Um só volta no tempo.
        var old = (a.t.Save(), new Dictionary<string, float>(a.shop.Have));
        a.t.Propose(3, "J3", G("a", 5), G("b", 5)); w.Run(1); b.t.Accept(w.Last(3)); w.Run(1); w.Run(1, 700);
        var good = (a.t.Save(), new Dictionary<string, float>(a.shop.Have));
        a.t.Load(old.Item1); a.shop.Have = old.Item2; w.Run(7);
        Ok(a.t.With(3).Mismatch && b.t.With(2).Mismatch && a.t.Propose(3, "J3", G("a", 1), none) != null, "se só um volta para um save antigo, os dois são avisados e a troca para");
        Ok(!w.P[1].t.With(2).Mismatch, "sem atrapalhar os outros");
        a.t.Load(good.Item1); a.shop.Have = good.Item2; w.Run(7);
        Ok(!a.t.With(3).Mismatch && !b.t.With(2).Mismatch, "com o save certo, volta a valer");

        Chaos(Ok);

        // Lixo vindo da rede.
        var rnd = new Random(3); var real = a.t.Save(); bool crash = false;
        for (int i = 0; i < 20000; i++)
        {
            var d = i % 2 == 0 ? new byte[rnd.Next(60)] : real.Take(rnd.Next(real.Length)).ToArray(); if (i % 2 == 0) rnd.NextBytes(d);
            if (d.Length > 0) d[0] = (byte)rnd.Next(1, 6);
            try { b.t.Receive(2, "x", d); } catch (Exception e) { if (!crash) Console.WriteLine(e); crash = true; }
        }
        Ok(!crash, "mensagens de troca corrompidas não derrubam nada");
    }

    /// <summary>Trocas ao acaso com mensagens perdidas, quedas e saves carregados. No fim, nada pode ter sumido nem dobrado.</summary>
    static void Chaos(Action<bool, string> Ok)
    {
        int bad = 0, stuck = 0, wrong = 0, closed = 0, loads = 0, older = 0, quits = 0;
        {
            var w = new World(2); var g = w.P[2]; w.P[1].shop.Have["a"] = g.shop.Have["b"] = 100; w.Run(4);
            w.Fail = () => true; w.Save(1); w.Run(1);
            Ok(w.SP[1].Points.Count == 0 && !w.SP[2].Waiting, "save que falhou não vira ponto nem é anunciado");
            w.Fail = () => false; w.Save(1); w.Fail = () => true; w.Run(1);
            Ok(w.SP[2].Waiting, "o amigo com o disco cheio segura as trocas e tenta de novo");
            w.P[1].t.Propose(2, "", World.G("a", 10), World.G("b", 10)); w.Run(1); bool held = g.t.Deals.Count == 0; w.Run(14);
            Ok(held && !w.SP[2].Waiting && w.GaveUp == 1 && g.t.Deals.Count == 1 && w.SP[2].Points.Count == 0, "depois de 2 falhas desiste, avisa e as trocas voltam");
            w.Fail = () => false; w.Save(1); w.Run(2); Ok(w.P[1].s.SaveHeard && w.Files[2].Count == 1, "save seguinte dá certo e é confirmado");
            var both = w.Files[1].Last(); g.t.Accept(w.Last(2)); w.Run(2);
            w.H.Drop = () => true; w.Save(1); Ok(!w.P[1].s.SaveHeard, "aviso perdido na saída: quem salvou sabe que não foi confirmado");
            w.H.Drop = () => false; var last = w.Files[1].Last();
            Ok(!w.Restore(last, true), "Continuar avisa que o save em comum é anterior ao do anfitrião"); w.Run(5);
            Ok(g.t.With(1).Mismatch, "e as trocas ficam bloqueadas, sem perder nada em silêncio");
            Ok(w.Restore(both), "o anfitrião abre o save em comum"); w.Run(5);
            Ok(!g.t.With(1).Mismatch && w.Total("a") == 100 && w.Total("b") == 100, "e o comércio volta, com tudo no lugar");
        }
        {
            var w = new World(2); string said = ""; w.P[1].s.Noted += t => said = t; w.P[1].s.PeerLeft(1);
            Ok(w.P[1].s.State == SessionState.Off && said.Contains("Crie outra"), "anfitrião que cai da Steam fecha a sala com aviso");
            w.Run(8); Ok(w.P[2].s.HostQuiet > 6, "e o convidado percebe, para poder entrar de novo");
        }
        for (int seed = 0; seed < 200; seed++)
        {
            var rnd = new Random(seed); var w = new World(4); var ids = w.P.Keys.ToList(); var tags = new[] { "a", "b", "c", "d" };
            foreach (var p in w.P.Values) foreach (var t in tags) p.shop.Have[t] = 1000;
            w.Run(4);
            w.H.Drop = () => rnd.Next(100) < 15; w.Fail = () => rnd.Next(10) < 3;
            for (int step = 0; step < 150; step++)
            {
                ulong me = ids[rnd.Next(4)], other = ids[rnd.Next(4)]; var x = w.P[me];
                switch (rnd.Next(8))
                {
                    case 0: case 1: if (me != other) x.t.Propose(other, "", World.G(tags[rnd.Next(2)], rnd.Next(1, 200)), rnd.Next(4) == 0 ? new() : World.G(tags[2 + rnd.Next(2)], rnd.Next(1, 200))); break;
                    case 2: case 3: case 4: { var d = x.t.Deals.FirstOrDefault(q => !q.Mine && q.State == DealState.Open); if (d != null) x.t.Accept(d); break; }
                    case 5: { var d = x.t.Deals.FirstOrDefault(q => q.State == DealState.Open); if (d != null && rnd.Next(2) == 0) x.t.Refuse(d); break; }
                    case 6: w.Save(me); break;
                    case 7: { var f = w.Files[1].Where(x => x.Exact.Count > 0).ToList(); if (f.Count > 0 && rnd.Next(4) == 0) { if (w.Restore(f[^rnd.Next(1, Math.Min(4, f.Count + 1))])) loads++; else older++; } break; }
                }
                w.Run(rnd.Next(1, 8) * 0.1, rnd.Next(60));
            }
            w.Fail = () => false; w.H.Drop = () => false; w.Run(14); quits += w.GaveUp; w.Run(2, 700); w.Run(8);
            if (tags.Any(t => Math.Abs(w.Total(t) - 4000) > 0.5)) bad++;
            if (w.P.Values.Any(p => p.t.Deals.Any(d => d.State == DealState.Accepted || d.State == DealState.Shipping))) stuck++;
            if (w.P.Values.Any(p => ids.Any(i => p.t.With(i)?.Mismatch == true))) wrong++;
            closed += w.P.Values.Sum(p => p.t.Deals.Count(d => d.Mine && d.Closed));
        }
        Ok(bad == 0, $"200 partidas ao acaso ({closed} trocas, {loads} saves carregados): nada sumiu nem dobrou ({bad})");
        Ok(loads > 200 && older > 20 && quits > 20, $"o ensaio passou por saves sem par ({older}) e por desistências ({quits})");
        Ok(stuck == 0, $"nenhuma carga ficou presa ({stuck})"); Ok(wrong == 0, $"nenhum alarme falso de save diferente ({wrong})");
    }
}
