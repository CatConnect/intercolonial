using System;
using System.Collections.Generic;
using System.Linq;
using Intercolonial.Core;

/// <summary>Relações, leilão, bandeiras e pirataria.</summary>
static class NeighborTests
{
    const ulong A = 2000, B = 3000, C = 1000;

    public static void Run(Action<bool, string> Ok) { Ties(Ok); Hammer(Ok); Flags(Ok); Pirates(Ok); Storm(Ok); World.From = 100; }

    static void Foes(World w, ulong x, ulong y) { w.P[x].t.Choose(y * 1000, Stance.Rival); w.Run(4); w.Run(4, 700); }

    static void Ties(Action<bool, string> Ok)
    {
        var none = new List<Good>(); var G = World.G; var w = new World(3); var a = w.P[2]; var b = w.P[3]; a.shop.Have["a"] = 1000; b.shop.Have["b"] = 1000; w.Run(4);
        Ok(a.t.Now(B) == Stance.Neutral && w.P.Values.All(p => p.t.Ties.All(t => t.Now == Stance.Neutral)), "todo mundo começa neutro");
        a.t.Choose(B, Stance.Ally); w.Run(4); Ok(b.t.TieWith(A).TheirNext == Stance.Ally && a.t.Now(B) == Stance.Neutral, "o convite de aliança chega antes de valer"); w.Run(4, 700);
        Ok(a.t.Now(B) == Stance.Neutral && a.t.TieWith(B).Mine == Stance.Ally, "aliança de um lado só não vale");
        b.t.Choose(A, Stance.Ally); w.Run(4, 700); w.Run(4); Ok(a.t.Now(B) == Stance.Ally && b.t.Now(A) == Stance.Ally && w.P[1].t.Now(A) == Stance.Neutral, "com os dois querendo, vale, e só entre os dois");
        a.t.Propose(3, "", G("a", 10), G("b", 10)); w.Run(1); b.t.Accept(w.Last(3)); w.Run(1); Ok(w.Last(2).Total == 300 && w.Last(3).Total == 300, "entre aliados, a carga leva metade do tempo"); w.Run(2, 700);
        Ok(a.t.Choose(B, Stance.Rival) != null, "aliado não vira rival de uma vez");
        a.t.Propose(3, "", G("a", 5), G("b", 5), 20); w.Run(1); b.t.Accept(w.Last(3)); w.Run(2);
        a.t.Choose(B, Stance.Neutral); w.Run(4, 700); Ok(b.t.Now(A) == Stance.Neutral, "sair da aliança basta um");
        w.Run(4, 700); a.t.Propose(3, "", G("a", 7), none); w.Run(1); b.t.Accept(w.Last(3)); w.Run(1); float had = b.shop.Count("a");
        a.t.Choose(B, Stance.Rival); w.Run(4, 500); Ok(b.t.Now(A) == Stance.Neutral && b.t.TieWith(A).TheirNext == Stance.Rival, "a rivalidade se anuncia um ciclo antes"); w.Run(4, 200);
        Ok(a.t.Now(B) == Stance.Rival && b.t.Now(A) == Stance.Rival && b.shop.Count("a") >= had + 7, "rivalidade basta um, e a carga que já saiu chega");
        w.Run(5, 2000); int n = a.t.Deals.Count; w.Run(5, 3000); Ok(a.t.Deals.Count == n && a.t.Contracts.Count == 1, "entre rivais, o contrato fica parado, sem sumir");
        a.t.Propose(3, "", G("a", 10), G("b", 10)); w.Run(1); b.t.Accept(w.Last(3)); w.Run(1); Ok(w.Last(2).Total == 1200, "rival ainda troca, mas demora o dobro"); w.Run(2, 1300);
        b.t.Close(A, true); w.Run(4); Ok(a.t.Propose(3, "", G("a", 10), none) != null, "com o comércio fechado, nem proposta passa");
        b.t.CallSos(1); w.Run(4); Ok(a.t.With(3).Sos != null && a.t.Rescue(3, "", G("a", 20)) == null, "socorro vale até para rival"); had = b.shop.Count("a"); w.Run(3, 30); Ok(b.shop.Count("a") == had + 20, "e chega");
        var c = w.P[1]; Ok(c.t.Pirates(c.t.With(2)) && c.t.Pirates(c.t.With(3)) && !a.t.Pirates(a.t.With(3)), "quem negocia com uma colônia caçada sabe dos piratas");
        a.t.Choose(B, Stance.Neutral); w.Run(4, 700); Ok(a.t.Now(B) == Stance.Rival, "paz de um lado só não vale");
        var saved = a.t.Save(); a.t.Load(saved); w.Run(4); Ok(a.t.Now(B) == Stance.Rival && a.t.TieWith(B).Mine == Stance.Neutral, "a postura fica no save e não é arrastada de novo");
        b.t.Choose(A, Stance.Neutral); w.Run(4, 700); w.Run(4); Ok(a.t.Now(B) == Stance.Neutral && b.t.Now(A) == Stance.Neutral && !b.t.TieWith(A).Closed, "com os dois querendo, a paz volta e a porta abre");
        w.Run(5, 1000); Ok(a.t.Deals.Count > n + 2, "e o contrato volta a andar");
    }

    static World Fair(out Trading host)
    {
        var w = new World(3); foreach (var p in w.P) { p.Value.t.Judge = 1; p.Value.shop.Have["c"] = 1000; }
        host = w.P[1].t; host.Judging = true; host.Lots = () => new Auction { Lot = new Good { Tag = "d", Amount = 40, Temp = 300 }, Ask = "c", Least = 100, Left = 600 }; w.Run(4); w.Run(5, 3100); w.Run(4); return w;
    }

    static void Hammer(Action<bool, string> Ok)
    {
        var w = Fair(out var host); var a = w.P[2]; var b = w.P[3];
        Ok(w.P.Values.All(p => p.t.Lot != null && p.t.Lot.Lot.Amount == 40), "o lote aparece para todos");
        Ok(a.t.Offer(50) != null && a.t.Offer(2000) != null, "lance abaixo do mínimo ou acima da doca não vale");
        a.t.Offer(200); b.t.Offer(150); b.t.Offer(300); Ok(a.shop.Count("c") == 800 && b.shop.Count("c") == 700, "o lance sai da doca, e o novo troca o antigo");
        w.Run(4); w.Run(4, 700); w.Run(4, 700); w.Run(4);
        Ok(b.shop.Count("d") == 40 && a.shop.Count("d") == 0 && a.shop.Count("c") == 1000 && b.shop.Count("c") == 700 && w.P[1].shop.Count("c") == 1000, "quem deu mais leva e paga; os outros recebem tudo de volta");
        Ok(!a.t.With(1).Mismatch && !b.t.With(1).Mismatch && !a.t.With(3).Mismatch, "e nenhum registro desencontra");

        w = Fair(out host); a = w.P[2]; b = w.P[3]; a.t.Offer(200); b.t.Offer(200); w.Run(4); w.Run(4, 700); w.Run(4, 700); Ok(a.shop.Count("d") == 40 && b.shop.Count("d") == 0, "no empate, só um leva");
        w = Fair(out host); a = w.P[2]; host.Offer(500); a.t.Offer(200); w.Run(4); var old = a.t.Save(); var have = new Dictionary<string, float>(a.shop.Have); w.Run(4, 700); w.Run(4, 700); a.t.Load(old); a.shop.Have = have; w.Run(4);
        Ok(a.shop.Count("c") == 1000 && a.t.MyBid == null && w.P[1].shop.Count("d") == 40, "quem volta a um save com o lance no ar fica sabendo do resultado");
        w = Fair(out host); a = w.P[2]; a.t.Offer(200); w.H.Drop = () => true; w.Run(5, 700); w.H.Drop = () => false; w.Run(8, 100); Ok(a.shop.Count("c") + a.shop.Count("d") is 1000 or 840, "sem sinal na hora do martelo, nada some");
        var rnd = new Random(5);
        for (int i = 0; i < 12; i++) { w = Fair(out host); foreach (var p in w.P.Values) p.t.Offer(rnd.Next(100, 900)); w.H.Drop = () => rnd.Next(3) == 0; w.Run(4); w.Run(20, 700); w.H.Drop = () => false; w.Run(9, 700); float d = w.Total("d"), c = w.Total("c"); if (d > 40 || c > 3000 || d == 0 && c != 3000 || w.P.Values.Any(p => p.t.MyBid != null)) { Ok(false, "leilão com perda de mensagens: d=" + d + " c=" + c); return; } }
        Ok(true, "leilão com perda de mensagens: um lote no máximo, e os lances voltam");
    }

    static void Flags(Action<bool, string> Ok)
    {
        var w = new World(3); var a = w.P[2]; var b = w.P[3]; var c = w.P[1]; b.shop.Have["m"] = 100; w.Run(4);
        Ok(a.t.Land(4, "J2", 100) == null, "o primeiro a chegar finca a bandeira"); w.Run(8); Ok(w.P.Values.All(p => p.t.FlagAt(4)?.Colony == A), "e todos ficam sabendo");
        Ok(b.t.Land(4, "J3", 200)?.Colony == A && b.t.Debts.Count == 0, "o segundo encontra a bandeira, sem pedágio");
        a.t.SetToll(4, new Good { Tag = "m", Amount = 20 }); w.Run(8); Ok(c.t.FlagAt(4).Toll.Amount == 20 && b.t.FlagAt(4).Toll.Amount == 20, "o dono conta o pedágio a todos");
        b.t.Land(4, "J3", 300); w.Run(4, 10); Ok(b.t.Debts.Count(d => d.Mine) == 1 && a.t.Debts.Count(d => !d.Mine) == 1, "quem passa fica devendo, dos dois lados igual");
        Ok(!a.t.With(3).Mismatch, "e as contas combinam");
        b.t.Choose(A, Stance.Ally); a.t.Choose(B, Stance.Ally); w.Run(6, 700); b.t.Land(4, "J3", 400); w.Run(4); Ok(b.t.Debts.Count(d => d.Mine) == 1, "aliado passa de graça");
        // Os dois chegam sem saber um do outro: vale a hora da partida, nos dois computadores.
        w.H.Drop = () => true; a.t.Land(7, "J2", 510); b.t.Land(7, "J3", 505); w.Run(2); w.H.Drop = () => false; w.Run(9); Ok(w.P.Values.All(p => p.t.FlagAt(7).Colony == B), "dois ao mesmo tempo: os computadores concordam sobre quem chegou antes");
        w.H.Drop = () => true; a.t.Land(8, "J2", 600); b.t.Land(8, "J3", 600); w.Run(2); w.H.Drop = () => false; w.Run(9); Ok(w.P.Values.Select(p => p.t.FlagAt(8).Colony).Distinct().Count() == 1, "até no mesmo instante");
        c.t.Planet = _ => 9; a.t.Land(9, "J2", 700); w.Run(9); Ok(c.t.FlagAt(9) == null && b.t.FlagAt(9) != null, "um planeta que não é o mesmo nos dois mapas não se disputa");
        var t = new Trading(5, new Shop(), (_, _) => { }, () => 1); t.Load(a.t.Save()); Ok(t.Flags.Count == a.t.Flags.Count && t.FlagAt(4).Toll.Tag == "m", "as bandeiras ficam no save");
    }

    static void Pirates(Action<bool, string> Ok)
    {
        var none = new List<Good>(); int stolen = 0, safe = 0, guarded = 0, tries = 0;
        for (int i = 0; i < 60; i++)
        {
            bool escort = i % 2 == 1; World.From = 100 + (ulong)i * 37; var w = new World(3); var a = w.P[2]; var b = w.P[3]; var c = w.P[1]; c.shop.Have["a"] = 100; c.shop.Have["Carbon"] = 50; w.Run(4); Foes(w, 2, 3);
            if (escort) c.t.Propose(2, "J2", World.G("a", 100), none); else c.t.Propose(2, "J2", World.G("a", 100), none);
            if (escort) c.t.Deals.Last().Escort = true; w.Run(1); if (escort) w.Last(2).Escort = true; a.t.Accept(w.Last(2)); w.Run(5);
            var r = b.t.With(2).Routes.SingleOrDefault(); if (r == null) { Ok(false, "o rival enxerga a carga em viagem"); return; }
            if (b.t.Raid(2, r) != null) { Ok(false, "dá para tentar"); return; } if (b.t.Raid(2, r) == null) { Ok(false, "uma tentativa de cada vez"); return; }
            tries++; if (i % 3 == 0) { int n = 0; w.H.Drop = () => ++n % 2 == 0; } w.Run(9); w.H.Drop = () => false; w.Run(9); w.Run(4, 1300); w.Run(4, 1300);
            float got = b.shop.Count("a"), left = a.shop.Count("a"); if (Math.Abs(got + left + c.shop.Count("a") - 100) > 0.01f || a.t.With(3).Mismatch) { Ok(false, "nada se cria nem se perde num roubo: " + got + " + " + left); return; }
            if (got > 0) { if (escort) guarded++; else stolen++; if (got < 25 || got > 55) { Ok(false, "leva só uma parte: " + got); return; } } else safe++;
        }
        Ok(stolen > 5 && stolen < 25 && guarded <= 4 && safe > 20, "roubo às vezes dá certo, e com escolta quase nunca: " + stolen + " de 30, " + guarded + " de 30");

        var x = new World(3); x.P[1].shop.Have["a"] = 100; x.Run(4); x.P[1].t.Propose(2, "", World.G("a", 50), none); x.Run(1); x.P[2].t.Accept(x.Last(2)); x.Run(5); Ok(x.P[3].t.With(2).Routes.Count == 0, "quem não é rival não vê as cargas");
        Ok(x.P[3].t.Raid(2, new Route { Id = x.Last(2).Id }) != null, "nem mexe nelas"); x.P[3].t.Post(A, "raid", x.Last(2).Id.ToString()); x.Run(5); x.Run(2, 1300); Ok(x.P[2].shop.Count("a") == 50, "nem trapaceando");
        x.P[1].shop.Have["Carbon"] = 60; x.Run(4); x.P[1].t.Propose(2, "", World.G("a", 10), none, escort: true); x.Run(1); Ok(x.P[1].shop.Count("Carbon") == 60, "a escolta só gasta quando a carga sai"); x.P[2].t.Accept(x.Last(2)); x.Run(1); Ok(x.P[1].shop.Count("Carbon") == 10, "e aí gasta uma vez");
        Ok(x.P[1].t.Propose(2, "", World.G("a", 10), none, escort: true) != null, "sem carvão, sem escolta");
    }

    /// <summary>Roubos com quedas e saves antigos de quem mandou, de quem perdeu e de quem levou, em qualquer momento e com os acertos em qualquer ordem.</summary>
    static void Storm(Action<bool, string> Ok)
    {
        var none = new List<Good>(); int wrong = 0, odd = 0, owed = 0, robbed = 0; string first = "";
        for (int i = 0; i < 480; i++)
        {
            World.From = 100 + (ulong)(i / 24) * 37; var w = new World(3); var a = w.P[2]; var b = w.P[3]; var c = w.P[1]; c.shop.Have["a"] = 100; w.Run(4); Foes(w, 2, 3);
            ulong back = 1 + (ulong)(i % 3); bool before = i / 3 % 2 == 0, landed = i / 6 % 2 == 0, reverse = i / 12 % 2 == 0; var p = w.P[back]; byte[] save = null; Dictionary<string, float> have = null;
            void Keep() { save = p.t.Save(); have = new(p.shop.Have); }
            void Fix() { var l = new[] { a, b, c }.ToList(); var o = new ulong[] { 1, 2, 3 }.ToList(); if (reverse) o.Reverse(); foreach (var q in l) foreach (var k in o) if (q.t.With(k)?.CanSettle == true) { q.t.Settle(k); w.Run(2); } }
            if (before) Keep(); c.t.Propose(2, "", World.G("a", 100), none); w.Run(1); a.t.Accept(w.Last(2)); w.Run(5); if (!before) Keep();
            b.t.Raid(2, b.t.With(2).Routes.Single()); w.Run(6); if (landed) { w.Run(4, 1300); w.Run(4, 1300); }
            if (b.t.Deals.Any(d => d.Way == 4)) robbed++;
            p.t.Load(save); p.shop.Have = have; w.Run(8, i % 5 == 0 && !before ? 200 : 0); Fix(); w.Run(8); w.Run(4, 1300); w.Run(8, 1300); Fix(); w.Run(4, 1300); w.Run(4, 1300);
            float sum = w.Total("a"); if (Math.Abs(sum - 100) > 0.01f) { wrong++; if (first == "") first = "volta " + back + (before ? " antes" : " no meio") + (landed ? ", já chegou" : "") + (reverse ? ", ao contrário" : "") + ": " + sum; }
            if (w.P.Values.Any(q => q.t.Deals.Any(d => d.Owing != null))) owed++;
            if (a.t.With(3).Mismatch || b.t.With(2).Mismatch || c.t.With(2).Mismatch) odd++;
        }
        Ok(wrong == 0 && odd == 0 && owed == 0 && robbed > 100, "roubo com save antigo em qualquer ponta: nada se cria nem se perde (" + wrong + " " + first + ", " + odd + ", " + owed + ", " + robbed + " roubos)");

        // A carga chegou ao chão antes do acerto: o pirata cobra quando ela entrar na doca.
        for (ulong n = 0; n < 40; n++)
        {
            World.From = 100 + n * 37; var w = new World(3); var a = w.P[2]; var b = w.P[3]; w.P[1].shop.Have["a"] = 100; w.Run(4); Foes(w, 2, 3); w.P[1].t.Propose(2, "", World.G("a", 100), none); w.Run(1); a.t.Accept(w.Last(2)); w.Run(5);
            var save = a.t.Save(); b.t.Raid(2, b.t.With(2).Routes.Single()); w.Run(8, 1300); float got = b.shop.Count("a"); if (got == 0) continue;
            a.t.Load(save); a.t.Travel(1300); a.shop.Have["a"] = 0; w.Run(8); a.t.Settle(3); w.Run(4); bool waits = a.t.Deals.Any(d => d.Owing != null); a.shop.Have["a"] = 100; w.Run(4, 10);
            Ok(waits && a.shop.Count("a") == 100 - got && a.t.Deals.All(d => d.Owing == null), "carga no chão: o acerto espera ela entrar na doca"); break;
        }
        // Foguete: o mesmo assalto, contado de novo por um save antigo, não vira dois.
        {
            var w = new World(3); w.Run(4); Foes(w, 2, 3); var a = w.P[2]; var b = w.P[3]; var save = a.t.Save(); List<Good> Hold() => new() { new Good { Tag = "a", Amount = 40, Temp = 300 } };
            Ok(a.t.Lose(B, Hold(), "1|1").Sum(g => g.Amount) == 40, "do porão sai a parte do pirata"); w.Run(4); w.Run(4, 1300); a.t.Load(save); w.Run(8); a.t.Settle(3); w.Run(4); Ok(a.t.Thief("1|1") == B && a.t.Thief("1|2") == 0, "a viagem roubada é reconhecida depois do acerto");
            Ok(a.t.Lose(B, Hold(), "1|1").Sum(g => g.Amount) == 40 && a.t.Lose(B, Hold(), "1|1").Count == 0, "num save antigo, sai do porão e não vira outra carga"); w.Run(4); w.Run(4, 1300); Ok(b.shop.Count("a") == 40, "e o pirata fica com uma só");
            a.t.Load(save); w.Run(8); a.t.Lose(B, Hold(), "1|1"); w.Run(6); Ok(!a.t.With(3).Mismatch, "pousou antes do acerto: as contas se entendem sozinhas"); w.Run(4, 1300); Ok(b.shop.Count("a") == 40, "sem repetir a carga");
        }
        {
            var w = new World(3); var a = w.P[2]; var b = w.P[3]; w.Run(4); int warned = 0; b.t.Warned += _ => warned++; w.H.Drop = () => true; a.t.Choose(B, Stance.Rival); a.t.Load(a.t.Save()); a.t.Travel(700); w.H.Drop = () => false; w.Run(4);
            Ok(b.t.Now(A) == Stance.Neutral && warned == 1, "quem estava fora recebe o aviso antes de a rivalidade valer");
        }
        {
            var w = new World(3); w.P[1].shop.Have["a"] = 100; w.Run(4); w.P[2].t.Choose(B, Stance.Rival); w.Run(4, 300); w.P[1].t.Propose(2, "", World.G("a", 100), none); w.Run(1); w.P[2].t.Accept(w.Last(2)); w.Run(4); w.Run(4, 320);
            Ok(w.P[3].t.Now(A) == Stance.Rival && w.P[3].t.With(2).Routes.Count == 0, "carga que saiu antes da rivalidade chega");
        }
        {
            var w = new World(3); var c = w.P[1]; c.shop.Have["a"] = 100; c.shop.Have["Carbon"] = 50; w.Run(4);
            Ok(c.t.Propose(2, "", World.G("a", 10), none, escort: true) == null && c.t.Propose(2, "", World.G("a", 10), none, escort: true) != null, "o carvão de uma escolta não serve para duas");
            w.Run(1); w.P[2].t.Accept(w.Last(2)); w.Run(4); c.shop.Have["Carbon"] = 100; c.t.Propose(2, "", World.G("a", 10), none, 3, escort: true); w.Run(1); w.P[2].t.Accept(w.Last(2)); w.Run(8, 700); w.Run(8, 700); w.Run(8, 700);
            var all = w.P[2].t.Deals.Where(d => d.Closed).ToList(); if (all.Count != 4 || all.Count(d => d.Escort) != 3) Console.WriteLine("   remessas " + all.Count + ", com escolta " + all.Count(d => d.Escort) + ", carvão " + c.shop.Count("Carbon")); Ok(all.Count == 4 && all.Count(d => d.Escort) == 3 && c.shop.Count("Carbon") == 0, "num contrato, cada remessa paga a escolta, e sem carvão vai sem ela");
        }
        {
            var w = new World(3); foreach (var p in w.P) { p.Value.t.Judge = 1; p.Value.shop.Have["c"] = 1000; } var h = w.P[1].t; h.Judging = true; h.Lots = () => new Auction { Lot = new Good { Tag = "d", Amount = 40, Temp = 300 }, Ask = "c", Least = 100, Left = 600 };
            w.Run(4); w.Run(5, 3100); w.Run(4); bool empty = false; w.P[2].t.Sold += (x, won) => empty = x.Void && !won; w.P[2].t.Offer(200); w.Run(4); h.Judging = false; foreach (var p in w.P) p.Value.t.Judge = 2; w.P[2].t.Judging = true; w.Run(4, 30);
            Ok(empty && w.P[2].t.MyBid == null && w.P[2].shop.Count("c") == 1000, "o anfitrião saiu com o leilão aberto: o lance volta logo");
        }
        {
            var w = new World(3); foreach (var p in w.P) { p.Value.t.Judge = 1; p.Value.shop.Have["c"] = 1000; } var h = w.P[1].t; h.Judging = true; h.Lots = () => new Auction { Lot = new Good { Tag = "d", Amount = 40, Temp = 300 }, Ask = "c", Least = 100, Left = 6000 };
            w.Run(4); w.Run(5, 3100); w.Run(4); w.P[2].t.Offer(200); w.Run(4); w.Off.Add(1); w.Run(8, 60); bool kept = w.P[2].t.MyBid != null; w.Off.Remove(1); w.Run(8); Ok(kept && w.P[2].t.MyBid != null && w.P[2].t.Lot != null, "anfitrião sem energia: o lance espera a luz voltar");
        }
        {
            var w = new World(3); foreach (var p in w.P) p.Value.t.Judge = 1; w.P[1].t.Judging = true; w.P[1].t.Utc = () => 5000; w.P[2].t.Utc = () => 4800; w.P[3].t.Utc = () => 5100; w.Run(4);
            Ok(w.P.Values.All(p => Math.Abs(p.t.Stamp - 5000) < 0.01), "relógio de PC errado não ganha planeta: vale a hora do anfitrião");
        }
    }
}
