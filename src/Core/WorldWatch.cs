using System;

namespace Intercolonial.Core
{
    public enum WorldNews { None, /** Gerar o mundo do anfitrião. */ Go, /** Este jogador ficou num mundo que o anfitrião trocou. */ Warn }

    /// <summary>Decide o que um convidado faz quando o anfitrião começa a partida ou muda de mundo.</summary>
    public sealed class WorldWatch
    {
        bool wasIn; ulong seen; string world = "";

        /// <summary>Asteroide e semente. O resto do texto pode mudar sem ser outro mapa.</summary>
        public static string Map(string world)
        {
            var p = (world ?? "").Split('|')[0].Split('-');
            return p.Length < 5 ? "" : string.Join("-", p, 0, p.Length - 3);
        }

        /// <param name="mine">O mundo deste PC. Vazio enquanto não dá para saber: a resposta fica para depois.</param>
        public WorldNews Update(Session s, bool inMenu, Func<string> mine)
        {
            // Só leva junto quem já estava na sala e no menu quando o anfitrião começou.
            if (s.State == SessionState.Off) wasIn = false; // numa queda, ao voltar ele ainda sabe em que mundo estava
            if (!s.Connected) return WorldNews.None;
            string map = Map(s.World);
            if (!wasIn) { wasIn = true; seen = s.MatchId; world = map; return WorldNews.None; }
            bool started = s.MatchId != seen; seen = s.MatchId;
            if (s.State == SessionState.Hosting) { world = map; return WorldNews.None; }
            if (started && s.FreshMatch && inMenu) { world = map; return WorldNews.Go; }
            if (map == "" || map == world) return WorldNews.None;
            if (world == "" || inMenu) { world = map; return WorldNews.None; }
            string my = Map(mine());
            if (my == "") return WorldNews.None;
            world = map;
            return my == map ? WorldNews.None : WorldNews.Warn;
        }
    }
}
