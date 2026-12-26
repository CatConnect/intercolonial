using System;
using System.Linq;
using HarmonyLib;
using Intercolonial.Net;
using Intercolonial.UI;
using KMod;
using UnityEngine;

namespace Intercolonial
{
    public sealed class Mod : UserMod2
    {
        public const string Version = "1.5.0";
        public const uint MinBuild = 744825;
        /// <summary>Lida do jogo aberto. Usar a constante direto gravaria aqui dentro a versão do PC que compilou o mod.</summary>
        public static readonly uint Build = System.Convert.ToUInt32(typeof(KleiVersion).GetField("ChangeList").GetRawConstantValue());
        public static NetRoom Room { get; private set; }

        public static void Log(string s) { Core.Journal.Add(s); global::Debug.Log("[Intercolonial] " + s); }

        /// <summary>Erros do jogo que passam pelo mod também entram no diagnóstico.</summary>
        static void Overheard(string text, string stack, LogType type)
        {
            if (type != LogType.Exception && type != LogType.Error || !(text + stack).Contains("Intercolonial") || text.StartsWith("[Intercolonial]")) return;
            Core.Journal.Add("ERRO DO JOGO: " + text + "\n" + stack);
        }

        /// <summary>O que ajuda a achar um problema, sem nome, IP nem pasta de ninguém.</summary>
        public static string Diagnosis()
        {
            var s = Room.Session; var hub = Buildings.IntercolonialHub.Instance; var b = new System.Text.StringBuilder("Diagnóstico do Intercolonial " + Version + ", jogo " + Build + "\n");
            b.Append("Sala: " + s.State + (Room.IsLan ? ", por IP" : ", pela Steam") + ", partida " + (s.MatchId == 0 ? "não começou" : "#" + s.MatchId % 1000) + (Room.Status == "" ? "" : ", aviso: " + Room.Status) + "\n");
            foreach (var p in s.Players) b.Append("- " + p.Name + (p.Id == s.HostId ? ", anfitrião" : "") + (p.Id == Room.LocalId ? ", este PC" : "") + ": " + p.Place + ", central " + (p.Online ? "ligada" : "desligada") + ", " + p.LatencyMs + " ms, último sinal há " + (s.Now - p.LastSeen).ToString("0") + " s\n");
            if (Game.Instance != null && GameClock.Instance != null) b.Append("Relógio: ciclo " + GameUtil.GetCurrentCycle() + ", grupo " + s.GroupTime.ToString("0") + " s, espera " + s.Waiting + "\n");
            if (hub != null)
            {
                b.Append("Central: " + (hub.Problem ?? "funcionando") + ", procura " + hub.Progress.ToString("P0") + ", docas " + Buildings.CargoDock.All.Count + ", saves em grupo " + hub.Points.Count + (hub.LedgerBroken ? ", registro ilegível" : "") + "\n");
                b.Append("Trocas: " + string.Join(", ", hub.Trading.Deals.GroupBy(d => d.State).Select(g => g.Key + " " + g.Count())) + "\n");
                foreach (var p in s.Players) { var t = hub.Trading.With(p.Id); if (t != null && t.Mismatch) b.Append("Registros não combinam com " + p.Name + ": faltam " + t.Missing.Count + " aqui, contadas " + t.Owed.Count + ", ele atrás " + t.Behind + "\n"); }
            }
            return Core.Journal.Report(b.ToString().TrimEnd(), s.Players.SelectMany(p => new[] { p.Name, p.Colony }).Concat(hub == null ? new string[0] : hub.Trading.Deals.Select(d => d.With)).Concat(new[] { s.Name, SaveGame.Instance == null ? "" : SaveGame.Instance.BaseName, Environment.UserName }));
        }


        public override void OnLoad(Harmony harmony)
        {
            Core.L.Portuguese = () => { var l = Localization.GetLocale(); return l != null && l.Code != null && l.Code.StartsWith("pt", StringComparison.OrdinalIgnoreCase); };
#if DEV
            if (System.IO.File.Exists(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "intercolonial-dev", "ingles"))) Core.L.Portuguese = () => false;
#endif
            bool old = Build < MinBuild;
#if DEV
            old |= System.IO.File.Exists(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "intercolonial-dev", "jogo-antigo"));
#endif
            if (old) { Log("Jogo desatualizado: " + Build + ". Mod desligado."); OldGame.Warn(harmony); return; }
            base.OnLoad(harmony); Application.logMessageReceived += Overheard;
            Log("Versão " + Version + " carregada na build " + Build + ".");
        }

        /// <summary>Chamado pelo menu principal, quando a Steam já está pronta.</summary>
        public static void Start()
        {
            if (Room != null) return;
            bool steam = SteamManager.Initialized;
#if DEV
            if (System.IO.File.Exists(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "intercolonial-dev", "sem-steam"))) { Log("TESTE: sem Steam."); steam = false; }
#endif
            try
            {
                // Pacotes de conteúdo e cosméticos podem ser diferentes: cada um tem a própria colônia. Spaced Out! muda o jogo todo.
                Room = new NetRoom(Version + "|" + Build + "|" + (DlcManager.IsExpansion1Active() ? 1 : 0), steam);
                var go = new GameObject("Intercolonial");
                UnityEngine.Object.DontDestroyOnLoad(go);
                go.AddComponent<Pump>();
                Room.Opened += RoomScreen.Open;
                Room.JoinFromCommandLine();
#if DEV
                Dev.DevTools.Create();
#endif
                Log("Rede pronta" + (steam ? "." : ", sem a Steam."));
            }
            catch (Exception e) { Log("Falha ao iniciar a rede: " + e); }
        }
    }

    /// <summary>Mantém a rede andando em qualquer tela, inclusive durante o carregamento.</summary>
    sealed class Pump : MonoBehaviour
    {
        static readonly System.Collections.Generic.HashSet<string> seen = new System.Collections.Generic.HashSet<string>();

        /// <summary>Um erro na rede não pode derrubar a colônia de ninguém: vai para o registro, uma vez cada.</summary>
        static void Try(System.Action step)
        {
            try { step(); }
            catch (Exception e) { if (seen.Add(e.ToString())) Mod.Log("ERRO: " + e); }
        }

        void Update()
        {
            Try(() => Mod.Room.Tick(Time.realtimeSinceStartupAsDouble));
            Try(() => Match.Tick(Mod.Room.Session));
            Try(RoomScreen.OpenIfWaiting);
        }

        void OnApplicationQuit() => Try(() => Mod.Room.Quit());
    }
}
