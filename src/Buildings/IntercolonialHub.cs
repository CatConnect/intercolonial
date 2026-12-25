using System.Collections.Generic;
using System.Linq;
using Intercolonial.Core;
using Intercolonial.UI;
using KSerialization;
using UnityEngine;

namespace Intercolonial.Buildings
{
    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed class IntercolonialHub : KMonoBehaviour, ISim200ms
    {
        /// <summary>Tempo ligada até captar sinais: meio ciclo. Vale uma vez por colônia e não se perde ao faltar energia.</summary>
        public const float SearchTime = 300f;
        public static readonly HashedString ContactPort = "IntercolonialContact";
        [MyCmpGet] private LogicPorts ports;
        [MyCmpReq] private RadioChat radio;
        /// <summary>Obras embaladas, daqui ou recebidas: esperam uma troca ou uma tela vazia.</summary>
        public readonly List<Good> Arts = new List<Good>();
        [Serialize] private List<string> artTags = new List<string>(), artSigns = new List<string>();
        [Serialize] private List<string> news = new List<string>(), page = new List<string>();
        /// <summary>Quantas edições do jornal já saíram.</summary>
        [Serialize] public int Edition;
        /// <summary>A última página publicada.</summary>
        internal List<News> Page => page.Select(News.Load).Where(n => n != null).ToList();

        [Serialize] private float searched;
        [Serialize] private byte[] ledger;
        /// <summary>Saves em grupo de que esta colônia participou, do mais antigo ao mais novo.</summary>
        [Serialize] public List<ulong> Points = new List<ulong>();
        public SavePoints Saves { get; private set; }
        /// <summary>Tempo de jogo desde o último save.</summary>
        public float SinceSave;
        [MyCmpAdd] private Notifier notifier;
        [Serialize] private HashSet<ulong> found = new HashSet<ulong>();
        public Trading Trading { get; private set; }
        readonly Dictionary<string, Notification> notes = new Dictionary<string, Notification>();

        [MyCmpReq] private Operational operational;
        [MyCmpReq] private EnergyConsumer energy;
        [MyCmpGet] private BuildingEnabledButton enable;
        [MyCmpReq] private KBatchedAnimController anim;
        [MyCmpReq] private KSelectable selectable;

        /// <summary>Tempo até firmar o contato com uma colônia que aparece depois da primeira busca.</summary>
        const float LockTime = 15f;
        /// <summary>Quanto do sinal de cada colônia já foi captado, de 0 a 1.</summary>
        readonly Dictionary<ulong, float> signals = new Dictionary<ulong, float>();
        public bool Searching => operational.IsOperational && searched < SearchTime;
        public float Signal(ulong player) => found.Contains(player) ? 1 : signals.TryGetValue(player, out var v) ? v : 0;
        /// <summary>Muda a cada transmissão captada.</summary>
        public int Step => Mathf.FloorToInt(listening / 9f);
        float listening, talking; string look = ""; int stage;

        static IntercolonialHub instance;
        /// <summary>Ao trocar de cena, o jogo destrói tudo sem chamar OnCleanUp: aí a central conta como inexistente.</summary>
        public static IntercolonialHub Instance => instance == null ? null : instance;
        /// <summary>Ligada e com sinal: pode falar com outras colônias.</summary>
        public bool Online => operational.IsOperational && searched >= SearchTime;
        public float Progress => Mathf.Clamp01(searched / SearchTime);
        public bool Found(ulong player) => found.Contains(player);
        bool Tuning { get { foreach (var s in signals) if (!found.Contains(s.Key)) return true; return false; } }

        /// <summary>O que impede a central de funcionar, ou null.</summary>
        public string Problem => operational.IsOperational ? null
            : enable != null && !enable.IsEnabled ? L.T("A central está desativada.")
            : !energy.IsPowered ? L.T("A central está sem energia. Ligue-a à rede elétrica para procurar outras colônias.")
            : L.T("A central não está funcionando.");

        GameClock clock;
        protected override void OnSpawn()
        {
            base.OnSpawn();
            anim.animScale *= 0.6f; // a arte original é bem maior que o lugar dela
            Look();
            instance = this;
            Trading = new Trading(Match.NewId(), DockStock.Instance, (to, data) => Mod.Room?.Session.SendTrade(to, data), Match.NewId);
            try { Trading.Load(ledger); }
            catch (System.Exception e) { Mod.Log("Registro de trocas ilegível: " + e); LedgerBroken = true; }
            Trading.Happened += OnTrade; Trading.Diverged += OnDiverged; Trading.Sought += OnSought; Trading.Called += OnCalled; Trading.Hailed += OnHailed; Trading.ContractNews += OnContract;
            for (int i = 0; i < artTags.Count && i < artSigns.Count; i++) { var g = new Good { Tag = artTags[i], Amount = 1, Temp = 300, Germ = artSigns[i] }; Buildings.Arts.Learn(g); Arts.Add(g); }
            clock = GameClock.Instance; clock.Subscribe((int)GameHashes.NewDay, OnNewDay); // o aviso de ciclo novo é do relógio, não do jogo
            if (Mod.Room == null) return;
            Saves = new SavePoints(Mod.Room.Session, Points, Match.NewId, Handle);
            Saves.GaveUp += () => Notify("save", L.T("Esta colônia não conseguiu salvar com o grupo"), L.T("Confira o espaço em disco e salve de novo. As trocas continuam valendo."), NotificationType.Bad);
            Mod.Room.Session.TradeReceived += OnTradeMessage;
            Mod.Room.Session.SaveWanted += OnSaveWanted;
            Mod.Room.Session.ChatReceived += OnChat;
            Mod.Room.Session.Noted += OnNote;
        }

        protected override void OnCleanUp()
        {
            if (instance == this) instance = null;
            if (clock != null) clock.Unsubscribe((int)GameHashes.NewDay, OnNewDay);
            Unhook();
            base.OnCleanUp();
        }

        void Unhook()
        {
            if (Mod.Room != null) { Mod.Room.Session.TradeReceived -= OnTradeMessage; Mod.Room.Session.SaveWanted -= OnSaveWanted; Mod.Room.Session.ChatReceived -= OnChat; Mod.Room.Session.Noted -= OnNote; }
        }

        /// <summary>Esta central foi embora com a cena antiga, mas ainda ouve a sala.</summary>
        bool Gone { get { if (this != null) return false; Unhook(); return true; } }

        // Só consome energia quando está "ativa", então ela fica ativa sempre que pode funcionar.
        public void Sim200ms(float dt)
        {
            if (operational.IsActive != operational.IsOperational) operational.SetActive(operational.IsOperational);
            Listen(dt); bool reach = Online && Contacts > 0; ports?.SendSignal(ContactPort, reach ? 1 : 0); radio.Offer(reach);
            SinceSave += dt;
            if (!LedgerBroken) Trading?.Travel(dt); // a carga já despachada chega mesmo com a central desligada
        }

        [System.Runtime.Serialization.OnSerializing]
        void OnSerializing() { artTags = Arts.Select(g => g.Tag).ToList(); artSigns = Arts.Select(g => g.Germ).ToList(); if (Trading != null && !LedgerBroken) ledger = Trading.Save(); }

        /// <summary>O registro veio de outra versão do mod: fica guardado como está, e esta colônia não negocia.</summary>
        public bool LedgerBroken { get; private set; }

        public void ClearNote(string key) { if (notes.TryGetValue(key, out var n)) n.Clear(); }

        void OnSaveWanted(ulong point, bool auto) { if (!Gone && Game.Instance.GameStarted()) Saves.Want(point, auto); }
        void OnTradeMessage(ulong from, byte[] data) { if (!Gone) Saves.Trade(from, data); }

        void Handle(ulong from, byte[] data) => Trading.Receive(from, Mod.Room.Session.Players.Find(p => p.Id == from)?.Colony ?? "", data);

        void OnDiverged(Partner p)
        {
            string who = Ui.Safe(Mod.Room.Session.NameOf(p.Player));
            Mod.Log("Registros diferentes de outra colônia: faltam " + p.Missing.Count + " aqui" + (p.Behind ? ", e sobra alguma" : "") + ".");
            if (p.Missing.Count > 0) Notify("diverged" + p.Colony, L.T("Contas a acertar com {0}", who), L.T("A outra colônia tem trocas fechadas que faltam no registro desta.\n\nClique para acertar."), NotificationType.BadMinor);
        }

        void OnSought(Partner p)
        {
            if (p.Request == null) { ClearNote("sought" + p.Player); return; }
            Heard(p.Player); Talk(); Sounds.Near(Sounds.Signal);
            Notify("sought" + p.Player, L.T("Pedido no rádio de {0}", Ui.Safe(Mod.Room.Session.Players.Find(x => x.Id == p.Player)?.Colony)), L.T("Procura: {0}\nPaga: {1}\n\nClique para atender.", DockStock.Show(p.Request.Want), DockStock.Show(p.Request.Pay)), NotificationType.Event);
        }

        // ---- socorro ----

        /// <summary>O que falta de verdade, pelos alertas do próprio jogo: 1, comida; 2, oxigênio; 0, nada.</summary>
#if DEV
        public static int DevNeed;
#endif
        public int Need
        {
            get
            {
#if DEV
                if (DevNeed > 0) return DevNeed;
#endif
                int world = gameObject.GetMyWorldId(); var u = ColonyDiagnosticUtility.Instance;
                bool Bad(string id) { var d = u.GetDiagnostic(id, world); var o = d == null ? ColonyDiagnostic.DiagnosticResult.Opinion.Normal : d.LatestResult.opinion; return o >= ColonyDiagnostic.DiagnosticResult.Opinion.DuplicantThreatening && o <= ColonyDiagnostic.DiagnosticResult.Opinion.Concern; /* o amarelo já conta: a ajuda precisa chegar antes do pior */ }
                return u == null ? 0 : Bad(nameof(BreathabilityDiagnostic)) ? 2 : Bad(nameof(FoodDiagnostic)) ? 1 : 0;
            }
        }
        public static string Lacking(int need) => need == 2 ? L.T("oxigênio") : L.T("comida");

        void OnCalled(Partner p)
        {
            if (p.Sos == null) { ClearNote("sos" + p.Player); return; }
            Heard(p.Player); Talk(); Sounds.Near(Sounds.Signal);
            Notify("sos" + p.Player, L.T("SOCORRO de {0}: falta {1}", Ui.Safe(Mod.Room.Session.Players.Find(x => x.Id == p.Player)?.Colony), Lacking(p.Sos.Need)), L.T("A primeira ajuda chega em instantes.\n\nClique para mandar."), NotificationType.Bad);
        }

        // ---- papo no rádio ----

        float hailed = -1000;
        /// <summary>Um duplicante daqui acabou de conversar.</summary>
        internal void Chatted(string name)
        {
            Trading.Hail();
            var p = Mod.Room?.Session.Players.Where(x => x.Online && Found(x.Id)).OrderBy(x => UnityEngine.Random.value).FirstOrDefault();
            if (p != null) Report("chat", p.Colony, STRINGS.UI.StripLinkFormatting(name), "", p.Id);
        }

        /// <summary>Alguém de lá conversou: um dos nossos que esteja acordado estava do outro lado do rádio.</summary>
        void OnHailed(Partner p)
        {
            float now = GameClock.Instance.GetTime(); if (!Online || now - hailed < 100) return;
            var m = Components.LiveMinionIdentities.Items.Where(x => x != null && !x.HasTag(GameTags.Asleep) && !x.HasTag(GameTags.Incapacitated) && !x.GetComponent<Klei.AI.Effects>().HasEffect(RadioChat.Tired)).OrderBy(x => UnityEngine.Random.value).FirstOrDefault();
            if (m == null) return;
            hailed = now; RadioChat.Give(m.gameObject); Talk();
            PopFXManager.Instance.SpawnFX(Faces.Of(p.Player), L.T("Papo com {0}", Ui.Safe(Mod.Room.Session.NameOf(p.Player))), m.transform, Vector3.up * 1.5f, 4f);
        }

        // ---- jornal ----

        void Report(string kind, string who, string what, string icon, ulong player)
        {
            var m = Mod.Room?.Session.Players.Find(x => x.Id == player);
            news.Add(new News { Kind = kind, Who = who, What = what, Icon = icon, Cycle = GameUtil.GetCurrentCycle(), Face = m == null ? -1 : m.Face }.Save());
            if (news.Count > 40) news.RemoveAt(0);
        }

        /// <summary>O jornal sai na virada do ciclo, junto com o save do jogo, se houver o que contar.</summary>
        void OnNewDay(object _) { if (!Gone) Publish(2); }
        internal void Publish(int least)
        {
            var all = news.Select(News.Load).Where(n => n != null).ToList(); if (all.Count < least) return;
            // Um quadrinho por assunto, do mais curioso ao mais comum.
            var best = all.AsEnumerable().Reverse().GroupBy(n => n.Kind + n.Who).Select(g => g.First()).OrderByDescending(n => n.Weight).Take(4).ToList();
            page = best.Select(n => n.Save()).ToList(); news.Clear(); Edition++;
            if (notes.TryGetValue("news", out var old)) old.Clear();
            var note = new Notification(L.T("Saiu o Jornal Intercolonial"), NotificationType.Neutral, (l, d) => L.T("Edição {0}: {1}\n\nClique para ler.", Edition, best[0].Title), expires: true, custom_click_callback: __ => Newspaper.Open(), clear_on_click: true);
            notes["news"] = note; notifier.Add(note);
        }

        void OnContract(TradeEvent e, Contract c)
        {
            Mod.Log("Contrato #" + c.Id % 1000 + " " + e + ", faltavam " + c.Left + ".");
            string who = Ui.Safe(c.With), key = "contract" + c.Id;
            if (e == TradeEvent.Finished) Report("done", c.With, "", c.Get.Concat(c.Give).First().Tag, Trading.PlayerOf(c.Colony));
            if (e == TradeEvent.Stalled) Notify(key, L.T("Contrato com {0} esperando", who), c.Full ? L.T("A remessa anterior ainda espera espaço na sua doca. Ligue o cano de saída.\n\nO contrato continua sozinho depois.") : c.Why != "" ? L.T("{0}\n\nO contrato continua sozinho depois.", c.Why) : L.T("Falta mercadoria na sua doca para a próxima remessa:\n{0}\n\nEle continua sozinho quando houver.", DockStock.Show(c.Give)), NotificationType.BadMinor);
            else if (e == TradeEvent.Ended) { Sounds.Ui(Sounds.Undone); Notify(key, L.T("{0} encerrou o contrato", who), L.T("O que já saiu ainda chega."), NotificationType.Neutral); }
            else if (e == TradeEvent.Finished) Notify(key, L.T("Contrato com {0} cumprido", who), L.T("Todas as remessas foram feitas."), NotificationType.Good, true);
        }

        void OnTrade(TradeEvent e, Deal d)
        {
            Mod.Log("Troca #" + d.Id % 1000 + " " + e + ": envio " + DockStock.Show(d.Give) + ", recebo " + DockStock.Show(d.Get) + ".");
            string who = Ui.Safe(d.With), mine = DockStock.Show(d.Give), theirs = DockStock.Show(d.Get), key = "trade" + d.Id;
            if (e == TradeEvent.Closed && d.Mine && d.Request != 0 && d.Get.Count == 0) Report("help", d.With, mine, d.Give.First().Tag, Trading.PlayerOf(d.Colony));
            if (e == TradeEvent.Closed) Sounds.Ui(Sounds.Closed);
            else if (e == TradeEvent.Refused || e == TradeEvent.Failed) Sounds.Ui(Sounds.Undone);
            else if (e == TradeEvent.Arrived) { if (d.Proxy < 0) { Sounds.Ui(Sounds.Arrived); Notify(key, L.T("O procurador em {0} prestou contas", who), (d.Proxy == -1 ? L.T("Nenhuma remessa saiu enquanto você esteve fora.") : d.Proxy == -2 ? L.T("1 remessa feita enquanto você esteve fora.") : L.T("{0} remessas feitas enquanto você esteve fora.", -1 - d.Proxy)) + "\n\n" + L.T("A sua parte e o que sobrou: {0}", theirs), NotificationType.Good, false, DockStock.Where(d.Get)); }
                if (d.Contract != 0) return; var first = d.Get.First(); Report(d.Fast ? "sos" : d.Surprise ? "surprise" : Buildings.Arts.Is(first.Tag) ? "art" : "trade", d.With, theirs, first.Tag, Trading.PlayerOf(d.Colony)); Sounds.Ui(Sounds.Arrived); Cheer(); } // a rotina de um contrato não interrompe ninguém
            string words = d.Note == "" ? "" : "\n\n\"" + Ui.Safe(d.Note) + "\"";
            if (e == TradeEvent.Offered && d.Surprise) { Talk(); Notify(key, L.T("{0} mandou uma caixa-surpresa", who), L.T("Ninguém sabe o que tem dentro.") + words + "\n\n" + L.T("Clique para aceitar ou recusar."), NotificationType.Event); }
            else if (e == TradeEvent.Offered) { Talk(); Notify(key, L.T("Proposta de {0}", who), L.T("Recebemos: {0}\nEnviamos: {1}{2}\n\nClique para responder.", theirs, mine, (d.Repeat < 0 ? L.T("\n\nContrato: repete até um dos dois encerrar.") : d.Repeat > 1 ? L.T("\n\nContrato: repete {0} vezes.", d.Repeat) : "")), NotificationType.Event); }
            else if (e == TradeEvent.Closed) Notify(key, d.Fast ? L.T("Socorro de {0} a caminho", who) : L.T("Troca fechada com {0}", who), d.Surprise && !d.Mine ? L.T("A caixa-surpresa está a caminho.") : (d.Get.Count > 0 ? L.T("A caminho: {0}", theirs) + "\n" : "") + L.T("Enviado: {0}", mine), NotificationType.Good, true);
            else if (e == TradeEvent.Refused) Notify(key, L.T("{0} recusou a troca", who), L.T("A mercadoria continua na sua doca."), NotificationType.Neutral, true);
            else if (e == TradeEvent.Withdrawn) Notify(key, L.T("{0} retirou a proposta", who), d.Surprise ? L.T("O que havia na caixa vai continuar um mistério.") : L.T("Oferecia: {0}", theirs), NotificationType.Neutral, true);
            else if (e == TradeEvent.Failed) Notify(key, L.T("Troca com {0} desfeita", who), L.T("Faltou mercadoria numa das docas, ou a proposta não valia mais. Nada foi perdido."), NotificationType.BadMinor);
            else if (e == TradeEvent.Arrived) Notify(key, L.T("Carga de {0} chegou", who), (d.Surprise ? L.T("Na caixa-surpresa havia: ") : "") + theirs + words + "\n\n" + (d.Rest != null ? L.T("Parte dela espera espaço na doca.") : d.Get.All(g => Buildings.Arts.Is(g.Tag)) ? L.T("Está guardada na Central. Selecione uma tela ou base vazia igual à dela para expor.") : d.Get.All(g => DockStock.Instance.Sort(g.Tag) != 0) ? L.T("Sai pelo cano de saída da doca.") : L.T("Está ao lado da doca.")), NotificationType.Good, false, DockStock.Where(d.Get));
        }

        void Update()
        {
            if (GameVersion.CanSave()) Saves?.Pump(Time.realtimeSinceStartupAsDouble, GroupSave.Follow);
            var s = Mod.Room?.Session;
            if (s != null && s.Moving) return; // a sala está mudando de mãos: ninguém saiu de verdade
            if (s == null || !s.Connected) { Trading.Pump(Time.realtimeSinceStartupAsDouble, new ulong[0], Online); return; }
            var there = new List<ulong>();
            foreach (var p in s.Players) if (p.Id != Mod.Room.LocalId && p.Place == Place.Colony) there.Add(p.Id);
            if (!LedgerBroken) Trading.Pump(Time.realtimeSinceStartupAsDouble, there, Online);
        }

        /// <summary>A busca anda sozinha enquanto há energia: capta sinais, firma o contato e avisa quando acha alguém.</summary>
        void Listen(float dt)
        {
            bool first = Searching;
            if (operational.IsOperational)
            {
                listening += dt; if (talking > 0) talking -= dt;
                if (first)
                {
                    searched += dt;
                    int now = Mathf.FloorToInt(Progress * 4);
                    if (now > stage && now < 4) Bubble("crew_state_noisey", now == 1 ? L.T("Chiado...") : now == 2 ? L.T("Tem algo aí!") : L.T("Quase..."));
                    stage = now;
                }
                var s = Mod.Room?.Session;
                if (s != null && s.Connected)
                    foreach (var p in s.Players.ToArray())
                    {
                        if (p.Id == Mod.Room.LocalId || found.Contains(p.Id)) continue;
                        if (!p.Online) { signals.Remove(p.Id); continue; }
                        signals.TryGetValue(p.Id, out float v);
                        signals[p.Id] = v = first ? Progress : v + dt / LockTime;
                        if (v >= 1) Discover(p);
                    }
                else signals.Clear();
                if (first && !Searching && Contacts == 0) Bubble("crew_state_noisey", L.T("Antena calibrada!"));
            }
            Look();
        }

        void Discover(Member p)
        {
            if (!found.Add(p.Id)) return;
            signals.Remove(p.Id);
            Notify("found" + p.Id, L.T("Colônia encontrada: {0}", Ui.Safe(p.Colony)), L.T("A central captou o sinal da colônia de {0}.\n\nClique para abrir a central.", Ui.Safe(p.Name)), NotificationType.Good);
            PopFXManager.Instance.SpawnFX(Faces.Of(p.Face), Ui.Safe(p.Colony), transform, Vector3.up * 2.5f, 5f);
            Sounds.Ui(Sounds.Found);
            Talk(); Crew.React(gameObject, Db.Get().Emotes.Minion.Cheer, Db.Get().ChoreTypes.EmoteHighPriority);
        }

        /// <summary>Quem manda mensagem já se apresentou: não falta sintonizar.</summary>
        void Heard(ulong from) { var p = Mod.Room.Session.Players.Find(x => x.Id == from); if (Online && p != null && p.Online) Discover(p); }

        float cheered = -1000;
        /// <summary>Festa pela carga: no máximo uma por ciclo e sem tirar ninguém da comida ou da cama.</summary>
        void Cheer()
        {
            float now = GameClock.Instance.GetTime();
            if (DockStock.Landing == null || now - cheered < 600) return;
            cheered = now; Crew.React(DockStock.Landing, Db.Get().Emotes.Minion.ClapCheer, Db.Get().ChoreTypes.Emote);
        }

        void Bubble(string sprite, string text) => PopFXManager.Instance.SpawnFX(Assets.GetSprite(sprite), text, transform, Vector3.up * 2.5f, 3f);

        /// <summary>A central transmite por alguns segundos.</summary>
        public void Talk(float seconds = 7) { talking = seconds; Look(); }

        void Look()
        {
            string want = !operational.IsOperational ? "off" : talking > 0 ? "broadcasting" : Searching || Tuning ? "working_loop" : "on";
            if (want != look) { look = want; anim.Play(want, want == "off" || want == "on" ? KAnim.PlayMode.Once : KAnim.PlayMode.Loop); }
            Status.Set(selectable, Status.Search, operational.IsOperational && Searching, this);
            Status.Set(selectable, Status.Contact, Online, this);
        }

        /// <summary>Colônias já encontradas que respondem agora.</summary>
        public int Contacts { get { int n = 0; var s = Mod.Room?.Session; if (s != null && s.Connected) foreach (var p in s.Players) if (p.Online && Found(p.Id)) n++; return n; } }

        void OnChat(ulong from, string text, bool colony)
        {
            if (Gone || !colony) return;
            Talk();
            if (from == Mod.Room.LocalId) return;
            Heard(from);
            if (HubSideScreen.IsOpen) { Sounds.Near(Sounds.Signal); return; }
            string who = Ui.Safe(Mod.Room.Session.NameOf(from));
            Notify("chat" + from, L.T("Mensagem de {0}", who), L.T("{0}: {1}\n\nClique para responder.", who, Ui.Safe(text)), NotificationType.Event);
        }

        void OnNote(string text) { if (!Gone) Notify("room", Ui.Safe(text), L.T("Veja a sala em Multijogador, no menu de pausa."), NotificationType.Neutral, true); }

        /// <summary>Notificação normal do jogo. Uma nova com a mesma chave substitui a anterior, para não encher a tela.</summary>
        public void Notify(string key, string title, string tip, NotificationType type, bool expires = false, GameObject focus = null)
        {
            if (notes.TryGetValue(key, out var old)) old.Clear();
            var n = new Notification(title, type, (list, data) => tip, expires: expires,
                custom_click_callback: _ => Open(focus), clear_on_click: true, show_dismiss_button: !expires);
            notes[key] = n;
            notifier.Add(n);
        }

        void Open(GameObject focus)
        {
            if (focus == null) focus = gameObject;
            SelectTool.Instance.SelectAndFocus(focus.transform.GetPosition(), focus.GetComponent<KSelectable>(), Vector3.zero);
        }

        /// <summary>Quem abriu o painel já viu as mensagens.</summary>
        public void ClearChatNotes()
        {
            foreach (var n in notes) if (n.Key.StartsWith("chat")) n.Value.Clear();
        }

        /// <summary>Coloca a central perto do Portal, no primeiro espaço livre com piso.</summary>
        public static void PlaceNextTo(GameObject telepad)
        {
            var def = Assets.GetBuildingDef(IntercolonialHubConfig.ID);
            if (def == null || telepad == null) { Mod.Log("Central não criada: faltou o Portal ou a construção."); return; }
            int pad = Grid.PosToCell(telepad);
            foreach (int dx in new[] { 3, 4, 5, -3, -4, -5, -6, -7, 6, 7 })
            {
                int cell = Grid.OffsetCell(pad, dx, 0);
                if (!Fits(cell)) continue;
                def.Build(cell, Orientation.Neutral, null, new[] { SimHashes.IronOre.CreateTag() }, 295f, false);
                Mod.Log("Central criada a " + dx + " blocos do Portal.");
                return;
            }
            Mod.Log("Central não criada: sem espaço livre perto do Portal.");
        }

        static bool Fits(int cell)
        {
            for (int x = 0; x < 2; x++)
            {
                if (!Grid.IsValidBuildingCell(Grid.OffsetCell(cell, x, -1)) || !Grid.Solid[Grid.OffsetCell(cell, x, -1)]) return false;
                for (int y = 0; y < 2; y++)
                {
                    int c = Grid.OffsetCell(cell, x, y);
                    if (!Grid.IsValidBuildingCell(c) || Grid.Solid[c] || Grid.Objects[c, (int)ObjectLayer.Building] != null) return false;
                }
            }
            return true;
        }
    }
}
