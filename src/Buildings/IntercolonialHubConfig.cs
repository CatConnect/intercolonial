using Intercolonial.Core;
using TUNING;
using UnityEngine;

namespace Intercolonial.Buildings
{
    /// <summary>Central Intercolonial: já vem pronta na base inicial, mas sem energia.</summary>
    public sealed class IntercolonialHubConfig : IBuildingConfig
    {
        public const string ID = "IntercolonialHub";
        public const float Watts = 120f;

        public override BuildingDef CreateBuildingDef()
        {
            // Arte do Controle de Missão do jogo base, reduzida em IntercolonialHub.
            var d = BuildingTemplates.CreateBuildingDef(ID, 2, 2, "mission_control_station_kanim", 100, 30f,
                BUILDINGS.CONSTRUCTION_MASS_KG.TIER4, MATERIALS.ALL_METALS, 1600f, BuildLocationRule.OnFloor,
                BUILDINGS.DECOR.NONE, NOISE_POLLUTION.NONE);
            d.RequiresPowerInput = true;
            d.EnergyConsumptionWhenActive = Watts;
            d.SelfHeatKilowattsWhenActive = 0f;
            d.ExhaustKilowattsWhenActive = 0f;
            d.ViewMode = OverlayModes.Power.ID;
            d.AudioCategory = "Metal";
            d.Floodable = false;
            d.Overheatable = false;
            d.DefaultAnimState = "off";
            d.LogicOutputPorts = new System.Collections.Generic.List<LogicPorts.Port> { LogicPorts.Port.OutputPort(IntercolonialHub.ContactPort, new CellOffset(1, 0), L.T("Colônia em contato"), L.T("Envia um <b>Sinal Verde</b> enquanto outra colônia estiver em contato"), L.T("Se não, envia um <b>Sinal Vermelho</b>")) };
            d.ShowInBuildMenu = false;
            return d;
        }

        public override void ConfigureBuildingTemplate(GameObject go, Tag prefab_tag)
        {
            go.AddOrGet<IntercolonialHub>();
            go.AddOrGet<RadioChat>();
        }

        public override void DoPostConfigureComplete(GameObject go)
        {
            // Só existe uma por colônia e não dá para construir outra.
            go.GetComponent<Deconstructable>().allowDeconstruction = false;
        }
    }
}
