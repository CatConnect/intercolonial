using System;
using HarmonyLib;
using Intercolonial.Buildings;
using Intercolonial.Core;
using Intercolonial.UI;

namespace Intercolonial
{
    /// <summary>Liga a sala ao que está acontecendo no jogo deste PC.</summary>
    static class Match
    {
        static NewGameFlow flow;
        static readonly WorldWatch watch = new WorldWatch();
        static bool hostIn, wasHost;

        public static bool InMenu => Game.Instance == null && MainMenu.Instance != null;
        public static ulong NewId() => BitConverter.ToUInt64(Guid.NewGuid().ToByteArray(), 0) | 1;

        /// <summary>A escolha de asteroide está aberta? Pergunta à própria tela, porque Esc a fecha sem avisar o fluxo.</summary>
        static bool Choosing
        {
            get
            {
                if (flow == null) return false;
                var screen = Traverse.Create(flow).Field("currentScreen").GetValue<NewGameFlowScreen>();
                return screen != null && screen.gameObject.activeInHierarchy;
            }
        }

        public static void Remember(NewGameFlow f) => flow = f;

        public static void Tick(Session s)
        {
            var hub = IntercolonialHub.Instance;
            // A abertura do jogo (duplicantes nascendo e boas-vindas) ainda conta como "entrando": pausar no meio dela a deixaria presa.
            bool started = Game.Instance != null && Game.Instance.baseAlreadyCreated && Game.Instance.GameStarted();
            var place = started ? hub != null ? Place.Colony : Place.NoHub
                : InMenu && !Choosing ? Place.Menu : Place.Choosing;
            bool inColony = place == Place.Colony || place == Place.NoHub;
            s.SetLocal(place, inColony && SaveGame.Instance != null ? SaveGame.Instance.BaseName : "", hub != null && hub.Online);

            // Sala aberta de dentro de uma colônia: a partida já está em andamento.
            if (s.State == SessionState.Hosting && s.MatchId == 0 && inColony) s.StartMatch(NewId(), false, SharedWorld.Capture());
            // A sala passou para este PC no meio da partida: o mundo combinado continua sendo o de antes.
            if (inColony && s.State == SessionState.Hosting && !wasHost && s.MatchId != 0) hostIn = true;
            wasHost = s.State == SessionState.Hosting;
            // Carregou outra colônia: quem criar uma agora recebe o mundo dela.
            if (inColony && !hostIn && !SecondChance.Pending && s.State == SessionState.Hosting) s.SetWorld(SharedWorld.Capture());
            hostIn = inColony && s.State == SessionState.Hosting;
            if (hub != null) s.SetPoints(hub.Points);
            else if (InMenu) s.SetPoints(new ulong[0]); // o anfitrião ainda vai escolher outro save
            SharedClock.Tick(s, inColony);
            ClockNotice.Tick();

            switch (watch.Update(s, place == Place.Menu, () => Game.Instance != null ? SharedWorld.Capture() : ""))
            {
                case WorldNews.Go: NewColony(); break;
                case WorldNews.Warn: SharedWorld.Later += L.T("{0}O anfitrião trocou de mundo. Para jogar no mesmo, volte ao menu e use Multijogador > Nova colônia.\n\nSe preferir, continue nesta colônia: as conversas e as trocas funcionam do mesmo jeito.", (SharedWorld.Later == "" ? "" : "\n\n")); break;
            }
            SecondChance.Tick(place == Place.Menu, started);
            SharedWorld.Tell();
        }

        /// <summary>O "Novo jogo" do próprio jogo. Para quem é convidado, o mundo já vem escolhido: ver <see cref="SharedWorld"/>.</summary>
        public static void NewColony() => Menu("NewGame");
        public static void LoadColony() => Menu("LoadGame");
        public static void Continue(GroupSave.Entry e)
        {
            RoomScreen.Close();
            LoadingOverlay.Load(() => LoadScreen.DoLoad(e.File));
        }

        static void Menu(string action)
        {
            RoomScreen.Close();
            AccessTools.Method(typeof(MainMenu), action).Invoke(MainMenu.Instance, null);
        }
    }
}
