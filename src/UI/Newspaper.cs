using System.Collections.Generic;
using System.Linq;
using Intercolonial.Buildings;
using Intercolonial.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Intercolonial.UI
{
    /// <summary>Uma notícia do jornal. O que passou pelo rádio e pelas docas, e nunca um número da base de ninguém.</summary>
    sealed class News
    {
        public string Kind = "", Who = "", What = "", Icon = ""; public int Cycle, Face;

        public string Save() => string.Join("\t", new[] { Kind, Who, What, Icon, Cycle.ToString(), Face.ToString() }.Select(x => x.Replace('\t', ' ')));
        public static News Load(string s) { var p = s.Split('\t'); return p.Length != 6 || !int.TryParse(p[4], out int c) || !int.TryParse(p[5], out int f) ? null : new News { Kind = p[0], Who = p[1], What = p[2], Icon = p[3], Cycle = c, Face = f }; }

        /// <summary>O quanto a notícia merece a primeira página.</summary>
public int Weight
        {
            get
            {
                switch (Kind)
                {
                    case "lost": case "fallen": return 9; case "robbed": case "raid": case "rival": case "ally": case "peace": return 8; case "flag": case "auction": case "resisted": return 7; case "expat": return 5; case "late": case "mylate": case "first": return 8; case "left": case "came": return 7; case "fled": case "stowaway": case "returned": case "critter": return 8; case "friends": return 6; case "refuge": case "shelter": case "again": case "dowry": return 8; case "sos": case "help": case "betwon": case "betlost": return 6;
                    case "surprise": case "art": case "rumor": case "named": case "paidlate": return 5; case "done": case "paid": return 4; case "chat": return 3; default: return 2;
                }
            }
        }

        /// <summary>O desenho, quando a notícia não é de mercadoria.</summary>
        public string Mood => Kind == "lost" || Kind == "fallen" || Kind == "late" || Kind == "mylate" || Kind == "betlost" || Kind == "left" || Kind == "fled" || Kind == "robbed" || Kind == "resisted" || Kind == "rival" ? "crew_state_unhappy" : "crew_state_happy";

        public string Title
        {
            get
            {
                switch (Kind)
                {
                    case "sos": return L.T("SOCORRO CHEGOU A TEMPO");
                    case "ally": return L.T("AMIGOS DE CARTEIRINHA");
                    case "rival": return L.T("AGORA É PESSOAL");
                    case "peace": return L.T("TRÉGUA NO ESPAÇO");
                    case "robbed": return L.T("ROUBO NA ROTA!");
                    case "resisted": return L.T("LADRÃO DE MÃOS VAZIAS");
                    case "raid": return L.T("CARGA SEM RECIBO");
                    case "flag": return L.T("BANDEIRA NO ESPAÇO");
                    case "auction": return L.T("DOU-LHE UMA, DOU-LHE DUAS");
                    case "expat": return L.T("NOTÍCIAS DO OUTRO LADO");
                    case "left": return L.T("FEZ AS MALAS");
                    case "refuge": return L.T("PORTAS ABERTAS LÁ FORA");
                    case "shelter": return L.T("SEMPRE CABE MAIS UM");
                    case "again": return L.T("DE VOLTA AO CICLO UM");
                    case "dowry": return L.T("PRESENTE DE CASA NOVA");
                    case "fled": return L.T("FUGA NA MADRUGADA");
                    case "stowaway": return L.T("PASSAGEIRO SEM BILHETE");
                    case "returned": return L.T("DEVOLVIDO AO REMETENTE");
                    case "critter": return L.T("TINHA UM BICHO NA CAIXA");
                    case "friends": return L.T("AMIZADE PELO RÁDIO");
                    case "came": return L.T("CARA NOVA NO REFEITÓRIO");
                    case "first": return L.T("A PRIMEIRA TROCA");
                    case "help": return L.T("HERÓIS DA ENCOMENDA");
                    case "surprise": return L.T("O QUE HAVIA NA CAIXA?");
                    case "art": return L.T("CULTURA ATRAVESSA O ESPAÇO");
                    case "done": return L.T("CONTRATO CUMPRIDO");
                    case "chat": return L.T("FOFOCA INTERESTELAR");
                    case "rumor": return Cycle % 2 == 0 ? L.T("OUVIDO NO RÁDIO") : L.T("QUEM CONTOU NÃO FUI EU");
                    case "lost": case "fallen": return L.T("LUTO NA GALÁXIA");
                    case "late": return L.T("CALOTE!");
                    case "mylate": return L.T("ESTA COLÔNIA DEVE");
                    case "paid": return L.T("CONTA PAGA");
                    case "paidlate": return L.T("PAGOU, MAS DEMOROU");
                    case "betwon": return L.T("APOSTA CERTEIRA");
                    case "betlost": return L.T("PERDEU A APOSTA");
                    case "named": return L.T("BATISMO À DISTÂNCIA");
                    default: return Cycle % 3 == 0 ? L.T("NEGÓCIO FECHADO") : Cycle % 3 == 1 ? L.T("COMÉRCIO EM ALTA") : L.T("CAMINHÃO? QUE CAMINHÃO?");
                }
            }
        }

        /// <summary>O que o personagem diz no quadrinho.</summary>
        public string Quote
        {
            get
            {
                switch (Kind)
                {
                    case "sos": return L.T("Aguentem firme!");
                    case "ally": return L.T("Mi casa, su asteroide.");
                    case "rival": return L.T("Eles começaram.");
                    case "peace": return L.T("Ninguém lembra o motivo.");
                    case "robbed": return L.T("Levaram até o plástico-bolha!");
                    case "resisted": return L.T("Errou a senha três vezes.");
                    case "raid": return L.T("Achamos por aí.");
                    case "flag": return L.T("Um pequeno pulo...");
                    case "auction": return L.T("Vendido!");
                    case "expat": return L.T("Vocês não ouviram de mim.");
                    case "left": return L.T("Mando um cartão!");
                    case "refuge": return L.T("Guardem o meu lugar!");
                    case "shelter": return L.T("Aqui dá para respirar!");
                    case "again": return L.T("Agora vai.");
                    case "dowry": return L.T("Não precisava. Precisava sim.");
                    case "fled": return L.T("Nunca mais lavo banheiro!");
                    case "stowaway": return L.T("Vocês têm comida?");
                    case "returned": return L.T("Sentiram a minha falta?");
                    case "critter": return L.T("Posso ficar com ele?");
                    case "friends": return L.T("E aí ela disse...");
                    case "came": return L.T("Onde fica o banheiro?");
                    case "help": return L.T("Não vou chorar. Não vou.");
                    case "surprise": return L.T("Não balancem!");
                    case "art": return L.T("Cuidado com a moldura!");
                    case "done": return L.T("Assinado e carimbado.");
                    case "chat": return L.T("Aí também não tem banheiro?");
                    case "rumor": return Cycle % 2 == 0 ? L.T("Não fui eu que contei!") : L.T("Fala baixo, tá no ar.");
                    case "lost": case "fallen": return "...";
                    case "late": return L.T("Amanhã eu pago. Juro.");
                    case "mylate": return L.T("Eu tenho o recibo.");
                    case "paid": return L.T("Nem precisava cobrar.");
                    case "paidlate": return Who == "" ? L.T("Até que enfim.") : L.T("Tava na outra calça.");
                    case "betwon": return L.T("Foi roubado, isso.");
                    case "betlost": return L.T("Eu avisei!");
                    case "named": return L.T("Quem? Ah, eu.");
                    default: return Cycle % 2 == 0 ? L.T("Foi um ótimo negócio!") : L.T("Confere aí se não veio pedra.");
                }
            }
        }

        public string Text
        {
            get
            {
                string who = Ui.Safe(Who);
                switch (Kind)
                {
                    case "ally": return L.T("Esta colônia e {0} agora são aliadas. As cargas já pegam o atalho, e a papelada foi assinada com giz.", who);
                    case "rival": return L.T("Esta colônia e {0} não se falam mais. As cargas dão a volta, e os piratas já compraram tapa-olho.", who);
                    case "peace": return L.T("Esta colônia e {0} fizeram as pazes. Os piratas procuram outro emprego.", who);
                    case "robbed": return who == "" ? L.T("Piratas levaram {0} no meio do caminho. Ninguém viu nada, e todos juram o mesmo.", What) : L.T("Piratas levaram {1} no meio do caminho. O barco tinha um adesivo de {0}.", who, What);
                    case "resisted": return who == "" ? L.T("Tentaram roubar uma carga desta colônia e saíram correndo. Deixaram cair um chapéu.") : L.T("Tentaram roubar uma carga desta colônia e saíram correndo. O chapéu que caiu tinha o nome de {0}.", who);
                    case "raid": return L.T("{1} apareceu na doca sem dono. Qualquer semelhança com uma carga de {0} é coincidência.", who, What);
                    case "flag": return who == "" ? L.T("Esta colônia fincou a primeira bandeira em {0}. O vento não ajudou na foto.", What) : L.T("{0} fincou a primeira bandeira em {1}. A foto saiu tremida.", who, What);
                    case "auction": return L.T("Esta colônia arrematou {0} de um mercador de passagem. Ele foi embora assobiando.", What);
                    case "expat": return What;
                    case "sos": return L.T("{0} mandou {1}. Testemunhas choraram, mas pode ter sido o cloro.", who, What);
                    case "refuge": return L.T("{0} abriu a porta para {1} enquanto as coisas não melhoram por aqui.", who, What);
                    case "shelter": return L.T("{1} veio de {0} atrás de um lugar seguro. Já entrou na fila do banheiro.", who, What);
                    case "again": return L.T("{0} é o novo endereço de velhos conhecidos. Os primeiros três já perguntaram onde fica a cama.", who);
                    case "dowry": return L.T("{0} mandou {1} para ajudar no recomeço. Sem bilhete de troca.", who, What);
                    case "fled": return L.T("{1} se escondeu numa carga para {0}. A redação entende.", who, What);
                    case "stowaway": return L.T("{1} saiu de uma caixa vinda de {0} e perguntou onde fica a cozinha.", who, What);
                    case "returned": return L.T("{0} mandou {1} de volta. Ninguém perguntou nada.", who, What);
                    case "critter": return L.T("Um presente de {0} chegou com {1} dentro. Ninguém tinha pedido.", who, What);
                    case "friends": return L.T("{1}. A conversa com {0} já dura mais que qualquer pilha.", who, What);
                    case "left": return L.T("{1} foi morar em {0}. Deixou saudade e uma pia cheia de louça.", who, What);
                    case "came": return L.T("{1} veio de {0} para ficar. Trouxe tudo o que sabe e um apelido que ninguém vai contar.", who, What);
                    case "help": return L.T("Esta colônia mandou {1} para {0}. O herói pediu para não ser identificado e deu três entrevistas.", who, What);
                    case "surprise": return L.T("{0} mandou uma caixa misteriosa. Dentro: {1}. Peritos confirmam que era presente.", who, What);
                    case "art": return L.T("{1} chegou de {0}. A crítica chamou de \"retangular\".", who, What);
                    case "done": return L.T("Todas as remessas combinadas com {0} foram entregues. Ninguém leu as letras miúdas.", who);
                    case "chat": return L.T("{1} passou o lazer conversando com {0}. Assunto principal: banheiros.", who, What);
                    case "rumor": return L.T("De {0}: {1}", who, What);
                    case "lost": return L.T("De {0}: {1}", who, What);
                    case "fallen": return L.T("{0} não está mais entre nós. As outras colônias já foram avisadas.", What);
                    case "late": return L.T("{0} prometeu {1} e o prazo passou. A redação guarda o recibo e o rancor.", who, What);
                    case "mylate": return L.T("O prazo passou e {0} ainda espera {1}. Ninguém daqui quis dar entrevista.", who, What);
                    case "paid": return who == "" ? L.T("Esta colônia pagou {0} em dia. Os vizinhos estão desconfiados.", What) : L.T("{0} pagou {1} em dia. Economistas não souberam explicar.", who, What);
                    case "paidlate": return who == "" ? L.T("Esta colônia finalmente pagou {0}. Ninguém acreditava mais.", What) : L.T("{0} finalmente pagou {1}. O recibo foi emoldurado.", who, What);
                    case "betwon": return L.T("Esta colônia apostou com {0} e levou {1}. Diz que foi ciência.", who, What);
                    case "betlost": return L.T("{0} acertou o palpite, e {1} mudou de dono. Pedem revanche.", who, What);
                    case "named": return L.T("Coisa de {0}: {1}. A papelada levou três ciclos.", who, What);
                    default: return What == "" ? L.T("Troca fechada com {0}. Os dois lados dizem que saíram ganhando.", who) : L.T("{0} mandou {1}. Os dois lados dizem que saíram ganhando.", who, What);
                }
            }
        }
    }

    /// <summary>Jornal Intercolonial: uma página de quadrinhos com as trocas dos últimos ciclos.</summary>
    public sealed class Newspaper : KModalScreen
    {
        static Newspaper open;
        static readonly Color Paper = new Color32(236, 229, 208, 255), Ink = new Color32(48, 44, 40, 255);
        static readonly Color[] Panels = { new Color32(244, 201, 126, 255), new Color32(158, 205, 201, 255), new Color32(230, 164, 150, 255), new Color32(186, 200, 146, 255) };

        GameObject body; int edition;

        public static void Open()
        {
            if (open != null || IntercolonialHub.Instance == null) return;
            var parent = GameScreenManager.Instance.ssOverlayCanvas.transform.Find("MiddleCenter - InFrontOfEverything");
            var go = new GameObject("IntercolonialNewspaper", typeof(RectTransform)) { layer = parent.gameObject.layer };
            go.transform.SetParent(parent, false); Ui.Fill(go);
            open = go.AddComponent<Newspaper>();
        }

        public static void Close() { if (open != null) open.Deactivate(); }
        public override float GetSortKey() => 60f;
        protected override void OnCleanUp() { if (open == this) open = null; base.OnCleanUp(); }

        protected override void OnPrefabInit()
        {
            base.OnPrefabInit(); pause = false; // o tempo é de todos: ler o jornal não para ninguém
            var panel = Ui.Box(gameObject, "Paper", true, 0, 0, Paper);
            var r = (RectTransform)panel.transform; r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f); r.sizeDelta = new Vector2(720, 0);
            panel.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            Ui.TitleBar(panel, L.T("ÚLTIMAS NOTÍCIAS"), Deactivate);
            body = Ui.Box(panel, "Body", true, 18, 8); Show(IntercolonialHub.Instance.Edition);
            Ui.Pop(panel); Sounds.Ui("HUD_Click_Open");
        }

        void Show(int which)
        {
            var hub = IntercolonialHub.Instance; if (hub == null) { Deactivate(); return; }
            edition = which; Ui.Clear(body); var book = hub.Book; bool last = which == hub.Edition;
            var page = last ? hub.Page : book.Where(x => x.Key == which).Select(x => x.Value).ToList();
            Text(body, "<size=30><b>" + L.T("JORNAL INTERCOLONIAL") + "</b></size>", TextAlignmentOptions.Center);
            Rule(body);
            Text(body, L.T("Edição {0}  •  Ciclo {1}  •  Preço: uma alga", which, page.Count == 0 ? GameUtil.GetCurrentCycle() : page.Max(n => n.Cycle)), TextAlignmentOptions.Center);
            Rule(body);
            for (int i = 0; i < page.Count; i += 2)
            {
                var row = Ui.Box(body, "Row", false, 0, 10);
                for (int k = i; k < i + 2 && k < page.Count; k++) Frame(row, page[k], Panels[k % Panels.Length]);
            }
            string hook = last ? hub.Hook() : "";
            Text(body, hook != "" ? "<b>" + L.T("Na próxima edição:") + "</b> " + hook : "<i>" + L.T("Classificados: vende-se eco de rádio, pouco uso. Tratar com a Central.") + "</i>", TextAlignmentOptions.Center);
            var others = book.Select(x => x.Key).Distinct().ToList(); int before = others.LastOrDefault(x => x < which), after = which < hub.Edition ? others.FirstOrDefault(x => x > which) : 0;
            if (which < hub.Edition && after == 0) after = hub.Edition;
            if (others.Count > 1) Foot(before, after, L.T("Livro da galáxia"), () => Index(book));
        }

        void Foot(int before, int after, string middle, System.Action open)
        {
            var foot = Ui.Box(body, "Foot", false, 0, 8);
            var b = Ui.Button(foot, L.T("Edição anterior"), () => Show(before), false, -1, 28); b.isInteractable = before > 0;
            Ui.Button(foot, middle, open, true, -1, 28);
            var a = Ui.Button(foot, L.T("Próxima edição"), () => Show(after), false, -1, 28); a.isInteractable = after > 0;
        }

        /// <summary>O livro da galáxia: a história toda, uma linha por notícia. Clicar abre a edição.</summary>
        void Index(List<KeyValuePair<int, News>> book, int page = -1)
        {
            Ui.Clear(body);
            Text(body, "<size=30><b>" + L.T("LIVRO DA GALÁXIA") + "</b></size>", TextAlignmentOptions.Center); Rule(body);
            Text(body, L.T("Tudo o que virou notícia, do começo até hoje."), TextAlignmentOptions.Center);
            var list = Ui.Scroll(body, "BookList", 380, new Color32(222, 214, 190, 255), out var scroll);
            const int Most = 60; if (page < 0) page = (book.Count - 1) / Most; int last = (book.Count - 1) / Most;
            foreach (var x in book.Skip(page * Most).Take(Most))
            {
                int e = x.Key;
                var row = Ui.Box(list, "BookRow", false, 4, 8, new Color32(236, 229, 208, 255));
                Ui.Button(row, L.T("Ciclo {0}", x.Value.Cycle), () => Show(e), false, 84, 26);
                Ui.Size(Text(row, "<b>" + x.Value.Title + "</b>  " + x.Value.Text, TextAlignmentOptions.Left).gameObject, 0, -1, 1);
            }
            var foot = Ui.Box(body, "Foot", false, 0, 8); if (page > 0) Ui.Button(foot, L.T("Mais antigas"), () => Index(book, page - 1), false, -1, 28); Ui.Button(foot, L.T("Voltar ao jornal"), () => Show(edition), true, -1, 28); if (page < last) Ui.Button(foot, L.T("Mais novas"), () => Index(book, page + 1), false, -1, 28);
            scroll.verticalNormalizedPosition = 0;
        }

        static LocText Text(GameObject parent, string text, TextAlignmentOptions align) { var t = Ui.Label(parent, text, "style_bodyText", align); t.color = Ink; return t; }
        static void Rule(GameObject parent) => Ui.Size(Ui.Box(parent, "Rule", false, 0, 0, Ink), -1, 2);

        /// <summary>Um quadrinho: quem mandou, o que mandou e a legenda.</summary>
        static void Frame(GameObject row, News n, Color color)
        {
            var edge = Ui.Box(row, "Frame", true, 3, 0, Ink); Ui.Size(edge, 0, -1, 1);
            var box = Ui.Box(edge, "Inside", true, 10, 6, color);
            Text(box, "<b>" + n.Title + "</b>", TextAlignmentOptions.Center);
            var scene = Ui.Box(box, "Scene", false, 0, 14); Ui.Size(scene, -1, 92); scene.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleCenter;
            Ui.Size(Ui.Picture(scene, "Face", n.Face < 0 ? Faces.Unknown : Faces.Of((byte)n.Face), Color.white).gameObject, 88, 88);
            var says = Ui.Box(scene, "Balloon", true, 8, 0, Color.white); Ui.Size(says, 130, -1);
            Text(says, n.Quote, TextAlignmentOptions.Center);
            var art = n.Icon == "" ? Ui.Sprite(n.Mood) : Ui.Art(n.Icon);
            if (art != null) { var pic = Ui.Picture(scene, "What", art, Color.white); Ui.Size(pic.gameObject, 64, 64); pic.rectTransform.localRotation = Quaternion.Euler(0, 0, -8); }
            Text(box, n.Text, TextAlignmentOptions.TopLeft);
        }
    }
}
