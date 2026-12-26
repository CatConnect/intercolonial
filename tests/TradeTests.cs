using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Intercolonial.Core;

/// <summary>Uma colônia de mentira: um dicionário no lugar das docas.</summary>
class Shop : IStock
{
    public Dictionary<string, float> Have = new();
    public double TravelTime { get; set; } = 600; public bool Whole;
    public float Count(string t) => Have.TryGetValue(t, out var v) ? v : 0;
    public List<Good> Shelf() => Have.Where(h => h.Value > 0).Select(h => new Good { Tag = h.Key, Amount = h.Value }).ToList();
    public int Sort(string t) => t == "w" ? 1 : t == "g" ? 2 : t == "o" ? 3 : People.Is(t) ? 4 : 0; public int Docks { get; set; } = 7; public float Room = float.MaxValue;
    /// <summary>O que chegou pelos canos e ainda não foi usado.</summary>
    public Dictionary<string, float> Tank = new(); public float Used; public static int Twins;
    public void Drain(float n) { foreach (var k in Tank.Keys.ToList()) { float x = Math.Min(n, Tank[k]); Tank[k] -= x; Used += x; } }
    public bool Tradable(string t) => t.Length == 1 || t == "Algae" || People.Is(t);
    public bool Recall(string t, ulong to) { if (Count(t) < 1) return false; Have.Remove(t); return true; }
    public List<Good> Take(List<Good> w)
    {
        if (w.Any(g => Count(g.Tag) < g.Amount)) return null; // como o jogo com itens que não se dividem
        if (Whole) { var all = w.Select(g => new Good { Tag = g.Tag, Amount = Count(g.Tag), Temp = 300 }).ToList(); foreach (var g in w) Have[g.Tag] = 0; return all; }
        foreach (var g in w) Have[g.Tag] -= g.Amount;
        return w.Select(g => new Good { Tag = g.Tag, Amount = g.Amount, Temp = 300, Rot = 5, Germ = "x", Germs = 3, Data = People.Is(g.Tag) ? new byte[] { 7 } : null }).ToList();
    }
    public List<Good> Return(List<Good> l)
    {
        bool Lost(Good g) => Sort(g.Tag) is 1 or 2 && (Docks & Sort(g.Tag)) == 0; // demoliram a doca dele
        foreach (var g in l) if (!Lost(g)) Have[g.Tag] = Count(g.Tag) + g.Amount;
        return Put(l.Where(Lost).ToList());
    }
    public List<Good> Put(List<Good> l)
    {
        var rest = new List<Good>();
        foreach (var g in l)
        {
            if (Sort(g.Tag) == 4) { if (Count(g.Tag) > 0) Twins++; Have[g.Tag] = 1; continue; }
            if (Sort(g.Tag) is 0 or 3) { Have[g.Tag] = Count(g.Tag) + g.Amount; continue; }
            float n = (Docks & Sort(g.Tag)) == 0 ? 0 : Math.Min(g.Amount, Room - Tank.Values.Sum()); if (n > 0) Tank[g.Tag] = Tank.GetValueOrDefault(g.Tag) + n;
            if (g.Amount - Math.Max(0, n) > 0.0005f) rest.Add(new Good { Tag = g.Tag, Amount = g.Amount - Math.Max(0, n), Temp = g.Temp });
        }
        return rest;
    }
}

class World
{
    public Hub H = new(); public Dictionary<ulong, (Session s, Shop shop, Trading t)> P = new();
    public List<(ulong who, TradeEvent e)> Events = new();
    /// <summary>Centrais sem energia.</summary>
    public HashSet<ulong> Off = new();
    public static ulong From = 100; ulong next = From; readonly Random rnd = new(7);
    // Save em grupo, com as mesmas regras do jogo: quem recebe o pedido segura as trocas novas até salvar.
    public Dictionary<ulong, SavePoints> SP = new();
    public class Snap { public List<ulong> Exact, Points; public byte[] T; public Dictionary<string, float> Have; }
    public Dictionary<ulong, List<Snap>> Files = new();
    public Func<bool> Fail = () => false; public int GaveUp;
    public void Save(ulong me, bool auto = true)
    {
        var p = P[me]; SP[me].Begin(true, auto);
        var f = new Snap { T = p.t.Save(), Have = new(p.shop.Have), Points = new(SP[me].Points) };
        f.Exact = SP[me].End(!Fail()); if (f.Exact != null) Files[me].Add(f);
    }
    /// <summary>O anfitrião abre um save e os outros usam Continuar. Diz se todos acharam o mesmo instante.</summary>
    public bool Restore(Snap host, bool force = false)
    {
        var pick = new Dictionary<ulong, Snap> { [1] = host }; bool all = true;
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
            P[i] = (s, shop, t); Listen(i); NewPoints(i, new());
            if (i == 1) s.Host(); else s.Join(1);
        }
        H.Run(3);
        foreach (var p in P.Values) p.s.SetLocal(Place.Colony, "C", true);
        Run(4);
    }
    public void Listen(ulong me) { P[me].t.Happened += (e, d) => Events.Add((me, e)); P[me].t.ContractNews += (e, c) => News.Add((me, e)); P[me].t.Sought += p => Heard.Add((me, p.Player)); }
    public List<(ulong who, TradeEvent e)> News = new(); public List<(ulong who, ulong from)> Heard = new();
    public void Run(double sec, double game = 0)
    {
        for (int i = 0; i < sec * 10; i++)
        {
            foreach (var (s, _, t) in P.Values) { t.Pump(H.T, s.Players.Where(p => P.TryGetValue(p.Id, out var him) && him.s != s).Select(p => p.Id).ToList(), !Off.Contains(P.First(q => q.Value.s == s).Key)); if (game > 0) t.Travel(game / (sec * 10)); }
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
        Ok(a.t.With(3).CanSettle && !b.t.With(2).CanSettle && b.t.With(2).Behind, "só quem voltou no tempo pode acertar as contas");
        Ok(a.t.With(3).Owed.Values.Single().Give.Single().Tag == "a" && a.t.With(3).Owed.Values.Single().Get.Single().Tag == "b", "e ele vê o que recebe e o que entrega");
        a.t.Load(good.Item1); a.shop.Have = good.Item2; w.Run(7);
        Ok(!a.t.With(3).Mismatch && !b.t.With(2).Mismatch, "com o save certo, volta a valer");

        // O jogo de um fechou: ele acerta as contas e segue, sem ninguém recarregar.
        a.t.Load(old.Item1); a.shop.Have = new(old.Item2); w.Run(7); float ta = w.Total("a"), tb = w.Total("b"); int arrived = w.Events.Count(e => e.e == TradeEvent.Arrived);
        Ok(a.t.Settle(3) == null, "acertar as contas funciona"); w.Run(7, 700);
        Ok(!a.t.With(3).Mismatch && !b.t.With(2).Mismatch && a.shop.Count("a") == good.Item2["a"] && a.shop.Count("b") == good.Item2["b"], "e a colônia fica como estaria sem a queda");
        { a.shop.Have["a"] += 5; var no = a.t.Propose(3, "J3", G("a", 1), none); Ok(no == null, "e volta a negociar"); } w.Run(1); a.t.Refuse(w.Last(2)); w.Run(1);
        a.t.Load(old.Item1); a.shop.Have = new() { ["b"] = 3 }; w.Run(7); a.t.Settle(3); w.Run(7, 700);
        Ok(!a.t.With(3).Mismatch && !b.t.With(2).Mismatch && a.shop.Count("b") == 8, "sem ter como pagar, recebe a carga e segue do mesmo jeito");

        // Aceitou, a confirmação se perdeu e o outro foi embora de vez.
        a.shop.Have["a"] = 100; b.shop.Have["b"] = 100; w.Run(4);
        a.t.Propose(3, "J3", G("a", 10), G("b", 10)); w.Run(1); w.H.Drop = () => true; b.t.Accept(w.Last(3)); w.H.Drop = () => false;
        b.t.Abandon(w.Last(3)); Ok(w.Last(3).State == DealState.Accepted, "com o outro na sala, a carga aceita não volta");
        a.t.Load(null); { ulong nx = 900000; w.P[2] = a = (a.s, a.shop, new Trading(7777, a.shop, a.s.SendTrade, () => ++nx)); w.Listen(2); } w.Run(8);
        b.t.Abandon(w.Last(3)); Ok(w.Last(3).State == DealState.Ended && b.shop.Count("b") == 100, "com a colônia dele fora da sala, a carga volta para a doca");

        Repeating(Ok); Radio(Ok); Social(Ok); Fixes(Ok); Travels(Ok); Chances(Ok); Pipes(Ok); Stories(Ok); Proxies(Ok); NeighborTests.Run(Ok);
        Many(Ok);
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

    static void Repeating(Action<bool, string> Ok)
    {
        var none = new List<Good>(); var G = World.G; var w = new World(3); var a = w.P[2]; var b = w.P[3];
        a.shop.Have["a"] = 1000; b.shop.Have["b"] = 1000; w.Run(4);
        a.t.Propose(3, "J3", G("a", 100), G("b", 10), 3); w.Run(1); Ok(w.Last(3).Repeat == 3, "quem recebe a proposta vê quantas vezes se repete");
        b.t.Accept(w.Last(3)); w.Run(1); Ok(a.t.Contracts.Single().Left == 2 && b.t.Contracts.Single().Left == 2 && !b.t.Contracts.Single().Mine, "aceitar uma vez cria o contrato nos dois");
        w.Run(2, 300); Ok(b.shop.Count("b") == 990, "a próxima remessa espera a anterior chegar");
        w.Events.Clear(); w.Run(5, 400); w.Run(4); Ok(a.shop.Count("a") == 800 && b.shop.Count("b") == 980, "e sai sozinha");
        w.Run(10, 1300); w.Run(10, 1300);
        Ok(a.shop.Count("a") == 700 && b.shop.Count("a") == 300 && a.shop.Count("b") == 30 && a.t.Contracts.Count + b.t.Contracts.Count == 0, "três remessas, nem uma a mais");
        Ok(w.News.Count(n => n.e == TradeEvent.Finished) == 2 && !w.Events.Any(e => e.e is TradeEvent.Offered or TradeEvent.Closed), "avisa só no fim, sem um aviso por remessa");

        a.t.Propose(3, "J3", G("a", 100), G("b", 10), Contract.Forever); w.Run(1); b.t.Accept(w.Last(3)); for (int i = 0; i < 4; i++) w.Run(7, 700);
        Ok(a.shop.Count("a") <= 400 && a.t.Contracts.Single().Left == Contract.Forever, "contínuo segue sem contar");
        w.News.Clear(); b.shop.Have["b"] = 4; for (int i = 0; i < 4; i++) w.Run(7, 700); float at = a.shop.Count("a");
        Ok(w.News.Count == 1 && w.News[0] == (3, TradeEvent.Stalled) && b.t.Contracts.Single().Lack && b.shop.Count("b") == 4, "faltou mercadoria: o contrato espera e avisa uma vez só");
        b.shop.Have["b"] = 500; w.Run(8); Ok(a.shop.Count("a") == at - 100 && !b.t.Contracts.Single().Lack, "chegou mercadoria: continua sozinho");
        w.Run(7, 700); a.shop.Have["a"] = 0; w.Run(7, 700); float bb = b.shop.Count("b"); w.Run(7, 700); w.Run(7, 700); Ok(a.t.Contracts.Single().Lack && b.shop.Count("b") == bb, "falta de quem propôs: nada é cobrado do outro");
        a.shop.Have["a"] = 500;
        var file = (a.t.Save(), new Dictionary<string, float>(a.shop.Have)); a.t.Load(file.Item1); Ok(a.t.Contracts.Single().Give.Single().Amount == 100, "o contrato fica no save");
        w.H.Drop = () => true; a.t.EndContract(a.t.Contracts[0]); w.H.Drop = () => false; w.News.Clear(); w.Run(7);
        Ok(b.t.Contracts.Count == 0 && w.News.Contains((3, TradeEvent.Ended)), "encerrar vale para os dois, mesmo se o aviso se perder");
        w.Run(7, 700); a.shop.Have["a"] = 1000; b.shop.Have["b"] = 1000; w.Run(4); a.t.Propose(3, "J3", G("a", 1), none, 2); w.Run(1); b.t.Accept(w.Last(3)); w.Run(1);
        b.t.EndContract(b.t.Contracts[0]); w.Run(1); Ok(a.t.Contracts.Count == 0 && a.shop.Count("a") == 999, "quem recebeu a proposta também encerra, e o que saiu vale");

        // Um volta para antes do contrato; ao acertar as contas, ele volta junto.
        w.Run(7, 700); file = (b.t.Save(), new(b.shop.Have)); a.t.Propose(3, "J3", G("a", 10), G("b", 10), 5); w.Run(1); b.t.Accept(w.Last(3)); for (int i = 0; i < 3; i++) w.Run(7, 700);
        int left = a.t.Contracts.Single().Left; b.t.Load(file.Item1); b.shop.Have = new(file.Item2); w.Run(7); b.t.Settle(2); w.Run(4);
        Ok(left < 4 && b.t.Contracts.Single().Left == a.t.Contracts.Single().Left && !a.t.With(3).Mismatch, "acertar contas refaz também o contrato, no ponto certo");
        for (int i = 0; i < 8; i++) w.Run(7, 700); Ok(Math.Abs(w.Total("b") - 1000 - 0) < 200 && a.t.Contracts.Count + b.t.Contracts.Count == 0, "e ele termina");

        // A última remessa fecha depois de muitas propostas desfeitas: continua no registro e chega.
        w = new World(3); a = w.P[2]; b = w.P[3]; a.shop.Have["a"] = 1000; b.shop.Have["b"] = 10; w.Run(4); a.t.Propose(3, "J3", G("a", 100), G("b", 10), 2); w.Run(1); b.t.Accept(w.Last(3)); w.Run(7, 700); w.Run(4);
        for (int i = 0; i < 35; i++) { a.t.Propose(3, "J3", G("a", 1), none); a.t.Refuse(a.t.Deals.Last(d => d.State == DealState.Open && d.Contract == 0)); }
        b.shop.Have["b"] = 10; w.Run(4); w.Run(7, 700);
        Ok(a.shop.Count("a") == 800 && b.shop.Count("a") == 200 && a.shop.Count("b") == 20 && !a.t.With(3).Mismatch && !b.t.With(2).Mismatch, "a última remessa não some do registro");

        // Um jogo adulterado não apressa um contrato: o ritmo vale também para quem recebe.
        w = new World(3); a = w.P[2]; b = w.P[3]; a.shop.Have["a"] = 1000; b.shop.Have["b"] = 1000; w.Run(4); a.t.Propose(3, "J3", G("a", 1), G("b", 100), Contract.Forever); w.Run(1); b.t.Accept(w.Last(3)); w.Run(1);
        for (int i = 0; i < 8; i++) { foreach (var c in a.t.Contracts) c.Wait = 0; w.Run(4); }
        Ok(b.shop.Count("b") == 900, "contrato apressado não esvazia a doca do outro");

        // Quem voltou pagou só um quarto. Se depois o outro voltar, só devolve essa parte.
        w = new World(3); a = w.P[2]; b = w.P[3]; a.shop.Have["a"] = 100; b.shop.Have["b"] = 100; w.Run(4); var fa = (a.t.Save(), new Dictionary<string, float>(a.shop.Have)); var fb = b.t.Save();
        a.t.Propose(3, "J3", G("a", 100), G("b", 100)); w.Run(1); b.t.Accept(w.Last(3)); w.Run(8, 700);
        b.t.Load(fb); b.shop.Have = new() { ["b"] = 25 }; w.Run(7); b.t.Settle(2); w.Run(7, 700);
        a.t.Load(fa.Item1); a.shop.Have = new(fa.Item2); w.Run(7); var owed = a.t.With(3).Owed.Values.Single();
        Ok(owed.Give.Sum(g => g.Amount) is > 24.9f and < 25.1f && owed.Get.Sum(g => g.Amount) == 25 && a.t.Settle(3) == null, "quem não teve culpa só paga pela parte que recebe de novo");

        // Registro cheio da 0.5, sem o começo: não é volta no tempo.
        byte[] Old(ulong me, ulong other, int from, int to, int fill)
        {
            var m = new MemoryStream(); using var o = new BinaryWriter(m); o.Write((byte)1); o.Write(me); o.Write(fill + to - from);
            void D(ulong id, ulong col) { o.Write(id); o.Write(col); o.Write("X"); o.Write(true); o.Write((byte)3); o.Write(0d); o.Write(600d); o.Write((byte)0); o.Write((byte)0); }
            for (int i = from; i < to; i++) D((ulong)i, other); for (int i = 0; i < fill; i++) D((ulong)(5000 + i), 99);
            o.Flush(); return m.ToArray();
        }
        w = new World(3); a = w.P[2]; b = w.P[3]; a.t.Load(Old(7001, 7002, 1, 61, 0)); b.t.Load(Old(7002, 7001, 31, 61, 270)); w.Run(8);
        Ok(!a.t.With(3).Mismatch && !b.t.With(2).Mismatch, "save cheio da 0.5 não vira conta a acertar"); b.t.Load(b.t.Save()); w.Run(8); Ok(!b.t.With(2).Mismatch, "nem depois de salvar de novo");
        a = w.P[2]; b.shop.Have["b"] = 50; w.Run(4); var before = b.t.Save(); b.t.Propose(2, "J2", G("b", 5), none); w.Run(1); a.t.Accept(w.Last(2)); w.Run(8); b.t.Load(before); w.Run(8);
        Ok(b.t.With(2).Missing.Count == 1, "mas uma volta no tempo de verdade continua sendo percebida");

        var v1 = new MemoryStream(); using (var o = new BinaryWriter(v1)) { o.Write((byte)1); o.Write(5UL); o.Write(1); o.Write(9UL); o.Write(6UL); o.Write("X"); o.Write(true); o.Write((byte)3); o.Write(0d); o.Write(600d); o.Write((byte)0); o.Write((byte)0); }
        a.t.Load(v1.ToArray()); Ok(a.t.Colony == 5 && a.t.Deals.Single().Repeat == 1 && a.t.Contracts.Count == 0, "o save da 0.5 abre");
        // Gravados pela 0.9.0 de verdade, dos dois lados: contrato, procurador, caixa-surpresa a caminho e pedido no rádio.
        {
            var o = new World(3); var x = o.P[2]; var y = o.P[3]; x.t.Load(Convert.FromBase64String("AtAHAAAAAAAAAwAAAGUAAAAAAAAAuAsAAAAAAAADQmlhAQIAAAAAAMCCQAAAAAAAwIJAAQFhAABIQgAAlkMAAKBAAXgDAAAAAQFiAACgQQAAlkMAAKBAAXgDAAAABQAAAAAAAAAAAAAAAAAAAAAAAAAAAIA/AAAAAAAAAABmAAAAAAAAALgLAAAAAAAAA0JpYQEDAAAAAAAAAAAAAAAAAAAAAAEBYQAAyEIAAJZDAACgQAF4AwAAAAABAAAAZQAAAAAAAAAAAAAAAAAAAAAAgD8AAAAAAgAAAGcAAAAAAAAAuAsAAAAAAAADQmlhAQMAAAAAAAAAAAAAAAAAAAAAAQFjAAAgQQAAlkMAAKBAAXgDAAAAAAEAAAAAAAAAAAAAAAAAAAAAAAAAAACAPwACb2kBAAAAAAABAAAAZQAAAAAAAAC4CwAAAAAAAANCaWEBBAAAAAAAAAAAwIJAAQFhAABIQgAAAAAAAIC/AAAAAAABAWIAAKBBAAAAAAAAgL8AAAAAAAFoAAAAAAAAAAEBZAAAoEAAAAAAAACAvwAAAAAAAQFhAADgQAAAAAAAAIC/AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")); y.t.Load(Convert.FromBase64String("ArgLAAAAAAAAAwAAAGUAAAAAAAAA0AcAAAAAAAACSjIAAgAAAAAAwIJAAAAAAADAgkABAWIAAKBBAACWQwAAoEABeAMAAAABAWEAAEhCAACWQwAAoEABeAMAAAAFAAAAAAAAAAAAAAAAAAAAAAAAAAAAgD8AAAAAAAAAAGYAAAAAAAAA0AcAAAAAAAACSjIAAwAAAAAAAAAAAAAAAAAAAAAAAQFhAADIQgAAlkMAAKBAAXgDAAAAAQAAAGUAAAAAAAAAAAAAAAAAAAAAAIA/AAAAAAIAAABnAAAAAAAAANAHAAAAAAAAAkoyAAIAAAAAAMCCQAAAAAAAwIJAAAEBYwAAIEEAAJZDAACgQAF4AwAAAAEAAAAAAAAAAAAAAAAAAAAAAAAAAACAPwACb2kBAAAAAAABAAAAZQAAAAAAAADQBwAAAAAAAAJKMgAEAAAAAAAAAADAgkABAWIAAKBBAAAAAAAAgL8AAAAAAAEBYQAASEIAAAAAAACAvwAAAAAAAAAAAAAAAAAAAAEAAABlAAAAAAAAANAHAAAAAAAAAkoyAgAAAAAAAAAAAAAAAMCCQAABAWIAAKBBAAAAAAAAgL8AAAAAAAEBYQAAyEIAAJZDAACgQAF4AwAAAAAAAAAAAAA="));
            Ok(x.t.Deals.Count == 3 && x.t.Contracts.Single().Left == 4 && x.t.MyRequest != null && y.t.Proxies.Single().Trips == 2, "o save da 0.9 abre"); o.Run(8); o.Run(4, 700);
            Ok(!x.t.With(3).Mismatch && !y.t.With(2).Mismatch && x.shop.Count("b") >= 20 && y.shop.Count("c") == 10, "e a partida segue de onde parou"); var again = x.t.Save(); x.t.Load(again); Ok(x.t.Save().SequenceEqual(again), "gravado de novo, no formato novo, sem mudar nada");
        }
    }

    static void Proxies(Action<bool, string> Ok)
    {
        var none = new List<Good>(); var G = World.G; var w = new World(3); var a = w.P[2]; var b = w.P[3]; var C = 0;
        float All(string t) => a.shop.Count(t) + b.shop.Count(t) + b.t.Proxies.Sum(x => x.Held.Concat(x.Owed).Where(g => g.Tag == t).Sum(g => g.Amount)) + new[] { a.t, b.t }.Sum(t2 => t2.Deals.Where(d => d.State == DealState.Shipping).Sum(d => d.Get.Where(g => g.Tag == t).Sum(g => g.Amount)));
        void Start(int times, float gb = 10, float hb = 500) { w = new World(3); a = w.P[2]; b = w.P[3]; a.shop.Have["a"] = 1000; b.shop.Have["b"] = hb; w.Run(4); a.t.Propose(3, "J3", G("a", 100), G("b", gb), times); w.Run(1); b.t.Accept(w.Last(3)); w.Run(5, 610); C = b.t.Contracts[0].Left; }
        // Quem saiu: o jogo dele parado, os outros seguem.
        void Without(double sec, double game) { var gone = w.P[2]; w.P.Remove(2); w.H.S.Remove(2); foreach (var p in w.P.Values) p.s.PeerLeft(2); w.Run(sec, game); w.P[2] = gone; w.H.S[2] = gone.s; gone.s.Join(1); w.H.Run(3); gone.s.SetLocal(Place.Colony, "C", false); gone.s.SetLocal(Place.Colony, "C", true); }

        Start(Contract.Forever); Ok(a.t.CanEntrust(a.t.Contracts[0]) >= 7 && a.t.Entrust(a.t.Contracts[0], 5) == null, "dá para deixar mercadoria com o procurador"); w.Run(2);
        Ok(a.t.Entrusted(a.t.Contracts[0]) == 5 && b.t.Proxies.Single().Held.Single().Amount == 500 && All("a") == 1000, "ela fica guardada na outra colônia"); Ok(a.t.Entrust(a.t.Contracts[0], 1) != null, "uma vez só");
        a.t.Load(a.t.Save()); b.t.Load(b.t.Save()); float Sailing(Trading t, string g) => t.Deals.Where(d => d.State == DealState.Shipping).Sum(d => d.Get.Where(x => x.Tag == g).Sum(x => x.Amount)); // já estava a caminho
        float before = b.shop.Count("a") + Sailing(b.t, "a"), paid = b.shop.Count("b");
        Without(20, 2000); Ok(b.shop.Count("a") == before + 300 && b.shop.Count("b") == paid - 30, $"com ele fora, as remessas seguem no mesmo ritmo ({b.shop.Count("a") - before} kg)");
        float had = a.shop.Count("a"), got = a.shop.Count("b") + Sailing(a.t, "b"); w.Run(8, 40);
        Ok(b.t.Proxies.Count == 0 && a.shop.Count("b") + Sailing(a.t, "b") - got is 30 or 40 && a.shop.Count("a") - had is 200 or 100 && a.t.Entrusted(a.t.Contracts[0]) == 0, "na volta ele recebe a parte dele e a sobra"); Ok(All("a") == 1000 && All("b") == 500, "sem perder nem criar um quilo");
        w.Run(20, 1300); Ok(!a.t.With(3).Mismatch && a.shop.Count("b") > got + 30, "e o contrato continua como antes");

        Start(4); int left = a.t.Contracts[0].Left; a.t.Entrust(a.t.Contracts[0], left); w.Run(2); Without(30, 6000); w.Run(8, 40);
        Ok(b.t.Proxies.Count == 0 && a.t.Contracts.Count == 0 && b.t.Contracts.Count == 0 && a.shop.Count("b") == 40 && b.shop.Count("a") == 400, "contrato com número certo termina com o procurador");
        Start(Contract.Forever); a.t.Entrust(a.t.Contracts[0], 3); w.Run(2); b.t.EndContract(b.t.Contracts[0]); w.Run(8, 60); Ok(b.t.Proxies.Count == 0 && a.t.Contracts.Count == 0 && All("a") == 1000 && b.shop.Count("a") + a.shop.Count("a") == 1000, "contrato encerrado: a mercadoria volta");
        Start(Contract.Forever); b.shop.Have["b"] = 10; a.t.Entrust(a.t.Contracts[0], 3); w.Run(2); Without(20, 3000); w.Run(8, 40); Ok(b.shop.Count("b") == 0 && All("a") == 1000 && a.shop.Count("a") + b.shop.Count("a") == 1000, "quem ficou sem ter com que pagar não leva de graça");

        // Muitas trocas depois de deixar a carga, o registro dela ainda existe, e as contas são aceitas.
        Start(Contract.Forever); a.shop.Have["a"] = b.shop.Have["b"] = 50000; a.t.Entrust(a.t.Contracts[0], 3); w.Run(2); for (int i = 0; i < 330; i++) w.Run(4, 610);
        Ok(a.t.Deals.Count > 290 && a.t.Entrusted(a.t.Contracts[0]) == 3, "o histórico não apaga o que está com o procurador"); Without(20, 1300); w.Run(8, 40); Ok(b.t.Proxies.Count == 0 && a.t.Entrusted(a.t.Contracts[0]) == 0, "e ele presta contas mesmo assim");
        // Cargas grandes: juntas passam do limite de uma troca só.
        foreach (int each in new[] { 4500, 9000 })
        {
            Start(Contract.Forever, each, 100000);
            a.t.Entrust(a.t.Contracts[0], 5); w.Run(2); var old = a.t.Save(); var hv = new Dictionary<string, float>(a.shop.Have); Without(20, 6000); w.Run(8, 40);
            Ok(b.t.Proxies.Count == 0 && a.shop.Count("b") >= 5 * each, $"o procurador entrega cargas grandes ({each} kg por remessa)");
            a.t.Load(old); a.shop.Have = hv; w.Run(8, 1); for (int i = 0; i < 6 && a.t.With(3).CanSettle; i++) { a.t.Settle(3); w.Run(8, 40); } Ok(!a.t.With(3).Mismatch && a.shop.Count("b") >= 5 * each, "e dá para acertar depois de voltar um save");
        }
        Start(8); Ok(a.t.Entrust(a.t.Contracts[0], 3) == null, "contrato com número certo aceita um procurador"); w.Run(2); Ok(b.t.ProxyTaken(b.t.Contracts[0]) && b.t.Entrust(b.t.Contracts[0], 3) != null, "e só um: dois passariam do combinado");
        Start(8); a.t.Entrust(a.t.Contracts[0], 3); b.t.Entrust(b.t.Contracts[0], 3); w.Run(4); Ok(a.t.Proxies.Count + b.t.Proxies.Count == 1, "mesmo se os dois apertarem juntos");
        Start(Contract.Forever); a.t.Entrust(a.t.Contracts[0], 3); w.Run(2); for (int i = 0; i < 15; i++) { b.t.Pump(w.H.T + i * 0.2, new List<ulong>(), true); b.t.Travel(0.2); } w.Run(8, 10); Ok(b.t.Proxies.Count == 1, "um tropeço na conexão não desfaz o procurador");

        // Quem ficou volta um save de antes da prestação de contas.
        Start(Contract.Forever); a.t.Entrust(a.t.Contracts[0], 4); w.Run(2); var early = b.t.Save(); var goods = new Dictionary<string, float>(b.shop.Have); Without(20, 2000); w.Run(8, 40); float ab = a.shop.Count("b"), aa = a.shop.Count("a"), ba = b.shop.Count("a"), bb = b.shop.Count("b");
        b.t.Load(early); b.shop.Have = goods; w.Run(8, 1); Ok(b.t.With(2).Mismatch, "save antigo de quem ficou é percebido"); Ok(b.t.Settle(2) == null, "e dá para acertar"); w.Run(8, 700); while (b.t.With(2).CanSettle) { b.t.Settle(2); w.Run(8, 700); }
        Ok(!b.t.With(2).Mismatch && b.t.Proxies.Count == 0 && a.shop.Count("a") + b.shop.Count("a") <= 1000.01f && a.shop.Count("b") + b.shop.Count("b") <= 500.01f, $"o acerto refaz as remessas do procurador ({a.shop.Count("a") + b.shop.Count("a")}, {a.shop.Count("b") + b.shop.Count("b")})");
        var rnd = new Random(3); bool fine = true;
        for (int round = 0; round < 12; round++)
        {
            Start(rnd.Next(2) == 0 ? Contract.Forever : rnd.Next(3, 12)); b.shop.Have["b"] = rnd.Next(20, 90); float ta = All("a"), tb = All("b"); w.H.Drop = () => rnd.Next(8) == 0;
            for (int i = 0; i < 4 && a.t.Contracts.Count > 0; i++) { a.t.Entrust(a.t.Contracts[0], Math.Max(1, rnd.Next(a.t.CanEntrust(a.t.Contracts[0]) + 1))); w.Run(rnd.Next(1, 6), rnd.Next(300)); Without(12, rnd.Next(4000)); if (rnd.Next(2) == 0) { b.t.Load(b.t.Save()); a.t.Load(a.t.Save()); } w.Run(rnd.Next(4, 12), rnd.Next(900)); }
            w.H.Drop = () => false; w.Run(20, 100); w.Run(5, 700);
            if (Math.Abs(All("a") - ta) > 0.01f || Math.Abs(All("b") - tb) > 0.01f || b.t.With(2)?.Mismatch != false) { fine = false; Console.WriteLine($"  rodada {round}: a {All("a")}/{ta} b {All("b")}/{tb}"); }
        }
        Ok(fine, "doze partidas com idas e vindas, mensagens perdidas e saves: nada some nem nasce");
    }

    static void Stories(Action<bool, string> Ok)
    {
        var none = new List<Good>(); var G = World.G; var w = new World(4); var a = w.P[2]; var b = w.P[3]; var c = w.P[4]; int calls = 0, hails = 0; b.t.Called += p => { if (p.Sos != null) calls++; }; b.t.Hailed += (_, v) => { if (v.Uid == 7 && v.Name == "Meep") hails++; };
        b.shop.Have["a"] = 100; c.shop.Have["a"] = 100; a.shop.Have["b"] = 50; w.Run(4);
        Ok(b.t.Rescue(2, "", G("a", 10)) != null, "socorro só para quem pediu"); a.t.CallSos(1); w.Run(4); Ok(b.t.With(2).Sos.Need == 1 && calls == 1, "o pedido de socorro chega a todos");
        b.t.Rescue(2, "J2", G("a", 40)); c.t.Rescue(2, "J2", G("a", 40)); w.Run(1); w.Run(2, 10);
        Ok(a.shop.Count("a") == 40 && b.shop.Count("a") + c.shop.Count("a") == 160 && a.t.MySos == null, "a primeira ajuda chega em instantes, e só ela"); w.Run(8);
        Ok(b.t.With(2).Sos == null && a.t.CallSos(1) != null, "depois, o rádio de emergência descansa"); a.t.Load(a.t.Save()); Ok(a.t.CallSos(2) != null, "mesmo carregando o save"); w.Run(10, 6100); Ok(a.t.CallSos(2) == null, "e volta a funcionar"); a.t.StopSos(); w.Run(4);
        Ok(b.t.Propose(2, "J2", G("a", 5), G("b", 1), 1, "", true) != null && b.t.Propose(2, "J2", G("w", 5), none, 1, "", true) != null && b.t.Propose(2, "J2", G("a", 5), none, 1, "para você " + new string('x', 200), true) == null, "caixa-surpresa é só presente"); w.Run(2);
        var d = w.Last(2); Ok(d.Surprise && d.Note.StartsWith("para você") && d.Note.Length <= Trading.MaxNote, "e leva um bilhete"); a.t.Refuse(d); w.Run(2); Ok(b.t.Deals.Last().State == DealState.Ended && b.shop.Count("a") + c.shop.Count("a") == 160, "pode ser recusada");
        b.shop.Have["o"] = 1; Ok(b.t.Propose(2, "J2", G("o", 1), none, 3) != null && b.t.Propose(2, "J2", G("o", 1), none) == null, "obra de arte não se repete"); w.Run(2); a.t.Accept(w.Last(2)); w.Run(7, 700); Ok(a.shop.Count("o") == 1 && b.shop.Count("o") == 0, "e muda de dono");
        a.t.Hail(0, new Voice { Uid = 7, Name = "Meep" }); w.Run(1); Ok(hails == 1, "o papo no rádio chega aos outros");
    }

    static void Pipes(Action<bool, string> Ok)
    {
        var none = new List<Good>(); var G = World.G; var w = new World(3); var a = w.P[2]; var b = w.P[3];
        a.shop.Have["w"] = 60000; a.shop.Docks = 1; b.shop.Docks = 0; b.shop.Have["g"] = 100; b.shop.Have["b"] = 1000; w.Run(8);
        Ok(a.t.Propose(3, "", G("w", 10), none).Contains("não tem Doca de Líquidos") && a.t.Propose(3, "", none, G("g", 10)).Contains("construa uma Doca de Gases") && a.t.Seek(G("g", 1), none).Contains("Gases"), "líquido e gás só para quem tem a doca");
        b.shop.Docks = 1; b.shop.Room = 500; w.Run(8); a.t.Propose(3, "J3", G("w", 800), G("b", 10)); w.Run(1); b.shop.Docks = 0; Ok(b.t.Accept(w.Last(3)).Contains("Líquidos"), "nem aceitar sem ter onde guardar"); b.shop.Docks = 1; b.t.Accept(w.Last(3)); w.Run(7, 700);
        var d = b.t.Deals.Single(); Ok(d.State == DealState.Done && b.shop.Tank["w"] == 500 && d.Rest.Single().Amount == 300, "o que não cabe espera");
        b.t.Load(b.t.Save()); b.shop.Drain(200); w.Run(1, 6); Ok(b.shop.Tank["w"] == 500 && b.t.Deals.Single().Rest.Single().Amount == 100, "e entra conforme o tanque esvazia, mesmo depois de carregar o save");
        b.shop.Drain(500); w.Run(1, 6); Ok(b.t.Deals.Single().Rest == null && b.shop.Used + b.shop.Tank["w"] == 800, "até o último quilo");

        // Demoliu a doca com a carga já aceita: ela espera por outra doca, sem sumir.
        foreach (bool alone in new[] { true, false })
        {
            w = new World(3); a = w.P[2]; b = w.P[3]; b.shop.Have["w"] = 500; a.shop.Have["b"] = 9; w.Run(4);
            a.t.Propose(3, "J3", G("b", 5), G("w", 500)); w.Run(1); d = w.Last(3); w.H.Drop = () => true; b.t.Accept(d); Ok(b.shop.Count("w") == 0, "a carga aceita sai do tanque"); b.shop.Docks = 0;
            if (alone) { b.t.Pump(1e6, new ulong[0], true); b.t.Abandon(d); w.H.Drop = () => false; } else { a.shop.Have["b"] = 0; w.H.Drop = () => false; w.Run(8); }
            for (int i = 0; i < 40; i++) { b.t.Deals.Insert(0, new Deal { State = DealState.Ended }); } b.t.Seek(G("a", 1), none); b.t.Load(b.t.Save());
            d = b.t.Deals.Single(x => x.Rest != null); Ok(d.State == DealState.Ended && d.Rest.Single().Amount == 500, "doca demolida com a carga aceita: ela espera"); b.shop.Docks = 1; b.t.Travel(6); Ok(b.shop.Tank["w"] == 500 && b.t.Deals.All(x => x.Rest == null), "e volta quando há outra doca");
        }
        w = new World(3); a = w.P[2]; b = w.P[3]; a.shop.Have["w"] = 5000; w.Run(4); a.t.Propose(3, "J3", G("w", 10), none, Contract.Forever); w.Run(2); b.t.Accept(w.Last(3)); w.Run(2); b.shop.Docks = 0; w.Run(8, 700);
        Ok(a.t.Contracts[0].Why.Contains("Líquidos") && (b.t.Contracts[0].Why.Contains("construa") || b.t.Contracts[0].There == 3), "o contrato diz que falta a doca"); b.shop.Docks = 1; w.Run(8, 700); Ok(!a.t.Contracts[0].Lack && a.t.Contracts[0].Why == "", "e continua quando ela existe");
        int said = 0; b.t.Sought += p => said += p.Request == null ? 100 : 1; a.t.Seek(G("a", 1), none); w.Run(4); b.t.Pump(1e6, new ulong[0], true); Ok(said == 101, "o pedido sai da tela quando o dono sai da sala");

        // Cinquenta remessas: cano entupido, tanque vazio, quedas de rede e saves carregados sem jogar nada fora.
        w = new World(3); a = w.P[2]; b = w.P[3]; a.shop.Have["w"] = 60000; b.shop.Have["b"] = 1000; b.shop.Room = 1500; w.Run(4); var rnd = new Random(5);
        a.t.Propose(3, "J3", G("w", 1000), G("b", 10), 50); w.Run(4); b.t.Accept(w.Last(3)); w.Run(1); w.H.Drop = () => rnd.Next(10) == 0; bool ok = true; int waited = 0, trips = 0;
        for (; trips < 400 && a.t.Contracts.Count + b.t.Contracts.Count > 0; trips++)
        {
            if (trips % 9 < 6) b.shop.Drain(rnd.Next(300, 1600)); // às vezes o cano para
            if (trips % 7 == 3) { a.t.Load(a.t.Save()); b.t.Load(b.t.Save()); }
            if (trips == 60) { a.shop.Have["x"] = a.shop.Have["w"]; a.shop.Have["w"] = 0; } if (trips == 75) { a.shop.Have["w"] += a.shop.Have["x"]; a.shop.Have["x"] = 0; } // o tanque de envio secou
            w.Run(7, 700); if (b.t.Contracts.Any(c => c.Full)) waited++;
            float all = a.shop.Count("w") + a.shop.Count("x") + b.shop.Tank.GetValueOrDefault("w") + b.shop.Used + b.t.Deals.Where(x => x.Rest != null).Sum(x => x.Rest.Sum(g => g.Amount)) + b.t.Deals.Where(x => x.State == DealState.Shipping).Sum(x => x.Get.Sum(g => g.Amount));
            ok &= Math.Abs(all - 60000) < 0.5f || b.t.Deals.Any(x => x.State == DealState.Accepted) || a.t.Deals.Count(x => x.Closed) != b.t.Deals.Count(x => x.Closed);
        }
        w.H.Drop = () => false; for (int i = 0; i < 10; i++) { b.shop.Drain(5000); w.Run(7, 700); }
        Ok(ok && waited > 5 && trips < 400 && b.shop.Used + b.shop.Tank["w"] == 50000 && a.shop.Count("w") == 10000 && a.shop.Count("b") == 500, $"50 remessas de líquido com cano cheio, tanque vazio e quedas: 50000 kg enviados, 50000 kg recebidos ({trips} viagens, {waited} esperas)");
    }

    static void Radio(Action<bool, string> Ok)
    {
        var none = new List<Good>(); var G = World.G; var w = new World(4); var a = w.P[2]; var b = w.P[3]; var c = w.P[4];
        a.shop.Have["a"] = 100; b.shop.Have["b"] = 100; c.shop.Have["b"] = 100; w.Run(4);
        Ok(a.t.Seek(none, none) != null && a.t.Seek(G("b", 40), G("a", 200)) != null, "pedido sem conteúdo ou sem como pagar não vai ao ar");
        Ok(a.t.Seek(G("b", 40), G("a", 30)) == null && a.t.Free("a") == 70, "o pedido reserva o pagamento"); w.Run(4);
        Ok(b.t.With(2).Request.Want.Single().Amount == 40 && w.Heard.Count == 3, "todos ouvem, uma vez"); w.Run(10); Ok(w.Heard.Count == 3, "sem repetir o aviso");
        for (int i = 0; i < 4; i++) { w.Off.Add(2); w.Run(4); w.Off.Clear(); w.Run(4); } Ok(w.Heard.Count == 3 && b.t.With(2).Request != null, "nem quando a energia de quem pediu vai e volta");
        w.Events.Clear(); Ok(b.t.Answer(2, "J2") == null && c.t.Answer(2, "J2") == null, "dois respondem ao mesmo tempo"); w.Run(8, 700);
        Ok(a.shop.Count("b") == 40 && a.shop.Count("a") == 70 && b.shop.Count("b") + c.shop.Count("b") == 160 && w.Total("a") == 100 && a.t.MyRequest == null, "só o primeiro leva, e o outro não perde nada");
        Ok(w.Events.Count(e => e.e == TradeEvent.Failed) == 1 && !w.Events.Any(e => e.e == TradeEvent.Offered) && b.t.With(2).Request == null, "quem chegou depois é avisado e o pedido sai do ar");
        a.t.Seek(G("b", 10), none); w.Run(4); a.t.StopSeeking(); w.Events.Clear(); string no = b.t.Answer(2, "J2"); w.Run(4); Ok(no == null && w.Events.Contains((3, TradeEvent.Failed)) && w.Total("b") == 200, "responder a um pedido já retirado não entrega nada");
        a.t.Seek(G("b", 10), G("a", 5)); a.t.Load(a.t.Save()); w.Run(7); Ok(b.t.With(2).Request != null, "o pedido fica no save");
        b.t.Answer(2, "J2"); b.shop.Have["b"] = 0; w.Run(8); Ok(a.t.MyRequest != null && a.shop.Count("a") == 70, "se quem respondeu não tinha mais, o pagamento volta e o pedido continua no ar");
    }

    /// <summary>Mil trocas entre quatro jogadores: muitas com um não podem estragar as que se tem com outro.</summary>
    /// <summary>Fiado, aposta e cartas.</summary>
    static void Social(Action<bool, string> Ok)
    {
        var none = new List<Good>(); var G = World.G;
        {
            var w = new World(3); var a = w.P[2]; var b = w.P[3]; var said = new List<(ulong, DebtEvent)>(); foreach (var id in w.P.Keys) { ulong me = id; w.P[id].t.DebtNews += (e, d) => said.Add((me, e)); }
            a.shop.Have["a"] = 100; w.Run(4);
            Ok(b.t.Credit(2, "J2", G("a", 60), G("b", 20), true, 2) == null, "dá para pedir fiado sem ter com que pagar agora"); w.Run(1);
            Ok(w.Last(2).Promise?.Single().Amount == 20 && !w.Last(2).Owes && a.t.Accept(w.Last(2)) == null, "quem vende vê o que vai receber depois"); w.Run(1); w.Run(1, 700);
            Ok(b.shop.Count("a") == 60 && b.t.Debts.Single().Mine && !a.t.Debts.Single().Mine, "a carga vem na hora e a dívida fica nos dois registros");
            Ok(b.t.Pay(b.t.Debts[0]) != null, "sem mercadoria não dá para pagar"); w.Run(1, 600); w.Run(1, 100);
            Ok(said.Contains((3, DebtEvent.Late)) && said.Contains((2, DebtEvent.Late)) && said.Count == 2, "passou do prazo: os dois ficam sabendo, uma vez");
            b.t.Load(b.t.Save()); a.t.Load(a.t.Save()); w.Run(4); Ok(b.t.Debts.Single().Late && a.t.Debts.Single().Goods.Single().Amount == 20, "a dívida sobrevive ao save");
            b.shop.Have["b"] = 50; Ok(b.t.Pay(b.t.Debts[0]) == null && b.t.Pay(b.t.Debts[0]) == null, "com mercadoria, paga"); w.Run(1); w.Run(1, 700);
            Ok(a.shop.Count("b") == 20 && b.shop.Count("b") == 30 && a.t.Debts.Count == 0 && b.t.Debts.Count == 0 && said.Count == 4, "o pagamento entra sozinho, uma vez só, e zera a dívida");
            Ok(a.t.Credit(3, "J3", G("a", 10), G("b", 5), false, 1) == null, "vender fiado"); w.Run(1); b.t.Accept(w.Last(3)); w.Run(1); a.t.Forgive(a.t.Debts[0]); w.Run(1);
            Ok(a.t.Debts.Count + b.t.Debts.Count == 0 && said.Last() == (3, DebtEvent.Forgiven), "quem vendeu pode perdoar, e o outro fica sabendo");
        }
        {
            var w = new World(3); var a = w.P[2]; var b = w.P[3]; a.shop.Have["a"] = 100; b.shop.Have["b"] = 100; b.t.Fair = q => q.Who != 9; w.Run(4);
            var turner = new Bet { About = "dead", Who = 5, Name = "Turner", Yes = true, Cycles = 3 };
            Ok(a.t.Wager(3, "J3", G("a", 40), none, turner) != null && a.t.Wager(3, "J3", G("a", 40), G("b", 30), turner) == null, "aposta exige os dois lados"); w.Run(1);
            var d = w.Last(3); Ok(d.Bet.Here && !d.Bet.Yes && d.Bet.Name == "Turner", "o outro vê a aposta do ponto de vista dele"); b.t.Accept(d); w.Run(1, 700);
            Ok(w.Last(2).Held && w.Last(3).Held && a.shop.Count("a") == 60 && b.shop.Count("b") == 70 && a.shop.Count("b") == 0, "a mercadoria dos dois fica guardada");
            b.t.Witness("dead", 6); w.Run(1); Ok(w.Last(2).Held, "outra morte não conta"); a.t.Witness("dead", 5); w.Run(1); Ok(w.Last(2).Held, "só a colônia de que se fala confere");
            b.t.Load(b.t.Save()); a.t.Load(a.t.Save()); w.Run(4); b.t.Witness("dead", 5); w.Run(2, 700); w.Run(1);
            Ok(w.Last(2).Won && !w.Last(3).Won && a.shop.Count("a") == 100 && a.shop.Count("b") == 30 && b.shop.Count("b") == 70 && b.shop.Count("a") == 0, "quem acertou pega o seu de volta e leva o do outro");
            a.t.Wager(3, "J3", G("a", 40), G("b", 30), new Bet { About = "wet", Yes = true, Cycles = 1 }); w.Run(1); b.t.Accept(w.Last(3)); w.Run(1); w.Run(1, 700); w.Run(1, 700); w.Run(1, 700);
            Ok(b.shop.Count("a") == 40 && a.shop.Count("a") == 60 && b.shop.Count("b") == 70, "passou o prazo e não aconteceu: ganha quem disse que não");
            a.t.Wager(3, "J3", G("a", 10), G("b", 10), new Bet { About = "dead", Who = 5, Yes = true, Cycles = 1 }); w.Run(1); b.t.Accept(w.Last(3)); w.Run(1); b.t.Void(5); w.Run(1);
            Ok(a.shop.Count("a") == 60 && b.shop.Count("b") == 70 && !w.Last(2).Won && w.Last(2).State == DealState.Done, "o duplicante mudou: cada um pega o seu de volta");
            a.t.Wager(3, "J3", G("a", 10), G("b", 10), new Bet { About = "dead", Who = 9, Yes = true, Cycles = 1 }); w.Run(1); Ok(w.Last(2).State == DealState.Ended, "aposta sobre quem não existe mais nem chega");
        }
        {
            var w = new World(3); var a = w.P[2]; var b = w.P[3]; w.Run(4); var got = new List<string>(); b.t.Mailed += (p, l) => got.Add(l.Kind + l[0] + l[1] + l[5]);
            w.Off.Add(3); a.t.Post(b.t.Colony, "rumor", "wet", "Meep"); w.Run(8); Ok(got.Count == 0 && a.t.Outbox.Count == 1, "com a central desligada a carta espera");
            a.t.Load(a.t.Save()); w.Off.Remove(3); int n = 0; w.H.Drop = () => n++ % 2 == 0; w.Run(15); w.H.Drop = () => false; w.Run(8);
            Ok(got.SequenceEqual(new[] { "rumorwetMeep" }) && a.t.Outbox.Count == 0, "ela chega uma vez só, mesmo com metade das mensagens perdidas");
            for (int i = 0; i < 100; i++) a.t.Post(777, "x"); Ok(a.t.Outbox.Count == 60, "colônia que sumiu não enche o save");
        }
    }

    /// <summary>O que a revisão da 0.10 achou.</summary>
    static void Fixes(Action<bool, string> Ok)
    {
        foreach (bool happens in new[] { true, false })
        {
            var w = new World(2); var a = w.P[1]; var b = w.P[2]; a.shop.Have["a"] = b.shop.Have["b"] = 100; w.Run(4);
            a.t.Wager(2, "", World.G("a", 10), World.G("b", 20), new Bet { About = "wet", Here = true, Yes = true, Cycles = 1 }); w.Run(1); b.t.Accept(w.Last(2)); w.Run(1);
            w.P.Remove(2); w.H.S.Remove(2); a.s.PeerLeft(2); w.Run(1); if (happens) a.t.Witness("wet", 0); w.Run(2, 3000); a.t.Travel(1000);
            for (int i = 0; i < 10; i++) { b.t.Pump(1e6 + i * 10, new ulong[0], true); b.t.Travel(1000); }
            var d = b.t.Deals.Last(); Ok(b.t.Stranded(d), "quem confere sumiu"); b.t.Reclaim(d); Ok(b.shop.Count("b") == 100, "dá para pegar de volta");
            w.P[2] = b; w.H.S[2] = b.s; b.s.Join(1); w.H.Run(4); b.s.SetLocal(Place.Colony, "C", false); b.s.SetLocal(Place.Colony, "C", true); typeof(Trading).GetField("nextSync", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(b.t, 0.0); w.Run(6); w.Run(4, 1400);
            Ok(w.Total("a") == 100 && w.Total("b") == 100 && (happens ? a.shop.Count("b") == 20 : b.shop.Count("a") == 10), "no reencontro vale o resultado de quem conferiu: " + (happens ? "aconteceu" : "não aconteceu"));
        }
        {
            var w = new World(2); var a = w.P[1]; var b = w.P[2]; a.shop.Have["a"] = b.shop.Have["b"] = 100; w.Run(4); bool alive = true; a.t.Fair = _ => alive;
            a.t.Wager(2, "", World.G("a", 10), World.G("b", 10), new Bet { About = "dead", Who = 5, Here = true, Yes = true }); w.Run(1); alive = false; a.t.Witness("dead", 5); w.Run(1); Ok(b.t.Accept(w.Last(2)) != null && a.t.Free("a") == 100, "morreu antes da resposta: a aposta sai da mesa");
            a.t.Credit(2, "", World.G("a", 10), World.G("b", 5), false, 1); w.Run(1); b.t.Accept(w.Last(2)); w.Run(1); byte[] old = b.t.Save(); var have = new Dictionary<string, float>(b.shop.Have);
            w.Off.Add(1); w.Run(5, 0); w.Run(1, 900); Ok(!b.t.Debts[0].Late, "sem a central do credor, o prazo espera"); w.Off.Clear(); w.Run(5);
            a.t.Forgive(a.t.Debts[0]); w.Run(5); Ok(b.t.Debts.Count == 0, "perdoada"); b.t.Load(old); b.shop.Have = new(have); w.Run(5); b.t.Pay(b.t.Debts[0]); w.Run(6); Ok(b.t.Debts.Count == 0 && b.shop.Count("b") == 100, "o perdão chega de novo a quem voltou no tempo");
        }
    }

    /// <summary>Quem foge, quem pede abrigo e quem recomeça do zero.</summary>
    static void Chances(Action<bool, string> Ok)
    {
        var w = new World(3); var a = w.P[2]; var b = w.P[3]; var c = w.P[1]; string ana = People.Tag(0xA0B); a.shop.Have[ana] = 1; a.shop.Docks = b.shop.Docks = c.shop.Docks = 0; w.Run(4);
        Good Who() => new Good { Tag = ana, Amount = 1, Temp = 300, Data = new byte[] { 7 } };
        Ok(a.t.Move(3, "", Who()) != null && a.t.Move(3, "", Who(), "Aqui falta ar.", 2) == null, "abrigo não exige cabine"); w.Run(1);
        Ok(w.Last(3).State == DealState.Open && w.Last(3).Way == 2 && w.Last(3).Note != "", "abrigo se pede, não se impõe"); b.t.Accept(w.Last(3)); w.Run(1); w.Run(2, 700); Ok(b.shop.Count(ana) == 1 && a.shop.Count(ana) == 0, "e quem foi aceito chega");
        b.t.Move(2, "", Who(), "", 1); w.Run(2); w.Run(2, 700); Ok(a.shop.Count(ana) == 1 && b.shop.Count(ana) == 0, "quem foge numa carga chega sem ninguém aceitar");
        a.t.Move(3, "", Who(), "", 3); w.Run(2); w.Run(2, 700); Ok(b.shop.Count(ana) == 1 && a.shop.Count(ana) == 0, "e quem é devolvido volta para casa do mesmo jeito");
        b.t.Move(2, "", Who(), "", 9); w.Run(3, 700); Ok(b.shop.Count(ana) == 1, "um jeito de viajar que não existe é recusado");
        b.shop.Have["d"] = c.shop.Have["d"] = 100; a.t.CallSos(Trading.Dowry); w.Run(4); Ok(b.t.With(2).Sos.Need == Trading.Dowry && c.t.With(2).Sos != null, "a colônia nova se apresenta a todos"); float had = a.shop.Count("d");
        b.t.Rescue(2, "", World.G("d", 10)); w.Run(2, 10); c.t.Rescue(2, "", World.G("d", 20)); w.Run(2, 10); Ok(a.shop.Count("d") == had + 30, "cada amigo manda o seu dote");
        b.t.Rescue(2, "", World.G("d", 10)); w.Run(2, 10); Ok(a.shop.Count("d") == had + 30 && b.shop.Count("d") == 90, "e só um cada um");
        Ok(a.t.CallSos(1) == null && a.t.MySos.Need == 1 && a.t.SosWait == 0, "o dote não gasta o socorro de verdade");
        w.Run(4); b.t.Rescue(2, "", World.G("d", 5)); w.Run(2, 10); Ok(a.t.MySos?.Need == Trading.Dowry && a.shop.Count("d") == had + 35, "e o dote volta ao ar quando o socorro chega"); a.t.StopSos(); Ok(a.t.MySos == null, "até ser dispensado");
    }

    /// <summary>Um duplicante muda de colônia: nunca some, nunca fica em dois lugares.</summary>
    static void Travels(Action<bool, string> Ok)
    {
        var w = new World(3); var a = w.P[2]; var b = w.P[3]; var c = w.P[1]; string ana = People.Tag(0xA0A), bia = People.Tag(0xB1A); a.shop.Have[ana] = 1; a.shop.Have["a"] = 100; w.Run(4);
        Good Who(string t) => new Good { Tag = t, Amount = 1, Temp = 300, Data = new byte[] { 7 } };
        int At(string t) => w.P.Values.Sum(p => (int)p.shop.Count(t) + p.t.Deals.Count(d => d.State == DealState.Shipping && d.Get.Any(g => g.Tag == t)));
        b.shop.Docks = 3; w.Run(4); Ok(a.t.Move(3, "J3", Who(ana)) != null, "sem cabine do outro lado, ninguém embarca"); b.shop.Docks = 7; w.Run(4);
        Ok(a.t.Propose(3, "", World.G(ana, 1), World.G("b", 1)) != null && a.t.Seek(World.G(ana, 1), World.G("a", 1)) != null, "gente não é mercadoria: não se vende nem se encomenda");
        Ok(a.t.Move(3, "J3", Who(ana)) == null, "propor a mudança funciona"); w.Run(1); Ok(w.Last(3).Get.Single().Data.Length == 1 && a.t.Move(1, "J1", Who(ana)) != null, "quem recebe sabe quem é, e a mesma pessoa não é prometida duas vezes");
        b.t.Refuse(w.Last(3)); w.Run(1); Ok(w.Last(2).State == DealState.Ended && a.shop.Count(ana) == 1, "recusado, fica em casa");
        byte[] before = a.t.Save(), there = b.t.Save(); var home = new Dictionary<string, float>(a.shop.Have); var was = new Dictionary<string, float>(b.shop.Have);
        a.t.Move(3, "J3", Who(ana)); w.Run(1); b.t.Accept(w.Last(3)); w.Run(1); Ok(a.shop.Count(ana) == 0 && At(ana) == 1, "saiu de casa e está no caminho"); w.Run(1, 700); Ok(b.shop.Count(ana) == 1 && At(ana) == 1, "e chegou");
        // Quem mandou volta no tempo: ela está de novo em casa, até acertar as contas.
        a.t.Load(before); a.shop.Have = new(home); w.Run(7); Ok(a.t.With(3).CanSettle && a.t.Move(1, "J1", Who(ana)) != null, "com contas a acertar, ela não embarca para mais ninguém");
        a.t.Settle(3); w.Run(7); Ok(At(ana) == 1 && b.shop.Count(ana) == 1 && !a.t.With(3).Mismatch, "acertadas as contas, só existe uma");
        // Quem recebeu volta no tempo.
        b.t.Load(there); b.shop.Have = new(was); w.Run(7); Ok(At(ana) == 0, "o save antigo de quem recebeu não a conhece"); b.t.Settle(2); w.Run(7, 700); Ok(b.shop.Count(ana) == 1 && At(ana) == 1, "e ela chega de novo");
        // Já tinha seguido viagem: acertar em qualquer ordem dá na mesma.
        foreach (bool swap in new[] { false, true })
        {
            b.shop.Have.Remove(ana); c.shop.Have.Remove(ana); a.shop.Have[ana] = 1; byte[] t0 = b.t.Save(); var h0 = new Dictionary<string, float>(b.shop.Have); w.Run(4);
            a.t.Move(3, "", Who(ana)); w.Run(1); b.t.Accept(w.Last(3)); w.Run(1); w.Run(1, 700); b.t.Move(1, "", Who(ana)); w.Run(1); c.t.Accept(w.Last(1)); w.Run(1); w.Run(1, 700); Ok(c.shop.Count(ana) == 1 && At(ana) == 1, "duas mudanças seguidas");
            b.t.Load(t0); b.shop.Have = new(h0); w.Run(7); b.t.Settle(swap ? 1UL : 2UL); w.Run(4); b.t.Settle(swap ? 2UL : 1UL); w.Run(7, 700); w.Run(4); Ok(c.shop.Count(ana) == 1 && At(ana) == 1 && !b.t.With(1).Mismatch && !b.t.With(2).Mismatch, "voltar para antes das duas e acertar " + (swap ? "fora de ordem" : "em ordem"));
        }
        b.shop.Have[bia] = 1; b.t.Move(2, "", Who(bia)); w.Run(1); w.H.Drop = () => true; a.t.Accept(w.Last(2)); w.Run(5); w.H.Drop = () => false; w.Run(5, 700); w.Run(3, 700); Ok(a.shop.Count(bia) == 1 && At(bia) == 1, "com mensagens perdidas no meio, chega uma vez só");
        { var t = new Trading(5, new Shop(), (_, _) => { }, () => 1); t.Load(a.t.Save()); Ok(t.Deals.Any(d => d.Get.Any(g => g.Data != null)), "quem é a pessoa fica no save"); }
        foreach (var bad in new[] { new Good { Tag = ana, Amount = 2, Temp = 300, Data = new byte[] { 7 } }, new Good { Tag = ana, Amount = 1, Temp = 300 }, new Good { Tag = "gente/zz", Amount = 1, Temp = 300, Data = new byte[] { 7 } } })
        { b.shop.Have[bad.Tag] = 5; int n = a.t.Deals.Count; b.t.Move(2, "", bad); w.Run(2); Ok(a.t.Deals.Count == n, "proposta estranha é recusada sozinha"); b.shop.Have.Remove(bad.Tag); }

        // Muitas viagens, com quedas e saves antigos no meio.
        int trips = 0, falls = 0, wrong = 0, groups = 0;
        System.Threading.Tasks.Parallel.For(0, 60, new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = 4 }, seed =>
        {
            var rnd = new Random(seed + 500); int count = 2 + seed % 3; var g = new World(count); var ids = g.P.Keys.ToList(); var all = Enumerable.Range(1, 6).Select(i => People.Tag((ulong)i)).ToList();
            for (int i = 0; i < 6; i++) g.P[ids[i % count]].shop.Have[all[i]] = 1; g.Run(4); g.H.Drop = () => rnd.Next(100) < 15; bool alone = seed % 2 == 0;
            void Even() { foreach (var p in g.P.Values) foreach (var i in ids) if (p.t.With(i)?.CanSettle == true) p.t.Settle(i); }
            for (int step = 0; step < 200; step++)
            {
                ulong me = ids[rnd.Next(count)], to = ids[rnd.Next(count)]; var x = g.P[me];
                switch (rnd.Next(8))
                {
                    case 0: case 1: case 2: { var who = x.shop.Have.Keys.Where(k => People.Is(k)).OrderBy(_ => rnd.Next()).FirstOrDefault(); if (who != null && me != to) x.t.Move(to, "", Who(who), "", rnd.Next(4)); break; }
                    case 3: case 4: { var d = x.t.Deals.FirstOrDefault(q => !q.Mine && q.State == DealState.Open); if (d != null) x.t.Accept(d); break; }
                    case 5: { var d = x.t.Deals.FirstOrDefault(q => q.State == DealState.Open); if (d != null && rnd.Next(2) == 0) x.t.Refuse(d); break; }
                    case 6: g.Save(me); break;
                    case 7 when rnd.Next(3) == 0:
                        if (alone) { if (g.Files[me].Count > 0) { var f = g.Files[me][^rnd.Next(1, Math.Min(4, g.Files[me].Count + 1))]; x.t.Load(f.T); x.shop.Have = new(f.Have); falls++; } }
                        else { var f = g.Files[1].Where(q => q.Exact.Count > 0).ToList(); if (f.Count > 0 && g.Restore(f[^1])) groups++; }
                        break;
                }
                if (rnd.Next(3) == 0) Even();
                g.Run(rnd.Next(1, 8) * 0.1, rnd.Next(300));
            }
            g.H.Drop = () => false; for (int i = 0; i < 6; i++) { g.Run(7); Even(); } g.Run(8); foreach (var p in g.P.Values) foreach (var d in p.t.Deals.Where(d => d.State == DealState.Open && d.Mine).ToList()) p.t.Refuse(d); g.Run(7, 1400); g.Run(4, 700);
            trips += g.P.Values.Sum(p => p.t.Deals.Count(d => d.Mine && d.Closed));
            foreach (var t in all) { float n = g.P.Values.Sum(p => p.shop.Count(t)); if (n != 1) { wrong++; Console.WriteLine($"  viagem {seed}: {t} existe {n} vezes"); } }
        });
        Ok(wrong == 0, $"{trips} viagens, {falls} saves antigos de um só e {groups} do grupo: ninguém sumiu nem dobrou ({wrong}; {Shop.Twins} encontros consigo mesmo)"); Ok(trips > 400 && falls > 100 && groups > 20, "e o ensaio passou por tudo isso");
    }

    static void Many(Action<bool, string> Ok)
    {
        var w = new World(4); foreach (var p in w.P.Values) { p.shop.Have["a"] = p.shop.Have["b"] = 1e5f; p.shop.TravelTime = 1; }
        w.Run(4); int max = 0, alarms = 0, done = 0; w.H.Watch = (n) => max = Math.Max(max, n);
        void One(ulong x, ulong y) { if (w.P[x].t.Propose(y, "", World.G("a", 1), World.G("b", 1)) != null) return; w.Run(0.3); if (w.P[y].t.Accept(w.Last(y)) == null) done++; w.Run(0.3, 5); }
        One(1, 2); One(2, 3); One(3, 4);
        for (int i = 0; i < 1000; i++) { if (i < 700) One(1, 3); else One((ulong)(i % 4) + 1, (ulong)((i + 1) % 4) + 1); if (i % 50 == 0) { w.Run(3.2); alarms += w.P.Values.Count(p => w.P.Keys.Any(k => p.t.With(k)?.Mismatch == true)); } }
        w.Run(4); alarms += w.P.Values.Count(p => w.P.Keys.Any(k => p.t.With(k)?.Mismatch == true));
        Ok(done == 1003 && alarms == 0, $"{done} trocas entre quatro jogadores, sem alarme falso ({alarms})");
        Ok(max < Codec.MaxBytes / 2, $"a maior mensagem ficou longe do limite ({max} bytes)");
    }

    /// <summary>Trocas ao acaso com mensagens perdidas, quedas e saves carregados. No fim, nada pode ter sumido nem dobrado.</summary>
    public static void Chaos(Action<bool, string> Ok)
    {
        int bets = 0, loans = 0, pays = 0, odd = 0, won = 0; int shorts = 0, left = 0, away = 0, trips = 0; int ended = 0, answered = 0, repeats = 0, uneven = 0; int crashes = 0, settled = 0; int bad = 0, stuck = 0, wrong = 0, closed = 0, loads = 0, older = 0, quits = 0;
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
        int from = int.Parse(Environment.GetEnvironmentVariable("DE") ?? "0"); int to = from + int.Parse(Environment.GetEnvironmentVariable("QUANTAS") ?? "200");
        // Quatro ao mesmo tempo. Uma contagem pode perder um passo; um erro nunca volta a zero.
        System.Threading.Tasks.Parallel.For(from, to, new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = 4 }, seed =>
        {
            var rnd = new Random(seed); var dice = new Random(seed + 9999); var w = new World(4); var ids = w.P.Keys.ToList(); var tags = new[] { "a", "b", "c", "d" };
            foreach (var p in w.P.Values) foreach (var t in tags) p.shop.Have[t] = 1000;
            var gift = new Dictionary<string, double>(); bool alone = seed % 2 == 1, agents = seed % 4 >= 2; // nas ímpares, jogos fecham sozinhos
            w.Run(4);
            w.H.Drop = () => rnd.Next(100) < 15; w.Fail = () => rnd.Next(10) < 3;
            void Settle()
            {
                foreach (var p in w.P.Values) foreach (var i in ids)
                {
                    var o = p.t.With(i); if (o == null || !o.CanSettle) continue;
                    var owed = o.Owed.Values.ToList(); p.t.Settle(i); settled++;
                    // O que ele não tinha como pagar fica com os dois: é o único jeito de sobrar.
                    foreach (var d in owed) foreach (var g in d.Give) gift[g.Tag] = gift.GetValueOrDefault(g.Tag) + g.Amount - p.t.Deals.Find(q => q.Id == d.Id).Give.Where(q => q.Tag == g.Tag).Sum(q => q.Amount);
                }
            }
            for (int step = 0; step < 150; step++)
            {
                ulong me = ids[rnd.Next(4)], other = ids[rnd.Next(4)]; var x = w.P[me];
                switch (rnd.Next(agents ? 13 : 11))
                {
                    case 0: case 1: if (me != other) x.t.Propose(other, "", World.G(tags[rnd.Next(2)], rnd.Next(1, 200)), rnd.Next(4) == 0 ? new() : World.G(tags[2 + rnd.Next(2)], rnd.Next(1, 200)), rnd.Next(3) == 0 ? rnd.Next(4) == 0 ? -1 : rnd.Next(2, 6) : 1); break;
                    case 8: { var q = x.t.Contracts.FirstOrDefault(); if (q != null && rnd.Next(3) == 0) { x.t.EndContract(q); ended++; } break; }
                    case 11: { var q = x.t.Contracts.Count == 0 ? null : x.t.Contracts[rnd.Next(x.t.Contracts.Count)]; if (q != null && agents && x.t.CanEntrust(q) > 0 && x.t.Entrust(q, rnd.Next(1, x.t.CanEntrust(q) + 1)) == null) { left++; if (rnd.Next(2) == 0) goto case 12; } break; }
                    case 12: // um convidado fecha o jogo por um tempo; os outros seguem
                        if (!agents || me == 1 || !x.t.Contracts.Any(q => x.t.Entrusted(q) > 0) && rnd.Next(3) != 0) break;
                        w.P.Remove(me); w.H.S.Remove(me); foreach (var o in w.P.Values) o.s.PeerLeft(me);
                        w.Run(rnd.Next(1, 4), rnd.Next(4000)); w.P[me] = x; w.H.S[me] = x.s; x.s.Join(1); w.H.Run(4); x.s.SetLocal(Place.Colony, "C", false); x.s.SetLocal(Place.Colony, "C", true); away++;
                        break;
                    case 9: x.t.Seek(World.G(tags[rnd.Next(2)], rnd.Next(1, 200)), World.G(tags[2 + rnd.Next(2)], rnd.Next(1, 200))); break;
                    case 10: if (me != other && x.t.With(other)?.Request != null && x.t.Answer(other, "") == null) answered++; break;
                    case 2: case 3: case 4: { var d = x.t.Deals.FirstOrDefault(q => !q.Mine && q.State == DealState.Open); if (d != null) x.t.Accept(d); break; }
                    case 5: { var d = x.t.Deals.FirstOrDefault(q => q.State == DealState.Open); if (d != null && rnd.Next(2) == 0) x.t.Refuse(d); break; }
                    case 6: w.Save(me); break;
                    case 7 when alone:
                        if (rnd.Next(4) == 0 && w.Files[me].Count > 0) { var f = w.Files[me][^1]; x.t.Load(f.T); x.shop.Have.Clear(); foreach (var h in f.Have) x.shop.Have[h.Key] = h.Value; crashes++; }
                        break;
                    case 7: { var f = w.Files[1].Where(x => x.Exact.Count > 0).ToList(); if (f.Count > 0 && rnd.Next(4) == 0) { if (w.Restore(f[^rnd.Next(1, Math.Min(4, f.Count + 1))])) loads++; else older++; } break; }
                }
                switch (dice.Next(9))
                {
                    case 0: if (me != other && x.t.Wager(other, "", World.G(tags[dice.Next(4)], dice.Next(1, 100)), World.G(tags[dice.Next(4)], dice.Next(1, 100)), new Bet { About = Bet.Kinds[dice.Next(4)], Here = dice.Next(2) == 0, Yes = dice.Next(2) == 0, Cycles = dice.Next(1, 3) }) == null) bets++; break;
                    case 1: if (me != other && x.t.Credit(other, "", World.G(tags[dice.Next(4)], dice.Next(1, 100)), World.G(tags[dice.Next(4)], dice.Next(1, 100)), dice.Next(2) == 0, dice.Next(1, 3)) == null) loans++; break;
                    case 2: { var d = x.t.Debts.FirstOrDefault(q => q.Mine); if (d != null && x.t.Pay(d) == null) pays++; break; }
                    case 3: x.t.Witness(Bet.Kinds[dice.Next(4)], 0); break;
                    case 4: x.t.PostAll("rumor", "x"); break;
                }
                if (alone && rnd.Next(3) == 0) Settle();
                w.Run(rnd.Next(1, 8) * 0.1, rnd.Next(60));
            }
            w.Fail = () => false; w.H.Drop = () => false; w.Run(14); for (int i = 0; i < 4; i++) { Settle(); w.Run(5); }
            foreach (var (x, i) in w.P.Values.SelectMany(p => ids.Select(i => (p, i)))) { var o = x.t.With(i); if (o != null && !x.t.Contracts.Where(q => q.Colony == o.Colony).Select(q => (q.Id, q.Left)).OrderBy(q => q).SequenceEqual(w.P[i].t.Contracts.Where(q => q.Colony == x.t.Colony).Select(q => (q.Id, q.Left)).OrderBy(q => q))) uneven++; }
            repeats += w.P.Values.Sum(p => p.t.Deals.Count(d => d.Mine && d.Closed && d.Contract != 0));
            foreach (var p in w.P.Values) { p.t.StopSeeking(); foreach (var q in p.t.Contracts.ToList()) p.t.EndContract(q); }
            w.Run(8); quits += w.GaveUp; w.Run(2, 700); w.Run(8); w.Run(4, 2400); w.Run(8); w.Run(2, 700); w.Run(6);
            won += w.P.Values.Sum(p => p.t.Deals.Count(d => d.Won));
            foreach (var (x, i) in w.P.Values.SelectMany(p => ids.Select(i => (p, i)))) { var o = x.t.With(i); if (o != null && !x.t.Debts.Where(q => q.Colony == o.Colony).Select(q => (q.Id, q.Mine)).OrderBy(q => q).SequenceEqual(w.P[i].t.Debts.Where(q => q.Colony == x.t.Colony).Select(q => (q.Id, !q.Mine)).OrderBy(q => q))) { odd++; Console.WriteLine("  dívida torta " + seed); } } if (agents) { w.Run(12, 90); w.Run(12, 90); }
            trips += w.P.Values.Sum(p => p.t.Deals.Where(d => d.Mine && d.Proxy < 0 && d.Closed).Sum(d => -1 - d.Proxy));
            // Com saves soltos, a conta é por colônia: cada quilo na doca tem de estar explicado pelo registro dela.
            if (alone)
                foreach (var p in w.P.Values) foreach (var t in tags)
                {
                    double e = 1000 + p.t.Deals.Where(d => d.State == DealState.Done && (d.Bet == null || d.Won)).SelectMany(d => d.Get).Where(g => g.Tag == t).Sum(g => (double)g.Amount) - p.t.Deals.Where(d => d.Closed && (d.Bet == null || !d.Won && d.Result != 3)).SelectMany(d => d.Give).Where(g => g.Tag == t).Sum(g => (double)g.Amount);
                    double x = p.shop.Count(t) - e; bool owes = p.t.Deals.Any(d => d.Proxy < 0 && d.Mine && d.Paid < 1); if (owes) shorts++;
                    if (x < -0.5 || x > 0.5 && !owes) { bad++; Console.WriteLine($"  ruim {seed}: colônia com {t}{x:+0.#;-0.#}"); }
                }
            else if (tags.Any(t => Math.Abs(w.Total(t) - 4000 - gift.GetValueOrDefault(t)) > 0.5)) { bad++; Console.WriteLine("  ruim " + seed + " " + string.Join(" ", tags.Select(t => t + (w.Total(t) - 4000 - gift.GetValueOrDefault(t))))); }
            if (w.P.Values.Any(p => p.t.Proxies.Count > 0)) { stuck++; Console.WriteLine("  procurador preso " + seed); }
            if (w.P.Values.Any(p => p.t.Deals.Any(d => d.State == DealState.Accepted || d.State == DealState.Shipping))) stuck++;
            if (w.P.Values.Any(p => ids.Any(i => p.t.With(i)?.Mismatch == true))) wrong++;
            closed += w.P.Values.Sum(p => p.t.Deals.Count(d => d.Mine && d.Closed));
        });
        Ok(bad == 0, $"200 partidas ao acaso ({closed} trocas, {loads} saves carregados): nada sumiu nem dobrou ({bad})");
        Ok(crashes > 200 && settled > 200, $"{crashes} jogos fecharam sozinhos e {settled} contas foram acertadas");
        Ok(loads > 100 && older > 10 && quits > 20, $"o ensaio passou por saves sem par ({older}) e por desistências ({quits})");
        Ok(repeats > 500 && ended > 100 && answered > 100, $"{repeats} remessas automáticas, {ended} contratos encerrados e {answered} pedidos respondidos");
        Ok(left > 100 && trips > 10, $"{left} contratos deixados com o procurador, {away} ausências, {trips} remessas feitas por ele, {shorts} sem ter com que pagar");
        Ok(bets > 500 && loans > 300 && pays > 50 && won > 100, $"{bets} apostas ({won} ganhas), {loans} fiados e {pays} pagamentos"); Ok(odd == 0, $"os dois lados lembram das mesmas dívidas ({odd})");
        Ok(uneven == 0, $"os dois lados têm sempre os mesmos contratos ({uneven})");
        Ok(stuck == 0, $"nenhuma carga ficou presa ({stuck})"); Ok(wrong == 0, $"nenhum alarme falso de save diferente ({wrong})");
    }
}
