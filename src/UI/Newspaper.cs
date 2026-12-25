using System.Collections.Generic;
using System.Linq;
using Intercolonial.Buildings;
using Intercolonial.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Intercolonial.UI
{
    /// <summary>Uma notícia do jornal. Só o que é do comércio vira notícia: nada da base de ninguém.</summary>
    sealed class News
    {
        public string Kind = "", Who = "", What = "", Icon = ""; public int Cycle, Face;

        public string Save() => string.Join("\t", new[] { Kind, Who, What, Icon, Cycle.ToString(), Face.ToString() }.Select(x => x.Replace('\t', ' ')));
        public static News Load(string s) { var p = s.Split('\t'); return p.Length != 6 || !int.TryParse(p[4], out int c) || !int.TryParse(p[5], out int f) ? null : new News { Kind = p[0], Who = p[1], What = p[2], Icon = p[3], Cycle = c, Face = f }; }

        /// <summary>O quanto a notícia merece a primeira página.</summary>
        public int Weight => Kind == "sos" ? 6 : Kind == "help" ? 6 : Kind == "surprise" ? 5 : Kind == "art" ? 5 : Kind == "done" ? 4 : Kind == "chat" ? 3 : 2;

        public string Title
        {
            get
            {
                switch (Kind)
                {
                    case "sos": return L.T("SOCORRO CHEGOU A TEMPO");
                    case "help": return L.T("HERÓIS DA ENCOMENDA");
                    case "surprise": return L.T("O QUE HAVIA NA CAIXA?");
                    case "art": return L.T("CULTURA ATRAVESSA O ESPAÇO");
                    case "done": return L.T("CONTRATO CUMPRIDO");
                    case "chat": return L.T("FOFOCA INTERESTELAR");
                    default: return Cycle % 3 == 0 ? L.T("NEGÓCIO FECHADO") : Cycle % 3 == 1 ? L.T("COMÉRCIO EM ALTA") : L.T("CAMINHÃO? QUE CAMINHÃO?");
                }
            }
        }

        /// <summary>O que o personagem diz no quadrinho.</summary>
        public string Quote
        {
            get
            {
                switch (Kind)
                {
                    case "sos": return L.T("Aguentem firme!");
                    case "help": return L.T("Não vou chorar. Não vou.");
                    case "surprise": return L.T("Não balancem!");
                    case "art": return L.T("Cuidado com a moldura!");
                    case "done": return L.T("Assinado e carimbado.");
                    case "chat": return L.T("Aí também não tem banheiro?");
                    default: return Cycle % 2 == 0 ? L.T("Foi um ótimo negócio!") : L.T("Confere aí se não veio pedra.");
                }
            }
        }

        public string Text
        {
            get
            {
                string who = Ui.Safe(Who);
                switch (Kind)
                {
                    case "sos": return L.T("{0} mandou {1}. Testemunhas choraram, mas pode ter sido o cloro.", who, What);
                    case "help": return L.T("Esta colônia mandou {1} para {0}. O herói pediu para não ser identificado e deu três entrevistas.", who, What);
                    case "surprise": return L.T("{0} mandou uma caixa misteriosa. Dentro: {1}. Peritos confirmam que era presente.", who, What);
                    case "art": return L.T("{1} chegou de {0}. A crítica chamou de \"retangular\".", who, What);
                    case "done": return L.T("Todas as remessas combinadas com {0} foram entregues. Ninguém leu as letras miúdas.", who);
                    case "chat": return L.T("{1} passou o lazer conversando com {0}. Assunto principal: banheiros.", who, What);
                    default: return What == "" ? L.T("Troca fechada com {0}. Os dois lados dizem que saíram ganhando.", who) : L.T("{0} mandou {1}. Os dois lados dizem que saíram ganhando.", who, What);
                }
            }
        }
    }

    /// <summary>Jornal Intercolonial: uma página de quadrinhos com as trocas dos últimos ciclos.</summary>
    public sealed class Newspaper : KModalScreen
    {
        static Newspaper open;
        static readonly Color Paper = new Color32(236, 229, 208, 255), Ink = new Color32(48, 44, 40, 255);
        static readonly Color[] Panels = { new Color32(244, 201, 126, 255), new Color32(158, 205, 201, 255), new Color32(230, 164, 150, 255), new Color32(186, 200, 146, 255) };

        public static void Open()
        {
            if (open != null || IntercolonialHub.Instance == null) return;
            var parent = GameScreenManager.Instance.ssOverlayCanvas.transform.Find("MiddleCenter - InFrontOfEverything");
            var go = new GameObject("IntercolonialNewspaper", typeof(RectTransform)) { layer = parent.gameObject.layer };
            go.transform.SetParent(parent, false); Ui.Fill(go);
            open = go.AddComponent<Newspaper>();
        }

        public override float GetSortKey() => 60f;
        protected override void OnCleanUp() { if (open == this) open = null; base.OnCleanUp(); }

        protected override void OnPrefabInit()
        {
            base.OnPrefabInit(); pause = false; // o tempo é de todos: ler o jornal não para ninguém
            var hub = IntercolonialHub.Instance;
            var panel = Ui.Box(gameObject, "Paper", true, 0, 0, Paper);
            var r = (RectTransform)panel.transform; r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f); r.sizeDelta = new Vector2(720, 0);
            panel.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            Ui.TitleBar(panel, L.T("ÚLTIMAS NOTÍCIAS"), Deactivate);
            var body = Ui.Box(panel, "Body", true, 18, 8);
            Text(body, "<size=30><b>" + L.T("JORNAL INTERCOLONIAL") + "</b></size>", TextAlignmentOptions.Center);
            Rule(body);
            Text(body, L.T("Edição {0}  •  Ciclo {1}  •  Preço: uma alga", hub.Edition, hub.Page.Count == 0 ? GameUtil.GetCurrentCycle() : hub.Page.Max(n => n.Cycle)), TextAlignmentOptions.Center);
            Rule(body);
            for (int i = 0; i < hub.Page.Count; i += 2)
            {
                var row = Ui.Box(body, "Row", false, 0, 10);
                for (int k = i; k < i + 2 && k < hub.Page.Count; k++) Frame(row, hub.Page[k], Panels[k % Panels.Length]);
            }
            Text(body, "<i>" + L.T("Classificados: vende-se eco de rádio, pouco uso. Tratar com a Central.") + "</i>", TextAlignmentOptions.Center);
            Ui.Pop(panel); Sounds.Ui("HUD_Click_Open");
        }

        static LocText Text(GameObject parent, string text, TextAlignmentOptions align) { var t = Ui.Label(parent, text, "style_bodyText", align); t.color = Ink; return t; }
        static void Rule(GameObject parent) => Ui.Size(Ui.Box(parent, "Rule", false, 0, 0, Ink), -1, 2);

        /// <summary>Um quadrinho: quem mandou, o que mandou e a legenda.</summary>
        static void Frame(GameObject row, News n, Color color)
        {
            var edge = Ui.Box(row, "Frame", true, 3, 0, Ink); Ui.Size(edge, 0, -1, 1);
            var box = Ui.Box(edge, "Inside", true, 10, 6, color);
            Text(box, "<b>" + n.Title + "</b>", TextAlignmentOptions.Center);
            var scene = Ui.Box(box, "Scene", false, 0, 14); Ui.Size(scene, -1, 92); scene.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleCenter;
            Ui.Size(Ui.Picture(scene, "Face", n.Face < 0 ? Faces.Unknown : Faces.Of((byte)n.Face), Color.white).gameObject, 88, 88);
            var says = Ui.Box(scene, "Balloon", true, 8, 0, Color.white); Ui.Size(says, 130, -1);
            Text(says, n.Quote, TextAlignmentOptions.Center);
            var art = n.Icon == "" ? Ui.Sprite("crew_state_happy") : Ui.Art(n.Icon);
            if (art != null) { var pic = Ui.Picture(scene, "What", art, Color.white); Ui.Size(pic.gameObject, 64, 64); pic.rectTransform.localRotation = Quaternion.Euler(0, 0, -8); }
            Text(box, n.Text, TextAlignmentOptions.TopLeft);
        }
    }
}
