using System;
using System.Collections.Generic;
using System.Linq;

namespace Intercolonial.Core
{
    public interface ITransport
    {
        ulong LocalId { get; }
        void Send(ulong peer, byte[] data);
    }

    public struct Line { public string From; public string Text; /** Conversa entre centrais, e não da sala. */ public bool Colony; }

    /// <summary>Por que todos estão esperando alguém.</summary>
    public enum Wait : byte { None, Menu, Entering, Slow }

    public enum SessionState { Off, Hosting, Joining, Joined }

    /// <summary>
    /// Sala em estrela: todos falam com o anfitrião, e ele repassa.
    /// Quem fica em silêncio não é removido: gerar um mapa trava o jogo por bastante tempo.
    /// A saída é avisada por quem cuida da conexão, em <see cref="PeerLeft"/>.
    /// </summary>
    public sealed partial class Session
    {
        const double PingEvery = 2, HelloEvery = 2;

        readonly ITransport net;
        readonly string compat;
        public string Name { get; set; }
        public string Compat => compat;
        double now, nextPing, nextHello;
        Place myPlace; string myColony = ""; bool myOnline;
        public byte Face { get; private set; }

        public SessionState State { get; private set; }
        public ulong HostId { get; private set; }
        public string Problem { get; private set; } = "";
        public List<Member> Players { get; } = new List<Member>();
        public List<Line> Log { get; } = new List<Line>();
        public int LogVersion { get; private set; }
        /// <summary>Zero enquanto a partida não começou.</summary>
        public ulong MatchId { get; private set; }
        /// <summary>Partida nova, em que todos começam a colônia juntos. Falso: o anfitrião já estava jogando.</summary>
        public bool FreshMatch { get; private set; }
        /// <summary>O mundo que o anfitrião escolheu, para todos gerarem o mesmo. Vazio se não se sabe.</summary>
        public string World { get; private set; } = "";
        /// <summary>Remetente, texto, e se é conversa entre centrais.</summary>
        public event Action<ulong, string, bool> ChatReceived;
        public event Action<string> Noted;
        public event Action<ulong, byte[]> TradeReceived;

        /// <param name="compat">Versões do mod, do jogo e das DLCs. Precisa ser igual em todos.</param>
        /// <summary>Quem assume a sala quando o anfitrião sai: recebe o antigo, devolve o novo, ou 0 enquanto não se sabe. Sem isto, a sala acaba com ele.</summary>
        public Func<ulong, ulong> NextHost;
        /// <summary>O endereço de cada um na rede local, para o caso de a sala mudar de anfitrião.</summary>
        public Func<ulong, string> AddressOf;
        /// <summary>O anfitrião saiu e a sala está trocando de mãos.</summary>
        public bool Moving { get; private set; }
        const double MoveWait = 60;
        ulong gone; double moveUntil, confirmUntil; readonly HashSet<ulong> unsure = new HashSet<ulong>();

        public Session(ITransport net, string name, string compat)
        {
            this.net = net; Name = name; this.compat = compat;
        }

        public double Now => now;
        public bool Connected => State == SessionState.Hosting || State == SessionState.Joined;

        public void Host()
        {
            Reset(); State = SessionState.Hosting; HostId = net.LocalId;
            Players.Add(new Member { Id = net.LocalId, Name = Name, LatencyMs = 0, LastSeen = now, Place = myPlace, Colony = myColony, Online = myOnline, Face = Face });
            Note(L.T("Sala criada."));
        }

        public void Join(ulong host)
        {
            Reset(); State = SessionState.Joining; HostId = host; nextHello = now;
        }

        public void Stop(string why = "")
        {
            Reset(); Problem = why;
            if (why != "") Noted?.Invoke(why);
        }

        /// <summary>Saves em grupo que o anfitrião conhece, do mais antigo ao mais novo.</summary>
        public ulong[] HostPoints { get; private set; } = new ulong[0];
        public event Action<ulong, bool> SaveWanted;
        ulong lastSave; readonly HashSet<ulong> unheard = new HashSet<ulong>();
        /// <summary>Todos já receberam o aviso do meu último save. Antes disso, fechar o jogo o perderia.</summary>
        public bool SaveHeard => !Connected || unheard.Count == 0;

        public void SetPoints(IList<ulong> points)
        {
            if (State == SessionState.Hosting && !HostPoints.SequenceEqual(points)) { HostPoints = points.ToArray(); SendPlayers(); }
        }

        /// <summary>Esta colônia acabou de salvar. Os outros salvam ao receber isto, antes de qualquer mensagem que eu mande depois.</summary>
        public void AnnounceSave(ulong point, bool auto)
        {
            if (!Connected) return;
            var m = new Msg { Type = MsgType.Save, Id = net.LocalId, Id2 = point, Num = auto ? 1 : 0 };
            lastSave = point; unheard.Clear();
            if (State != SessionState.Hosting) { unheard.Add(HostId); Send(HostId, m); return; }
            foreach (var p in Players) if (p.Id != net.LocalId) unheard.Add(p.Id);
            Broadcast(m);
        }

        /// <summary>Mensagem de comércio para outro jogador. Passa pelo anfitrião, em ordem.</summary>
        public void SendTrade(ulong to, byte[] data)
        {
            if (!Connected) return;
            Send(State == SessionState.Hosting ? to : HostId, new Msg { Type = MsgType.Trade, Id = net.LocalId, Id2 = to, Data = data });
        }

        void Reset()
        {
            State = SessionState.Off; HostId = 0; MatchId = 0; FreshMatch = false; World = ""; HostPoints = new ulong[0]; unheard.Clear(); Moving = false; unsure.Clear(); Problem = ""; Players.Clear(); Log.Clear(); LogVersion++; nextPing = now; ResetClock();
        }

        public void PeerLeft(ulong id)
        {
            if (State == SessionState.Off) return;
            if (State != SessionState.Hosting)
            {
                if (id != HostId || id == 0) return;
                if (NextHost == null || State != SessionState.Joined && !Moving) { Stop(L.T("O anfitrião saiu da sala.")); return; }
                // A sala continua com outro: ninguém perde a partida, a conversa nem o relógio.
                var old = Find(id); if (old != null) { Players.Remove(old); Note(L.T("{0} saiu.", old.Name)); }
                if (!Moving) moveUntil = now + MoveWait;
                Moving = true; gone = id; HostId = 0; State = SessionState.Joining;
                return;
            }
            if (id == net.LocalId) { Stop(L.T("Sua conexão com a Steam caiu e a sala fechou. Crie outra e convide de novo.")); return; }
            var p = Find(id);
            if (p == null) return;
            Players.Remove(p); unheard.Remove(id); unsure.Remove(id);
            Note(L.T("{0} saiu.", p.Name));
            SendPlayers();
        }

        public void Tick(double time)
        {
            now = time;
            TickClock();
            if (Moving) Move();
            if (State == SessionState.Hosting && unsure.Count > 0 && now > confirmUntil) foreach (var id in unsure.ToList()) PeerLeft(id); // saiu junto com o anfitrião
            if (State == SessionState.Joining && HostId != 0 && now >= nextHello)
            {
                nextHello = now + HelloEvery;
                Send(HostId, new Msg { Type = MsgType.Hello, Text = Name, Extra = compat, Num = Face });
            }
            if (Connected && now >= nextPing)
            {
                nextPing = now + PingEvery;
                if (State == SessionState.Hosting) { SendPlayers(); Broadcast(new Msg { Type = MsgType.Ping, Time = now }); }
                else { SendState(); Send(HostId, new Msg { Type = MsgType.Ping, Time = now }); }
            }
        }

        void Move()
        {
            if (now > moveUntil) { Stop(L.T("O anfitrião saiu da sala, e ninguém conseguiu continuar com ela.")); return; }
            if (HostId != 0) return; // já sei quem é: falta ele responder
            ulong next = NextHost(gone);
            if (next == 0 || next == gone || !Moving) return;
            if (next != net.LocalId) { HostId = next; nextHello = now; return; }
            var me = Find(next); if (me == null) { Stop(L.T("O anfitrião saiu da sala.")); return; }
            Players.Remove(me); Players.Insert(0, me); me.LatencyMs = 0;
            Moving = false; State = SessionState.Hosting; HostId = next; unsure.Clear(); unheard.Clear(); confirmUntil = now + MoveWait;
            foreach (var p in Players) { if (p != me) { unsure.Add(p.Id); p.LatencyMs = -1; } p.Arrived = p.Arrived || Playing(p); p.LastSeen = now; }
            skipEntering |= Players.Any(Playing); // a partida já andava: quem ainda está entrando não para ninguém
            Note(L.T("Agora a sala é sua.")); SendState();
        }

        public void StartMatch(ulong id, bool fresh = true, string world = "")
        {
            if (State != SessionState.Hosting) return;
            MatchId = id; FreshMatch = fresh; World = Codec.Clip(world); foreach (var p in Players) p.Arrived = false; ResetClock(); SendPlayers();
        }

        public void SetWorld(string world)
        {
            if (State == SessionState.Hosting && World != world) { World = Codec.Clip(world); SendPlayers(); }
        }

        /// <summary>O que está acontecendo neste PC. Só gera mensagem quando muda; o ping repete, caso se perca.</summary>
        public void SetLocal(Place place, string colony, bool online)
        {
            if (myPlace == place && myColony == colony && myOnline == online) return;
            myPlace = place; myColony = Codec.Clip(colony, Codec.MaxName); myOnline = online;
            if (Connected) SendState();
        }

        public void SetFace(byte face)
        {
            if (Face == face) return;
            Face = face;
            if (Connected) SendState();
        }

        void SendState()
        {
            if (State == SessionState.Hosting) { var me = Find(net.LocalId); me.Hold = myHold; me.Time = myTime; me.Face = Face; Apply(me, myPlace, myColony, myOnline); SendPlayers(); SendClock(); }
            else Send(HostId, new Msg { Type = MsgType.State, Text = myColony, Num = (int)myPlace | (myOnline ? 16 : 0) | (myHold ? 32 : 0) | Face << 8, Time = myTime });
        }

        static void Apply(Member p, Place place, string colony, bool online) { p.Place = place; p.Colony = colony; p.Online = online; }

        /// <returns>Falso se não havia quem ouvisse: o texto deve continuar no campo.</returns>
        public bool Say(string text)
        {
            text = Codec.Clip(text).Trim();
            bool colony = myPlace == Place.Colony;
            if (text.Length == 0 || !Connected || colony && (!myOnline || !Players.Any(p => p.Online && p.Id != net.LocalId))) return false;
            if (State == SessionState.Hosting) Relay(net.LocalId, text, colony);
            else Send(HostId, new Msg { Type = MsgType.Chat, Text = text, Num = colony ? 1 : 0 });
            return true;
        }

        public void Receive(ulong from, byte[] data)
        {
            var m = Codec.Decode(data);
            if (m == null || State == SessionState.Off) return;
            if (State == SessionState.Hosting) HostReceive(from, m);
            else if (from == HostId) ClientReceive(m);
        }

        static string Versions(string c)
        {
            var p = c.Split('|'); if (p.Length != 3) return Codec.Clip(c, 80);
            return p[2] == "1" ? L.T("mod {0}, jogo {1}, com Spaced Out!", p[0], p[1]) : L.T("mod {0}, jogo {1}, sem Spaced Out!", p[0], p[1]);
        }

        void HostReceive(ulong from, Msg m)
        {
            var p = Find(from);
            if (m.Type == MsgType.Hello)
            {
                // Quem recusa manda o motivo, e não o texto: cada um lê no próprio idioma.
                bool other = m.Extra != compat;
                if (other || p == null && Players.Count >= Codec.MaxPlayers) { Send(from, new Msg { Type = MsgType.Reject, Extra = other ? compat : "" }); return; }
                if (p == null)
                {
                    p = new Member { Id = from, Name = Codec.Clip(m.Text, Codec.MaxName), Arrived = MatchId != 0, Face = (byte)m.Num };
                    Players.Add(p);
                    Note(L.T("{0} entrou.", p.Name));
                }
                p.LastSeen = now; unsure.Remove(from);
                Send(from, new Msg { Type = MsgType.Welcome, Id = MatchId });
                SendPlayers();
                return;
            }
            if (p == null) { Send(from, new Msg { Type = MsgType.Again }); return; } // não está na lista: que se apresente
            p.LastSeen = now;
            if (m.Type == MsgType.Chat) Relay(from, m.Text, m.Num == 1);
            else if (m.Type == MsgType.State)
            {
                var place = (Place)(m.Num & 15);
                bool online = (m.Num & 16) != 0;
                string colony = Codec.Clip(m.Text, Codec.MaxName);
                byte face = (byte)(m.Num >> 8);
                bool held = p.Hold;
                p.Hold = (m.Num & 32) != 0; p.Time = m.Time;
                if (held != p.Hold) SendClock();
                if (place > Place.NoHub || p.Place == place && p.Colony == colony && p.Online == online && p.Face == face) return;
                p.Face = face; Apply(p, place, colony, online); SendPlayers(); SendClock();
            }
            else if (m.Type == MsgType.Save)
            {
                foreach (var o in Players) if (o.Id != from && o.Id != net.LocalId) Send(o.Id, new Msg { Type = MsgType.Save, Id = from, Id2 = m.Id2, Num = m.Num });
                Send(from, new Msg { Type = MsgType.SaveAck, Id2 = m.Id2 });
                SaveWanted?.Invoke(m.Id2, m.Num == 1);
            }
            else if (m.Type == MsgType.SaveAck) { if (m.Id2 == lastSave) unheard.Remove(from); }
            else if (m.Type == MsgType.Trade)
            {
                if (m.Id2 == net.LocalId) TradeReceived?.Invoke(from, m.Data);
                else if (Find(m.Id2) != null) Send(m.Id2, new Msg { Type = MsgType.Trade, Id = from, Id2 = m.Id2, Data = m.Data });
            }
            else if (m.Type == MsgType.Clock) SetClock(from, (m.Num & 4) != 0, m.Num & 3, (m.Num & 8) != 0);
            else Heartbeat(p, m);
        }

        void ClientReceive(Msg m)
        {
            if (m.Type == MsgType.Reject) { Stop(m.Extra == "" ? L.T("A sala está cheia.") : L.T("Versões diferentes.\nAnfitrião: {0}\nVocê: {1}", Versions(m.Extra), Versions(compat))); return; }
            if (m.Type == MsgType.Welcome)
            {
                if (State == SessionState.Joining) { State = SessionState.Joined; MatchId = m.Id; Note(Moving ? L.T("Agora o anfitrião é {0}.", NameOf(HostId)) : L.T("Você entrou na sala.")); Moving = false; SendState(); }
                return;
            }
            if (State != SessionState.Joined) return;
            if (m.Type == MsgType.Again) { State = SessionState.Joining; return; }
            var host = Find(HostId);
            if (host != null) host.LastSeen = now;
            switch (m.Type)
            {
                case MsgType.Players:
                    foreach (var n in m.Players)
                    {
                        var old = Find(n.Id);
                        n.LastSeen = now;
                        if (n.Id == HostId) n.LatencyMs = old?.LatencyMs ?? -1;
                    }
                    if (Players.Count > 0)
                    {
                        foreach (var n in m.Players) if (Find(n.Id) == null) Note(L.T("{0} entrou.", n.Name));
                        foreach (var o in Players) if (!m.Players.Exists(n => n.Id == o.Id)) Note(L.T("{0} saiu.", o.Name));
                    }
                    Players.Clear(); Players.AddRange(m.Players); MatchId = m.Id; FreshMatch = m.Num == 1; World = m.Extra;
                    var points = new ulong[m.Data.Length / 8]; Buffer.BlockCopy(m.Data, 0, points, 0, points.Length * 8);
                    if (!points.SequenceEqual(HostPoints)) HostPoints = points;
                    break;
                case MsgType.Clock: ReadClock(m); break;
                case MsgType.Save: Send(HostId, new Msg { Type = MsgType.SaveAck, Id2 = m.Id2 }); SaveWanted?.Invoke(m.Id2, m.Num == 1); break;
                case MsgType.SaveAck: if (m.Id2 == lastSave) unheard.Clear(); break;
                case MsgType.Trade: if (m.Id2 == net.LocalId) TradeReceived?.Invoke(m.Id, m.Data); break;
                case MsgType.Chat: ShowChat(m.Id, m.Text, m.Num == 1); break;
                default: if (host != null) Heartbeat(host, m); break;
            }
        }

        void Heartbeat(Member p, Msg m)
        {
            if (m.Type == MsgType.Ping) Send(p.Id, new Msg { Type = MsgType.Pong, Time = m.Time });
            else if (m.Type == MsgType.Pong) p.LatencyMs = (int)Math.Max(0, Math.Min(99999, (now - m.Time) * 1000));
        }

        /// <summary>Entre colônias, só recebe quem está com a central ligada. Sem energia, a mensagem se perde.</summary>
        void Relay(ulong from, string text, bool colony)
        {
            if (colony && !Find(from).Online) return;
            foreach (var p in Players)
            {
                if (colony ? !p.Online : p.Place == Place.Colony) continue;
                if (p.Id == net.LocalId) ShowChat(from, text, colony);
                else Send(p.Id, new Msg { Type = MsgType.Chat, Id = from, Text = text, Num = colony ? 1 : 0 });
            }
        }

        void ShowChat(ulong from, string text, bool colony)
        {
            Add(new Line { From = Find(from)?.Name ?? "?", Text = text, Colony = colony });
            ChatReceived?.Invoke(from, text, colony);
        }

        /// <summary>Algo que se ouviu no rádio, só para a conversa deste PC.</summary>
        public void Overhear(string text) => Add(new Line { Text = text, Colony = true });

        void Note(string text) { Add(new Line { Text = text }); Noted?.Invoke(text); }

        void Add(Line line)
        {
            Log.Add(line); LogVersion++;
            if (Log.Count > 100) Log.RemoveAt(0);
        }

        void SendPlayers()
        {
            if (AddressOf != null) foreach (var p in Players) p.Address = p.Id == net.LocalId ? "" : AddressOf(p.Id) ?? "";
            var data = new byte[HostPoints.Length * 8]; Buffer.BlockCopy(HostPoints, 0, data, 0, data.Length);
            Broadcast(new Msg { Type = MsgType.Players, Id = MatchId, Num = FreshMatch ? 1 : 0, Extra = World, Players = Players.ToList(), Data = data });
        }

        void Broadcast(Msg m)
        {
            foreach (var p in Players) if (p.Id != net.LocalId) Send(p.Id, m);
        }

        void Send(ulong to, Msg m) => net.Send(to, Codec.Encode(m));
        Member Find(ulong id) => Players.FirstOrDefault(p => p.Id == id);
    }
}
