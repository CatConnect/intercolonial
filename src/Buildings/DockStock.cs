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

        /// <summary>0: sólido. 1: líquido. 2: gás.</summary>
        public int Sort(string tag) { if (Arts.Is(tag)) return 3; if (People.Is(tag)) return 4; var e = ElementLoader.GetElement(tag); return e == null || e.IsSolid ? 0 : e.IsLiquid ? 1 : 2; }
        public int Docks => (PipeDock.All(1).Count > 0 ? 1 : 0) | (PipeDock.All(2).Count > 0 ? 2 : 0) | (Cabin.All.Count > 0 ? 4 : 0);
        public bool Recall(string tag, ulong to) => Cabin.Recall(tag, to);
        static IEnumerable<PrimaryElement> Fluids() => PipeDock.All(1).Concat(PipeDock.All(2)).SelectMany(d => d.storage.items).Where(i => i != null).Select(i => i.GetComponent<PrimaryElement>()).Where(p => p != null && p.Mass > 0);

        static List<Good> Works => IntercolonialHub.Instance == null ? new List<Good>() : IntercolonialHub.Instance.Arts;
        /// <summary>Quem está pedindo para ir embora agora, sem passar pela cabine. Depois, a própria proposta diz.</summary>
        public static ulong Leaving;
        static bool Going(string tag) => (People.Uid(tag) == Leaving || IntercolonialHub.Instance.Trading.Deals.Any(d => d.Mine && d.Way != 0 && d.State == DealState.Open && d.Give.Any(g => g.Tag == tag))) && Folk.Find(People.Uid(tag)) != null;
        public float Count(string tag) => People.Is(tag) ? Cabin.Of(tag) != null || Going(tag) ? 1 : 0 : Sort(tag) == 3 ? Works.Count(g => g.Tag == tag) : Sort(tag) != 0 ? Fluids().Where(p => p.PrefabID().Name == tag).Sum(p => p.Mass) : Whole(tag, Items().Where(p => p.PrefabID().Name == tag).Sum(p => p.Units));

        public List<Good> Shelf() => Items().Concat(Fluids()).GroupBy(p => p.PrefabID().Name).Where(g => Tradable(g.Key))
            .Select(g => new Good { Tag = g.Key, Amount = Whole(g.Key, g.Sum(p => p.Units)) }).Where(g => g.Amount > 0).Concat(Works.Select(g => new Good { Tag = g.Tag, Amount = 1, Germ = g.Germ })).ToList();

        public static bool ByMass(string tag) => !Arts.Is(tag) && !People.Is(tag) && ElementLoader.GetElement(tag) != null;
        static float Whole(string tag, float n) => ByMass(tag) ? n : Mathf.Floor(n + 0.001f);

        /// <summary>O outro PC pode mandar qualquer nome: só vale o que a doca aceitaria.</summary>
        public bool Tradable(string tag)
        {
            if (Arts.Is(tag)) return Arts.Stage(tag) != null;
            if (People.Is(tag)) return People.Uid(tag) != 0;
            if (known.TryGetValue(tag, out bool ok)) return ok;
            var go = tag == "" ? null : Assets.TryGetPrefab(tag);
            var id = go == null ? null : go.GetComponent<KPrefabID>();
            var el = ElementLoader.GetElement(tag);
            if (el != null && !el.IsSolid) { known[tag] = ok = id != null && !el.disabled && (el.IsLiquid || el.IsGas) && el.HasTag(GameTags.Liquid) | el.HasTag(GameTags.Breathable) | el.HasTag(GameTags.Unbreathable) && !el.HasTag(GameTags.HideFromSpawnTool); return ok; }
            ok = id != null && (el == null || !el.disabled) && go.GetComponent<Pickupable>() != null && go.GetComponent<PrimaryElement>() != null
                && Filters.Any(f => id.HasTag(f)) && !Excluded.Any(f => id.HasTag(f)) && !id.HasTag(GameTags.DeprecatedContent);
            if (known.Count < 5000) known[tag] = ok;
            return ok;
        }

        public static IEnumerable<string> Catalogue() => Assets.Prefabs.Select(p => p.PrefabTag.Name).Where(Instance.Tradable);

        public List<Good> Take(List<Good> wanted)
        {
            if (wanted.Any(w => Count(w.Tag) < w.Amount - 0.001f)) return null;
            if (wanted.Any(w => People.Is(w.Tag)) && Folk.Live.Count(m => !wanted.Any(w => w.Tag == People.Tag(Folk.Of(m).Uid))) == 0) return null; // alguém precisa ficar
            var taken = new List<Good>();
            foreach (var w in wanted)
            {
                float left = w.Amount;
                if (People.Is(w.Tag)) { var seat = Cabin.Of(w.Tag); taken.Add(seat != null ? seat.Depart() : Person.Slip(Folk.Find(People.Uid(w.Tag)))); continue; }
                if (Sort(w.Tag) == 3) { var work = Works.Find(g => g.Tag == w.Tag); if (work == null) { Return(taken); return null; } Works.Remove(work); taken.Add(work); continue; }
                if (Sort(w.Tag) != 0) { Pump(w, taken); continue; }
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
                if (left > 0.01f + w.Amount * 0.0001f) { Mod.Log("Faltou " + left + " de " + w.Tag + " ao embarcar."); Return(taken); return null; }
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

        /// <summary>Sem ruído nem festa: a carga nem chegou a sair. Sem doca, ou com ela cheia, fica ao lado; líquido e gás sem tanque esperam por um.</summary>
        public List<Good> Return(List<Good> goods)
        {
            var left = new List<Good>();
            foreach (var g in goods)
            {
                if (Sort(g.Tag) == 3) { Works.Add(g); continue; }
                if (People.Is(g.Tag)) { Land(g, left); continue; }
                if (Sort(g.Tag) is int kind && kind != 0)
                {
                    // Volta ao tanque de onde saiu mesmo que ele já tenha enchido de novo.
                    var tank = PipeDock.All(kind).OrderByDescending(d => d.storage.RemainingCapacity()).FirstOrDefault();
                    if (tank != null) Pour(tank.storage, g, g.Amount); else left.Add(g);
                    continue;
                }
                var dock = CargoDock.All.FirstOrDefault(d => d.storage.RemainingCapacity() >= Mass(g));
                if (dock == null) { left.Add(g); continue; }
                foreach (var go in Make(g, dock.transform.GetPosition())) dock.storage.Store(go, true);
            }
            return left.Count > 0 ? Put(left) : null;
        }

        static float Mass(Good g) => ByMass(g.Tag) ? g.Amount : g.Amount * Assets.GetPrefab(g.Tag).GetComponent<PrimaryElement>().MassPerUnit;

        /// <summary>Cria os itens com a temperatura, os germes e o frescor que tinham.</summary>
        static List<GameObject> Make(Good g, Vector3 pos)
        {
            var made = new List<GameObject>();
            byte germ = g.Germ == "" ? byte.MaxValue : Db.Get().Diseases.GetIndex(new HashedString(g.Germ));
            int germs = germ == byte.MaxValue ? 0 : Mathf.Max(0, g.Germs);
            var el = ElementLoader.GetElement(g.Tag);
            if (el != null) { var ore = el.substance.SpawnResource(pos, g.Amount, g.Temp, germ, germs, true); if (ore != null) made.Add(ore); return made; }
            // O que o jogo não empilha precisa chegar em objetos separados: cada um é usado inteiro.
            for (float left = g.Amount, one = Assets.GetPrefab(g.Tag).GetComponent<EntitySplitter>() != null ? g.Amount : 1; left > 0.001f; left -= one)
            {
                var go = GameUtil.KInstantiate(Assets.GetPrefab(g.Tag), pos, Grid.SceneLayer.Ore);
                var pe = go.GetComponent<PrimaryElement>();
                pe.Units = Mathf.Min(one, left); pe.Temperature = g.Temp;
                go.SetActive(true); made.Add(go);
                if (germs > 0) pe.AddDisease(germ, Mathf.CeilToInt(germs * pe.Units / g.Amount), "Intercolonial");
                var rot = go.GetSMI<Rottable.Instance>();
                if (rot != null && g.Rot >= 0) rot.RotValue = Mathf.Min(g.Rot, rot.def.spoilTime);
            }
            return made;
        }

        /// <summary>A carga chega ao lado da doca; sem doca, ao lado da central.</summary>
        public static GameObject Landing => CargoDock.Next != null ? CargoDock.Next.gameObject : IntercolonialHub.Instance?.gameObject;

        static readonly HashSet<Good> waiting = new HashSet<Good>();
        /// <summary>Onde olhar quando essa carga chega.</summary>
        public static GameObject Where(List<Good> goods)
        {
            var g = goods.FirstOrDefault(); if (g == null) return null; int kind = Instance.Sort(g.Tag);
            return kind == 3 ? IntercolonialHub.Instance?.gameObject : kind == 0 ? Landing : Dock.Receiving(PipeDock.All(kind)).FirstOrDefault()?.gameObject;
        }

        /// <summary>Se algo der errado na porta, a pessoa espera e tenta de novo: ninguém se perde.</summary>
        static void Land(Good g, List<Good> rest)
        {
            try { if (Cabin.Land(g) == null) rest.Add(g); } catch (System.Exception e) { Mod.Log("Chegada adiada: " + e); rest.Add(g); }
        }

        /// <summary>Líquidos e gases entram no tanque de saída das docas certas, até onde couber. Devolve o que ficou esperando.</summary>
        public List<Good> Put(List<Good> goods)
        {
            var rest = new List<Good>(); var solid = goods.Where(g => Sort(g.Tag) == 0).ToList();
            foreach (var g in goods.Where(g => Sort(g.Tag) != 0))
            {
                if (People.Is(g.Tag)) { Land(g, rest); continue; }
                if (Sort(g.Tag) == 3) { g.Amount = 1; Arts.Learn(g); Works.Add(g); continue; } // vai para a Central
                float left = g.Amount; bool drip = waiting.Contains(g); // o resto de uma carga entrando aos poucos não é outra chegada
                foreach (var d in Dock.Receiving(PipeDock.All(Sort(g.Tag))))
                {
                    float n = Mathf.Min(left, d.inbox.RemainingCapacity()); if (n < 0.01f && n < left) continue;
                    Pour(d.inbox, g, n); left -= n; if (!drip) d.Arrived();
                    PopFXManager.Instance.SpawnFX(PopFXManager.Instance.sprite_Resource, L.T("{0} de {1}", Quantity(g.Tag, n), Name(g.Tag)), d.transform, Vector3.up, 4f);
                    if (left < 0.0005f) break;
                }
                if (left >= 0.0005f) rest.Add(Part(g, left));
            }
            waiting.RemoveWhere(goods.Contains); waiting.UnionWith(rest);
            if (solid.Count > 0) Toss(solid);
            return rest;
        }

        static Good Part(Good g, float amount) => new Good { Tag = g.Tag, Amount = amount, Temp = g.Temp, Rot = g.Rot, Germ = g.Germ, Germs = Mathf.RoundToInt(g.Germs * (amount / g.Amount)) };

        static void Pour(Storage to, Good g, float amount)
        {
            var e = ElementLoader.GetElement(g.Tag); var p = Part(g, amount);
            byte germ = g.Germ == "" ? byte.MaxValue : Db.Get().Diseases.GetIndex(new HashedString(g.Germ)); int germs = germ == byte.MaxValue ? 0 : Mathf.Max(0, p.Germs);
            if (e.IsLiquid) to.AddLiquid(e.id, amount, g.Temp, germ, germs); else to.AddGasChunk(e.id, amount, g.Temp, germ, germs, false);
        }

        /// <summary>Tira líquido ou gás dos tanques de envio.</summary>
        static void Pump(Good w, List<Good> taken)
        {
            float left = w.Amount;
            foreach (var d in PipeDock.All(Instance.Sort(w.Tag)))
            {
                if (left <= 0.0005f) break;
                float n = Mathf.Min(left, d.storage.GetMassAvailable(w.Tag)); if (n <= 0) continue;
                d.storage.ConsumeAndGetDisease(w.Tag, n, out float got, out var sick, out float temp);
                left -= got; if (got <= 0) continue;
                Merge(taken, new Good { Tag = w.Tag, Amount = got, Temp = temp, Germ = sick.idx == byte.MaxValue ? "" : Db.Get().Diseases[sick.idx].Id, Germs = sick.idx == byte.MaxValue ? 0 : sick.count });
            }
        }

        void Toss(List<Good> goods)
        {
            var at = Landing;
            var dock = at.GetComponent<CargoDock>();
            // O tubo da doca aponta para a direita. Com parede ali, a carga cai no próprio lugar.
            int cell = Grid.PosToCell(at); bool side = dock != null && Grid.IsValidCell(Grid.CellRight(cell)) && !Grid.Solid[Grid.CellRight(cell)];
            dock?.Arrived(); int count = 0;
            foreach (var g in goods)
            {
                foreach (var go in Make(g, Grid.CellToPosCBC(cell, Grid.SceneLayer.Ore) + new Vector3(side ? 0.6f : 0, 0.5f))) Toss(go, side, count++);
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

        public static string Name(string tag) => People.Is(tag) ? Person.NameOf(tag) : Arts.Is(tag) ? Arts.Name(tag) : STRINGS.UI.StripLinkFormatting(Assets.GetPrefab(tag).GetProperName());
        public static string Quantity(string tag, float n) => People.Is(tag) ? "" : Arts.Is(tag) ? L.T("1 obra") : ByMass(tag) ? GameUtil.GetFormattedMass(n) : L.T("{0} un.", n.ToString("0.#"));
        public static string Show(Good g) => Arts.Is(g.Tag) || People.Is(g.Tag) ? Name(g.Tag) : L.T("{0} de {1}", Quantity(g.Tag, g.Amount), Name(g.Tag));
        public static string Show(List<Good> l) => l.Count == 0 ? L.T("nada") : string.Join(", ", l.GroupBy(g => g.Tag).Select(x => Show(new Good { Tag = x.Key, Amount = x.Sum(g => g.Amount) })));
    }
}
