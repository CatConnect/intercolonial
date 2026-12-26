using System.Linq;
using Intercolonial.Buildings;
using Intercolonial.Core;
using UnityEngine;

namespace Intercolonial.UI
{
    /// <summary>A relação com uma colônia: o que vale hoje, o que cada lado quer e, com um rival, as cargas dele em viagem.</summary>
    public sealed class TieScreen : KScreen
    {
        static TieScreen open;
        ulong player; GameObject body; string shown, error = ""; float next;

        public static void Open(ulong player)
        {
            Close(); NameScreen.Close(); TradeScreen.Close(); PickScreen.Close(); Newspaper.Close();
            var go = Ui.Window("IntercolonialTieScreen", 480); open = go.AddComponent<TieScreen>();
            open.player = player; open.activateOnSpawn = true; open.ConsumeMouseScroll = true;
            string where = Ui.Safe(Mod.Room.Session.Players.Find(p => p.Id == player)?.Colony ?? "");
            open.body = Ui.Box(Ui.Framed(go, L.T("RELAÇÕES COM {0}", where.ToUpper()), open.Deactivate), "Body", true, 14, 10);
            open.Refresh(); go.SetActive(true); Ui.Pop(go);
        }

        public static void Close() { if (open != null) open.Deactivate(); }
        public override float GetSortKey() => 50f;
        protected override void OnCleanUp() { if (open == this) open = null; base.OnCleanUp(); }
        public override void OnKeyDown(KButtonEvent e) { if (e.TryConsume(Action.Escape) || e.TryConsume(Action.MouseRight)) Deactivate(); else base.OnKeyDown(e); }
        void Update() { if (Time.unscaledTime < next) return; next = Time.unscaledTime + 0.25f; Refresh(); }

        internal static string Name(Stance s) => s == Stance.Ally ? L.T("Aliados") : s == Stance.Rival ? L.T("Rivais") : L.T("Neutros");
        static string Wish(Stance s) => s == Stance.Ally ? L.T("aliança") : s == Stance.Rival ? L.T("rivalidade") : L.T("neutralidade");
        internal static Color Paint(Stance s) => s == Stance.Ally ? new Color32(86, 130, 96, 255) : s == Stance.Rival ? new Color32(140, 58, 62, 255) : (Color)Ui.Row;
        internal static string About(Stance s) => s == Stance.Ally ? L.T("As cargas vão pelo atalho e levam metade do tempo. Nos planetas um do outro, ninguém paga pedágio.")
            : s == Stance.Rival ? L.T("As cargas dão a volta e levam o dobro do tempo. Os contratos esperam a paz. As cargas de cada um podem ser interceptadas pelo outro.")
            : L.T("Trocas, contratos e apostas correm normalmente.");

        void Refresh()
        {
            var t = IntercolonialHub.Instance?.Trading; var p = t?.With(player); if (p == null) { Deactivate(); return; }
            var tie = t.TieWith(p.Colony); bool foe = tie.Now == Stance.Rival;
            string now = tie.Mine + "" + tie.Next + tie.Theirs + tie.TheirNext + tie.Closed + tie.TheirClosed + error + (t.RaidWait > 0) + (foe ? string.Join(",", p.Routes.Select(r => r.Id)) : "");
            if (now == shown) return; shown = now; Ui.Clear(body);
            var top = Ui.Box(body, "Now", false, 8, 8, Paint(tie.Now)); Ui.Size(Ui.Picture(top, "Face", Faces.Of(player), Color.white).gameObject, 44, 44);
            Ui.Size(Ui.Label(top, "<b>" + Name(tie.Now) + "</b>\n" + About(tie.Now), "style_bodyTextWhite").gameObject, 0, -1, 1);

            var row = Ui.Box(body, "Wishes", false, 0, 8);
            foreach (var s in new[] { Stance.Ally, Stance.Neutral, Stance.Rival })
            {
                var k = s; string word = s == Stance.Ally ? L.T("Aliança") : s == Stance.Rival ? L.T("Rivalidade") : L.T("Neutralidade");
                Ui.Button(row, tie.Next == s ? "<b>[ " + word + " ]</b>" : word, () => { error = t.Choose(p.Colony, k) ?? ""; shown = null; IntercolonialHub.Instance.Talk(); }, tie.Next == s, -1, 32,
                    About(s) + "\n\n" + (s == Stance.Ally ? L.T("Só vale se os dois quiserem.") : s == Stance.Rival ? L.T("Basta um dos dois querer.") : L.T("Para sair de uma rivalidade, os dois precisam querer. Para sair de uma aliança, basta um.")));
            }
            if (tie.Next != tie.Mine) Live(L.T("A sua escolha vale em {0}.", "{0}"), () => tie.Left);
            Ui.Label(body, tie.TheirNext != tie.Theirs ? L.T("Eles anunciaram: {0}. Começa a valer em até um ciclo.", Wish(tie.TheirNext)) : L.T("Do lado deles: {0}.", Wish(tie.Theirs)), "style_bodyTextWhiteSmall");
            if (error != "") Ui.Label(body, "<color=#FF9AA2>" + error + "</color>", "style_bodyTextWhiteSmall");
            if (!foe) return;

            Ui.Button(body, tie.Closed ? L.T("Reabrir o comércio") : L.T("Fechar o comércio"), () => { t.Close(p.Colony, !tie.Closed); shown = null; }, false, -1, 28, L.T("Com o comércio fechado, as propostas deles são recusadas sozinhas. O socorro continua passando."));
            if (tie.TheirClosed) Ui.Label(body, L.T("Eles fecharam o comércio com a sua colônia."), "style_bodyTextWhiteSmall");
            Ui.Label(body, "<b>" + L.T("Cargas deles em viagem") + "</b>", "style_bodyTextWhite");
            if (p.Routes.Count == 0) Ui.Label(body, L.T("O radar não vê nenhuma agora."), "style_bodyTextWhiteSmall");
            foreach (var r in p.Routes.ToList())
            {
                var line = Ui.Box(body, "Route", false, 6, 8, Ui.Row); Ui.Icon(line, r.Tag, 30); var x = r;
                Ui.Size(Ui.Label(line, DockStock.Name(r.Tag) + "\n" + (r.From == "" ? L.T("num foguete voltando para casa") : L.T("vem de {0}", Ui.Safe(r.From))) + (r.Escort ? L.T(", com escolta") : ""), "style_bodyTextWhiteSmall").gameObject, 0, -1, 1);
                if (t.RaidWait <= 0) Ui.Button(line, L.T("Interceptar"), () => { error = t.Raid(player, x) ?? ""; shown = null; IntercolonialHub.Instance.Talk(); }, true, 120, 30, r.Escort ? L.T("Com escolta, quase nunca dá certo.") : L.T("Se der certo, parte da carga muda de dono. Se não der, eles ficam sabendo que alguém tentou."));
            }
            if (t.RaidWait > 0) Live(L.T("Seus piratas voltam ao trabalho em {0}.", "{0}"), () => t.RaidWait);
        }

        void Live(string text, System.Func<double> left)
        {
            var l = Ui.Label(body, "", "style_bodyTextWhiteSmall"); var live = l.gameObject.AddComponent<Live>(); live.Label = l; live.Text = () => text.Replace("{0}", CargoDock.Text((float)(System.Math.Max(0, left()) / 600)));
        }
    }
}
