using Intercolonial.Core;
using System.Collections.Generic;
using System.Linq;
using TUNING;
using UnityEngine;

namespace Intercolonial.Buildings
{
    /// <summary>
    /// Doca de Carga: um armazém que os duplicantes enchem, mas de onde não tiram nada,
    /// para que o que foi separado para troca continue lá.
    /// </summary>
    public sealed class CargoDock : Dock, ISim1000ms
    {
        static readonly List<CargoDock> all = new List<CargoDock>();
        /// <summary>As docas da colônia aberta. As de uma cena que já fechou saem da lista.</summary>
        public static List<CargoDock> All { get { all.RemoveAll(d => d == null); return all; } }

        [MyCmpReq] private KBatchedAnimController anim;
        [MyCmpReq] private KSelectable selectable;
        float held;

        protected override void OnSpawn()
        {
            base.OnSpawn(); all.Add(this);
            held = storage.MassStored();
            anim.Play("on");
            Subscribe((int)GameHashes.OnStorageChange, _ => Changed());
        }

        void Changed()
        {
            float now = storage.MassStored();
            if (now > held + 0.001f) Act("working_load");
            held = now;
        }

        /// <summary>Engole ou cospe a carga e volta ao repouso.</summary>
        void Act(string name)
        {
            if (anim.currentAnim == name && !anim.IsStopped()) return;
            anim.Play(name); anim.Queue("on");
        }

        public override void Arrived() { base.Arrived(); Act("working_dispense"); }
        /// <summary>Onde a próxima carga sólida chega.</summary>
        public static CargoDock Next => Receiving(All).FirstOrDefault();

        /// <summary>Quanto falta, em ciclos, para a próxima carga. Negativo: nada a caminho.</summary>
        public float Soonest
        {
            get
            {
                double best = -1; var t = IntercolonialHub.Instance?.Trading;
                if (t != null) foreach (var d in t.Deals) if (d.State == Core.DealState.Shipping && d.Get.Any(g => DockStock.Instance.Sort(g.Tag) == 0) && (best < 0 || d.Left < best)) best = d.Left;
                return best < 0 ? -1 : (float)(best / 600);
            }
        }

        public static string Text(float cycles)
        {
            if (cycles < 0.1f) return L.T("instantes");
            string n = cycles.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
            return n == "1.0" ? L.T("1 ciclo") : L.T("{0} ciclos", L.Portuguese() ? n.Replace('.', ',') : n);
        }

        // Com várias docas, a carga sai em uma só: é ela que mostra o aviso.
        public void Sim1000ms(float dt) { Signals(dt); Status.Set(selectable, Status.Coming, Next == this && Soonest >= 0, this); }
        protected override void OnCleanUp() { all.Remove(this); base.OnCleanUp(); }
    }

    public sealed class CargoDockConfig : IBuildingConfig
    {
        public const string ID = "IntercolonialDock";
        static readonly Color32 Blue = new Color32(120, 190, 255, 255);

        public override BuildingDef CreateBuildingDef()
        {
            // Arte do Dispensador do jogo, em azul: engole o que os duplicantes trazem e cospe o que chega.
            var d = BuildingTemplates.CreateBuildingDef(ID, 1, 2, "object_dispenser_kanim", 30, 30f,
                BUILDINGS.CONSTRUCTION_MASS_KG.TIER4, MATERIALS.ALL_METALS, 1600f, BuildLocationRule.OnFloor,
                BUILDINGS.DECOR.PENALTY.TIER1, NOISE_POLLUTION.NONE);
            d.Floodable = false;
            d.Overheatable = false;
            d.AudioCategory = "Metal";
            d.DefaultAnimState = "on";
            d.LogicOutputPorts = Dock.Ports(new CellOffset(0, 1), new CellOffset(0, 0));
            d.AddSearchTerms(STRINGS.SEARCH_TERMS.STORAGE);
            d.AddSearchTerms(L.T("comércio, troca, doca, transporte, intercolonial"));
            return d;
        }

        public override void ConfigureBuildingTemplate(GameObject go, Tag prefab_tag)
        {
            Prioritizable.AddRef(go);
            var s = go.AddOrGet<Storage>();
            s.capacityKg = 5000f;
            s.showInUI = true;
            s.allowItemRemoval = false;
            s.onlyTransferFromLowerPriority = true; // senão esvaziaria até a caixa de comida
            s.showDescriptor = true;
            s.storageFilters = DockStock.Filters;
            s.storageFullMargin = STORAGE.STORAGE_LOCKER_FILLED_MARGIN;
            s.fetchCategory = Storage.FetchCategory.GeneralStorage;
            s.showCapacityStatusItem = true;
            s.showCapacityAsMainStatus = true;
            go.AddOrGet<TreeFilterable>().filterTint = Blue;
            go.AddOrGet<CopyBuildingSettings>().copyGroupTag = ID;
            go.AddOrGet<StorageLocker>();
            go.AddOrGet<UserNameable>();
            go.AddOrGet<CargoDock>();
        }

        public override void DoPostConfigureComplete(GameObject go) { }
    }
}
