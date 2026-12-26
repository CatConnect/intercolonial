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

        /// <summary>O anfitrião quer mapas irmãos: mesmo asteroide e mesmas regras, cada colônia com o próprio mapa.</summary>
        public static bool Siblings(string world) { var p = (world ?? "").Split('|'); return p.Length == 2 && p[1].Length > 2 && p[1][2] == '1'; }

        /// <summary>Cada um escolhe o próprio asteroide.</summary>
        public static bool Free(string world) { var p = (world ?? "").Split('|'); return p.Length == 2 && p[1].Length > 2 && p[1][2] == '2'; }

        /// <summary>A semente do mapa irmão: sempre a mesma para o mesmo jogador e a mesma tentativa, e nunca a do anfitrião.</summary>
        public static int Seed(int host, ulong player, int attempt)
        {
            ulong h = 14695981039346656037;
            foreach (ulong part in new[] { (ulong)host, player, (ulong)attempt })
                for (int i = 0; i < 64; i += 8) { h ^= (part >> i) & 255; h *= 1099511628211; }
            int seed = (int)((h ^ (h >> 32)) & 0x7FFFFFFE) + 1;
            return seed == host ? seed - 1 : seed;
        }

        static string Kind(string map) => map.Contains("-") ? map.Substring(0, map.LastIndexOf('-')) : map;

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
            return Free(s.World) || my == map || Siblings(s.World) && Kind(my) == Kind(map) ? WorldNews.None : WorldNews.Warn;
        }
    }
}
