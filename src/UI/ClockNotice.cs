using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Intercolonial.UI
{
    /// <summary>Etiqueta junto dos botões de velocidade: o retrato e o nome de quem pausou, ou de quem todos esperam.</summary>
    static class ClockNotice
    {
        static GameObject tag; static LocText label; static Image face;

        public static void Tick()
        {
            var bar = SpeedControlScreen.Instance;
            if (bar == null) return;
            if (tag == null)
            {
                if (SharedClock.Notice == "") return;
                tag = Ui.Box(bar.pauseButtonWidget.transform.parent.gameObject, "IntercolonialNotice", false, 4, 6, new Color32(43, 48, 67, 255));
                tag.AddComponent<LayoutElement>().ignoreLayout = true;
                var fit = tag.AddComponent<ContentSizeFitter>(); fit.horizontalFit = fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
                var r = (RectTransform)tag.transform;
                r.anchorMin = r.anchorMax = new Vector2(1, 0.5f); r.pivot = new Vector2(0, 0.5f); r.anchoredPosition = new Vector2(84, 0);
                face = Ui.Picture(tag, "Face", Faces.Unknown, Color.white); Ui.Size(face.gameObject, 24, 22);
                label = Ui.Label(tag, "", "style_bodyTextWhite", TextAlignmentOptions.Left, false); label.overflowMode = TextOverflowModes.Overflow;
                foreach (var g in tag.GetComponentsInChildren<Graphic>()) g.raycastTarget = false;
            }
            bool show = SharedClock.Notice != "";
            if (tag.activeSelf != show) tag.SetActive(show);
            if (!show) { label.text = ""; return; }
            var who = Faces.Of(SharedClock.NoticeBy);
            if (face.sprite != who) face.sprite = who;
            if (label.text == SharedClock.Notice) return;
            label.text = SharedClock.Notice; Ui.Pop(tag);

            // Logo depois do último botão da barra: com a caixa de areia ligada há um a mais.
            float right = float.MinValue; var corners = new Vector3[4];
            if (TopLeftControlScreen.Instance != null)
                foreach (var b in TopLeftControlScreen.Instance.GetComponentsInChildren<MultiToggle>()) { ((RectTransform)b.transform).GetWorldCorners(corners); right = Mathf.Max(right, corners[2].x); }
            var parent = (RectTransform)tag.transform.parent;
            if (right > float.MinValue) ((RectTransform)tag.transform).anchoredPosition = new Vector2(parent.InverseTransformPoint(new Vector3(right, 0)).x - parent.rect.xMax + 8, 0);
        }
    }
}
