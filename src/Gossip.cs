using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Intercolonial.Buildings;
using Intercolonial.Core;
using Klei.AI;
using UnityEngine;

namespace Intercolonial
{
    /// <summary>Repara no que acontece com os duplicantes daqui, para ter o que contar no rádio e para conferir as apostas.</summary>
    static class Gossip
    {
        sealed class Tale { public string Kind, Who, What; public float When; public HashSet<ulong> Told = new HashSet<ulong>(); }
        static readonly List<Tale> tales = new List<Tale>();
        static readonly string[] traits = { "Snorer", "Flatulence", "SmallBladder", "Narcolepsy", "Loner", "Foodie", "ScaredyCat", "BingeEater", "NightOwl", "StarryEyed" };

        static float Now => GameClock.Instance == null ? 0 : GameClock.Instance.GetTime();
        public static void Clear() { tales.Clear(); hooks.Clear(); }

        /// <summary>Alguém reparou. O mesmo assunto sobre a mesma pessoa só vale uma vez por ciclo.</summary>
        public static void Notice(string kind, string who = "", string what = "")
        {
            tales.RemoveAll(t => Now - t.When > 1800 || t.When > Now + 1);
            if (tales.Any(t => t.Kind == kind && t.Who == who && Now - t.When < 600)) return;
            tales.Add(new Tale { Kind = kind, Who = who, What = what, When = Now });
        }

        static void Saw(string kind, GameObject go)
        {
            var hub = IntercolonialHub.Instance; var m = go == null ? null : go.GetComponent<MinionIdentity>();
            if (hub == null || m == null || hub.Trading == null) return;
            Notice(kind, Folk.Name(m)); hub.Trading.Witness(kind, Folk.Of(m).Uid);
        }

        /// <summary>O melhor assunto que essa colônia ainda não ouviu: um acontecimento ou, na falta, uma mania de alguém.</summary>
        public static string[] Pick(ulong colony)
        {
            var t = tales.Where(x => !x.Told.Contains(colony) && Now - x.When < 1800).OrderByDescending(x => Rumors.Weight(x.Kind)).ThenByDescending(x => x.When).FirstOrDefault();
            string seed = Random.Range(0, 1000).ToString();
            if (t != null) { t.Told.Add(colony); return new[] { t.Kind, t.Who, t.What, seed }; }
            var odd = Folk.Live.SelectMany(m => traits.Where(m.GetComponent<Traits>().HasTrait).Select(x => new { x, m })).OrderBy(_ => Random.value).ToList();
            // A mesma mania não volta tão cedo: melhor dizer que está tudo calmo.
            foreach (var o in odd) if (!hooks.Contains(colony + o.x + Folk.Name(o.m))) { hooks.Add(colony + o.x + Folk.Name(o.m)); return new[] { o.x, Folk.Name(o.m), "", seed }; }
            hooks.RemoveWhere(h => h.StartsWith(colony.ToString()));
            var any = Folk.Live.OrderBy(_ => Random.value).FirstOrDefault();
            return new[] { "calm", any == null ? "" : Folk.Name(any), "", seed };
        }
        static readonly HashSet<string> hooks = new HashSet<string>();

        /// <summary>O que se vê passando pelos corredores: quem está molhado, quem dormiu no chão.</summary>
        public static void Look()
        {
            foreach (var m in Folk.Live)
            {
                var e = m.GetComponent<Effects>(); if (e == null) continue;
                if (e.HasEffect("SoreBack")) Notice("floor", Folk.Name(m)); else if (e.HasEffect("SoakingWet")) Notice("soaked", Folk.Name(m));
            }
        }

        [HarmonyPatch(typeof(PeeChore), MethodType.Constructor, typeof(IStateMachineTarget))]
        static class Wet { static void Postfix(IStateMachineTarget target) => Saw("wet", target.gameObject); }

        [HarmonyPatch(typeof(VomitChore), MethodType.Constructor, typeof(ChoreType), typeof(IStateMachineTarget), typeof(StatusItem), typeof(Notification), typeof(System.Action<Chore>))]
        static class Sick { static void Postfix(IStateMachineTarget target) => Saw("sick", target.gameObject); }

        [HarmonyPatch(typeof(StressBehaviourMonitor.Instance), nameof(StressBehaviourMonitor.Instance.CreateTierTwoStressChore))]
        static class Break { static void Postfix(StressBehaviourMonitor.Instance __instance) => Saw("break", __instance.gameObject); }

        [HarmonyPatch(typeof(MinionStartingStats), nameof(MinionStartingStats.Deliver))]
        static class Fresh { static void Postfix(GameObject __result) { var m = __result == null ? null : __result.GetComponent<MinionIdentity>(); if (m != null) Notice("new", Folk.Name(m)); } }

        [HarmonyPatch(typeof(Spacecraft), nameof(Spacecraft.BeginMission))]
        static class Launch { static void Postfix() { Notice("rocket"); IntercolonialHub.Instance?.Trading?.Witness("rocket", 0); } }

        public static void Learned(object data) { if (data is Tech t) Notice("tech", "", STRINGS.UI.StripLinkFormatting(t.Name)); }
        public static void Made(string who, string what) => Notice("art", who, what);
    }
}
