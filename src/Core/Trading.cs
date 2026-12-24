using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace Intercolonial.Core
{
    /// <summary>Um tipo de mercadoria. Temperatura, germes e frescor só valem depois que o item saiu da doca.</summary>
    public sealed class Good
    {
        public string Tag = "";
        /// <summary>Quilos para materiais; unidades para comida, sementes e remédios.</summary>
        public float Amount;
        public float Temp;
        public float Rot = -1;
        public string Germ = "";
        public int Germs;
    }

    /// <summary>
    /// Open: proposta sem resposta. Accepted: eu aceitei, minha carga já saiu da doca e falta a confirmação de quem propôs.
    /// Shipping: fechada, a carga do outro está vindo. Done: chegou. Ended: não aconteceu.
    /// </summary>
    public enum DealState : byte { Open, Accepted, Shipping, Done, Ended }

    public sealed class Deal
    {
        public ulong Id, Colony;
        public string With = "";
        public bool Mine;
        public DealState State;
        public List<Good> Give = new List<Good>(), Get = new List<Good>();
        public double Left, Total;
        public bool Closed => State == DealState.Shipping || State == DealState.Done;
        internal bool Bound => Closed || State == DealState.Accepted;
    }

    /// <summary>O que a colônia tem de verdade. No jogo são as docas; nos testes, um dicionário.</summary>
    public interface IStock
    {
        float Count(string tag);
        List<Good> Shelf();
        /// <summary>Tira tudo da lista, ou nada: devolve null se faltar.</summary>
        List<Good> Take(List<Good> wanted);
        void Put(List<Good> goods);
        bool Tradable(string tag);
        double TravelTime { get; }
    }

    public enum TradeEvent { Offered, Closed, Refused, Withdrawn, Failed, Arrived }

    /// <summary>O que se sabe de outra colônia da sala.</summary>
    public sealed class Partner
    {
        public ulong Player, Colony;
        public List<Good> Shelf = new List<Good>();
        /// <summary>Os dois saves contam histórias diferentes: alguém voltou para antes de uma troca fechada.</summary>
        public bool Mismatch;
        /// <summary>A central dele está ligada.</summary>
        public bool Online;
    }

    /// <summary>
    /// Regras da troca, sem depender do jogo. Quem propôs decide: quem aceita tira a própria carga da doca e avisa;
    /// quem propôs tira a dele e confirma. Toda mensagem pode se perder ou repetir: o resumo periódico (Sync) reenvia o que faltar.
    /// </summary>
    public sealed class Trading
    {
        public const int MaxKinds = 4, MaxOpen = 6;
        public const float MaxAmount = 20000f;
        const int Keep = 300, Compare = 40, MaxShelf = 80;
        const double SyncEvery = 3;
        enum Kind : byte { Sync = 1, Offer, Accept, Commit, Cancel }

        readonly IStock stock;
        readonly Action<ulong, byte[]> send;
        readonly Func<ulong> newId;
        readonly Dictionary<ulong, Partner> partners = new Dictionary<ulong, Partner>();
        double nextSync;

        public ulong Colony { get; private set; }
        public List<Deal> Deals { get; } = new List<Deal>();
        public int Version { get; private set; }
        public event Action<TradeEvent, Deal> Happened;

        public Trading(ulong colony, IStock stock, Action<ulong, byte[]> send, Func<ulong> newId)
        {
            Colony = colony; this.stock = stock; this.send = send; this.newId = newId;
        }

        public Partner With(ulong player) => partners.TryGetValue(player, out var p) ? p : null;
        Partner OfColony(ulong colony) => partners.Values.FirstOrDefault(p => p.Colony == colony);

        /// <summary>Quem joga nessa colônia agora, ou 0.</summary>
        public ulong PlayerOf(ulong colony) => OfColony(colony)?.Player ?? 0;

        /// <summary>O que ainda posso prometer: a doca menos o que já está em propostas minhas.</summary>
        public float Free(string tag) => stock.Count(tag) - Deals.Where(d => d.Mine && d.State == DealState.Open).SelectMany(d => d.Give).Where(g => g.Tag == tag).Sum(g => g.Amount);

        // ---- decisões do jogador: devolvem null ou o motivo de não dar ----

        public string Propose(ulong player, string name, List<Good> give, List<Good> get)
        {
            var p = With(player);
            if (p == null) return "Sem contato com essa colônia.";
            if (p.Mismatch) return MismatchText;
            if (!p.Online) return OffText;
            if (give.Count + get.Count == 0) return "Escolha o que enviar ou receber.";
            if (!Valid(give) || !Valid(get)) return "No máximo " + MaxKinds + " itens de cada lado.";
            if (give.Any(g => get.Any(o => o.Tag == g.Tag))) return "O mesmo item está dos dois lados.";
            if (give.Any(g => Free(g.Tag) < g.Amount - 0.001f)) return "Falta mercadoria na sua doca.";
            if (Deals.Count(d => d.Mine && d.State == DealState.Open && d.Colony == p.Colony) >= MaxOpen) return "Já há propostas demais esperando resposta.";
            var deal = new Deal { Id = newId(), Colony = p.Colony, With = Codec.Clip(name, Codec.MaxName), Mine = true, Give = give, Get = get };
            Deals.Add(deal); Changed();
            SendOffer(p, deal);
            return null;
        }

        public string Accept(Deal d)
        {
            var p = OfColony(d.Colony);
            if (d.Mine || d.State != DealState.Open) return "Essa proposta não vale mais.";
            if (p == null) return "Sem contato com essa colônia.";
            if (p.Mismatch) return MismatchText;
            if (!p.Online) return OffText;
            if (d.Give.Any(g => Free(g.Tag) < g.Amount - 0.001f)) return "Falta mercadoria na sua doca.";
            var taken = stock.Take(d.Give);
            if (taken != null && !Same(d.Give, taken)) { stock.Put(taken); taken = null; }
            if (taken == null) return "Falta mercadoria na sua doca.";
            d.Give = taken; d.State = DealState.Accepted; Changed();
            SendGoods(p, Kind.Accept, d);
            return null;
        }

        public void Refuse(Deal d)
        {
            if (d.State != DealState.Open) return;
            End(d);
            var p = OfColony(d.Colony);
            if (p != null) SendCancel(p, d.Id, false);
        }

        const string OffText = "A central da outra colônia está sem energia.";
        public const string MismatchText = "Os saves não combinam: um dos dois voltou para antes de uma troca já fechada. Para voltar a negociar, o anfitrião carrega um save e os outros usam Continuar, na tela Multijogador.";

        // ---- andamento ----

        /// <param name="players">Jogadores da sala que estão numa colônia com central.</param>
        public void Pump(double now, ICollection<ulong> players, bool online)
        {
            foreach (var gone in partners.Keys.Where(k => !players.Contains(k)).ToList()) { partners.Remove(gone); Changed(); }
            if (now < nextSync && nextSync - now <= SyncEvery) return;
            nextSync = now + SyncEvery;
            foreach (var id in players) send(id, Summary(online));
        }

        /// <summary>Tempo de jogo passando nesta colônia.</summary>
        public void Travel(double dt)
        {
            foreach (var d in Deals.Where(d => d.State == DealState.Shipping).ToList())
                if ((d.Left -= dt) <= 0)
                {
                    d.State = DealState.Done; d.Left = 0; Changed();
                    stock.Put(d.Get);
                    Happened?.Invoke(TradeEvent.Arrived, d);
                }
        }

        void Changed()
        {
            Version++; nextSync = 0;
            // O histórico fica: é ele que mostra se os dois saves combinam.
            for (int over = Deals.Count(d => d.State == DealState.Ended) - 30; over > 0; over--) Deals.Remove(Deals.First(d => d.State == DealState.Ended));
            for (int over = Deals.Count(d => d.State == DealState.Done) - Keep; over > 0; over--) Deals.Remove(Deals.First(d => d.State == DealState.Done));
        }

        void End(Deal d) { d.State = DealState.Ended; Changed(); }

        void Close(Deal d, List<Good> incoming)
        {
            d.Get = incoming; d.State = DealState.Shipping; d.Total = d.Left = incoming.Count == 0 ? 0 : stock.TravelTime;
            if (incoming.Count == 0) d.State = DealState.Done; // presente: nada a receber
            Changed();
            Happened?.Invoke(TradeEvent.Closed, d);
        }

        /// <summary>A minha carga não vai mais: volta para a doca.</summary>
        void GiveBack(Deal d)
        {
            var goods = d.Give; End(d);
            stock.Put(goods);
            Happened?.Invoke(TradeEvent.Failed, d);
        }

        bool Valid(List<Good> l) => l.Count <= MaxKinds && l.Select(g => g.Tag).Distinct().Count() == l.Count
            && l.All(g => g.Amount > 0 && g.Amount <= MaxAmount && stock.Tradable(g.Tag));

        /// <summary>A carga que chegou pela rede é a combinada?</summary>
        static bool Same(List<Good> agreed, List<Good> sent) =>
            sent.All(g => g.Amount > 0 && g.Temp > 0 && g.Temp < 10000 && agreed.Any(a => a.Tag == g.Tag))
            && agreed.All(a => Math.Abs(sent.Where(g => g.Tag == a.Tag).Sum(g => (double)g.Amount) - a.Amount) < 0.01 + a.Amount * 0.0001);

        // ---- mensagens ----

        byte[] Pack(Kind k, ulong to, Action<BinaryWriter> body)
        {
            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms, Encoding.UTF8))
            {
                w.Write((byte)k); w.Write(Colony); w.Write(to); body(w); w.Flush();
                return ms.ToArray();
            }
        }

        byte[] Summary(bool online) => Pack(Kind.Sync, 0, w =>
        {
            var shelf = online ? stock.Shelf().Select(g => new Good { Tag = g.Tag, Amount = Free(g.Tag) }).Where(g => g.Amount > 0.001f).OrderByDescending(g => g.Amount).Take(MaxShelf).ToList() : new List<Good>();
            w.Write(online); WriteGoods(w, shelf);
            var list = Deals.Skip(Math.Max(0, Deals.Count - Keep)).ToList();
            w.Write((ushort)list.Count);
            foreach (var d in list) { w.Write(d.Id); w.Write(d.Colony); w.Write((byte)d.State); }
        });

        void SendOffer(Partner p, Deal d) => send(p.Player, Pack(Kind.Offer, p.Colony, w => { w.Write(d.Id); WriteGoods(w, d.Give); WriteGoods(w, d.Get); }));
        void SendGoods(Partner p, Kind k, Deal d) => send(p.Player, Pack(k, p.Colony, w => { w.Write(d.Id); WriteGoods(w, d.Give); }));
        void SendCancel(Partner p, ulong id, bool failed) => send(p.Player, Pack(Kind.Cancel, p.Colony, w => { w.Write(id); w.Write(failed); }));

        public void Receive(ulong player, string name, byte[] data)
        {
            try
            {
                using (var r = new BinaryReader(new MemoryStream(data), Encoding.UTF8))
                {
                    var kind = (Kind)r.ReadByte(); ulong from = r.ReadUInt64(), to = r.ReadUInt64();
                    if (from == 0 || from == Colony || kind != Kind.Sync && to != Colony) return;
                    if (kind == Kind.Sync) { ReadSummary(player, from, name, r); return; }
                    // Só se negocia depois de um resumo: antes dele não dá para saber se os saves combinam.
                    var p = With(player);
                    if (p == null || p.Colony != from) return;
                    ulong id = r.ReadUInt64();
                    var d = Deals.FirstOrDefault(x => x.Id == id && x.Colony == from);
                    if (kind == Kind.Offer) { var a = ReadGoods(r); var b = ReadGoods(r); OnOffer(p, name, id, d, a, b); }
                    else if (kind == Kind.Accept) OnAccept(p, id, d, ReadGoods(r));
                    else if (kind == Kind.Commit) { var g = ReadGoods(r); if (d != null && !d.Mine && d.State == DealState.Accepted && Same(d.Get, g)) Close(d, g); }
                    else if (kind == Kind.Cancel && d != null) OnCancel(d, r.ReadBoolean());
                }
            }
            catch (Exception e) when (e is IOException || e is ArgumentException || e is FormatException) { }
        }

        void OnOffer(Partner p, string name, ulong id, Deal d, List<Good> theirs, List<Good> mine)
        {
            if (d != null) return;
            if (!Valid(theirs) || !Valid(mine) || theirs.Count + mine.Count == 0 || Deals.Count(x => !x.Mine && x.State == DealState.Open && x.Colony == p.Colony) >= MaxOpen + 2) { SendCancel(p, id, true); return; }
            d = new Deal { Id = id, Colony = p.Colony, With = Codec.Clip(name, Codec.MaxName), Give = mine, Get = theirs };
            Deals.Add(d); Changed();
            Happened?.Invoke(TradeEvent.Offered, d);
        }

        void OnAccept(Partner p, ulong id, Deal d, List<Good> incoming)
        {
            if (d != null && d.Mine && d.Closed) { SendGoods(p, Kind.Commit, d); return; } // a confirmação se perdeu
            if (d == null || !d.Mine || d.State != DealState.Open) { SendCancel(p, id, true); return; }
            var taken = Same(d.Get, incoming) ? stock.Take(d.Give) : null;
            if (taken != null && !Same(d.Give, taken)) { stock.Put(taken); taken = null; }
            if (taken == null) { End(d); SendCancel(p, id, true); Happened?.Invoke(TradeEvent.Failed, d); return; }
            d.Give = taken;
            Close(d, incoming);
            SendGoods(p, Kind.Commit, d);
        }

        void OnCancel(Deal d, bool failed)
        {
            if (d.State == DealState.Accepted && !d.Mine) GiveBack(d);
            else if (d.State == DealState.Open) { End(d); Happened?.Invoke(failed ? TradeEvent.Failed : d.Mine ? TradeEvent.Refused : TradeEvent.Withdrawn, d); }
        }

        void ReadSummary(ulong player, ulong colony, string name, BinaryReader r)
        {
            bool online = r.ReadBoolean();
            var shelf = ReadGoods(r, MaxShelf).Where(g => stock.Tradable(g.Tag)).ToList();
            int n = r.ReadUInt16(); if (n > Keep) return;
            var theirs = new List<KeyValuePair<ulong, DealState>>();
            for (int i = 0; i < n; i++) { ulong id = r.ReadUInt64(), with = r.ReadUInt64(); var st = (DealState)r.ReadByte(); if (with == Colony) theirs.Add(new KeyValuePair<ulong, DealState>(id, st)); }

            if (!partners.TryGetValue(player, out var p) || p.Colony != colony) { partners[player] = p = new Partner { Player = player, Colony = colony }; Version++; nextSync = 0; }
            bool Closed(DealState s) => s == DealState.Shipping || s == DealState.Done;
            var map = new Dictionary<ulong, DealState>(); foreach (var t in theirs) map[t.Key] = t.Value;
            var mine = Deals.Where(d => d.Colony == colony).ToList();

            bool wrong = mine.Where(d => d.Closed).Reverse().Take(Compare).Any(d => !map.TryGetValue(d.Id, out var s) || !(Closed(s) || s == DealState.Accepted))
                || theirs.Where(t => Closed(t.Value)).Reverse().Take(Compare).Any(t => !mine.Any(d => d.Id == t.Key && d.Bound));
            if (online != p.Online) { p.Online = online; Version++; }
            if (wrong != p.Mismatch) { p.Mismatch = wrong; Version++; }
            if (p.Shelf.Count != shelf.Count || p.Shelf.Where((g, i) => g.Tag != shelf[i].Tag || g.Amount != shelf[i].Amount).Any()) { p.Shelf = shelf; Version++; }

            foreach (var d in mine)
            {
                bool known = map.TryGetValue(d.Id, out var s);
                if (d.State == DealState.Accepted) SendGoods(p, Kind.Accept, d); // ainda sem resposta: pergunta de novo
                else if (d.State != DealState.Open) continue;
                else if (d.Mine && !known) SendOffer(p, d);
                else if (known && s == DealState.Ended || !d.Mine && !known) { End(d); Happened?.Invoke(d.Mine ? TradeEvent.Refused : TradeEvent.Withdrawn, d); }
            }
        }

        // ---- save ----

        public byte[] Save()
        {
            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms, Encoding.UTF8))
            {
                w.Write((byte)1); w.Write(Colony); w.Write(Deals.Count);
                foreach (var d in Deals)
                {
                    w.Write(d.Id); w.Write(d.Colony); w.Write(d.With); w.Write(d.Mine); w.Write((byte)d.State); w.Write(d.Left); w.Write(d.Total);
                    WriteGoods(w, d.Give); WriteGoods(w, d.Get);
                }
                w.Flush();
                return ms.ToArray();
            }
        }

        public void Load(byte[] data)
        {
            Deals.Clear(); partners.Clear(); Version++;
            if (data == null || data.Length == 0) return;
            using (var r = new BinaryReader(new MemoryStream(data), Encoding.UTF8))
            {
                if (r.ReadByte() != 1) throw new InvalidDataException("Registro de trocas de outra versão.");
                Colony = r.ReadUInt64();
                for (int n = r.ReadInt32(); n > 0; n--)
                    Deals.Add(new Deal { Id = r.ReadUInt64(), Colony = r.ReadUInt64(), With = r.ReadString(), Mine = r.ReadBoolean(), State = (DealState)r.ReadByte(), Left = r.ReadDouble(), Total = r.ReadDouble(), Give = ReadGoods(r), Get = ReadGoods(r) });
            }
        }

        static void WriteGoods(BinaryWriter w, List<Good> l)
        {
            w.Write((byte)l.Count);
            foreach (var g in l) { w.Write(g.Tag); w.Write(g.Amount); w.Write(g.Temp); w.Write(g.Rot); w.Write(g.Germ); w.Write(g.Germs); }
        }

        static List<Good> ReadGoods(BinaryReader r, int max = 40)
        {
            int n = r.ReadByte(); if (n > max) throw new FormatException();
            var l = new List<Good>();
            for (; n > 0; n--)
            {
                var g = new Good { Tag = Codec.Clip(r.ReadString(), 80), Amount = r.ReadSingle(), Temp = r.ReadSingle(), Rot = r.ReadSingle(), Germ = Codec.Clip(r.ReadString(), 80), Germs = r.ReadInt32() };
                if (float.IsNaN(g.Amount) || float.IsInfinity(g.Amount) || float.IsNaN(g.Temp) || float.IsNaN(g.Rot) || float.IsInfinity(g.Rot)) throw new FormatException();
                l.Add(g);
            }
            return l;
        }
    }
}
