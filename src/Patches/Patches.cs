using System.Collections.Generic;
using HarmonyLib;
using Intercolonial.Buildings;
using Intercolonial.UI;
using UnityEngine;

namespace Intercolonial.Patches
{
    [HarmonyPatch(typeof(GeneratedBuildings), nameof(GeneratedBuildings.LoadGeneratedBuildings))]
    static class BuildingStrings
    {
        static void Prefix()
        {
            Add(IntercolonialHubConfig.ID, "Central Intercolonial", "Alguém lá fora também está cavando no escuro. Talvez queira conversar.",
                "Procura outras colônias e permite falar com elas. Precisa de energia para funcionar.");
            Add(CargoDockConfig.ID, "Doca de Carga", "Tudo o que entra aqui já tem um destino em mente.",
                "Guarda o que a colônia separou para trocar. Os duplicantes enchem a doca, mas não tiram nada dela, nem comida. Marque só o que pode sair; desmarcar devolve o item ao chão. As outras colônias veem o que está nela, e as cargas chegam ao lado.");
            ModUtil.AddBuildingToPlanScreen("Base", CargoDockConfig.ID, "storage", StorageLockerSmartConfig.ID);
        }

        static void Add(string id, string name, string desc, string effect)
        {
            string k = "STRINGS.BUILDINGS.PREFABS." + id.ToUpperInvariant() + ".";
            Strings.Add(k + "NAME", STRINGS.UI.FormatAsLink(name, id));
            Strings.Add(k + "DESC", desc);
            Strings.Add(k + "EFFECT", effect);
        }
    }

    /// <summary>Fim da escolha dos duplicantes: a base inicial já existe.</summary>
    [HarmonyPatch(typeof(NewBaseScreen), "Final")]
    static class NewColony
    {
        static void Postfix()
        {
            try { IntercolonialHub.PlaceNextTo(GameUtil.GetTelepad(ClusterManager.Instance.GetStartWorld().id)); }
            catch (System.Exception e) { Mod.Log("Falha ao criar a central: " + e); }
        }
    }

    [HarmonyPatch(typeof(MainMenu), "OnPrefabInit")]
    static class MenuButton
    {
        static void Postfix(KButton ___buttonPrefab, GameObject ___buttonParent, ColorStyleSetting ___normalButtonStyle, KButton ___Button_NewGame)
        {
            Mod.Start();
            if (Mod.Room == null) return;
            var b = Util.KInstantiateUI<KButton>(___buttonPrefab.gameObject, ___buttonParent, true);
            b.onClick += () => RoomScreen.Open();
            var img = b.GetComponent<KImage>();
            img.colorStyleSetting = ___normalButtonStyle;
            img.ApplyColorStyleSetting();
            var t = b.GetComponentInChildren<LocText>();
            t.text = "MULTIJOGADOR";
            t.fontSize = 22;
            b.transform.SetSiblingIndex(___Button_NewGame.transform.GetSiblingIndex() + 2);
        }
    }

    /// <summary>"Multijogador" no menu de pausa, logo antes de Opções.</summary>
    [HarmonyPatch(typeof(PauseScreen), "ConfigureButtonInfos")]
    static class PauseButton
    {
        static void Postfix(ref IList<KButtonMenu.ButtonInfo> ___buttons)
        {
            if (Mod.Room == null) return;
            var l = new List<KButtonMenu.ButtonInfo>(___buttons);
            int at = l.FindIndex(b => b.text == (string)STRINGS.UI.FRONTEND.PAUSE_SCREEN.OPTIONS);
            l.Insert(at < 0 ? 1 : at, new KButtonMenu.ButtonInfo("Multijogador", GameVersion.NoKey, RoomScreen.Open));
            ___buttons = l;
        }
    }

    [HarmonyPatch(typeof(DetailsScreen), "OnPrefabInit")]
    static class HubPanel
    {
        static void Postfix(DetailsScreen __instance, List<DetailsScreen.SideScreenRef> ___sideScreens)
        {
            var tab = DetailsScreen.SidescreenTabTypes.Config;
            var s = HubSideScreen.Create(__instance.GetTabOfType(tab).bodyInstance);
            ___sideScreens.Add(new DetailsScreen.SideScreenRef { name = "IntercolonialHub", screenPrefab = s, screenInstance = s, tab = tab });
        }
    }

    [HarmonyPatch(typeof(NewGameFlow), nameof(NewGameFlow.BeginFlow))]
    static class ChoosingColony
    {
        static void Prefix(NewGameFlow __instance) => Match.Remember(__instance);
    }
}
