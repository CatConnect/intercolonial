using System;
using System.Linq;
using HarmonyLib;
using Intercolonial.Core;
using Intercolonial.UI;
using Klei.CustomSettings;
using ProcGen;

namespace Intercolonial
{
    /// <summary>
    /// Só o anfitrião escolhe asteroide e regras. Os outros recebem o mesmo mundo e vão direto gerar o deles
    /// e escolher os próprios duplicantes. O texto é a coordenada do próprio jogo, mais o que ela não guarda.
    /// </summary>
    static class SharedWorld
    {
        static readonly SettingConfig[] extra = { CustomGameSettingConfigs.SandboxMode, CustomGameSettingConfigs.FastWorkersMode };

        /// <summary>Aviso para mostrar assim que o mundo abrir. Durante o carregamento ele se perderia.</summary>
        public static string Later = "";

        public static void Tell()
        {
            if (Later == "" || Game.Instance == null) return;
            string text = Later; Later = ""; Mod.Log("Aviso: " + text.Replace('\n', ' ')); Show(text);
        }

        public static void Show(string text) => Util.KInstantiateUI<ConfirmDialogScreen>(ScreenPrefabs.Instance.ConfirmDialogScreen.gameObject, Global.Instance.globalCanvas, true).PopupConfirmDialog(text, () => { }, null);

        const string SiblingsKey = "Intercolonial_Siblings";
        /// <summary>Preferência de quem cria a sala: 0, todos no mesmo mapa; 1, cada um no próprio; 2, cada um escolhe o asteroide.</summary>
        public static int Maps { get => KPlayerPrefs.GetInt(SiblingsKey, 1); set { KPlayerPrefs.SetInt(SiblingsKey, value); KPlayerPrefs.Save(); } }
        static int attempt;

        /// <summary>O mundo escolhido neste PC. Vazio se não der para descrever.</summary>
        public static string Capture()
        {
            try
            {
                var g = CustomGameSettings.Instance;
                return g.GetSettingsCoordinate() + "|" + string.Concat(extra.Select(c => g.GetCurrentQualitySetting(c).id == "Enabled" ? "1" : "0")) + Maps;
            }
            catch (Exception) { return ""; } // ainda carregando
        }

        /// <summary>O anfitrião confirmou o asteroide: os amigos podem começar.</summary>
        public static void Chosen()
        {
            var s = Mod.Room?.Session;
            if (s == null || s.State != SessionState.Hosting || SecondChance.Pending) return;
            string world = Capture();
            // Voltou e escolheu outro mapa: é uma partida nova, e quem está no menu vai junto.
            if (s.MatchId == 0 || WorldWatch.Map(world) != WorldWatch.Map(s.World)) s.StartMatch(Match.NewId(), true, world); else s.SetWorld(world);
        }

        /// <summary>"Novo jogo" de quem está na sala de outro.</summary>
        /// <returns>Verdadeiro se o jogo deve abrir a escolha normal.</returns>
        public static bool NewGame()
        {
            var s = Mod.Room?.Session;
            if (s == null || s.State != SessionState.Joined && !SecondChance.Pending) return true;
            if (s.MatchId == 0) { RoomScreen.Open(); return false; }
            if (WorldWatch.Free(s.World)) return true; // cada um escolhe o próprio asteroide
            string no = L.T("Não foi possível usar o mundo do anfitrião.");
            try
            {
                no = Apply(s.World);
                if (no == null && Generate()) return false;
            }
            catch (Exception e) { Mod.Log("Mundo do anfitrião: " + e); }
            Show(L.T("{0}\n\nEscolha um asteroide para a sua colônia. A partida funciona do mesmo jeito.", (no ?? L.T("Não foi possível usar o mundo do anfitrião."))));
            return true;
        }

        /// <returns>Nulo se deu certo, ou o motivo.</returns>
        static string Apply(string world)
        {
            var parts = world.Split('|');
            var c = CustomGameSettings.ParseSettingCoordinate(parts[0]); // tudo, asteroide, semente, regras, histórias, misturas
            if (parts.Length != 2 || c.Length != 6 || !int.TryParse(c[2], out int seed)) return L.T("O anfitrião não informou o mundo dele.");
            var g = CustomGameSettings.Instance;
            ProcGenGame.WorldGen.WaitForPendingLoadSettings();
            g.LoadClusters();
            var cluster = SettingsCache.GetClusterNames().Select(n => SettingsCache.clusterLayouts.GetClusterData(n)).FirstOrDefault(l => l.coordinatePrefix == c[1]);
            if (cluster == null || cluster.requiredDlcIds != null && !cluster.requiredDlcIds.All(d => string.IsNullOrEmpty(d) || DlcManager.IsContentSubscribed(d)))
                return L.T("O asteroide do anfitrião é de um pacote de conteúdo que você não tem.");

            g.SetSurvivalDefaults(); g.DisableAllStories(); g.DisableAllMixing();
            g.SetQualitySetting(CustomGameSettingConfigs.ClusterLayout, cluster.filePath);
            g.SetQualitySetting(CustomGameSettingConfigs.WorldgenSeed, WorldWatch.Siblings(world) ? WorldWatch.Seed(seed, Mod.Room.LocalId, attempt++ + (SecondChance.Pending ? (int)(System.DateTime.UtcNow.Ticks / 10000000 % 1000000000) : 0)).ToString() : c[2]);
            g.ParseAndApplySettingsCode(c[3]); g.ParseAndApplyStoryTraitSettingsCode(c[4]); g.ParseAndApplyMixingSettingsCode(c[5]);
            for (int i = 0; i < extra.Length && i < parts[1].Length; i++) g.SetQualitySetting(extra[i], parts[1][i] == '1' ? "Enabled" : "Disabled");
            // Pacotes que só o anfitrião tem ficam de fora: o asteroide é o mesmo, sem esses extras.
            foreach (var m in g.MixingSettings.Values) if (m is DlcMixingSettingConfig && !DlcManager.IsContentSubscribed(m.id)) g.SetMixingSetting(m, "Disabled");
            g.RemoveInvalidMixingSettings();
            // Salvar na nuvem é preferência de cada um.
            if (SaveLoader.GetCloudSavesAvailable()) g.SetQualitySetting(CustomGameSettingConfigs.SaveToCloud, SaveLoader.GetCloudSavesDefaultPref());
            string here = CustomGameSettings.ParseSettingCoordinate(g.GetSettingsCoordinate())[5];
            Later = here == c[5] ? "" : L.T("O anfitrião tem pacotes de conteúdo ligados que você não tem. O asteroide é o mesmo, mas sem os extras desses pacotes.");
            Mod.Log("Mundo do anfitrião: " + world + " | aqui: " + Capture());
            return null;
        }

        /// <summary>Pula as escolhas e abre a última tela do fluxo do jogo, a que gera o mundo.</summary>
        static bool Generate()
        {
            var flow = MainMenu.Instance.GetComponent<NewGameFlow>();
            int last = flow.newGameFlowScreens.FindIndex(x => x is WorldGenScreen);
            if (last < 0) return false;
            Match.Remember(flow);
            Traverse.Create(flow).Field("currentScreenIndex").SetValue(last - 1);
            AccessTools.Method(typeof(NewGameFlow), "Next").Invoke(flow, null);
            return true;
        }
    }

    [HarmonyPatch(typeof(MainMenu), "NewGame")]
    static class GuestNewGame { static bool Prefix() => SharedWorld.NewGame(); }

    [HarmonyPatch(typeof(WorldGenScreen), "OnSpawn")]
    static class WorldChosen
    {
        static void Prefix() { try { SharedWorld.Chosen(); } catch (Exception e) { Mod.Log("Mundo não enviado: " + e); } }
    }

    /// <summary>Jogo mais antigo que o do mod: não muda nada na partida, e diz o motivo no menu em vez de quebrar.</summary>
    static class OldGame
    {
        static bool said;
        public static void Warn(Harmony harmony) => harmony.Patch(AccessTools.Method(typeof(MainMenu), "OnSpawn"), postfix: new HarmonyMethod(typeof(OldGame), nameof(Say)));
        static void Say()
        {
            if (said) return; said = true;
            SharedWorld.Show(L.T("O Intercolonial está desligado: este jogo está desatualizado.\n\nVersão deste jogo: {0}\nO mod precisa da: {1} ou mais nova\n\nAtualize o Oxygen Not Included na Steam. Todos na sala precisam da mesma versão.", Mod.Build, Mod.MinBuild));
#if DEV
            MainMenu.Instance.StartCoroutine(Shoot());
        }
        static System.Collections.IEnumerator Shoot()
        {
            yield return new UnityEngine.WaitForSecondsRealtime(3);
            UnityEngine.ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "intercolonial-dev", "antigo.png"));
            yield return new UnityEngine.WaitForSecondsRealtime(1); UnityEngine.Application.Quit();
#endif
        }
    }
}
