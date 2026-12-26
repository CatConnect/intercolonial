using System.Linq;
using Intercolonial.Buildings;
using Intercolonial.Core;
using TMPro;
using UnityEngine;

namespace Intercolonial.UI
{
    /// <summary>Painel lateral da Central Intercolonial.</summary>
    public sealed class HubSideScreen : SideScreenContent
    {
        IntercolonialHub hub;
        GameObject body, area;
        float next;
        Chat chat; Radar radar;
        readonly System.Collections.Generic.HashSet<ulong> seen = new System.Collections.Generic.HashSet<ulong>();
        string shown, error = "";
        ulong failed; // a proposta a que o erro se refere

        public override bool IsValidForTarget(GameObject target) => target.GetComponent<IntercolonialHub>() != null;
        public override string GetTitle() => L.T("Colônias");
        static HubSideScreen current;
        /// <summary>O painel está à vista. Uma tela de outra cena já destruída não conta.</summary>
        public static bool IsOpen => current != null;

        public override void SetTarget(GameObject target)
        {
            hub = target.GetComponent<IntercolonialHub>(); shown = null; error = ""; current = this; radar.Show(hub);
            hub.ClearChatNotes();
            Refresh();
        }

        public override void ClearTarget() { hub = null; current = null; }
        protected override void OnCleanUp() { current = null; base.OnCleanUp(); }

        internal static HubSideScreen Create(GameObject parent)
        {
            var go = Ui.Box(parent, "HubSideScreen", true);
            go.SetActive(false);
            Ui.Size(go, 280);
            var s = go.AddComponent<HubSideScreen>();
            var all = Ui.Box(go, "Contents", true, 8, 6);
            s.radar = Radar.Create(all);
            // Com várias colônias e propostas a lista rola; a conversa fica sempre à vista.
            s.body = Ui.Scroll(all, "Colonies", 60, Color.white, out _);
            s.area = s.body.transform.parent.parent.gameObject;
            s.chat = new Chat(all, 150, true);
            return s;
        }

        void Update()
        {
            if (hub == null) return;
            // A conversa encolhe quando a lista precisa de espaço, para os botões das propostas não ficarem cortados.
            float need = ((RectTransform)body.transform).rect.height + 4, want = Mathf.Min(MaxHeight + chat.Give(need - MaxHeight), need);
            if (Mathf.Abs(area.GetComponent<UnityEngine.UI.LayoutElement>().preferredHeight - want) > 1) Ui.Size(area, -1, want);
            if (Time.unscaledTime < next) { if (Mod.Room != null && Mod.Room.Session.Connected) chat.Refresh(); return; }
            next = Time.unscaledTime + 0.2f;
            Refresh();
        }

        const float MaxHeight = 290;

        void Refresh()
        {
            var s = Mod.Room?.Session;
            bool inRoom = s != null && s.Connected;
            string now = string.Join("|", hub.Trading.Deals.Where(d => d.State == DealState.Open && !d.Mine || d.State == DealState.Accepted).Select(d => Missing(d) + hub.Trading.PlayerOf(d.Colony))) + "|" + hub.Trading.Version + "|" + hub.Need + string.Join(",", hub.Stowaways.Select(p => p.Uid)) + (hub.Need == 0 ? "" : string.Join(",", hub.InDanger.Select(Folk.Name))) + "|" + hub.Edition + "|" + Mathf.CeilToInt((float)hub.Trading.SosWait / 600) + "|" + CargoDock.All.Count + "|" + string.Join(",", hub.Trading.Debts.Select(d => Missing(d.Goods) + d.Late + hub.Trading.PlayerOf(d.Colony))) + "|" + hub.Trading.Deals.Count(hub.Trading.Stranded) + "|" + error + "|" + hub.Problem + "|" + hub.Searching + "|" + chat.Typing + "|" + inRoom + "|" + Mod.Room?.Status + "|" + (inRoom ? string.Join(",", s.Players.Select(p => p.Id + p.Name + p.Place + p.Colony + p.Online + p.Face + hub.Found(p.Id))) : "");
            if (now != shown) { shown = now; Build(s, inRoom); }
            if (inRoom) chat.Refresh();
        }

        void Build(Session s, bool inRoom)
        {
            Ui.Clear(body);
            // Some só quando ninguém está escrevendo: um campo que some solta o teclado para o jogo.
            chat.Box.SetActive(chat.Typing || hub.Online && inRoom && s.Players.Any(p => p.Online && p.Id != Mod.Room.LocalId && hub.Found(p.Id)));
            Rows(s, inRoom);
            area.SetActive(body.transform.childCount > 0);
        }

        void Rows(Session s, bool inRoom)
        {
            Stowaways();
            if (!hub.Online) { Debts(); Contracts(); Cargo(); return; } // o radar conta o resto
            if (!inRoom)
            {
                string why = Mod.Room == null ? L.T("A rede não iniciou.") : Mod.Room.Status;
                Ui.Label(body, why != "" ? Ui.Safe(why) : L.T("Só estática. Você está jogando sozinho."));
                if (Mod.Room != null) Ui.Button(body, L.T("Multijogador"), RoomScreen.Open, true, -1, 30);
                Debts(); Contracts(); Cargo();
                return;
            }
            var others = s.Players.Where(p => p.Id != Mod.Room.LocalId).ToList();
            if (others.Count == 0) { Ui.Label(body, L.T("Nenhuma outra colônia na sala ainda.")); Ui.Button(body, L.T("Multijogador"), RoomScreen.Open, false, -1, 30); Debts(); Contracts(); Cargo(); return; }
            foreach (var d in hub.Trading.Deals.Where(d => d.State == DealState.Open && !d.Mine && d.Contract == 0 && d.Way < 4).ToList()) Offer(d);
            Emergency(others.Any(p => p.Online && hub.Found(p.Id)));
            foreach (var p in others) if (hub.Found(p.Id)) Distress(p);
            foreach (var p in others) if (hub.Found(p.Id)) Wanted(p);
            Lot();
            foreach (var l in hub.Trading.Inbox.Where(l => l.Kind == "name").ToList()) Baptism(l);
            foreach (var p in others) if (hub.Found(p.Id)) ColonyRow(p);
            if (!others.Any(p => p.Online)) Ui.Label(body, L.T("Nenhum sinal agora. A central da outra colônia também precisa de energia, e de meio ciclo para captar sinais."), "style_bodyTextSmall");
            else if (CargoDock.All.Count == 0) Ui.Label(body, Db.Get().Techs.Get(TradeTech.Trade).IsComplete() ? L.T("Para enviar mercadorias, construa uma Doca de Carga.") : L.T("Para enviar mercadorias, pesquise Comércio Básico e construa uma Doca de Carga."), "style_bodyTextSmall");
            foreach (var d in hub.Trading.Deals.Where(d => d.State == DealState.Open && d.Mine && d.Contract == 0 && d.Way < 4).ToList()) Offer(d);
            Mine(others.Any(p => p.Online && hub.Found(p.Id)));
            Debts(); Contracts(); Cargo();
            if (hub.Edition > 0) Ui.Button(body, L.T("Jornal Intercolonial"), Newspaper.Open, false, -1, 26, L.T("A última edição, com as trocas que viraram notícia."));
        }

        void Offer(Deal d)
        {
            var card = Ui.Box(body, "OfferCard", true, 6, 4, new Color32(222, 226, 236, 255));
            if (seen.Add(d.Id)) Ui.Pop(card);
            var head = Ui.Box(card, "OfferHead", false, 0, 6);
            Ui.Size(Ui.Picture(head, "Face", Face(d), Color.white).gameObject, 34, 34);
            Ui.Size(Ui.Label(head, d.Mine ? L.T("Sua proposta para\n<b>{0}</b>", Ui.Safe(d.With)) : "<b>" + Ui.Safe(d.With) + "</b>\n" + (d.Bet != null ? L.T("quer apostar") : d.Promise != null ? d.Owes ? L.T("oferece fiado") : L.T("pede fiado") : d.Get.Any(g => People.Is(g.Tag)) ? L.T("tem alguém de mala pronta") : d.Surprise ? L.T("mandou uma caixa-surpresa") : L.T("propõe uma troca")), "style_bodyTextSmall").gameObject, 0, -1, 1);
            if (Move(card, d)) { }
            else if (d.Surprise && !d.Mine) Ui.Label(card, L.T("Ninguém sabe o que tem dentro. Nada é pedido em troca."), "style_bodyTextSmall");
            else if (d.Bet != null) { Ui.Label(card, IntercolonialHub.BetText(d), "style_bodyTextSmall"); Goods(card, L.T("Você ganha:"), d.Get); Goods(card, L.T("Você arrisca:"), d.Give); }
            else if (d.Promise != null) { Goods(card, d.Owes ? L.T("Você recebe agora:") : L.T("Você envia agora:"), d.Owes ? d.Get : d.Give); Goods(card, d.Owes ? L.T("E paga em {0} ciclos:", d.Due) : L.T("E recebe em {0} ciclos:", d.Due), d.Promise); }
            else { Goods(card, L.T("Você recebe:"), d.Get); Goods(card, L.T("Você envia:"), d.Give); }
            Quote(card, d);
            if (d.Repeat != 1) Ui.Label(card, d.Repeat < 0 ? L.T("<b>Contrato contínuo</b>: repete até um dos dois encerrar.") : L.T("<b>Contrato</b>: repete {0} vezes.", d.Repeat), "style_bodyTextSmall");
            bool lost = !d.Mine && hub.Trading.PlayerOf(d.Colony) == 0;
            string lack = d.Mine ? "" : lost ? L.T("Sem contato com essa colônia.") : Missing(d);
            if (lack == "" && d.Id == failed) lack = error;
            if (lack != "") Ui.Label(card, "<color=#B0303C>" + lack + "</color>", "style_bodyTextSmall");
            var row = Ui.Box(card, "OfferButtons", false, 0, 6);
            if (d.Mine) { Ui.Button(row, L.T("Retirar proposta"), () => hub.Trading.Refuse(d), false, -1, 24); return; }
            Ui.Button(row, L.T("Recusar"), () => { hub.Trading.Refuse(d); hub.ClearNote("trade" + d.Id); }, false, -1, 24);
            if (!lost) Ui.Button(row, L.T("Aceitar"), () => { failed = d.Id; error = hub.Trading.Accept(d) ?? ""; if (error == "") hub.ClearNote("trade" + d.Id); }, true, -1, 24);
        }

        /// <summary>Quem veio escondido numa carga espera uma decisão.</summary>
        void Stowaways()
        {
            foreach (var p in hub.Stowaways.ToList())
            {
                var m = Folk.Find(p.Uid); var card = Ui.Box(body, "StowawayCard", true, 6, 4, new Color32(222, 226, 236, 255)); var row = Ui.Box(card, "Traveler", false, 0, 6);
                Ui.Size(Ui.Picture(row, "Portrait", Person.Portrait(m.nameStringKey ?? ""), Color.white).gameObject, 48, 48);
                Ui.Size(Ui.Label(row, "<b>" + Folk.Name(m) + "</b>\n" + L.T("veio escondido de {0}", Ui.Safe(hub.With(p.From))), "style_bodyTextSmall").gameObject, 0, -1, 1);
                Ui.Label(card, Person.Of(m).About, "style_bodyTextSmall"); if (stuck == p.Uid && error != "") Ui.Label(card, "<color=#B0303C>" + error + "</color>", "style_bodyTextSmall");
                var two = Ui.Box(card, "OfferButtons", false, 0, 6);
                Ui.Button(two, L.T("Devolver"), () => { stuck = p.Uid; error = hub.SendBack(p) ?? ""; }, false, -1, 24, L.T("Volta para casa na próxima viagem, sem precisar de cabine."));
                Ui.Button(two, L.T("Pode ficar"), () => hub.Keep(p), true, -1, 24);
            }
        }
        ulong stuck;

        /// <summary>Quem quer se mudar: o rosto, no que é bom e o jeito de ser.</summary>
        static bool Move(GameObject card, Deal d)
        {
            var g = d.Get.Concat(d.Give).FirstOrDefault(x => People.Is(x.Tag)); if (g == null) return false;
            var p = Person.Of(g.Tag) ?? Person.Of(g); var row = Ui.Box(card, "Traveler", false, 0, 6); Ui.Size(Ui.Picture(row, "Portrait", p?.Icon, Color.white).gameObject, 48, 48);
            Ui.Size(Ui.Label(row, "<b>" + Person.NameOf(g.Tag) + "</b>\n" + (d.Way == 2 ? d.Mine ? L.T("pede abrigo lá") : L.T("pede abrigo aqui") : d.Mine ? L.T("quer se mudar para lá") : L.T("quer morar aqui, para sempre")), "style_bodyTextSmall").gameObject, 0, -1, 1);
            if (p != null) Ui.Label(card, p.About, "style_bodyTextSmall"); return true;
        }

        Sprite Face(Deal d) => Faces.Of(hub.Trading.PlayerOf(d.Colony));

        /// <summary>O que falta na doca para poder aceitar.</summary>
        string Missing(Deal d) => Missing(d.Give);
        string Missing(System.Collections.Generic.List<Good> give)
        {
            var l = give.Where(g => hub.Trading.Free(g.Tag) < g.Amount - 0.001f).Select(g => new Good { Tag = g.Tag, Amount = g.Amount - Mathf.Max(0, hub.Trading.Free(g.Tag)) }).ToList();
            return l.Count == 0 ? "" : L.T("Falta na sua doca: {0}.", DockStock.Show(l));
        }

        void Goods(GameObject card, string title, System.Collections.Generic.List<Good> goods, int most = 99)
        {
            Ui.Label(card, title + (goods.Count == 0 ? L.T(" nada") : ""), "style_bodyTextSmall");
            var all = goods.GroupBy(x => x.Tag).ToList();
            foreach (var g in all.Take(most))
            {
                var row = Ui.Box(card, "Good", false, 0, 6);
                Ui.Icon(row, g.Key, 20);
                Ui.Size(Ui.Label(row, People.Is(g.Key) ? DockStock.Name(g.Key) : L.T("{0} de {1}", DockStock.Quantity(g.Key, g.Sum(x => x.Amount)), DockStock.Name(g.Key)), "style_bodyTextSmall", wrap: false).gameObject, 0, -1, 1);
            }
            if (all.Count > most) Ui.Label(card, L.T("e mais {0}", (all.Count - most)), "style_bodyTextSmall");
        }

        /// <summary>O que está a caminho. Aparece mesmo sem energia ou sem sala: a carga já saiu.</summary>
        void Cargo()
        {
            foreach (var d in hub.Trading.Deals.Where(d => d.Rest != null).ToList())
            {
                var card = Ui.Box(body, "WaitingCard", true, 6, 3, new Color32(222, 226, 236, 255));
                Goods(card, d.State == DealState.Ended ? L.T("<b>Carga sua, de volta</b>") : L.T("<b>Chegou, de {0}</b>", Ui.Safe(d.With)), d.Rest);
                if (d.Rest.Any(g => People.Is(g.Tag))) { Ui.Label(card, L.T("Ainda está se recompondo da viagem."), "style_bodyTextSmall"); continue; }
                int none = d.Rest.Select(g => DockStock.Instance.Sort(g.Tag)).FirstOrDefault(k => PipeDock.All(k).Count == 0);
                Ui.Label(card, none != 0 ? L.T("Falta uma Doca de {0} para receber.", (none == 1 ? L.T("Líquidos") : L.T("Gases"))) : L.T("Espera espaço na doca. Ligue o cano de saída dela."), "style_bodyTextSmall");
            }
            foreach (var d in hub.Trading.Deals.Where(d => d.State == DealState.Shipping && !d.Held && d.Way != 1 || d.State == DealState.Accepted && d.Way < 4).ToList())
            {
                var card = Ui.Box(body, "CargoCard", true, 6, 3, new Color32(222, 226, 236, 255));
                if (d.State == DealState.Accepted)
                {
                    Ui.Label(card, L.T("Esperando a confirmação de {0}. Sua carga já está embalada e fica guardada até essa colônia voltar à sala.", Ui.Safe(d.With)), "style_bodyTextSmall");
                    if (hub.Trading.PlayerOf(d.Colony) == 0) Ui.Button(card, L.T("Pegar a carga de volta"), () => { Sounds.Ui(Sounds.Undone); Mod.Log("Carga pega de volta, troca #" + d.Id % 1000 + ": " + DockStock.Show(d.Give)); hub.Trading.Abandon(d); }, false, -1, 24, L.T("A troca é desfeita e a carga volta para a sua doca. Se a outra colônia já tiver confirmado, vocês acertam as contas quando ela voltar."));
                    continue;
                }
                bool secret = d.Surprise && !d.Mine;
                Route.Create(card, Face(d), Faces.Of(Mod.Room == null ? 0 : Mod.Room.LocalId), secret ? Ui.Sprite("icon_category_shipping") : d.Get.Count > 0 ? Ui.Art(d.Get[0].Tag) : null, () => 1 - (float)(d.Left / d.Total));
                if (secret) { Ui.Label(card, "<b>" + L.T("A caminho, de {0}", Ui.Safe(d.With)) + "</b>\n" + L.T("Uma caixa-surpresa"), "style_bodyTextSmall"); Quote(card, d); }
                else Goods(card, L.T("<b>A caminho, de {0}</b>", Ui.Safe(d.With)), d.Get);
                var when = Ui.Label(card, "", "style_bodyTextSmall"); var live = when.gameObject.AddComponent<Live>();
                live.Label = when; live.Text = () => L.T("Chega em {0}", CargoDock.Text((float)(d.Left / 600)));
            }
        }

        /// <summary>O que se deve, o que devem, e as apostas de pé. Aparece mesmo sem sala: dívida não some com o sinal.</summary>
        void Debts()
        {
            foreach (var d in hub.Trading.Debts.ToList())
            {
                var card = Ui.Box(body, "DebtCard", true, 6, 4, d.Late ? new Color32(240, 205, 205, 255) : new Color32(222, 226, 236, 255));
                string who = Ui.Safe(d.With); Goods(card, d.Mine ? L.T("<b>Você deve a {0}</b>", who) : L.T("<b>{0} deve a você</b>", who), d.Goods);
                var when = Ui.Label(card, "", "style_bodyTextSmall"); var live = when.gameObject.AddComponent<Live>(); live.Label = when; live.Text = () => d.Late ? L.T("Passou do prazo.") : L.T("Vence em {0}", CargoDock.Text((float)(d.Left / 600)));
                if (hub.Trading.Deals.Any(x => x.Pays == d.Id && x.State != DealState.Ended)) { Ui.Label(card, L.T("O pagamento está saindo."), "style_bodyTextSmall"); continue; }
                if (!d.Mine) { Ui.Button(card, L.T("Perdoar"), () => { hub.Trading.Forgive(d); hub.ClearNote("debt" + d.Id); }, false, -1, 24, L.T("A dívida some para os dois. O jornal não vai entender nada.")); continue; }
                string lack = Missing(d.Goods); if (lack == "" && failed == d.Id) lack = error;
                if (lack != "") Ui.Label(card, "<color=#B0303C>" + lack + "</color>", "style_bodyTextSmall");
                if (hub.Trading.PlayerOf(d.Colony) != 0 && Missing(d.Goods) == "") Ui.Button(card, L.T("Pagar"), () => { failed = d.Id; error = hub.Trading.Pay(d) ?? ""; if (error == "") { hub.ClearNote("debt" + d.Id); hub.Talk(); } }, true, -1, 26, L.T("A mercadoria sai da sua doca na hora."));
            }
            var gone = hub.Trading.Deals.Where(d => d.Owing != null).SelectMany(d => d.Owing).GroupBy(g => g.Tag).Select(g => new Good { Tag = g.Key, Amount = g.Sum(x => x.Amount) }).ToList();
            if (gone.Count > 0)
            {
                var card = Ui.Box(body, "OwingCard", true, 6, 4, new Color32(240, 205, 205, 255));
                Goods(card, L.T("Os piratas já tinham levado:"), gone, 5); Ui.Label(card, L.T("Você voltou para antes do roubo. Isto sai da doca assim que houver."), "style_bodyTextSmall");
            }
            foreach (var d in hub.Trading.Deals.Where(d => d.Held).ToList())
            {
                var card = Ui.Box(body, "BetCard", true, 6, 4, new Color32(222, 226, 236, 255));
                var head = Ui.Box(card, "BetHead", false, 0, 6); Ui.Size(Ui.Picture(head, "Face", Face(d), Color.white).gameObject, 34, 34);
                Ui.Size(Ui.Label(head, L.T("<b>Aposta com {0}</b>", Ui.Safe(d.With)) + "\n" + IntercolonialHub.BetText(d), "style_bodyTextSmall").gameObject, 0, -1, 1);
                Goods(card, L.T("Você ganha:"), d.Get); Goods(card, L.T("Você arrisca:"), d.Give);
                var when = Ui.Label(card, "", "style_bodyTextSmall"); var live = when.gameObject.AddComponent<Live>(); live.Label = when; live.Text = () => d.Left > 0 ? L.T("Acaba em {0}", CargoDock.Text((float)(d.Left / 600))) : L.T("O prazo acabou. Falta a outra colônia contar o que houve.");
                if (hub.Trading.Stranded(d)) Ui.Button(card, L.T("Pegar de volta"), () => hub.Trading.Reclaim(d), false, -1, 24, L.T("Essa colônia sumiu há muito tempo. A aposta é desfeita e a sua parte volta."));
            }
        }

        int named;
        /// <summary>Outra colônia sugeriu um nome. O jogador escolhe quem vai usar.</summary>
        void Baptism(Letter l)
        {
            var who = IntercolonialHub.Nameable(l[0]); string name = Ui.Safe(l[1]);
            var card = Ui.Box(body, "BaptismCard", true, 6, 4, new Color32(222, 226, 236, 255)); if (seen.Add(l.Id)) Ui.Pop(card);
            var head = Ui.Box(card, "BaptismHead", false, 0, 6); Ui.Size(Ui.Picture(head, "Face", Faces.Of(hub.Trading.PlayerOf(l.Colony)), Color.white).gameObject, 34, 34);
            Ui.Size(Ui.Label(head, "<b>" + Ui.Safe(hub.With(l.Colony)) + "</b>\n" + L.T("quer que alguém se chame <b>{0}</b>", name), "style_bodyTextSmall").gameObject, 0, -1, 1);
            var row = Ui.Box(card, "BaptismButtons", false, 0, 6);
            if (who.Count > 0)
            {
                named = (named % who.Count + who.Count) % who.Count; var one = who[named]; var pick = Ui.Box(card, "Pick", false, 0, 6); pick.transform.SetSiblingIndex(1);
                Ui.Button(pick, "<", () => { named--; shown = null; }, false, 28, 24);
                Ui.Size(Ui.Label(pick, STRINGS.UI.StripLinkFormatting(one.GetName()), "style_bodyTextSmall", TMPro.TextAlignmentOptions.Center, false).gameObject, 0, -1, 1);
                Ui.Button(pick, ">", () => { named++; shown = null; }, false, 28, 24);
                Ui.Button(row, L.T("Recusar"), () => hub.RefuseName(l), false, -1, 24);
                Ui.Button(row, L.T("Batizar"), () => hub.Baptize(l, one), true, -1, 24);
            }
            else { Ui.Label(card, L.T("Ainda não há nenhum gêiser à vista aqui."), "style_bodyTextSmall"); Ui.Button(row, L.T("Recusar"), () => hub.RefuseName(l), false, -1, 24); }
        }

        /// <summary>Um dos dois voltou para um save antigo. Quem voltou acerta; o outro só espera.</summary>
        void Unsettled(GameObject row, Member p, Partner partner)
        {
            int n = partner.Missing.Count; string who = Ui.Safe(p.Name);
            if (n == 0) { Ui.Label(row, L.T("Falta uma troca de vocês no registro de {0}. Assim que as contas forem acertadas na Central de lá, o comércio continua.", who), "style_bodyTextWhiteSmall"); return; }
            Ui.Label(row, L.T("{0} com {1} no seu registro.", (n == 1 ? L.T("Falta uma troca") : L.T("Faltam {0} trocas", n)), who), "style_bodyTextWhiteSmall");
            if (!partner.CanSettle) { Ui.Label(row, L.T("Conferindo os registros..."), "style_bodyTextWhiteSmall"); return; }
            var card = Ui.Box(row, "SettleCard", true, 6, 4, new Color32(222, 226, 236, 255));
            var owed = partner.Owed.Values.ToList(); foreach (var d in owed) { Person.Learn(d.Get); Person.Learn(d.Give); }
            // Gente não é mercadoria. E quem veio ou foi escondido continua sendo surpresa.
            foreach (var d in owed.Where(d => d.Way != 1)) { foreach (var g in d.Get.Where(g => People.Is(g.Tag))) Ui.Label(card, L.T("<b>{0}</b> chega de novo.", Person.NameOf(g.Tag)), "style_bodyTextSmall"); foreach (var g in d.Give.Where(g => People.Is(g.Tag))) Ui.Label(card, L.T("<b>{0}</b> já mora lá, e vai embora de novo.", Person.NameOf(g.Tag)), "style_bodyTextSmall"); }
            owed.RemoveAll(d => d.Get.Concat(d.Give).Any(g => People.Is(g.Tag)));
            if (owed.Any(d => d.Way != 4)) { Goods(card, L.T("Você recebe de novo:"), owed.SelectMany(d => d.Get).ToList(), 5); Goods(card, L.T("Você entrega o que tiver na doca:"), owed.Where(d => d.Way != 4).SelectMany(d => d.Give).ToList(), 5); }
            var stolen = owed.Where(d => d.Way == 4).SelectMany(d => d.Give).ToList(); if (stolen.Count > 0) Goods(card, L.T("Os piratas já tinham levado, e sai daqui de novo:"), stolen, 5);
            if (owed.Any(d => d.Repeat != 1)) Ui.Label(card, L.T("O contrato que vocês tinham também volta."), "style_bodyTextSmall");
            Ui.Button(card, L.T("Acertar contas"), () => { error = hub.Trading.Settle(p.Id) ?? ""; Mod.Log("Contas acertadas, " + n + ": " + (error == "" ? "recebo de novo " + DockStock.Show(owed.SelectMany(d => d.Get).ToList()) + ", devia " + DockStock.Show(owed.SelectMany(d => d.Give).ToList()) : error)); if (error == "") { Sounds.Ui(Sounds.Closed); hub.ClearNote("diverged" + partner.Colony); hub.Talk(); } }, true, -1, 28, L.T("A carga que {0} tinha mandado vem de novo, e a sua parte sai da doca. Nada muda na outra colônia.", who));
        }

        /// <summary>O que outra colônia está procurando. Quem tem atende com um clique.</summary>
        void Wanted(Member p)
        {
            var partner = hub.Trading.With(p.Id); var q = partner?.Request;
            if (q == null || !p.Online || partner.Mismatch || hub.LedgerBroken || hub.Trading.Deals.Any(d => d.Request == q.Id && d.State != DealState.Ended)) return;
            var card = Ui.Box(body, "RequestCard", true, 6, 4, new Color32(222, 226, 236, 255));
            if (seen.Add(q.Id)) Ui.Pop(card);
            var head = Ui.Box(card, "RequestHead", false, 0, 6);
            Ui.Size(Ui.Picture(head, "Face", Faces.Of(p.Face), Color.white).gameObject, 34, 34);
            Ui.Size(Ui.Label(head, L.T("<b>{0}</b>\nprocura no rádio", Ui.Safe(p.Colony)), "style_bodyTextSmall").gameObject, 0, -1, 1);
            Goods(card, L.T("Precisa de:"), q.Want); Goods(card, L.T("Paga:"), q.Pay);
            string lack = Missing(q.Want); if (lack == "" && failed == q.Id) lack = error;
            if (lack != "") Ui.Label(card, "<color=#B0303C>" + lack + "</color>", "style_bodyTextSmall");
            else Ui.Button(card, L.T("Atender"), () => { failed = q.Id; error = hub.Trading.Answer(p.Id, p.Colony) ?? ""; if (error == "") { hub.ClearNote("sought" + p.Id); hub.Talk(); } }, true, -1, 26, L.T("Sua carga sai da doca e a troca fecha na hora."));
        }

        static void Quote(GameObject card, Deal d) { if (d.Note != "") Ui.Label(card, "<i>\"" + Ui.Safe(d.Note) + "\"</i>", "style_bodyTextSmall"); }

        /// <summary>Outra colônia pediu socorro.</summary>
        void Distress(Member p)
        {
            var partner = hub.Trading.With(p.Id); var q = partner?.Sos;
            if (q == null || !p.Online || partner.Mismatch || hub.LedgerBroken || hub.Trading.Deals.Any(d => d.Request == q.Id && d.State != DealState.Ended)) return;
            bool dowry = q.Need == Trading.Dowry; var card = Ui.Box(body, "SosCard", true, 6, 4, dowry ? new Color32(222, 226, 236, 255) : new Color32(240, 205, 205, 255));
            if (seen.Add(q.Id)) Ui.Pop(card);
            var head = Ui.Box(card, "SosHead", false, 0, 6);
            Ui.Size(Ui.Picture(head, "Face", Faces.Of(p.Face), Color.white).gameObject, 34, 34);
            Ui.Size(Ui.Label(head, "<b>" + Ui.Safe(p.Colony) + "</b>\n" + (dowry ? L.T("começou do zero e aceita um dote") : L.T("pede socorro: falta {0}", IntercolonialHub.Lacking(q.Need))), "style_bodyTextSmall").gameObject, 0, -1, 1);
            Ui.Button(card, dowry ? L.T("Mandar um dote") : L.T("Mandar ajuda"), () => TradeScreen.Rescue(p.Id), true, -1, 26, L.T("O que você mandar chega em instantes. É um presente: nada volta em troca."));
        }

        /// <summary>O socorro desta colônia: o botão só aparece quando o próprio jogo dá o alerta.</summary>
        void Emergency(bool heard)
        {
            var t = hub.Trading; if (hub.LedgerBroken) return;
            if (t.MySos != null && t.MySos.Need == Trading.Dowry)
            {
                var card = Ui.Box(body, "MySos", true, 6, 4, new Color32(222, 226, 236, 255));
                Ui.Label(card, "<b>" + L.T("De volta ao começo") + "</b>\n" + L.T("Os amigos já sabem. Cada um pode mandar um dote, que chega em instantes."), "style_bodyTextSmall");
                Ui.Button(card, L.T("Não precisa, obrigado"), t.StopSos, false, -1, 24);
            }
            else if (t.MySos != null)
            {
                var card = Ui.Box(body, "MySos", true, 6, 4, new Color32(240, 205, 205, 255));
                Ui.Label(card, "<b>" + L.T("Pedido de socorro no ar") + "</b>\n" + L.T("Falta {0}. A primeira ajuda chega em instantes.", IntercolonialHub.Lacking(t.MySos.Need)), "style_bodyTextSmall");
                Ui.Button(card, L.T("Retirar pedido"), t.StopSos, false, -1, 24); return;
            }
            int need = hub.Need; if (need == 0 || !heard) return;
            Shelter(need);
            if (t.SosWait > 0) { Ui.Label(body, L.T("O rádio de emergência ainda está esfriando: faltam {0} ciclos.", Mathf.CeilToInt((float)t.SosWait / 600)), "style_bodyTextSmall"); return; }
            Ui.Button(body, L.T("Pedir socorro: falta {0}", IntercolonialHub.Lacking(need)), () => { error = t.CallSos(need) ?? ""; hub.Talk(); }, true, -1, 30, L.T("Avisa todas as colônias. A primeira ajuda chega em instantes. Depois, o rádio de emergência descansa por dez ciclos."));
        }

        int who; ulong to;
        /// <summary>Com a colônia em perigo, dá para pedir que um amigo abrigue alguém. Não precisa de cabine dos dois lados.</summary>
        void Shelter(int need)
        {
            var folk = hub.InDanger; var there = Mod.Room.Session.Players.Where(p => p.Id != Mod.Room.LocalId && p.Online && hub.Found(p.Id) && hub.Trading.With(p.Id) != null && !hub.Trading.With(p.Id).Mismatch).ToList(); if (folk.Count == 0 || there.Count == 0) return;
            who = (who % folk.Count + folk.Count) % folk.Count; var m = folk[who];
            var card = Ui.Box(body, "ShelterCard", true, 6, 4, new Color32(240, 205, 205, 255)); Ui.Label(card, "<b>" + L.T("Mandar alguém para um lugar seguro") + "</b>", "style_bodyTextSmall"); if (failed == 1 && error != "") Ui.Label(card, "<color=#B0303C>" + error + "</color>", "style_bodyTextSmall");
            var pick = Ui.Box(card, "Pick", false, 0, 6); Ui.Button(pick, "<", () => { who--; shown = null; }, false, 28, 40);
            Ui.Size(Ui.Picture(pick, "Face", Person.Portrait(m.nameStringKey ?? ""), Color.white).gameObject, 44, 44);
            Ui.Size(Ui.Label(pick, "<b>" + Folk.Name(m) + "</b>", "style_bodyTextSmall", TMPro.TextAlignmentOptions.Left, false).gameObject, 0, -1, 1); Ui.Button(pick, ">", () => { who++; shown = null; }, false, 28, 40);
            foreach (var p in there) { ulong colony = hub.Trading.With(p.Id).Colony; Ui.Button(card, L.T("Pedir abrigo em {0}", Ui.Safe(p.Colony)), () => { failed = 1; error = hub.Shelter(m, colony) ?? ""; shown = null; }, false, -1, 26, L.T("Se aceitarem, {0} parte na hora e vai morar lá. Não precisa de cabine.", Folk.Name(m))); }
        }

        /// <summary>O pedido desta colônia, ou o botão para fazer um.</summary>
        void Mine(bool heard)
        {
            var q = hub.Trading.MyRequest;
            if (q == null) { if (heard && !hub.LedgerBroken) Ui.Button(body, L.T("Pedir no rádio"), TradeScreen.Seek, false, -1, 28, L.T("Conte a todas as colônias o que está faltando e o que você paga. Quem tiver atende.")); return; }
            var card = Ui.Box(body, "MyRequest", true, 6, 4, new Color32(222, 226, 236, 255));
            Ui.Label(card, L.T("<b>Seu pedido está no ar</b>"), "style_bodyTextSmall");
            Goods(card, L.T("Você procura:"), q.Want); Goods(card, L.T("Você paga:"), q.Pay);
            Ui.Button(card, L.T("Retirar pedido"), hub.Trading.StopSeeking, false, -1, 24);
        }

        void Contracts()
        {
            foreach (var c in hub.Trading.Contracts.ToList())
            {
                var card = Ui.Box(body, "ContractCard", true, 6, 3, new Color32(222, 226, 236, 255));
                var head = Ui.Box(card, "ContractHead", false, 0, 6);
                Ui.Size(Ui.Picture(head, "Face", Faces.Of(hub.Trading.PlayerOf(c.Colony)), Color.white).gameObject, 34, 34);
                Ui.Size(Ui.Label(head, L.T("<b>Contrato com {0}</b>\n{1}", Ui.Safe(c.With), (c.Left < 0 ? L.T("até um dos dois encerrar") : c.Left == 1 ? L.T("falta 1 remessa") : L.T("faltam {0} remessas", c.Left))), "style_bodyTextSmall").gameObject, 0, -1, 1);
                Goods(card, L.T("A cada vez, você recebe:"), c.Get); Goods(card, L.T("E envia:"), c.Give);
                string lack = Missing(c.Give);
                if (c.Lack) Ui.Label(card, "<color=#B0303C>" + (c.Full ? L.T("A remessa anterior ainda não coube na sua doca.") : c.Why != "" ? c.Why : lack == "" ? L.T("Esperando mercadoria na sua doca.") : lack) + "</color>", "style_bodyTextSmall");
                else if (hub.Trading.PlayerOf(c.Colony) == 0 && hub.Trading.Proxies.Find(x => x.Contract == c.Id) is Proxy away) Ui.Label(card, away.Trips == 0 ? L.T("O procurador já fez as remessas que podia. O resto espera essa colônia voltar.") : away.Lack ? L.T("O procurador tem a mercadoria, mas falta algo na sua doca.") : away.Trips == 1 ? L.T("O procurador cuida disto: mais 1 remessa.") : L.T("O procurador cuida disto: mais {0} remessas.", away.Trips), "style_bodyTextSmall");
                else if (hub.Trading.PlayerOf(c.Colony) == 0) Ui.Label(card, L.T("Continua quando essa colônia voltar à sala."), "style_bodyTextSmall");
                else if (!hub.Trading.IsOnline(c.Colony)) Ui.Label(card, L.T("Continua quando a central de lá tiver energia."), "style_bodyTextSmall");
                else if (c.There != 0) Ui.Label(card, c.There == 2 ? L.T("A remessa anterior ainda não coube na doca de lá.") : c.There == 3 ? L.T("Falta uma doca de líquidos ou gases para esta remessa.") : L.T("Falta mercadoria na doca de lá. A remessa sai quando houver."), "style_bodyTextSmall");
                Entrust(card, c);
                Ui.Button(card, L.T("Encerrar contrato"), () => { Sounds.Ui(Sounds.Undone); hub.Trading.EndContract(c); }, false, -1, 24, L.T("Vale para os dois. O que já saiu ainda chega."));
            }
        }

        const int Trips = 5;
        /// <summary>Vai sair mais cedo? A mercadoria fica com um procurador na outra colônia, e o contrato não para.</summary>
        void Entrust(GameObject card, Contract c)
        {
            var t = hub.Trading; int left = t.Entrusted(c); if (t.PlayerOf(c.Colony) == 0) return;
            if (left > 0) { Ui.Label(card, left == 1 ? L.T("O procurador tem mercadoria para 1 remessa, se você sair.") : L.T("O procurador tem mercadoria para {0} remessas, se você sair.", left), "style_bodyTextSmall"); return; }
            if (failed == c.Id && error != "") Ui.Label(card, error, "style_bodyTextSmall");
            int n = Mathf.Min(Trips, t.CanEntrust(c)); if (n == 0 || c.Give.Count == 0 || !t.IsOnline(c.Colony) || t.ProxyTaken(c)) return;
            var goods = c.Give.Select(g => new Good { Tag = g.Tag, Amount = g.Amount * n }).ToList();
            Ui.Button(card, n == 1 ? L.T("Procurador: deixar 1 remessa") : L.T("Procurador: deixar {0} remessas", n), () => { failed = c.Id; error = t.Entrust(c, n) ?? ""; hub.Talk(); }, false, -1, 24, L.T("Vai sair do jogo? Deixe {0} com um procurador na outra colônia, e o contrato continua sem você. Quando você voltar, ele devolve a sobra e entrega a sua parte.", DockStock.Show(goods)));
        }

        /// <summary>O mercador de passagem: um lote raro e um lance escondido de cada colônia.</summary>
        void Lot()
        {
            var t = hub.Trading; var a = t.Lot; if (a == null || hub.LedgerBroken) return; var bid = t.MyBid != null && t.MyBid.Id == a.Id ? t.MyBid : null;
            var card = Ui.Box(body, "AuctionCard", true, 6, 4, new Color32(240, 226, 186, 255)); if (seen.Add(a.Id)) Ui.Pop(card);
            Ui.Label(card, "<b>" + L.T("Mercador de passagem") + "</b>", "style_bodyTextSmall"); Goods(card, L.T("Ele traz:"), new System.Collections.Generic.List<Good> { a.Lot });
            Ui.Label(card, L.T("Quer {0}, no mínimo {1}. O maior lance leva, e ninguém vê o dos outros.", DockStock.Name(a.Ask), DockStock.Quantity(a.Ask, a.Least)), "style_bodyTextSmall");
            if (bid != null) Ui.Label(card, L.T("Seu lance: <b>{0}</b>. Se outra colônia levar, ele volta.", DockStock.Quantity(a.Ask, bid.Amount)), "style_bodyTextSmall");
            var when = Ui.Label(card, "", "style_bodyTextSmall"); var live = when.gameObject.AddComponent<Live>(); live.Label = when; live.Text = () => L.T("Vai embora em {0}", CargoDock.Text((float)(System.Math.Max(0, a.Left) / 600)));
            var two = Ui.Box(card, "OfferButtons", false, 0, 6); if (bid != null) Ui.Button(two, L.T("Retirar lance"), t.Withdraw, false, -1, 24);
            Ui.Button(two, bid == null ? L.T("Dar um lance") : L.T("Mudar lance"), () => PickScreen.Open(L.T("LANCE ESCONDIDO"), L.T("{0} em troca de {1}. A mercadoria sai da doca agora, e volta se outra colônia der mais.", DockStock.Show(a.Lot), DockStock.Name(a.Ask)), new System.Collections.Generic.List<string> { a.Ask },
                bid?.Amount ?? a.Least, DockStock.ByMass(a.Ask) ? 50 : 5, a.Least, L.T("Dar o lance"), (tag, n) => { string no = t.Offer(n); if (no == null) { hub.ClearNote("lot"); hub.Talk(); } return no; }, () => hub != null && t.Lot?.Id == a.Id), true, -1, 24);
        }

        void ColonyRow(Member p)
        {
            var row = Ui.Box(body, "ColonyRow", true, 6, 4, Ui.Row);
            var top = Ui.Box(row, "ColonyHead", false, 0, 6);
            Ui.Size(Ui.Picture(top, "Face", Faces.Of(p.Face), Color.white).gameObject, 40, 40);
            var names = Ui.Box(top, "Names", true); Ui.Size(names, 0, -1, 1);
            Ui.Label(names, p.Colony != "" ? Ui.Safe(p.Colony) : L.T("Colônia em preparação"), "style_bodyTextWhite", wrap: false);
            Ui.Label(names, Ui.Safe(p.Name) + (p.Online ? "" : p.Place == Place.NoHub ? L.T(", sem central") : L.T(", sem sinal")), "style_bodyTextWhiteSmall", wrap: false);
            Ui.Bars(top, p.Online ? 3 : 0);
            var partner = hub.Trading.With(p.Id);
            if (hub.LedgerBroken) Ui.Label(row, L.T("O registro de trocas desta colônia é de outra versão do mod."), "style_bodyTextWhiteSmall");
            else if (partner != null && partner.Mismatch) Unsettled(row, p, partner);
            else if (p.Online && partner != null)
            {
                var now = hub.Trading.Now(partner.Colony); if (now != Stance.Neutral) Ui.Label(row, "<b>" + (now == Stance.Ally ? L.T("Aliados") : L.T("Rivais")) + "</b>", "style_bodyTextWhiteSmall");
                Ui.Button(row, L.T("Propor troca"), () => TradeScreen.Open(p.Id), true, -1, 28);
                var more = Ui.Box(row, "ColonyMore", false, 0, 6);
                Ui.Button(more, L.T("Apostar"), () => TradeScreen.Wager(p.Id), false, -1, 24, L.T("Cada um arrisca uma mercadoria sobre o que vai acontecer. Quem acertar leva as duas."));
                Ui.Button(more, L.T("Batizar"), () => NameScreen.Open(p.Id), false, -1, 24, L.T("Sugira um nome para um duplicante ou um gêiser de lá."));
                Ui.Button(more, L.T("Relações"), () => TieScreen.Open(p.Id), false, -1, 24, L.T("Aliança, rivalidade ou cada um no seu canto."));
            }
        }
    }
}
