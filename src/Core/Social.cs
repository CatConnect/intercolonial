using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Intercolonial.Core
{
    /// <summary>Um recado entre colônias: fofoca, convite, notícia. Fica guardado até chegar, e chega uma vez só.</summary>
    public sealed class Letter
    {
        public ulong Id, Colony;
        public string Kind = "";
        public string[] Text = new string[0];
        public string this[int i] => i < Text.Length ? Text[i] : "";
    }

    /// <summary>Levou agora, paga depois.</summary>
    public sealed class Debt
    {
        /// <summary>O número da troca que começou a dívida.</summary>
        public ulong Id, Colony;
        public string With = "";
        /// <summary>Quem deve sou eu.</summary>
        public bool Mine;
        public List<Good> Goods = new List<Good>();
        /// <summary>Tempo de jogo até vencer. Só corre com as duas em contato: ninguém fica devendo enquanto dorme.</summary>
        public double Left;
        public bool Late;
    }

    public enum DebtEvent { Late, Paid, Forgiven }

    /// <summary>Uma aposta sobre o que vai acontecer numa das colônias. Quem confere é a própria colônia.</summary>
    public sealed class Bet
    {
        /// <summary>"dead": alguém morre. "wet": alguém não chega ao banheiro. "break": alguém perde a cabeça. "rocket": um foguete decola.</summary>
        public string About = "";
        public static readonly string[] Kinds = { "dead", "wet", "break", "rocket" };
        /// <summary>O duplicante de que se fala, ou zero para qualquer um.</summary>
        public ulong Who; public string Name = "";
        /// <summary>É sobre a minha colônia.</summary>
        public bool Here;
        /// <summary>Eu digo que acontece.</summary>
        public bool Yes;
        public int Cycles = 1;
        public const int MaxCycles = 50;
        internal Bet Turned() => new Bet { About = About, Who = Who, Name = Name, Here = !Here, Yes = !Yes, Cycles = Cycles };
    }

    /// <summary>Um duplicante de outra colônia que já falou no rádio daqui.</summary>
    public sealed class Voice
    {
        public ulong Uid; public string Name = "";
        /// <summary>Está respondendo a quem chamou.</summary>
        public bool Reply;
        /// <summary>No que ele é melhor, e quanto. Para a aula pelo rádio.</summary>
        public string Skill = ""; public int Level;
        /// <summary>A aparência, pelo nome que o jogo dá a ela.</summary>
        public string Face = "";
    }

    public sealed partial class Trading
    {
        const int MaxLetters = 60, MaxText = 200, MaxTexts = 14;
        public const int MaxDebts = 6, MaxDue = 30;

        public List<Letter> Outbox { get; } = new List<Letter>();
        /// <summary>Cartas que esperam uma resposta do jogador.</summary>
        public List<Letter> Inbox { get; } = new List<Letter>();
        readonly List<ulong> read = new List<ulong>();
        public List<Debt> Debts { get; } = new List<Debt>();
        /// <summary>Quem já se ouviu no rádio, por colônia.</summary>
        public Dictionary<ulong, List<Voice>> Known { get; } = new Dictionary<ulong, List<Voice>>();

        public event Action<Partner, Letter> Mailed;
        public event Action<DebtEvent, Debt> DebtNews;
        /// <summary>Esta colônia pode mesmo ser assunto dessa aposta? Quem morreu ou foi embora não pode.</summary>
        public Func<Bet, bool> Fair = _ => true;

        // ---- cartas ----

        public void Post(ulong colony, string kind, params string[] text)
        {
            if (colony == 0) return;
            Outbox.Add(new Letter { Id = newId(), Colony = colony, Kind = kind, Text = text.Take(MaxTexts).Select(t => Codec.Clip(t, MaxText)).ToArray() });
            // Quem sumiu para sempre não pode encher o save: as cartas mais velhas dele se perdem.
            var all = Outbox.Where(l => l.Colony == colony).ToList();
            foreach (var old in all.Take(all.Count - MaxLetters)) Outbox.Remove(old);
            nextSync = 0; Version++;
        }

        /// <summary>Para todas as colônias com quem se fala agora.</summary>
        public void PostAll(string kind, params string[] text) { foreach (var p in partners.Values.Where(p => p.Ready).Select(p => p.Colony).Distinct().ToList()) Post(p, kind, text); }

        void SendMail(Partner p)
        {
            if (!p.Online) return;
            foreach (var l in Outbox.Where(l => l.Colony == p.Colony).Take(8))
                send(p.Player, Pack(Kind.Mail, p.Colony, w => { w.Write(l.Id); w.Write(l.Kind); w.Write((byte)l.Text.Length); foreach (var t in l.Text) w.Write(t); }));
        }

        void OnMail(Partner p, ulong id, BinaryReader r)
        {
            if (!powered) return; // sem energia, ninguém ouve: ela vem de novo
            var l = new Letter { Id = id, Colony = p.Colony, Kind = Codec.Clip(r.ReadString(), 20) };
            int n = r.ReadByte(); if (n > MaxTexts) return;
            l.Text = new string[n]; for (int i = 0; i < n; i++) l.Text[i] = Codec.Clip(r.ReadString(), MaxText);
            send(p.Player, Pack(Kind.MailAck, p.Colony, w => w.Write(id)));
            if (read.Contains(id)) return;
            read.Add(id); if (read.Count > 600) read.RemoveAt(0);
            Version++;
            if (l.Kind == "raided" && l[0] == "late") RaidWait = 0; // a lista estava velha: não conta como tentativa
            if (l.Kind == "forgive")
            {
                var debt = ulong.TryParse(l[0], out ulong which) ? Debts.FirstOrDefault(x => x.Id == which && x.Colony == p.Colony && x.Mine) : null;
                if (debt != null) { Debts.Remove(debt); DebtNews?.Invoke(DebtEvent.Forgiven, debt); }
                return;
            }
            if (l.Kind == "raid") { OnRaid(p, l); return; }
            Mailed?.Invoke(p, l);
        }

        /// <summary>Guarda uma carta que pede resposta. Uma de cada tipo por colônia: a nova substitui.</summary>
        /// <returns>A que foi substituída, ou null.</returns>
        public Letter Await(Letter l) { var old = Inbox.Find(x => x.Colony == l.Colony && x.Kind == l.Kind); Inbox.Remove(old); Inbox.Add(l); if (Inbox.Count > 20) Inbox.RemoveAt(0); Version++; return old; }
        public void Answered(Letter l) { if (Inbox.Remove(l)) Version++; }

        // ---- vozes no rádio ----

        /// <summary>Um duplicante daqui falou no rádio. Para uma colônia, ou para todas se for zero.</summary>
        public void Hail(ulong player, Voice v)
        {
            foreach (var p in partners.Values.Where(p => p.Ready && p.Online && (player == 0 || p.Player == player)).ToList())
                send(p.Player, Pack(Kind.Hail, p.Colony, w => { w.Write(v.Uid); w.Write(Codec.Clip(v.Name, Codec.MaxName)); w.Write(v.Reply); w.Write(Codec.Clip(v.Skill, 40)); w.Write(v.Level); w.Write(Codec.Clip(v.Face, 40)); }));
        }

        void OnHail(Partner p, ulong uid, BinaryReader r)
        {
            var v = new Voice { Uid = uid, Name = Codec.Clip(r.ReadString(), Codec.MaxName), Reply = r.ReadBoolean(), Skill = Codec.Clip(r.ReadString(), 40), Level = r.ReadInt32(), Face = Codec.Clip(r.ReadString(), 40) };
            if (!p.Online || uid == 0) return;
            Meet(p.Colony, v); Hailed?.Invoke(p, v);
        }

        public void Meet(ulong colony, Voice v)
        {
            if (!Known.TryGetValue(colony, out var l)) Known[colony] = l = new List<Voice>();
            l.RemoveAll(x => x.Uid == v.Uid); l.Add(v); if (l.Count > 30) l.RemoveAt(0);
        }

        /// <summary>Não existe mais naquela colônia: morreu ou mudou.</summary>
        public void Forget(ulong colony, ulong uid) { if (Known.TryGetValue(colony, out var l)) l.RemoveAll(x => x.Uid == uid); }

        // ---- fiado ----

        /// <summary>Uma parte vai agora, a outra depois de alguns ciclos.</summary>
        /// <param name="iPayLater">Eu levo agora e fico devendo. Falso: eu entrego agora e o outro me deve.</param>
        public string Credit(ulong player, string name, List<Good> now, List<Good> later, bool iPayLater, int cycles)
        {
            var p = With(player);
            if (now.Count == 0 || later.Count == 0) return L.T("Fiado precisa dos dois lados: o que vai agora e o que paga depois.");
            if (!Valid(now) || !Valid(later)) return L.T("No máximo {0} itens de cada lado.", MaxKinds);
            if (now.Concat(later).Any(g => stock.Sort(g.Tag) >= 3)) return L.T("Cada obra é única: não dá para comprar fiado.");
            if (p != null && NoDock(later, iPayLater ? p.Docks : stock.Docks, !iPayLater) is string no) return no;
            if (Debts.Count(d => d.Colony == p?.Colony) >= MaxDebts) return L.T("Já há fiado demais entre vocês. Paguem algum antes.");
            return Place(p, new Deal { Give = iPayLater ? new List<Good>() : now, Get = iPayLater ? now : new List<Good>(), Promise = later, Due = Math.Max(1, Math.Min(MaxDue, cycles)) }, name);
        }

        public string Pay(Debt d)
        {
            var p = OfColony(d.Colony);
            if (!d.Mine || !Debts.Contains(d) || Deals.Any(x => x.Pays == d.Id && x.State != DealState.Ended)) return null; // já está a caminho
            return Place(p, new Deal { Give = Copy(d.Goods), Pays = d.Id }, d.With);
        }

        public void Forgive(Debt d)
        {
            if (d.Mine || !Debts.Remove(d)) return;
            Post(d.Colony, "forgive", d.Id.ToString()); Changed();
        }

        void RunDebts(double dt)
        {
            foreach (var d in Debts)
            {
                var p = OfColony(d.Colony); if (p == null || !p.Online || p.Mismatch) continue; // sem ter como pagar, o prazo espera
                bool was = d.Left > 0; d.Left -= dt;
                if (was && d.Left <= 0 && !d.Late) { d.Late = true; late.Add(d); }
            }
            foreach (var d in late) { Version++; DebtNews?.Invoke(DebtEvent.Late, d); }
            late.Clear();
        }
        readonly List<Debt> late = new List<Debt>();

        /// <summary>Uma troca que mexe em dívida acabou de fechar.</summary>
        void Owe(Deal d)
        {
            if (d.Promise != null && !Debts.Any(x => x.Id == d.Id) && !Deals.Any(x => x.Pays == d.Id && x.Closed))
                Debts.Add(new Debt { Id = d.Id, Colony = d.Colony, With = d.With, Mine = d.Owes, Goods = d.Promise, Left = d.Due * 600.0 });
            var paid = d.Pays == 0 ? null : Debts.FirstOrDefault(x => x.Id == d.Pays && x.Colony == d.Colony);
            if (paid != null) { Debts.Remove(paid); DebtNews?.Invoke(DebtEvent.Paid, paid); }
        }

        // ---- aposta ----

        /// <summary>Cada um separa o que arrisca. A mercadoria sai das docas e fica guardada até se saber quem acertou.</summary>
        public string Wager(ulong player, string name, List<Good> stake, List<Good> theirs, Bet bet)
        {
            if (stake.Count == 0 || theirs.Count == 0) return L.T("Aposta precisa dos dois lados: o que você arrisca e o que o outro arrisca.");
            if (!Proper(bet) || bet.Here && !Fair(bet)) return L.T("Essa aposta não vale mais.");
            if (!Valid(stake) || !Valid(theirs)) return L.T("No máximo {0} itens de cada lado.", MaxKinds);
            return Place(With(player), new Deal { Give = stake, Get = theirs, Bet = bet }, name);
        }

        static bool Proper(Bet b) => Bet.Kinds.Contains(b.About) && b.Cycles >= 1 && b.Cycles <= Bet.MaxCycles;

        /// <summary>Aconteceu nesta colônia: quem apostou nisso acertou.</summary>
        public void Witness(string about, ulong who)
        {
            foreach (var d in Deals.Where(d => d.Held && d.Bet.Here && d.Bet.About == about && (d.Bet.Who == 0 || d.Bet.Who == who)).ToList()) Resolve(d, 1);
            // Já aceitei e espero a confirmação: o que acontece agora também conta.
            foreach (var d in Deals.Where(d => d.State == DealState.Accepted && d.Bet != null && d.Bet.Here && d.Bet.About == about && (d.Bet.Who == 0 || d.Bet.Who == who))) d.Early = true;
            if (about == "dead") Unfair();
        }

        /// <summary>O duplicante mudou de colônia: sem ele, a aposta não tem mais dono da verdade.</summary>
        public void Void(ulong who) { foreach (var d in Deals.Where(d => d.Held && d.Bet.Here && d.Bet.Who == who).ToList()) Resolve(d, 3); Unfair(); }

        /// <summary>Propostas de aposta sobre quem não está mais aqui não valem mais.</summary>
        void Unfair() { foreach (var d in Deals.Where(d => d.State == DealState.Open && d.Bet != null && d.Bet.Here && !Fair(d.Bet)).ToList()) Refuse(d); }

        /// <param name="result">1: aconteceu. 2: não aconteceu. 3: anulada. 4: desisti de esperar por quem confere.</param>
        void Resolve(Deal d, int result)
        {
            d.Result = result; bool won = d.Won;
            if (result >= 3 || won) d.Rest = Left(stock.Return(d.Give) ?? new List<Good>()); // o que eu arrisquei volta
            if (won) { d.State = DealState.Shipping; d.Total = d.Left = stock.TravelTime; }
            else { d.State = DealState.Done; d.Left = d.Total = 0; }
            Changed();
            Happened?.Invoke(result >= 3 ? TradeEvent.BetVoid : won ? TradeEvent.BetWon : TradeEvent.BetLost, d);
        }

        // ---- rede e save ----

        static void WriteExtra(BinaryWriter w, Deal d)
        {
            w.Write(d.Promise != null); if (d.Promise != null) { WriteGoods(w, d.Promise); w.Write(d.Due); w.Write(d.Owes); }
            w.Write(d.Pays); w.Write(d.Way); w.Write(d.Escort); w.Write(d.Source);
            w.Write(d.Bet != null); if (d.Bet != null) { w.Write(d.Bet.About); w.Write(d.Bet.Who); w.Write(d.Bet.Name); w.Write(d.Bet.Here); w.Write(d.Bet.Yes); w.Write(d.Bet.Cycles); }
        }

        /// <param name="turn">Veio da outra colônia: o ponto de vista é o contrário.</param>
        static void ReadExtra(BinaryReader r, Deal d, bool turn)
        {
            if (r.ReadBoolean()) { d.Promise = ReadGoods(r); d.Due = r.ReadInt32(); d.Owes = r.ReadBoolean() != turn; }
            d.Pays = r.ReadUInt64(); d.Way = r.ReadByte(); d.Escort = r.ReadBoolean(); d.Source = r.ReadUInt64();
            if (r.ReadBoolean()) { var b = new Bet { About = Codec.Clip(r.ReadString(), 20), Who = r.ReadUInt64(), Name = Codec.Clip(r.ReadString(), Codec.MaxName), Here = r.ReadBoolean(), Yes = r.ReadBoolean(), Cycles = r.ReadInt32() }; d.Bet = turn ? b.Turned() : b; }
        }

        /// <summary>O fiado, o pagamento ou a aposta que veio na proposta fazem sentido?</summary>
        bool ExtraOk(Deal d)
        {
            bool plain = d.Repeat == 1 && d.Contract == 0 && d.Request == 0 && d.Pays == 0 && d.Bet == null && d.Give.Count == 0;
            if (d.Way == 5) return plain && d.Get.Count == 0 && d.Promise != null && !d.Owes && d.Due == 10 && Valid(d.Promise);
            if (d.Way != 0) return d.Way == 4 && plain && d.Promise == null;
            if (d.Give.Count + d.Get.Count == 0) return false;
            if (d.Promise != null && (d.Due < 1 || d.Due > MaxDue || d.Promise.Count == 0 || !Valid(d.Promise) || d.Give.Count > 0 == d.Get.Count > 0 || d.Owes != d.Get.Count > 0)) return false;
            if (d.Bet != null && (!Proper(d.Bet) || d.Promise != null || d.Give.Count == 0 || d.Get.Count == 0 || d.Bet.Here && !Fair(d.Bet))) return false;
            return (d.Promise == null && d.Bet == null && d.Pays == 0) || d.Repeat == 1 && d.Contract == 0 && d.Request == 0 && !d.Surprise;
        }

        /// <summary>O prazo passou há muito e a colônia que confere não apareceu mais: dá para pegar de volta o que se arriscou.</summary>
        public bool Stranded(Deal d) => d.Held && !d.Bet.Here && d.Left < -6000 && OfColony(d.Colony) == null;
        public void Reclaim(Deal d) { if (Stranded(d)) Resolve(d, 4); }

        /// <summary>Peguei de volta, e agora quem confere contou o resultado: vale o dele.</summary>
        void Late(Deal d, int result)
        {
            d.Result = result; if (result == 3) { Changed(); return; }
            if (d.Won) { d.State = DealState.Shipping; d.Total = d.Left = stock.TravelTime; }
            else
            {
                // O outro já recebeu a minha parte: sai da doca agora, até onde houver.
                var paid = new List<Good>();
                foreach (var g in d.Give) { float n = Math.Min(g.Amount, Free(g.Tag)); if (n > 0.001f) paid.AddRange(stock.Take(new List<Good> { new Good { Tag = g.Tag, Amount = n } }) ?? new List<Good>()); }
                d.Give = paid;
            }
            Changed(); Happened?.Invoke(d.Won ? TradeEvent.BetWon : TradeEvent.BetLost, d);
        }

        /// <summary>Todas as colônias com quem já se falou, mesmo as que não estão agora.</summary>
        public IEnumerable<ulong> Heard => partners.Values.Where(p => p.Ready).Select(p => p.Colony).Union(Known.Keys).ToList();

        void SaveSocial(BinaryWriter w)
        {
            foreach (var box in new[] { Outbox, Inbox }) { w.Write(box.Count); foreach (var l in box) { w.Write(l.Id); w.Write(l.Colony); w.Write(l.Kind); w.Write((byte)l.Text.Length); foreach (var t in l.Text) w.Write(t); } }
            w.Write(read.Count); foreach (var id in read) w.Write(id);
            w.Write(Debts.Count); foreach (var d in Debts) { w.Write(d.Id); w.Write(d.Colony); w.Write(d.With); w.Write(d.Mine); WriteGoods(w, d.Goods); w.Write(d.Left); w.Write(d.Late); }
            w.Write(Known.Count); foreach (var k in Known) { w.Write(k.Key); w.Write(k.Value.Count); foreach (var v in k.Value) { w.Write(v.Uid); w.Write(v.Name); w.Write(v.Face); } }
            w.Write(gone.Count); foreach (var t in gone) w.Write(t);
            SaveNear(w); w.Write(dowry != null); if (dowry != null) WriteRequest(w, dowry);
        }

        void ClearSocial() { Outbox.Clear(); Inbox.Clear(); read.Clear(); Debts.Clear(); Known.Clear(); ClearNear(); }

        void LoadSocial(BinaryReader r)
        {
            foreach (var box in new[] { Outbox, Inbox })
                for (int n = r.ReadInt32(); n > 0; n--) { var l = new Letter { Id = r.ReadUInt64(), Colony = r.ReadUInt64(), Kind = r.ReadString(), Text = new string[r.ReadByte()] }; for (int i = 0; i < l.Text.Length; i++) l.Text[i] = r.ReadString(); box.Add(l); }
            for (int n = r.ReadInt32(); n > 0; n--) read.Add(r.ReadUInt64());
            for (int n = r.ReadInt32(); n > 0; n--) Debts.Add(new Debt { Id = r.ReadUInt64(), Colony = r.ReadUInt64(), With = r.ReadString(), Mine = r.ReadBoolean(), Goods = ReadGoods(r), Left = r.ReadDouble(), Late = r.ReadBoolean() });
            for (int n = r.ReadInt32(); n > 0; n--) { var l = Known[r.ReadUInt64()] = new List<Voice>(); for (int k = r.ReadInt32(); k > 0; k--) l.Add(new Voice { Uid = r.ReadUInt64(), Name = r.ReadString(), Face = r.ReadString() }); }
            for (int n = r.ReadInt32(); n > 0; n--) gone.Add(r.ReadString());
            LoadNear(r); if (r.ReadBoolean()) dowry = ReadRequest(r);
        }
    }
}
