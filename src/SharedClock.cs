using HarmonyLib;
using Intercolonial.Core;
using UnityEngine;

namespace Intercolonial
{
    /// <summary>
    /// Liga pausa e velocidade do jogo ao relógio da partida.
    /// O jogo conta quantos motivos há para estar parado (pauseCount). O grupo usa um deles, <see cref="held"/>;
    /// os outros são só deste PC, como um menu aberto, e seguram o grupo.
    /// </summary>
    static class SharedClock
    {
        static readonly AccessTools.FieldRef<SpeedControlScreen, int> Count = AccessTools.FieldRefAccess<SpeedControlScreen, int>("pauseCount");
        static SpeedControlScreen screen;
        static bool active, held, applying, userPaused, slowed, groupPaused;
        static double offset;

        public static double Time => GameClock.Instance.GetTime() + offset;

        /// <summary>Aviso para mostrar ao lado dos botões de velocidade.</summary>
        public static string Notice { get; private set; } = "";
        /// <summary>De quem o aviso fala.</summary>
        public static ulong NoticeBy { get { var s = Mod.Room?.Session; return s == null ? 0 : s.ClockPaused && s.Waiting != Wait.Entering ? s.PausedBy : s.WaitingFor; } }

        public static void Tick(Session s, bool playing)
        {
            var now = SpeedControlScreen.Instance;
            if (now != screen)
            {
                // Outra colônia, ou o menu. Um save sempre abre pausado: conta como pausa do jogador.
                screen = now; active = held = slowed = false; Notice = "";
                userPaused = now != null && Game.Instance != null && Game.Instance.baseAlreadyCreated;
            }
            if (screen == null || GameClock.Instance == null) { s.SetLocalClock(false, -1); return; }
            if (!screen.IsPaused) userPaused = false;

            bool on = playing && s.ClockShared;
            if (on != active) { if (on) Join(s); else Leave(s); }
            if (!active)
            {
                // Sozinho o tempo também conta, para quem chegar depois saber onde o grupo está.
                bool ready = playing && s.Connected && s.ClockKnown;
                if (ready && myStart != s.MatchId) { myStart = s.MatchId; offset = s.GroupTime - GameClock.Instance.GetTime(); }
                if (playing) s.MirrorClock(userPaused, screen.GetSpeed());
                s.SetLocalClock(false, ready ? Time : -1);
                return;
            }

            // Se o grupo seguiu sem este PC (menu aberto ou travado por muito tempo), acerta o relógio em vez de fazer todos esperarem.
            if (s.GroupTime - Time > 15)
            {
                offset = s.GroupTime - GameClock.Instance.GetTime();
                Buildings.IntercolonialHub.Instance?.Notify("clock", L.T("Os outros seguiram sem esperar"), L.T("Seu jogo ficou parado por um tempo. Sua colônia continua de onde estava."), NotificationType.Neutral, true);
            }

            applying = true;
            if (Count(screen) == 0) held = false; // alguma cena do jogo soltou a pausa por conta própria
            groupPaused = s.ClockPaused;
            bool wait = s.Waiting == Wait.Entering || s.Waiting == Wait.Menu && s.WaitingFor != Mod.Room.LocalId;
            Hold(s.ClockPaused || wait);
            if (screen.GetSpeed() != s.ClockSpeed) screen.SetSpeed(s.ClockSpeed);
            applying = false;

            float pace = screen.IsPaused ? 1 : (float)s.Pace(Time);
            if (pace < 1 || slowed)
            {
                slowed = pace < 1;
                if (!screen.IsPaused) UnityEngine.Time.timeScale = Full * pace;
            }
            s.SetLocalClock(Count(screen) > (held ? 1 : 0), Time);
            Notice = Describe(s);
        }

        static ulong myStart;
        static float Full => screen.GetSpeed() == 0 ? screen.normalSpeed : screen.GetSpeed() == 1 ? screen.fastSpeed : screen.ultraSpeed;

        static void Join(Session s)
        {
            active = true;
            offset = s.GroupTime - GameClock.Instance.GetTime(); myStart = s.MatchId;
            if (!userPaused) return;
            bool othersRunning = !s.ClockPaused && s.Players.Exists(p => p.Id != Mod.Room.LocalId && (p.Place == Place.Colony || p.Place == Place.NoHub));
            held = true; userPaused = false; // a pausa deste jogador passa a ser a do grupo
            if (!othersRunning) s.RequestClock(true, screen.GetSpeed());
        }

        static void Leave(Session s)
        {
            active = false; Notice = "";
            if (held && groupPaused) { held = false; userPaused = true; }
            applying = true; Hold(false); screen.SetSpeed(screen.GetSpeed()); applying = false;
        }

        static void Hold(bool on)
        {
            if (on == held) return;
            held = on;
            if (on) screen.Pause(); else screen.Unpause();
        }

        static string Short(string name) => UI.Ui.Safe(name.Length > 18 ? name.Substring(0, 17) + "…" : name);

        static string Describe(Session s)
        {
            string who = Short(s.NameOf(s.WaitingFor));
            bool me = s.WaitingFor == Mod.Room.LocalId;
            if (s.Waiting == Wait.Entering) return L.T("Esperando {0} entrar. Aperte play para começar assim mesmo.", who);
            if (s.ClockPaused) return !s.Players.Exists(p => p.Id == s.PausedBy) ? L.T("Pausado para todos") : s.PausedBy == Mod.Room.LocalId ? L.T("Você pausou para todos") : L.T("Pausado por {0}", Short(s.NameOf(s.PausedBy)));
            if (s.Waiting == Wait.Menu) return me ? L.T("Os outros esperam você voltar ao jogo") : who + (s.CanSkipMenu ? L.T(" está com o jogo parado. Aperte play para seguir assim mesmo.") : L.T(" está com o jogo parado"));
            return s.Waiting == Wait.Slow && !me ? L.T("Esperando o jogo de {0}", who) : "";
        }

        [HarmonyPatch(typeof(SpeedControlScreen), nameof(SpeedControlScreen.TogglePause))]
        static class Toggle
        {
            static bool Prefix(SpeedControlScreen __instance, bool playsound)
            {
                if (!active) return true;
                var s = Mod.Room.Session;
                bool mine = Count(__instance) > (held ? 1 : 0); // parado por algo só deste PC
                bool waitsOther = !mine && !s.ClockPaused && s.Waiting == Wait.Menu && !s.CanSkipMenu;
                if (!__instance.IsPaused || waitsOther) { s.RequestClock(true, __instance.GetSpeed()); return false; }
                if (mine) __instance.Unpause(playsound);
                s.RequestClock(false, __instance.GetSpeed(), true);
                return false;
            }

            static void Postfix(SpeedControlScreen __instance) { if (!active) userPaused = __instance.IsPaused; }
        }

        [HarmonyPatch(typeof(SpeedControlScreen), nameof(SpeedControlScreen.SetSpeed))]
        static class Speed
        {
            static void Postfix(SpeedControlScreen __instance)
            {
                if (!active || applying || __instance != screen) return;
                var s = Mod.Room.Session;
                if (__instance.GetSpeed() != s.ClockSpeed) s.RequestClock(s.ClockPaused, __instance.GetSpeed());
            }
        }
    }
}
