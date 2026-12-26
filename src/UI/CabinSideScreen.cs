using System.Linq;
using Intercolonial.Buildings;
using Intercolonial.Core;
using TMPro;
using UnityEngine;

namespace Intercolonial.UI
{
    /// <summary>Painel lateral da Cabine de Viagem: quem vai e para onde.</summary>
    public sealed class CabinSideScreen : SideScreenContent
    {
        Cabin cabin; GameObject body; string shown = ""; float next; int who; ulong to;

        public override bool IsValidForTarget(GameObject target) => target.GetComponent<Cabin>() != null;
        public override string GetTitle() => L.T("Viagem");
        public override void SetTarget(GameObject target) { cabin = target.GetComponent<Cabin>(); shown = null; Refresh(); }
        public override void ClearTarget() => cabin = null;

        internal static CabinSideScreen Create(GameObject parent)
        {
            var go = Ui.Box(parent, "CabinSideScreen", true); go.SetActive(false); Ui.Size(go, 280);
            var s = go.AddComponent<CabinSideScreen>(); s.body = Ui.Box(go, "Contents", true, 8, 6); return s;
        }

        void Update() { if (cabin == null || Time.unscaledTime < next) return; next = Time.unscaledTime + 0.3f; Refresh(); }

        void Refresh()
        {
            if (cabin == null) return;
            var hub = IntercolonialHub.Instance; var s = Mod.Room?.Session; var folk = Folk.Live.OrderBy(Folk.Name).ToList();
            var there = s == null || hub == null || !s.Connected || !hub.Online ? new System.Collections.Generic.List<Member>() : s.Players.Where(p => p.Id != Mod.Room.LocalId && p.Online && hub.Found(p.Id) && hub.Trading.With(p.Id) != null).ToList();
            string now = cabin.Uid + "|" + cabin.Aboard + cabin.Asked + cabin.Why + who + "|" + to + "|" + string.Join(",", folk.Select(Folk.Name)) + "|" + string.Join(",", there.Select(p => p.Colony + hub.Trading.With(p.Id).Docks + hub.Trading.With(p.Id).Mismatch)) + hub?.Problem + cabin.Ready;
            if (now == shown) return; shown = now; Ui.Clear(body);
            if (cabin.Uid != 0) { Waiting(there); return; }
            if (hub == null || folk.Count == 0) return;
            who = (who % folk.Count + folk.Count) % folk.Count; var m = folk[who];
            var card = Ui.Box(body, "TravelerCard", true, 6, 4, new Color32(222, 226, 236, 255));
            Ui.Label(card, "<b>" + L.T("Quem vai?") + "</b>", "style_bodyTextSmall");
            var pick = Ui.Box(card, "Pick", false, 0, 6); Ui.Button(pick, "<", () => { who--; }, false, 28, 40);
            Ui.Size(Ui.Picture(pick, "Face", Person.Portrait(m.nameStringKey ?? ""), Color.white).gameObject, 44, 44);
            Ui.Size(Ui.Label(pick, "<b>" + Folk.Name(m) + "</b>", "style_bodyTextSmall", TextAlignmentOptions.Left, false).gameObject, 0, -1, 1); Ui.Button(pick, ">", () => { who++; }, false, 28, 40);
            Ui.Label(card, Person.Of(m).About, "style_bodyTextSmall");
            string no = Cabin.Unfit(m);
            Ui.Label(body, "<b>" + L.T("Para onde?") + "</b>", "style_bodyTextSmall");
            if (there.Count == 0) { Ui.Label(body, hub.Problem ?? L.T("Nenhuma colônia em contato agora."), "style_bodyTextSmall"); return; }
            if (there.All(p => p.Id != to)) to = there[0].Id;
            foreach (var p in there)
            {
                ulong id = p.Id; var row = Ui.Box(body, "Destination", false, 4, 6, id == to ? Ui.Title : Ui.Row);
                Ui.Size(Ui.Picture(row, "Face", Faces.Of(p.Face), Color.white).gameObject, 34, 34);
                if (there.Count > 1) Ui.Button(row, Ui.Safe(p.Colony), () => to = id, id == to, -1, 30); else Ui.Size(Ui.Label(row, Ui.Safe(p.Colony), "style_bodyTextWhite", wrap: false).gameObject, 0, -1, 1);
            }
            var dest = there.First(p => p.Id == to); var partner = hub.Trading.With(to);
            if (no == null && partner.Mismatch) no = Trading.MismatchText;
            if (no == null && (partner.Docks & 4) == 0) no = L.T("A outra colônia ainda não tem Cabine de Viagem.");
            if (no != null) { Ui.Label(body, "<color=#B0303C>" + no + "</color>", "style_bodyTextSmall"); return; }
            Ui.Button(body, L.T("Embarcar {0}", Folk.Name(m)), () => cabin.Call(m, partner.Colony, dest.Colony), true, -1, 32, L.T("{0} vai morar em {1} para sempre, se eles aceitarem. A roupa e o que carrega ficam aqui.", Folk.Name(m), Ui.Safe(dest.Colony)));
        }

        void Waiting(System.Collections.Generic.List<Member> there)
        {
            var p = cabin.Passenger; string where = Ui.Safe(cabin.Where);
            var card = Ui.Box(body, "TravelerCard", true, 6, 4, new Color32(222, 226, 236, 255)); var head = Ui.Box(card, "Head", false, 0, 6);
            Ui.Size(Ui.Picture(head, "Face", p != null ? p.Icon : Person.Portrait(Folk.Find(cabin.Uid)?.nameStringKey ?? ""), Color.white).gameObject, 44, 44);
            Ui.Size(Ui.Label(head, "<b>" + Ui.Safe(cabin.Who) + "</b>\n" + (cabin.Called ? L.T("fazendo a mala para {0}", where) : cabin.Asked ? L.T("na cabine, esperando a resposta de {0}", where) : L.T("na cabine, esperando contato com {0}", where)), "style_bodyTextSmall").gameObject, 0, -1, 1);
            if (cabin.Aboard && !cabin.Asked && cabin.Why != "") Ui.Label(card, "<color=#B0303C>" + cabin.Why + "</color>", "style_bodyTextSmall");
            if (cabin.Called && !cabin.Ready) Ui.Label(card, "<color=#B0303C>" + L.T("A cabine está parada. Ninguém entra enquanto ela não funcionar.") + "</color>", "style_bodyTextSmall");
            Ui.Button(card, L.T("Ficar em casa"), () => { cabin.Cancel(); Sounds.Ui(Sounds.Undone); }, false, -1, 26, L.T("A mudança é cancelada e a vida continua aqui."));
        }
    }
}
