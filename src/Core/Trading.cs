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
        /// <summary>Só de quem viaja: quem ele é. Null para mercadoria.</summary>
        public byte[] Data;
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
        /// <summary>O que eu devia ter enviado, quando a doca não tinha tudo. Só ao acertar contas.</summary>
        internal List<Good> Terms;
        /// <summary>O combinado completo, do meu lado: só difere do que andou quando alguém acertou contas sem ter tudo.</summary>
        internal List<Good> TermsGet;
        /// <summary>Quanto da minha parte paguei ao acertar contas, de 0 a 1.</summary>
        public float Paid = 1;
        public bool Closed => State == DealState.Shipping || State == DealState.Done;
        /// <summary>Quantas remessas a proposta combina. <see cref="Contract.Forever"/>: até alguém encerrar.</summary>
        public int Repeat = 1;
        /// <summary>O contrato de que esta remessa faz parte. A primeira remessa é a própria proposta, e fica em zero.</summary>
        public ulong Contract;
        /// <summary>O pedido no rádio a que esta troca responde, ou zero.</summary>
        public ulong Request;
        /// <summary>Chegou, mas não coube: espera lugar na doca. Null quando não há nada esperando.</summary>
        public List<Good> Rest;
        /// <summary>Bilhete que acompanha um presente.</summary>
        public string Note = "";
        /// <summary>Caixa-surpresa: quem recebe só vê o conteúdo quando ela chega.</summary>
        public bool Surprise;
        /// <summary>Resposta a um pedido de socorro: chega em instantes.</summary>
        public bool Fast;
        /// <summary>
        /// Carga do procurador, à parte das remessas. Positivo: a mercadoria de tantas remessas, deixada com a outra colônia antes de sair.
        /// Negativo: a prestação de contas na volta, com uma a menos que as remessas feitas (-1: nenhuma).
        /// </summary>
        public int Proxy;
        /// <summary>Fiado: o que quem recebe agora paga depois, e em quantos ciclos. Null: não é fiado.</summary>
        public List<Good> Promise; public int Due;
        /// <summary>No fiado, quem fica devendo sou eu.</summary>
        public bool Owes;
        /// <summary>A dívida que esta entrega paga, ou zero.</summary>
        public ulong Pays;
        /// <summary>Aposta: a mercadoria dos dois fica guardada até se saber quem acertou. Null: não é aposta.</summary>
        public Bet Bet;
        /// <summary>O fim da aposta: 0, ainda não se sabe; 1, aconteceu; 2, não aconteceu; 3, anulada; 4, anulada só por mim.</summary>
        public int Result;
        /// <summary>Aposta fechada, esperando o resultado.</summary>
        public bool Held => Bet != null && Result == 0 && State == DealState.Shipping;
        /// <summary>A aposta acabou e eu acertei.</summary>
        public bool Won => Bet != null && (Result == 1 || Result == 2) && Result == 1 == Bet.Yes;
        /// <summary>Como a pessoa viaja: 0, pela cabine; 1, escondida numa carga; 2, pedindo abrigo; 3, devolvida. Só a primeira precisa de cabine, e a 1 e a 3 ninguém aceita: acontecem. Sem pessoa: 4, o que um pirata levou; 5, um pedágio.</summary>
        public byte Way;
        /// <summary>Quem propôs pagou escolta para as duas cargas.</summary>
        public bool Escort;
        /// <summary>Já tentaram interceptar esta carga. Uma vez basta.</summary>
        public bool Raided;
        /// <summary>O que os piratas tiraram daqui. Para quem me mandou a carga, ela continua inteira.</summary>
        public List<Good> Lost;
        /// <summary>Num roubo: a carga de onde saiu.</summary>
        public ulong Source;
        /// <summary>Num roubo que este save ainda não tinha visto: o que o pirata já levou e ainda está aqui. Null: nada.</summary>
        public List<Good> Owing;
        /// <summary>Colônias que viraram rivais com esta carga já em viagem: destas ela está a salvo.</summary>
        internal List<ulong> Safe = new List<ulong>();
        /// <summary>Aconteceu entre eu aceitar e a confirmação chegar.</summary>
        internal bool Early;
        internal bool Bound => Closed || State == DealState.Accepted;
    }

    /// <summary>Uma troca que se repete sozinha. Quem propôs despacha a próxima quando a anterior chega.</summary>
    public sealed class Contract
    {
        public const int Forever = -1;
        /// <summary>O número da primeira troca.</summary>
        public ulong Id;
        public ulong Colony;
        public string With = "";
        public bool Mine;
        /// <summary>O combinado por remessa.</summary>
        public List<Good> Give = new List<Good>(), Get = new List<Good>();
        /// <summary>Remessas que ainda faltam, ou <see cref="Forever"/>.</summary>
        public int Left;
        /// <summary>Cada remessa paga a própria escolta. Sem carvão, vai sem.</summary>
        public bool Escort;
        /// <summary>Tempo de jogo até a próxima remessa. Só quem propôs conta.</summary>
        public double Wait;
        /// <summary>A próxima remessa está na hora e falta mercadoria na minha doca.</summary>
        public bool Lack;
        /// <summary>A remessa anterior ainda não coube na minha doca.</summary>
        public bool Full;
        /// <summary>O motivo, quando não é falta de mercadoria: falta a doca certa, aqui ou lá.</summary>
        public string Why = "";
        /// <summary>O que segura a remessa do outro lado: 0, nada; 1, falta mercadoria; 2, falta espaço; 3, falta a doca certa.</summary>
        public int There;
    }

    /// <summary>
    /// O procurador de quem saiu: guarda nesta colônia a mercadoria que o outro deixou e faz as remessas do contrato na ausência dele.
    /// Existe só no registro de quem ficou. Quando o outro volta, a parte dele e a sobra vão numa carga só.
    /// </summary>
    public sealed class Proxy
    {
        public ulong Contract, Colony;
        public string With = "";
        public int Trips, Done;
        /// <summary>O que eu envio a cada remessa.</summary>
        public List<Good> Each = new List<Good>();
        /// <summary>O que ele deixou e ainda não usei; e o que já paguei e espera por ele.</summary>
        public List<Good> Held = new List<Good>(), Owed = new List<Good>();
        /// <summary>Chegou de uma remessa e não coube na minha doca. Null: nada.</summary>
        public List<Good> Rest;
        public double Wait;
        /// <summary>Ele já saiu da sala desde que deixou a carga.</summary>
        public bool Gone;
        /// <summary>Há quanto tempo está fora.</summary>
        public double Away;
        /// <summary>Falta mercadoria minha para a próxima.</summary>
        public bool Lack;
        internal double Pause;
    }

    /// <summary>"Procuro isto, pago aquilo": vale para qualquer colônia que ouvir. Uma por vez.</summary>
    public sealed class Request
    {
        public ulong Id;
        public List<Good> Want = new List<Good>(), Pay = new List<Good>();
        /// <summary>Num pedido de socorro, o que falta: 1, comida; 2, oxigênio.</summary>
        public int Need;
    }

    /// <summary>O que a colônia tem de verdade. No jogo são as docas; nos testes, um dicionário.</summary>
    public interface IStock
    {
        float Count(string tag);
        List<Good> Shelf();
        /// <summary>Tira tudo da lista, ou nada: devolve null se faltar.</summary>
        List<Good> Take(List<Good> wanted);
        /// <summary>Entrega a carga que chegou. Devolve o que não coube, ou null.</summary>
        List<Good> Put(List<Good> goods);
        /// <summary>0: sólido, em doca comum ou ao lado dela. 1: líquido. 2: gás. Estes dois só cabem na doca certa. 3: obra de arte, única. 4: uma pessoa.</summary>
        int Sort(string tag);
        /// <summary>As docas que tenho: bit 1, líquidos; bit 2, gases; bit 4, cabine.</summary>
        int Docks { get; }
        /// <summary>Carga minha que não vai mais: volta para dentro da doca. Devolve o que não tem mais onde ficar, ou null.</summary>
        List<Good> Return(List<Good> goods);
        bool Tradable(string tag);
        /// <summary>Tira esta pessoa da colônia, onde quer que esteja. Falso se ela não vive aqui.</summary>
        bool Recall(string tag, ulong to);
        double TravelTime { get; }
    }

    public enum TradeEvent { Offered, Closed, Refused, Withdrawn, Failed, Arrived, /** Falta mercadoria para a próxima remessa. */ Stalled, /** O outro encerrou o contrato. */ Ended, /** Todas as remessas foram feitas. */ Finished, BetWon, BetLost, BetVoid }

    /// <summary>O que se sabe de outra colônia da sala.</summary>
    public sealed class Partner
    {
        public ulong Player, Colony;
        public List<Good> Shelf = new List<Good>();
        /// <summary>Os dois saves contam histórias diferentes: alguém voltou para antes de uma troca fechada.</summary>
        public bool Mismatch => Missing.Count > 0 || Behind;
        /// <summary>Trocas que ele tem como fechadas e eu não: quem voltou no tempo fui eu.</summary>
        public List<ulong> Missing = new List<ulong>();
        /// <summary>O contrário: ele voltou para antes de uma troca que eu tenho como fechada.</summary>
        public bool Behind;
        /// <summary>O conteúdo das trocas que me faltam, contado por ele, já do meu ponto de vista.</summary>
        public readonly Dictionary<ulong, Deal> Owed = new Dictionary<ulong, Deal>();
        /// <summary>Já se sabe tudo o que falta e dá para acertar.</summary>
        public bool CanSettle => Missing.Count > 0 && Missing.All(Owed.ContainsKey);
        /// <summary>Já mandou o resumo do que tem comigo. Antes disso não se negocia.</summary>
        internal bool Ready;
        /// <summary>O que ele procura no rádio, ou null.</summary>
        public Request Request;
        /// <summary>O pedido de socorro dele, ou null.</summary>
        public Request Sos;
        /// <summary>Ver <see cref="IStock.Docks"/>.</summary>
        public int Docks;
        /// <summary>A central dele está ligada.</summary>
        public bool Online;
        /// <summary>O leilão que ele conduz, se for o anfitrião, e o lance que ele deu.</summary>
        internal Auction Lot; internal ulong BidId; internal float BidAmount;
        /// <summary>As cargas dele em viagem, se for rival.</summary>
        public List<Route> Routes = new List<Route>();
        /// <summary>Ele tem um rival que não sou eu.</summary>
        internal bool Hunted;
    }

    /// <summary>
    /// Regras da troca, sem depender do jogo. Quem propôs decide: quem aceita tira a própria carga da doca e avisa;
    /// quem propôs tira a dele e confirma. Toda mensagem pode se perder ou repetir: o resumo periódico (Sync) reenvia o que faltar.
    /// </summary>
    public sealed partial class Trading
    {
        public const int MaxKinds = 4, MaxOpen = 6;
        public const float MaxAmount = 20000f;
        const int Keep = 300, Compare = 250, MaxShelf = 80, MaxListed = Keep + 80;
        public const int MaxTimes = 99, MaxNote = 100;
        const double SyncEvery = 3;
        enum Kind : byte { Sync = 1, Offer, Accept, Commit, Cancel, Ask, Redo, End, Hail, Mail, MailAck }

        readonly IStock stock;
        readonly Action<ulong, byte[]> send;
        readonly Func<ulong> newId;
        readonly Dictionary<ulong, Partner> partners = new Dictionary<ulong, Partner>();
        double nextSync; bool powered;
        /// <summary>
        /// O mod 0.5 guardava só as últimas 300 trocas, somando todas as colônias: um registro cheio perdeu o começo sem que ninguém voltasse no tempo.
        /// Na primeira conversa com cada colônia, as trocas mais antigas que as que sobraram aqui são reconhecidas, e não cobradas.
        /// </summary>
        bool trimmed; readonly HashSet<ulong> matched = new HashSet<ulong>();

        public ulong Colony { get; private set; }
        public List<Deal> Deals { get; } = new List<Deal>();
        public List<Contract> Contracts { get; } = new List<Contract>();
        public List<Proxy> Proxies { get; } = new List<Proxy>();
        /// <summary>O que esta colônia está procurando, ou null.</summary>
        public Request MyRequest { get; private set; }
        /// <summary>O meu pedido de socorro no ar, ou null.</summary>
        public Request MySos { get; private set; }
        /// <summary>Tempo de jogo até poder pedir socorro de novo.</summary>
        public double SosWait { get; private set; }
        public const double SosEvery = 6000;
        public int Version { get; private set; }
        public event Action<TradeEvent, Deal> Happened;

        public Trading(ulong colony, IStock stock, Action<ulong, byte[]> send, Func<ulong> newId)
        {
            Colony = colony; this.stock = stock; this.send = send; this.newId = newId;
        }

        /// <summary>Uma colônia ficou sem par para alguma troca. Avisa uma vez, a cada vez que acontece.</summary>
        public event Action<Partner> Diverged;
        readonly HashSet<ulong> heard = new HashSet<ulong>();
        /// <summary>Alguém anunciou um pedido novo, ou tirou o seu do ar (<see cref="Partner.Request"/> fica null).</summary>
        public event Action<Partner> Sought;
        /// <summary>Alguém pediu socorro, ou não precisa mais (<see cref="Partner.Sos"/> fica null).</summary>
        public event Action<Partner> Called;
        /// <summary>Alguém da outra colônia puxou conversa pelo rádio.</summary>
        public event Action<Partner, Voice> Hailed;
        /// <summary>Notícia de um contrato: parou por falta de mercadoria, acabou ou foi encerrado.</summary>
        public event Action<TradeEvent, Contract> ContractNews;

        public Partner With(ulong player) => partners.TryGetValue(player, out var p) && p.Ready ? p : null;
        Partner OfColony(ulong colony) => partners.Values.FirstOrDefault(p => p.Colony == colony && p.Ready);

        /// <summary>Quem joga nessa colônia agora, ou 0.</summary>
        public ulong PlayerOf(ulong colony) => OfColony(colony)?.Player ?? 0;

        public bool IsOnline(ulong colony) => OfColony(colony)?.Online == true;

        /// <summary>O que ainda posso prometer: a doca menos o que já está em propostas minhas.</summary>
        public float Free(string tag) => stock.Count(tag) - Deals.Where(d => d.Mine && d.State == DealState.Open && d.Proxy >= 0 && d.Way != 4).SelectMany(d => d.Give).Concat(MyRequest == null ? new List<Good>() : MyRequest.Pay).Where(g => g.Tag == tag).Sum(g => g.Amount) - (tag == EscortFee.Tag ? EscortFee.Amount * Deals.Count(d => d.Mine && d.State == DealState.Open && d.Escort) : 0);

        // ---- decisões do jogador: devolvem null ou o motivo de não dar ----

        public string Propose(ulong player, string name, List<Good> give, List<Good> get, int repeat = 1, string note = "", bool surprise = false, bool escort = false)
        {
            var p = With(player);
            if (give.Count + get.Count == 0) return L.T("Escolha o que enviar ou receber.");
            if (p != null && Ties.Find(t => t.Colony == p.Colony) is Tie tie && tie.Now == Stance.Rival && (tie.TheirClosed || tie.Closed)) return tie.Closed ? L.T("Você fechou o comércio com esse rival.") : L.T("Esse rival fechou o comércio com a sua colônia.");
            if (escort && Free(EscortFee.Tag) - give.Where(g => g.Tag == EscortFee.Tag).Sum(g => g.Amount) < EscortFee.Amount) return L.T("A escolta gasta {0} kg de Carvão da sua doca.", (int)EscortFee.Amount);
            if (!Valid(give) || !Valid(get)) return L.T("No máximo {0} itens de cada lado.", MaxKinds);
            if (give.Any(g => get.Any(o => o.Tag == g.Tag))) return L.T("O mesmo item está dos dois lados.");
            if (repeat != 1 && give.Concat(get).Any(g => stock.Sort(g.Tag) == 3)) return L.T("Cada obra é única: a troca dela não se repete.");
            if (surprise && (get.Count > 0 || repeat != 1)) return L.T("Caixa-surpresa é presente: não pede nada em troca nem se repete.");
            if (surprise && give.Any(g => stock.Sort(g.Tag) == 1 || stock.Sort(g.Tag) == 2)) return L.T("Líquidos e gases vazariam da caixa-surpresa.");
            if (repeat != 1 && p != null && Contracts.Count(c => c.Colony == p.Colony) >= MaxOpen) return L.T("Já há contratos demais com essa colônia. Encerre um antes.");
            return Place(p, new Deal { Give = give, Get = get, Repeat = repeat, Note = Codec.Clip(note ?? "", MaxNote), Surprise = surprise, Escort = escort }, name);
        }

        /// <summary>O que toda proposta precisa cumprir. Se cumpre, ela sai.</summary>
        string Place(Partner p, Deal deal, string name)
        {
            if (p == null) return L.T("Sem contato com essa colônia.");
            if (p.Mismatch) return MismatchText;
            if (!p.Online) return OffText;
            if (deal.Give.Any(g => Free(g.Tag) < g.Amount - 0.001f)) return L.T("Falta mercadoria na sua doca.");
            if (Deals.Count(d => d.Mine && d.State == DealState.Open && d.Contract == 0 && d.Colony == p.Colony) >= MaxOpen) return L.T("Já há propostas demais esperando resposta.");
            if (deal.Way == 0 && (NoDock(deal.Give, p.Docks, false) ?? NoDock(deal.Get, stock.Docks, true)) is string no) return no;
            deal.Id = newId(); deal.Colony = p.Colony; deal.With = Codec.Clip(name, Codec.MaxName); deal.Mine = true; deal.Owes = deal.Promise != null && deal.Get.Count > 0;
            Deals.Add(deal); Changed();
            SendOffer(p, deal);
            return null;
        }

        // ---- pedido no rádio ----

        /// <summary>Anuncia a todos o que esta colônia procura. O pagamento fica reservado na doca.</summary>
        public string Seek(List<Good> want, List<Good> pay)
        {
            if (want.Count == 0) return L.T("Escolha o que você procura.");
            if (!Valid(want) || !Valid(pay)) return L.T("No máximo {0} itens de cada lado.", MaxKinds);
            if (want.Any(g => pay.Any(o => o.Tag == g.Tag))) return L.T("O mesmo item está dos dois lados.");
            if (NoDock(want, stock.Docks, true) is string no) return no;
            var old = MyRequest; MyRequest = null;
            if (pay.Any(g => Free(g.Tag) < g.Amount - 0.001f)) { MyRequest = old; return L.T("Falta mercadoria na sua doca."); }
            MyRequest = new Request { Id = newId(), Want = want, Pay = pay }; Changed();
            return null;
        }

        public void StopSeeking() { if (MyRequest != null) { MyRequest = null; Changed(); } }

        /// <summary>Atende o pedido de outra colônia. Ela já disse que aceita: a troca fecha sozinha.</summary>
        public string Answer(ulong player, string name)
        {
            var p = With(player); var q = p?.Request;
            if (q == null) return L.T("Esse pedido não está mais no ar.");
            if (p.Mismatch) return MismatchText;
            if (!p.Online) return OffText;
            if (!Valid(q.Want) || !Valid(q.Pay)) return L.T("Esse pedido não vale.");
            if (q.Want.Any(g => Free(g.Tag) < g.Amount - 0.001f)) return L.T("Falta mercadoria na sua doca.");
            if ((NoDock(q.Pay, stock.Docks, true) ?? NoDock(q.Want, p.Docks, false)) is string no) return no;
            if (Deals.Any(x => x.Request == q.Id && x.State != DealState.Ended)) return null; // já respondi
            var d = new Deal { Id = newId(), Colony = p.Colony, With = Codec.Clip(name, Codec.MaxName), Mine = true, Give = q.Want, Get = q.Pay, Request = q.Id };
            Deals.Add(d); Changed(); SendOffer(p, d);
            return null;
        }

        // ---- socorro ----

        /// <summary>Avisa a todos que falta o básico. A primeira ajuda que vier chega em instantes.</summary>
        /// <summary>O "pedido" de uma colônia recém-fundada de novo: cada amigo pode mandar um dote, uma vez.</summary>
        public const int Dowry = 3;
        public string CallSos(int need)
        {
            if (MySos != null && MySos.Need != Dowry) return null;
            if (need == Dowry) { if (MySos == null) { MySos = new Request { Id = newId(), Need = need }; Changed(); } return null; }
            if (SosWait > 0) return L.T("O rádio de emergência ainda está esfriando.");
            dowry = MySos; MySos = new Request { Id = newId(), Need = need }; Changed();
            return null;
        }

        public void StopSos() { if (MySos != null) { EndSos(); Changed(); } }
        /// <summary>O dote que ficou esperando enquanto um socorro de verdade está no ar.</summary>
        Request dowry;
        void EndSos() { MySos = dowry; dowry = null; }

        /// <summary>Manda ajuda a quem pediu socorro: um presente que fecha sozinho e chega na hora.</summary>
        public string Rescue(ulong player, string name, List<Good> goods)
        {
            var p = With(player); var q = p?.Sos;
            if (q == null) return L.T("Essa colônia não precisa mais de socorro.");
            if (p.Mismatch) return MismatchText;
            if (!p.Online) return OffText;
            if (goods.Count == 0) return L.T("Escolha o que mandar.");
            if (!Valid(goods)) return L.T("No máximo {0} itens de cada lado.", MaxKinds);
            if (goods.Any(g => Free(g.Tag) < g.Amount - 0.001f)) return L.T("Falta mercadoria na sua doca.");
            if (NoDock(goods, p.Docks, false) is string no) return no;
            var d = new Deal { Id = newId(), Colony = p.Colony, With = Codec.Clip(name, Codec.MaxName), Mine = true, Give = goods, Request = q.Id };
            Deals.Add(d); Changed(); SendOffer(p, d);
            return null;
        }

        // ---- contratos ----

        public void EndContract(Contract c)
        {
            if (!Contracts.Contains(c)) return;
            Remove(c);
            var p = OfColony(c.Colony); if (p != null) send(p.Player, Pack(Kind.End, p.Colony, w => w.Write(c.Id)));
        }

        // ---- procurador ----

        public const int MaxTrips = 10;
        /// <summary>O procurador junta várias remessas numa carga só.</summary>
        static float Limit(int proxy) => proxy == 0 ? MaxAmount : MaxAmount * (MaxTrips + 1);
        /// <summary>Num contrato com número certo, dois procuradores trabalhando ao mesmo tempo passariam do combinado.</summary>
        public bool ProxyTaken(Contract c) => c.Left >= 0 && Proxies.Any(x => x.Contract == c.Id);

        /// <summary>Remessas deste contrato que deixei com o procurador e das quais ele ainda não prestou contas.</summary>
        public int Entrusted(Contract c) => Entrusted(c.Id, c.Colony);
        // Os dois lados podem ter procurador no mesmo contrato: só contam a minha entrega e a volta dela.
        int Entrusted(ulong contract, ulong colony) { var d = Deals.LastOrDefault(x => x.Contract == contract && x.Colony == colony && x.Closed && x.Proxy != 0 && x.Mine == x.Proxy > 0); return d != null && d.Mine ? d.Proxy : 0; }

        /// <summary>De quantas remessas dá para deixar a mercadoria agora.</summary>
        public int CanEntrust(Contract c)
        {
            double n = c.Left < 0 ? MaxTrips : Math.Min(MaxTrips, c.Left);
            foreach (var g in c.Give) n = Math.Min(n, Math.Floor((Math.Min(Free(g.Tag), MaxAmount) + 0.001) / g.Amount));
            return (int)Math.Max(0, n);
        }

        /// <summary>Deixa mercadoria com a outra colônia para o contrato continuar enquanto eu estiver fora.</summary>
        public string Entrust(Contract c, int trips)
        {
            var p = OfColony(c.Colony);
            if (p == null || !Contracts.Contains(c)) return L.T("Sem contato com essa colônia.");
            if (p.Mismatch) return MismatchText;
            if (!p.Online) return OffText;
            if (Entrusted(c) > 0 || Deals.Any(d => d.Contract == c.Id && d.Mine && d.Proxy > 0 && d.State == DealState.Open)) return L.T("O procurador já está com a mercadoria.");
            if (ProxyTaken(c)) return L.T("A outra colônia já deixou um procurador aqui para este contrato.");
            if (c.Give.Count == 0) return L.T("Neste contrato você não envia nada: não há o que deixar.");
            if (trips < 1 || trips > CanEntrust(c)) return L.T("Falta mercadoria na sua doca.");
            if (NoDock(c.Give, p.Docks, false) is string no) return no;
            var deal = new Deal { Id = newId(), Colony = c.Colony, With = c.With, Mine = true, Give = Times(c.Give, trips), Contract = c.Id, Proxy = trips };
            Deals.Add(deal); Changed(); SendOffer(p, deal);
            return null;
        }

        static List<Good> Times(List<Good> l, int n) => l.Select(g => new Good { Tag = g.Tag, Amount = g.Amount * n }).ToList();

        /// <summary>Soma mercadoria do mesmo tipo, com temperatura e frescor médios.</summary>
        static List<Good> Together(IEnumerable<Good> all) => all.Where(g => g.Amount > 0.0005f).GroupBy(g => g.Tag).Select(x =>
        {
            float n = (float)x.Sum(g => (double)g.Amount); var worst = x.OrderByDescending(g => g.Germs).First();
            return new Good { Tag = x.Key, Amount = n, Temp = (float)(x.Sum(g => (double)g.Temp * g.Amount) / n), Rot = (float)(x.Sum(g => (double)g.Rot * g.Amount) / n), Germ = worst.Germ, Germs = (int)Math.Min(int.MaxValue / 2, x.Where(g => g.Germ == worst.Germ).Sum(g => (long)g.Germs)) };
        }).ToList();

        void OnProxy(Partner p, ulong id, string name, List<Good> theirs, List<Good> mine, ulong contract, int proxy)
        {
            var d = new Deal { Id = id, Colony = p.Colony, With = Codec.Clip(name, Codec.MaxName), Get = theirs, Contract = contract, Proxy = proxy }; var c = Of(d);
            bool ok = mine.Count == 0 && contract != 0 && theirs.Count <= MaxKinds * 2 && theirs.All(g => g.Amount > 0 && g.Amount <= Limit(proxy) && stock.Tradable(g.Tag));
            if (proxy > 0) ok &= proxy <= MaxTrips && c != null && !(c.Left >= 0 && (Entrusted(c) > 0 || c.Mine && Deals.Any(x => x.Contract == contract && x.Mine && x.Proxy > 0 && x.State == DealState.Open))) && SameTerms(Times(c.Get, proxy), theirs) && !Proxies.Any(x => x.Contract == contract);
            else ok &= Entrusted(contract, p.Colony) > 0;
            if (!ok) { SendCancel(p, id, true); return; }
            Deals.Add(d);
            if (Accept(d) != null) { d.State = DealState.Ended; Changed(); SendCancel(p, id, true); }
        }

        /// <summary>Uma remessa feita pelo procurador, dentro desta colônia: a minha parte fica guardada, a dele vai para a minha doca.</summary>
        bool Trip(Proxy x)
        {
            if (x.Trips <= 0) return false;
            if (x.Each.Any(g => Free(g.Tag) < g.Amount - 0.001f)) return false;
            var taken = stock.Take(x.Each);
            if (taken != null && !Same(x.Each, taken)) { stock.Return(taken); taken = null; }
            if (taken == null) return false;
            var share = new List<Good>();
            foreach (var g in x.Held.ToList())
            {
                float n = x.Trips == 1 ? g.Amount : (float)Math.Round(g.Amount / x.Trips, 3); int germs = (int)(g.Germs * (n / g.Amount));
                share.Add(new Good { Tag = g.Tag, Amount = n, Temp = g.Temp, Rot = g.Rot, Germ = g.Germ, Germs = germs }); g.Amount -= n; g.Germs -= germs;
            }
            x.Held = Together(x.Held); x.Owed = Together(x.Owed.Concat(taken));
            x.Trips--; x.Done++; x.Wait = stock.TravelTime; x.Lack = false;
            x.Rest = Left(stock.Put((x.Rest ?? new List<Good>()).Concat(share).ToList())); Version++;
            return true;
        }

        /// <summary>Com o outro fora, as remessas seguem no ritmo de sempre.</summary>
        void RunProxies(double dt)
        {
            foreach (var x in Proxies.ToList())
            {
                if (x.Pause > 0) x.Pause -= dt;
                if (partners.Values.Any(p => p.Colony == x.Colony)) { x.Away = 0; continue; }
                if (Now(x.Colony) == Stance.Rival) continue; // o contrato espera a paz, e o procurador também
                if ((x.Away += dt) < 30 && !x.Gone) continue; // um tropeço na conexão não é uma saída
                x.Gone = true; var c = Contracts.FirstOrDefault(y => y.Id == x.Contract);
                if (!powered || c == null || x.Trips == 0 || x.Rest != null || c.Left >= 0 && x.Done >= c.Left || (x.Wait -= dt) > 0) continue;
                bool lack = NoDock(c.Get, stock.Docks, true) != null || !Trip(x);
                if (lack != x.Lack) { x.Lack = lack; Version++; }
            }
        }

        /// <summary>Quem estava fora voltou, ou o contrato acabou: o procurador presta contas.</summary>
        void Report()
        {
            foreach (var x in Proxies.ToList())
            {
                var p = OfColony(x.Colony); var c = Contracts.FirstOrDefault(y => y.Id == x.Contract);
                if (p == null || !p.Online || p.Mismatch || x.Pause > 0 || !x.Gone && c != null) continue;
                if (Deals.Any(d => d.Mine && d.Contract == x.Contract && d.Proxy < 0 && d.State == DealState.Open)) continue;
                x.Pause = 30;
                var deal = new Deal { Id = newId(), Colony = x.Colony, With = x.With, Mine = true, Give = Bill(x), Contract = x.Contract, Proxy = -1 - x.Done };
                Deals.Add(deal); Changed(); SendOffer(p, deal);
            }
        }

        static List<Good> Bill(Proxy x) => Together(x.Owed.Concat(x.Held));

        /// <summary>A carga do procurador sai da guarda dele, e não das docas.</summary>
        List<Good> Unload(Deal d)
        {
            var x = Proxies.FirstOrDefault(y => y.Contract == d.Contract && y.Colony == d.Colony);
            if (x == null || x.Done != -1 - d.Proxy) return null;
            Proxies.Remove(x); d.Rest = x.Rest;
            return d.Give;
        }

        /// <summary>O que já foi embarcado chega; o que ainda era só proposta não vai mais.</summary>
        void Remove(Contract c)
        {
            Contracts.Remove(c);
            foreach (var d in Deals.Where(d => d.Contract == c.Id && d.State == DealState.Open)) d.State = DealState.Ended;
            Changed();
        }

        /// <summary>Despacha as remessas que estão na hora e aceita as que chegaram, se houver mercadoria.</summary>
        void Drive()
        {
            foreach (var c in Contracts.ToList())
            {
                var p = OfColony(c.Colony); if (p == null || !p.Online || p.Mismatch || Now(c.Colony) == Stance.Rival) continue; // entre rivais, o contrato espera a paz
                var next = Deals.FirstOrDefault(d => d.Contract == c.Id && d.Proxy == 0 && (d.State == DealState.Open || d.State == DealState.Accepted));
                if (c.Wait > 0 || (c.Mine ? next != null : next == null || next.State == DealState.Accepted)) continue; // o ritmo vale para os dois lados
                bool full = Deals.Any(d => d.Rest != null && (d.Contract == c.Id || d.Id == c.Id));
                string why = full ? "" : NoDock(c.Get, stock.Docks, true) ?? NoDock(c.Give, p.Docks, false) ?? "";
                bool lack = full || why != "" || c.Give.Any(g => Free(g.Tag) < g.Amount - 0.001f);
                if (!lack && c.Mine)
                {
                    next = new Deal { Id = newId(), Colony = c.Colony, With = c.With, Mine = true, Give = Copy(c.Give), Get = Copy(c.Get), Contract = c.Id, Escort = c.Escort && Free(EscortFee.Tag) - c.Give.Where(g => g.Tag == EscortFee.Tag).Sum(g => g.Amount) >= EscortFee.Amount };
                    Deals.Add(next); Changed(); SendOffer(p, next);
                }
                else if (!lack) lack = Accept(next) != null;
                if (lack != c.Lack || full != c.Full || why != c.Why) { bool news = lack && !c.Lack; c.Lack = lack; c.Full = full; c.Why = why; Version++; if (news) ContractNews?.Invoke(TradeEvent.Stalled, c); }
            }
        }

        static List<Good> Part(List<Good> l, float share) => l.Select(g => new Good { Tag = g.Tag, Amount = g.Amount * share, Temp = g.Temp, Rot = g.Rot, Germ = g.Germ, Germs = (int)(g.Germs * share) }).Where(g => g.Amount > 0.001f).ToList();
        static List<Good> Copy(List<Good> l) => l.GroupBy(g => g.Tag).Select(g => new Good { Tag = g.Key, Amount = (float)Math.Round(g.Sum(x => (double)x.Amount), 2) }).ToList();
        Contract Of(Deal d) => d.Contract == 0 ? null : Contracts.FirstOrDefault(c => c.Id == d.Contract && c.Colony == d.Colony);
        void Later(Deal d) { var c = Of(d); if (c != null) c.Wait = 30; }

        /// <summary>Uma remessa fechou: conta no contrato, ou começa um.</summary>
        void Count(Deal d, List<Good> give, List<Good> get)
        {
            if (d.Proxy != 0)
            {
                var c = Of(d); if (d.Proxy > 0 || c == null) return;
                if (d.Proxy < -1) c.Wait = Pace(d.Colony);
                if (c.Left > 0 && (c.Left = Math.Max(0, c.Left - (-1 - d.Proxy))) == 0) { Remove(c); ContractNews?.Invoke(TradeEvent.Finished, c); }
                return;
            }
            if (d.Contract == 0 && d.Repeat != 1 && !Contracts.Any(c => c.Id == d.Id))
                Contracts.Add(new Contract { Id = d.Id, Colony = d.Colony, With = d.With, Mine = d.Mine, Give = Copy(give), Get = Copy(get), Left = d.Repeat < 0 ? Contract.Forever : d.Repeat - 1, Escort = d.Escort, Wait = stock.TravelTime });
            var of = Of(d); if (of == null) return;
            of.Wait = stock.TravelTime; of.Lack = false; of.Why = "";
            if (of.Left > 0 && --of.Left == 0) { Remove(of); ContractNews?.Invoke(TradeEvent.Finished, of); }
        }

        public string Accept(Deal d)
        {
            var p = OfColony(d.Colony);
            if (d.Mine || d.State != DealState.Open) return L.T("Essa proposta não vale mais.");
            if (p == null) return L.T("Sem contato com essa colônia.");
            if (p.Mismatch) return MismatchText;
            if (!p.Online) return OffText;
            if (d.Bet != null && d.Bet.Here && !Fair(d.Bet)) return L.T("Essa aposta não vale mais.");
            if (d.Give.Any(g => Free(g.Tag) < g.Amount - 0.001f)) return L.T("Falta mercadoria na sua doca.");
            if (d.Proxy >= 0 && d.Way == 0 && NoDock(d.Get, stock.Docks, true) is string no) return no; // o que é meu volta de qualquer jeito, e espera se preciso
            var taken = stock.Take(d.Give);
            if (taken != null && !Same(d.Give, taken)) { Shelve(d, taken); taken = null; }
            if (taken == null) return L.T("Falta mercadoria na sua doca.");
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

        /// <summary>
        /// Voltei para um save de antes de trocas que o outro tem como fechadas. Refaz a minha parte sem mexer na dele:
        /// a carga que ele já tinha mandado vem de novo, e o que eu tinha pago sai da minha doca, até onde houver.
        /// </summary>
        public string Settle(ulong player)
        {
            var p = With(player);
            if (p == null) return L.T("Sem contato com essa colônia.");
            if (!p.CanSettle) return L.T("Esperando a outra colônia contar o que falta.");
            foreach (var id in p.Missing.ToList())
            {
                var o = p.Owed[id]; var d = Deals.FirstOrDefault(x => x.Id == id && x.Colony == p.Colony);
                if (d == null) Deals.Add(d = new Deal { Id = id, Colony = p.Colony, With = o.With, Mine = o.Mine });
                d.Repeat = o.Repeat; d.Contract = o.Contract; d.Proxy = o.Proxy; d.Promise = o.Promise; d.Due = o.Due; d.Owes = o.Owes; d.Pays = o.Pays; d.Bet = o.Bet; d.Way = o.Way; d.Escort = o.Escort; d.Source = o.Source; d.Get = o.Get; d.Terms = o.Terms; d.TermsGet = o.TermsGet;
                d.Give = new List<Good>();
                var mine = o.Proxy < 0 && o.Mine ? Proxies.FirstOrDefault(x => x.Contract == o.Contract && x.Colony == p.Colony) : null;
                if (mine != null)
                {
                    // O outro já recebeu as contas: refaço aqui as remessas que este save ainda não tinha feito.
                    while (mine.Done < -1 - o.Proxy && Trip(mine)) { }
                    // O que ele levou saiu da guarda do procurador. Se a conta não bate, a diferença é comigo: o que sobra é meu, e o que falta sai da doca.
                    var over = new List<Good>(); float owes = 0, paid = 0; var held = Bill(mine);
                    foreach (var g in held)
                    {
                        float n = g.Amount - o.Give.Where(x => x.Tag == g.Tag).Sum(x => x.Amount);
                        if (n > 0.01f) over.Add(new Good { Tag = g.Tag, Amount = n, Temp = g.Temp, Rot = g.Rot, Germ = g.Germ, Germs = (int)(g.Germs * (n / g.Amount)) });
                    }
                    foreach (var g in o.Give.GroupBy(x => x.Tag))
                    {
                        float n = g.Sum(x => x.Amount) - held.Where(x => x.Tag == g.Key).Sum(x => x.Amount); if (n <= 0.01f) continue;
                        owes += n; n = Math.Min(n, Free(g.Key));
                        if (n > 0.001f && stock.Take(new List<Good> { new Good { Tag = g.Key, Amount = n } }) != null) paid += n;
                    }
                    d.Paid = owes <= 0 ? 1 : Math.Min(1, paid / owes); d.Give = o.Give; d.Rest = mine.Rest;
                    if (over.Count > 0) d.Rest = Left(stock.Put((d.Rest ?? new List<Good>()).Concat(over).ToList()));
                    Proxies.Remove(mine); p.Missing.Remove(id); p.Owed.Remove(id); Close(d, o.Get, true);
                    continue;
                }
                // A entrega ainda estava a caminho deste save, e as contas já foram prestadas: pago da doca agora, e ela chega para mim.
                var late = o.Proxy < 0 && o.Mine ? Deals.LastOrDefault(x => x.Contract == o.Contract && x.Colony == p.Colony && !x.Mine && x.Proxy > 0 && x.State == DealState.Accepted) : null;
                if (late != null) { late.Proxy = 0; late.Contract = 0; }
                if (Moving(o))
                {
                    // Gente não se paga em parte: quem foi embora vai de novo, e quem veio chega de novo.
                    d.Give = o.Give; d.Paid = 1; p.Missing.Remove(id); p.Owed.Remove(id);
                    foreach (var g in o.Give) Leave(g.Tag, p.Colony);
                    Close(d, o.Get, true);
                    if (o.Get.Count(g => gone.Remove(g.Tag)) > 0) { d.State = DealState.Done; d.Left = 0; Changed(); }
                    continue;
                }
                if (o.Way == 4)
                {
                    // Voltei para antes de um roubo: o que o pirata levou ainda está aqui, no caminho ou na doca, e sai assim que aparecer.
                    d.Give = o.Give; d.Owing = Left(o.Give.Select(g => Slice(g, g.Amount)).ToList()); d.Rest = null; p.Missing.Remove(id); p.Owed.Remove(id);
                    Close(d, o.Get, true); Collect(d); continue;
                }
                foreach (var g in o.Give.GroupBy(g => g.Tag))
                {
                    float n = Math.Min(g.Sum(x => x.Amount) - d.Give.Where(x => x.Tag == g.Key).Sum(x => x.Amount), Free(g.Key));
                    if (n > 0.001f) d.Give.AddRange(stock.Take(new List<Good> { new Good { Tag = g.Key, Amount = n } }) ?? new List<Good>());
                }
                float due = o.Give.Sum(g => g.Amount); d.Paid = due <= 0 ? 1 : Math.Min(1, d.Give.Sum(g => g.Amount) / due);
                p.Missing.Remove(id); p.Owed.Remove(id);
                Close(d, o.Get, true);
            }
            return null;
        }

        /// <summary>Aceitei, mas quem propôs não está mais na sala: pego a carga de volta. Se ele tiver fechado a troca, acertamos depois.</summary>
        public void Abandon(Deal d) { if (d.State == DealState.Accepted && OfColony(d.Colony) == null) { if (d.Fast) SosWait = 0; Undo(d); } }

        /// <summary>Líquido e gás só viajam para quem tem onde guardar. Devolve o motivo, ou null.</summary>
        string NoDock(List<Good> goods, int docks, bool mine)
        {
            for (int kind = 1; kind <= 2; kind++)
                if ((docks & kind) == 0 && goods.Any(g => stock.Sort(g.Tag) == kind))
                    return mine ? L.T("Para receber isso, construa uma Doca de {0}.", kind == 1 ? L.T("Líquidos") : L.T("Gases")) : L.T("A outra colônia ainda não tem Doca de {0}.", kind == 1 ? L.T("Líquidos") : L.T("Gases"));
            if ((docks & 4) == 0 && goods.Any(g => stock.Sort(g.Tag) == 4)) return mine ? L.T("Para receber alguém, construa uma Cabine de Viagem.") : L.T("A outra colônia ainda não tem Cabine de Viagem.");
            return null;
        }

        static string OffText => L.T("A central da outra colônia está sem energia.");
        public static string MismatchText => L.T("Os registros de trocas das duas colônias não combinam. Acertem as contas na Central antes de negociar.");

        // ---- andamento ----

        /// <param name="players">Jogadores da sala que estão numa colônia com central.</param>
        public void Pump(double now, ICollection<ulong> players, bool online)
        {
            powered = online; around = players;
            foreach (var gone in partners.Keys.Where(k => !players.Contains(k)).ToList()) 
            {
                var p = partners[gone]; partners.Remove(gone); Changed();
                // Os pedidos dele saem da tela junto: se ainda valerem, voltam com ele.
                if (p.Request != null) { heard.Remove(p.Request.Id); p.Request = null; Sought?.Invoke(p); }
                if (p.Sos != null) { heard.Remove(p.Sos.Id); p.Sos = null; Called?.Invoke(p); }
            }
            if (now < nextSync && nextSync - now <= SyncEvery) return;
            nextSync = now + SyncEvery;
            if (online) { Drive(); Report(); }
            foreach (var id in players)
            {
                partners.TryGetValue(id, out var p);
                send(id, Summary(online, p));
                if (p != null && p.Missing.Count > 0 && !p.CanSettle) Ask(p);
                if (online && p != null && p.Ready) SendMail(p);
            }
        }

        double retry;
        static List<Good> Left(List<Good> l) => l == null || l.Count == 0 ? null : l;

        /// <summary>Tempo de jogo passando nesta colônia.</summary>
        public void Travel(double dt)
        {
            foreach (var c in Contracts) if (c.Wait > 0) c.Wait -= dt;
            if (SosWait > 0) SosWait -= dt;
            if (RaidWait > 0) RaidWait -= dt;
            RunProxies(dt); RunDebts(dt); RunTies(dt); RunAuction(dt);
            if ((retry -= dt) <= 0)
            {
                retry = 5;
                foreach (var x in Proxies.Where(x => x.Rest != null)) { x.Rest = Left(stock.Put(x.Rest)); if (x.Rest == null) Version++; }
                foreach (var d in Deals.Where(d => d.Owing != null).ToList()) Collect(d);
                foreach (var d in Deals.Where(d => d.Rest != null).ToList()) { float was = d.Rest.Sum(g => g.Amount); d.Rest = Left(stock.Put(d.Rest)); if (d.Rest == null || Math.Abs(was - d.Rest.Sum(g => g.Amount)) > 0.001f) Version++; if (d.Rest == null && d.State == DealState.Done && Moving(d)) Happened?.Invoke(TradeEvent.Arrived, d); }
            }
            foreach (var d in Deals.Where(d => d.State == DealState.Shipping).ToList())
                if (d.Held) { d.Left -= dt; if (d.Left <= 0 && d.Bet.Here) Resolve(d, 2); } // o prazo acabou e não aconteceu
                else if ((d.Left -= dt) <= 0)
                {
                    d.State = DealState.Done; d.Left = 0; Changed();
                    d.Rest = Left(stock.Put(d.Rest == null ? d.Get : d.Rest.Concat(d.Get).ToList()));
                    if (d.Rest == null || !Moving(d)) Happened?.Invoke(TradeEvent.Arrived, d); // quem ainda está na porta não chegou
                }
        }

        void Changed()
        {
            Version++; nextSync = 0;
            // O histórico fica: é ele que mostra se os dois saves combinam.
            for (int over = Deals.Count(d => d.State == DealState.Ended && d.Rest == null) - 30; over > 0; over--) Deals.Remove(Deals.First(d => d.State == DealState.Ended && d.Rest == null));
            // A conta é por colônia: muitas trocas com uma não podem apagar as que se tem com outra.
            foreach (var g in Deals.Where(d => d.State == DealState.Done && d.Rest == null).GroupBy(d => d.Colony).Where(g => g.Count() > Keep).ToList())
                foreach (var old in g.Take(g.Count() - Keep).Where(d => !Pending(d) && d.Owing == null).ToList()) Deals.Remove(old);
        }

        /// <summary>Deixei com o procurador e ele ainda não prestou contas: sem este registro, eu recusaria a volta.</summary>
        bool Pending(Deal d) => d.Mine && d.Proxy > 0 && Entrusted(d.Contract, d.Colony) > 0 && d == Deals.Last(x => x.Mine && x.Proxy > 0 && x.Closed && x.Contract == d.Contract && x.Colony == d.Colony);

        /// <summary>A troca acaba e a minha carga volta. Se a doca dela não existe mais, espera por outra.</summary>
        void Undo(Deal d) { d.State = DealState.Ended; d.Rest = Left(stock.Return(d.Give) ?? new List<Good>()); Changed(); }

        void End(Deal d) { d.State = DealState.Ended; if (d.Way == 4 && d.Mine) d.Rest = Left(stock.Return(d.Give)); Changed(); } // o pirata não pôde receber: a carga aparece na doca do dono

        void Close(Deal d, List<Good> incoming, bool quiet = false)
        {
            List<Good> give = d.Terms ?? d.Give, get = d.TermsGet ?? d.Get; d.Terms = d.TermsGet = null;
            d.Get = incoming; d.State = DealState.Shipping; d.Total = d.Left = incoming.Count == 0 ? 0 : d.Fast || d.Proxy < 0 ? 5 : Pace(d.Colony);
            if (incoming.Count == 0) d.State = DealState.Done; // presente: nada a receber
            if (d.Bet != null) d.Total = d.Left = d.Bet.Cycles * 600.0;
            if (d.Proxy > 0 && !d.Mine)
            {
                // Não é para mim: fica guardado para as remessas.
                var c = Of(d); d.State = DealState.Done; d.Left = d.Total = 0;
                Proxies.Add(new Proxy { Contract = d.Contract, Colony = d.Colony, With = d.With, Trips = c == null ? 0 : d.Proxy, Held = Together(incoming), Each = c == null ? new List<Good>() : Copy(c.Give), Wait = Pace(d.Colony) });
            }
            foreach (var x in Deals.Where(x => x.Owing != null && x.Source == d.Id).ToList()) Collect(x);
            Owe(d); Count(d, give, get); // depois de fechada: encerrar o contrato só desfaz o que ainda é proposta
            Changed();
            if (!quiet) { foreach (var g in incoming) gone.Remove(g.Tag); Tell(TradeEvent.Closed, d); }
            if (d.Early && d.Held) Resolve(d, 1);
        }

        /// <summary>Tirei da doca e não serviu: volta. O que não couber espera à parte, sem se misturar com a troca.</summary>
        void Shelve(Deal d, List<Good> goods)
        {
            var rest = Left(stock.Return(goods)); if (rest != null) Deals.Add(new Deal { Id = newId(), Colony = d.Colony, With = d.With, Give = goods, State = DealState.Ended, Rest = rest });
        }

        /// <summary>A minha carga não vai mais: volta para a doca.</summary>
        void GiveBack(Deal d)
        {
            Undo(d); Later(d);
            // Quem ia atender o pedido não conseguiu: ele volta ao ar. O socorro pode ser pedido de novo na hora.
            if (d.Fast) { SosWait = 0; Changed(); }
            else if (d.Request != 0 && !d.Mine && MyRequest == null) { MyRequest = new Request { Id = newId(), Want = Copy(d.Get), Pay = Copy(d.Give) }; Changed(); }
            Tell(TradeEvent.Failed, d);
        }

        /// <summary>As remessas de um contrato não avisam a cada passo: quem conta as novidades é ele.</summary>
        void Tell(TradeEvent e, Deal d) { if (d.Contract == 0 || e == TradeEvent.Arrived) Happened?.Invoke(e, d); }

        bool Valid(List<Good> l) => l.Count <= MaxKinds && l.Select(g => g.Tag).Distinct().Count() == l.Count
            && l.All(g => g.Amount > 0 && g.Amount <= MaxAmount && !People.Is(g.Tag) && stock.Tradable(g.Tag));

        /// <summary>A carga que chegou pela rede é a combinada?</summary>
        static bool Same(List<Good> agreed, List<Good> sent) =>
            sent.All(g => g.Amount > 0 && g.Temp > 0 && g.Temp < 10000 && (!People.Is(g.Tag) || People.Whole(g)) && agreed.Any(a => a.Tag == g.Tag))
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

        /// <summary>O que tenho com essa colônia. Sem saber qual é, vai só a apresentação.</summary>
        byte[] Summary(bool online, Partner p) => Pack(Kind.Sync, p?.Colony ?? 0, w =>
        {
            var shelf = online ? stock.Shelf().Select(g => new Good { Tag = g.Tag, Amount = Free(g.Tag), Germ = stock.Sort(g.Tag) == 3 ? g.Germ : "" }).Where(g => g.Amount > 0.001f).OrderByDescending(g => g.Amount).Take(MaxShelf).ToList() : new List<Good>();
            w.Write(online); w.Write((byte)stock.Docks); WriteGoods(w, shelf);
            var list = p == null ? new List<Deal>() : Deals.Where(d => d.Colony == p.Colony).ToList();
            if (list.Count > MaxListed) list.RemoveRange(0, list.Count - MaxListed);
            w.Write((ushort)list.Count);
            foreach (var d in list) { w.Write(d.Id); w.Write((byte)((int)d.State | d.Result << 4)); }
            var mine = p == null ? new List<Contract>() : Contracts.Where(c => c.Colony == p.Colony).ToList();
            w.Write((byte)mine.Count); foreach (var c in mine) { w.Write(c.Id); w.Write((byte)(c.Full ? 2 : c.Why != "" ? 3 : c.Lack ? 1 : 0)); }
            bool seek = MyRequest != null && online; w.Write(seek); if (seek) WriteRequest(w, MyRequest);
            bool sos = MySos != null && online; w.Write(sos); if (sos) WriteRequest(w, MySos);
            WriteNear(w, p, online);
        });

        void SendOffer(Partner p, Deal d) => send(p.Player, Pack(Kind.Offer, p.Colony, w => { w.Write(d.Id); WriteGoods(w, d.Give); WriteGoods(w, d.Get); w.Write(d.Repeat); w.Write(d.Contract); w.Write(d.Request); w.Write(d.Note); w.Write(d.Surprise); w.Write(d.Proxy); WriteExtra(w, d); }));
        void SendGoods(Partner p, Kind k, Deal d) => send(p.Player, Pack(k, p.Colony, w => { w.Write(d.Id); WriteGoods(w, d.Give); }));
        void SendCancel(Partner p, ulong id, bool failed) => send(p.Player, Pack(Kind.Cancel, p.Colony, w => { w.Write(id); w.Write(failed); }));

        void Ask(Partner p) => send(p.Player, Pack(Kind.Ask, p.Colony, w => { var l = p.Missing.Where(id => !p.Owed.ContainsKey(id)).Take(20).ToList(); w.Write((byte)l.Count); foreach (var id in l) w.Write(id); }));

        public void Receive(ulong player, string name, byte[] data)
        {
            try
            {
                using (var r = new BinaryReader(new MemoryStream(data), Encoding.UTF8))
                {
                    var kind = (Kind)r.ReadByte(); ulong from = r.ReadUInt64(), to = r.ReadUInt64();
                    if (from == 0 || from == Colony || kind != Kind.Sync && to != Colony) return;
                    if (kind == Kind.Sync && (to == 0 || to == Colony)) { ReadSummary(player, from, name, r, to == Colony); return; }
                    if (to != Colony) return;
                    // Só se negocia depois de um resumo: antes dele não dá para saber se os saves combinam.
                    var p = With(player);
                    if (p == null || p.Colony != from) return;
                    if (kind == Kind.Ask)
                    {
                        for (int n = r.ReadByte(); n > 0; n--)
                        {
                            ulong want = r.ReadUInt64(); var o = Deals.FirstOrDefault(x => x.Id == want && x.Colony == from && x.Closed);
                            if (o == null) continue;
                            // Paguei só uma parte ao acertar: também só cobro essa parte. Quem não teve culpa não sai no prejuízo.
                            var owes = o.Lost == null ? o.Get : Together(o.Get.Concat(o.Lost).Select(g => Slice(g, g.Amount))); if (o.Paid < 1) owes = Part(owes, o.Paid);
                            // O contrato só volta se ainda existir deste lado.
                            var c = Contracts.FirstOrDefault(x => x.Id == o.Id && x.Colony == from);
                            send(player, Pack(Kind.Redo, from, w => { w.Write(o.Id); w.Write(o.Mine); WriteGoods(w, o.Give); WriteGoods(w, owes); w.Write(c == null ? 1 : o.Repeat); w.Write(o.Contract); w.Write(o.Proxy); WriteGoods(w, c?.Give ?? o.Give); WriteGoods(w, c?.Get ?? owes); WriteExtra(w, o); }));
                        }
                        return;
                    }
                    ulong id = r.ReadUInt64();
                    if (kind == Kind.Redo)
                    {
                        bool his = r.ReadBoolean(); var gave = ReadGoods(r); var got = ReadGoods(r); int repeat = Times(r); ulong contract = r.ReadUInt64(); int proxy = r.ReadInt32(); var full = ReadGoods(r); var mine = ReadGoods(r); var extra = new Deal(); ReadExtra(r, extra, true);
                        if (!p.Missing.Contains(id) || !gave.Concat(got).All(g => g.Amount > 0 && g.Amount <= Limit(proxy) * 1.001f && g.Temp > 0 && g.Temp < 10000 && (!People.Is(g.Tag) || People.Whole(g) && Fits(g)) && stock.Tradable(g.Tag))) return;
                        p.Owed[id] = new Deal { Id = id, Colony = from, With = Codec.Clip(name, Codec.MaxName), Mine = !his, Give = got, Get = gave, Repeat = repeat, Contract = contract, Proxy = proxy, Terms = mine, TermsGet = full, Promise = extra.Promise, Due = extra.Due, Owes = extra.Owes, Pays = extra.Pays, Bet = extra.Bet, Way = extra.Way, Escort = extra.Escort, Source = extra.Source }; Version++;
                        return;
                    }
                    if (kind == Kind.Mail) { OnMail(p, id, r); return; }
                    if (kind == Kind.MailAck) { if (Outbox.RemoveAll(l => l.Id == id && l.Colony == from) > 0) nextSync = 0; return; }
                    if (kind == Kind.Hail) { OnHail(p, id, r); return; }
                    var d = Deals.FirstOrDefault(x => x.Id == id && x.Colony == from);
                    if (kind == Kind.Offer) { var a = ReadGoods(r); var b = ReadGoods(r); OnOffer(p, name, id, d, a, b, Times(r), r.ReadUInt64(), r.ReadUInt64(), Codec.Clip(r.ReadString(), MaxNote), r.ReadBoolean(), r.ReadInt32(), r); }
                    else if (kind == Kind.Accept) OnAccept(p, id, d, ReadGoods(r));
                    else if (kind == Kind.Commit) { var g = ReadGoods(r); if (d != null && !d.Mine && d.State == DealState.Accepted && Same(d.Get, g) && g.All(x => !People.Is(x.Tag) || People.Whole(x) && Fits(x))) Close(d, g); }
                    else if (kind == Kind.End) { var c = Contracts.FirstOrDefault(x => x.Id == id && x.Colony == from); if (c != null) { Remove(c); ContractNews?.Invoke(TradeEvent.Ended, c); } }
                    else if (kind == Kind.Cancel && d != null) OnCancel(d, r.ReadBoolean());
                }
            }
            catch (Exception e) when (e is IOException || e is ArgumentException || e is FormatException) { }
        }

        void OnOffer(Partner p, string name, ulong id, Deal d, List<Good> theirs, List<Good> mine, int repeat, ulong contract, ulong request, string note, bool surprise, int proxy, BinaryReader r)
        {
            if (d != null) return;
            if (proxy != 0) { OnProxy(p, id, name, theirs, mine, contract, proxy); return; }
            bool person = theirs.Concat(mine).Any(g => People.Is(g.Tag));
            if (!person && (!Valid(theirs) || !Valid(mine)) || Deals.Count(x => !x.Mine && x.State == DealState.Open && x.Contract == 0 && x.Colony == p.Colony) >= MaxOpen + 2) { SendCancel(p, id, true); return; }
            d = new Deal { Id = id, Colony = p.Colony, With = Codec.Clip(name, Codec.MaxName), Give = mine, Get = theirs, Repeat = repeat, Contract = contract, Request = request, Note = note, Surprise = surprise && mine.Count == 0 && contract == 0 && request == 0 };
            ReadExtra(r, d, true);
            if (person ? !Traveler(d) || !Fits(d.Get[0]) || !stock.Tradable(d.Get[0].Tag) : !ExtraOk(d)) { SendCancel(p, id, true); return; }
            if (d.Way == 4 || d.Way == 5) { Deals.Add(d); if (Accept(d) != null) { d.State = DealState.Ended; Changed(); SendCancel(p, id, true); } return; }
            if (!person && request == 0 && contract == 0 && d.Pays == 0 && Ties.Any(t => t.Colony == p.Colony && t.Closed)) { SendCancel(p, id, false); return; }
            if (person && (d.Way == 1 || d.Way == 3)) { Deals.Add(d); if (Accept(d) != null) { d.State = DealState.Ended; Changed(); SendCancel(p, id, true); } return; }
            if (d.Pays != 0)
            {
                // Pagamento de fiado: é o que já foi combinado, e entra sozinho.
                var debt = Debts.FirstOrDefault(x => x.Id == d.Pays && x.Colony == p.Colony && !x.Mine);
                if (debt == null || mine.Count > 0 || !SameTerms(debt.Goods, theirs)) 
                {
                    // Já perdoei, e ele voltou para um save que ainda não sabe: conto de novo.
                    if (debt == null && Deals.Any(x => x.Id == d.Pays && x.Colony == p.Colony && x.Closed && x.Promise != null && !x.Owes)) Post(p.Colony, "forgive", d.Pays.ToString());
                    SendCancel(p, id, true); return;
                }
                Deals.Add(d); if (Accept(d) != null) { d.State = DealState.Ended; Changed(); SendCancel(p, id, true); }
                return;
            }
            if (contract != 0)
            {
                var c = Of(d);
                if (c == null || c.Mine || !SameTerms(c.Give, mine) || !SameTerms(c.Get, theirs)) { SendCancel(p, id, true); return; }
                Deals.Add(d); Changed(); return; // aceita sozinha, assim que houver mercadoria
            }
            if (request != 0)
            {
                if (MySos != null && MySos.Id == request)
                {
                    // Socorro só dá, nunca cobra. O primeiro que chegar encerra o pedido.
                    if (repeat != 1 || mine.Count > 0) { SendCancel(p, id, true); return; }
                    if (MySos.Need == Dowry && Deals.Any(x => x.Request == request && x.Colony == p.Colony && x.State != DealState.Ended)) { SendCancel(p, id, true); return; }
                    var call = MySos; Deals.Add(d); var kept = dowry; if (call.Need != Dowry) EndSos(); d.Fast = true;
                    if (Accept(d) == null) { if (call.Need != Dowry) SosWait = SosEvery; return; }
                    MySos = call; dowry = kept; d.State = DealState.Ended; Changed(); SendCancel(p, id, true);
                    return;
                }
                var q = MyRequest;
                if (repeat != 1 || q == null || q.Id != request || !SameTerms(q.Pay, mine) || !SameTerms(q.Want, theirs)) { SendCancel(p, id, true); return; }
                Deals.Add(d); MyRequest = null;
                if (Accept(d) == null) return;
                MyRequest = q; d.State = DealState.Ended; Changed(); SendCancel(p, id, true);
                return;
            }
            Deals.Add(d); Changed();
            Happened?.Invoke(TradeEvent.Offered, d);
        }

        static bool SameTerms(List<Good> a, List<Good> b) => a.Count == b.Count && a.All(g => b.Any(o => o.Tag == g.Tag && Math.Abs(o.Amount - g.Amount) < 0.02f));
        static int Times(BinaryReader r) { int n = r.ReadInt32(); return n == Contract.Forever || n > 0 && n <= MaxTimes ? n : 1; }

        void OnAccept(Partner p, ulong id, Deal d, List<Good> incoming)
        {
            if (d != null && d.Mine && d.Closed) { SendGoods(p, Kind.Commit, d); return; } // a confirmação se perdeu
            if (d == null || !d.Mine || d.State != DealState.Open) { SendCancel(p, id, true); return; }
            if (d.Bet != null && d.Bet.Here && !Fair(d.Bet)) { End(d); SendCancel(p, id, true); Tell(TradeEvent.Failed, d); return; }
            if (Moving(d) && !Calm) return; // ele pergunta de novo
            var taken = !Same(d.Get, incoming) ? null : d.Proxy < 0 ? Unload(d) : d.Way == 4 ? d.Give : stock.Take(d.Give);
            if (taken != null && !Same(d.Give, taken)) { Shelve(d, taken); taken = null; }
            if (taken != null && d.Escort && stock.Take(new List<Good> { new Good { Tag = EscortFee.Tag, Amount = EscortFee.Amount } }) == null) { Shelve(d, taken); taken = null; }
            if (taken == null) { End(d); Later(d); SendCancel(p, id, true); Tell(TradeEvent.Failed, d); return; }
            d.Give = taken;
            Close(d, incoming);
            SendGoods(p, Kind.Commit, d);
        }

        void OnCancel(Deal d, bool failed)
        {
            if (d.State == DealState.Accepted && !d.Mine) GiveBack(d);
            else if (d.State == DealState.Open) { End(d); Later(d); Tell(failed ? TradeEvent.Failed : d.Mine ? TradeEvent.Refused : TradeEvent.Withdrawn, d); }
        }

        void ReadSummary(ulong player, ulong colony, string name, BinaryReader r, bool full)
        {
            bool online = r.ReadBoolean(); int docks = r.ReadByte();
            var shelf = ReadGoods(r, MaxShelf).Where(g => stock.Tradable(g.Tag)).ToList();
            int n = r.ReadUInt16(); if (n > MaxListed) return;
            var theirs = new List<KeyValuePair<ulong, DealState>>();
            var ends = new Dictionary<ulong, int>();
            for (int i = 0; i < n; i++) { ulong id = r.ReadUInt64(); int b = r.ReadByte(); theirs.Add(new KeyValuePair<ulong, DealState>(id, (DealState)(b & 15))); if (b >> 4 != 0) ends[id] = b >> 4; }

            var contracts = new Dictionary<ulong, int>(); for (int k = r.ReadByte(); k > 0; k--) { ulong id = r.ReadUInt64(); contracts[id] = r.ReadByte(); }
            var seeks = r.ReadBoolean() ? ReadRequest(r) : null;
            if (seeks != null && (seeks.Want.Count == 0 || !Valid(seeks.Want) || !Valid(seeks.Pay))) seeks = null;

            var sos = r.ReadBoolean() ? ReadRequest(r) : null;

            if (!partners.TryGetValue(player, out var p) || p.Colony != colony) { partners[player] = p = new Partner { Player = player, Colony = colony }; Version++; nextSync = 0; }
            if (!full) { nextSync = 0; return; } // ele ainda não me conhece: respondo já
            if (!p.Ready) { p.Ready = true; Version++; }
            // Central sem energia não anuncia nada: o pedido que já ouvi continua valendo, e não é novidade quando ela voltar.
            if (online && seeks?.Id != p.Request?.Id) { p.Request = seeks; Version++; if (seeks == null || heard.Add(seeks.Id)) Sought?.Invoke(p); }
            if (online && sos?.Id != p.Sos?.Id) { p.Sos = sos; Version++; if (sos == null || heard.Add(sos.Id)) Called?.Invoke(p); }
            ReadNear(p, name, r, online);
            bool Closed(DealState s) => s == DealState.Shipping || s == DealState.Done;
            var map = new Dictionary<ulong, DealState>(); foreach (var t in theirs) map[t.Key] = t.Value;
            var mine = Deals.Where(d => d.Colony == colony).ToList();

            if (trimmed && matched.Add(colony))
            {
                int first = theirs.FindIndex(t => mine.Any(d => d.Id == t.Key && d.Closed)); if (first < 0) first = theirs.Count;
                var old = theirs.Take(first).Where(t => Closed(t.Value) && !mine.Any(d => d.Id == t.Key)).Select(t => new Deal { Id = t.Key, Colony = colony, With = Codec.Clip(name, Codec.MaxName), State = DealState.Done }).ToList();
                Deals.InsertRange(0, old); mine.InsertRange(0, old); if (old.Count > 0) Changed();
            }
            // O pirata já tinha recebido, e só faltava a confirmação chegar neste save.
            foreach (var d in mine.Where(d => d.Mine && d.Way == 4 && d.State == DealState.Open && map.TryGetValue(d.Id, out var s) && Closed(s))) { d.State = DealState.Done; Changed(); }
            bool before = p.Mismatch;
            p.Behind = mine.Where(d => d.Closed).Reverse().Take(Compare).Any(d => !map.TryGetValue(d.Id, out var s) || !(Closed(s) || s == DealState.Accepted));
            var missing = theirs.Where(t => Closed(t.Value)).Reverse().Take(Compare).Select(t => t.Key).Where(id => !mine.Any(d => d.Id == id && d.Bound)).Reverse().ToList();
            if (!missing.SequenceEqual(p.Missing)) { p.Missing = missing; foreach (var id in p.Owed.Keys.Where(k => !missing.Contains(k)).ToList()) p.Owed.Remove(id); nextSync = 0; Version++; }
            if (docks != p.Docks) { p.Docks = docks; Version++; }
            if (online != p.Online) { p.Online = online; Version++; }
            if (p.Mismatch != before) { Version++; if (p.Mismatch) Diverged?.Invoke(p); }
            if (p.Shelf.Count != shelf.Count || p.Shelf.Where((g, i) => g.Tag != shelf[i].Tag || g.Amount != shelf[i].Amount).Any()) { p.Shelf = shelf; Version++; }

            foreach (var d in mine) if (ends.TryGetValue(d.Id, out int end) && end <= 3 && d.Bet != null && !d.Bet.Here) { if (d.Held) Resolve(d, end); else if (d.Result == 4) Late(d, end); }
            foreach (var d in mine)
            {
                bool known = map.TryGetValue(d.Id, out var s);
                if (d.State == DealState.Accepted) SendGoods(p, Kind.Accept, d); // ainda sem resposta: pergunta de novo
                else if (d.State != DealState.Open) continue;
                else if (d.Mine && !known) SendOffer(p, d);
                else if (known && s == DealState.Ended || !d.Mine && !known) { End(d); Later(d); Tell(d.Mine ? TradeEvent.Refused : TradeEvent.Withdrawn, d); }
            }
            foreach (var c in Contracts) if (c.Colony == colony && contracts.TryGetValue(c.Id, out int there) && there != c.There) { c.There = there; Version++; }
            // Contrato que ele não tem mais: encerrou, e o aviso se perdeu. Só vale depois que ele viu a primeira remessa fechar.
            if (!p.Mismatch)
                foreach (var c in Contracts.Where(c => c.Colony == colony && !contracts.ContainsKey(c.Id)).ToList())
                {
                    if (mine.Any(d => d.Contract == c.Id && d.State == DealState.Accepted)) continue;
                    if (map.TryGetValue(c.Id, out var s) ? !Closed(s) : mine.Any(d => d.Id == c.Id)) continue;
                    Remove(c); ContractNews?.Invoke(TradeEvent.Ended, c);
                }
        }

        // ---- save ----

        public byte[] Save()
        {
            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms, Encoding.UTF8))
            {
                w.Write((byte)5); w.Write(Colony); w.Write(Deals.Count);
                foreach (var d in Deals)
                {
                    w.Write(d.Id); w.Write(d.Colony); w.Write(d.With); w.Write(d.Mine); w.Write((byte)d.State); w.Write(d.Left); w.Write(d.Total);
                    WriteGoods(w, d.Give); WriteGoods(w, d.Get);
                    w.Write(d.Repeat); w.Write(d.Contract); w.Write(d.Request); w.Write(d.Paid); WriteGoods(w, d.Rest ?? new List<Good>()); w.Write(d.Note); w.Write(d.Surprise); w.Write(d.Fast); w.Write(d.Proxy); WriteExtra(w, d); w.Write((byte)d.Result); w.Write(d.Raided); WriteGoods(w, d.Lost ?? new List<Good>()); WriteGoods(w, d.Owing ?? new List<Good>()); w.Write((byte)d.Safe.Count); foreach (var x in d.Safe) w.Write(x);
                }
                w.Write(Contracts.Count);
                foreach (var c in Contracts) { w.Write(c.Id); w.Write(c.Colony); w.Write(c.With); w.Write(c.Mine); w.Write(c.Left); w.Write(c.Wait); w.Write(c.Escort); WriteGoods(w, c.Give); WriteGoods(w, c.Get); }
                w.Write(MyRequest != null); if (MyRequest != null) WriteRequest(w, MyRequest);
                w.Write(MySos != null); if (MySos != null) WriteRequest(w, MySos); w.Write(SosWait);
                w.Write(Proxies.Count);
                foreach (var x in Proxies) { w.Write(x.Contract); w.Write(x.Colony); w.Write(x.With); w.Write(x.Trips); w.Write(x.Done); w.Write(x.Wait); w.Write(x.Gone); WriteGoods(w, x.Each); WriteGoods(w, x.Held); WriteGoods(w, x.Owed); WriteGoods(w, x.Rest ?? new List<Good>()); }
                w.Write(trimmed); w.Write(matched.Count); foreach (var m in matched) w.Write(m);
                SaveSocial(w);
                w.Flush();
                return ms.ToArray();
            }
        }

        public void Load(byte[] data)
        {
            Deals.Clear(); Contracts.Clear(); Proxies.Clear(); MyRequest = MySos = dowry = null; SosWait = 0; partners.Clear(); gone.Clear(); trimmed = false; matched.Clear(); ClearSocial(); Version++;
            if (data == null || data.Length == 0) return;
            using (var r = new BinaryReader(new MemoryStream(data), Encoding.UTF8))
            {
                int v = r.ReadByte(); if (v < 1 || v == 3 || v == 4 || v > 5) throw new InvalidDataException(L.T("Registro de trocas de outra versão."));
                Colony = r.ReadUInt64();
                for (int n = r.ReadInt32(); n > 0; n--)
                {
                    var d = new Deal { Id = r.ReadUInt64(), Colony = r.ReadUInt64(), With = r.ReadString(), Mine = r.ReadBoolean(), State = (DealState)r.ReadByte(), Left = r.ReadDouble(), Total = r.ReadDouble(), Give = ReadGoods(r), Get = ReadGoods(r) };
                    if (v >= 2) { d.Repeat = r.ReadInt32(); d.Contract = r.ReadUInt64(); d.Request = r.ReadUInt64(); d.Paid = r.ReadSingle(); d.Rest = Left(ReadGoods(r)); d.Note = r.ReadString(); d.Surprise = r.ReadBoolean(); d.Fast = r.ReadBoolean(); d.Proxy = r.ReadInt32(); }
                    if (v >= 3) { ReadExtra(r, d, false); d.Result = r.ReadByte(); d.Raided = r.ReadBoolean(); d.Lost = Left(ReadGoods(r)); d.Owing = Left(ReadGoods(r)); for (int k = r.ReadByte(); k > 0; k--) d.Safe.Add(r.ReadUInt64()); }
                    Deals.Add(d); Journal.Know(d.With);
                }
                if (v < 2) { trimmed = Deals.Count(d => d.State == DealState.Done) >= 300; return; } // 0.5: só trocas avulsas
                for (int n = r.ReadInt32(); n > 0; n--)
                    Contracts.Add(new Contract { Id = r.ReadUInt64(), Colony = r.ReadUInt64(), With = r.ReadString(), Mine = r.ReadBoolean(), Left = r.ReadInt32(), Wait = r.ReadDouble(), Escort = v >= 3 && r.ReadBoolean(), Give = ReadGoods(r), Get = ReadGoods(r) });
                if (r.ReadBoolean()) MyRequest = ReadRequest(r);
                if (r.ReadBoolean()) MySos = ReadRequest(r); SosWait = r.ReadDouble();
                for (int n = r.ReadInt32(); n > 0; n--)
                    Proxies.Add(new Proxy { Contract = r.ReadUInt64(), Colony = r.ReadUInt64(), With = r.ReadString(), Trips = r.ReadInt32(), Done = r.ReadInt32(), Wait = r.ReadDouble(), Gone = r.ReadBoolean(), Each = ReadGoods(r), Held = ReadGoods(r), Owed = ReadGoods(r), Rest = Left(ReadGoods(r)) });
                trimmed = r.ReadBoolean(); for (int n = r.ReadInt32(); n > 0; n--) matched.Add(r.ReadUInt64());
                if (v >= 3) LoadSocial(r);
            }
        }

        static void WriteRequest(BinaryWriter w, Request q) { w.Write(q.Id); WriteGoods(w, q.Want); WriteGoods(w, q.Pay); w.Write((byte)q.Need); }
        static Request ReadRequest(BinaryReader r) => new Request { Id = r.ReadUInt64(), Want = ReadGoods(r), Pay = ReadGoods(r), Need = r.ReadByte() };

        static void WriteGoods(BinaryWriter w, List<Good> l)
        {
            bool people = l.Any(g => g.Data != null); w.Write((byte)(l.Count | (people ? 128 : 0))); // a marca só existe quando há gente
            foreach (var g in l) { w.Write(g.Tag); w.Write(g.Amount); w.Write(g.Temp); w.Write(g.Rot); w.Write(g.Germ); w.Write(g.Germs); if (people) { w.Write((ushort)(g.Data?.Length ?? 0)); if (g.Data != null) w.Write(g.Data); } }
        }

        static List<Good> ReadGoods(BinaryReader r, int max = 40)
        {
            int n = r.ReadByte(); bool people = n > 127; n &= 127; if (n > max) throw new FormatException();
            var l = new List<Good>();
            for (; n > 0; n--)
            {
                var g = new Good { Tag = Codec.Clip(r.ReadString(), 80), Amount = r.ReadSingle(), Temp = r.ReadSingle(), Rot = r.ReadSingle(), Germ = Codec.Clip(r.ReadString(), 80), Germs = r.ReadInt32() };
                if (people) { int size = r.ReadUInt16(); if (size > People.MaxData) throw new FormatException(); if (size > 0 && (g.Data = r.ReadBytes(size)).Length < size) throw new FormatException(); }
                if (float.IsNaN(g.Amount) || float.IsInfinity(g.Amount) || float.IsNaN(g.Temp) || float.IsNaN(g.Rot) || float.IsInfinity(g.Rot)) throw new FormatException();
                l.Add(g);
            }
            return l;
        }
    }
}
