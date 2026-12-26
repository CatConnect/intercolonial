#if DEV
using System.Collections.Generic;
using Intercolonial.Core;

namespace Intercolonial.Dev
{
    /// <summary>Segundo jogador simulado: usa a mesma Session de verdade, só o transporte é local.</summary>
    static class Bot
    {
        public const ulong Id = 2;
        public static Session S;
        public static Trading T; public static readonly Shop Goods = new Shop();
        static ulong colony;
        /// <summary>Saves em grupo do simulador. Ficam num arquivo, para valer depois de reabrir o jogo.</summary>
        public static List<ulong> Points = new List<ulong>();

        static readonly Dictionary<ulong, byte[]> books = new Dictionary<ulong, byte[]>();
        public static void Save(ulong p) { Points.Add(p); books[p] = T.Save(); }

        /// <summary>Doca de mentira: um dicionário.</summary>
        public sealed class Shop : IStock
        {
            public static string Sign = "";
            public Dictionary<string, float> Have = new Dictionary<string, float>();
            public double TravelTime => 600;
            public float Count(string t) => Have.TryGetValue(t, out var v) ? v : 0;
            public List<Good> Shelf() { var l = new List<Good>(); foreach (var h in Have) if (h.Value > 0 && !People.Is(h.Key)) l.Add(new Good { Tag = h.Key, Amount = h.Value, Germ = Sort(h.Key) == 3 ? Sign : "" }); return l; }
            public bool Tradable(string t) => Buildings.DockStock.Instance.Tradable(t);
            public List<Good> Take(List<Good> w)
            {
                if (w.Exists(g => Count(g.Tag) < g.Amount)) return null;
                if (w.Exists(g => People.Is(g.Tag))) return w.ConvertAll(g => { Have.Remove(g.Tag); return new Good { Tag = g.Tag, Amount = 1, Temp = 300, Data = Lives[g.Tag] }; });
                return w.ConvertAll(g => { Have[g.Tag] -= g.Amount; return new Good { Tag = g.Tag, Amount = g.Amount, Temp = 280, Rot = 1000, Germ = Sort(g.Tag) == 3 ? Sign : "FoodPoisoning", Germs = 500 }; });
            }
            public List<Good> Return(List<Good> l) => Put(l);
            public List<Good> Put(List<Good> l) { foreach (var g in l) { Have[g.Tag] = Count(g.Tag) + g.Amount; if (g.Data != null) Lives[g.Tag] = g.Data; } return null; }
            public readonly Dictionary<string, byte[]> Lives = new Dictionary<string, byte[]>();
            public bool Recall(string t, ulong to) => Have.Remove(t);
            public int Sort(string t) => Buildings.DockStock.Instance.Sort(t);
            public int Docks { get; set; } = 7;
        }

        public static bool Playing, Hold, Mute;
        public static double Time = -1, Max = 9;
        static double last; public static readonly List<string> Mail = new List<string>();
        static readonly Queue<byte[]> toBot = new Queue<byte[]>(), toGame = new Queue<byte[]>();

        sealed class Port : ITransport
        {
            public ulong LocalId => Id;
            public void Send(ulong peer, byte[] d) => toGame.Enqueue(d);
        }

        /// <summary>Volta à sala com a mesma colônia, como quem reabriu o jogo.</summary>
        public static void Back() { var t = T; Start(false); T = t; Playing = true; }

        public static void Start(bool host)
        {
            toBot.Clear(); toGame.Clear(); Playing = Hold = false; Time = -1; Max = 9;
            S = new Session(new Port(), "Marina", Mod.Room.Session.Compat); S.SetFace(4);
            if (colony == 0) colony = Match.NewId();
            T = new Trading(colony, Goods, S.SendTrade, Match.NewId);
            Mail.Clear(); T.Mailed += (p, l) => { Mail.Add(l.Kind + ":" + string.Join("|", l.Text)); if (l.Kind == "name") T.Await(l); };
            T.Hailed += (p, v) => Mail.Add("voz:" + v.Name + (v.Reply ? " (resposta)" : ""));
            if (Points.Count > 0 && books.TryGetValue(Points[Points.Count - 1], out var book)) T.Load(book);
            S.SaveWanted += (p, auto) => Save(p);
            S.TradeReceived += (from, d) => T.Receive(from, S.Players.Find(p => p.Id == from)?.Colony ?? "", d);

            if (host) { S.Host(); Mod.Room.DevJoin(Id); } else S.Join(Mod.Room.LocalId);
        }

        /// <summary>O jogo dele fechou e voltou o último save, sozinho.</summary>
        public static void Rewind() => T.Load(books[Points[Points.Count - 1]]);

        public static void Stop() { S = null; Mod.Room.Session.PeerLeft(Id); }

        public static bool Take(ulong peer, byte[] d) { if (peer != Id) return false; toBot.Enqueue(d); return true; }

        public static void Tick(double now)
        {
            if (S == null) return;
            if (Mute) { toBot.Clear(); last = now; return; }
            // Joga sozinho: o tempo dele anda como o de um PC comum, com o limite de velocidade escolhido no teste.
            bool stop = S.ClockPaused || S.Waiting == Wait.Menu || S.Waiting == Wait.Entering;
            if (!S.ClockKnown || !Playing) Time = -1;
            else if (Time < 0) Time = S.GroupTime;
            else if (!stop) Time += (now - last) * System.Math.Min(Max, (S.ClockSpeed + 1) * S.Pace(Time));
            S.SetPoints(Points);
            T.Travel(stop || Time < 0 ? 0 : (now - last) * (S.ClockSpeed + 1));
            T.Pump(now, S.Players.FindAll(p => p.Id != Id && p.Place == Place.Colony).ConvertAll(p => p.Id), S.Players.Exists(p => p.Id == Id && p.Online));
            last = now;
            S.SetLocalClock(Hold, Time);
            S.Tick(now);
            while (toBot.Count > 0) S.Receive(Mod.Room.LocalId, toBot.Dequeue());
            while (toGame.Count > 0) Mod.Room.Session.Receive(Id, toGame.Dequeue());
        }
    }
}
#endif
