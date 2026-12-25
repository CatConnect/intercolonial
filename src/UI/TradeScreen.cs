using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Intercolonial.Buildings;
using Intercolonial.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Intercolonial.UI
{
    /// <summary>Montagem de uma proposta de troca. Não pausa o jogo.</summary>
    public sealed class TradeScreen : KScreen
    {
        static TradeScreen open;
        ulong player;
        /// <summary>Pedido no rádio: vale para qualquer colônia, e não para uma escolhida.</summary>
        bool seek; /** Ajuda a quem pediu socorro: só se envia. */ bool rescue; bool surprise; TextField letter; KButton box; int times = 1; LocText repeat; KButton nonstop;
        GameObject give, get;
        LocText note;
        TextField search;
        string shownGive, shownGet, error = "";
        float next;
        /// <summary>Quantidades escritas, por item: "+" é enviar, "-" é receber.</summary>
        readonly Dictionary<string, TextField> fields = new Dictionary<string, TextField>();
        readonly List<string> asked = new List<string>();
        static List<KeyValuePair<string, string>> catalogue;

        public static void Seek() => Open(0);
        public static void Rescue(ulong player) => Open(player, true);

        /// <param name="player">Com quem trocar, ou 0 para anunciar no rádio.</param>
        public static void Open(ulong player, bool rescue = false)
        {
            Close();
            var parent = GameScreenManager.Instance.ssOverlayCanvas.transform.Find("MiddleCenter - InFrontOfEverything");
            var go = new GameObject("IntercolonialTradeScreen", typeof(RectTransform)) { layer = parent.gameObject.layer };
            go.SetActive(false);
            go.transform.SetParent(parent, false);
            var r = (RectTransform)go.transform;
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f); r.sizeDelta = new Vector2(750, 0); r.anchoredPosition = new Vector2(-60, 20);
            open = go.AddComponent<TradeScreen>();
            open.player = player; open.seek = player == 0; open.rescue = rescue; open.activateOnSpawn = true; open.ConsumeMouseScroll = true;
            open.Setup();
            go.SetActive(true); Ui.Pop(go);
        }

        public static void Close() { if (open != null) open.Deactivate(); }
        public override float GetSortKey() => 50f;
        protected override void OnCleanUp() { if (open == this) open = null; base.OnCleanUp(); }

        public override void OnKeyDown(KButtonEvent e)
        {
            for (var a = Action.Plan1; a <= Action.Plan10; a++) if (e.TryConsume(a)) return; // números são para as quantidades
            if (e.TryConsume(Action.Escape) || e.TryConsume(Action.MouseRight)) Deactivate();
            else base.OnKeyDown(e);
        }

        string To() => Ui.Safe(Mod.Room.Session.Players.Find(p => p.Id == player)?.Colony ?? "").ToUpper();

        void Setup()
        {
            var panel = Ui.Box(gameObject, "Panel", true, 0, 0, Ui.Dark);
            var fit = gameObject.AddComponent<VerticalLayoutGroup>(); fit.childControlHeight = fit.childControlWidth = true; fit.childForceExpandHeight = false;
            gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            Ui.TitleBar(panel, seek ? L.T("PEDIR NO RÁDIO") : rescue ? L.T("SOCORRO PARA {0}", To()) : L.T("TROCA COM {0}", To()), Deactivate);
            var body = Ui.Box(panel, "Body", true, 14, 10);
            var sides = Ui.Box(body, "Sides", false, 0, 14);
            give = Side(sides, seek ? L.T("Você paga") : L.T("Você envia"), null, Mod.Room.LocalId);
            if (!rescue) get = Side(sides, seek ? L.T("Você procura") : L.T("Você recebe"), seek ? L.T("Nome do que você precisa") : L.T("Procurar outro item para pedir"), player);
            if (!seek && !rescue && TradeTech.Contracts) Repeat(body);
            if (!seek) Letter(body);
            note = Ui.Label(body, "", "style_bodyTextWhite", TextAlignmentOptions.Center);
            var foot = Ui.Box(body, "Buttons", false, 0, 8);
            Ui.Button(foot, L.T("Cancelar"), Deactivate, false, -1, 36);
            Ui.Button(foot, seek ? L.T("Anunciar pedido") : rescue ? L.T("Mandar ajuda") : L.T("Enviar proposta"), Send, true, -1, 36);
        }

        void Repeat(GameObject body)
        {
            var row = Ui.Box(body, "Repeat", false, 6, 6, Ui.Row);
            Ui.Size(Ui.Label(row, L.T("Repetir esta troca"), "style_bodyTextWhite", wrap: false).gameObject, 0, -1, 1);
            Ui.Button(row, "-", () => Times(times < 0 ? 1 : times - 1), false, 32, 26);
            repeat = Ui.Label(row, "", "style_bodyTextWhite", TextAlignmentOptions.Center, false); Ui.Size(repeat.gameObject, 110);
            Ui.Button(row, "+", () => Times(times < 0 ? 2 : times + 1), false, 32, 26);
            nonstop = Ui.Button(row, L.T("Contínuo"), () => Times(times < 0 ? 1 : Contract.Forever), false, 100, 26, L.T("A troca se repete até um dos dois encerrar o contrato. Se faltar mercadoria, ela espera."));
            Times(1);
        }

        /// <summary>Todo presente pode levar um bilhete; e pode ir fechado.</summary>
        void Letter(GameObject body)
        {
            if (rescue) return;
            var row = Ui.Box(body, "Letter", false, 6, 6, Ui.Row);
            Ui.Size(Ui.Label(row, L.T("Presente"), "style_bodyTextWhite", wrap: false).gameObject, 80);
            letter = Ui.Input(row, "LetterField", L.T("Bilhete para quem recebe (só em presentes)"), Trading.MaxNote, _ => false);
            box = Ui.Button(row, L.T("Caixa-surpresa"), () => { surprise = !surprise; box.GetComponentInChildren<LocText>().text = surprise ? L.T("Caixa fechada") : L.T("Caixa-surpresa"); }, false, 130, 26, L.T("Quem recebe só descobre o que tem dentro quando a caixa chega, e pode recusar. Não pede nada em troca."));
        }

        void Times(int n)
        {
            times = n < 0 ? Contract.Forever : Mathf.Clamp(n, 1, Trading.MaxTimes);
            repeat.text = times < 0 ? L.T("até encerrar") : times == 1 ? L.T("uma vez só") : L.T("{0} vezes", times);
            nonstop.GetComponentInChildren<LocText>().text = times < 0 ? L.T("Só uma vez") : L.T("Contínuo");
        }

        GameObject Side(GameObject parent, string title, string find, ulong whose)
        {
            var col = Ui.Box(parent, title, true, 0, 6); Ui.Size(col, 354);
            var head = Ui.Box(col, "Head", false, 0, 8);
            Ui.Size(Ui.Picture(head, "Face", Faces.Of(whose), Color.white).gameObject, 40, 40);
            Ui.Size(Ui.Label(head, "<b>" + title + "</b>", "style_bodyTextWhite").gameObject, 0, -1, 1);
            if (find != null) search = Ui.Input(col, "TradeSearch", find, 40, _ => false);
            return Ui.Scroll(col, "TradeList", find != null ? 206 : 240, new Color32(45, 49, 63, 255), out _);
        }

        void Update()
        {
            var hub = IntercolonialHub.Instance; var t = hub?.Trading; var p = seek ? null : t?.With(player);
            if (t == null || p == null && !seek) { Deactivate(); return; }
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + 0.2f;

            var mine = DockStock.Instance.Shelf().Select(g => new Good { Tag = g.Tag, Amount = t.Free(g.Tag), Germ = g.Germ }).Where(g => g.Amount > 0.001f).OrderBy(g => DockStock.Name(g.Tag)).ToList();
            // A lista só é remontada quando os itens mudam; as quantidades são atualizadas no lugar.
            string now = string.Join(",", mine.Select(g => g.Tag));
            if (now != shownGive && !Writing('+')) { shownGive = now; Fill(give, '+', mine.Select(g => g.Tag), L.T("Sua doca está vazia. Marque nela o que pode sair e espere os duplicantes encherem.")); }
            foreach (var g in mine) Amount("+" + g.Tag, L.T("{0} na sua doca", DockStock.Quantity(g.Tag, g.Amount)));

            foreach (var g in p == null ? mine : mine.Concat(p.Shelf)) Arts.Learn(g);
            if (rescue && p.Sos == null) { Deactivate(); return; }
            if (rescue) { string tell = error != "" ? error : L.T("Falta {0} lá. A ajuda chega em instantes, e nada volta em troca.", IntercolonialHub.Lacking(p.Sos.Need)); if (note.text != tell) note.text = tell; return; }
            var theirs = (seek ? new List<Good>() : p.Shelf).OrderBy(g => DockStock.Name(g.Tag)).ToList();
            string find = search.field.text.Trim();
            var list = theirs.Select(g => g.Tag).Union(asked).ToList();
            if (find.Length >= 2)
            {
                if (catalogue == null) catalogue = DockStock.Catalogue().Select(x => new KeyValuePair<string, string>(x, DockStock.Name(x))).OrderBy(x => x.Value.Length).ThenBy(x => x.Value).ToList();
                var cmp = CultureInfo.InvariantCulture.CompareInfo;
                list = catalogue.Where(x => cmp.IndexOf(x.Value, find, CompareOptions.IgnoreNonSpace | CompareOptions.IgnoreCase) >= 0).Take(12).Select(x => x.Key).ToList();
            }
            now = find + "|" + string.Join(",", list);
            if (now != shownGet && !Writing('-')) { shownGet = now; Fill(get, '-', list, find.Length >= 2 ? L.T("Nenhum item com esse nome.") : seek ? L.T("Escreva acima o que está faltando na sua colônia.") : L.T("A doca deles está vazia. Procure acima o que você quer pedir.")); }
            foreach (var tag in list) { var g = theirs.Find(x => x.Tag == tag); Amount("-" + tag, g != null ? L.T("{0} na doca deles", DockStock.Quantity(tag, g.Amount)) : seek ? L.T("Quem tiver pode atender") : L.T("Não está na doca deles agora")); }

            foreach (var f in fields) if (f.Key[0] == '-' && Read(f.Value) > 0 && !asked.Contains(f.Key.Substring(1))) asked.Add(f.Key.Substring(1));
            string say = !seek && p.Mismatch ? Trading.MismatchText : !hub.Online ? L.T("A central está sem energia.") : error != "" ? error
                : seek ? L.T("Todas as colônias em contato ouvem. A primeira que tiver o que você procura fecha a troca, e o pagamento fica separado na sua doca.")
                : surprise ? L.T("A caixa vai fechada. Quem recebe só vê o bilhete até ela chegar.")
                : times != 1 ? L.T("Quando uma carga chega, a próxima sai sozinha. Se faltar mercadoria de um lado, o contrato espera.")
                : L.T("A carga chega {0} depois de aceita. Deixe um lado vazio para dar ou pedir um presente.", (TradeTech.FastFreight ? L.T("meio ciclo") : L.T("um ciclo")));
            if (note.text != say) note.text = say;
        }

        readonly Dictionary<string, LocText> amounts = new Dictionary<string, LocText>();
        readonly Dictionary<string, string> typed = new Dictionary<string, string>();
        /// <summary>Remontar a lista tiraria o campo de quem está escrevendo, e as teclas iriam para o jogo.</summary>
        bool Writing(char side) => fields.Any(f => f.Key[0] == side && f.Value.field.isFocused);

        void Amount(string key, string text) { if (amounts.TryGetValue(key, out var l) && l != null && l.text != text) l.text = text; }

        void Fill(GameObject box, char side, IEnumerable<string> tags, string empty)
        {
            foreach (var k in fields.Keys.Where(k => k[0] == side).ToList()) { typed[k] = fields[k].field.text; fields.Remove(k); amounts.Remove(k); }
            Ui.Clear(box);
            bool any = false;
            foreach (var tag in tags)
            {
                any = true;
                var row = Ui.Box(box, "TradeRow", false, 4, 6, Ui.Row); Ui.Size(row, -1, 40);
                Ui.Icon(row, tag, 30);
                var text = Ui.Box(row, "Text", true); Ui.Size(text, 0, -1, 1);
                Ui.Label(text, DockStock.Name(tag), "style_bodyTextWhite", wrap: false);
                amounts[side + tag] = Ui.Label(text, "", "style_bodyTextWhiteSmall", wrap: false);
                string key = side + tag; float step = !DockStock.ByMass(tag) ? 1 : DockStock.Instance.Sort(tag) == 2 ? 10 : 50;
                Ui.Button(row, "-" + step, () => Add(key, -step), false, 32, 26);
                var f = Ui.Input(row, "Amount" + side + tag, "0", 6, _ => false);
                Ui.Size(f.gameObject, 52, 26, 0);
                Ui.Button(row, "+" + step, () => Add(key, step), false, 32, 26);
                if (typed.TryGetValue(side + tag, out var was)) f.field.text = was;
                fields[side + tag] = f;
                Ui.Size(Ui.Label(row, DockStock.ByMass(tag) ? "kg" : L.T("un."), "style_bodyTextWhiteSmall", wrap: false).gameObject, 22);
            }
            if (!any) Ui.Label(box, empty, "style_bodyTextWhiteSmall");
        }

        void Add(string key, float by)
        {
            if (!fields.TryGetValue(key, out var f)) return;
            float v = Mathf.Max(0, Read(f) + by); string tag = key.Substring(1);
            // Ao enviar, não passa do que há na doca.
            if (key[0] == '+') { float free = IntercolonialHub.Instance.Trading.Free(tag); if (v > free) v = Mathf.Floor(free * 10) / 10; }
            f.field.text = v <= 0 ? "" : v.ToString("0.#", CultureInfo.InvariantCulture).Replace('.', ',');
        }

        static float Read(TextField f) => float.TryParse(f.field.text.Trim().Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out float v) ? v : 0;

        List<Good> Chosen(char side)
        {
            // Vale também o que foi escrito e saiu da lista por causa da busca.
            foreach (var f in fields) typed[f.Key] = f.Value.field.text;
            var l = new List<Good>();
            foreach (var t in typed)
            {
                if (t.Key[0] != side || side == '+' && !fields.ContainsKey(t.Key) || !float.TryParse(t.Value.Trim().Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out float v) || v <= 0) continue;
                string tag = t.Key.Substring(1);
                l.Add(new Good { Tag = tag, Amount = DockStock.ByMass(tag) ? v : Mathf.Floor(v) });
            }
            return l.Where(g => g.Amount > 0).ToList();
        }

        void Send()
        {
            var hub = IntercolonialHub.Instance;
            if (hub == null || !hub.Online) return;
            var sent = Chosen('+'); var asks = rescue ? new List<Good>() : Chosen('-');
            error = (rescue ? hub.Trading.Rescue(player, Mod.Room.Session.Players.Find(p => p.Id == player)?.Colony ?? "", sent) : seek ? hub.Trading.Seek(asks, sent) : hub.Trading.Propose(player, Mod.Room.Session.Players.Find(p => p.Id == player)?.Colony ?? "", sent, asks, times, asks.Count == 0 ? letter.field.text.Trim() : "", surprise)) ?? "";
            if (error == "") { hub.Talk(); Deactivate(); }
        }
    }
}
