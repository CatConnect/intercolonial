using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Intercolonial.UI
{
    /// <summary>Monta telas com as molduras, cores, fontes e sons do próprio jogo.</summary>
    static class Ui
    {
        public static readonly Color Dark = new Color32(31, 34, 43, 255);
        public static readonly Color Row = new Color32(62, 67, 87, 255);
        public static readonly Color Title = new Color32(127, 61, 94, 255);

        static readonly Dictionary<string, UnityEngine.Object> cache = new Dictionary<string, UnityEngine.Object>();

        static T Find<T>(string name) where T : UnityEngine.Object
        {
            string key = typeof(T).Name + "/" + name;
            if (cache.TryGetValue(key, out var o) && o != null) return (T)o;
            var found = Resources.FindObjectsOfTypeAll<T>().FirstOrDefault(x => x.name == name);
            if (found == null) Mod.Log("Recurso do jogo não encontrado: " + key);
            cache[key] = found;
            return found;
        }

        public static Sprite Sprite(string name) => Find<Sprite>(name);

        /// <summary>Texto que veio de outra pessoa: não pode virar formatação nem link.</summary>
        public static string Safe(string s) => Core.Codec.Safe(s);

        static GameObject Node(string name, GameObject parent)
        {
            var go = new GameObject(name, typeof(RectTransform)) { layer = parent.layer };
            go.SetActive(false);
            go.transform.SetParent(parent.transform, false);
            return go;
        }

        public static void Fill(GameObject go)
        {
            var r = (RectTransform)go.transform;
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
        }

        public static GameObject Box(GameObject parent, string name, bool vertical, int pad = 0, float gap = 0, Color? color = null, string sprite = "web_box")
        {
            var go = Node(name, parent);
            var g = vertical ? go.AddComponent<VerticalLayoutGroup>() : (HorizontalOrVerticalLayoutGroup)go.AddComponent<HorizontalLayoutGroup>();
            g.padding = new RectOffset(pad, pad, pad, pad); g.spacing = gap;
            g.childControlWidth = g.childControlHeight = true;
            g.childForceExpandWidth = vertical; g.childForceExpandHeight = false;
            g.childAlignment = vertical ? TextAnchor.UpperCenter : TextAnchor.MiddleLeft;
            if (color != null) Paint(go, color.Value, sprite);
            go.SetActive(true);
            return go;
        }

        static void Paint(GameObject go, Color color, string sprite)
        {
            var img = go.AddComponent<Image>();
            img.sprite = Sprite(sprite); img.type = Image.Type.Sliced; img.color = color;
        }

        /// <summary>Janela no meio da tela, ainda escondida, sem parar o jogo.</summary>
        public static GameObject Window(string name, float width)
        {
            var parent = GameScreenManager.Instance.ssOverlayCanvas.transform.Find("MiddleCenter - InFrontOfEverything");
            var go = Node(name, parent.gameObject); var r = (RectTransform)go.transform;
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f); r.sizeDelta = new Vector2(width, 0); r.anchoredPosition = new Vector2(-60, 20);
            return go;
        }

        /// <summary>O fundo e a barra de título de uma janela, com a altura do que houver dentro.</summary>
        public static GameObject Framed(GameObject go, string title, System.Action close)
        {
            var panel = Box(go, "Panel", true, 0, 0, Dark);
            var fit = go.AddComponent<VerticalLayoutGroup>(); fit.childControlHeight = fit.childControlWidth = true; fit.childForceExpandHeight = false;
            go.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            TitleBar(panel, title, close); return panel;
        }

        public static void Say(KButton b, string text) => b.GetComponentInChildren<LocText>().text = text;

        public static LayoutElement Size(GameObject go, float w = -1, float h = -1, float flexW = -1)
        {
            var e = go.GetComponent<LayoutElement>() ?? go.AddComponent<LayoutElement>();
            if (w >= 0) e.minWidth = e.preferredWidth = w;
            if (h >= 0) e.minHeight = e.preferredHeight = h;
            if (flexW >= 0) e.flexibleWidth = flexW;
            return e;
        }

        public static LocText Label(GameObject parent, string text, string style = "style_bodyText", TextAlignmentOptions align = TextAlignmentOptions.Left, bool wrap = true)
        {
            var go = Node("Label", parent);
            var t = go.AddComponent<LocText>();
            t.key = ""; t.textStyleSetting = Find<TextStyleSetting>(style); t.alignment = align; t.raycastTarget = false;
            go.SetActive(true);
            t.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            if (!wrap) t.overflowMode = TextOverflowModes.Ellipsis;
            t.text = text;
            return t;
        }

        public static KButton Button(GameObject parent, string text, System.Action onClick, bool pink = false, float width = -1, float height = 32, string tooltip = null, string icon = null)
        {
            var go = Node(icon ?? "Button", parent);
            var img = go.AddComponent<KImage>();
            img.sprite = Sprite("web_button"); img.type = Image.Type.Sliced;
            img.colorStyleSetting = Find<ColorStyleSetting>(pink ? "colorstyle_buttonPink" : "colorstyle_button");
            var b = go.AddComponent<KButton>();
            b.soundPlayer = new ButtonSoundPlayer { Enabled = true };
            b.bgImage = img; b.additionalKImages = new KImage[0];
            b.onClick += onClick;
            Size(go, width, height, width < 0 ? 1 : -1);
            if (icon != null)
            {
                var i = Node("Icon", go); Fill(i);
                var r = (RectTransform)i.transform; r.offsetMin = new Vector2(4, 4); r.offsetMax = new Vector2(-4, -4);
                var im = i.AddComponent<Image>(); im.sprite = Sprite(icon); im.preserveAspect = true; im.raycastTarget = false;
                i.SetActive(true);
            }
            else Fill(Label(go, text, "style_buttontitle", TextAlignmentOptions.Center, false).gameObject);
            if (tooltip != null) Tip(go, tooltip);
            go.SetActive(true);
            img.ApplyColorStyleSetting();
            return b;
        }

        /// <summary>Botão grande com figura, título e explicação, como os da escolha de modo do jogo.</summary>
        public static void Choice(GameObject parent, Sprite art, string title, string about, System.Action onClick, bool pink)
        {
            var b = Button(parent, "", onClick, pink, -1, 168);
            var box = Box(b.gameObject, "Choice", true, 12, 6); Fill(box);
            Size(Picture(box, "Art", art, Color.white).gameObject, -1, 72);
            Label(box, title, "style_buttontitle", TextAlignmentOptions.Center);
            Label(box, about, "style_bodyTextWhiteSmall", TextAlignmentOptions.Center);
        }

        public static void Tip(GameObject go, string text)
        {
            var t = go.GetComponent<ToolTip>() ?? go.AddComponent<ToolTip>();
            t.SetSimpleTooltip(text);
        }

        /// <summary>Barra rosa com título e botão de fechar, como nas telas do jogo.</summary>
        public static void TitleBar(GameObject parent, string text, System.Action onClose)
        {
            var bar = Node("TitleBar", parent);
            Paint(bar, Title, "web_box"); Size(bar, -1, 24);
            Fill(Label(bar, text, "style_titleText", TextAlignmentOptions.Center).gameObject);
            var x = Button(bar, null, onClose, false, 24, 24, null, "cancel");
            var r = (RectTransform)x.transform;
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(1, 0.5f); r.sizeDelta = new Vector2(24, 24); r.anchoredPosition = Vector2.zero;
            bar.SetActive(true);
        }

        public static TextField Input(GameObject parent, string name, string placeholder, int limit, Func<string, bool> onSubmit)
        {
            var go = Node(name, parent);
            Paint(go, Color.white, "web_box"); Size(go, -1, 28, 1);
            var f = go.AddComponent<KInputTextField>();
            var area = Node("Text Area", go); Fill(area);
            var ar = (RectTransform)area.transform; ar.offsetMin = new Vector2(8, 2); ar.offsetMax = new Vector2(-8, -2);
            area.AddComponent<RectMask2D>();
            var hint = Label(area, placeholder, "style_bodyTextGrey", TextAlignmentOptions.Left, false); Fill(hint.gameObject);
            var text = Label(area, "", "style_bodyText", TextAlignmentOptions.Left, false); Fill(text.gameObject);
            text.overflowMode = TextOverflowModes.Overflow; text.richText = false;
            area.SetActive(true);
            f.textViewport = ar; f.textComponent = text; f.placeholder = hint;
            f.characterLimit = limit; f.richText = false; f.lineType = TMP_InputField.LineType.SingleLine;
            f.customCaretColor = true; f.caretColor = Color.black; f.fontAsset = text.font; f.pointSize = 14;
            var k = go.AddComponent<TextField>();
            k.Setup(f, onSubmit);
            go.SetActive(true);
            return k;
        }

        /// <summary>Lista com barra de rolagem. Devolve onde colocar os itens.</summary>
        public static GameObject Scroll(GameObject parent, string name, float height, Color back, out KScrollRect rect)
        {
            var go = Node(name, parent);
            Paint(go, back, "web_box"); Size(go, -1, height, 1);
            var view = Node("Viewport", go); Fill(view);
            var vr = (RectTransform)view.transform; vr.offsetMin = new Vector2(2, 2); vr.offsetMax = new Vector2(-12, -2);
            view.AddComponent<RectMask2D>(); view.SetActive(true);
            var content = Box(view, "Content", true, 6, 4);
            var cr = (RectTransform)content.transform; cr.anchorMin = new Vector2(0, 1); cr.anchorMax = Vector2.one; cr.pivot = new Vector2(0, 1); cr.sizeDelta = Vector2.zero;
            content.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var bar = Node("Scrollbar", go);
            Paint(bar, Color.white, "build_menu_scrollbar_frame");
            var br = (RectTransform)bar.transform; br.anchorMin = new Vector2(1, 0); br.anchorMax = Vector2.one; br.pivot = new Vector2(1, 0.5f); br.sizeDelta = new Vector2(9, -4); br.anchoredPosition = new Vector2(-2, 0);
            var slide = Node("Sliding Area", bar); Fill(slide); slide.SetActive(true);
            var handle = Node("Handle", slide); Paint(handle, new Color32(161, 163, 174, 255), "build_menu_scrollbar_inner"); Fill(handle); handle.SetActive(true);
            var sb = bar.AddComponent<Scrollbar>();
            sb.direction = Scrollbar.Direction.BottomToTop; sb.handleRect = (RectTransform)handle.transform; sb.targetGraphic = handle.GetComponent<Image>();
            bar.SetActive(true);

            rect = go.AddComponent<KScrollRect>();
            rect.viewport = vr; rect.content = cr; rect.horizontal = false; rect.vertical = true;
            rect.verticalScrollbar = sb; rect.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            rect.movementType = ScrollRect.MovementType.Clamped;
            go.SetActive(true);
            return content;
        }

        public static Image Picture(GameObject parent, string name, Sprite sprite, Color color)
        {
            var go = Node(name, parent); var img = go.AddComponent<Image>();
            img.sprite = sprite; img.color = color; img.preserveAspect = true; img.raycastTarget = false;
            go.SetActive(true); return img;
        }

        /// <summary>Quadrado preso ao centro do pai.</summary>
        public static void Centre(GameObject go, float size)
        {
            var r = (RectTransform)go.transform;
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f); r.sizeDelta = new Vector2(size, size);
        }

        public static void Pop(GameObject go) { if (go.GetComponent<Pop>() == null) go.AddComponent<Pop>(); }

        /// <summary>Força do sinal, de 0 a 3 barras.</summary>
        public static void Bars(GameObject parent, int n)
        {
            var box = Box(parent, "Signal", false, 0, 2); Size(box, 20, 16); box.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.LowerLeft;
            for (int i = 0; i < 3; i++) { var b = Node("Bar", box); Paint(b, i < n ? new Color32(158, 209, 112, 255) : new Color32(98, 103, 122, 255), "web_box"); Size(b, 5, 6 + i * 5); b.SetActive(true); }
        }

        public static Sprite Art(string tag) => Core.People.Is(tag) ? Person.Of(tag)?.Icon : Buildings.Arts.Is(tag) ? Buildings.Arts.Picture(tag) : Assets.TryGetPrefab(tag) == null ? null : Def.GetUISprite(Assets.GetPrefab(tag)).first;

        public static void Icon(GameObject parent, string tag, float size)
        {
            var go = Node("Icon", parent); var img = go.AddComponent<Image>();
            if (Buildings.Arts.Is(tag) || Core.People.Is(tag)) img.sprite = Art(tag);
            else { var art = Def.GetUISprite(Assets.GetPrefab(tag)); img.sprite = art.first; img.color = art.second; }
            img.preserveAspect = true; img.raycastTarget = false;
            Size(go, size, size); go.SetActive(true);
        }

        public static void Bar(GameObject parent, float amount)
        {
            var back = Node("Bar", parent); Paint(back, Row, "web_box"); Size(back, -1, 10);
            var fill = Node("Fill", back); Paint(fill, new Color32(135, 184, 219, 255), "web_box"); Fill(fill);
            ((RectTransform)fill.transform).anchorMax = new Vector2(Mathf.Clamp01(amount), 1);
            fill.SetActive(true); back.SetActive(true);
        }

        public static void Clear(GameObject box)
        {
            for (int i = box.transform.childCount - 1; i >= 0; i--)
            {
                var c = box.transform.GetChild(i).gameObject;
                c.SetActive(false); c.transform.SetParent(null, false);
                UnityEngine.Object.Destroy(c);
            }
        }
    }

    /// <summary>Campo de texto do jogo: enquanto está em uso, os atalhos ficam bloqueados.</summary>
    public sealed class TextField : KInputField
    {
        Func<string, bool> submit;
        bool refocus;

        internal void Setup(KInputTextField f, Func<string, bool> onSubmit)
        {
            AccessTools.Field(typeof(KInputField), "inputField").SetValue(this, f);
            submit = onSubmit; activateOnSpawn = true;
        }

        protected override void OnSpawn()
        {
            base.OnSpawn();
            if (submit == null) return;
            field.onSubmit.AddListener(_ => { Send(); refocus = true; });
            onEndEdit += () => { if (refocus && isActiveAndEnabled) field.ActivateInputField(); refocus = false; };
        }

        public void Send()
        {
            if (submit(field.text)) field.text = "";
        }
    }
}
