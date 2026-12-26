using System.Collections.Generic;
using Intercolonial.Buildings;
using Intercolonial.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Intercolonial.UI
{
    /// <summary>Batismo: sugere um nome para um duplicante ou um gêiser de outra colônia. Quem mora lá decide.</summary>
    public sealed class NameScreen : KScreen
    {
        static NameScreen open;
        ulong player; TextField field;

        public static void Open(ulong player)
        {
            Close(); TradeScreen.Close(); TieScreen.Close(); PickScreen.Close();
            var go = Ui.Window("IntercolonialNameScreen", 440); open = go.AddComponent<NameScreen>();
            open.player = player; open.activateOnSpawn = true; open.ConsumeMouseScroll = true; open.Setup();
            go.SetActive(true); Ui.Pop(go);
        }

        public static void Close() { if (open != null) open.Deactivate(); }
        public override float GetSortKey() => 50f;
        protected override void OnCleanUp() { if (open == this) open = null; base.OnCleanUp(); }
        public override void OnKeyDown(KButtonEvent e) { if (e.TryConsume(Action.Escape) || e.TryConsume(Action.MouseRight)) Deactivate(); else base.OnKeyDown(e); }

        void Setup()
        {
            string where = Ui.Safe(Mod.Room.Session.Players.Find(p => p.Id == player)?.Colony ?? "");
            var panel = Ui.Framed(gameObject, L.T("BATISMO EM {0}", where.ToUpper()), Deactivate);
            var body = Ui.Box(panel, "Body", true, 14, 10);
            Ui.Label(body, L.T("Sugira um nome. Quem cuida de {0} escolhe quem vai usar, ou recusa.", where), "style_bodyTextWhite");
            field = Ui.Input(body, "BaptismField", L.T("Um nome para a vida toda"), 30, _ => false);
            var foot = Ui.Box(body, "Buttons", false, 0, 8);
            Ui.Button(foot, L.T("Para um duplicante"), () => Send("dupe"), true, -1, 34);
            Ui.Button(foot, L.T("Para um gêiser"), () => Send("geyser"), true, -1, 34);
        }

        void Send(string kind)
        {
            var hub = IntercolonialHub.Instance; string name = field.field.text.Trim(); var p = hub?.Trading.With(player);
            if (name == "" || p == null) return;
            hub.Trading.Post(p.Colony, "name", kind, name); hub.Talk(); Sounds.Ui(Sounds.Closed); Deactivate();
        }
    }
}
