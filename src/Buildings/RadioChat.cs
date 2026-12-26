using HarmonyLib;
using Intercolonial.Core;
using Klei.AI;
using TUNING;
using UnityEngine;

namespace Intercolonial.Buildings
{
    /// <summary>
    /// Papo no rádio: no horário de lazer, um duplicante conversa com a outra colônia pela central. Os dois lados ganham moral.
    /// A central não precisa de ninguém para funcionar: isto é só diversão.
    /// </summary>
    public sealed class RadioChat : Workable, IWorkerPrioritizable
    {
        public const string Effect = "IntercolonialRadioChat", Tired = "IntercolonialRadioChatRecent";
        Chore chore;

        RadioChat() { SetReportType(ReportManager.ReportType.PersonalTime); }

        protected override void OnPrefabInit()
        {
            base.OnPrefabInit();
            overrideAnims = new[] { Assets.GetAnim("anim_interacts_mission_control_station_kanim") };
            synchronizeAnims = false; showProgressBar = true; resetProgressOnStop = true;
            SetWorkTime(20f);
        }

        /// <summary>Só há com quem conversar enquanto outra colônia está em contato.</summary>
        public void Offer(bool open)
        {
            // Interrompida, a tarefa continua valendo e espera o próximo: criar outra aqui deixaria a antiga solta.
            if (open && (chore == null || chore.isComplete))
            {
                chore = new WorkChore<RadioChat>(Db.Get().ChoreTypes.Relax, this, null, true, null, null, null, false, Db.Get().ScheduleBlockTypes.Recreation,
                    allow_prioritization: false, priority_class: PriorityScreen.PriorityClass.high);
                chore.AddPrecondition(ChorePreconditions.instance.CanDoWorkerPrioritizable, this); // quem já conversou deixa a vez
            }
            else if (!open && chore != null) { var c = chore; chore = null; c.Cancel(L.T("Sem contato")); }
        }

        protected override void OnCleanUp() { Offer(false); base.OnCleanUp(); }

        protected override void OnStartWork(WorkerBase worker) { base.OnStartWork(worker); IntercolonialHub.Instance?.Talk(30); }
        protected override void OnStopWork(WorkerBase worker) { base.OnStopWork(worker); IntercolonialHub.Instance?.Talk(0); }

        protected override void OnCompleteWork(WorkerBase worker)
        {
            base.OnCompleteWork(worker); Give(worker.gameObject);
            IntercolonialHub.Instance?.Chatted(worker.GetComponent<MinionIdentity>());
        }

        public static void Give(GameObject dupe)
        {
            var e = dupe.GetComponent<Effects>(); if (e == null) return;
            e.Add(Tired, true); e.Add(Effect, true);
        }

        public bool GetWorkerPriority(WorkerBase worker, out int priority)
        {
            var e = worker.GetComponent<Effects>(); priority = RELAXATION.PRIORITY.TIER3;
            if (e.HasEffect(Tired)) { priority = 0; return false; }
            if (e.HasEffect(Effect)) priority = RELAXATION.PRIORITY.RECENTLY_USED;
            return true;
        }

        [HarmonyPatch(typeof(Db), nameof(Db.Initialize))]
        static class AddEffects
        {
            static void Postfix(Db __instance)
            {
                var e = new Klei.AI.Effect(Effect, L.T("Papo no rádio"), L.T("Este duplicante conversou com outra colônia. Lá também faltam banheiros."), 1200f, true, true, false);
                e.Add(new AttributeModifier(__instance.Attributes.QualityOfLife.Id, 2f, L.T("Papo no rádio")));
                __instance.effects.Add(e);
                __instance.effects.Add(new Klei.AI.Effect(Tired, "", "", 540f, false, false, false));
            }
        }
    }
}
