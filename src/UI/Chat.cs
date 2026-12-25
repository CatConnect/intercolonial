using System.Text;
using Intercolonial.Core;
using TMPro;
using UnityEngine;

namespace Intercolonial.UI
{
    /// <summary>Conversa: usada na sala, antes da partida, e no painel da central.</summary>
    sealed class Chat
    {
        readonly LocText text;
        readonly KScrollRect scroll;
        readonly TextField input;
        readonly bool colony;
        public readonly GameObject Box;
        int shown = -1;
        int settle;

        /// <param name="colony">Conversa entre centrais. Falso: conversa da sala, no menu.</param>
        public Chat(GameObject parent, float height, bool colony)
        {
            this.colony = colony;
            Box = parent = Ui.Box(parent, "Chat", true, 0, 6);
            var list = Ui.Scroll(parent, "ChatLog", height, colony ? Color.white : (Color)new Color32(45, 49, 63, 255), out scroll);
            tall = this.height = height; log = scroll.gameObject;
            text = Ui.Label(list, "", colony ? "style_bodyTextSmall" : "style_bodyTextWhiteSmall", TextAlignmentOptions.TopLeft);
            var row = Ui.Box(parent, "ChatInput", false, 0, 4);
            input = Ui.Input(row, "ChatField", L.T("Escreva uma mensagem"), Codec.MaxText, t => Mod.Room != null && Mod.Room.Session.Say(t));
            Ui.Button(row, L.T("Enviar"), () => input.Send(), false, 70, 28);
        }

        /// <summary>Ninguém disse nada ainda: a caixa fica baixa e sobra lugar para o resto.</summary>
        public bool Empty { get; private set; }
        readonly float tall; readonly GameObject log;
        const float Short = 64;
        float height;

        /// <summary>Cede à lista de cima até <paramref name="wanted"/> de altura. Devolve quanto cedeu.</summary>
        public float Give(float wanted)
        {
            float h = Empty ? 34 : Mathf.Clamp(tall - wanted, Short, tall);
            if (Mathf.Abs(h - height) > 1) { if (settle > 0 || scroll.content.rect.height <= scroll.viewport.rect.height + 1 || scroll.verticalNormalizedPosition < 0.05f) settle = 3; height = h; Ui.Size(log, -1, h); } // quem está lendo o que passou não é puxado para o fim
            return tall - height;
        }

        public bool Typing => input.field.isFocused;

        public void Refresh()
        {
            var s = Mod.Room.Session;
            if (shown != s.LogVersion)
            {
                shown = s.LogVersion; settle = 3;
                var sb = new StringBuilder();
                foreach (var l in s.Log)
                {
                    if (l.Colony != colony) continue;
                    if (sb.Length > 0) sb.Append('\n');
                    if (l.From == null) sb.Append(colony ? "<i>" : "<i><color=#A9AEC2>").Append(Ui.Safe(l.Text)).Append(colony ? "</i>" : "</color></i>");
                    else sb.Append(colony ? "<b><color=#7F3D5E>" : "<b><color=#F0A8CC>").Append(Ui.Safe(l.From)).Append(":</color></b> ").Append(Ui.Safe(l.Text));
                }
                Empty = sb.Length == 0;
                if (Empty) sb.Append(colony ? "<i><color=#7A7F90>" + L.T("Canal aberto. Diga oi!") + "</color></i>" : "");
                text.text = sb.ToString();
            }
            if (settle > 0) { settle--; scroll.verticalNormalizedPosition = 0; } // o tamanho só fica certo alguns quadros depois
        }
    }
}
