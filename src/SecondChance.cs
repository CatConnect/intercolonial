using System;
using System.Linq;
using HarmonyLib;
using Intercolonial.Buildings;
using Intercolonial.Core;
using Intercolonial.UI;
using UnityEngine;

namespace Intercolonial
{
    /// <summary>
    /// Segunda chance: quem perdeu a colônia, ou quer deixá-la, funda outra na mesma partida.
    /// A sala não fecha, o mundo combinado continua o mesmo, e os amigos podem mandar um dote.
    /// </summary>
    static class SecondChance
    {
        const string Key = "Intercolonial_Again";
        static bool going;

        /// <summary>Uma colônia nova está a caminho: quem a funda não troca a partida nem o mundo dos outros.</summary>
        public static bool Pending { get; private set; }
        public static bool Possible { get { var s = Mod.Room?.Session; return s != null && s.Connected && s.MatchId != 0 && Game.Instance != null; } }

        public static void Go()
        {
            Pending = going = true; Mod.Log("Recomeço: voltando ao menu, com a sala aberta."); RoomScreen.Close(); PauseScreen.TriggerQuitGame();
        }

        /// <summary>Pergunta antes: a colônia de agora fica salva e parada.</summary>
        public static void Ask() => Util.KInstantiateUI<ConfirmDialogScreen>(ScreenPrefabs.Instance.ConfirmDialogScreen.gameObject, Global.Instance.globalCanvas, true).PopupConfirmDialog(
            L.T("Fundar outra colônia nesta partida?\n\nEsta fica salva como está, e os amigos continuam jogando. A nova começa do zero, no mesmo tipo de asteroide, já sabendo o Comércio Básico. Assim que a Central ligar, os amigos podem mandar um dote."),
            () => { if (Components.LiveMinionIdentities.Count > 0) Save(); Go(); }, () => { }, null, null, null, L.T("Fundar"), L.T("Ficar aqui"));

        static void Save()
        {
            string file = SaveLoader.GetActiveSaveFilePath();
            if (!string.IsNullOrEmpty(file)) SaveLoader.Instance.Save(file); else SaveLoader.Instance.InitialSave();
        }

        public static void Tick(bool inMenu, bool started)
        {
            if (!Pending) return; var s = Mod.Room.Session;
            if (!s.Connected || s.MatchId == 0) { Pending = going = false; return; }
            if (going && inMenu) { going = false; Match.NewColony(); return; }
            if (!going && inMenu) { Pending = false; return; } // desistiu no caminho
            if (going || !started) return;
            Pending = false; var all = Marks; all.Add(Id); KPlayerPrefs.SetString(Key, string.Join(",", all.Skip(Math.Max(0, all.Count - 30)))); KPlayerPrefs.Save();
            var tech = Db.Get().Techs.Get(TradeTech.Trade); if (!tech.IsComplete()) { Research.Instance.GetOrAdd(tech).Purchased(); Game.Instance.Trigger((int)GameHashes.ResearchComplete, tech); }
            IntercolonialHub.Instance?.Tune(); Mod.Log("Recomeço: colônia nova fundada na mesma partida.");
        }

        static string Id => SaveLoader.Instance.GameInfo.colonyGuid.ToString("N");
        static System.Collections.Generic.List<string> Marks => KPlayerPrefs.GetString(Key, "").Split(',').Where(x => x != "").ToList();
        /// <summary>Esta colônia nasceu de um recomeço?</summary>
        public static bool Here => Marks.Contains(Id);

        /// <summary>A tela de colônia perdida ganha uma terceira saída.</summary>
        [HarmonyPatch(typeof(GameOverScreen), "OnSpawn")]
        static class Lost
        {
            static void Postfix(GameOverScreen __instance)
            {
                if (!Possible || __instance.QuitButton == null) return;
                var b = Util.KInstantiateUI(__instance.QuitButton.gameObject, __instance.QuitButton.transform.parent.gameObject, true); b.name = "SecondChanceButton"; b.transform.SetSiblingIndex(__instance.QuitButton.transform.GetSiblingIndex());
                foreach (var t in b.GetComponentsInChildren<LocText>()) { t.key = ""; t.text = L.T("RECOMEÇAR"); }
                var k = b.GetComponent<KButton>(); k.ClearOnClick(); k.onClick += Ask;
            }
        }
    }
}
