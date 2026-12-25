using System;
using System.Runtime.InteropServices;
using Intercolonial.Core;
using Steamworks;

namespace Intercolonial.Net
{
    /// <summary>Sala da Steam e envio de mensagens entre os membros dela.</summary>
    sealed class SteamRoom
    {
        const int Channel = 73;
        const string Key = "intercolonial";

        readonly IntPtr[] inbox = new IntPtr[32];
        CSteamID lobby = CSteamID.Nil;
        bool busy;

        // Guardados em campos: se forem coletados, a Steam deixa de avisar.
        readonly Callback<GameLobbyJoinRequested_t> joinAsked;
        readonly Callback<LobbyChatUpdate_t> members;
        readonly Callback<SteamNetworkingMessagesSessionRequest_t> sessionAsked;
        readonly Callback<SteamNetworkingMessagesSessionFailed_t> sessionFailed;

        readonly NetRoom room;
        Session Session => room.Session;
        string Status { get => room.Status; set => room.Status = value; }
        public bool InRoom => lobby != CSteamID.Nil;
        public bool Busy => busy;
        public ulong LocalId => SteamUser.GetSteamID().m_SteamID;

        public SteamRoom(NetRoom room)
        {
            this.room = room; Session.Name = SteamFriends.GetPersonaName();
            joinAsked = Callback<GameLobbyJoinRequested_t>.Create(e => Join(e.m_steamIDLobby));
            members = Callback<LobbyChatUpdate_t>.Create(OnMembers);
            sessionAsked = Callback<SteamNetworkingMessagesSessionRequest_t>.Create(OnSessionAsked);
            sessionFailed = Callback<SteamNetworkingMessagesSessionFailed_t>.Create(e =>
            {
                if (IsMember(e.m_info.m_identityRemote.GetSteamID64())) Status = NetRoom.Lost;
                Mod.Log("Falha de conexão: " + e.m_info.m_szEndDebug);
            });
            SteamNetworkingUtils.InitRelayNetworkAccess();
        }

        /// <summary>Convite aceito com o jogo fechado: a Steam abre o jogo com o número da sala.</summary>
        public void JoinFromCommandLine()
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < args.Length; i++)
                if (args[i] == "+connect_lobby" && ulong.TryParse(args[i + 1], out var id)) Join(new CSteamID(id));
        }

        /// <summary>Pedidos à Steam em andamento. Cada um lembra se ainda interessa: "Cancelar" ou um pedido novo o invalida.</summary>
        readonly System.Collections.Generic.HashSet<object> pending = new System.Collections.Generic.HashSet<object>();
        int request;

        void Ask<T>(SteamAPICall_t call, Action<T, bool> done, Func<T, ulong> room)
        {
            int mine = ++request; busy = true;
            CallResult<T> r = null;
            r = CallResult<T>.Create((e, failed) =>
            {
                pending.Remove(r);
                if (mine == request) { busy = false; done(e, failed); }
                else if (!failed && room(e) != 0) SteamMatchmaking.LeaveLobby(new CSteamID(room(e)));
            });
            pending.Add(r); r.Set(call);
        }

        public void Create()
        {
            if (busy) return;
            room.Leave(); Status = L.T("Criando a sala...");
            Ask<LobbyCreated_t>(SteamMatchmaking.CreateLobby(ELobbyType.k_ELobbyTypeFriendsOnly, Codec.MaxPlayers), OnCreated, e => e.m_ulSteamIDLobby);
        }

        void OnCreated(LobbyCreated_t e, bool failed)
        {
            if (failed || e.m_eResult != EResult.k_EResultOK)
            {
                Status = L.T("A Steam não criou a sala. Confira a conexão e tente de novo."); Mod.Log(Status + " " + e.m_eResult); return;
            }
            lobby = new CSteamID(e.m_ulSteamIDLobby);
            SteamMatchmaking.SetLobbyData(lobby, Key, Codec.Protocol.ToString());
            Status = ""; Session.Host(); Mod.Log("Sala criada.");
        }

        void Join(CSteamID id)
        {
            // Já está nela e respondendo: só mostra. Se a conexão caiu, sai e entra de novo.
            if (id == lobby && (Session.State == SessionState.Hosting || Session.State == SessionState.Joined && Session.HostQuiet < 6 && Status != NetRoom.Lost)) { room.Open(); return; }
            room.Leave(); Status = L.T("Entrando na sala...");
            Ask<LobbyEnter_t>(SteamMatchmaking.JoinLobby(id), OnEntered, e => e.m_ulSteamIDLobby);
            room.Open();
        }

        void OnEntered(LobbyEnter_t e, bool failed)
        {
            if (failed || e.m_EChatRoomEnterResponse != (uint)EChatRoomEnterResponse.k_EChatRoomEnterResponseSuccess)
            {
                Status = e.m_EChatRoomEnterResponse == (uint)EChatRoomEnterResponse.k_EChatRoomEnterResponseFull ? L.T("A sala está cheia.") : L.T("Não foi possível entrar na sala. Ela pode ter sido fechada.");
                Mod.Log(Status + " " + e.m_EChatRoomEnterResponse); return;
            }
            lobby = new CSteamID(e.m_ulSteamIDLobby);
            if (SteamMatchmaking.GetLobbyData(lobby, Key) != Codec.Protocol.ToString())
            {
                room.Leave(); Status = L.T("Vocês estão com versões diferentes do mod. Instalem o mesmo arquivo."); return;
            }
            Status = ""; Session.Join(SteamMatchmaking.GetLobbyOwner(lobby).m_SteamID); Mod.Log("Entrou na sala da Steam.");
        }

        public void Invite()
        {
            if (!InRoom) return;
            if (SteamUtils.IsOverlayEnabled()) { Status = ""; SteamFriends.ActivateGameOverlayInviteDialog(lobby); }
            else Status = L.T("A interface da Steam dentro do jogo está desligada. Convide pela lista de amigos: botão direito no amigo, Convidar para jogar.");
        }

        /// <summary>Larga a sala da Steam e desiste de pedidos em andamento.</summary>
        public void Close()
        {
            if (InRoom)
                foreach (var p in Session.Players)
                    if (p.Id != LocalId) { var id = Identity(p.Id); SteamNetworkingMessages.CloseSessionWithUser(ref id); }
            LeaveLobby(); busy = false; request++;
        }

        /// <summary>O dono da sala. Quando ele sai, a própria Steam passa a sala para outro.</summary>
        public ulong Owner => InRoom ? SteamMatchmaking.GetLobbyOwner(lobby).m_SteamID : 0;

        void LeaveLobby()
        {
            if (InRoom) SteamMatchmaking.LeaveLobby(lobby);
            lobby = CSteamID.Nil;
        }

        void OnMembers(LobbyChatUpdate_t e)
        {
            if (e.m_ulSteamIDLobby != lobby.m_SteamID) return;
            if ((e.m_rgfChatMemberStateChange & (uint)EChatMemberStateChange.k_EChatMemberStateChangeEntered) == 0)
                Session.PeerLeft(e.m_ulSteamIDUserChanged);
        }

        void OnSessionAsked(SteamNetworkingMessagesSessionRequest_t e)
        {
            var id = e.m_identityRemote;
            if (IsMember(id.GetSteamID64())) SteamNetworkingMessages.AcceptSessionWithUser(ref id);
        }

#if DEV
        internal void DevEnter() => lobby = new CSteamID(1);
#endif

        bool IsMember(ulong user)
        {
            if (!InRoom) return false;
#if DEV
            if (user == Dev.Bot.Id) return true;
#endif
            int n = SteamMatchmaking.GetNumLobbyMembers(lobby);
            for (int i = 0; i < n; i++)
                if (SteamMatchmaking.GetLobbyMemberByIndex(lobby, i).m_SteamID == user) return true;
            return false;
        }

        static SteamNetworkingIdentity Identity(ulong user)
        {
            var id = new SteamNetworkingIdentity(); id.SetSteamID64(user); return id;
        }

        public void Send(ulong peer, byte[] data)
        {
            var id = Identity(peer);
            var pin = GCHandle.Alloc(data, GCHandleType.Pinned);
            try
            {
                const int reliable = 8, restartIfBroken = 32;
                var r = SteamNetworkingMessages.SendMessageToUser(ref id, pin.AddrOfPinnedObject(), (uint)data.Length, reliable | restartIfBroken | 1 /* sem esperar para juntar mensagens */, Channel);
                if (r != EResult.k_EResultOK) Mod.Log("Envio falhou: " + r);
            }
            finally { pin.Free(); }
        }

        public void Read()
        {
            int n;
            do
            {
                n = SteamNetworkingMessages.ReceiveMessagesOnChannel(Channel, inbox, inbox.Length);
                for (int i = 0; i < n; i++)
                {
                    try
                    {
                        var m = SteamNetworkingMessage_t.FromIntPtr(inbox[i]);
                        ulong from = m.m_identityPeer.GetSteamID64();
                        if (m.m_cbSize <= 0 || m.m_cbSize > Codec.MaxBytes || !IsMember(from)) continue;
                        var data = new byte[m.m_cbSize];
                        Marshal.Copy(m.m_pData, data, 0, data.Length);
                        if (Status == NetRoom.Lost) Status = "";
                        Session.Receive(from, data);
                    }
                    finally { SteamNetworkingMessage_t.Release(inbox[i]); }
                }
            } while (n == inbox.Length);
        }
    }
}
