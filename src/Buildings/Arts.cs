using System.Collections.Generic;
using System.Linq;
using Database;
using HarmonyLib;
using Intercolonial.Core;
using KSerialization;
using UnityEngine;

namespace Intercolonial.Buildings
{
    /// <summary>
    /// Obras de arte que viajam. Vai a pintura ou a escultura pronta, não a tela: quem recebe a põe numa tela vazia igual.
    /// Cada obra é uma mercadoria única, com nome "arte/construção/obra/número"; a assinatura vai junto.
    /// </summary>
    static class Arts
    {
        const string Prefix = "arte/";
        /// <summary>Assinaturas já vistas, por obra: "artista|colônia".</summary>
        static readonly Dictionary<string, string> signs = new Dictionary<string, string>();

        public static bool Is(string tag) => tag.StartsWith(Prefix);
        public static void Learn(Good g) { if (Is(g.Tag) && g.Germ != "") { if (signs.Count > 2000) signs.Clear(); signs[g.Tag] = g.Germ; } }

        static string[] Parts(string tag) { var p = tag.Split('/'); return p.Length == 4 ? p : null; }
        /// <summary>A obra no jogo, ou null se ela não existe aqui.</summary>
        public static ArtableStage Stage(string tag)
        {
            var p = Is(tag) ? Parts(tag) : null; if (p == null) return null;
            var s = Db.GetArtableStages().TryGet(p[2]);
            return s != null && s.prefabId == p[1] && Allowed(s) && Assets.TryGetPrefab(p[1]) != null ? s : null;
        }

        /// <summary>Só as obras que todo mundo tem: as da coleção de cada um não são do mod para dar.</summary>
        public static bool Allowed(ArtableStage s) => s.Rarity == PermitRarity.Universal && s.statusItem.StatusType != ArtableStatuses.ArtableStatusType.AwaitingArting;

        public static string Tag(ArtableStage s) { string t = Prefix + s.prefabId + "/" + s.id + "/" + (Match.NewId() % 0xFFFFFFFF).ToString("x"); return t.Length <= 80 ? t : null; }
        public static string Canvas(string tag) => Parts(tag)?[1] ?? "";
        public static Sprite Picture(string tag) { var s = Stage(tag); return s == null ? null : s.GetPermitPresentationInfo().sprite; }

        public static string Name(string tag)
        {
            var s = Stage(tag); string name = s == null ? L.T("Obra desconhecida") : STRINGS.UI.StripLinkFormatting(s.Name);
            signs.TryGetValue(tag, out var sign); string artist = Artist(sign);
            return artist == "" ? name : L.T("{0}, de {1}", name, artist);
        }

        public static string Artist(string sign) => UI.Ui.Safe((sign ?? "").Split('|')[0]);
        public static string From(string sign) { var p = (sign ?? "").Split('|'); return p.Length > 1 ? UI.Ui.Safe(p[1]) : ""; }

        /// <summary>Toda tela e todo bloco de escultura ganham a assinatura.</summary>
        [HarmonyPatch(typeof(GeneratedBuildings), nameof(GeneratedBuildings.LoadGeneratedBuildings))]
        static class Sign
        {
            static void Postfix() { foreach (var d in Assets.BuildingDefs) if (d.BuildingComplete != null && d.BuildingComplete.GetComponent<Artable>() != null) d.BuildingComplete.AddOrGet<ArtSignature>(); }
        }

        [HarmonyPatch(typeof(Artable), nameof(Artable.SetDefault))]
        static class Cleared
        {
            static void Prefix(Artable __instance) => __instance.GetComponent<ArtSignature>()?.Keep();
            static void Postfix(Artable __instance) => __instance.GetComponent<ArtSignature>()?.Changed();
        }

        [HarmonyPatch(typeof(Artable), "OnCompleteWork")]
        static class Finished
        {
            static void Postfix(Artable __instance, WorkerBase worker)
            {
                var a = __instance.GetComponent<ArtSignature>();
                var made = Db.GetArtableStages().TryGet(__instance.CurrentStage);
                if (worker != null && made != null && made.statusItem.StatusType == ArtableStatuses.ArtableStatusType.LookingGreat) Gossip.Made(STRINGS.UI.StripLinkFormatting(worker.GetProperName()), STRINGS.UI.StripLinkFormatting(made.Name));
                if (a != null && worker != null) a.Set(STRINGS.UI.StripLinkFormatting(worker.GetProperName()).Replace('|', ' ') + "|" + (SaveGame.Instance == null ? "" : SaveGame.Instance.BaseName.Replace('|', ' ')), false);
            }
        }
    }

    /// <summary>Quem fez a obra e em que colônia. Também dá os botões de embalar e de pendurar.</summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed class ArtSignature : KMonoBehaviour
    {
        [Serialize] string sign = "";
        [Serialize] bool foreign;
        [MyCmpReq] Artable art;
        [MyCmpReq] KSelectable selectable;

        public string Text => sign.Split('|').Length < 2 ? "" : Arts.Artist(sign) == "" ? L.T("Obra da colônia {0}", Arts.From(sign)) : foreign ? L.T("Obra de {0}, da colônia {1}", Arts.Artist(sign), Arts.From(sign)) : L.T("Obra de {0}", Arts.Artist(sign));

        protected override void OnSpawn()
        {
            base.OnSpawn(); Show();
            Subscribe((int)GameHashes.RefreshUserMenu, _ => Menu());
            Subscribe((int)GameHashes.DeconstructComplete, _ => Keep());
        }

        public void Set(string text, bool from) { sign = Codec.Clip(text, 80); foreign = from; Show(); }
        void Show() => Status.Set(selectable, Status.Signed, Text != "" && art.CurrentStage != "Default", this);

        /// <summary>Limpar, repintar ou desmontar não destrói uma obra que veio de outra colônia: ela volta para a Central.</summary>
        internal void Keep()
        {
            var s = foreign && sign != "" && art.CurrentStage != "Default" ? Db.GetArtableStages().TryGet(art.CurrentStage) : null;
            if (s != null && IntercolonialHub.Instance != null && Store(s)) PopFXManager.Instance.SpawnFX(UI.Ui.Sprite("icon_category_shipping"), L.T("Obra guardada na Central"), transform, Vector3.up, 3f);
        }
        /// <summary>A tela ficou vazia: a assinatura saiu com a obra.</summary>
        internal void Changed() { if (art.CurrentStage == "Default") { sign = ""; foreign = false; } Show(); }

        bool Store(ArtableStage s)
        {
            string tag = Arts.Tag(s); if (tag == null) return false;
            var g = new Good { Tag = tag, Amount = 1, Temp = 300, Germ = sign != "" ? sign : "|" + SaveGame.Instance.BaseName.Replace('|', ' ') };
            Arts.Learn(g); IntercolonialHub.Instance.Arts.Add(g); sign = ""; foreign = false; return true;
        }

        void Menu()
        {
            var hub = IntercolonialHub.Instance; if (hub == null) return;
            if (art.CurrentStage != "Default")
            {
                var s = Db.GetArtableStages().TryGet(art.CurrentStage);
                if (s != null && Arts.Allowed(s)) Button("action_move_to_storage", L.T("Embalar obra"), Pack, L.T("Tira a obra daqui e a guarda na Central, pronta para uma troca. A base fica vazia e pode ser usada de novo."));
                return;
            }
            foreach (var g in hub.Arts.Where(g => Arts.Canvas(g.Tag) == this.PrefabID().Name && hub.Trading.Free(g.Tag) >= 1).ToList())
                Button("action_empty_contents", L.T("Expor: {0}", Arts.Name(g.Tag)), () => Hang(g), Arts.From(g.Germ) == "" ? L.T("Põe aqui a obra guardada na Central.") : L.T("Põe aqui a obra guardada na Central, feita na colônia {0}.", Arts.From(g.Germ)));
        }

        void Button(string icon, string text, System.Action act, string tip) => Game.Instance.userMenu.AddButton(gameObject, new KIconButtonMenu.ButtonInfo(icon, text, act, tooltipText: tip));

        void Pack()
        {
            var s = Db.GetArtableStages().TryGet(art.CurrentStage); if (s == null || !Store(s)) return;
            art.SetDefault();
            PopFXManager.Instance.SpawnFX(s.GetPermitPresentationInfo().sprite, L.T("Obra embalada"), transform, Vector3.up, 3f);
            Game.Instance.userMenu.Refresh(gameObject);
        }

        void Hang(Good g)
        {
            var hub = IntercolonialHub.Instance; var s = Arts.Stage(g.Tag);
            if (s == null || art.CurrentStage != "Default" || !hub.Arts.Contains(g)) return;
            if (hub.Trading.Free(g.Tag) < 1) { Sounds.Ui("Negative"); PopFXManager.Instance.SpawnFX(Arts.Picture(g.Tag), L.T("Está prometida numa troca"), transform, Vector3.up, 3f); return; }
            hub.Arts.Remove(g);
            // A tela vazia espera um artista: esse serviço não é mais preciso.
            var t = Traverse.Create(art); t.Field("chore").GetValue<WorkChore<Artable>>()?.Cancel("Intercolonial"); t.Field("chore").SetValue(null); t.Field("userChosenTargetStage").SetValue(null);
            Prioritizable.RemoveRef(gameObject);
            art.SetStage(s.id, true);
            Set(g.Germ, Arts.From(g.Germ) != SaveGame.Instance.BaseName);
            if (s.cheerOnComplete) Crew.React(gameObject, Db.Get().Emotes.Minion.Cheer, Db.Get().ChoreTypes.Emote);
            Game.Instance.userMenu.Refresh(gameObject);
        }
    }
}
