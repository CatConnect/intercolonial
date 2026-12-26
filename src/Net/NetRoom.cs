using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using Intercolonial.Core;

namespace Intercolonial.Net
{
    /// <summary>A sala deste PC, seja pela Steam ou direto por IP. Só uma das duas de cada vez.</summary>
    public sealed class NetRoom : ITransport
    {
        internal static string Lost => L.T("A conexão caiu. Tentando de novo...");
        static string Home => L.T("mesma casa");
        const string IdKey = "IntercolonialLanId", NameKey = "IntercolonialName", AddressKey = "IntercolonialAddress";

        readonly SteamRoom steam; // nulo quando a Steam não está disponível
        readonly ulong lanId;
        LanLink lan; bool lanBusy;
        LanFinder announcer, finder; double nextDescribe;

        public Session Session { get; }
        public string Status { get; internal set; } = "";
        public bool HasSteam => steam != null;
        public bool IsLan => lan != null;
        public bool InRoom => IsLan || steam != null && steam.InRoom;
        public bool Busy => lanBusy || steam != null && steam.Busy;
        public ulong LocalId => IsLan || steam == null ? lanId : steam.LocalId;
        /// <summary>Os IPs deste PC, para passar aos amigos. O do Radmin vem primeiro.</summary>
        public List<KeyValuePair<string, string>> Addresses { get; private set; } = new List<KeyValuePair<string, string>>();
        public event System.Action Opened;

        public NetRoom(string compat, bool useSteam)
        {
#if DEV
            // Dois jogos no mesmo PC: o segundo precisa de outro número.
            if (!ulong.TryParse(System.Environment.GetEnvironmentVariable("INTERCOLONIAL_ID"), out lanId))
#endif
            if (!ulong.TryParse(KPlayerPrefs.GetString(IdKey, ""), out lanId) || lanId == 0)
            {
                lanId = Match.NewId(); KPlayerPrefs.SetString(IdKey, lanId.ToString()); KPlayerPrefs.Save();
            }
            Session = new Session(this, KPlayerPrefs.GetString(NameKey, L.T("Jogador")), compat); Session.SetFace(Faces.Mine);
            Session.NextHost = old => IsLan ? LanHeir() : steam?.Owner ?? 0;
            Session.AddressOf = who => IsLan ? lan.AddressOf(who) : "";
            if (useSteam) steam = new SteamRoom(this);
        }

        internal void Open() => Opened?.Invoke();
        public void JoinFromCommandLine() => steam?.JoinFromCommandLine();
        public void Create() => steam?.Create();
        public void Invite() => steam?.Invite();

        /// <summary>Último IP usado, para não digitar de novo.</summary>
        public static string LastAddress
        {
            get => KPlayerPrefs.GetString(AddressKey, "");
            private set { KPlayerPrefs.SetString(AddressKey, value); KPlayerPrefs.Save(); }
        }

        /// <summary>Sem a Steam não há de onde tirar o nome: o jogador escolhe.</summary>
        public void Rename(string name)
        {
            name = Codec.Clip(name.Trim(), 32); if (name == "") name = L.T("Jogador");
            Session.Name = name; KPlayerPrefs.SetString(NameKey, name); KPlayerPrefs.Save();
        }

        public void CreateLan()
        {
            if (Busy) return;
            Leave();
            var at = IPAddress.Any;
#if DEV
            at = IPAddress.Loopback; // nos testes, só este PC
#endif
            try { lan = LanLink.Host(lanId, at); }
            catch (SocketException e) { Status = L.T("Não foi possível abrir a sala: a porta está em uso. Se você acabou de fechar uma sala, espere um minuto e tente de novo."); Mod.Log(Status + " " + e.SocketErrorCode); return; }
            Addresses = FindAddresses(); announcer = LanFinder.Announce(at); nextDescribe = 0;
            Session.Host(); Mod.Log("Sala na rede local criada.");
        }

        double nextTry;
        /// <summary>
        /// Na rede local não há a Steam para apontar o novo anfitrião: é quem entrou primeiro na sala.
        /// Ele abre a sala no próprio PC e os outros ligam para o IP que o anfitrião antigo tinha passado.
        /// </summary>
        ulong LanHeir()
        {
            var heir = Session.Players.FirstOrDefault(); double now = Session.Now;
            if (heir == null || now < nextTry) return 0;
            nextTry = now + 2;
            if (heir.Id == lanId)
            {
                CloseLan(0);
                var at = IPAddress.Any;
#if DEV
                at = IPAddress.Loopback;
#endif
                try { lan = LanLink.Host(lanId, at); } catch (SocketException e) { Mod.Log("Ainda não deu para continuar com a sala: " + e.SocketErrorCode); lan = LanLink.Idle(lanId); return 0; }
                Addresses = FindAddresses(); announcer = LanFinder.Announce(at); nextDescribe = 0; Status = "";
                Mod.Log("Esta sala passou para este PC."); return lanId;
            }
            if (heir.Address == "") return 0;
            CloseLan(0); lan = LanLink.Join(lanId, heir.Address, LanLink.DefaultPort, 60); Status = L.T("O anfitrião saiu. Passando a sala para {0}...", heir.Name);
            return heir.Id;
        }

        public void JoinLan(string address)
        {
            if (Busy) return;
            Leave();
            if (!LanLink.Parse(address, out string host, out int port)) { Status = L.T("Esse IP não está completo. Ele tem quatro números, como 26.10.20.30."); return; }
            LastAddress = address.Trim();
            if (!System.Net.IPAddress.TryParse(host, out _)) Core.Journal.Know(host); lan = LanLink.Join(lanId, host, port); lanBusy = true; Status = L.T("Procurando a sala em {0}...", host);
        }

        public void Leave()
        {
            steam?.Close();
            CloseLan(0);
            Session.Stop(); Status = "";
        }

        /// <summary>O jogo está fechando: despede-se, para os outros não ficarem esperando.</summary>
        public void Quit() { Search(false); CloseLan(400); }

        void CloseLan(int wait) { lan?.Close(wait); lan = null; lanBusy = false; announcer?.Close(); announcer = null; }

        /// <summary>Liga e desliga a procura por salas na rede. Só com a tela de rede local aberta.</summary>
        public void Search(bool on)
        {
            if (on == (finder != null)) return;
            if (on) finder = LanFinder.Search(Networks()); else { finder.Close(); finder = null; }
        }
        public List<FoundRoom> Found => finder?.Rooms() ?? new List<FoundRoom>();
        /// <summary>A sala encontrada usa o mesmo mod e o mesmo jogo que este PC?</summary>
        public bool Matches(FoundRoom r) => r.Compat == Codec.Clip(Session.Compat, 80);

#if DEV
        /// <summary>Entra na sala do jogador simulado, sem passar pela rede.</summary>
        internal void DevJoin(ulong host) { Leave(); steam.DevEnter(); Session.Join(host); }
#endif

        public void Send(ulong peer, byte[] data)
        {
#if DEV
            if (Dev.Bot.Take(peer, data)) return;
#endif
            if (IsLan) lan.Send(peer, data); else steam?.Send(peer, data);
        }

        public void Tick(double now)
        {
            Session.Tick(now);
#if DEV
            Dev.Bot.Tick(now);
#endif
            if (IsLan) ReadLan(); else steam?.Read();
            if (announcer != null && now >= nextDescribe)
            {
                nextDescribe = now + 1;
                announcer.Describe(lanId, Session.Name, Session.Compat, Session.Players.Count, Session.MatchId != 0);
            }
            if (InRoom && !lanBusy && Session.State == SessionState.Off)
            {
                // A sessão terminou sozinha (recusa ou anfitrião saiu): larga a sala também.
                string why = Session.Problem;
                steam?.Close(); CloseLan(0); Status = why;
            }
        }

        void ReadLan()
        {
            while (lan != null && lan.TryNext(out var e))
                switch (e.Kind)
                {
                    case LanEventKind.Up:
                        if (Session.State == SessionState.Hosting) break; // ele se apresenta em seguida
                        lanBusy = false; Status = "";
                        // Depois de uma queda, a sessão continua de onde estava.
                        if (Session.State == SessionState.Off || Session.HostId != e.Peer) Session.Join(e.Peer);
                        break;
                    case LanEventKind.Data: Session.Receive(e.Peer, e.Data); break;
                    case LanEventKind.Down:
                        if (Session.State == SessionState.Hosting || e.Clean) Session.PeerLeft(e.Peer); else Status = Lost;
                        break;
                    case LanEventKind.Failed: Leave(); Status = e.Text; Mod.Log("Rede local: " + e.Text); return;
                }
        }

        /// <summary>Cada IP deste PC com o endereço que alcança todos daquela rede.</summary>
        static List<KeyValuePair<IPAddress, IPAddress>> Networks()
        {
            var list = new List<KeyValuePair<IPAddress, IPAddress>>();
#if DEV
            list.Add(new KeyValuePair<IPAddress, IPAddress>(IPAddress.Loopback, IPAddress.Loopback)); return list;
#else
            try
            {
                foreach (var n in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (n.OperationalStatus != OperationalStatus.Up || n.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    foreach (var a in n.GetIPProperties().UnicastAddresses)
                    {
                        if (a.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                        var ip = a.Address.GetAddressBytes(); var mask = a.IPv4Mask?.GetAddressBytes();
                        if (mask == null || mask.All(b => b == 0)) mask = new byte[] { 255, 255, 255, 0 };
                        list.Add(new KeyValuePair<IPAddress, IPAddress>(a.Address, new IPAddress(ip.Select((b, i) => (byte)(b | ~mask[i])).ToArray())));
                    }
                }
            }
            catch (Exception e) { Mod.Log("Redes não encontradas: " + e.Message); }
            return list;
#endif
        }

        static bool Private(IPAddress a) { var b = a.GetAddressBytes(); return b[0] == 10 || b[0] == 192 && b[1] == 168 || b[0] == 172 && b[1] >= 16 && b[1] < 32; }

        static List<KeyValuePair<string, string>> FindAddresses()
        {
            var list = new List<KeyValuePair<string, string>>();
            try
            {
                foreach (var n in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (n.OperationalStatus != OperationalStatus.Up || n.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    // Programas que juntam redes, e a placa da casa. Adaptadores de máquinas virtuais e outras VPNs só confundiriam.
                    string known = new[] { "Radmin", "Hamachi", "ZeroTier" }.FirstOrDefault(k => (n.Name + n.Description).IndexOf(k, StringComparison.OrdinalIgnoreCase) >= 0);
                    bool card = n.NetworkInterfaceType == NetworkInterfaceType.Ethernet || n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211;
                    bool home = known == null && card && !new[] { "virtual", "vethernet", "hyper-v", "vmware", "tap-", "vpn", "bluetooth" }.Any(k => (n.Name + " " + n.Description).IndexOf(k, StringComparison.OrdinalIgnoreCase) >= 0);
                    foreach (var a in n.GetIPProperties().UnicastAddresses)
                    {
                        string ip = a.Address.ToString();
                        if (a.Address.AddressFamily == AddressFamily.InterNetwork && !ip.StartsWith("169.254.")) list.Add(new KeyValuePair<string, string>(ip, known == "Radmin" ? "Radmin VPN" : known ?? (home && Private(a.Address) ? Home : n.Name)));
                    }
                }
            }
            catch (Exception e) { Mod.Log("IPs não encontrados: " + e.Message); }
            int Rank(string v) => v == "Radmin VPN" ? 0 : v == Home ? 1 : v == "Hamachi" || v == "ZeroTier" ? 2 : 3;
            list = list.OrderBy(a => Rank(a.Value)).ToList();
            var useful = list.Where(a => Rank(a.Value) < 3).ToList();
            return (useful.Count > 0 ? useful : list).Take(4).ToList();
        }
    }
}
