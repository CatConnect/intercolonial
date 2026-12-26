using System.Collections.Generic;
using System.Linq;
using Intercolonial.Core;
using Intercolonial.UI;
using KSerialization;
using UnityEngine;
using Route = Intercolonial.Core.Route;

namespace Intercolonial.Buildings
{
    /// <summary>A vizinhança: relações, leilão, bandeiras e pirataria, do lado de quem joga.</summary>
    public sealed partial class IntercolonialHub
    {
        /// <summary>Assaltos já decididos a foguetes no ar: "foguete\tcolônia\tparte". Colônia zero: resistiu.</summary>
        [Serialize] List<string> boarded = new List<string>();
        /// <summary>Quantos foguetes já saíram daqui. Muda a sorte de cada viagem.</summary>
        [Serialize] int flights;
        /// <summary>O número da viagem de cada foguete: outro lançamento não muda a sorte desta.</summary>
        [Serialize] Dictionary<int, int> voyages = new Dictionary<int, int>();
        int Voyage(int ship) => voyages != null && voyages.TryGetValue(ship, out int n) ? n : 0;

        void NeighborsStart()
        {
            Trading.Turned += OnTurned; Trading.Warned += OnWarned; Trading.Sold += OnSold; Trading.Announced += OnLot; Trading.Raided += OnRaided; Trading.Boarded += OnBoarded;
            Trading.Planted += f => { if (f.Colony != Trading.Colony) Report("flag", f.Name, SpaceMap.NameOf(f.Dest), "", Trading.PlayerOf(f.Colony)); };
            Trading.Beaten += OnBeaten; Trading.Lots = PickLot; Trading.Flights = Flights; Trading.Planet = SpaceMap.Mark; Trading.Utc = () => (System.DateTime.UtcNow - new System.DateTime(2024, 1, 1)).TotalSeconds;
        }

        void Neighbors()
        {
            var s = Mod.Room.Session; Trading.Judging = s.State == SessionState.Hosting; Trading.Judge = s.HostId;
            if (Online) foreach (var p in s.Players.ToArray())
            {
                // Entre rivais o rádio cala, mas quem veio de lá ainda manda recado.
                var t = p.Online && Found(p.Id) ? Trading.With(p.Id) : null; if (t == null || Trading.Now(t.Colony) != Stance.Rival) continue;
                if (wrote.TryGetValue(t.Colony, out float when) && Clock - when < 1200) continue;
                var m = Folk.Live.Where(x => Folk.Of(x).HomeId == t.Colony && Folk.Of(x).Came == 0).OrderBy(_ => Random.value).FirstOrDefault(); if (m != null) Expat(m, t.Colony);
            }
        }

        /// <summary>Quem se mudou para a base de um rival continua contando para casa o que vê.</summary>
        void Expat(MinionIdentity m, ulong colony) { wrote[colony] = Clock; var g = Gossip.Pick(colony); Trading.Post(colony, "expat", Folk.Name(m), g[0], g[1], g[2], g[3]); }
        readonly Dictionary<ulong, float> wrote = new Dictionary<ulong, float>();

        // ---- relações ----

        void OnTurned(Tie t, Stance was)
        {
            // Foguete que já estava no céu volta em paz.
            if (t.Now == Stance.Rival) foreach (var s in Ships()) if (!boarded.Any(b => b.StartsWith(s.id + "\t"))) boarded.Add(s.id + "\t0\t0");
            if (Gone) return; string who = Ui.Safe(NameNow(t)), key = "tie" + t.Colony; ulong player = Trading.PlayerOf(t.Colony); Mod.Log("Relação com " + who + ": " + was + " -> " + t.Now);
            if (t.Now == Stance.Ally) { Sounds.Ui(Sounds.Found); Report("ally", NameNow(t), "", "", player); Notify(key, L.T("Aliança com {0}", who), TieScreen.About(Stance.Ally), NotificationType.Good); }
            else if (t.Now == Stance.Rival) { Sounds.Ui(Sounds.Undone); Report("rival", NameNow(t), "", "", player); Notify(key, L.T("{0} agora é rival", who), TieScreen.About(Stance.Rival), NotificationType.Bad); }
            else if (was == Stance.Rival) { Sounds.Ui(Sounds.Found); Report("peace", NameNow(t), "", "", player); Notify(key, L.T("Paz com {0}", who), L.T("Os contratos voltam a andar. Ninguém pediu desculpa, mas já é alguma coisa."), NotificationType.Good); }
            else Notify(key, L.T("A aliança com {0} acabou", who), L.T("Sem briga: cada um no seu canto, trocando como antes."), NotificationType.Neutral);
        }

        string NameNow(Tie t) { string s = With(t.Colony); return s != "" ? s : t.With; }

        void OnWarned(Tie t)
        {
            if (Gone) return; string who = Ui.Safe(NameNow(t)), key = "tie" + t.Colony; Talk();
            if (t.TheirNext == Stance.Ally) Notify(key, L.T("{0} quer uma aliança", who), L.T("Só vale se os dois quiserem.") + "\n\n" + L.T("Clique e abra Relações para responder."), NotificationType.Event);
            else if (t.TheirNext == Stance.Rival) Notify(key, L.T("{0} declarou rivalidade", who), L.T("Começa a valer em um ciclo. Carga que já saiu chega."), NotificationType.Bad);
            else if (t.Theirs == Stance.Rival) Notify(key, L.T("{0} quer fazer as pazes", who), L.T("A paz precisa dos dois.") + "\n\n" + L.T("Clique e abra Relações para responder."), NotificationType.Event);
        }

        // ---- leilão ----

        /// <summary>O que é raro e o que se pede em troca. Os primeiros lotes são mais simples, e os últimos, coisa de foguete.</summary>
        static readonly KeyValuePair<string, float>[] rare =
        {
            new KeyValuePair<string, float>("Steel", 200), new KeyValuePair<string, float>("Diamond", 200), new KeyValuePair<string, float>("Polypropylene", 200), new KeyValuePair<string, float>("Glass", 300), new KeyValuePair<string, float>("Tungsten", 100),
            new KeyValuePair<string, float>("Fullerene", 20), new KeyValuePair<string, float>("Isoresin", 30), new KeyValuePair<string, float>("Niobium", 20), new KeyValuePair<string, float>("TempConductorSolid", 50), new KeyValuePair<string, float>("SuperInsulator", 50)
        };
        static readonly string[] common = { "Algae", "Dirt", "SandStone", "Cuprite", "Carbon", "IronOre", "Salt", "Fertilizer" };

        static Auction PickLot()
        {
            var can = rare.Take(GameUtil.GetCurrentCycle() < 60 ? 5 : rare.Length).Where(x => DockStock.Instance.Tradable(x.Key)).ToList(); var pay = common.Where(DockStock.Instance.Tradable).ToList(); if (can.Count == 0 || pay.Count == 0) return null;
            var lot = can[Random.Range(0, can.Count)]; return new Auction { Lot = new Good { Tag = lot.Key, Amount = lot.Value, Temp = 300 }, Ask = pay[Random.Range(0, pay.Count)], Least = 100, Left = 900 };
        }

        void OnLot(Auction a)
        {
            if (Gone) return; Talk(); Sounds.Near(Sounds.Signal);
            Notify("lot", L.T("Um mercador está de passagem"), L.T("Ele traz {0} e quer {1}. Cada colônia dá um lance escondido, e o maior leva.\n\nClique para dar um lance.", DockStock.Show(a.Lot), DockStock.Name(a.Ask)), NotificationType.Event);
        }

        void OnSold(Bid b, bool won)
        {
            if (Gone) return; string lot = DockStock.Show(b.Lot);
            if (won) { Sounds.Ui(Sounds.Found); Report("auction", "", lot, b.Lot.Tag, Mod.Room?.LocalId ?? 0); Notify("lot", L.T("O lote é seu!"), L.T("{0} está a caminho. Custou {1}.", lot, DockStock.Show(b.Goods)), NotificationType.Good); }
            else if (b.Void) Notify("lot", L.T("O mercador foi embora"), L.T("Quem conduzia o leilão saiu da sala. O seu lance voltou: {0}.", DockStock.Show(b.Goods)), NotificationType.Neutral);
            else { Sounds.Ui(Sounds.Undone); Notify("lot", L.T("Outra colônia deu mais"), L.T("{0} foi para outro lugar. O seu lance voltou: {1}.", lot, DockStock.Show(b.Goods)), NotificationType.Neutral); }
        }

        // ---- pirataria ----

        void OnRaided(Deal d, Partner p, List<Good> loot) => Robbery(p, loot, d.Escort, L.T("na carga de {0}", Ui.Safe(d.With)));

        void Robbery(Partner p, List<Good> loot, bool escort, string where)
        {
            if (Gone) return; string who = ColonyName(p); bool told = escort || Random.value < 0.5f; string thief = told ? L.T("Uma testemunha jura que foi gente de {0}.", Ui.Safe(who)) : L.T("Ninguém viu quem foi.");
            Sounds.Near(Sounds.Undone); Talk();
            if (loot.Count > 0) { Report("robbed", told ? who : "", DockStock.Show(loot), loot[0].Tag, told ? p.Player : 0); Notify("raid", L.T("Piratas!"), L.T("Mexeram {0}, e levaram {1}.", where, DockStock.Show(loot)) + " " + thief, NotificationType.Bad); }
            else { Report("resisted", told ? who : "", "", "", told ? p.Player : 0); Notify("raid", L.T("Tentaram um assalto"), L.T("Mexeram {0}, mas não levaram nada.", where) + " " + thief, NotificationType.BadMinor); }
        }

        /// <returns>Falso se é uma troca comum.</returns>
        bool OnOutlaw(TradeEvent e, Deal d)
        {
            string who = Ui.Safe(d.With), key = "trade" + d.Id;
            if (d.Way == 4)
            {
                if (d.Mine) return true; // quem perdeu já soube pelo aviso do assalto
                if (e == TradeEvent.Closed) { Sounds.Ui(Sounds.Closed); Report("raid", d.With, DockStock.Show(d.Get), d.Get.First().Tag, Trading.PlayerOf(d.Colony)); Notify(key, L.T("O assalto deu certo"), L.T("{0} mudou de dono e está a caminho. Aja naturalmente.", DockStock.Show(d.Get)), NotificationType.Good); }
                else if (e == TradeEvent.Arrived) { Sounds.Ui(Sounds.Arrived); Notify(key, L.T("Chegou uma carga sem remetente"), DockStock.Show(d.Get), NotificationType.Good, true, DockStock.Where(d.Get)); }
                return true;
            }
            if (d.Way == 5)
            {
                if (e != TradeEvent.Closed) return true;
                if (d.Owes) Notify(key, L.T("Pedágio de {0}", who), L.T("O seu foguete passou por um planeta com dono. Você deve {0}.\n\nClique para pagar.", DockStock.Show(d.Promise)), NotificationType.Neutral);
                else Notify(key, L.T("{0} passou pelo seu planeta", who), L.T("E ficou devendo o pedágio: {0}.", DockStock.Show(d.Promise)), NotificationType.Good, true);
                return true;
            }
            if (d.Colony != Trading.Merchant) return false;
            if (e == TradeEvent.Arrived) { Sounds.Ui(Sounds.Arrived); Notify(key, L.T("O lote do mercador chegou"), DockStock.Show(d.Get), NotificationType.Good, true, DockStock.Where(d.Get)); }
            return true;
        }

        bool OnNeighborMail(Partner p, Letter l, string who, string safe)
        {
            if (l.Kind == "raided")
            {
                if (l[0] == "wait") Notify("raid", L.T("Pegamos o foguete"), L.T("Quando ele pousar em {0}, parte da carga vem para cá.", safe), NotificationType.Good);
                else if (l[0] == "safe") { Sounds.Ui(Sounds.Undone); Notify("raid", L.T("O assalto deu errado"), L.T("A carga resistiu, e {0} já sabe que alguém tentou.", safe), NotificationType.Neutral); }
                else Notify("raid", L.T("Tarde demais"), L.T("Quando os piratas chegaram, a carga já tinha passado."), NotificationType.Neutral);
                return true;
            }
            if (l.Kind != "expat") return false;
            int.TryParse(l[4], out int seed); string text = Rumors.Tell(l[1], Ui.Safe(l[2]), Ui.Safe(l[3]), seed), name = Ui.Safe(l[0]); if (text == "") return true;
            Report("expat", who, L.T("{0} escreveu de {1}: {2}", name, safe, text), "", p.Player); Talk(3); Notify("expat", L.T("Recado de {0}", name), L.T("Mora em {0}, mas não esqueceu daqui. \"{1}\"", safe, text), NotificationType.Neutral, true); return true;
        }

        // ---- foguetes ----

        /// <summary>Os foguetes no ar com porão de sólidos, para os rivais.</summary>
        List<Route> Flights()
        {
            var l = new List<Route>(); var m = SpacecraftManager.instance; if (m == null || DlcManager.FeatureClusterSpaceEnabled()) return l;
            foreach (var s in Ships())
            {
                if (s.GetTimeLeft() > s.GetDuration() / 2 || boarded.Any(b => b.StartsWith(s.id + "\t")) || s.launchConditions == null || !s.launchConditions.rocketModules.Any(r => r != null && r.GetComponent<CargoBay>() is CargoBay c && c.storageType == CargoBay.CargoType.Solids)) continue;
                var best = m.GetSpacecraftDestination(s.id)?.recoverableElements.Keys.Select(ElementLoader.FindElementByHash).FirstOrDefault(e => e != null && e.IsSolid && DockStock.Instance.Tradable(e.tag.Name));
                if (best != null) l.Add(new Route { Id = (ulong)(s.id + 1), Tag = best.tag.Name, Luck = s.id + "|" + Voyage(s.id) + "|" + Trading.Colony });
            }
            return l;
        }

        static List<Spacecraft> Ships() { var m = SpacecraftManager.instance; return m == null || DlcManager.FeatureClusterSpaceEnabled() ? new List<Spacecraft>() : m.GetSpacecraft().Where(s => s.state == Spacecraft.MissionState.Underway).ToList(); }

        void OnBoarded(Route r, Partner p, int share)
        {
            if (Gone) return; boarded.Add((int)(r.Id - 1) + "\t" + (share > 0 ? p.Colony : 0) + "\t" + share + "\t" + r.Luck);
            if (share == 0) Robbery(p, new List<Good>(), false, L.T("num foguete em voo"));
        }

        internal void Launched(int ship) { flights++; (voyages ?? (voyages = new Dictionary<int, int>()))[ship] = flights; boarded.RemoveAll(b => b.StartsWith(ship + "\t")); }

        /// <summary>O porão de um foguete acabou de se encher na chegada: a parte dos piratas sai antes de alguém ver.</summary>
        internal void Unloaded(int ship, CargoBay bay)
        {
            var b = boarded.Find(x => x.StartsWith(ship + "\t"))?.Split('\t'); string luck = ship + "|" + Voyage(ship) + "|" + Trading.Colony;
            // Voltei para antes do assalto: a parte que o pirata já tem sai do porão agora.
            if (b == null || b[1] == "0") { ulong thief = Trading.Thief(luck); if (thief != 0) b = new[] { ship + "", thief + "", "100", luck }; }
            if (b == null || b[1] == "0" || bay.storageType != CargoBay.CargoType.Solids) return;
            float share = int.Parse(b[2]) / 100f; ulong colony = ulong.Parse(b[1]); var loot = new List<Good>();
            foreach (var g in bay.storage.items.Where(i => i != null).Select(i => i.GetComponent<PrimaryElement>()).Where(e => e != null && DockStock.Instance.Tradable(e.PrefabID().Name)).ToList())
            {
                float n = Mathf.Floor(g.Mass * share); if (n < 1 || !DockStock.ByMass(g.PrefabID().Name)) continue;
                loot.Add(new Good { Tag = g.PrefabID().Name, Amount = n, Temp = g.Temperature });
            }
            boarded.RemoveAll(x => x.StartsWith(ship + "\t")); if (loot.Count == 0) return;
            loot = loot.GroupBy(g => g.Tag).Select(g => new Good { Tag = g.Key, Amount = g.Sum(x => x.Amount), Temp = g.First().Temp }).ToList();
            loot = Trading.Lose(colony, loot, b.Length > 3 ? b[3] : luck); if (loot.Count == 0) return; // um save antigo: o pirata já tem a parte dele
            foreach (var t in loot)
            {
                float left = t.Amount;
                foreach (var g in bay.storage.items.Where(i => i != null && i.PrefabID().Name == t.Tag).Select(i => i.GetComponent<PrimaryElement>()).ToList()) { float n = Mathf.Min(left, g.Mass); g.Mass -= n; left -= n; }
            }
            ulong player = Trading.PlayerOf(colony); Robbery(Trading.With(player) ?? new Partner { Colony = colony }, loot, false, L.T("no porão do foguete"));
        }

        /// <summary>Um foguete daqui voltou de um planeta.</summary>
        internal void Returned(SpaceDestination to)
        {
            if (to == null || !to.GetDestinationType().visitable || to.type == Db.Get().SpaceDestinationTypes.Wormhole.Id || SpaceMap.Mark(to.id) == 0) return;
            string me = SaveGame.Instance.BaseName; var old = Trading.Land(to.id, me, Trading.Stamp); if (old != null) return;
            string planet = SpaceMap.NameOf(to.id); Sounds.Ui(Sounds.Found); Report("flag", "", planet, "", Mod.Room?.LocalId ?? 0);
            Notify("flag" + to.id, L.T("A bandeira é nossa em {0}", planet), L.T("Fomos os primeiros. Com a rota conhecida, os próximos foguetes para lá vão mais rápido, e dá para cobrar pedágio no Mapa Estelar."), NotificationType.Good);
        }

        void OnBeaten(Flag mine, Flag theirs)
        {
            if (Gone || mine.Colony != Trading.Colony) return; string planet = SpaceMap.NameOf(mine.Dest); Sounds.Ui(Sounds.Undone);
            Notify("flag" + mine.Dest, L.T("{0} chegou antes em {1}", Ui.Safe(theirs.Name), planet), L.T("A diferença foi pouca, mas a bandeira de lá é deles."), NotificationType.BadMinor);
        }
    }
}
