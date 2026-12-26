using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Intercolonial.Core
{
    public enum Stance : byte { Rival, Neutral, Ally }

    /// <summary>A relação com outra colônia. Cada lado tem a sua postura; vale a pior: rivalidade basta um querer, aliança e paz precisam dos dois.</summary>
    public sealed class Tie
    {
        public ulong Colony; public string With = "";
        public Stance Mine = Stance.Neutral, Next = Stance.Neutral, Theirs = Stance.Neutral, TheirNext = Stance.Neutral;
        /// <summary>Tempo de jogo até <see cref="Next"/> valer.</summary>
        public double Left;
        /// <summary>Com um rival, dá para fechar a porta: nenhuma proposta dele chega.</summary>
        public bool Closed, TheirClosed;
        public Stance Now => Mine == Stance.Rival || Theirs == Stance.Rival ? Stance.Rival : Mine == Stance.Ally && Theirs == Stance.Ally ? Stance.Ally : Stance.Neutral;
    }

    /// <summary>Um lote que um mercador de passagem oferece. Quem der mais do que ele pede, leva.</summary>
    public sealed class Auction
    {
        public ulong Id; public Good Lot; public string Ask = ""; public float Least; public double Left;
    }

    /// <summary>O meu lance. A mercadoria já saiu da doca e fica guardada até o martelo bater.</summary>
    public sealed class Bid { public ulong Id; public List<Good> Goods = new List<Good>(); public Good Lot; public double Left; public float Amount => Goods.Sum(g => g.Amount);
        /// <summary>Voltou porque o mercador foi embora, e não porque alguém deu mais.</summary>
        public bool Void; internal double Alone; }

    /// <summary>A bandeira de quem chegou primeiro a um planeta.</summary>
    public sealed class Flag
    {
        public int Dest; public ulong Colony; public string Name = "";
        /// <summary>O momento da partida em que a bandeira foi fincada, igual para todos.</summary>
        public double Time;
        /// <summary>O pedágio de quem pousar ali depois. Null: passagem livre.</summary>
        public Good Toll;
        /// <summary>Que planeta é: o tipo e a distância. Só se disputa um planeta que existe igual nos dois mapas.</summary>
        public uint Mark;
        internal bool Before(Flag o) => Time != o.Time ? Time < o.Time : Colony < o.Colony;
    }

    /// <summary>A carga de um rival em viagem, vista de fora: de quem é e o que parece ser.</summary>
    public sealed class Route { public ulong Id; public string From = "", Tag = ""; public bool Escort;
        /// <summary>Só num foguete meu: o que decide a sorte desta viagem. Não sai daqui.</summary>
        internal string Luck; }

    public sealed partial class Trading
    {
        /// <summary>O mercador de passagem. Não é uma colônia: as cargas dele só existem no registro de quem arrematou.</summary>
        public const ulong Merchant = 1;
        /// <summary>Um ciclo, o prazo de qualquer mudança de relação.</summary>
        public const double Notice = 600;
        const int MaxFlags = 60, MaxRoutes = 5, MaxResults = 12;

        public List<Tie> Ties { get; } = new List<Tie>();
        /// <summary>A relação que vale mudou. O segundo valor é a de antes.</summary>
        public event Action<Tie, Stance> Turned;
        /// <summary>O outro avisou que vai mudar.</summary>
        public event Action<Tie> Warned;

        public Tie TieWith(ulong colony) { var t = Ties.Find(x => x.Colony == colony); if (t == null) Ties.Add(t = new Tie { Colony = colony }); return t; }
        public Stance Now(ulong colony) => Ties.Find(x => x.Colony == colony)?.Now ?? Stance.Neutral;

        /// <summary>Escolhe a postura. Vale um ciclo depois. Aliado passa por neutro antes de virar rival, e o contrário também.</summary>
        public string Choose(ulong colony, Stance want)
        {
            var t = TieWith(colony);
            if (want == t.Mine) { t.Next = want; Changed(); return null; }
            if (want == Stance.Rival && t.Now == Stance.Ally) return L.T("Um aliado passa por neutro antes de virar rival.");
            if (want == Stance.Ally && t.Now == Stance.Rival) return L.T("Primeiro, a paz. Depois se fala em aliança.");
            if (t.Next != want) { t.Next = want; t.Left = Notice; Changed(); }
            return null;
        }

        public void Close(ulong colony, bool on) { var t = TieWith(colony); if (t.Closed != on) { t.Closed = on; Changed(); } }

        /// <summary>Aliado manda pelo atalho. Rival dá a volta por fora.</summary>
        double Pace(ulong colony) { var n = Now(colony); return stock.TravelTime * (n == Stance.Ally ? 0.5 : n == Stance.Rival ? 2 : 1); }

        void RunTies(double dt)
        {
            foreach (var t in Ties)
            {
                // O aviso só corre com o outro na sala: ninguém volta e descobre que já virou rival.
                if (t.Next == t.Mine || OfColony(t.Colony)?.Ready != true || (t.Left -= dt) > 0) continue;
                var was = t.Now; t.Mine = t.Next; turned.Add(new KeyValuePair<Tie, Stance>(t, was));
            }
            Tell();
        }

        void Hear(Partner p, string name, Stance theirs, Stance next, bool closed)
        {
            var t = Ties.Find(x => x.Colony == p.Colony); if (t == null && theirs == Stance.Neutral && next == Stance.Neutral && !closed) return;
            t = TieWith(p.Colony); if (name != "") t.With = Codec.Clip(name, Codec.MaxName); var was = t.Now; bool warn = next != t.TheirNext && next != theirs;
            // Quem recebe uma declaração vira rival também: a paz passa a depender dos dois.
            if (theirs == Stance.Rival && t.Theirs != Stance.Rival) t.Mine = t.Next = Stance.Rival;
            if (theirs != t.Theirs || next != t.TheirNext || closed != t.TheirClosed) Version++;
            t.Theirs = theirs; t.TheirNext = next; t.TheirClosed = closed; turned.Add(new KeyValuePair<Tie, Stance>(t, was)); Tell();
            if (warn) Warned?.Invoke(t);
        }

        void Tell()
        {
            if (turned.Count == 0) return; var all = turned.ToList(); turned.Clear();
            foreach (var x in all)
            {
                if (x.Key.Now != Stance.Rival) x.Key.Closed = false;
                else if (x.Value != Stance.Rival) foreach (var d in Deals.Where(d => d.State == DealState.Shipping && !d.Safe.Contains(x.Key.Colony))) d.Safe.Add(x.Key.Colony); // carga que já saiu chega
                Changed(); if (x.Key.Now != x.Value) Turned?.Invoke(x.Key, x.Value);
            }
        }
        readonly List<KeyValuePair<Tie, Stance>> turned = new List<KeyValuePair<Tie, Stance>>();

        // ---- leilão ----

        /// <summary>O jogador que bate o martelo: o anfitrião da sala.</summary>
        public ulong Judge; public bool Judging;
        /// <summary>Escolhe o próximo lote. Quem sabe o que é raro é o jogo.</summary>
        public Func<Auction> Lots;
        Auction block; double nextLot = 3000;
        /// <summary>O leilão no ar, ou null.</summary>
        public Auction Lot => Judging ? block : partners.Values.FirstOrDefault(p => p.Player == Judge && p.Online)?.Lot;
        public Bid MyBid { get; private set; }
        readonly List<KeyValuePair<ulong, ulong>> results = new List<KeyValuePair<ulong, ulong>>();
        /// <summary>O martelo bateu. O valor diz se o lote é meu.</summary>
        public event Action<Bid, bool> Sold;
        public event Action<Auction> Announced;
        ulong announced;

        /// <summary>Dá um lance, ou troca o anterior. Só o anfitrião, e nem ele olha, sabe quanto cada um deu.</summary>
        public string Offer(float amount)
        {
            var a = Lot; if (a == null) return L.T("O mercador já foi embora.");
            if (amount < a.Least) return L.T("O mercador nem olhou. O mínimo é {0}.", (int)a.Least);
            var old = MyBid; float have = Free(a.Ask) + (old != null && old.Id == a.Id ? old.Amount : 0);
            if (amount > have + 0.001f || amount > MaxAmount) return L.T("Falta mercadoria na sua doca.");
            if (old != null) { MyBid = null; Back(old); }
            var taken = stock.Take(new List<Good> { new Good { Tag = a.Ask, Amount = amount } });
            if (taken == null) { Changed(); return L.T("Falta mercadoria na sua doca."); }
            MyBid = new Bid { Id = a.Id, Goods = taken, Lot = a.Lot, Left = a.Left }; Changed(); return null;
        }

        public void Withdraw() { var b = MyBid; if (b == null || Lot == null || Lot.Id != b.Id) return; MyBid = null; Back(b); Changed(); }

        /// <summary>O que foi reservado volta para a doca, e espera se não couber.</summary>
        void Back(Bid b)
        {
            var rest = Left(stock.Return(b.Goods)); if (rest != null) Deals.Add(new Deal { Id = newId(), Colony = Merchant, With = L.T("Mercador"), Give = b.Goods, State = DealState.Ended, Rest = rest });
        }

        void RunAuction(double dt)
        {
            if (MyBid != null && Lot?.Id == MyBid.Id) MyBid.Alone = 0;
            else if (MyBid != null)
            {
                // O leilão sumiu sem resultado: quem conduzia saiu da sala. Um tropeço na conexão não basta.
                bool here = Judging || partners.Values.Any(p => p.Player == Judge && p.Ready && p.Online);
                // Anfitrião na sala mas sem energia: o leilão espera com ele.
                if (!here && partners.Values.Any(p => p.Player == Judge)) { }
                else if ((MyBid.Alone += here ? dt : dt / 10) > 15) { var b = MyBid; b.Void = true; MyBid = null; Back(b); Changed(); Sold?.Invoke(b, false); }
            }
            if (!Judging) return;
            if (block == null)
            {
                if (!powered || !partners.Values.Any(p => p.Ready && p.Online) || (nextLot -= dt) > 0) return;
                nextLot = 9000; block = Lots?.Invoke(); if (block == null) return;
                block.Id = newId(); Changed(); Announce(block); return;
            }
            if ((block.Left -= dt) > 0) return;
            ulong winner = 0; float best = 0;
            void Look(ulong who, ulong id, float n) { if (id == block.Id && n >= block.Least && (n > best || n == best && who < winner)) { best = n; winner = who; } }
            if (MyBid != null) Look(Colony, MyBid.Id, MyBid.Amount);
            foreach (var p in partners.Values.Where(p => p.Ready)) Look(p.Colony, p.BidId, p.BidAmount);
            results.Add(new KeyValuePair<ulong, ulong>(block.Id, winner)); if (results.Count > MaxResults) results.RemoveAt(0);
            block = null; Changed(); Hammer(results);
        }

        void Announce(Auction a) { if (a.Id == announced) return; announced = a.Id; Version++; Announced?.Invoke(a); }

        /// <summary>O resultado chegou: quem ganhou recebe o lote como uma carga qualquer, e os outros, o que tinham oferecido.</summary>
        void Hammer(List<KeyValuePair<ulong, ulong>> all)
        {
            var b = MyBid; if (b == null || !all.Any(r => r.Key == b.Id)) return;
            MyBid = null; bool won = all.First(r => r.Key == b.Id).Value == Colony;
            if (won) { var d = new Deal { Id = b.Id, Colony = Merchant, With = L.T("Mercador"), Give = b.Goods, Get = new List<Good> { b.Lot }, State = DealState.Shipping }; d.Total = d.Left = stock.TravelTime; Deals.Add(d); }
            else Back(b);
            Changed(); Sold?.Invoke(b, won);
        }

        // ---- bandeiras ----

        /// <summary>Que planeta há neste destino do mapa daqui: um número feito do tipo e da distância, ou zero.</summary>
        public Func<int, uint> Planet = _ => 0;
        /// <summary>A hora deste computador, em segundos, e a diferença para a do anfitrião: quem chegou antes se decide por um relógio só.</summary>
        public Func<double> Utc = () => 0; double skew;
        public double Stamp => Utc() + (Judging ? 0 : skew);
        public List<Flag> Flags { get; } = new List<Flag>();
        /// <summary>Alguém chegou antes, e eu não sabia. A bandeira é a que valia para mim.</summary>
        public event Action<Flag, Flag> Beaten;
        public event Action<Flag> Planted;
        public Flag FlagAt(int dest) => Flags.Find(f => f.Dest == dest);

        /// <summary>Um foguete meu voltou deste planeta.</summary>
        /// <returns>A bandeira que já estava lá, ou null se a minha é a primeira.</returns>
        public Flag Land(int dest, string name, double time)
        {
            var f = FlagAt(dest); if (f != null) { Toll(f, name); return f; }
            Flags.Add(new Flag { Dest = dest, Colony = Colony, Name = Codec.Clip(name, Codec.MaxName), Time = time, Mark = Planet(dest) }); Changed(); return null;
        }

        public void SetToll(int dest, Good toll) { var f = FlagAt(dest); if (f == null || f.Colony != Colony) return; f.Toll = toll; Changed(); }

        /// <summary>O pedágio vira uma dívida comum, com prazo. Aliado não paga, e sem o dono na sala não há quem cobre.</summary>
        void Toll(Flag f, string name)
        {
            var p = OfColony(f.Colony); if (f.Colony == Colony || f.Toll == null || p == null || p.Mismatch || Now(f.Colony) == Stance.Ally || Debts.Count(d => d.Mine && d.Colony == f.Colony) >= MaxDebts) return;
            var d2 = new Deal { Id = newId(), Colony = p.Colony, With = f.Name, Mine = true, Promise = new List<Good> { new Good { Tag = f.Toll.Tag, Amount = f.Toll.Amount } }, Due = 10, Owes = true, Way = 5 };
            Deals.Add(d2); Changed(); SendOffer(p, d2);
        }

        void Merge(Partner p, List<Flag> theirs)
        {
            foreach (var f in theirs)
            {
                if (f.Mark != Planet(f.Dest)) continue; // o mapa de lá tem outro planeta neste lugar
                var mine = FlagAt(f.Dest);
                if (mine == null) { if (Flags.Count >= MaxFlags) continue; Flags.Add(f); if (f.Colony != p.Colony) f.Toll = null; Changed(); Planted?.Invoke(f); continue; }
                if (mine.Colony == f.Colony) { if (f.Colony == p.Colony && !Alike(mine.Toll, f.Toll)) { mine.Toll = f.Toll; Version++; } if (f.Time < mine.Time) mine.Time = f.Time; continue; }
                if (!f.Before(mine)) continue;
                Flags[Flags.IndexOf(mine)] = f; if (f.Colony != p.Colony) f.Toll = null; Changed(); Beaten?.Invoke(mine, f);
            }
        }
        static bool Alike(Good a, Good b) => a == null ? b == null : b != null && a.Tag == b.Tag && a.Amount == b.Amount;

        // ---- pirataria ----

        /// <summary>Tempo de jogo até dar para tentar de novo.</summary>
        public double RaidWait { get; private set; }
        public const double RaidEvery = 3000;
        /// <summary>O que a escolta gasta.</summary>
        public static readonly Good EscortFee = new Good { Tag = "Carbon", Amount = 50 };
        /// <summary>Levaram parte de uma carga minha, ou tentaram. A lista é o que levaram; vazia, a carga resistiu.</summary>
        public event Action<Deal, Partner, List<Good>> Raided;

        /// <summary>Dá para mexer nesta carga? Gente, socorro e obra de arte, nunca.</summary>
        bool Exposed(Deal d, ulong thief) => d.State == DealState.Shipping && !d.Held && !d.Fast && !d.Raided && !d.Surprise && !d.Safe.Contains(thief) && !Deals.Any(x => x.Way == 4 && x.Mine && x.Source == d.Id) && d.Proxy >= 0 && d.Way == 0 && d.Left > 60 && d.Get.Count > 0 && !d.Get.Any(g => People.Is(g.Tag) || stock.Sort(g.Tag) != 0);

        /// <summary>Uma carga entre esta colônia e a dele pode topar com um rival de um dos dois.</summary>
        public bool Pirates(Partner p) => p != null && (p.Hunted || Ties.Any(x => x.Colony != p.Colony && x.Now == Stance.Rival));

        /// <summary>Tenta pegar parte da carga de um rival. Quem sorteia é o computador dele, onde a carga está.</summary>
        public string Raid(ulong player, Route r)
        {
            var p = With(player); if (p == null) return L.T("Sem contato com essa colônia.");
            if (Now(p.Colony) != Stance.Rival) return L.T("Só se intercepta carga de rival.");
            if (RaidWait > 0) return L.T("Seus piratas ainda estão se escondendo.");
            if (p.Mismatch) return MismatchText;
            RaidWait = RaidEvery; Post(p.Colony, "raid", r.Id.ToString()); p.Routes.Remove(r); Changed(); return null;
        }

        void OnRaid(Partner p, Letter l)
        {
            ulong.TryParse(l[0], out ulong id); var d = Deals.FirstOrDefault(x => x.Id == id);
            var ship = d != null || Now(p.Colony) != Stance.Rival ? null : Ships(p.Colony).Find(x => x.Id == id);
            if (ship != null)
            {
                ulong n = Dice(ship.Luck + "|" + p.Colony); int share = n % 100 < 45 ? 30 + (int)(n / 100 % 21) : 0;
                Boarded?.Invoke(ship, p, share); Post(p.Colony, "raided", share > 0 ? "wait" : "safe"); Changed(); return;
            }
            if (d == null || Now(p.Colony) != Stance.Rival || !Exposed(d, p.Colony) || d.Colony == p.Colony) { Post(p.Colony, "raided", "late"); return; }
            // O número da carga decide a sorte: carregar um save antigo não muda o resultado.
            ulong h = Dice(d.Id + "|" + p.Colony);
            d.Raided = true; var loot = new List<Good>();
            if (h % 100 < (d.Escort ? 5UL : 45UL))
            {
                float share = 0.3f + h / 100 % 21 / 100f;
                foreach (var g in d.Get.ToList())
                {
                    float n = (float)Math.Floor(g.Amount * share); if (n < 1) continue;
                    int germs = (int)(g.Germs * (n / g.Amount)); loot.Add(new Good { Tag = g.Tag, Amount = n, Temp = g.Temp, Rot = g.Rot, Germ = g.Germ, Germs = germs }); g.Amount -= n; g.Germs -= germs;
                }
                loot = Together(loot);
            }
            if (loot.Count > 0) { d.Lost = loot.Select(g => Slice(g, g.Amount)).ToList(); Lose(p.Colony, loot, d.Id); }
            else Post(p.Colony, "raided", "safe");
            Changed(); Raided?.Invoke(d, p, loot);
        }

        static ulong Dice(string s) { ulong h = 14695981039346656037; foreach (char c in s) h = unchecked((h ^ c) * 1099511628211); return h ^ h >> 32; }

        /// <summary>Os foguetes daqui voltando para casa com carga. O jogo é que sabe.</summary>
        public Func<List<Route>> Flights = () => new List<Route>();
        List<Route> Ships(ulong thief) => Flights().Where(f => !Deals.Any(x => x.Way == 4 && x.Mine && x.Id == Theft(Dice(f.Luck), thief))).ToList();
        /// <summary>Tentaram pegar a carga de um foguete. O valor é quanto levam quando ele pousar, em cem; zero, resistiu.</summary>
        public event Action<Route, Partner, int> Boarded;

        static ulong Theft(ulong source, ulong thief) => Dice("roubo|" + source + "|" + thief);
        static Good Slice(Good g, float n) => new Good { Tag = g.Tag, Amount = n, Temp = g.Temp, Rot = g.Rot, Germ = g.Germ, Germs = g.Amount <= 0 ? 0 : (int)(g.Germs * (n / g.Amount)), Data = g.Data };

        /// <summary>
        /// Passa ao pirata o que saiu de uma carga. O número do roubo vem da carga e do ladrão: num save antigo, é o mesmo roubo, e não outro.
        /// Devolve o que sai de verdade: se o pirata já tem a parte dele, só o que eu ainda devia.
        /// </summary>
        public List<Good> Lose(ulong colony, List<Good> loot, ulong source)
        {
            ulong id = Theft(source, colony); var old = Deals.Find(x => x.Id == id && x.Colony == colony);
            if (old != null && old.State != DealState.Ended)
            {
                var due = new List<Good>(); if (old.Owing == null) return due;
                foreach (var g in loot) foreach (var o in old.Owing.Where(o => o.Tag == g.Tag)) { float n = Math.Min(o.Amount, g.Amount); if (n > 0) { due.Add(Slice(g, n)); o.Amount -= n; } }
                old.Owing = Left(old.Owing.Where(o => o.Amount > 0.001f).ToList()); Changed(); return due;
            }
            var x2 = new Deal { Id = old == null ? id : newId(), Colony = colony, With = TieWith(colony).With, Mine = true, Give = loot, Way = 4, Source = source }; Deals.Add(x2); Changed();
            var p = OfColony(colony); if (p != null) SendOffer(p, x2);
            return loot;
        }
        /// <summary>Quem já roubou esta viagem, num save que eu carreguei depois, e ainda não teve a parte descontada. Zero: ninguém.</summary>
        public ulong Thief(string luck) { ulong source = Dice(luck); return Deals.Find(x => x.Way == 4 && x.Mine && x.Source == source && x.Owing != null)?.Colony ?? 0; }
        public List<Good> Lose(ulong colony, List<Good> loot, string luck) => Lose(colony, loot, Dice(luck));

        /// <summary>Cobra o que um save antigo ainda tem e o pirata já levou: da própria carga, se ela ainda está no caminho, ou da doca, assim que houver.</summary>
        void Collect(Deal t)
        {
            if (t.Owing == null) return; float was = t.Owing.Sum(g => g.Amount);
            var from = Deals.Find(x => x.Id == t.Source && x.Way == 0 && x.State == DealState.Shipping && !x.Held);
            foreach (var g in t.Owing)
            {
                if (from != null) foreach (var h in from.Get.Where(h => h.Tag == g.Tag).ToList())
                {
                    float n = Math.Min(g.Amount, h.Amount); if (n <= 0) continue;
                    var cut = Slice(h, n); h.Amount -= n; h.Germs -= cut.Germs; g.Amount -= n; from.Raided = true; from.Lost = Together((from.Lost ?? new List<Good>()).Concat(new[] { cut }));
                }
                float pay = Math.Min(g.Amount, Free(g.Tag)); if (pay <= 0.001f) continue;
                var paid = stock.Take(new List<Good> { new Good { Tag = g.Tag, Amount = pay } }); if (paid != null) g.Amount -= paid.Sum(x => x.Amount);
            }
            from?.Get.RemoveAll(g => g.Amount <= 0.001f); t.Owing = Left(t.Owing.Where(g => g.Amount > 0.001f).ToList());
            if (t.Owing == null || was - t.Owing.Sum(g => g.Amount) > 0.001f) Changed();
        }

        // ---- no resumo e no save ----

        void WriteNear(BinaryWriter w, Partner p, bool online)
        {
            var t = p == null ? null : Ties.Find(x => x.Colony == p.Colony); w.Write((byte)(t?.Mine ?? Stance.Neutral)); w.Write((byte)(t?.Next ?? Stance.Neutral)); w.Write(t != null && t.Closed); w.Write(p != null && Ties.Any(x => x.Colony != p.Colony && x.Now == Stance.Rival));
            w.Write(MyBid?.Id ?? 0); w.Write(MyBid?.Amount ?? 0);
            bool lot = Judging && block != null && online; w.Write(lot); if (lot) WriteAuction(w, block);
            w.Write((byte)(Judging ? results.Count : 0)); if (Judging) foreach (var r in results) { w.Write(r.Key); w.Write(r.Value); }
            w.Write(Utc()); w.Write((byte)Flags.Count); foreach (var f in Flags) WriteFlag(w, f);
            var routes = t == null || t.Now != Stance.Rival ? new List<Route>() : Deals.Where(d => d.Colony != p.Colony && Exposed(d, p.Colony)).Select(d => new Route { Id = d.Id, From = d.With, Tag = d.Get.OrderByDescending(g => g.Amount).First().Tag, Escort = d.Escort }).Concat(Ships(p.Colony)).Take(MaxRoutes).ToList();
            w.Write((byte)routes.Count); foreach (var d in routes) { w.Write(d.Id); w.Write(d.From); w.Write(d.Tag); w.Write(d.Escort); }
        }

        void ReadNear(Partner p, string name, BinaryReader r, bool online)
        {
            Stance A(byte b) => b > 2 ? Stance.Neutral : (Stance)b;
            var theirs = A(r.ReadByte()); var next = A(r.ReadByte()); bool closed = r.ReadBoolean(); p.Hunted = r.ReadBoolean();
            p.BidId = r.ReadUInt64(); p.BidAmount = r.ReadSingle(); if (!(p.BidAmount >= 0 && p.BidAmount <= MaxAmount)) p.BidAmount = 0;
            var lot = r.ReadBoolean() ? ReadAuction(r) : null; if (lot != null && (!Valid(new List<Good> { lot.Lot }) || !stock.Tradable(lot.Ask) || !(lot.Least > 0 && lot.Least <= MaxAmount) || !(lot.Left <= 12000) || !(lot.Lot.Temp > 0 && lot.Lot.Temp < 10000))) lot = null;
            var said = new List<KeyValuePair<ulong, ulong>>(); for (int n = r.ReadByte(); n > 0; n--) said.Add(new KeyValuePair<ulong, ulong>(r.ReadUInt64(), r.ReadUInt64()));
            double utc = r.ReadDouble(); if (p.Player == Judge && Math.Abs(utc) < 1e11) skew = utc - Utc(); var flags = new List<Flag>(); for (int n = r.ReadByte(); n > 0; n--) { var f = ReadFlag(r); if (f.Colony != 0 && f.Time >= 0 && (f.Toll == null || Valid(new List<Good> { f.Toll }))) flags.Add(f); }
            var routes = new List<Route>(); for (int n = r.ReadByte(); n > 0; n--) { var x = new Route { Id = r.ReadUInt64(), From = Codec.Clip(r.ReadString(), Codec.MaxName), Tag = Codec.Clip(r.ReadString(), 80), Escort = r.ReadBoolean() }; if (stock.Tradable(x.Tag)) routes.Add(x); }
            if (!routes.Select(x => x.Id).SequenceEqual(p.Routes.Select(x => x.Id))) { p.Routes = routes; Version++; }
            Hear(p, name, theirs, next, closed); Merge(p, flags);
            if (p.Player != Judge || Judging) { p.Lot = null; return; }
            if (lot?.Id != p.Lot?.Id) Version++; p.Lot = lot; if (lot != null) Announce(lot); Hammer(said);
        }

        static void WriteAuction(BinaryWriter w, Auction a) { w.Write(a.Id); WriteGoods(w, new List<Good> { a.Lot }); w.Write(a.Ask); w.Write(a.Least); w.Write(a.Left); }
        static Auction ReadAuction(BinaryReader r) { var a = new Auction { Id = r.ReadUInt64() }; var l = ReadGoods(r); a.Lot = l.Count == 1 ? l[0] : new Good(); a.Ask = Codec.Clip(r.ReadString(), 80); a.Least = r.ReadSingle(); a.Left = r.ReadDouble(); return a; }
        static void WriteFlag(BinaryWriter w, Flag f) { w.Write(f.Dest); w.Write(f.Colony); w.Write(f.Name); w.Write(f.Time); w.Write(f.Mark); w.Write(f.Toll != null); if (f.Toll != null) { w.Write(f.Toll.Tag); w.Write(f.Toll.Amount); } }
        static Flag ReadFlag(BinaryReader r) { var f = new Flag { Dest = r.ReadInt32(), Colony = r.ReadUInt64(), Name = Codec.Clip(r.ReadString(), Codec.MaxName), Time = r.ReadDouble(), Mark = r.ReadUInt32() }; if (r.ReadBoolean()) f.Toll = new Good { Tag = Codec.Clip(r.ReadString(), 80), Amount = r.ReadSingle() }; return f; }

        void SaveNear(BinaryWriter w)
        {
            w.Write(Ties.Count); foreach (var t in Ties) { w.Write(t.Colony); w.Write(t.With); w.Write((byte)t.Mine); w.Write((byte)t.Next); w.Write((byte)t.Theirs); w.Write((byte)t.TheirNext); w.Write(t.Left); w.Write(t.Closed); }
            w.Write(block != null); if (block != null) WriteAuction(w, block); w.Write(nextLot); w.Write(announced);
            w.Write(results.Count); foreach (var r in results) { w.Write(r.Key); w.Write(r.Value); }
            w.Write(MyBid != null); if (MyBid != null) { w.Write(MyBid.Id); WriteGoods(w, MyBid.Goods); WriteGoods(w, new List<Good> { MyBid.Lot }); w.Write(MyBid.Left); }
            w.Write(Flags.Count); foreach (var f in Flags) WriteFlag(w, f); w.Write(RaidWait);
        }

        void LoadNear(BinaryReader r)
        {
            for (int n = r.ReadInt32(); n > 0; n--) Ties.Add(new Tie { Colony = r.ReadUInt64(), With = r.ReadString(), Mine = (Stance)r.ReadByte(), Next = (Stance)r.ReadByte(), Theirs = (Stance)r.ReadByte(), TheirNext = (Stance)r.ReadByte(), Left = r.ReadDouble(), Closed = r.ReadBoolean() });
            if (r.ReadBoolean()) block = ReadAuction(r); nextLot = r.ReadDouble(); announced = r.ReadUInt64();
            for (int n = r.ReadInt32(); n > 0; n--) results.Add(new KeyValuePair<ulong, ulong>(r.ReadUInt64(), r.ReadUInt64()));
            if (r.ReadBoolean()) MyBid = new Bid { Id = r.ReadUInt64(), Goods = ReadGoods(r), Lot = ReadGoods(r)[0], Left = r.ReadDouble() };
            for (int n = r.ReadInt32(); n > 0; n--) Flags.Add(ReadFlag(r)); RaidWait = r.ReadDouble();
        }

        void ClearNear() { Ties.Clear(); block = null; nextLot = 3000; announced = 0; results.Clear(); MyBid = null; Flags.Clear(); RaidWait = 0; }
    }
}
