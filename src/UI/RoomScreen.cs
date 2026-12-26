using System.Linq;
using Intercolonial.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Intercolonial.UI
{
    /// <summary>Tela "Multijogador", aberta pelo menu principal ou pelo menu de pausa.</summary>
    public sealed class RoomScreen : KModalScreen
    {
        static RoomScreen open;
        GameObject top, foot;
        static bool waiting;
        Chat chat;
        string shown;
        KInputTextField refocus; int at; KButton copy;

        void Copy()
        {
            GUIUtility.systemCopyBuffer = Mod.Diagnosis();
            copy.GetComponentInChildren<LocText>().text = L.T("Copiado!");
        }

        static bool lanPage; static string address, player;

        public static void Open()
        {
            waiting = true;
            OpenIfWaiting();
        }

        /// <summary>Um convite pode chegar durante um carregamento. A tela abre assim que houver onde mostrá-la.</summary>
        internal static void OpenIfWaiting()
        {
            if (!waiting) return;
            if (open != null) { waiting = false; return; }
            // Dentro do jogo, divide a camada com o menu de pausa; em outra, ficaria atrás dele.
            Transform parent = null;
            if (GameScreenManager.Instance != null) parent = SpeedControlScreen.Instance == null ? null : GameScreenManager.Instance.ssOverlayCanvas.transform.Find("MiddleCenter - InFrontOfEverything");
            else if (Match.InMenu && FrontEndManager.Instance != null) parent = FrontEndManager.Instance.transform;
            if (parent == null) return;
            waiting = false;
            var go = new GameObject("IntercolonialRoomScreen", typeof(RectTransform)) { layer = parent.gameObject.layer };
            go.transform.SetParent(parent, false);
            Ui.Fill(go);
            open = go.AddComponent<RoomScreen>();
        }

        public static void Close() { if (open != null) open.Deactivate(); }

        public override float GetSortKey() => 110f; // acima do menu de pausa

        protected override void OnPrefabInit()
        {
            base.OnPrefabInit();
            GroupSave.Forget();
            var panel = Ui.Box(gameObject, "Panel", true, 0, 0, Ui.Dark);
            var r = (RectTransform)panel.transform;
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f); r.sizeDelta = new Vector2(640, 0);
            panel.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            Ui.TitleBar(panel, L.T("MULTIJOGADOR"), Deactivate);
            var body = Ui.Box(panel, "Body", true, 20, 8);
            top = Ui.Box(body, "Players", true, 0, 8);
            chat = new Chat(body, 110, false);
            foot = Ui.Box(body, "Buttons", false, 0, 8);
            var help = Ui.Box(body, "Help", false, 0, 8); Ui.Size(Ui.Label(help, "", "style_bodyTextGrey").gameObject, 0, -1, 1);
            copy = Ui.Button(help, L.T("Copiar diagnóstico"), Copy, false, 160, 24, L.T("Algo deu errado? Copia o que aconteceu na partida, sem nome nem IP de ninguém, para você colar numa mensagem."));
            Refresh(); Ui.Pop(panel);
        }

        readonly System.Collections.Generic.HashSet<ulong> seen = new System.Collections.Generic.HashSet<ulong>();

        protected override void OnCleanUp() { if (open == this) open = null; Mod.Room?.Search(false); base.OnCleanUp(); }

        void Update() => Refresh();

        void Refresh()
        {
            var room = Mod.Room; var s = room.Session;
            // Só remonta quando algo visível muda. A conversa nunca é remontada: apagaria o que está sendo escrito.
            // Procura só enquanto a lista está à vista.
            room.Search((lanPage || !room.HasSteam) && !s.Connected && s.State == SessionState.Off && !room.Busy);
            var found = room.Found;
            string now = string.Join(",", found.Select(f => f.Id + f.Address + f.Name + f.Players + f.Playing)) + "|" + lanPage + "|" + s.State + "|" + SharedWorld.Maps + room.Status + "|" + room.Busy + "|" + s.MatchId + "|" + s.HostPoints.LastOrDefault() + "|" + Match.InMenu + "|"
                + string.Join(",", s.Players.Select(p => p.Id + p.Name + p.Place + p.Colony + p.Face + "/" + (s.Now - p.LastSeen > 10)));
            if (now != shown)
            {
                // Uma sala que aparece não pode tirar o campo de quem está escrevendo o IP.
                var inUse = GetComponentsInChildren<KInputTextField>().FirstOrDefault(f => f.isFocused && f.transform.IsChildOf(top.transform)); string field = inUse?.name; int caret = inUse?.caretPosition ?? 0;
                shown = now; Build(room, s);
                if (field != null) foreach (var f in top.GetComponentsInChildren<KInputTextField>()) if (f.name == field) { f.ActivateInputField(); refocus = f; at = caret; }
            }
            else if (refocus != null) { refocus.MoveTextEnd(false); refocus.caretPosition = at; refocus = null; }
            if (s.Connected) chat.Refresh();
        }

        void Build(Net.NetRoom room, Session s)
        {
            Ui.Clear(top); Ui.Clear(foot);
            chat.Box.SetActive(s.Connected && Match.InMenu);
            if (!s.Connected)
            {
                bool working = room.Busy || s.State == SessionState.Joining;
                Route.Create(Ui.Box(top, "Sky", true, 14, 0, new Color32(20, 23, 32, 255)), Ui.Sprite("Asteroid_sandstone"), Ui.Sprite("Asteroid_forest"), Faces.Of(s.Face), () => Mathf.SmoothStep(0, 1, Mathf.PingPong(Time.unscaledTime / 5, 1)), 84, true);
                if (working || room.Status != "" || !lanPage && room.HasSteam) Ui.Label(top, room.Status != "" ? Ui.Safe(room.Status) : working ? L.T("Falando com o anfitrião...")
                    : L.T("Cada jogador cuida da própria colônia, no próprio asteroide. As Centrais Intercoloniais colocam todas em contato."), "style_bodyTextWhite", TextAlignmentOptions.Center);
                if (working) { Ui.Button(foot, L.T("Cancelar"), room.Leave, false, -1, 48); return; }
                if (lanPage || !room.HasSteam) { LanPage(room); return; }
                Ui.Choice(foot, Ui.Sprite("ic_asteroid"), L.T("Rede local ou Radmin"), L.T("Na mesma casa, ou de longe com o Radmin VPN."), () => { lanPage = true; room.Leave(); }, false);
                Ui.Choice(foot, Ui.Sprite("starmap_rocket"), L.T("Criar sala"), L.T("Convide seus amigos da Steam. Para entrar na sala de um amigo, aceite o convite dele."), room.Create, true);
                return;
            }

            bool host = s.State == SessionState.Hosting;
            var crew = Ui.Box(top, "Crew", false, 0, 8);
            foreach (var p in s.Players) PlayerCard(crew, p, s);
            for (int i = s.Players.Count; i < Codec.MaxPlayers; i++)
            {
                var row = Card(crew, "EmptySlot", new Color32(45, 49, 63, 255));
                Portrait(row, Faces.Unknown, new Color(1, 1, 1, 0.25f));
                Ui.Label(row, L.T("Vaga livre"), "style_bodyTextGrey", TextAlignmentOptions.Center, false);
                if (i == s.Players.Count && room.IsLan)
                {
                    if (host && room.Addresses.Count > 0) Ui.Button(row, L.T("Copiar IP"), () => GUIUtility.systemCopyBuffer = room.Addresses[0].Key, false, -1, 26, L.T("Copia {0} para você mandar ao amigo.", room.Addresses[0].Key));
                }
                else if (i == s.Players.Count) Ui.Button(row, L.T("Convidar amigo"), room.Invite, false, -1, 26, L.T("Abre a lista de amigos da Steam."));
            }

            var same = Match.InMenu && s.MatchId != 0 && !host ? GroupSave.Matching(s.HostPoints) : null;
            string say = room.Status != "" ? room.Status : same != null ? L.T("A partida continua. Sua colônia: {0}, ciclo {1}.{2}", same.Colony, same.Cycle, (same.Same ? "" : L.T(" É anterior ao save do anfitrião. Se faltar alguma troca, a sua Central acerta as contas."))) : Match.InMenu && s.MatchId != 0 ? L.T("A partida está em andamento. Crie uma colônia nova, no asteroide que o anfitrião escolheu, ou carregue a sua.") : "";
            if (say == "" || room.Status == "")
                if (Match.InMenu && s.Players.Exists(p => p.Colony != "")) say = (L.T("{0} Quem já está numa colônia só conversa pela Central.", say)).Trim();
            if (host && room.IsLan && s.Players.Count < Codec.MaxPlayers)
                Ui.Label(top, room.Addresses.Count == 0 ? L.T("Não achei o IP deste PC. Veja no Radmin ou nas configurações de rede do Windows.")
                    : L.T("Seu amigo entra com este IP: {0}", string.Join(L.T("  ou  "), room.Addresses.Select(a => "<b>" + a.Key + "</b> (" + Ui.Safe(a.Value) + ")"))), "style_bodyTextWhite", TextAlignmentOptions.Center);
            if (say != "") Ui.Label(top, Ui.Safe(say), "style_bodyTextWhite", TextAlignmentOptions.Center);

            if (host && Match.InMenu && s.MatchId == 0)
            {
                var row = Ui.Box(top, "Maps", false, 0, 8);
                Ui.Size(Ui.Label(row, L.T("Mapa dos amigos"), "style_bodyTextWhite", wrap: false).gameObject, 0, -1, 1);
                Ui.Button(row, L.T("Irmão do seu"), () => SharedWorld.Maps = 1, SharedWorld.Maps == 1, 130, 28, L.T("O mesmo asteroide e as mesmas regras, mas cada colônia com um mapa próprio. O que falta em uma pode sobrar na outra: é melhor para trocar."));
                Ui.Button(row, L.T("Igual ao seu"), () => SharedWorld.Maps = 0, SharedWorld.Maps == 0, 130, 28, L.T("Todas as colônias começam no mesmo mapa, com tudo no mesmo lugar."));
                Ui.Button(row, L.T("Cada um escolhe"), () => SharedWorld.Maps = 2, SharedWorld.Maps == 2, 150, 28, L.T("Cada colônia escolhe o próprio tipo de asteroide. As regras também são de cada um, e o céu é o mesmo para todos."));
            }

            Ui.Button(foot, L.T("Sair da sala"), room.Leave, false, -1, 40);
            if (!Match.InMenu)
            {
                if (SecondChance.Possible) Ui.Button(foot, L.T("Fundar outra colônia"), SecondChance.Ask, false, -1, 40, L.T("Recomeça do zero, na mesma partida e com os mesmos amigos."));
                Ui.Button(foot, L.T("Voltar"), Deactivate, true, -1, 40);
            }
            else if (s.MatchId != 0)
            {
                Ui.Button(foot, L.T("Carregar colônia"), Match.LoadColony, false, -1, 40); Ui.Button(foot, L.T("Nova colônia"), Match.NewColony, same == null, -1, 40);
                if (same != null) Ui.Button(foot, L.T("Continuar"), () => Match.Continue(same), true, -1, 40, L.T("{0} O que você jogou sozinho depois dele fica de fora.", (same.Same ? L.T("Carrega a sua colônia do mesmo instante do save do anfitrião.") : L.T("Carrega o último save que vocês fizeram juntos."))));
            }
            else if (host)
            {
                Ui.Button(foot, L.T("Continuar uma salva"), Match.LoadColony, false, -1, 40, L.T("Carregue a sua colônia. Os amigos recebem um botão para carregar a deles, do mesmo instante."));
                Ui.Button(foot, L.T("Começar partida"), Match.NewColony, true, -1, 40, L.T("Você escolhe o asteroide e as regras. Os amigos vão para o mesmo tipo de asteroide, cada um na própria colônia, e escolhem os próprios duplicantes."));
            }
            else Ui.Size(Ui.Label(foot, s.Players.Exists(p => p.Id == s.HostId && p.Place == Place.Choosing) ? L.T("O anfitrião está escolhendo o asteroide") : L.T("Esperando o anfitrião começar"), "style_bodyTextWhite", TextAlignmentOptions.Center).gameObject, -1, -1, 1);
        }

        /// <summary>Jogar por IP: na mesma rede ou com um programa que junta as redes, como o Radmin VPN.</summary>
        void LanPage(Net.NetRoom room)
        {
            Ui.Label(top, L.T("Todos precisam estar na mesma rede: na mesma casa, ou na mesma sala do Radmin VPN. Quem estiver nela com o mod pode ver a sala e entrar."), "style_bodyTextWhite", TextAlignmentOptions.Center);
            if (!room.HasSteam) Field(L.T("Seu nome"), "NameField", L.T("Como os outros veem você"), player ?? room.Session.Name, 32, t => player = t, () => { });
            Ui.Label(top, L.T("<b>Jogos encontrados</b>"), "style_bodyTextWhite");
            var found = room.Found;
            if (found.Count == 0) Ui.Label(top, L.T("Procurando salas na rede... Se a do seu amigo não aparecer, digite o IP dele abaixo."), "style_bodyTextGrey");
            else
            {
                var list = found.Count > 3 ? Ui.Scroll(top, "Found", 150, Ui.Dark, out _) : top;
                foreach (var f in found) FoundRow(list, room, f);
            }
            System.Action join = () => { Name(room); room.JoinLan(address ?? ""); };
            var row = Field(L.T("IP do anfitrião"), "AddressField", L.T("Exemplo: 26.10.20.30"), address ?? (address = Net.NetRoom.LastAddress), 64, t => address = t, join);
            Ui.Button(row, L.T("Entrar"), join, false, 90, 28);
            if (room.HasSteam) Ui.Button(foot, L.T("Voltar"), () => { lanPage = false; room.Leave(); }, false, -1, 48);
            Ui.Button(foot, L.T("Criar sala na rede local"), () => { Name(room); room.CreateLan(); }, true, -1, 48, L.T("O Windows pode pedir para liberar o jogo na rede. Sem isso, os amigos não conseguem entrar."));
        }

        void FoundRow(GameObject list, Net.NetRoom room, FoundRoom f)
        {
            var row = Ui.Box(list, "FoundRow", false, 10, 8, Ui.Row); Ui.Size(row, -1, 44);
            Ui.Size(Ui.Label(row, L.T("Sala de {0}", Ui.Safe(f.Name)), "style_bodyTextWhite", wrap: false).gameObject, -1, -1, 1);
            bool ok = room.Matches(f), full = f.Players >= Codec.MaxPlayers;
            Ui.Size(Ui.Label(row, !ok ? L.T("Outra versão do mod ou do jogo") : full ? L.T("Cheia") : L.T("{0} de {1}{2}", f.Players, Codec.MaxPlayers, (f.Playing ? L.T(", em andamento") : "")), "style_bodyTextWhite", TextAlignmentOptions.Right, false).gameObject, 190);
            if (ok && !full) Ui.Button(row, L.T("Entrar na sala"), () => { Name(room); room.JoinLan(f.Address); }, true, 120, 26, f.Address);
        }

        static void Name(Net.NetRoom room) { if (!room.HasSteam) room.Rename(player ?? room.Session.Name); }

        GameObject Field(string label, string name, string hint, string value, int limit, System.Action<string> changed, System.Action enter)
        {
            var row = Ui.Box(top, name + "Row", false, 0, 8);
            Ui.Size(Ui.Label(row, label, "style_bodyTextWhite", wrap: false).gameObject, 120);
            var f = Ui.Input(row, name, hint, limit, t => { changed(t); enter(); return false; });
            f.field.text = value; f.field.onValueChanged.AddListener(t => changed(t));
            return row;
        }

        static GameObject Card(GameObject parent, string name, Color color)
        {
            var c = Ui.Box(parent, name, true, 8, 4, color);
            Ui.Size(c, 144, 178); return c;
        }

        static void Portrait(GameObject card, Sprite face, Color color) => Ui.Size(Ui.Picture(card, "Face", face, color).gameObject, -1, 88);

        void PlayerCard(GameObject crew, Member p, Session s)
        {
            bool me = p.Id == Mod.Room.LocalId, lost = s.Now - p.LastSeen > 10 && !me;
            var card = Card(crew, "PlayerCard", Ui.Row);
            if (seen.Add(p.Id)) Ui.Pop(card);
            if (me)
            {
                // O próprio retrato é um botão: troca o duplicante.
                var b = Ui.Button(card, "", Faces.Next, false, -1, 88, L.T("Clique para trocar o seu duplicante."));
                var face = Ui.Picture(b.gameObject, "Face", Faces.Of(p.Face), Color.white); Ui.Fill(face.gameObject);
                face.rectTransform.offsetMin = new Vector2(4, 4); face.rectTransform.offsetMax = new Vector2(-4, -4);
            }
            else Portrait(card, Faces.Of(p.Face), lost ? new Color(1, 1, 1, 0.4f) : Color.white);
            Ui.Label(card, "<b>" + Ui.Safe(p.Name) + "</b>", "style_bodyTextWhite", TextAlignmentOptions.Center, false);
            string role = p.Id == s.HostId ? me ? L.T("Você, anfitrião") : L.T("Anfitrião") : me ? L.T("Você") : "";
            if (role != "") Ui.Label(card, "<color=#F0A8CC>" + role + "</color>", "style_bodyTextWhiteSmall", TextAlignmentOptions.Center, false);
            string state = lost ? L.T("Sem resposta") : p.Place == Place.Menu ? L.T("Na sala") : p.Place == Place.Choosing ? L.T("Preparando a colônia") : p.Place == Place.NoHub ? L.T("{0} (sem Central)", Ui.Safe(p.Colony)) : L.T("Em {0}", Ui.Safe(p.Colony));
            Ui.Label(card, state, "style_bodyTextWhiteSmall", TextAlignmentOptions.Center, false);
        }
    }
}
