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
        public const string Version = "0.5.1";
        public const uint MinBuild = 744825;
        /// <summary>Lida do jogo aberto. Usar a constante direto gravaria aqui dentro a versão do PC que compilou o mod.</summary>
        public static readonly uint Build = System.Convert.ToUInt32(typeof(KleiVersion).GetField("ChangeList").GetRawConstantValue());
        public static NetRoom Room { get; private set; }

        public static void Log(string s) => global::Debug.Log("[Intercolonial] " + s);

        public override void OnLoad(Harmony harmony)
        {
            bool old = Build < MinBuild;
#if DEV
            old |= System.IO.File.Exists(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "intercolonial-dev", "jogo-antigo"));
#endif
            if (old) { Log("Jogo desatualizado: " + Build + ". Mod desligado."); OldGame.Warn(harmony); return; }
            base.OnLoad(harmony);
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
                Room = new NetRoom("mod " + Version + ", jogo " + Build + (DlcManager.IsExpansion1Active() ? ", com Spaced Out!" : ", sem Spaced Out!"), steam);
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
