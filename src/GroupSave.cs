using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using HarmonyLib;
using Intercolonial.Buildings;
using Intercolonial.Core;

namespace Intercolonial
{
    /// <summary>
    /// Save em grupo: quando alguém salva, todos salvam o mesmo instante da partida, com o mesmo número (ponto).
    /// Assim uma troca nunca fica fechada num save e aberta no outro.
    /// Este PC guarda numa lista qual arquivo tem qual ponto, para oferecer "Continuar" com o save certo.
    /// </summary>
    static class GroupSave
    {
        static string Index => Path.Combine(Util.RootFolder(), "intercolonial_saves.txt");
        public sealed class Entry { public string File, Colony; public int Cycle; public List<ulong> Points;
            /// <summary>É o mesmo instante do save que o anfitrião abriu, e não um anterior.</summary>
            public bool Same; }

        static bool Together(Session s) => s.Connected && s.MatchId != 0 && s.Players.Exists(p => p.Id != Mod.Room.LocalId && p.Place == Place.Colony);

        /// <summary>
        /// Outro jogador salvou: esta colônia salva o mesmo instante. O autosave vai para junto dos outros;
        /// o par de um save manual tem arquivo próprio, para não ser apagado com os autosaves antigos.
        /// Grava direto, sem a animação do jogo, que não aceita dois saves ao mesmo tempo.
        /// </summary>
        public static void Follow(bool auto)
        {
            try
            {
                string active = SaveLoader.GetActiveSaveFilePath(), dir = Path.GetDirectoryName(active), name = Path.GetFileNameWithoutExtension(active);
                int cut = name.IndexOf(" Cycle ", StringComparison.Ordinal);
                if (cut > 0) name = name.Substring(0, cut);
                name = System.Text.RegularExpressions.Regex.Replace(name, @" \((em grupo|with friends)( \d+)?\)$", "");
                string file; target = null;
                if (auto)
                {
                    name = Path.Combine(SaveLoader.GetActiveAutoSavePath(), name + " Cycle " + (GameClock.Instance.GetCycle() + 1));
                    file = name + ".sav";
                    for (int i = 1; File.Exists(file); i++) file = name + " (" + i + ").sav";
                }
                else
                {
                    if (Path.GetFileName(dir) == "auto_save") dir = Path.GetDirectoryName(dir);
                    // Um arquivo que alguém continuou jogando sozinho não tem pontos na lista: esse fica como está.
                    int n = 1; do { target = Path.Combine(dir, name + " (" + L.T("em grupo") + (n > 1 ? " " + n : "") + ").sav"); n++; } while (File.Exists(target) && !OnlyGroup(target));
                    file = Path.Combine(dir, "intercolonial.tmp"); // só toma o lugar do anterior depois de gravado inteiro
                }
                SaveLoader.Instance.Save(file, auto, false);
            }
            catch (Exception e) { Mod.Log("O save em grupo falhou: " + e); }
            finally { target = null; }
        }
        static string target;

        /// <summary>A miniatura vai com o nome final do arquivo.</summary>
        [HarmonyPatch(typeof(Timelapser), nameof(Timelapser.SaveColonyPreview))]
        static class Preview { static void Prefix(ref string saveFileName) { if (target != null) saveFileName = target; } }

        static bool OnlyGroup(string file) => Lines().Select(l => l.Split('\t')).Any(p => p.Length == 4 && p[0] == file && p[3] != "");

        /// <summary>Põe o arquivo recém-gravado no lugar do par anterior.</summary>
        static bool Swap(ref string file)
        {
            if (target == null) return true;
            try
            {
                if (File.Exists(target)) File.Replace(file, target, null); else File.Move(file, target);
                KCrashReporter.MOST_RECENT_SAVEFILE = file = target;
                return true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Mod.Log("O par do save não pôde ser trocado: " + e.Message); return false; }
        }

        [HarmonyPatch(typeof(SaveLoader), nameof(SaveLoader.Save), typeof(string), typeof(bool), typeof(bool))]
        static class Saving
        {
            static void Prefix(bool isAutoSave, out string __state)
            {
                // O jogo só preenche isto quando o arquivo foi gravado até o fim; nas falhas de disco ele não avisa quem chamou.
                __state = KCrashReporter.MOST_RECENT_SAVEFILE; KCrashReporter.MOST_RECENT_SAVEFILE = null;
                if (Mod.Room != null) IntercolonialHub.Instance?.Saves.Begin(Together(Mod.Room.Session), isAutoSave);
            }

            // Finalizer roda também quando o save lança um erro.
            static void Finalizer(bool isAutoSave, string filename, string __result, string __state)
            {
                bool ok = KCrashReporter.MOST_RECENT_SAVEFILE == filename && __result == filename && Swap(ref filename);
                if (!ok) KCrashReporter.MOST_RECENT_SAVEFILE = __state;
                var hub = IntercolonialHub.Instance;
                if (hub == null || Mod.Room == null) return;
                var points = hub.Saves.End(ok);
                Write(filename, points); // sem pontos, o arquivo sai da lista: pode ter ficado pela metade
                if (ok) { hub.SinceSave = 0; hub.Saved(isAutoSave); }
            }
        }

        /// <summary>Salvar e fechar o jogo: espera um instante até os outros receberem o aviso do save.</summary>
        [HarmonyPatch(typeof(App), nameof(App.QuitCode))]
        static class Quitting
        {
            static void Prefix()
            {
                try
                {
                    var room = Mod.Room; if (room == null) return;
                    double start = UnityEngine.Time.realtimeSinceStartupAsDouble, now = start;
                    while (!room.Session.SaveHeard && now - start < 2.5) { room.Tick(now); System.Threading.Thread.Sleep(10); now = UnityEngine.Time.realtimeSinceStartupAsDouble; }
                    Mod.Log("Saindo. Aviso do save " + (room.Session.SaveHeard ? "entregue" : "não confirmado") + " em " + (now - start).ToString("0.00") + " s.");
                }
                catch (Exception e) { Mod.Log("ERRO ao sair: " + e); }
            }
        }

        /// <summary>Com o relógio comum, só o anfitrião faz o autosave, e ele vale para todos.</summary>
        [HarmonyPatch(typeof(GameClock), "DoAutoSave")]
        static class OneAutoSave
        {
            static bool Prefix()
            {
                var s = Mod.Room?.Session; var hub = IntercolonialHub.Instance;
                return s == null || hub == null || s.State != SessionState.Joined || !s.ClockShared
                    || !s.Players.Exists(p => p.Id == s.HostId && p.Place == Place.Colony)
                    || hub.SinceSave > 600f * Math.Max(1, SaveGame.Instance.AutoSaveCycleInterval) * 1.3f; // o anfitrião não está salvando: não fica sem save
            }
        }

        static void Write(string file, List<ulong> points)
        {
            try
            {
                var lines = Lines().Where(l => l.Split('\t')[0] != file).ToList();
                if (points != null) lines.Add(string.Join("\t", file, Ui(SaveGame.Instance.BaseName), GameClock.Instance.GetCycle() + 1, string.Join(",", points)));
                File.WriteAllLines(Index, lines.Skip(Math.Max(0, lines.Count - 300)));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Mod.Log("Lista de saves não gravada: " + e.Message); }
        }

        static string Ui(string s) => s.Replace('\t', ' ').Replace('\n', ' ');

        static IEnumerable<string> Lines()
        {
            try { return File.Exists(Index) ? File.ReadAllLines(Index) : new string[0]; }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return new string[0]; }
        }

        static ulong[] asked; static Entry answer;

        /// <summary>O save deste PC que combina com o do anfitrião.</summary>
        public static Entry Matching(ulong[] host)
        {
            if (host.Length == 0) return null;
            if (asked != null && asked.SequenceEqual(host)) return answer;
            asked = host; answer = null;
            var all = new List<Entry>();
            foreach (var line in Lines())
            {
                var p = line.Split('\t');
                if (p.Length != 4 || p[3] == "" || !File.Exists(p[0])) continue;
                int.TryParse(p[2], out int cycle);
                all.Add(new Entry { File = p[0], Colony = p[1], Cycle = cycle, Points = p[3].Split(',').Select(x => ulong.TryParse(x, NumberStyles.None, CultureInfo.InvariantCulture, out ulong v) ? v : 0).ToList() });
            }
            int best = SavePoints.Best(host, all.ConvertAll(e => e.Points), out bool same);
            if (best >= 0) { answer = all[best]; answer.Same = same; }
            return answer;
        }

        /// <summary>O menu mudou de lugar: relê a lista na próxima vez.</summary>
        public static void Forget() => asked = null;
    }
}
