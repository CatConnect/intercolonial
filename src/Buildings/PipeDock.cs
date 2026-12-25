using System.Collections.Generic;
using System.Linq;
using Intercolonial.Core;
using KSerialization;
using TUNING;
using UnityEngine;

namespace Intercolonial.Buildings
{
    /// <summary>O que as três docas têm em comum: receber as cargas ou não, e os sinais de automação.</summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public abstract class Dock : KMonoBehaviour, ICheckboxControl
    {
        public static readonly HashedString FullPort = "IntercolonialDockFull", ArrivedPort = "IntercolonialDockArrived";
        const string Title = "STRINGS.UI.UISIDESCREENS.INTERCOLONIALDOCK.TITLE";

        /// <summary>O que será enviado.</summary>
        [MyCmpReq] public Storage storage;
        [MyCmpGet] LogicPorts ports;
        [MyCmpGet] StorageLocker locker;
        [Serialize] bool chosen;
        float lit;

        /// <summary>As docas desse tipo que recebem: as marcadas ou, sem nenhuma marcada, todas.</summary>
        public static List<T> Receiving<T>(List<T> all) where T : Dock => all.Any(d => d.chosen) ? all.Where(d => d.chosen).ToList() : all;

        public static List<LogicPorts.Port> Ports(CellOffset full, CellOffset arrived) => new List<LogicPorts.Port>
        {
            LogicPorts.Port.OutputPort(FullPort, full, L.T("Doca cheia"), L.T("Envia um <b>Sinal Verde</b> quando não cabe mais nada para enviar"), L.T("Se não, envia um <b>Sinal Vermelho</b>")),
            LogicPorts.Port.OutputPort(ArrivedPort, arrived, L.T("Carga recebida"), L.T("Envia um <b>Sinal Verde</b> por dez segundos quando uma carga chega nesta doca"), L.T("Se não, envia um <b>Sinal Vermelho</b>"))
        };

        public static void Texts()
        {
            Strings.Add(Title, L.T("Recebimento"));
        }

        protected override void OnPrefabInit() { base.OnPrefabInit(); Subscribe((int)GameHashes.CopySettings, o => { var d = (o as GameObject)?.GetComponent<Dock>(); if (d != null) chosen = d.chosen; }); }

        /// <summary>Uma carga acabou de chegar aqui.</summary>
        public virtual void Arrived() => lit = 10;

        protected void Signals(float dt)
        {
            if (lit > 0) lit -= dt;
            if (ports == null) return;
            float most = locker == null ? storage.capacityKg : locker.UserMaxCapacity; // o limite que o jogador escolheu
            ports.SendSignal(FullPort, storage.MassStored() >= most - storage.storageFullMargin - 0.01f ? 1 : 0);
            ports.SendSignal(ArrivedPort, lit > 0 ? 1 : 0);
        }

        public string CheckboxTitleKey => Title;
        public string CheckboxLabel => L.T("Receber cargas aqui");
        public string CheckboxTooltip => L.T("As cargas que chegam vêm só para as docas marcadas.\n\nSem nenhuma marcada, qualquer doca deste tipo recebe.");
        public bool GetCheckboxValue() => chosen;
        public void SetCheckboxValue(bool value) => chosen = value;
    }

    /// <summary>
    /// Doca de Líquidos ou de Gases. Tem dois tanques: o cano de entrada enche o que vai ser enviado,
    /// e o que chega sai pelo cano de saída.
    /// </summary>
    public sealed class PipeDock : Dock, ISim1000ms
    {
        static readonly List<PipeDock> all = new List<PipeDock>();
        public static List<PipeDock> All(int kind) { all.RemoveAll(d => d == null); return all.Where(d => d.Kind == kind).ToList(); }

        /// <summary>1: líquidos. 2: gases.</summary>
        public int Kind;
        public Storage inbox;
        [MyCmpReq] KSelectable selectable;
        [MyCmpReq] KBatchedAnimController anim;

        protected override void OnSpawn() { base.OnSpawn(); all.Add(this); anim.TintColour = Kind == 1 ? PipeDockConfig.Liquid : PipeDockConfig.Gas; }
        protected override void OnCleanUp() { all.Remove(this); base.OnCleanUp(); }

        public void Sim1000ms(float dt)
        {
            Signals(dt);
            Status.Set(selectable, Status.Inbox, inbox.MassStored() > 0.001f, this);
            Status.Set(selectable, Status.Full, IntercolonialHub.Instance?.Trading?.Deals.Any(d => d.Rest != null && d.Rest.Any(g => DockStock.Instance.Sort(g.Tag) == Kind)) == true, this);
        }
    }

    public abstract class PipeDockConfig : IBuildingConfig
    {
        public static readonly Color32 Liquid = new Color32(150, 210, 255, 255), Gas = new Color32(190, 235, 190, 255);
        protected abstract int Kind { get; }

        protected BuildingDef Def(string id, int width, string art, ConduitType pipe, HashedString view, HashSet<Tag> overlay)
        {
            var d = BuildingTemplates.CreateBuildingDef(id, width, 3, art, 100, 60f,
                BUILDINGS.CONSTRUCTION_MASS_KG.TIER4, MATERIALS.ALL_METALS, 800f, BuildLocationRule.OnFloor,
                BUILDINGS.DECOR.PENALTY.TIER1, NOISE_POLLUTION.NOISY.TIER0);
            d.InputConduitType = d.OutputConduitType = pipe;
            d.UtilityInputOffset = new CellOffset(1, 2); d.UtilityOutputOffset = new CellOffset(0, 0);
            d.Floodable = false;
            d.ViewMode = view;
            d.AudioCategory = "HollowMetal";
            d.LogicOutputPorts = Dock.Ports(new CellOffset(1, 0), new CellOffset(0, 1));
            GeneratedBuildings.RegisterWithOverlay(overlay, id);
            d.AddSearchTerms(STRINGS.SEARCH_TERMS.STORAGE);
            d.AddSearchTerms(L.T("comércio, troca, doca, transporte, intercolonial, cano"));
            return d;
        }

        public override void ConfigureBuildingTemplate(GameObject go, Tag prefab_tag)
        {
            float room = Kind == 1 ? 5000 : 1000; var pipe = Kind == 1 ? ConduitType.Liquid : ConduitType.Gas;
            var filters = Kind == 1 ? STORAGEFILTERS.LIQUIDS : STORAGEFILTERS.GASES;
            var send = Tank(go.AddOrGet<Storage>(), room, filters); send.showCapacityStatusItem = true; send.showCapacityAsMainStatus = true; send.showDescriptor = true;
            var inbox = Tank(go.AddComponent<Storage>(), room, filters);
            go.AddOrGet<Reservoir>();
            var c = go.AddOrGet<ConduitConsumer>();
            c.conduitType = pipe; c.storage = send; c.capacityKG = room;
            c.ignoreMinMassCheck = c.forceAlwaysSatisfied = c.alwaysConsume = true;
            var o = go.AddOrGet<ConduitDispenser>();
            o.conduitType = pipe; o.storage = inbox; o.elementFilter = null;
            var dock = go.AddOrGet<PipeDock>(); dock.Kind = Kind; dock.inbox = inbox;
            go.AddOrGet<CopyBuildingSettings>();
            go.AddOrGet<UserNameable>();
        }

        static Storage Tank(Storage s, float room, List<Tag> filters)
        {
            s.capacityKg = room; s.storageFilters = filters; s.showInUI = true; s.allowItemRemoval = false;
            s.SetDefaultStoredItemModifiers(GasReservoirConfig.ReservoirStoredItemModifiers);
            return s;
        }

        public override void DoPostConfigureComplete(GameObject go)
        {
            go.AddOrGetDef<StorageController.Def>();
            // Há quem só envie e quem só receba: nenhum dos dois canos é obrigatório, e a falta de um não para o outro.
            go.GetComponent<RequireInputs>().SetRequirements(false, false);
            Object.DestroyImmediate(go.GetComponent<RequireOutputs>());
            go.GetComponent<KPrefabID>().AddTag(GameTags.OverlayBehindConduits);
        }
    }

    public sealed class LiquidDockConfig : PipeDockConfig
    {
        public const string ID = "IntercolonialLiquidDock";
        protected override int Kind => 1;
        public override BuildingDef CreateBuildingDef() => Def(ID, 2, "liquidreservoir_kanim", ConduitType.Liquid, OverlayModes.LiquidConduits.ID, OverlayScreen.LiquidVentIDs);
    }

    public sealed class GasDockConfig : PipeDockConfig
    {
        public const string ID = "IntercolonialGasDock";
        protected override int Kind => 2;
        public override BuildingDef CreateBuildingDef() => Def(ID, 5, "gasstorage_kanim", ConduitType.Gas, OverlayModes.GasConduits.ID, OverlayScreen.GasVentIDs);
    }
}
