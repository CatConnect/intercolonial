using System.Collections.Generic;
using System.Linq;
using Intercolonial.Buildings;
using Intercolonial.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Intercolonial.UI
{
    /// <summary>A tela da central: radar com varredura, transmissões captadas e o nome das colônias surgindo do chiado.</summary>
    sealed class Radar : MonoBehaviour
    {
        static readonly Color Screen = new Color32(27, 43, 38, 255), Line = new Color32(74, 115, 84, 255), Light = new Color32(158, 209, 112, 255);
        const float Size = 118, Reach = Size / 2 - 14, Turn = 4;

        IntercolonialHub hub;
        RectTransform dial, sweep; LocText text;
        readonly List<Image> noise = new List<Image>();
        readonly List<float> noiseAt = new List<float>();
        readonly Dictionary<ulong, Image> blips = new Dictionary<ulong, Image>();
        float angle, typed; string line = "";

        public static Radar Create(GameObject parent)
        {
            var go = Ui.Box(parent, "Radar", false, 6, 8, Screen);
            var r = go.AddComponent<Radar>();
            var dial = Ui.Box(go, "Dial", false); Ui.Size(dial, Size, Size); r.dial = (RectTransform)dial.transform;
            Ring(dial, "circle_hard", Size, new Color32(20, 33, 29, 255));
            r.sweep = Sweep(dial);
            Ring(dial, "web-circle-thin", Size, Line); Ring(dial, "web-circle-thin", Size * 0.62f, Line); Ring(dial, "web-circle-thin", Size * 0.28f, Line);
            for (int i = 0; i < 5; i++) { r.noise.Add(Ring(dial, "circle_hard", 4, Light)); r.noiseAt.Add(0); r.Scatter(i); }
            Ring(dial, "circle_hard", 7, Light);
            var side = Ui.Box(go, "Heard", true); Ui.Size(side, 0, Size, 1);
            r.text = Ui.Label(side, "", "style_bodyTextWhiteSmall", TextAlignmentOptions.TopLeft);
            return r;
        }

        static Image Ring(GameObject dial, string sprite, float size, Color color)
        {
            var i = Ui.Picture(dial, sprite, Ui.Sprite(sprite), color); i.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            Ui.Centre(i.gameObject, size); return i;
        }

        static RectTransform Sweep(GameObject dial)
        {
            // Rastro da varredura: fatias cada vez mais claras.
            var hand = Ui.Box(dial, "Sweep", false); hand.AddComponent<LayoutElement>().ignoreLayout = true; Ui.Centre(hand, Size - 4);
            for (int i = 0; i < 12; i++)
            {
                var s = Ring(hand, "circle_hard", Size - 4, new Color(Light.r, Light.g, Light.b, 0.03f + i * 0.03f));
                s.type = Image.Type.Filled; s.fillMethod = Image.FillMethod.Radial360; s.fillOrigin = (int)Image.Origin360.Top; s.fillClockwise = true; s.fillAmount = 7 / 360f;
                s.transform.localRotation = Quaternion.Euler(0, 0, (11 - i) * 7);
            }
            return (RectTransform)hand.transform;
        }

        public void Show(IntercolonialHub h) { hub = h; typed = 0; line = ""; Update(); }

        /// <summary>A direção cresce no sentido do relógio, a partir de cima.</summary>
        static Vector2 At(float bearing, float reach) { float a = bearing * Mathf.Deg2Rad; return new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * reach; }

        void Scatter(int i) { noiseAt[i] = Random.Range(0f, 360f); noise[i].rectTransform.anchoredPosition = At(noiseAt[i], Random.Range(12f, Reach)); }

        static Color Fade(Color c, float a) => new Color(c.r, c.g, c.b, a);

        void Update()
        {
            if (hub == null) return;
            bool on = hub.Problem == null; float dt = Time.deltaTime; // pausado, o radar também para
            sweep.gameObject.SetActive(on);
            float was = angle; angle = (angle + dt * 360 / Turn) % 360;
            sweep.localRotation = Quaternion.Euler(0, 0, -angle);
            for (int i = 0; i < noise.Count; i++)
            {
                noise[i].color = Fade(Light, on ? Mathf.Pow(Tuning.Glow(angle, noiseAt[i]), 3) * 0.7f : 0);
                if (on && Tuning.Glow(was, noiseAt[i]) < 0.1f && Tuning.Glow(angle, noiseAt[i]) > 0.9f && Random.value < 0.6f) Scatter(i);
            }

            var s = Mod.Room?.Session;
            var near = s != null && s.Connected && on ? s.Players.Where(p => p.Id != Mod.Room.LocalId && (hub.Found(p.Id) || p.Online)).ToList() : new List<Member>();
            foreach (var gone in blips.Keys.Where(k => !near.Exists(p => p.Id == k)).ToList()) { Destroy(blips[gone].gameObject); blips.Remove(gone); }
            var where = Tuning.Bearings(near.Select(p => p.Id));
            foreach (var p in near)
            {
                if (!blips.TryGetValue(p.Id, out var b))
                    blips[p.Id] = b = Ring(dial.gameObject, "circle_hard", 10, Light);
                bool known = hub.Found(p.Id); float bearing = where[p.Id], signal = hub.Signal(p.Id);
                if (known && b.sprite != Faces.Of(p.Face)) { b.sprite = Faces.Of(p.Face); Ui.Centre(b.gameObject, 34); Ui.Pop(b.gameObject); }
                // O contato vem chegando da borda enquanto o sinal firma.
                b.rectTransform.anchoredPosition = At(bearing, known ? Reach * 0.72f : Mathf.Lerp(Reach, Reach * 0.72f, signal));
                b.color = known ? Fade(Color.white, p.Online ? 1 : 0.35f) : Fade(Light, 0.25f + Tuning.Glow(angle, bearing) * 0.75f);
            }

            string say = Say(on, near);
            if (say != line) { line = say; typed = 0; }
            typed += Time.unscaledDeltaTime * 45;
            string head = Head(on, near), full = head + (line == "" ? "" : (head == "" ? "" : "\n\n") + line.Substring(0, Mathf.Min(line.Length, (int)typed)) + (typed < line.Length ? "_" : ""));
            full = "<color=#9ED170>" + full + "</color>";
            if (text.text != full) text.text = full;
        }

        string Head(bool on, List<Member> near)
        {
            if (!on) return "";
            var next = near.Where(p => !hub.Found(p.Id)).OrderByDescending(p => hub.Signal(p.Id)).FirstOrDefault();
            string name = next == null ? "" : "\n<b>" + Ui.Safe(Tuning.Garble(next.Colony, hub.Signal(next.Id), (int)(Time.unscaledTime * 8))) + "</b>";
            if (hub.Searching) return L.T("SINAL {0}%", Mathf.FloorToInt(hub.Progress * 100)) + name;
            return next != null ? L.T("SINAL NOVO {0}%", Mathf.FloorToInt(hub.Signal(next.Id) * 100)) + name : hub.Contacts > 0 ? L.T("EM CONTATO") : L.T("OUVINDO");
        }

        string Say(bool on, List<Member> near)
        {
            if (!on) return hub.Problem;
            if (hub.Contacts > 0 && !near.Exists(p => !hub.Found(p.Id))) return Tuning.Chatter(hub.Step / 3, hub.gameObject.GetInstanceID());
            return Tuning.Heard(near.Exists(p => !hub.Found(p.Id)), hub.Searching ? hub.Progress : 1, hub.Step, hub.gameObject.GetInstanceID())
                .Replace("{hatch}", Plain(STRINGS.CREATURES.SPECIES.HATCH.NAME)).Replace("{puft}", Plain(STRINGS.CREATURES.SPECIES.PUFT.NAME));
        }

        /// <summary>O nome do bicho na tradução que o jogador usa.</summary>
        static string Plain(string name) => STRINGS.UI.StripLinkFormatting(name);
    }

    /// <summary>Caminho entre duas colônias, com a carga andando de uma para a outra.</summary>
    sealed class Route : MonoBehaviour
    {
        RectTransform crate; System.Func<float> where; Image hop;

        /// <param name="where">De 0, à esquerda, a 1, à direita.</param>
        public static Route Create(GameObject parent, Sprite from, Sprite to, Sprite cargo, System.Func<float> where, float size = 34, bool dark = false)
        {
            var go = Ui.Box(parent, "Route", false, 0, 4);
            var r = go.AddComponent<Route>(); r.where = where;
            Ui.Size(Ui.Picture(go, "From", from, Color.white).gameObject, size, size);
            var way = Ui.Box(go, "Way", false); Ui.Size(way, 0, size, 1);
            var dots = Ui.Box(way, "Dots", false); dots.AddComponent<LayoutElement>().ignoreLayout = true; Ui.Fill(dots);
            var g = dots.GetComponent<HorizontalLayoutGroup>(); g.childForceExpandWidth = true; g.childControlWidth = false; g.childAlignment = TextAnchor.MiddleCenter;
            for (int i = 0; i < 9; i++) { var d = Ui.Picture(dots, "Dot", Ui.Sprite("circle_hard"), dark ? new Color32(120, 126, 148, 255) : new Color32(160, 164, 180, 255)); d.rectTransform.sizeDelta = new Vector2(4, 4); Ui.Size(d.gameObject, 4, 4); }
            r.hop = Ui.Picture(way, "Cargo", cargo, Color.white); r.hop.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            r.crate = r.hop.rectTransform; r.crate.sizeDelta = new Vector2(size * 0.75f, size * 0.75f);
            Ui.Size(Ui.Picture(go, "To", to, Color.white).gameObject, size, size);
            r.Update(); return r;
        }

        void Update()
        {
            float x = Mathf.Clamp01(where());
            crate.anchorMin = crate.anchorMax = new Vector2(x, 0.5f);
            crate.anchoredPosition = new Vector2((0.5f - x) * crate.rect.width, Mathf.Abs(Mathf.Sin(Time.time * 5)) * 4);
            crate.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(Time.time * 5) * 6);
        }
    }

    /// <summary>Aparece com um pequeno salto.</summary>
    sealed class Pop : MonoBehaviour
    {
        float t;
        void OnEnable() { t = 0; transform.localScale = Vector3.one * 0.8f; }
        void Update()
        {
            t += Time.unscaledDeltaTime / 0.22f;
            float x = Mathf.Clamp01(t) - 1; // passa um pouco do tamanho e volta
            transform.localScale = Vector3.one * (1 + 0.2f * (2.7f * x * x * x + 1.7f * x * x));
            if (t >= 1) { transform.localScale = Vector3.one; Destroy(this); }
        }
    }

    /// <summary>Texto que muda sozinho, sem remontar a tela.</summary>
    sealed class Live : MonoBehaviour
    {
        public LocText Label; public System.Func<string> Text;
        void Update() { string s = Text(); if (Label.text != s) Label.text = s; }
    }
}
