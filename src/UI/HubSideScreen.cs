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
        public override string GetTitle() => "Colônias";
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
            string now = string.Join("|", hub.Trading.Deals.Where(d => d.State == DealState.Open && !d.Mine).Select(d => Missing(d) + hub.Trading.PlayerOf(d.Colony))) + "|" + hub.Trading.Version + "|" + CargoDock.All.Count + "|" + error + "|" + hub.Problem + "|" + hub.Searching + "|" + chat.Typing + "|" + inRoom + "|" + Mod.Room?.Status + "|" + (inRoom ? string.Join(",", s.Players.Select(p => p.Id + p.Name + p.Place + p.Colony + p.Online + p.Face + hub.Found(p.Id))) : "");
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
            if (!hub.Online) { Cargo(); return; } // o radar conta o resto
            if (!inRoom)
            {
                string why = Mod.Room == null ? "A rede não iniciou." : Mod.Room.Status;
                Ui.Label(body, why != "" ? Ui.Safe(why) : "Só estática. Você está jogando sozinho.");
                if (Mod.Room != null) Ui.Button(body, "Multijogador", RoomScreen.Open, true, -1, 30);
                Cargo();
                return;
            }
            var others = s.Players.Where(p => p.Id != Mod.Room.LocalId).ToList();
            if (others.Count == 0) { Ui.Label(body, "Nenhuma outra colônia na sala ainda."); Ui.Button(body, "Multijogador", RoomScreen.Open, false, -1, 30); Cargo(); return; }
            foreach (var d in hub.Trading.Deals.Where(d => d.State == DealState.Open && !d.Mine).ToList()) Offer(d);
            foreach (var p in others) if (hub.Found(p.Id)) ColonyRow(p);
            if (!others.Any(p => p.Online)) Ui.Label(body, "Nenhum sinal agora. A central da outra colônia também precisa de energia, e de meio ciclo para captar sinais.", "style_bodyTextSmall");
            else if (CargoDock.All.Count == 0) Ui.Label(body, "Para enviar mercadorias, pesquise Comércio Básico e construa uma Doca de Carga.", "style_bodyTextSmall");
            foreach (var d in hub.Trading.Deals.Where(d => d.State == DealState.Open && d.Mine).ToList()) Offer(d);
            Cargo();
        }

        void Offer(Deal d)
        {
            var card = Ui.Box(body, "OfferCard", true, 6, 4, new Color32(222, 226, 236, 255));
            if (seen.Add(d.Id)) Ui.Pop(card);
            var head = Ui.Box(card, "OfferHead", false, 0, 6);
            Ui.Size(Ui.Picture(head, "Face", Face(d), Color.white).gameObject, 34, 34);
            Ui.Size(Ui.Label(head, d.Mine ? "Sua proposta para\n<b>" + Ui.Safe(d.With) + "</b>" : "<b>" + Ui.Safe(d.With) + "</b>\npropõe uma troca", "style_bodyTextSmall").gameObject, 0, -1, 1);
            Goods(card, "Você recebe:", d.Get); Goods(card, "Você envia:", d.Give);
            bool lost = !d.Mine && hub.Trading.PlayerOf(d.Colony) == 0;
            string lack = d.Mine ? "" : lost ? "Sem contato com essa colônia." : Missing(d);
            if (lack == "" && d.Id == failed) lack = error;
            if (lack != "") Ui.Label(card, "<color=#B0303C>" + lack + "</color>", "style_bodyTextSmall");
            var row = Ui.Box(card, "OfferButtons", false, 0, 6);
            if (d.Mine) { Ui.Button(row, "Retirar proposta", () => hub.Trading.Refuse(d), false, -1, 24); return; }
            Ui.Button(row, "Recusar", () => { hub.Trading.Refuse(d); hub.ClearNote("trade" + d.Id); }, false, -1, 24);
            if (!lost) Ui.Button(row, "Aceitar", () => { failed = d.Id; error = hub.Trading.Accept(d) ?? ""; if (error == "") hub.ClearNote("trade" + d.Id); }, true, -1, 24);
        }

        Sprite Face(Deal d) => Faces.Of(hub.Trading.PlayerOf(d.Colony));

        /// <summary>O que falta na doca para poder aceitar.</summary>
        string Missing(Deal d)
        {
            var l = d.Give.Where(g => hub.Trading.Free(g.Tag) < g.Amount - 0.001f).Select(g => new Good { Tag = g.Tag, Amount = g.Amount - Mathf.Max(0, hub.Trading.Free(g.Tag)) }).ToList();
            return l.Count == 0 ? "" : "Falta na sua doca: " + DockStock.Show(l) + ".";
        }

        void Goods(GameObject card, string title, System.Collections.Generic.List<Good> goods)
        {
            Ui.Label(card, title + (goods.Count == 0 ? " nada" : ""), "style_bodyTextSmall");
            foreach (var g in goods.GroupBy(x => x.Tag))
            {
                var row = Ui.Box(card, "Good", false, 0, 6);
                Ui.Icon(row, g.Key, 20);
                Ui.Size(Ui.Label(row, DockStock.Quantity(g.Key, g.Sum(x => x.Amount)) + " de " + DockStock.Name(g.Key), "style_bodyTextSmall", wrap: false).gameObject, 0, -1, 1);
            }
        }

        /// <summary>O que está a caminho. Aparece mesmo sem energia ou sem sala: a carga já saiu.</summary>
        void Cargo()
        {
            foreach (var d in hub.Trading.Deals.Where(d => d.State == DealState.Shipping || d.State == DealState.Accepted).ToList())
            {
                var card = Ui.Box(body, "CargoCard", true, 6, 3, new Color32(222, 226, 236, 255));
                if (d.State == DealState.Accepted) { Ui.Label(card, "Esperando a confirmação de " + Ui.Safe(d.With) + ". Sua carga já está embalada e fica guardada até a colônia dele voltar à sala.", "style_bodyTextSmall"); continue; }
                Route.Create(card, Face(d), Faces.Of(Mod.Room == null ? 0 : Mod.Room.LocalId), d.Get.Count > 0 ? Ui.Art(d.Get[0].Tag) : null, () => 1 - (float)(d.Left / d.Total));
                Goods(card, "<b>A caminho, de " + Ui.Safe(d.With) + "</b>", d.Get);
                var when = Ui.Label(card, "", "style_bodyTextSmall"); var live = when.gameObject.AddComponent<Live>();
                live.Label = when; live.Text = () => "Chega em " + CargoDock.Text((float)(d.Left / 600));
            }
        }

        void ColonyRow(Member p)
        {
            var row = Ui.Box(body, "ColonyRow", true, 6, 4, Ui.Row);
            var top = Ui.Box(row, "ColonyHead", false, 0, 6);
            Ui.Size(Ui.Picture(top, "Face", Faces.Of(p.Face), Color.white).gameObject, 40, 40);
            var names = Ui.Box(top, "Names", true); Ui.Size(names, 0, -1, 1);
            Ui.Label(names, p.Colony != "" ? Ui.Safe(p.Colony) : "Colônia em preparação", "style_bodyTextWhite", wrap: false);
            Ui.Label(names, Ui.Safe(p.Name) + (p.Online ? "" : p.Place == Place.NoHub ? ", sem central" : ", sem sinal"), "style_bodyTextWhiteSmall", wrap: false);
            Ui.Bars(top, p.Online ? 3 : 0);
            var partner = hub.Trading.With(p.Id);
            if (hub.LedgerBroken) Ui.Label(row, "O registro de trocas desta colônia é de outra versão do mod.", "style_bodyTextWhiteSmall");
            else if (partner != null && partner.Mismatch) Ui.Label(row, Trading.MismatchText, "style_bodyTextWhiteSmall");
            else if (p.Online && partner != null) Ui.Button(row, "Propor troca", () => TradeScreen.Open(p.Id), true, -1, 28);
        }
    }
}
