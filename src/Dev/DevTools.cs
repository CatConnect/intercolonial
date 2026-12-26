#if DEV
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Intercolonial.Dev
{
    /// <summary>
    /// Só existe na compilação de desenvolvimento (-p:Dev=true). Lê comandos de um arquivo, um por linha,
    /// e escreve as respostas em outro. Os cliques passam pelo raycast da interface, como os do mouse.
    /// </summary>
    public sealed partial class DevTools : MonoBehaviour
    {
        static readonly string Dir = Path.Combine(Path.GetTempPath(), "intercolonial-dev");
        static string In => Path.Combine(Dir, "in.txt");
        static string Out => Path.Combine(Dir, "out.txt");

        readonly Queue<string> queue = new Queue<string>();
        float waitUntil, untilFrom;

        public static void Create()
        {
            Directory.CreateDirectory(Dir);
            File.Delete(In); File.WriteAllText(Out, "");
            var go = new GameObject("IntercolonialDev");
            DontDestroyOnLoad(go);
            go.AddComponent<DevTools>();
            Application.runInBackground = true;
        }

        static void Say(string s) => File.AppendAllText(Out, s + "\n");

        void Update()
        {
            if (queue.Count == 0 && File.Exists(In))
            {
                string[] lines;
                try { lines = File.ReadAllLines(In); File.Delete(In); } catch (IOException) { return; }
                foreach (var l in lines) if (l.Trim() != "") queue.Enqueue(l.Trim());
            }
            if (queue.Count == 0 || Time.realtimeSinceStartup < waitUntil) return;
            // "until x": espera a condição, no máximo 90 s.
            if (queue.Peek().StartsWith("until "))
            {
                if (untilFrom == 0) untilFrom = Time.realtimeSinceStartup;
                bool late = Time.realtimeSinceStartup - untilFrom > (queue.Peek() == "until menu" || queue.Peek() == "until colony" ? 60 : 15);
                if (!late && !Until(queue.Peek().Substring(6))) return;
                Say("> " + queue.Dequeue() + (late ? " => TEMPO ESGOTADO" : " => ok")); untilFrom = 0; return;
            }
            var line = queue.Dequeue();
            int sp = line.IndexOf(' ');
            string cmd = sp < 0 ? line : line.Substring(0, sp), arg = sp < 0 ? "" : line.Substring(sp + 1);
            try { Say("> " + line + " => " + (Run(cmd, arg) ?? "ok")); }
            catch (Exception e) { Say("> " + line + " => ERRO " + e); }
        }

        static bool Until(string what)
        {
            switch (what)
            {
                case "menu": return MainMenu.Instance != null && Game.Instance == null;
                case "game": return Game.Instance != null && SpeedControlScreen.Instance != null;
                case "colony": return Buildings.IntercolonialHub.Instance != null && SpeedControlScreen.Instance != null;
                default: return Resources.FindObjectsOfTypeAll<TMP_Text>().Any(t => t.isActiveAndEnabled && t.gameObject.scene.IsValid() && t.text.IndexOf(what, StringComparison.OrdinalIgnoreCase) >= 0);
            }
        }

        string Run(string cmd, string arg)
        {
            switch (cmd)
            {
                case "wait": waitUntil = Time.realtimeSinceStartup + float.Parse(arg, System.Globalization.CultureInfo.InvariantCulture); return null;
                case "end": return "FIM";
                case "shot": ScreenCapture.CaptureScreenshot(arg); waitUntil = Time.realtimeSinceStartup + 0.5f; return null;
                case "click": return Click(arg);
                case "type": return Type(arg);
                case "texts": return Texts();
                case "dump": return Dump(arg);
                case "assets": return AssetNames();
                case "quit": Application.Quit(); return null;
                case "load":
                    LoadingOverlay.Load(() => { if (Game.Instance != null) LoadScreen.ForceStopGame(); SaveLoader.SetActiveSaveFilePath(arg); Time.timeScale = 0; SaveLoader.LoadScene(); }); return null;
                case "save": SaveLoader.Instance.Save(arg == "" ? SaveLoader.GetActiveSaveFilePath() : arg); return null;
                case "speed": SpeedControlScreen.Instance.SetSpeed(int.Parse(arg)); return null;
                case "pause": SpeedControlScreen.Instance.TogglePause(); return "pausado=" + SpeedControlScreen.Instance.IsPaused;
                case "time": return "t=" + GameClock.Instance.GetTime() + " escala=" + Time.timeScale + " pausado=" + SpeedControlScreen.Instance.IsPaused + " vel=" + SpeedControlScreen.Instance.GetSpeed();
                default: return More(cmd, arg);
            }
        }

        static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;

        /// <summary>Clica no elemento interativo cujo texto (ou nome, com #) corresponde. "2:texto" pega o segundo.</summary>
        static string Click(string what)
        {
            int nth = 1;
            if (what.Length > 2 && what[1] == ':' && char.IsDigit(what[0])) { nth = what[0] - '0'; what = what.Substring(2); }
            var all = Resources.FindObjectsOfTypeAll<MonoBehaviour>()
                .Where(b => b is IPointerClickHandler && !(b is LocText) && !(b is KScreen) && b.isActiveAndEnabled && b.gameObject.scene.IsValid())
                .GroupBy(b => b.gameObject).Select(g => g.Key).ToList();
            Func<GameObject, string> label = g => what.StartsWith("#") ? "#" + g.name : string.Join(" ", g.GetComponentsInChildren<TMP_Text>().Select(t => t.text));
            var hits = all.Where(g => string.Equals(label(g), what, StringComparison.OrdinalIgnoreCase)).ToList();
            if (hits.Count == 0) hits = all.Where(g => label(g).IndexOf(what, StringComparison.OrdinalIgnoreCase) >= 0).OrderBy(g => label(g).Length).ToList();
            if (hits.Count < nth) return "NÃO ACHEI";
            var go = hits[nth - 1];
            var rt = (RectTransform)go.transform;
            var canvas = go.GetComponentInParent<Canvas>().rootCanvas;
            var cam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            var pos = RectTransformUtility.WorldToScreenPoint(cam, rt.TransformPoint(rt.rect.center));
            var ev = new PointerEventData(UnityEngine.EventSystems.EventSystem.current) { position = pos, button = PointerEventData.InputButton.Left, clickCount = 1 };
            var res = new List<RaycastResult>();
            UnityEngine.EventSystems.EventSystem.current.RaycastAll(ev, res);
            var top = res.Count > 0 ? res[0].gameObject : null;
            var handler = top == null ? null : ExecuteEvents.GetEventHandler<IPointerClickHandler>(top);
            if (handler != go && !(handler != null && handler.transform.IsChildOf(go.transform)))
                return "COBERTO em " + pos + " por " + (top == null ? "nada" : PathOf(top.transform));
            ev.pointerCurrentRaycast = ev.pointerPressRaycast = res[0];
            ExecuteEvents.Execute(handler, ev, ExecuteEvents.pointerEnterHandler);
            ExecuteEvents.Execute(handler, ev, ExecuteEvents.pointerDownHandler);
            ExecuteEvents.Execute(handler, ev, ExecuteEvents.pointerUpHandler);
            ExecuteEvents.Execute(handler, ev, ExecuteEvents.pointerClickHandler);
            var b = go.GetComponent<KButton>();
            return "cliquei em " + go.name + (b != null && !b.isInteractable ? " (DESATIVADO)" : "");
        }

        /// <summary>type nome=texto  (com \n no fim para enviar)</summary>
        static string Type(string arg)
        {
            int eq = arg.IndexOf('=');
            string name = arg.Substring(0, eq), text = arg.Substring(eq + 1);
            var f = Resources.FindObjectsOfTypeAll<TMP_InputField>().FirstOrDefault(x => x.isActiveAndEnabled && x.name == name);
            if (f == null) return "NÃO ACHEI";
            bool send = text.EndsWith("\\n");
            if (send) text = text.Substring(0, text.Length - 2);
            f.ActivateInputField();
            f.text = text;
            if (send) f.onSubmit.Invoke(f.text);
            return "texto=" + f.text;
        }

        static string Texts()
        {
            var sb = new StringBuilder();
            foreach (var t in Resources.FindObjectsOfTypeAll<TMP_Text>())
                if (t.isActiveAndEnabled && t.gameObject.scene.IsValid() && !string.IsNullOrEmpty(t.text)) sb.Append("\n  [" + t.transform.parent?.name + "/" + t.name + "] " + t.text.Replace("\n", " | "));
            return sb.ToString();
        }

        static string AssetNames()
        {
            var f = Path.Combine(Dir, "assets.txt");
            var l = new List<string>();
            l.AddRange(Resources.FindObjectsOfTypeAll<Sprite>().Select(s => "sprite " + s.name + " " + s.rect.size + " borda " + s.border));
            l.AddRange(Resources.FindObjectsOfTypeAll<TextStyleSetting>().Select(s => "texto " + s.name + " " + (s.sdfFont ? s.sdfFont.name : "-") + " " + s.fontSize + " " + s.textColor + " " + s.style));
            l.AddRange(Resources.FindObjectsOfTypeAll<ColorStyleSetting>().Select(s => "cor " + s.name + " inativa " + s.inactiveColor + " hover " + s.hoverColor + " ativa " + s.activeColor + " desl " + s.disabledColor));
            l.AddRange(Resources.FindObjectsOfTypeAll<TMP_FontAsset>().Select(s => "fonte " + s.name));
            File.WriteAllLines(f, l.Distinct().OrderBy(x => x));
            return f;
        }

        static string Dump(string type)
        {
            var t = AccessTools.TypeByName(type);
            var list = Resources.FindObjectsOfTypeAll(t).Cast<Component>().OrderByDescending(c => c.gameObject.activeInHierarchy).ToList();
            if (list.Count == 0) return "NÃO ACHEI";
            var sb = new StringBuilder();
            DumpNode(list[0].transform, 0, sb);
            var f = Path.Combine(Dir, "dump-" + type + ".txt");
            File.WriteAllText(f, sb.ToString());
            return f;
        }

        static void DumpNode(Transform n, int d, StringBuilder sb)
        {
            sb.Append(new string(' ', d * 2)).Append(n.gameObject.activeSelf ? "" : "(off) ").Append(n.name);
            if (n is RectTransform r) sb.Append(" " + r.rect.size + " anc " + r.anchorMin + r.anchorMax + " piv " + r.pivot);
            foreach (var c in n.GetComponents<Component>())
            {
                if (c == null || c is Transform || c is CanvasRenderer) continue;
                sb.Append(" | ").Append(c.GetType().Name);
                if (c is Image i) sb.Append("{" + (i.sprite ? i.sprite.name : "-") + " " + (Color32)i.color + " " + i.type + (i is KImage k && k.colorStyleSetting ? " " + k.colorStyleSetting.name : "") + "}");
                if (c is TMP_Text x) sb.Append("{" + (x.font ? x.font.name : "-") + " " + x.fontSize + " " + (Color32)x.color + " " + x.alignment + (c is LocText lt && lt.textStyleSetting ? " " + lt.textStyleSetting.name : "") + " '" + x.text + "'}");
                if (c is LayoutElement e) sb.Append("{min " + e.minWidth + "," + e.minHeight + " pref " + e.preferredWidth + "," + e.preferredHeight + " flex " + e.flexibleWidth + "," + e.flexibleHeight + "}");
                if (c is HorizontalOrVerticalLayoutGroup g) sb.Append("{pad " + g.padding + " esp " + g.spacing + "}");
            }
            sb.Append('\n');
            foreach (Transform ch in n) DumpNode(ch, d + 1, sb);
        }
    }

    // Permite testar com a janela do jogo em segundo plano.
    [HarmonyPatch(typeof(KInputManager), nameof(KInputManager.isFocused), MethodType.Getter)]
    static class AlwaysFocused { static bool Prefix(ref bool __result) { __result = true; return false; } }
}
#endif
