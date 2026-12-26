using Intercolonial.Core;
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
            Add(IntercolonialHubConfig.ID, L.T("Central Intercolonial"), L.T("Alguém lá fora também está cavando no escuro. Talvez queira conversar."),
                L.T("Procura outras colônias e permite falar com elas. Precisa de energia para funcionar."));
            Add(CargoDockConfig.ID, L.T("Doca de Carga"), L.T("Tudo o que entra aqui já tem um destino em mente."),
                L.T("Guarda o que a colônia separou para trocar. Os duplicantes enchem a doca, mas não tiram nada dela, nem comida. Marque só o que pode sair; desmarcar devolve o item ao chão. As outras colônias veem o que está nela, e as cargas chegam ao lado."));
            Add(LiquidDockConfig.ID, L.T("Doca de Líquidos"), L.T("Dois tanques e uma regra: ninguém bebe da encomenda."),
                L.T("O cano de entrada enche o tanque do que pode ser trocado. O que chega de outras colônias sai pelo cano de saída. Só quem tem uma destas recebe líquidos."));
            Add(GasDockConfig.ID, L.T("Doca de Gases"), L.T("Garantimos a entrega. O cheiro é por conta do remetente."),
                L.T("O cano de entrada enche o tanque do que pode ser trocado. O que chega de outras colônias sai pelo cano de saída. Só quem tem uma destas recebe gases."));
            Add(CabinConfig.ID, L.T("Cabine de Viagem"), L.T("Parente do Portal de Impressão. Só que aqui a gente sabe de onde as pessoas vêm."),
                L.T("Um duplicante entra aqui para se mudar para outra colônia, para sempre, se ela aceitar. Quem vem de fora sai por ela. As duas colônias precisam de uma."));
            Dock.Texts(); ModUtil.AddBuildingToPlanScreen("Base", CabinConfig.ID, "storage", GasDockConfig.ID);
            ModUtil.AddBuildingToPlanScreen("Base", CargoDockConfig.ID, "storage", StorageLockerSmartConfig.ID);
            ModUtil.AddBuildingToPlanScreen("Base", LiquidDockConfig.ID, "storage", CargoDockConfig.ID);
            ModUtil.AddBuildingToPlanScreen("Base", GasDockConfig.ID, "storage", LiquidDockConfig.ID);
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
            t.text = L.T("MULTIJOGADOR");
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
            l.Insert(at < 0 ? 1 : at, new KButtonMenu.ButtonInfo(L.T("Multijogador"), GameVersion.NoKey, RoomScreen.Open));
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
            var c = CabinSideScreen.Create(__instance.GetTabOfType(tab).bodyInstance);
            ___sideScreens.Add(new DetailsScreen.SideScreenRef { name = "IntercolonialCabin", screenPrefab = c, screenInstance = c, tab = tab });
        }
    }

    [HarmonyPatch(typeof(NewGameFlow), nameof(NewGameFlow.BeginFlow))]
    static class ChoosingColony
    {
        static void Prefix(NewGameFlow __instance) => Match.Remember(__instance);
    }
}
