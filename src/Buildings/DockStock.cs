using System.Collections.Generic;
using System.Linq;
using Intercolonial.Core;
using Klei.AI;
using UnityEngine;

namespace Intercolonial.Buildings
{
    /// <summary>As Docas de Carga desta colônia, somadas, como estoque para as trocas.</summary>
    sealed class DockStock : IStock
    {
        public static readonly DockStock Instance = new DockStock();
        /// <summary>Têm estado próprio (cor, carga, gestação) que não viaja com a carga.</summary>
        static readonly HashSet<Tag> Excluded = new HashSet<Tag> { GameTags.Clothes, GameTags.Egg, GameTags.ChargedPortableBattery, GameTags.BionicUpgrade, GameTags.StoryTraitResource, GameTags.TechComponents };
        public static readonly List<Tag> Filters = TUNING.STORAGEFILTERS.STORAGE_LOCKERS_STANDARD.Union(TUNING.STORAGEFILTERS.FOOD).Where(t => !Excluded.Contains(t)).ToList();

        static readonly Dictionary<string, bool> known = new Dictionary<string, bool>();

        public double TravelTime => TradeTech.FastFreight ? 300 : 600;

        static IEnumerable<PrimaryElement> Items() => CargoDock.All.SelectMany(d => d.storage.items).Where(i => i != null).Select(i => i.GetComponent<PrimaryElement>()).Where(p => p != null && p.Units > 0 && !Spiced(p));
        static bool Spiced(PrimaryElement p) { var e = p.GetComponent<Edible>(); return e != null && e.Spices.Count > 0; } // o tempero não viaja

        public float Count(string tag) => Whole(tag, Items().Where(p => p.PrefabID().Name == tag).Sum(p => p.Units));

        public List<Good> Shelf() => Items().GroupBy(p => p.PrefabID().Name).Where(g => Tradable(g.Key))
            .Select(g => new Good { Tag = g.Key, Amount = Whole(g.Key, g.Sum(p => p.Units)) }).Where(g => g.Amount > 0).ToList();

        public static bool ByMass(string tag) => ElementLoader.GetElement(tag) != null;
        static float Whole(string tag, float n) => ByMass(tag) ? n : Mathf.Floor(n + 0.001f);

        /// <summary>O outro PC pode mandar qualquer nome: só vale o que a doca aceitaria.</summary>
        public bool Tradable(string tag)
        {
            if (known.TryGetValue(tag, out bool ok)) return ok;
            var go = tag == "" ? null : Assets.TryGetPrefab(tag);
            var id = go == null ? null : go.GetComponent<KPrefabID>();
            var el = ElementLoader.GetElement(tag);
            ok = id != null && (el == null || el.IsSolid && !el.disabled) && go.GetComponent<Pickupable>() != null && go.GetComponent<PrimaryElement>() != null
                && Filters.Any(f => id.HasTag(f)) && !Excluded.Any(f => id.HasTag(f)) && !id.HasTag(GameTags.DeprecatedContent);
            if (known.Count < 5000) known[tag] = ok;
            return ok;
        }

        public static IEnumerable<string> Catalogue() => Assets.Prefabs.Select(p => p.PrefabTag.Name).Where(Instance.Tradable);

        public List<Good> Take(List<Good> wanted)
        {
            if (wanted.Any(w => Count(w.Tag) < w.Amount - 0.001f)) return null;
            var taken = new List<Good>();
            foreach (var w in wanted)
            {
                float left = w.Amount;
                foreach (var pe in Items().Where(p => p.PrefabID().Name == w.Tag).ToList())
                {
                    if (left <= 0.0005f) break;
                    var pick = pe.GetComponent<Pickupable>(); var storage = pick.storage;
                    if (pick.OnTake == null && pe.Units > left + 0.001f) continue; // não dá para dividir: levaria mais que o combinado
                    var piece = pick.TakeUnit(Mathf.Min(left, pe.Units));
                    if (piece == null) continue;
                    var got = piece.PrimaryElement;
                    left -= got.Units;
                    Merge(taken, Describe(w.Tag, got));
                    Util.KDestroyGameObject(piece.gameObject);
                    if (storage != null) storage.Trigger((int)GameHashes.OnStorageChange, null);
                }
                if (left > 0.01f + w.Amount * 0.0001f) { Mod.Log("Faltou " + left + " de " + w.Tag + " ao embarcar."); Put(taken); return null; }
            }
            return taken;
        }

        static Good Describe(string tag, PrimaryElement p) => new Good
        {
            Tag = tag, Amount = p.Units, Temp = p.Temperature, Rot = p.gameObject.GetSMI<Rottable.Instance>()?.RotValue ?? -1,
            Germ = p.DiseaseIdx == byte.MaxValue ? "" : Db.Get().Diseases[p.DiseaseIdx].Id, Germs = p.DiseaseIdx == byte.MaxValue ? 0 : p.DiseaseCount
        };

        /// <summary>Junta pedaços do mesmo item, com temperatura e frescor médios, como o jogo faz numa pilha.</summary>
        static void Merge(List<Good> to, Good g)
        {
            var o = to.Find(x => x.Tag == g.Tag && x.Germ == g.Germ);
            if (o == null) { to.Add(g); return; }
            float all = o.Amount + g.Amount;
            o.Temp = (o.Temp * o.Amount + g.Temp * g.Amount) / all; o.Rot = (o.Rot * o.Amount + g.Rot * g.Amount) / all;
            o.Amount = all; o.Germs += g.Germs;
        }

        /// <summary>A carga chega ao lado da doca; sem doca, ao lado da central.</summary>
        public static GameObject Landing => CargoDock.All.Count > 0 ? CargoDock.All[0].gameObject : IntercolonialHub.Instance?.gameObject;

        public void Put(List<Good> goods)
        {
            var at = Landing;
            var dock = at.GetComponent<CargoDock>();
            // O tubo da doca aponta para a direita. Com parede ali, a carga cai no próprio lugar.
            int cell = Grid.PosToCell(at); bool side = dock != null && Grid.IsValidCell(Grid.CellRight(cell)) && !Grid.Solid[Grid.CellRight(cell)];
            dock?.Spit(); int count = 0;
            foreach (var g in goods)
            {
                var pos = Grid.CellToPosCBC(cell, Grid.SceneLayer.Ore) + new Vector3(side ? 0.6f : 0, 0.5f);
                byte germ = g.Germ == "" ? byte.MaxValue : Db.Get().Diseases.GetIndex(new HashedString(g.Germ));
                int germs = germ == byte.MaxValue ? 0 : Mathf.Max(0, g.Germs);
                var el = ElementLoader.GetElement(g.Tag);
                if (el != null) Toss(el.substance.SpawnResource(pos, g.Amount, g.Temp, germ, germs), side, count++);
                // O que o jogo não empilha precisa chegar em objetos separados: cada um é usado inteiro.
                else for (float left = g.Amount, one = Assets.GetPrefab(g.Tag).GetComponent<EntitySplitter>() != null ? g.Amount : 1; left > 0.001f; left -= one)
                {
                    var go = GameUtil.KInstantiate(Assets.GetPrefab(g.Tag), pos, Grid.SceneLayer.Ore);
                    var pe = go.GetComponent<PrimaryElement>();
                    pe.Units = Mathf.Min(one, left); pe.Temperature = g.Temp;
                    go.SetActive(true);
                    Toss(go, side, count++);
                    if (germs > 0) pe.AddDisease(germ, Mathf.CeilToInt(germs * pe.Units / g.Amount), "Intercolonial");
                    var rot = go.GetSMI<Rottable.Instance>();
                    if (rot != null && g.Rot >= 0) rot.RotValue = Mathf.Min(g.Rot, rot.def.spoilTime);
                }
                PopFXManager.Instance.SpawnFX(PopFXManager.Instance.sprite_Resource, Show(g), at.transform, Vector3.up, 4f);
            }
        }

        /// <summary>Joga o item para fora do tubo, um pouco mais longe a cada um.</summary>
        static void Toss(GameObject go, bool side, int n)
        {
            if (go == null || !side) return;
            if (GameComps.Fallers.Has(go)) GameComps.Fallers.Remove(go);
            GameComps.Fallers.Add(go, new Vector2(1.2f + n % 4 * 0.5f, 2.5f));
        }

        public static string Name(string tag) => STRINGS.UI.StripLinkFormatting(Assets.GetPrefab(tag).GetProperName());
        public static string Quantity(string tag, float n) => ByMass(tag) ? GameUtil.GetFormattedMass(n) : n.ToString("0.#") + " un.";
        public static string Show(Good g) => Quantity(g.Tag, g.Amount) + " de " + Name(g.Tag);
        public static string Show(List<Good> l) => l.Count == 0 ? "nada" : string.Join(", ", l.GroupBy(g => g.Tag).Select(x => Quantity(x.Key, x.Sum(g => g.Amount)) + " de " + Name(x.Key)));
    }
}
