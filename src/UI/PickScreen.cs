using System.Collections.Generic;
using System.Globalization;
using Intercolonial.Buildings;
using Intercolonial.Core;
using TMPro;
using UnityEngine;

namespace Intercolonial.UI
{
    /// <summary>Escolher uma quantidade de alguma coisa: o lance num leilão ou o pedágio de um planeta.</summary>
    public sealed class PickScreen : KScreen
    {
        static PickScreen open;
        List<string> tags; int which; float step, least; System.Func<string, float, string> send; System.Func<bool> valid;
        TextField field; GameObject what; LocText note; string about;

        /// <param name="send">Devolve o motivo de não dar, ou null.</param>
        internal static void Open(string title, string about, List<string> tags, float start, float step, float least, string confirm, System.Func<string, float, string> send, System.Func<bool> valid, string clear = null)
        {
            Close(); NameScreen.Close(); TradeScreen.Close(); TieScreen.Close(); Newspaper.Close();
            var go = Ui.Window("IntercolonialPickScreen", 440); open = go.AddComponent<PickScreen>(); var o = open;
            o.activateOnSpawn = true; o.ConsumeMouseScroll = true; o.tags = tags; o.step = step; o.least = least; o.send = send; o.valid = valid; o.about = about;
            var body = Ui.Box(Ui.Framed(go, title, o.Deactivate), "Body", true, 14, 10); o.note = Ui.Label(body, about, "style_bodyTextWhite");
            var row = Ui.Box(body, "Pick", false, 6, 6, Ui.Row);
            if (tags.Count > 1) Ui.Button(row, "<", () => o.Turn(-1), false, 28, 30);
            o.what = Ui.Box(row, "What", false, 0, 6); Ui.Size(o.what, 0, 36, 1);
            if (tags.Count > 1) Ui.Button(row, ">", () => o.Turn(1), false, 28, 30);
            Ui.Button(row, "-", () => o.Add(-step), false, 32, 30); o.field = Ui.Input(row, "PickAmount", "0", 6, _ => false); Ui.Size(o.field.gameObject, 70, 30, 0); Ui.Button(row, "+", () => o.Add(step), false, 32, 30);
            o.Write(start); o.Turn(0);
            var foot = Ui.Box(body, "Buttons", false, 0, 8);
            Ui.Button(foot, clear ?? L.T("Cancelar"), () => { if (clear != null) send(null, 0); o.Deactivate(); }, false, -1, 34); Ui.Button(foot, confirm, o.Go, true, -1, 34);
            go.SetActive(true); Ui.Pop(go);
        }

        public static void Close() { if (open != null) open.Deactivate(); }
        public override float GetSortKey() => 50f;
        protected override void OnCleanUp() { if (open == this) open = null; base.OnCleanUp(); }
        public override void OnKeyDown(KButtonEvent e)
        {
            for (var a = Action.Plan1; a <= Action.Plan10; a++) if (e.TryConsume(a)) return; // números são para a quantidade
            if (e.TryConsume(Action.Escape) || e.TryConsume(Action.MouseRight)) Deactivate(); else base.OnKeyDown(e);
        }
        void Update() { if (!valid()) Deactivate(); }

        void Turn(int by)
        {
            which = (which + by + tags.Count) % tags.Count; Ui.Clear(what); Ui.Icon(what, tags[which], 30);
            Ui.Size(Ui.Label(what, DockStock.Name(tags[which]), "style_bodyTextWhite", TextAlignmentOptions.Left, false).gameObject, 0, -1, 1);
        }
        float Read => float.TryParse(field.field.text.Trim().Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out float v) ? v : 0;
        void Write(float v) => field.field.text = v.ToString("0.#", CultureInfo.InvariantCulture).Replace('.', ',');
        void Add(float by) => Write(Mathf.Clamp(Read + by, least, 100000));
        void Go()
        {
            float v = Read; if (!DockStock.ByMass(tags[which])) v = Mathf.Floor(v);
            string no = v < least ? L.T("O mínimo é {0}.", DockStock.Quantity(tags[which], least)) : send(tags[which], v);
            if (no == null) { Sounds.Ui(Sounds.Closed); Deactivate(); } else note.text = about + "\n\n<color=#FF9AA2>" + no + "</color>";
        }
    }
}
