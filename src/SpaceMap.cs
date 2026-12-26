using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Intercolonial.Buildings;
using Intercolonial.Core;
using Intercolonial.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Intercolonial
{
    /// <summary>
    /// O Mapa Estelar em grupo: o mesmo céu para todos, as colônias vizinhas e as bandeiras.
    /// Tudo é só desenhado por cima do mapa do jogo: a lista de destinos do save não muda.
    /// </summary>
    static class SpaceMap
    {
        public static string NameOf(int dest)
        {
            var d = SpacecraftManager.instance == null ? null : SpacecraftManager.instance.destinations?.Find(x => x.id == dest);
            return d == null ? L.T("um planeta distante") : STRINGS.UI.StripLinkFormatting(d.GetDestinationType().Name);
        }

        /// <summary>Que planeta é este, em um número: o tipo e a distância. Zero se não há nenhum. Pacotes de conteúdo trocam alguns planetas, e os outros seguem em disputa.</summary>
        public static uint Mark(int dest)
        {
            var m = SpacecraftManager.instance; if (m == null || DlcManager.FeatureClusterSpaceEnabled() || !m.destinationsGenerated) return 0;
            var d = m.destinations?.Find(x => x.id == dest); if (d == null) return 0;
            uint h = 2166136261; foreach (char c in d.type + "|" + d.distance) h = unchecked((h ^ c) * 16777619); return h | 1;
        }

        /// <summary>A semente do céu do anfitrião, ou null se não é uma partida em grupo.</summary>
        static int? HostSky
        {
            get
            {
                var s = Mod.Room?.Session; if (s == null || !s.Connected || s.MatchId == 0) return null;
                // Quem lê o código do mundo é o jogo: o nome do asteroide às vezes tem hífen, e às vezes não.
                var p = CustomGameSettings.ParseSettingCoordinate((s.World ?? "").Split('|')[0]); return p.Length > 2 && int.TryParse(p[2], out int seed) ? seed : (int?)null;
            }
        }

        [HarmonyPatch(typeof(SpacecraftManager), "GenerateRandomDestinations")]
        static class SameSky
        {
            static void Prefix(out int? __state)
            {
                __state = null; var c = SaveLoader.Instance?.clusterDetailSave; var sky = HostSky; if (c == null || sky == null) return;
                Mod.Log("Céu do anfitrião: " + sky + ", o daqui seria " + c.globalWorldSeed); __state = c.globalWorldSeed; c.globalWorldSeed = sky.Value;
            }
            static void Finalizer(int? __state) { if (__state != null) SaveLoader.Instance.clusterDetailSave.globalWorldSeed = __state.Value; }
        }

        // ---- foguetes ----

        const float Known = 0.8f;
        [HarmonyPatch(typeof(Spacecraft), nameof(Spacecraft.BeginMission))]
        static class Launch
        {
            static void Postfix(Spacecraft __instance, SpaceDestination destination, ref float ___missionDuration)
            {
                var hub = IntercolonialHub.Instance; if (hub == null || hub.Trading == null) return; hub.Launched(__instance.id);
                var f = destination == null ? null : hub.Trading.FlagAt(destination.id); if (f != null && f.Colony == hub.Trading.Colony) ___missionDuration *= Known;
            }
        }

        [HarmonyPatch(typeof(Spacecraft), nameof(Spacecraft.CompleteMission))]
        static class Back { static void Prefix(Spacecraft __instance) => IntercolonialHub.Instance?.Returned(SpacecraftManager.instance.GetSpacecraftDestination(__instance.id)); }

        [HarmonyPatch(typeof(CargoBay), nameof(CargoBay.SpawnResources))]
        static class Unload
        {
            static void Postfix(CargoBay __instance)
            {
                var ship = DlcManager.FeatureClusterSpaceEnabled() ? null : __instance.GetComponent<RocketModule>()?.conditionManager?.GetComponent<ILaunchableRocket>();
                if (ship != null) IntercolonialHub.Instance?.Unloaded(SpacecraftManager.instance.GetSpacecraftID(ship), __instance);
            }
        }

        // ---- a tela ----

        sealed class Spot { public StarmapPlanet Planet; public ulong Player; public float At; }
        static readonly List<Spot> spots = new List<Spot>();
        static ulong chosen; static GameObject box; static readonly List<GameObject> hidden = new List<GameObject>();

        static List<Member> Around() { var s = Mod.Room?.Session; var hub = IntercolonialHub.Instance; return s == null || hub == null || !s.Connected ? new List<Member>() : s.Players.Where(p => p.Id != Mod.Room.LocalId && hub.Found(p.Id)).ToList(); }

        static void Draw(StarmapScreen s, List<GameObject> rows, Dictionary<SpaceDestination, StarmapPlanet> planets)
        {
            foreach (var x in spots) if (x.Planet != null) Object.Destroy(x.Planet.gameObject); spots.Clear();
            var hub = IntercolonialHub.Instance; if (hub == null || hub.Trading == null || rows.Count == 0) return;
            // As colônias ficam na faixa mais próxima, nos maiores espaços livres.
            var taken = planets.Keys.Where(d => d.distance == 0).Select(d => d.startingOrbitPercentage).ToList();
            foreach (var p in Around())
            {
                float best = 0.5f, gap = -1; for (float at = 0.15f; at < 0.82f; at += 0.02f) { float near = taken.Count == 0 ? 1 : taken.Min(t => Mathf.Abs(t - at)); if (near > gap + 0.001f) { gap = near; best = at; } }
                taken.Add(best); var go = Util.KInstantiateUI(s.planetPrefab.gameObject, rows[0], true); var w = go.GetComponent<StarmapPlanet>(); ulong id = p.Id; var now = Relation(id);
                w.SetSprite(Faces.Of(p.Face), Color.white); w.SetFillAmount(1); w.SetUnknownBGActive(true, TieScreen.Paint(now)); w.SetAnalysisActive(false); w.SetSelectionActive(false); w.SetLabel(Ui.Safe(p.Colony) + "\n<color=#979798>" + TieScreen.Name(now) + "</color>");
                w.SetOnClick(() => Pick(s, id)); w.SetOnEnter(() => w.ShowLabel(true)); w.SetOnExit(() => w.ShowLabel(false)); go.transform.localScale = Vector3.one * 0.8f; spots.Add(new Spot { Planet = w, Player = id, At = best });
            }
            foreach (var x in planets) Mark(x.Value, hub.Trading.FlagAt(x.Key.id));
        }

        static Stance Relation(ulong player) { var t = IntercolonialHub.Instance?.Trading; var p = t?.With(player); return p == null ? Stance.Neutral : t.Now(p.Colony); }

        /// <summary>O retrato de quem fincou a bandeira, no canto do planeta.</summary>
        static void Mark(StarmapPlanet planet, Flag f)
        {
            var old = planet.transform.Find("IntercolonialFlag"); if (old != null) Object.Destroy(old.gameObject); if (f == null) return;
            var hub = IntercolonialHub.Instance; var img = Ui.Picture(planet.gameObject, "IntercolonialFlag", Faces.Of(f.Colony == hub.Trading.Colony ? Mod.Room?.LocalId ?? 0 : hub.Trading.PlayerOf(f.Colony)), Color.white);
            var r = (RectTransform)img.transform; r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f); r.sizeDelta = new Vector2(34, 34); r.anchoredPosition = new Vector2(26, -22); img.raycastTarget = false; img.preserveAspect = true;
        }

        static void Pick(StarmapScreen s, ulong player)
        {
            AccessTools.Method(typeof(StarmapScreen), "SelectDestination").Invoke(s, new object[] { null }); chosen = player;
            foreach (var x in spots) if (x.Player == player) AccessTools.Method(typeof(StarmapScreen), "SelectPlanet").Invoke(s, new object[] { x.Planet });
            KFMOD.PlayUISound(GlobalAssets.GetSound("HUD_Click")); Panel(s);
        }

#if DEV
        internal static void DevPick(ulong player) => Pick(StarmapScreen.Instance, player);
#endif
        static void Restore() { foreach (var g in hidden) if (g != null) g.SetActive(true); hidden.Clear(); if (box != null) { box.SetActive(false); Object.Destroy(box); } box = null; }

        /// <summary>O painel da direita, para uma colônia: quem mora lá e em que pé está a relação.</summary>
        static void Panel(StarmapScreen s)
        {
            Restore(); var m = Around().Find(p => p.Id == chosen); var t = IntercolonialHub.Instance?.Trading; var p2 = t?.With(chosen); if (m == null || t == null) { chosen = 0; return; }
            var now = Relation(chosen); var area = s.destinationDetailsContainer.gameObject;
            var head = new[] { s.destinationNameLabel, s.destinationTypeValueLabel, s.destinationDistanceValueLabel, s.destinationDescriptionLabel };
            foreach (Transform c in area.transform) if (c.gameObject.activeSelf && !head.Any(l => l.transform.IsChildOf(c))) { hidden.Add(c.gameObject); c.gameObject.SetActive(false); }
            s.destinationStatusLabel.text = STRINGS.UI.STARMAP.ROCKETSTATUS.SELECTED; s.destinationNameLabel.text = Ui.Safe(m.Colony); s.destinationTypeValueLabel.text = L.T("Colônia de {0}", Ui.Safe(m.Name)); s.destinationDistanceValueLabel.text = L.T("Vizinha");
            s.destinationDescriptionLabel.text = L.T("Um asteroide com luz acesa. De vez em quando sai fumaça, e quase sempre é de propósito.");
            var list = List(s, L.T("Relação"), s.destinationDetailsResearchIcon); box = list.gameObject;
            list.AddRow().ShowStatusData(L.T("Hoje"), TieScreen.Name(now), now == Stance.Ally ? BreakdownListRow.Status.Green : now == Stance.Rival ? BreakdownListRow.Status.Red : BreakdownListRow.Status.Default);
            if (p2 != null) { var tie = t.TieWith(p2.Colony); if (tie.Next != tie.Mine) list.AddRow().ShowData(L.T("Você anunciou"), TieScreen.Name(tie.Next)); if (tie.TheirNext != tie.Theirs) list.AddRow().ShowData(L.T("Eles anunciaram"), TieScreen.Name(tie.TheirNext)); }
            list.AddRow().ShowData(L.T("Bandeiras"), p2 == null ? "0" : t.Flags.Count(f => f.Colony == p2.Colony).ToString());
            if (p2 != null && m.Online) { ulong id = chosen; Ui.Button(box, L.T("Relações"), () => TieScreen.Open(id), true, -1, 34); } else list.AddRow().ShowData(L.T("Rádio"), L.T("sem sinal"));
            area.SetActive(true); LayoutRebuilder.ForceRebuildLayoutImmediate(s.destinationDetailsContainer);
        }

        static BreakdownList List(StarmapScreen s, string title, Sprite icon) { var l = Object.Instantiate(s.breakdownListPrefab, s.destinationDetailsContainer); l.gameObject.name = "IntercolonialList"; l.SetTitle(title); l.SetIcon(icon); return l; }

        /// <summary>O painel de um planeta ganha a bandeira, se houver uma.</summary>
        static void Flagged(StarmapScreen s, SpaceDestination d)
        {
            Restore(); var hub = IntercolonialHub.Instance; var f = d == null ? null : hub?.Trading?.FlagAt(d.id); if (f == null) return; bool mine = f.Colony == hub.Trading.Colony;
            var list = List(s, L.T("Bandeira"), s.destinationDetailsArtifactsIcon); box = list.gameObject; var under = s.destinationDescriptionLabel.transform; while (under.parent != list.transform.parent) under = under.parent; list.transform.SetSiblingIndex(under.GetSiblingIndex() + 1);
            list.AddRow().ShowData(L.T("Chegou primeiro"), mine ? L.T("esta colônia") : Ui.Safe(f.Name));
            var toll = list.AddRow(); toll.ShowData(L.T("Pedágio"), f.Toll == null ? L.T("passagem livre") : DockStock.Show(f.Toll));
            if (mine) { list.AddRow().ShowData(L.T("Rota conhecida"), L.T("viagem 20% mais curta")); int id = d.id; Ui.Button(box, L.T("Pedágio"), () => Tolls(id), true, -1, 34, L.T("Quem pousar aqui depois fica devendo o que você pedir. Aliados passam de graça.")); }
            else if (f.Toll != null) toll.AddTooltip(hub.Trading.Now(f.Colony) == Stance.Ally ? L.T("Aliados passam de graça.") : L.T("Vira uma dívida quando o foguete voltar, com dez ciclos para pagar."));
            LayoutRebuilder.ForceRebuildLayoutImmediate(s.destinationDetailsContainer);
        }

        static void Tolls(int dest)
        {
            var tags = new[] { "Algae", "Carbon", "Dirt", "Cuprite", "IronOre", "SandStone", "Salt", "Steel" }.Where(DockStock.Instance.Tradable).ToList();
            PickScreen.Open(L.T("PEDÁGIO EM {0}", NameOf(dest).ToUpper()), L.T("Quem pousar aqui depois fica devendo isto a você, com dez ciclos para pagar. Aliados passam de graça."), tags, 100, 50, 1, L.T("Cobrar"), (tag, n) =>
            {
                if (n > 1000) return L.T("Ninguém paga isso tudo. O máximo é {0}.", DockStock.Quantity(tag, 1000));
                IntercolonialHub.Instance?.Trading.SetToll(dest, tag == null ? null : new Good { Tag = tag, Amount = n }); Again(); return null;
            }, () => IntercolonialHub.Instance != null, L.T("Passagem livre"));
        }

        static void Again() { var s = StarmapScreen.Instance; if (s != null && s.gameObject.activeInHierarchy) AccessTools.Method(typeof(StarmapScreen), "ShowDestinationPanel").Invoke(s, null); }

        [HarmonyPatch(typeof(StarmapScreen), "OnShow")]
        static class Shown
        {
            static void Postfix(StarmapScreen __instance, bool show, List<GameObject> ___planetRows, Dictionary<SpaceDestination, StarmapPlanet> ___planetWidgets)
            {
                chosen = 0; Restore(); if (show) Draw(__instance, ___planetRows, ___planetWidgets); else { TieScreen.Close(); PickScreen.Close(); }
            }
        }

        /// <summary>Na primeira vez, a tela só cria os planetas depois de já ter aparecido.</summary>
        [HarmonyPatch(typeof(StarmapScreen), "OnPrefabInit")]
        static class First
        {
            static void Postfix(StarmapScreen __instance, List<GameObject> ___planetRows, Dictionary<SpaceDestination, StarmapPlanet> ___planetWidgets)
            {
                // Este mapa e os painéis da base empatam na mesma camada, e uma janela aberta aqui traria os painéis para a frente. A tela de pesquisa do jogo usa a camada 1.
                var c = __instance.GetComponent<Canvas>(); if (c != null && c.sortingOrder == 0) c.sortingOrder = 1;
                Draw(__instance, ___planetRows, ___planetWidgets);
            }
        }

        [HarmonyPatch(typeof(StarmapScreen), "SelectDestination")]
        static class Selected { static void Prefix(SpaceDestination destination) { chosen = 0; Restore(); foreach (var x in spots) if (x.Planet != null) x.Planet.SetSelectionActive(false); } }

        [HarmonyPatch(typeof(StarmapScreen), "ShowDestinationPanel")]
        static class Paneled { static void Postfix(StarmapScreen __instance, SpaceDestination ___selectedDestination) { if (___selectedDestination != null) Flagged(__instance, ___selectedDestination); else if (chosen != 0) Panel(__instance); } }

        [HarmonyPatch(typeof(StarmapScreen), "PositionPlanetWidgets")]
        static class Placed
        {
            static void Postfix(StarmapScreen __instance)
            {
                float half = __instance.rowPrefab.GetComponent<RectTransform>().rect.height / 2f;
                foreach (var x in spots) if (x.Planet != null) x.Planet.rectTransform().anchoredPosition = new Vector2(x.Planet.transform.parent.rectTransform().sizeDelta.x * x.At, 0f - half);
            }
        }
    }
}
