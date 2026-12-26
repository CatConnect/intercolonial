using System.Collections.Generic;
using System.Linq;
using Intercolonial.Core;
using KSerialization;
using TUNING;
using UnityEngine;

namespace Intercolonial.Buildings
{
    /// <summary>
    /// Cabine de Viagem: um duplicante entra aqui para morar em outra colônia, e quem chega sai por ela.
    /// Enquanto a outra colônia não aceita, ele espera lá dentro, do jeito que o jogo guarda quem está num foguete.
    /// </summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed class Cabin : Workable, ISim1000ms
    {
        static readonly List<Cabin> all = new List<Cabin>();
        public static List<Cabin> All { get { all.RemoveAll(c => c == null); return all; } }

        [MyCmpReq] MinionStorage seat;
        [MyCmpReq] KSelectable selectable;
        [MyCmpReq] Operational operational;
        [MyCmpReq] KBatchedAnimController anim;
        /// <summary>Quem foi chamado ou já está dentro, e para onde vai.</summary>
        [Serialize] ulong uid, colony, deal; [Serialize] string who = "", where = ""; [Serialize] byte[] life;
        /// <summary>O que segura a partida, quando não é a resposta de lá.</summary>
        public string Why { get; private set; } = "";
        /// <summary>O que ele tirou para embarcar: se não for mais, veste de novo.</summary>
        [Serialize] List<Ref<KPrefabID>> clothes = new List<Ref<KPrefabID>>();
        Chore chore; float busy;

        public bool Aboard => seat.GetStoredMinionInfo().Count > 0;
        /// <summary>Tem energia e chão: dá para entrar.</summary>
        public bool Ready => operational.IsOperational;
        public bool Called => uid != 0 && !Aboard;
        public string Who => who; public string Where => where; public ulong Uid => uid;
        public string Tag => People.Tag(uid);
        /// <summary>A proposta já saiu: falta a resposta.</summary>
        public bool Asked => deal != 0;
        internal Person Passenger => Aboard ? Person.Read(life) : null;
        public static Cabin Of(string tag) => All.Find(c => c.Aboard && c.Tag == tag);
        /// <summary>Por onde sai quem chega.</summary>
        public static Cabin Landing => All.FirstOrDefault(c => c.operational.IsOperational && !c.Aboard) ?? All.FirstOrDefault();

        protected override void OnPrefabInit()
        {
            base.OnPrefabInit(); overrideAnims = new[] { Assets.GetAnim("anim_interacts_incubator_kanim") };
            synchronizeAnims = false; showProgressBar = false; SetWorkTime(1.5f);
        }

        protected override void OnSpawn()
        {
            base.OnSpawn(); all.Add(this); anim.animScale *= CabinConfig.Scale; anim.TintColour = CabinConfig.Colour; anim.Play("idle"); // o próprio Portal, menor e azul
            Subscribe((int)GameHashes.DeconstructComplete, _ => StepOut()); Subscribe((int)GameHashes.QueueDestroyObject, _ => StepOut());
        }

        protected override void OnCleanUp() { all.Remove(this); base.OnCleanUp(); }

        // ---- embarcar ----

        /// <returns>Por que esta pessoa não pode embarcar, ou null.</returns>
        public static string Unfit(MinionIdentity m)
        {
            if (m.model != GameTags.Minions.Models.Standard) return L.T("Biônicos não passam no detector de metais.");
            if (Folk.Staying - (Folk.Leaving(Folk.Of(m).Uid) ? 0 : 1) < 1) return L.T("Alguém precisa ficar para apagar a luz.");
            if (All.Any(c => c.Called && c.uid == Folk.Of(m).Uid)) return L.T("Já está indo para uma cabine.");
            return null;
        }

        public void Call(MinionIdentity m, ulong to, string name) { if (uid != 0) return; uid = Folk.Of(m).Uid; who = Folk.Name(m); colony = to; where = name; deal = 0; Tend(); }

        /// <summary>Desistir: quem vinha volta ao que fazia, quem estava dentro sai.</summary>
        public void Cancel()
        {
            StepOut();
        }

        Deal Mine => deal == 0 ? null : IntercolonialHub.Instance?.Trading.Deals.Find(d => d.Id == deal);

        void Tend()
        {
            var m = Called ? Folk.Find(uid) : null;
            if (Called && m == null) { Clear(); return; } // morreu no caminho
            if (m != null && (chore == null || chore.isComplete)) chore = new WorkChore<Cabin>(Db.Get().ChoreTypes.Migrate, this, m.GetComponent<ChoreProvider>(), ignore_schedule_block: true, allow_prioritization: false, priority_class: PriorityScreen.PriorityClass.personalNeeds);
        }

        void Drop() { var c = chore; chore = null; if (c != null && !c.isComplete) c.Cancel("Intercolonial"); }
        void Clear() { Drop(); uid = colony = deal = 0; life = null; clothes.Clear(); }

        protected override void OnCompleteWork(WorkerBase worker)
        {
            base.OnCompleteWork(worker); var m = worker.GetComponent<MinionIdentity>();
            GameScheduler.Instance.Schedule("IntercolonialBoard", 0, _ => Board(m)); // a tarefa precisa acabar antes de ele sumir de vista
        }

        void Board(MinionIdentity m)
        {
            chore = null; if (this == null || m == null || !Called || Folk.Of(m).Uid != uid || m.HasTag(GameTags.Dead)) return;
            if (Folk.Live.Count() < 2) { Clear(); return; } // os outros se foram enquanto ele andava até aqui
            foreach (var s in m.GetEquipment().Slots) if (s.assignable is Equippable e) clothes.Add(new Ref<KPrefabID>(e.GetComponent<KPrefabID>()));
            m.GetEquipment().UnequipAll(); m.GetComponent<Storage>()?.DropAll();
            who = Folk.Name(m); life = Person.Of(m).Pack(); if (life.Length > People.MaxData) { Mod.Log("Bagagem grande demais: " + life.Length); StepOut(); return; }
            seat.SerializeMinion(m.gameObject); Act(); Sounds.Near(Sounds.Closed);
        }

        void Act() { busy = 2; anim.Play("working_pre"); anim.Queue("working_loop", KAnim.PlayMode.Loop); }

        public void Sim1000ms(float dt)
        {
            if (busy > 0 && (busy -= dt) <= 0) anim.Play("working_pst"); if (busy <= 0 && anim.IsStopped()) anim.Play("idle");
            Tend(); if (operational.IsActive != (uid != 0 && operational.IsOperational)) operational.SetActive(uid != 0 && operational.IsOperational);
            Status.Set(selectable, Status.Seat, uid != 0, this);
            if (!Aboard) return;
            var t = IntercolonialHub.Instance?.Trading; if (t == null) { StepOut(); return; }
            if (deal != 0)
            {
                var d = Mine; if (d != null && d.State == DealState.Open) return;
                StepOut(); return; // recusado, retirado ou desfeito: se tivesse ido, não estaria mais aqui
            }
            ulong player = t.PlayerOf(colony); if (player == 0) { Why = ""; return; }
            var me = new Good { Tag = Tag, Amount = 1, Temp = 300, Data = life }; Person.Learn(new[] { me });
            Why = t.Move(player, where, me) ?? ""; if (Why == "") deal = t.Deals.Last().Id;
        }

        /// <summary>Quem está dentro sai e volta à vida daqui.</summary>
        void StepOut()
        {
            Drop(); var open = Mine; deal = 0; if (open != null && open.State == DealState.Open) IntercolonialHub.Instance.Trading.Refuse(open); // sem cabine, a proposta não espera mais
            foreach (var i in seat.GetStoredMinionInfo().ToList())
            {
                var go = seat.DeserializeMinion(i.id, Exit); if (go == null) continue;
                Person.Read(life)?.Feel(go); var m = go.GetComponent<MinionIdentity>();
                foreach (var c in clothes) { var e = c.Get() == null ? null : c.Get().GetComponent<Equippable>(); if (e != null && !e.IsAssigned()) e.Assign(m); }
                Act();
            }
            Clear();
        }

        Vector3 Exit => Grid.CellToPosCBC(Grid.PosToCell(this), Grid.SceneLayer.Move);

        /// <summary>Partiu de vez.</summary>
        public Good Depart()
        {
            var g = new Good { Tag = Tag, Amount = 1, Temp = 300, Data = life };
            foreach (var i in seat.GetStoredMinionInfo().ToList())
            {
                var s = i.serializedMinion.Get(); var p = s == null ? null : s.GetComponent<StoredMinionIdentity>().assignableProxy.Get(); if (p != null) p.GetComponent<Ownables>().UnassignAll();
                seat.DeleteStoredMinion(i.id);
            }
            Folk.Left(uid, colony); Clear(); Act();
            Crew.React(gameObject, Db.Get().Emotes.Minion.Wave, Db.Get().ChoreTypes.Emote);
            return g;
        }

        /// <summary>Alguém de fora sai por aqui, ou pelo Portal se a cabine foi demolida.</summary>
        public static GameObject Land(Good g)
        {
            var way = IntercolonialHub.Instance?.Trading.Deals.FindLast(d => d.State == DealState.Done && d.Get.Contains(g))?.Way ?? 0;
            var c = way == 1 || way == 3 ? null : Landing; var at = way == 1 || way == 3 ? DockStock.Landing ?? GameUtil.GetActiveTelepad() ?? IntercolonialHub.Instance.gameObject : c != null ? c.gameObject : GameUtil.GetActiveTelepad() ?? IntercolonialHub.Instance.gameObject;
            var p = Person.Of(g); if (p == null) { Mod.Log("Viajante ilegível: " + g.Tag); return null; }
            var go = p.Arrive(Grid.CellToPosCBC(Grid.PosToCell(at), Grid.SceneLayer.Move)); if (go == null) return null;
            if (c != null) c.Act(); if (c != null || way == 0) new EmoteChore(go.GetComponent<ChoreProvider>(), Db.Get().ChoreTypes.EmoteHighPriority, "anim_interacts_portal_kanim", Telepad.PortalBirthAnim);
            Crew.React(at, Db.Get().Emotes.Minion.Wave, Db.Get().ChoreTypes.Emote);
            return go;
        }

        /// <summary>
        /// Num save antigo, esta pessoa ainda estava aqui, mas já se mudou: sai de onde estiver, até de dentro de um foguete.
        /// </summary>
        public static bool Recall(string tag, ulong to)
        {
            var c = Of(tag); if (c != null) { c.colony = to; c.Depart(); return true; }
            ulong uid = People.Uid(tag); var m = Folk.Find(uid);
            if (m != null) { Folk.Left(uid, to); Person.Leave(m); return true; }
            foreach (var s in Components.MinionStorages.Items.ToList()) foreach (var i in s.GetStoredMinionInfo().ToList())
            {
                var id = i.serializedMinion?.Get(); var who = id == null ? null : id.GetComponent<StoredMinionIdentity>(); var proxy = who == null ? null : who.assignableProxy.Get();
                if (proxy == null || Folk.Issue(proxy.GetComponent<KPrefabID>().InstanceID, who.nameStringKey, who.arrivalTime).Uid != uid) continue;
                proxy.GetComponent<Ownables>().UnassignAll(); s.DeleteStoredMinion(i.id); Folk.Left(uid, to); return true;
            }
            return false;
        }
    }

    public sealed class CabinConfig : IBuildingConfig
    {
        public const string ID = "IntercolonialCabin"; public const float Scale = 0.72f;
        public static readonly Color32 Colour = new Color32(170, 205, 255, 255);

        public override BuildingDef CreateBuildingDef()
        {
            var d = BuildingTemplates.CreateBuildingDef(ID, 3, 3, "hqbase_kanim", 100, 90f, BUILDINGS.CONSTRUCTION_MASS_KG.TIER5, MATERIALS.REFINED_METALS, 1600f, BuildLocationRule.OnFloor, BUILDINGS.DECOR.BONUS.TIER1, NOISE_POLLUTION.NOISY.TIER1);
            d.RequiresPowerInput = true; d.EnergyConsumptionWhenActive = 240f; d.PowerInputOffset = new CellOffset(0, 0); d.ViewMode = OverlayModes.Power.ID;
            d.Floodable = false; d.Overheatable = false; d.AudioCategory = "Metal"; d.DefaultAnimState = "idle";
            d.AddSearchTerms(L.T("comércio, troca, doca, transporte, intercolonial"));
            return d;
        }

        public override void ConfigureBuildingTemplate(GameObject go, Tag prefab_tag) { go.AddOrGet<MinionStorage>(); go.AddOrGet<Cabin>(); }
        public override void DoPostConfigureComplete(GameObject go) { }
    }
}
