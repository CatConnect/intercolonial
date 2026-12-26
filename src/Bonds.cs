using System.Linq;
using HarmonyLib;
using Intercolonial.Buildings;
using Intercolonial.Core;
using Klei.AI;
using UnityEngine;

namespace Intercolonial
{
    /// <summary>O que uma colônia deixa na outra: amigos, saudade de um prato e um rosto conhecido no Portal.</summary>
    static class Bonds
    {
        /// <summary>De quantas conversas se faz um amigo.</summary>
        public const int Friendly = 3;
        public const string Friend = "IntercolonialFriend", HomeFood = "IntercolonialHomeFood", Grief = "IntercolonialGrief";

        static System.Collections.Generic.IEnumerable<AttributeLevel> All(MinionIdentity m) { foreach (var l in m.GetComponent<AttributeLevels>()) yield return l; }
        /// <summary>No que este duplicante é melhor, para ensinar pelo rádio.</summary>
        public static AttributeLevel Best(MinionIdentity m) => All(m).Where(l => l.GetLevel() > 0 && Db.Get().SkillGroups.resources.Any(g => g.relevantAttributes.Any(a => a.Id == l.attribute.Id))).OrderByDescending(l => l.GetLevel()).FirstOrDefault();

        /// <summary>Os dois conversaram. Devolve true quando viram amigos agora.</summary>
        public static bool Talked(MinionIdentity m, Voice v, ulong colony, string home)
        {
            var fs = Folk.Of(m).Friends; var f = fs.Find(x => x.Uid == v.Uid);
            if (f == null)
            {
                if (fs.Count >= Folk.MaxFriends) { var least = fs.OrderByDescending(x => x.Dead).ThenBy(x => x.Talks).First(); if (least.Talks >= Friendly && !least.Dead) return false; fs.Remove(least); }
                fs.Add(f = new Friend { Uid = v.Uid });
            }
            f.Name = v.Name; f.Colony = colony; f.Home = home; f.Talks++; Learn(m, v);
            if (f.Talks >= Friendly) m.GetComponent<Effects>().Add(Friend, true);
            return f.Talks == Friendly;
        }

        /// <summary>Aula pelo rádio: quem sabe bem mais que os outros ensina um pouco.</summary>
        static void Learn(MinionIdentity m, Voice v)
        {
            var l = m.GetComponent<AttributeLevels>(); var a = Db.Get().Attributes.TryGet(v.Skill); if (a == null || l.GetAttributeLevel(a.Id) == null) return;
            if (v.Level > 40 || l.GetLevel(a) + 3 > v.Level) return;
            l.AddExperience(a.Id, 300, TUNING.DUPLICANTSTATS.ATTRIBUTE_LEVELING.FULL_EXPERIENCE);
            PopFXManager.Instance.SpawnFX(Assets.GetSprite("crew_state_chatty"), L.T("Aula de {0} com {1}", STRINGS.UI.StripLinkFormatting(a.Name), UI.Ui.Safe(v.Name)), m.transform, Vector3.up * 2f, 5f);
        }

        /// <summary>O luto do jogo só passa numa visita a um túmulo. Sem nenhum aqui, a tristeza é mais curta e passa sozinha.</summary>
        public static void Mourn(MinionIdentity m) => m.GetComponent<Effects>().Add(MournChore.FindGraveToMournAt() != null ? "Mourning" : Grief, true);

        /// <summary>O prato mais gostoso da primeira casa vira o preferido. Longe dela, faz bem encontrá-lo de novo.</summary>
        static class Taste
        {
            // Mexer nesta classe antes de o banco de dados do jogo existir quebra o carregamento: o remendo entra depois dele.
            static bool done;
            public static void Hook() { if (done) return; done = true; new Harmony("Intercolonial.Taste").Patch(AccessTools.Method(typeof(Edible), "AddOnConsumeEffects"), postfix: new HarmonyMethod(typeof(Taste), nameof(Postfix))); }
            static void Postfix(Edible __instance, WorkerBase worker)
            {
                var m = worker.GetComponent<MinionIdentity>(); if (m == null || IntercolonialHub.Instance == null) return;
                var p = Folk.Of(m); string id = __instance.PrefabID().Name;
                if (p.HomeId == 0) { var old = p.Food == "" ? null : EdiblesManager.GetFoodInfo(p.Food); if (old == null || __instance.FoodInfo.Quality > old.Quality) p.Food = id; }
                else if (p.Food == id) { worker.GetComponent<Effects>().Add(HomeFood, true); }
            }
        }

        // ---- um rosto conhecido no Portal ----

        static Voice twin; static string from = "";

        [HarmonyPatch(typeof(CharacterContainer), nameof(CharacterContainer.GenerateCharacter))]
        static class Portal
        {
            static void Prefix(bool is_starter)
            {
                twin = null; var t = IntercolonialHub.Instance?.Trading; if (is_starter || t == null || Random.value > Odds) return;
                var all = t.Known.SelectMany(k => k.Value.Where(v => v.Face != "").Select(v => new { v, k.Key })).ToList(); if (all.Count == 0) return;
                var one = all[Random.Range(0, all.Count)]; twin = one.v; from = IntercolonialHub.Instance.With(one.Key);
            }

            static void Postfix(CharacterContainer __instance, EditableTitleBar ___characterNameTitle, LocText ___description)
            {
                var v = twin; twin = null; var s = __instance.Stats; if (v == null || s == null || s.personality.nameStringKey != v.Face) return;
                s.Name = v.Name; ___characterNameTitle.SetTitle(v.Name);
                ___description.text = L.T("Igualzinho a {0}, de {1}. O original continua lá, e ainda não sabe de nada.", UI.Ui.Safe(v.Name), UI.Ui.Safe(from));
            }
        }
        internal static float Odds = 0.06f;

        [HarmonyPatch(typeof(Database.Personalities), nameof(Database.Personalities.GetRandom), typeof(System.Collections.Generic.List<Tag>), typeof(bool), typeof(bool))]
        static class Same
        {
            static void Postfix(ref Personality __result) { var p = twin == null ? null : Db.Get().Personalities.GetPersonalityFromNameStringKey(twin.Face); if (p != null && p.model == GameTags.Minions.Models.Standard) __result = p; }
        }

        [HarmonyPatch(typeof(Db), nameof(Db.Initialize))]
        static class AddEffects
        {
            static void Postfix(Db __instance)
            {
                Taste.Hook();
                void Add(string id, string name, string tip, float morale, float time = 900) { var e = new Effect(id, name, tip, time, true, true, morale < 0); e.Add(new AttributeModifier(__instance.Attributes.QualityOfLife.Id, morale, name)); __instance.effects.Add(e); }
                Add(Friend, L.T("Falou com um amigo"), L.T("Este duplicante tem um amigo em outra colônia, e os dois puseram a conversa em dia."), 2);
                Add(Grief, L.T("Perdeu alguém longe"), L.T("Alguém querido morreu em outra colônia, e aqui não há nem um túmulo para visitar."), -2, 1800);
                Add(HomeFood, L.T("Gosto de casa"), L.T("Este duplicante comeu o prato preferido da colônia de onde veio. Lá era mais sem graça, mas era lá."), 3);
            }
        }
    }
}
