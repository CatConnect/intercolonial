using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Intercolonial.Core
{
    /// <summary>A brincadeira da busca: o nome da outra colônia sai do chiado letra por letra, entre transmissões perdidas.</summary>
    public static class Tuning
    {
        const string Noise = "#%?*=~+&";

        /// <summary>O nome com a parte ainda não captada trocada por chiado. As letras já captadas não voltam a sumir.</summary>
        /// <param name="clarity">De 0 (só chiado) a 1 (nome inteiro).</param>
        /// <param name="tick">Muda o desenho do chiado.</param>
        public static string Garble(string name, float clarity, int tick)
        {
            name = name ?? "";
            if (clarity >= 1) return name;
            var sb = new StringBuilder(name.Length);
            for (int i = 0; i < name.Length; i++)
            {
                // A ordem em que cada letra aparece depende só da posição dela.
                float when = ((i * 7919 + 104729) % 97 + 1) / 98f;
                if (name[i] == ' ' || clarity >= when) sb.Append(name[i]);
                else sb.Append(Noise[(int)((uint)(i * 31 + tick * 17 + i * tick) % Noise.Length)]);
            }
            return sb.ToString();
        }

        static readonly string[] Lost =
        {
            "Chiado. Muito chiado.",
            "\"Alô? Alô?\" Era o nosso eco.",
            "Captado: receita de Barra de Lama. Ignorando.",
            "Um sinal! Ah, não. É o refrigerador.",
            "Alguém assobiando. Ou um cano furado.",
            "Previsão do tempo de um planeta sem tempo.",
            "Batidas ritmadas. {hatch} no vizinho?",
            "Dois minutos de alguém mastigando.",
            "\"Sua ligação é muito importante para nós.\"",
            "Silêncio. Do tipo que está ouvindo de volta.",
            "{puft} reclamando. Ou cantando.",
            "Propaganda da Gravitas. De qual século?"
        };

        static readonly string[] Near =
        {
            "Tem alguém respirando do outro lado!",
            "Isso foi um \"oi\"? Ajustando a antena.",
            "Vozes. Reclamando do oxigênio. São dos nossos!",
            "Sinal firme. Ninguém encoste na antena."
        };

        static readonly string[] Clear =
        {
            "Sinal limpo. Dá até para ouvir alguém mastigando.",
            "Do outro lado também está faltando banheiro.",
            "Alguém deixou o rádio ligado e foi cavar.",
            "Conversa de elevador, sem elevador.",
            "Eles também acham que o teto está pingando.",
            "Um bocejo atravessou o espaço. Pegou em todos.",
            "Discutem de quem é a vez de lavar a louça.",
            "Tudo calmo. Calmo demais. Não, está só calmo."
        };

        /// <summary>O que se ouve com o contato já feito.</summary>
        public static string Chatter(int step, int seed) => L.T(Clear[(int)(((uint)step + (uint)seed) % Clear.Length)]);
        public static IEnumerable<string> All => Lost.Concat(Near).Concat(Clear);

        /// <summary>A transmissão do momento. Muda a cada passo e não repete a anterior.</summary>
        public static string Heard(bool someone, float progress, int step, int seed)
        {
            var l = someone && progress >= 0.6f ? Near : Lost;
            return L.T(l[(int)(((uint)step + (uint)seed) % l.Length)]);
        }

        /// <summary>Direção fixa de cada colônia no radar, em graus.</summary>
        public static float Bearing(ulong id) => (float)((id * 2654435761UL >> 7) % 360);

        /// <summary>As direções de várias colônias, afastadas para os retratos não se cobrirem. Vale para até três outras.</summary>
        public static Dictionary<ulong, float> Bearings(IEnumerable<ulong> ids)
        {
            var all = new Dictionary<ulong, float>();
            foreach (var id in ids.OrderBy(x => x))
            {
                float b = Bearing(id);
                for (int i = 0; i < 36 && all.Values.Any(o => Math.Abs((b - o + 540) % 360 - 180) < 75); i++) b = (b + 10) % 360;
                all[id] = b;
            }
            return all;
        }

        /// <summary>O quanto um ponto brilha depois que a varredura passa por ele: 1 na hora, 0 uma volta depois.</summary>
        public static float Glow(float sweep, float bearing)
        {
            float behind = (sweep - bearing) % 360; if (behind < 0) behind += 360;
            return 1 - behind / 360;
        }
    }
}
