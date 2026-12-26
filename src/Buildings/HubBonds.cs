using System.Collections.Generic;
using System.Linq;
using Intercolonial.Core;
using Intercolonial.UI;
using KSerialization;
using UnityEngine;

namespace Intercolonial.Buildings
{
    /// <summary>Laços entre colônias: quem fica amigo, quem foge numa carga e o bicho que ninguém pediu.</summary>
    public sealed partial class IntercolonialHub
    {
        /// <summary>Quem está de olho na doca, desde quando, e quando foi a última fuga e o último bicho.</summary>
        [Serialize] ulong runner; [Serialize] float packing, fled = -9000, crept = -9000;
        const float Rare = 6000;

        // ---- amizade ----

        /// <summary>Quem daqui chamou por último: é com ele que a resposta fala.</summary>
        ulong caller;

        void Bond(MinionIdentity m, Voice v, Partner p)
        {
            string home = ColonyName(p); if (!Bonds.Talked(m, v, p.Colony, home)) return;
            Report("friends", home, L.T("{0} e {1} não param de conversar", Folk.Name(m), Ui.Safe(v.Name)), "", p.Player);
            Notify("friends" + v.Uid, L.T("{0} fez um amigo em {1}", Folk.Name(m), Ui.Safe(home)), L.T("De tanto conversar no rádio, {0} e {1} viraram amigos. Falar um com o outro agora vale mais.", Folk.Name(m), Ui.Safe(v.Name)), NotificationType.Good, true, m.gameObject);
        }

        /// <summary>Alguém morreu longe daqui. Quem gostava dele sente.</summary>
        bool Grieve(ulong uid, string name, string safe, bool lived)
        {
            var sad = new List<string>();
            foreach (var m in Folk.Live.ToList())
            {
                var f = Folk.Of(m).Friends.Find(x => x.Uid == uid); if (f != null) f.Dead = true;
                if (!lived && (f == null || f.Talks < Bonds.Friendly)) continue;
                Bonds.Mourn(m); sad.Add(Folk.Name(m));
            }
            if (!lived && sad.Count > 0) Notify("grief" + uid, sad.Count == 1 ? L.T("{0} perdeu um amigo", sad[0]) : L.T("{0} perderam um amigo", string.Join(", ", sad)), L.T("{0} morreu em {1}. Eles se conheciam só pelo rádio, e isso bastava.", name, safe), NotificationType.BadMinor);
            return sad.Count > 0;
        }

        /// <summary>Dois amigos de rádio agora moram na mesma colônia.</summary>
        void Meeting(MinionIdentity m)
        {
            var all = Folk.Live.Where(x => x != m).ToList(); var me = Folk.Of(m);
            foreach (var o in all)
            {
                var f = Folk.Of(o).Friends.Find(x => x.Uid == me.Uid) ?? me.Friends.Find(x => x.Uid == Folk.Of(o).Uid); if (f == null || f.Talks < Bonds.Friendly) continue;
                foreach (var x in new[] { m, o }) x.GetComponent<Klei.AI.Effects>().Add(Bonds.Friend, true);
                Notify("meeting" + me.Uid, L.T("{0} e {1} se encontraram", Folk.Name(m), Folk.Name(o)), L.T("Os dois só se conheciam pelo rádio. {0} é mais baixo do que parecia.", Folk.Name(o)), NotificationType.Good, true, m.gameObject); return;
            }
        }

        // ---- fugitivo ----

        static float Stress(MinionIdentity m) => Db.Get().Amounts.Stress.Lookup(m.gameObject).value;

        /// <summary>De tempos em tempos: há alguém no limite? Ele avisa do jeito dele antes de sumir.</summary>
        void Restless()
        {
            var m = runner == 0 ? null : Folk.Find(runner);
            if (m != null && Stress(m) >= 60 && Clock - packing < 3000) return;
            if (runner != 0)
            {
                if (m != null && Stress(m) < 60) Notify("runner", L.T("{0} desfez as malas", Folk.Name(m)), L.T("Parece que aqui não é tão ruim assim."), NotificationType.Good, true, m.gameObject);
                runner = 0;
            }
            if (Clock - fled < Rare || Folk.Live.Count() < 4 || Contacts == 0) return;
            m = Folk.Live.Where(x => x.model == GameTags.Minions.Models.Standard && Stress(x) >= 85).OrderByDescending(Stress).FirstOrDefault(); if (m == null) return;
            runner = Folk.Of(m).Uid; packing = Clock;
            Notify("runner", L.T("{0} está de olho na doca", Folk.Name(m)), L.T("O estresse passou do limite, e tem uma mala escondida debaixo da cama. Se nada mudar em meio ciclo, a próxima carga pode levar mais do que mercadoria."), NotificationType.Bad, false, m.gameObject);
        }

        /// <summary>Uma carga sólida saiu: quem estava de malas prontas vai junto, se couber.</summary>
        void Escape(Deal d)
        {
            var m = runner == 0 || Clock - packing < 300 ? null : Folk.Find(runner);
            if (m == null || Stress(m) < 60 || d.Contract != 0 && d.Proxy != 0 || Folk.Staying < 3 || !d.Give.Any(g => DockStock.Instance.Sort(g.Tag) == 0)) return;
            if (Send(m, d.Colony, 1) != null) return;
            runner = 0; fled = Clock;
        }

        /// <summary>Manda alguém embora sem passar pela cabine. Quem recebe não precisa de uma.</summary>
        internal string Send(MinionIdentity m, ulong colony, int way, string note = "")
        {
            ulong player = Trading.PlayerOf(colony), uid = Folk.Of(m).Uid; if (player == 0) return L.T("Sem contato com essa colônia.");
            if (Folk.Leaving(uid)) return L.T("Já está de partida.");
            if (Folk.Staying < 2) return L.T("Alguém precisa ficar para apagar a luz.");
            var g = new Good { Tag = People.Tag(uid), Amount = 1, Temp = 300, Data = Person.Of(m).Pack() }; Person.Learn(new[] { g });
            DockStock.Leaving = uid;
            try { return g.Data.Length > People.MaxData ? L.T("A bagagem não coube.") : Trading.Move(player, With(colony), g, note, way); } finally { DockStock.Leaving = 0; }
        }

        // ---- abrigo ----

        /// <summary>Quem pode ser mandado para um lugar seguro. Alguém precisa ficar para apagar a luz.</summary>
        internal List<MinionIdentity> InDanger => Folk.Staying < 2 ? new List<MinionIdentity>() : Folk.Live.Where(m => Cabin.Unfit(m) == null && Folk.Of(m).Uid is ulong u && !Trading.Deals.Any(d => d.Mine && d.State == DealState.Open && d.Give.Any(g => g.Tag == People.Tag(u)))).OrderBy(Folk.Name).ToList();

        /// <summary>Pede abrigo para alguém. Quem recebe responde, mas não precisa de cabine.</summary>
        /// <returns>O motivo de não dar, ou null.</returns>
        internal string Shelter(MinionIdentity m, ulong colony) { Talk(); return Send(m, colony, 2, L.T("Aqui falta {0}.", Lacking(Need))); }

        /// <summary>Chegou escondido: até o jogador decidir, é visita.</summary>
        internal IEnumerable<Passport> Stowaways => Folk.All.Where(p => p.Came == 1 && Folk.Find(p.Uid) != null);
        internal void Keep(Passport p) { p.Came = 0; ClearNote("stow" + p.Uid); Trading.Post(p.From, "kept", p.Uid.ToString(), p.Name); Sounds.Ui(Sounds.Closed); }
        /// <returns>O motivo de não dar, ou null.</returns>
        internal string SendBack(Passport p)
        {
            var m = Folk.Find(p.Uid); if (m == null) return null;
            if (Trading.PlayerOf(p.From) == 0) return L.T("Sem contato com essa colônia.");
            if (Send(m, p.From, 3) is string no) return no;
            ClearNote("stow" + p.Uid); return null;
        }

        /// <returns>Falso se foi uma mudança comum.</returns>
        bool OnSneak(TradeEvent e, Deal d, Good g, bool mine, string name, ulong uid, ulong player)
        {
            if (d.Way != 1 && d.Way != 3) return false;
            string who = Ui.Safe(d.With), key = "stow" + uid; bool back = d.Way == 3;
            if (e == TradeEvent.Closed && mine)
            {
                Trading.Void(uid); Folk.Left(uid, d.Colony); ClearNote("runner"); if (!back) Report("fled", d.With, name, g.Tag, player);
                Notify(key, back ? L.T("{0} foi devolvido para {1}", name, who) : L.T("{0} fugiu", name), back ? L.T("Com um lanche para a viagem e um bilhete pregado na roupa.") : L.T("A cama está vazia, e a carga para {0} saiu mais pesada do que devia.", who), back ? NotificationType.Neutral : NotificationType.Bad);
            }
            else if (e == TradeEvent.Arrived)
            {
                Sounds.Ui(Sounds.Arrived); Trading.Forget(d.Colony, uid); var m = Folk.Find(uid); var p = m == null ? null : Folk.Of(m);
                if (p != null) { p.Came = (byte)(back ? 0 : 1); p.From = d.Colony; var s = Db.Get().Amounts.Stress.Lookup(m.gameObject); s.SetValue(Mathf.Min(s.value, 40)); } // ar novo
                Report(back ? "returned" : "stowaway", d.With, name, g.Tag, player);
                if (back) Notify(key, L.T("{0} voltou", name), L.T("{0} devolveu a encomenda. Ninguém comentou nada no jantar.", who), NotificationType.Neutral, false, m?.gameObject);
                else Notify(key, L.T("Tinha alguém na carga de {0}!", who), L.T("{0} veio escondido entre as caixas e pergunta se pode ficar.\n\nClique para decidir.", name), NotificationType.Event);
            }
            else if (e != TradeEvent.Closed) Mod.Log("A fuga não aconteceu: " + e);
            return true;
        }

        // ---- cargas com surpresas ----

        static readonly string[] critters = { "HatchBaby", "DreckoBaby", "LightBugBaby", "SquirrelBaby" };

        internal static int Luck;
        /// <summary>De vez em quando um bichinho se esconde num presente. O número da troca decide: abrir um save antigo não muda a sorte.</summary>
        void Critter(Deal d)
        {
            if (d.Give.Count > 0 || d.Fast || d.Contract != 0 || d.Pays != 0 || d.Bet != null || d.Get.Any(g => DockStock.Instance.Sort(g.Tag) != 0) || Clock - crept < Rare) return;
            if ((int)(d.Id % 100) >= (d.Surprise ? 25 : 10) + Luck) return;
            string id = critters[(int)(d.Id / 100 % (ulong)critters.Length)]; var pre = Assets.TryGetPrefab(id); var at = DockStock.Landing; if (pre == null || at == null) return;
            crept = Clock; var go = Util.KInstantiate(pre, Grid.CellToPosCBC(Grid.PosToCell(at), Grid.SceneLayer.Creatures)); go.SetActive(true);
            string what = STRINGS.UI.StripLinkFormatting(go.GetProperName()); Report("critter", d.With, what, id, Trading.PlayerOf(d.Colony));
            Notify("critter", L.T("Tinha um bicho no presente"), L.T("{0} veio junto com a carga de {1}. Ninguém pediu, e agora ninguém devolve.", what, Ui.Safe(d.With)), NotificationType.Good, false, go);
        }

        /// <summary>Se a carga trouxe germes, o aviso diz de quem foi a gentileza. Vazio se veio limpa.</summary>
        static string Souvenir(Deal d)
        {
            var g = d.Get.Where(x => x.Germ != "" && x.Germs > 0 && !Buildings.Arts.Is(x.Tag)).OrderByDescending(x => x.Germs).FirstOrDefault(); var s = g == null ? null : Db.Get().Diseases.TryGet(g.Germ);
            return s == null ? "" : "\n\n" + L.T("Veio com {0}. Lembrancinha de {1}.", STRINGS.UI.StripLinkFormatting(s.Name), Ui.Safe(d.With));
        }
    }
}
