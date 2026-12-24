#if DEV
using System.Linq;
using Intercolonial.Buildings;
using ProcGen;
using UnityEngine;

namespace Intercolonial.Dev
{
    public sealed partial class DevTools
    {
        string More(string cmd, string arg)
        {
            switch (cmd)
            {
                case "hub": SelectTool.Instance.Select(IntercolonialHub.Instance.GetComponent<KSelectable>()); return null;
                case "sounds": { var t = HarmonyLib.Traverse.Create(typeof(GlobalAssets)).Field("SoundTable").GetValue<System.Collections.Generic.Dictionary<string, string>>(); return t.Count + ": " + string.Join(", ", t.Keys.Where(k => arg.Split(' ').Any(k.Contains)).OrderBy(k => k)); }
                case "hear": { // toca e mede o volume que chega ao ouvinte: hear nome hub|menu
                    var q = arg.Split(' '); heard = KFMOD.CreateInstance(GlobalAssets.GetSound(q[0], true));
                    var w = q[1] == "ear" ? SoundListenerController.Instance.transform.GetPosition() : Vector3.zero; heard.set3DAttributes(new FMOD.ATTRIBUTES_3D { position = new FMOD.VECTOR { x = w.x, y = w.y, z = w.z }, forward = new FMOD.VECTOR { z = 1 }, up = new FMOD.VECTOR { y = 1 } }); heard.start(); return null; }
                case "level": { heard.getPlaybackState(out var st); heard.getChannelGroup(out var cg); cg.getAudibility(out float au); FMODUnity.RuntimeManager.CoreSystem.get3DListenerAttributes(0, out var lp, out _, out _, out _); return st + " audivel=" + au + " ouvinte=" + lp.x + "," + lp.y + "," + lp.z; }
                case "sound": { // o som existe, tem posição no mapa, dura quanto e se ouve daqui?
                    string o = "";
                    foreach (var n in arg.Split(' '))
                    {
                        var p = GlobalAssets.GetSound(n, true); if (p == null) { o += n + "=NÃO EXISTE; "; continue; }
                        var i = KFMOD.CreateInstance(p); i.getDescription(out var ds); ds.is3D(out bool d3); ds.getLength(out int ms); ds.getMinMaxDistance(out float mn, out float mx); i.release();
                        o += n + ": 3d=" + d3 + " ms=" + ms + " alcance=" + mn + "-" + mx + "; ";
                    }
                    FMODUnity.RuntimeManager.StudioSystem.getListenerAttributes(0, out var at);
                    o += "ouvinte=" + at.position.x + "," + at.position.y + "," + at.position.z;
                    o += " controlador=" + SoundListenerController.Instance.transform.GetPosition();
                    if (IntercolonialHub.Instance != null) o += " central=" + SoundEvent.GetCameraScaledPosition(IntercolonialHub.Instance.transform.GetPosition());
                    return o; }
                case "hide-generators": foreach (var g in Object.FindObjectsOfType<DevGenerator>()) g.GetComponent<KBatchedAnimController>().Offset = new Vector3(0, 500, 0); return null;
                case "nohover": { var g = HoverTextScreen.Instance.gameObject; (g.GetComponent<CanvasGroup>() ?? g.AddComponent<CanvasGroup>()).alpha = 0; return null; }
                case "plan": PlanScreen.Instance.CopyBuildingOrder(Assets.GetBuildingDef(arg), "DEFAULT_FACADE"); return null;
                case "deselect": SelectTool.Instance.Select(null); return null;
                case "power": return Power(arg != "off");
                case "research": Research.Instance.GetOrAdd(Db.Get().Techs.Get(arg)).Purchased(); Game.Instance.Trigger(-107300940, Db.Get().Techs.Get(arg)); return null;
                case "build": return BuildNear(arg);
                case "select-dock": SelectTool.Instance.Select(CargoDock.All[0].GetComponent<KSelectable>()); return null;
                case "dock-priority": foreach (var d in CargoDock.All) d.GetComponent<Prioritizable>().SetMasterPriority(new PrioritySetting(PriorityScreen.PriorityClass.basic, int.Parse(arg))); return null;
                case "rations": return string.Join(" | ", Object.FindObjectsOfType<RationBox>().Select(r => r.GetComponent<Storage>().MassStored().ToString("0.##") + " prio=" + (r.GetComponent<Prioritizable>() == null ? "-" : r.GetComponent<Prioritizable>().GetMasterPriority().priority_value.ToString())));
                case "search": HarmonyLib.Traverse.Create(IntercolonialHub.Instance).Field("searched").SetValue(float.Parse(arg)); return null;
                case "forget": { var h = HarmonyLib.Traverse.Create(IntercolonialHub.Instance); h.Field("found").GetValue<System.Collections.Generic.HashSet<ulong>>().Clear(); h.Field("signals").GetValue<System.Collections.Generic.Dictionary<ulong, float>>().Clear(); h.Field("stage").SetValue(0); return null; }
                case "camera": { var c = arg.Split(' '); CameraController.Instance.SetTargetPos(IntercolonialHub.Instance.transform.position + new Vector3(float.Parse(c[1]), 1), float.Parse(c[0]), false); return null; }
                case "techs": return "comercio=" + Db.Get().Techs.Get(TradeTech.Trade).IsComplete() + " frete=" + TradeTech.FastFreight;
                case "destroy-dock": CargoDock.All[0].GetComponent<Deconstructable>().ForceDestroyAndGetMaterials(); return null;
                case "docks": return string.Join(" | ", CargoDock.All.Select(d => string.Join(", ", d.storage.items.Select(i => i.PrefabID() + " " + i.GetComponent<PrimaryElement>().Mass.ToString("0.##")))));
                case "filter": foreach (var d in CargoDock.All) d.GetComponent<TreeFilterable>().AddTagToFilter(arg); return null;
                case "drop": { var a = arg.Split(' '); return Drop(a[0], float.Parse(a[1])); }
                case "all": return Components.Pickupables.Items.Cast<Pickupable>().Where(x => x.PrefabID() == arg).Sum(x => x.PrimaryElement.Mass).ToString("0.##");
                case "ground": return Components.Pickupables.Items.Cast<Pickupable>().Where(x => x.storage == null && x.PrefabID() == arg).Sum(x => x.PrimaryElement.Mass).ToString("0.##");
                case "look": { // foca a árvore de pesquisa numa tecnologia
                    var rs = HarmonyLib.Traverse.Create(ManagementMenu.Instance).Field("researchScreen").GetValue<ResearchScreen>(); rs.ZoomToTech(arg); return null; }
                case "art": { // mostra artes do jogo lado a lado: art nome nome ...
                    var pos = GameUtil.GetTelepad(ClusterManager.Instance.GetStartWorld().id).transform.position + new Vector3(-9, 4, 0); string bad = "";
                    foreach (var n in arg.Split(' '))
                    {
                        if (!Assets.TryGetAnim(n + "_kanim", out var a)) { bad += n + " "; continue; }
                        var g = new GameObject(n); g.SetActive(false); g.transform.SetPosition(new Vector3(pos.x, pos.y, Grid.GetLayerZ(Grid.SceneLayer.FXFront)));
                        var k = g.AddComponent<KBatchedAnimController>(); k.AnimFiles = new[] { a }; k.initialAnim = a.GetData().GetAnim(0).name; g.SetActive(true);
                        var names = ""; for (int i = 0; i < a.GetData().animCount; i++) names += a.GetData().GetAnim(i).name + ",";
                        bad += n + "[" + names + "] "; pos.x += 3;
                    }
                    return bad; }
                case "film": { // toca uma animação em cópias paradas em momentos diferentes: film arte anim escala
                    var f = arg.Split(' '); var at = GameUtil.GetTelepad(ClusterManager.Instance.GetStartWorld().id).transform.position + new Vector3(-11, 3 + (f.Length > 3 ? float.Parse(f[3]) : 0), 0);
                    Assets.TryGetAnim(f[0] + "_kanim", out var file); var data = file.GetData(); KAnim.Anim an = null; for (int i = 0; i < data.animCount; i++) if (data.GetAnim(i).name == f[1]) an = data.GetAnim(i);
                    for (int i = 0; i < 7; i++)
                    {
                        var g = new GameObject("film"); g.SetActive(false); g.transform.SetPosition(new Vector3(at.x + i * 3.2f, at.y, Grid.GetLayerZ(Grid.SceneLayer.FXFront)));
                        var k = g.AddComponent<KBatchedAnimController>(); k.AnimFiles = new[] { file }; k.initialAnim = f[1]; g.SetActive(true); k.Play(f[1], KAnim.PlayMode.Paused); k.SetPositionPercent(i / 7f);
                    }
                    return an == null ? "sem essa animação" : an.numFrames + " quadros, " + an.totalTime.ToString("0.0") + " s"; }
                case "points": return string.Join(",", IntercolonialHub.Instance.Points);
                case "autosave": HarmonyLib.AccessTools.Method(typeof(GameClock), "DoAutoSave").Invoke(GameClock.Instance, new object[] { GameClock.Instance.GetCycle() + 1 }); return null;
                case "deals": return string.Join(" / ", IntercolonialHub.Instance.Trading.Deals.Select(d => d.State + (d.Mine ? "(minha)" : "") + " dou " + DockStock.Show(d.Give) + " recebo " + DockStock.Show(d.Get) + " falta " + d.Left.ToString("0")));
                case "hurry": foreach (var d in IntercolonialHub.Instance.Trading.Deals) if (d.State == Core.DealState.Shipping) d.Left = float.Parse(arg); return null;
                case "inspect": return string.Join(" | ", Components.Pickupables.Items.Cast<Pickupable>().Where(x => x.PrefabID() == arg).Select(x => x.PrimaryElement.Units.ToString("0.##") + " a " + x.PrimaryElement.Temperature.ToString("0") + "K germes=" + x.PrimaryElement.DiseaseCount + " frescor=" + (x.gameObject.GetSMI<Rottable.Instance>()?.RotValue ?? -1).ToString("0") + (x.storage != null ? " em " + x.storage.name : " no chão")));
                case "start-hub": return "online=" + IntercolonialHub.Instance.Online;
                case "key": return Key(arg);
                case "focus":
                    foreach (var f in Resources.FindObjectsOfTypeAll<KInputTextField>()) if (f.isActiveAndEnabled && f.name == arg) { f.ActivateInputField(); return null; }
                    return "NÃO ACHEI";
                case "world": return "aqui=" + SharedWorld.Capture() + " sala=" + Mod.Room.Session.World + " bot=" + Bot.S?.World;
                case "flow": { var fl = MainMenu.Instance.GetComponent<NewGameFlow>(); return string.Join(",", fl.newGameFlowScreens.Select(x => x.name)) + " agora=" + HarmonyLib.Traverse.Create(fl).Field("currentScreen").GetValue<NewGameFlowScreen>()?.name; }
                case "call": { var t = HarmonyLib.Traverse.Create(MainMenu.Instance.GetComponent<NewGameFlow>()).Field("currentScreen").GetValue<NewGameFlowScreen>(); HarmonyLib.AccessTools.Method(t.GetType(), arg).Invoke(t, arg == "OnClickOption" ? new object[] { ClusterLayout.ClusterCategory.Vanilla } : null); return t.name; }
                case "clock": { var c = Mod.Room.Session; return $"eu={SharedClock.Time:0.0} bot={Bot.Time:0.0} grupo={c.GroupTime:0.0} pausado={SpeedControlScreen.Instance.IsPaused} vel={SpeedControlScreen.Instance.GetSpeed()} escala={Time.timeScale:0.00} | bot: pausado={Bot.S?.ClockPaused} vel={Bot.S?.ClockSpeed} | {SharedClock.Notice}"; }
                case "room": { var r = Mod.Room; return r.Session.State + " partida=" + (r.Session.MatchId != 0) + " nova=" + r.Session.FreshMatch + " status=" + r.Status + " jogadores=" + string.Join(", ", r.Session.Players.Select(p => p.Name + ":" + p.Place)); }
                case "lobby": return HarmonyLib.Traverse.Create(Mod.Room).Field("steam").Field("lobby").GetValue<Steamworks.CSteamID>().m_SteamID.ToString();
                case "press": { // uma tecla de texto no campo em foco, como o teclado faria
                    foreach (var f in Resources.FindObjectsOfTypeAll<KInputTextField>()) if (f.isActiveAndEnabled && f.isFocused) { f.ProcessEvent(new Event { type = EventType.KeyDown, character = arg[0], keyCode = KeyCode.None }); f.ForceLabelUpdate(); return f.name + " = " + f.text; }
                    return "NENHUM CAMPO EM FOCO"; }
                case "typing": foreach (var f in Resources.FindObjectsOfTypeAll<KInputTextField>()) if (f.isActiveAndEnabled && f.name == "ChatField") { if (arg != "") f.text = arg; return "texto=" + f.text + " foco=" + f.isFocused; } return "NÃO ACHEI";
                case "bot": return BotCmd(arg);
                default: return "comando desconhecido";
            }
        }

        static string BuildNear(string id)
        {
            int pad = Grid.PosToCell(GameUtil.GetTelepad(ClusterManager.Instance.GetStartWorld().id));
            foreach (int dx in new[] { 5, 6, 7, 8, -5, -6, -7, -2, 2 })
            {
                int c = Grid.OffsetCell(pad, dx, 0), up = Grid.CellAbove(c);
                if (Grid.Solid[c] || Grid.Solid[up] || !Grid.Solid[Grid.CellBelow(c)] || Grid.Objects[c, (int)ObjectLayer.Building] != null || Grid.Objects[up, (int)ObjectLayer.Building] != null) continue;
                Assets.GetBuildingDef(id).Build(c, Orientation.Neutral, null, new[] { SimHashes.IronOre.CreateTag() }, 293f, false);
                return "dx=" + dx;
            }
            return "SEM ESPAÇO";
        }

        static string Drop(string tag, float kg)
        {
            var pos = GameUtil.GetTelepad(ClusterManager.Instance.GetStartWorld().id).transform.position + Vector3.up;
            var el = ElementLoader.GetElement(tag);
            if (el != null) el.substance.SpawnResource(pos, kg, 293f, byte.MaxValue, 0);
            else { var g = Util.KInstantiate(Assets.GetPrefab(tag), pos); g.SetActive(true); g.GetComponent<PrimaryElement>().Units = kg; }
            return null;
        }

        /// <summary>Manda uma tecla pelo mesmo caminho do teclado: a pilha de telas e controles do jogo.</summary>
        static string Key(string name)
        {
            var act = (Action)System.Enum.Parse(typeof(Action), name);
            var flags = new bool[(int)Action.NumActions]; flags[(int)act] = true;
            var c = Global.GetInputManager().GetDefaultController();
            var e = new KButtonEvent(c, InputEventType.KeyDown, flags);
            c.inputHandler.HandleEvent(e);
            var up = new KButtonEvent(c, InputEventType.KeyUp, flags);
            c.inputHandler.HandleEvent(up);
            return "consumida=" + e.Consumed + " pausado=" + (SpeedControlScreen.Instance == null ? "-" : SpeedControlScreen.Instance.IsPaused.ToString());
        }

        static string BotCmd(string arg)
        {
            int sp = arg.IndexOf(' '); string a = sp < 0 ? "" : arg.Substring(sp + 1);
            switch (sp < 0 ? arg : arg.Substring(0, sp))
            {
                case "join": Bot.Start(false); return null;
                case "host": Bot.Start(true); return null;
                case "leave": Bot.Stop(); return null;
                case "say": return Bot.S.Say(a) ? null : "ninguém ouviu";
                case "start": Bot.S.StartMatch(Match.NewId(), true, a); return null;
                case "ongoing": Bot.S.StartMatch(Match.NewId(), false); return null;
                case "colony": Bot.Playing = true; Bot.S.SetLocal(Core.Place.Colony, a, Bot.S.Players.Exists(p => p.Id == Bot.Id && p.Online)); return null;
                case "online": Bot.Playing = true; Bot.S.SetLocal(Core.Place.Colony, "Toca do Norte", a != "off"); return null;
                case "log": return string.Join(" / ", Bot.S.Log.ConvertAll(l => (l.Colony ? "[central] " : "") + l.From + ": " + l.Text));
                case "save": { var id = Match.NewId(); Bot.Save(id); Bot.S.AnnounceSave(id, a == "auto"); return id.ToString(); }
                case "forget": Bot.Points.RemoveAt(Bot.Points.Count - 1); return null;
                case "points": return string.Join(",", Bot.Points) + " | host: " + string.Join(",", Bot.S.HostPoints);
                case "mute": Bot.Mute = a != "off"; return null;
                case "stock": { var p = a.Split(' '); Bot.Goods.Have[p[0]] = float.Parse(p[1]); return null; }
                case "goods": return string.Join(", ", Bot.Goods.Have.Select(h => h.Key + " " + h.Value.ToString("0.##"))) + " | " + string.Join(", ", Bot.T.Deals.Select(d => d.State + (d.Mine ? "(minha)" : "")));
                case "offer": { var p = a.Split(' '); return Bot.T.Propose(Mod.Room.LocalId, "Cemitério", p[1] == "0" ? new System.Collections.Generic.List<Core.Good>() : new System.Collections.Generic.List<Core.Good> { new Core.Good { Tag = p[0], Amount = float.Parse(p[1]) } }, p[3] == "0" ? new System.Collections.Generic.List<Core.Good>() : new System.Collections.Generic.List<Core.Good> { new Core.Good { Tag = p[2], Amount = float.Parse(p[3]) } }); }
                case "accept": { var d = Bot.T.Deals.FindLast(x => x.State == Core.DealState.Open && !x.Mine); return d == null ? "nada para aceitar" : Bot.T.Accept(d); }
                case "refuse": { var d = Bot.T.Deals.FindLast(x => x.State == Core.DealState.Open); Bot.T.Refuse(d); return null; }
                case "menu": Bot.Playing = false; Bot.S.SetLocal(Core.Place.Menu, "", false); return null;
                case "choosing": Bot.Playing = false; Bot.S.SetLocal(Core.Place.Choosing, "", false); return null;
                case "hold": Bot.Hold = a != "off"; return null;
                case "max": Bot.Max = double.Parse(a, System.Globalization.CultureInfo.InvariantCulture); return null;
                case "clock": { var p = a.Split(' '); Bot.S.RequestClock(p[0] == "pause", int.Parse(p[1])); return null; }
                default: return "?";
            }
        }

        // Gerador de desenvolvimento do próprio jogo, encostado na central.
        static FMOD.Studio.EventInstance heard;
        static string Power(bool on)
        {
            var hub = IntercolonialHub.Instance;
            int cell = hub.GetComponent<Building>().GetPowerInputCell();
            if (!on) { foreach (var g in Object.FindObjectsOfType<DevGenerator>()) g.gameObject.DeleteObject(); return null; }
            // Procura um lugar livre em volta e leva o fio até lá em L.
            int free = -1, fx = 0, fy = 0;
            for (int d = 1; d < 9 && free < 0; d++)
                for (int x = -d; x <= d && free < 0; x++)
                    for (int y = 0; y <= d && free < 0; y++)
                    {
                        int c = Grid.OffsetCell(cell, x, y);
                        if (System.Math.Abs(x) > 2 && Grid.IsValidBuildingCell(c) && !Grid.Solid[c] && Grid.Objects[c, (int)ObjectLayer.Building] == null) { free = c; fx = x; fy = y; }
                    }
            if (free < 0) return "SEM ESPAÇO";
            var ore = new[] { SimHashes.IronOre.CreateTag() };
            Assets.GetBuildingDef("DevGenerator").Build(free, Orientation.Neutral, null, ore, 293f, false);
            var path = new System.Collections.Generic.List<int> { cell };
            for (int x = 0; x != fx;) { x += System.Math.Sign(fx); path.Add(Grid.OffsetCell(cell, x, 0)); }
            for (int y = 0; y != fy;) { y++; path.Add(Grid.OffsetCell(cell, fx, y)); }
            for (int i = 0; i < path.Count; i++)
            {
                UtilityConnections k = 0;
                foreach (int n in new[] { i - 1, i + 1 })
                    if (n >= 0 && n < path.Count) k |= UtilityConnectionsExtensions.DirectionFromToCell(path[i], path[n]);
                var old = Grid.Objects[path[i], (int)ObjectLayer.Wire];
                var w = old ?? Assets.GetBuildingDef("Wire").Build(path[i], Orientation.Neutral, null, ore, 293f, false);
                var v = w.GetComponent<KAnimGraphTileVisualizer>();
                v.UpdateConnections(v.Connections | k);
            }
            return "gerador em " + free;
        }
    }
}
#endif
