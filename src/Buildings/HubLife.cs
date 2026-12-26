using System.Collections.Generic;
using System.Linq;
using Intercolonial.Core;
using Intercolonial.UI;
using KSerialization;
using UnityEngine;

namespace Intercolonial.Buildings
{
    /// <summary>A vida entre as colônias: fofoca, dívida, aposta, batismo e o livro que guarda tudo.</summary>
    public sealed partial class IntercolonialHub
    {
        [Serialize] private byte[] folk;
        /// <summary>O livro da galáxia: "edição\tnotícia", da primeira à última.</summary>
        [Serialize] private List<string> book = new List<string>();
        const int MaxBook = 500;
        /// <summary>Quando cada colônia ouviu algo daqui pela última vez.</summary>
        readonly Dictionary<ulong, float> told = new Dictionary<ulong, float>();
        float looked, opened;

        static float Clock => GameClock.Instance.GetTime();

        void LifeStart()
        {
            Folk.Load(folk); Gossip.Clear(); opened = Clock;
            Trading.Mailed += OnMail; Trading.DebtNews += OnDebt; NeighborsStart();
            Trading.Fits = g => Person.Read(g.Data)?.Uid == People.Uid(g.Tag); Trading.NameOf = id => Mod.Room?.Session.NameOf(id) ?? ""; foreach (var d in Trading.Deals) { Person.Learn(d.Give); Person.Learn(d.Get); }
            Trading.Fair = b => b.Who == 0 || Folk.Find(b.Who) != null;
            Game.Instance.Subscribe((int)GameHashes.DuplicantDied, OnDied);
            Game.Instance.Subscribe((int)GameHashes.ResearchComplete, Gossip.Learned);
        }

        void LifeEnd()
        {
            if (Game.Instance == null) return;
            Game.Instance.Unsubscribe((int)GameHashes.DuplicantDied, OnDied);
            Game.Instance.Unsubscribe((int)GameHashes.ResearchComplete, Gossip.Learned);
        }

        /// <summary>Repara na base e, se faz tempo que ninguém conversa, deixa escapar uma fofoca assim mesmo.</summary>
        void Life(float dt)
        {
            if ((looked += dt) < 10) return; looked = 0;
            Gossip.Look(); Restless(); if (Mod.Room == null) return; Neighbors(); if (!Online) return; Again();
            foreach (var p in Mod.Room.Session.Players.ToArray())
            {
                var t = p.Online && Found(p.Id) ? Trading.With(p.Id) : null; if (t == null || Trading.Now(t.Colony) == Stance.Rival) continue; // entre rivais, o rádio cala
                if (!told.TryGetValue(t.Colony, out float when)) told[t.Colony] = when = Clock - 600; // a primeira vem logo, para o silêncio não ser a primeira impressão
                if (Clock - when > 900) TellTale(t.Colony);
            }
        }

        /// <summary>Uma colônia recomeçada se apresenta aos amigos uma vez, e aceita dote por alguns ciclos.</summary>
        void Again()
        {
            if (Trading.MySos?.Need == Trading.Dowry) { if (Clock - dowry > 3000) Trading.StopSos(); return; }
            if (dowry >= 0 || Contacts == 0 || !SecondChance.Here) return;
            dowry = Clock; Trading.CallSos(Trading.Dowry); Talk();
        }
        [KSerialization.Serialize] float dowry = -1;

        void TellTale(ulong colony) { told[colony] = Clock; Trading.Post(colony, "rumor", Gossip.Pick(colony)); }

        // ---- papo no rádio ----

        internal static Voice VoiceOf(MinionIdentity m, bool reply = false) => new Voice { Uid = Folk.Of(m).Uid, Name = Folk.Name(m), Reply = reply, Skill = Bonds.Best(m)?.attribute.Id ?? "", Level = Bonds.Best(m)?.GetLevel() ?? 0, Face = m.model == GameTags.Minions.Models.Standard ? m.nameStringKey ?? "" : "" };

        /// <summary>Um duplicante daqui acabou de conversar. A outra colônia ouve a voz dele e o que ele tinha para contar.</summary>
        internal void Chatted(MinionIdentity m)
        {
            var p = Mod.Room?.Session.Players.Where(x => x.Online && x.Id != Mod.Room.LocalId && Found(x.Id) && Trading.With(x.Id) != null && (Trading.Now(Trading.With(x.Id).Colony) != Stance.Rival || Folk.Of(m).HomeId == Trading.With(x.Id).Colony)).OrderBy(x => Random.value).FirstOrDefault(); if (p == null) return;
            ulong there = Trading.With(p.Id).Colony; caller = Folk.Of(m).Uid; Trading.Hail(p.Id, VoiceOf(m)); if (Trading.Now(there) == Stance.Rival) Expat(m, there); else TellTale(there);
            Report("chat", p.Colony, Folk.Name(m), "", p.Id);
        }

        float hailed = -1000;
        void OnHailed(Partner p, Voice v)
        {
            if (Gone || !Online) return;
            if (v.Reply) { var who = Folk.Find(caller); if (who != null) Bond(who, v, p); return; }
            if (Clock - hailed < 100) return;
            var m = Folk.Live.Where(x => !x.HasTag(GameTags.Asleep) && !x.HasTag(GameTags.Incapacitated) && !x.GetComponent<Klei.AI.Effects>().HasEffect(RadioChat.Tired)).OrderByDescending(x => Folk.Of(x).Friends.Find(f => f.Uid == v.Uid)?.Talks ?? 0).ThenBy(x => Random.value).FirstOrDefault();
            if (m == null) return;
            Bond(m, v, p); hailed = Clock; RadioChat.Give(m.gameObject); Talk(); Trading.Hail(p.Player, VoiceOf(m, true));
            PopFXManager.Instance.SpawnFX(Faces.Of(p.Player), L.T("Papo com {0}", Ui.Safe(v.Name)), m.transform, Vector3.up * 1.5f, 4f);
        }

        // ---- cartas ----

        string ColonyName(Partner p) => Mod.Room?.Session.Players.Find(x => x.Id == p.Player)?.Colony ?? "";

        void OnMail(Partner p, Letter l)
        {
            if (Gone) return;
            Heard(p.Player); string who = ColonyName(p), safe = Ui.Safe(who); if (OnFolkMail(p, l, who, safe) || OnNeighborMail(p, l, who, safe)) return;
            switch (l.Kind)
            {
                case "rumor":
                {
                    int.TryParse(l[3], out int seed); string text = Rumors.Tell(l[0], Ui.Safe(l[1]), Ui.Safe(l[2]), seed); if (text == "") return;
                    if (Rumors.Weight(l[0]) > 0) Report("rumor", who, text, "", p.Player); Talk(3); // mania não é notícia
                    Mod.Room.Session.Overhear(L.T("Ouvido no rádio, de {0}: {1}", who, text));
                    Bubble("crew_state_noisey", text.Length > 60 ? L.T("Fofoca de {0}!", safe) : text);
                    if (!HubSideScreen.IsOpen) Notify("rumor", L.T("Fofoca de {0}!", safe), text, NotificationType.Neutral, true);
                    return;
                }
                case "dead":
                {
                    ulong.TryParse(l[0], out ulong uid); Trading.Forget(p.Colony, uid);
                    Report("lost", who, Rumors.Tell("dead", Ui.Safe(l[1]), "", (int)(l.Id % 2)), "", p.Player); Talk();
                    if (!Grieve(uid, Ui.Safe(l[1]), safe, false)) Notify("dead" + uid, L.T("{0} morreu em {1}", Ui.Safe(l[1]), safe), L.T("A notícia veio pelo rádio. O outro lado ficou em silêncio um tempo."), NotificationType.Neutral);
                    return;
                }
                case "name":
                    if (l[1].Trim() == "") return;
                    var old = Trading.Await(l); if (old != null && old.Id != l.Id) Trading.Post(p.Colony, "unnamed", old[1]); Talk(); Sounds.Near(Sounds.Signal);
                    Notify("name" + p.Colony, L.T("{0} quer batizar alguém", safe), (l[0] == "geyser" ? L.T("Sugestão de nome para um gêiser daqui: \"{0}\"", Ui.Safe(l[1])) : L.T("Sugestão de nome para um duplicante daqui: \"{0}\"", Ui.Safe(l[1]))) + "\n\n" + L.T("Clique para responder."), NotificationType.Event);
                    return;
                case "named":
                    Report("named", who, L.T("{0} agora se chama {1}", Ui.Safe(l[0]), Ui.Safe(l[1])), "", p.Player); Sounds.Ui(Sounds.Closed);
                    Notify("named" + p.Colony, L.T("O batismo pegou em {0}", safe), L.T("{0} agora se chama {1}", Ui.Safe(l[0]), Ui.Safe(l[1])) + ".", NotificationType.Good, true);
                    return;
                case "unnamed":
                    Notify("named" + p.Colony, L.T("{0} recusou o batismo", safe), L.T("\"{0}\" vai ter que esperar outra pessoa.", Ui.Safe(l[0])), NotificationType.Neutral, true);
                    return;
            }
        }

        void OnDied(object data)
        {
            var go = data as GameObject; var m = go == null ? null : go.GetComponent<MinionIdentity>(); if (Gone || m == null) return;
            var pass = Folk.Of(m); if (pass.Dead) return; if (Clock - opened < 2) { pass.Dead = true; return; } // o jogo repete o aviso ao abrir um save com um corpo no chão
            pass.Dead = true; foreach (var d in Trading.Deals.Where(d => d.Mine && d.Way != 0 && d.State == DealState.Open && d.Give.Any(g => g.Tag == People.Tag(pass.Uid))).ToList()) Trading.Refuse(d);
            Trading.Witness("dead", pass.Uid);
            foreach (ulong c in Trading.Heard.Union(new[] { pass.HomeId }).Where(c => c != 0)) Trading.Post(c, "dead", pass.Uid.ToString(), Folk.Name(m)); Report("fallen", "", Folk.Name(m), "", 0);
        }

        // ---- batismo ----

        /// <summary>Quem ou o que pode ganhar um nome aqui.</summary>
        internal static List<KSelectable> Nameable(string kind) => kind == "geyser"
            ? Components.Geysers.GetItems(ClusterManager.Instance.activeWorldId).Where(g => g != null && Grid.IsVisible(Grid.PosToCell(g))).Select(g => g.GetComponent<KSelectable>()).ToList()
            : Folk.Live.Select(m => m.GetComponent<KSelectable>()).ToList();

        internal void Baptize(Letter l, KSelectable who)
        {
            string old = STRINGS.UI.StripLinkFormatting(who.GetName()), name = Ui.Safe(Codec.Clip(l[1].Trim(), 30));
            var m = who.GetComponent<MinionIdentity>(); if (m != null) { m.SetName(name); Folk.Of(m); } else who.GetComponent<UserNameable>()?.SetName(name);
            Trading.Answered(l); Trading.Post(l.Colony, "named", old, name); ClearNote("name" + l.Colony);
            Report("named", With(l.Colony), L.T("{0} agora se chama {1}", Ui.Safe(old), name), "", Trading.PlayerOf(l.Colony));
            PopFXManager.Instance.SpawnFX(Faces.Of(Trading.PlayerOf(l.Colony)), name, who.transform, Vector3.up * 1.5f, 4f); Sounds.Ui(Sounds.Closed);
        }

        internal void RefuseName(Letter l) { Trading.Answered(l); Trading.Post(l.Colony, "unnamed", l[1]); ClearNote("name" + l.Colony); }

        /// <summary>O nome de uma colônia que está na sala agora, ou o das trocas passadas.</summary>
        internal string With(ulong colony) { var p = Mod.Room?.Session.Players.Find(x => x.Id == Trading.PlayerOf(colony)); return p != null ? p.Colony : Trading.Deals.LastOrDefault(d => d.Colony == colony)?.With ?? ""; }

        // ---- dívida e aposta ----

        void OnDebt(DebtEvent e, Debt d)
        {
            string who = Ui.Safe(d.With), goods = DockStock.Show(d.Goods), key = "debt" + d.Id; ulong player = Trading.PlayerOf(d.Colony);
            Mod.Log("Fiado #" + d.Id % 1000 + " " + e + (d.Mine ? ", meu" : ", do outro") + ": " + goods + ".");
            string icon = d.Goods.First().Tag;
            if (e == DebtEvent.Late)
            {
                Report(d.Mine ? "mylate" : "late", d.With, goods, icon, player);
                if (d.Mine) Notify(key, L.T("Dívida vencida com {0}", who), L.T("Você ficou devendo {0}. O jornal já sabe.\n\nClique para pagar.", goods), NotificationType.Bad);
                else Notify(key, L.T("{0} não pagou no prazo", who), L.T("Falta receber: {0}\n\nO jornal vai adorar.", goods), NotificationType.BadMinor);
            }
            else if (e == DebtEvent.Paid)
            {
                Report(d.Late ? "paidlate" : "paid", d.Mine ? "" : d.With, goods, icon, player);
                Notify(key, d.Mine ? L.T("Dívida com {0} paga", who) : L.T("{0} pagou o fiado", who), goods, NotificationType.Good, true);
            }
            else Notify(key, L.T("{0} perdoou a sua dívida", who), L.T("Você não deve mais: {0}", goods), NotificationType.Good);
        }

        /// <returns>Falso se não é assunto de aposta nem de fiado, e vale o aviso comum das trocas.</returns>
        bool OnWager(TradeEvent e, Deal d)
        {
            string who = Ui.Safe(d.With), key = "trade" + d.Id;
            if (d.Pays != 0 && e == TradeEvent.Closed) return true; // quem avisa é a dívida
            if (d.Bet == null)
            {
                if (d.Promise == null || e != TradeEvent.Offered) return false;
                Talk(); Notify(key, d.Owes ? L.T("{0} oferece fiado", who) : L.T("{0} pede fiado", who), d.Owes ? L.T("Recebemos agora: {0}\nPagamos em {1} ciclos: {2}\n\nClique para responder.", DockStock.Show(d.Get), d.Due, DockStock.Show(d.Promise)) : L.T("Enviamos agora: {0}\nPagam em {1} ciclos: {2}\n\nClique para responder.", DockStock.Show(d.Give), d.Due, DockStock.Show(d.Promise)), NotificationType.Event);
                return true;
            }
            string mine = DockStock.Show(d.Give), theirs = DockStock.Show(d.Get), about = BetText(d);
            if (e == TradeEvent.Offered) { Talk(); Notify(key, L.T("{0} quer apostar", who), about + "\n" + L.T("Você ganha: {0}\nVocê arrisca: {1}\n\nClique para responder.", theirs, mine), NotificationType.Event); return true; }
            if (e == TradeEvent.Closed) { Sounds.Ui(Sounds.Closed); Notify(key, L.T("Aposta fechada com {0}", who), about, NotificationType.Good, true); return true; }
            if (e == TradeEvent.BetWon) { Sounds.Ui(Sounds.Found); Report("betwon", d.With, theirs, d.Get.First().Tag, Trading.PlayerOf(d.Colony)); Notify(key, L.T("Você ganhou a aposta com {0}", who), about + "\n\n" + L.T("O prêmio está a caminho: {0}. A sua parte já voltou.", theirs), NotificationType.Good); return true; }
            if (e == TradeEvent.BetLost) { Sounds.Ui(Sounds.Undone); Report("betlost", d.With, mine, d.Give.First().Tag, Trading.PlayerOf(d.Colony)); Notify(key, L.T("Você perdeu a aposta com {0}", who), about + "\n\n" + L.T("Foi embora: {0}", mine), NotificationType.BadMinor); return true; }
            if (e == TradeEvent.BetVoid) { Notify(key, L.T("Aposta com {0} anulada", who), about + "\n\n" + L.T("Não dá mais para saber. Cada um ficou com o seu."), NotificationType.Neutral); return true; }
            return false;
        }

        /// <summary>A aposta em palavras, do ponto de vista desta colônia.</summary>
        internal static string BetText(Bet b, string with)
        {
            string where = b.Here ? L.T("aqui") : L.T("em {0}", Ui.Safe(with)), who = Ui.Safe(b.Name);
            string what = b.About == "rocket" ? L.T("Um foguete decola {0}", where)
                : b.About == "wet" ? b.Who == 0 ? L.T("Alguém não chega ao banheiro {0}", where) : L.T("{0} não chega ao banheiro {1}", who, where)
                : b.About == "break" ? b.Who == 0 ? L.T("Alguém surta {0}", where) : L.T("{0} surta {1}", who, where)
                : b.Who == 0 ? L.T("Alguém morre {0}", where) : L.T("{0} morre {1}", who, where);
            return b.Cycles == 1 ? L.T("{0} no próximo ciclo", what) : L.T("{0} nos próximos {1} ciclos", what, b.Cycles);
        }
        internal static string BetText(Deal d) => BetText(d.Bet, d.With) + ". " + (d.Bet.Yes ? L.T("Você diz que sim.") : L.T("Você diz que não."));

        // ---- livro e gancho ----

        internal List<KeyValuePair<int, News>> Book => book.Select(b => { int t = b.IndexOf('\t'); var n = t < 0 ? null : News.Load(b.Substring(t + 1)); return new KeyValuePair<int, News>(t < 0 ? 0 : int.Parse(b.Substring(0, t)), n); }).Where(x => x.Value != null).ToList();

        void Bind(IEnumerable<string> page)
        {
            foreach (var n in page) book.Add(Edition + "\t" + n);
            if (book.Count <= MaxBook) return;
            // O livro cheio esquece primeiro as notícias pequenas mais antigas.
            var all = Book; int over = book.Count - MaxBook;
            foreach (var x in all.Where(x => x.Value.Weight < 5).Take(over).ToList()) book.Remove(x.Key + "\t" + x.Value.Save());
            if (book.Count > MaxBook) book.RemoveRange(0, book.Count - MaxBook);
        }

        /// <summary>O que ficou em aberto, para dar vontade de voltar. Vazio se está tudo resolvido.</summary>
        internal string Hook()
        {
            var debt = Trading.Debts.OrderByDescending(d => d.Late).ThenBy(d => d.Left).FirstOrDefault(); var bet = Trading.Deals.Where(d => d.Held).OrderBy(d => d.Left).FirstOrDefault();
            string who = debt == null ? "" : Ui.Safe(debt.With);
            if (debt != null && debt.Late) return debt.Mine ? L.T("{0} ainda espera o pagamento desta colônia. O jornal também.", who) : L.T("{0} vai pagar o que deve? Esta redação não apostaria nisso.", who);
            if (debt != null && debt.Left < 1200) return debt.Mine ? L.T("a dívida com {0} vence logo. Tem mercadoria na doca?", who) : L.T("a dívida de {0} vence logo. Alguém está suando.", who);
            if (bet != null) return L.T("a aposta com {0} continua de pé. {1}?", Ui.Safe(bet.With), BetText(bet.Bet, bet.With));
            var name = Trading.Inbox.FirstOrDefault(l => l.Kind == "name"); if (name != null) return L.T("alguém daqui vai mesmo se chamar \"{0}\"?", Ui.Safe(name[1]));
            var box = Trading.Deals.FirstOrDefault(d => d.State == DealState.Shipping && d.Surprise && !d.Mine); if (box != null) return L.T("o que vem na caixa-surpresa de {0}?", Ui.Safe(box.With));
            var open = Trading.Deals.FirstOrDefault(d => d.State == DealState.Open && !d.Mine && d.Contract == 0); if (open != null) return L.T("{0} espera uma resposta. E está olhando para o relógio.", Ui.Safe(open.With));
            var cargo = Trading.Deals.FirstOrDefault(d => d.State == DealState.Shipping); if (cargo != null) return L.T("uma carga de {0} ainda está no caminho.", Ui.Safe(cargo.With));
            if (debt != null) return debt.Mine ? L.T("esta colônia ainda deve a {0}.", who) : L.T("{0} ainda deve a esta colônia.", who);
            return "";
        }

        /// <summary>Quem acabou de salvar fica sabendo o que deixou em aberto.</summary>
        internal void Saved(bool auto)
        {
            string hook = auto || Trading == null ? "" : Hook(); if (hook == "") return;
            Notify("hook", L.T("Na próxima edição..."), char.ToUpper(hook[0]) + hook.Substring(1), NotificationType.Neutral, true);
        }
    }
}
