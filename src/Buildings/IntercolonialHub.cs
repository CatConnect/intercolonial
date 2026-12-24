using System.Collections.Generic;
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
            : enable != null && !enable.IsEnabled ? "A central está desativada."
            : !energy.IsPowered ? "A central está sem energia. Ligue-a à rede elétrica para procurar outras colônias."
            : "A central não está funcionando.";

        protected override void OnSpawn()
        {
            base.OnSpawn();
            anim.animScale *= 0.6f; // a arte original é bem maior que o lugar dela
            Look();
            instance = this;
            Trading = new Trading(Match.NewId(), DockStock.Instance, (to, data) => Mod.Room?.Session.SendTrade(to, data), Match.NewId);
            try { Trading.Load(ledger); }
            catch (System.Exception e) { Mod.Log("Registro de trocas ilegível: " + e); LedgerBroken = true; }
            Trading.Happened += OnTrade;
            if (Mod.Room == null) return;
            Saves = new SavePoints(Mod.Room.Session, Points, Match.NewId, Handle);
            Saves.GaveUp += () => Notify("save", "Esta colônia não conseguiu salvar com o grupo", "Confira o espaço em disco e salve de novo. As trocas continuam valendo.", NotificationType.Bad);
            Mod.Room.Session.TradeReceived += OnTradeMessage;
            Mod.Room.Session.SaveWanted += OnSaveWanted;
            Mod.Room.Session.ChatReceived += OnChat;
            Mod.Room.Session.Noted += OnNote;
        }

        protected override void OnCleanUp()
        {
            if (instance == this) instance = null;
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
            Listen(dt);
            SinceSave += dt;
            if (!LedgerBroken) Trading?.Travel(dt); // a carga já despachada chega mesmo com a central desligada
        }

        [System.Runtime.Serialization.OnSerializing]
        void OnSerializing() { if (Trading != null && !LedgerBroken) ledger = Trading.Save(); }

        /// <summary>O registro veio de outra versão do mod: fica guardado como está, e esta colônia não negocia.</summary>
        public bool LedgerBroken { get; private set; }

        public void ClearNote(string key) { if (notes.TryGetValue(key, out var n)) n.Clear(); }

        void OnSaveWanted(ulong point, bool auto) { if (!Gone && Game.Instance.GameStarted()) Saves.Want(point, auto); }
        void OnTradeMessage(ulong from, byte[] data) { if (!Gone) Saves.Trade(from, data); }

        void Handle(ulong from, byte[] data) => Trading.Receive(from, Mod.Room.Session.Players.Find(p => p.Id == from)?.Colony ?? "", data);

        void OnTrade(TradeEvent e, Deal d)
        {
            string who = Ui.Safe(d.With), mine = DockStock.Show(d.Give), theirs = DockStock.Show(d.Get), key = "trade" + d.Id;
            if (e == TradeEvent.Closed) Sounds.Ui(Sounds.Closed);
            else if (e == TradeEvent.Refused || e == TradeEvent.Failed) Sounds.Ui(Sounds.Undone);
            else if (e == TradeEvent.Arrived) { Sounds.Ui(Sounds.Arrived); Cheer(); }
            if (e == TradeEvent.Offered) { Talk(); Notify(key, "Proposta de " + who, "Recebemos: " + theirs + "\nEnviamos: " + mine + "\n\nClique para responder.", NotificationType.Event); }
            else if (e == TradeEvent.Closed) Notify(key, "Troca fechada com " + who, (d.Get.Count > 0 ? "A caminho: " + theirs + "\n" : "") + "Enviado: " + mine, NotificationType.Good, true);
            else if (e == TradeEvent.Refused) Notify(key, who + " recusou a troca", "A mercadoria continua na sua doca.", NotificationType.Neutral, true);
            else if (e == TradeEvent.Withdrawn) Notify(key, who + " retirou a proposta", "Oferecia: " + theirs, NotificationType.Neutral, true);
            else if (e == TradeEvent.Failed) Notify(key, "Troca com " + who + " desfeita", "Faltou mercadoria numa das docas, ou a proposta não valia mais. Nada foi perdido.", NotificationType.BadMinor);
            else if (e == TradeEvent.Arrived) Notify(key, "Carga de " + who + " chegou", theirs + "\n\nEstá ao lado da doca.", NotificationType.Good, false, DockStock.Landing);
        }

        void Update()
        {
            if (GameVersion.CanSave()) Saves?.Pump(Time.realtimeSinceStartupAsDouble, GroupSave.Follow);
            var s = Mod.Room?.Session;
            if (s == null || !s.Connected) { Trading.Pump(Time.realtimeSinceStartupAsDouble, new ulong[0], false); return; }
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
                    if (now > stage && now < 4) Bubble("crew_state_noisey", now == 1 ? "Chiado..." : now == 2 ? "Tem algo aí!" : "Quase...");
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
                if (first && !Searching && Contacts == 0) Bubble("crew_state_noisey", "Antena calibrada!");
            }
            Look();
        }

        void Discover(Member p)
        {
            if (!found.Add(p.Id)) return;
            signals.Remove(p.Id);
            Notify("found" + p.Id, "Colônia encontrada: " + Ui.Safe(p.Colony), "A central captou o sinal da colônia de " + Ui.Safe(p.Name) + ".\n\nClique para abrir a central.", NotificationType.Good);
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
        public void Talk() { talking = 7f; Look(); }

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
            Notify("chat" + from, "Mensagem de " + who, who + ": " + Ui.Safe(text) + "\n\nClique para responder.", NotificationType.Event);
        }

        void OnNote(string text) { if (!Gone) Notify("room", Ui.Safe(text), "Veja a sala em Multijogador, no menu de pausa.", NotificationType.Neutral, true); }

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
