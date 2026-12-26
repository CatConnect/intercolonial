using System;
using System.Collections.Generic;
using System.Linq;

namespace Intercolonial.Core
{
    /// <summary>Quem viaja. Uma pessoa é uma carga única: "gente/número", com a vida dela em <see cref="Good.Data"/>.</summary>
    public static class People
    {
        const string Prefix = "gente/";
        /// <summary>A vida de alguém, já compactada. O dobro disto ainda cabe numa mensagem.</summary>
        public const int MaxData = 5000;
        public static bool Is(string tag) => tag.StartsWith(Prefix, StringComparison.Ordinal);
        public static string Tag(ulong uid) => Prefix + uid.ToString("x");
        public static ulong Uid(string tag) => Is(tag) && ulong.TryParse(tag.Substring(Prefix.Length), System.Globalization.NumberStyles.HexNumber, null, out ulong u) ? u : 0;
        internal static bool Whole(Good g) => g.Amount == 1 && Uid(g.Tag) != 0 && g.Data != null && g.Data.Length > 0 && g.Data.Length <= MaxData;
    }

    public sealed partial class Trading
    {
        /// <summary>
        /// Voltei no tempo e acertei contas fora de ordem: esta pessoa já tinha ido embora daqui quando a chegada dela for refeita.
        /// Ela não entra de novo.
        /// </summary>
        readonly HashSet<string> gone = new HashSet<string>();
        /// <summary>Dá para entender quem é? O jogo confere; os testes aceitam tudo.</summary>
        public Func<Good, bool> Fits = _ => true;
        ICollection<ulong> around = new ulong[0];

        /// <summary>
        /// Ninguém embarca enquanto os registros não combinam com os de todos na sala: num save antigo, quem está aqui pode já morar em outro lugar.
        /// </summary>
        bool Calm => Blocker == 0;
        /// <summary>O jogador cujo registro ainda não foi conferido, ou zero.</summary>
        ulong Blocker => around.FirstOrDefault(id => !(partners.TryGetValue(id, out var p) && p.Ready && !p.Mismatch));
        /// <summary>O nome de um jogador, para dizer quem está segurando a fila.</summary>
        public Func<ulong, string> NameOf = _ => "";

        /// <summary>Propõe a mudança de um duplicante. É para sempre, e nada volta em troca.</summary>
        /// <param name="way">Ver <see cref="Deal.Way"/>.</param>
        public string Move(ulong player, string name, Good who, string note = "", int way = 0)
        {
            var p = With(player);
            if (p != null && !p.Mismatch && !Calm) return L.T("Falta conferir o registro de {0}. Ninguém embarca antes disso.", NameOf(Blocker));
            return Place(p, new Deal { Give = new List<Good> { who }, Note = Codec.Clip(note ?? "", MaxNote), Way = (byte)way }, name);
        }

        static bool Moving(Deal d) => d.Give.Concat(d.Get).Any(g => People.Is(g.Tag));

        /// <summary>Quem viaja vai só: sem mercadoria junto, sem prazo e sem repetir.</summary>
        static bool Traveler(Deal d) => d.Get.Count == 1 && d.Give.Count == 0 && People.Whole(d.Get[0]) && d.Repeat == 1 && d.Contract == 0 && d.Request == 0 && d.Promise == null && d.Bet == null && d.Pays == 0 && d.Proxy == 0 && d.Way <= 3;

        /// <summary>Esta pessoa já foi embora na história do outro. Tira daqui onde quer que esteja, até no caminho.</summary>
        void Leave(string tag, ulong to)
        {
            var road = Deals.FirstOrDefault(d => d.State == DealState.Shipping && d.Get.Any(g => g.Tag == tag));
            if (road != null) { road.State = DealState.Done; road.Left = 0; return; }
            if (!stock.Recall(tag, to)) gone.Add(tag);
            Void(People.Uid(tag));
        }
    }
}
