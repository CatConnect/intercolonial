using Intercolonial.Core;
using UnityEngine;

namespace Intercolonial.Buildings
{
    /// <summary>Estados mostrados ao passar o mouse e no painel, como os das construções do jogo.</summary>
    static class Status
    {
        static StatusItem search, contact, coming;

        static StatusItem Make(string id, System.Func<object, string> text, System.Func<object, string> tip)
        {
            var s = new StatusItem("Intercolonial" + id, id, id, "", StatusItem.IconType.Info, NotificationType.Neutral, false, OverlayModes.None.ID);
            s.resolveStringCallback = (_, o) => text(o); s.resolveTooltipCallback = (_, o) => tip(o);
            return s;
        }

        static StatusItem seat;
        public static StatusItem Seat => seat ?? (seat = Make("Seat",
            o => { var c = (Cabin)o; return c.Called ? L.T("{0} está fazendo a mala", UI.Ui.Safe(c.Who)) : L.T("Viajante a bordo: {0}", UI.Ui.Safe(c.Who)); },
            o => { var c = (Cabin)o; return L.T("Destino: {0}. A viagem começa quando eles aceitarem.", UI.Ui.Safe(c.Where)); }));
        static StatusItem inbox, full, signed;
        public static StatusItem Signed => signed ?? (signed = Make("Signed", o => ((ArtSignature)o).Text, o => L.T("A assinatura acompanha a obra quando ela muda de colônia.")));
        public static StatusItem Inbox => inbox ?? (inbox = Make("Inbox",
            o => L.T("Carga para retirar: {0}", GameUtil.GetFormattedMass(((PipeDock)o).inbox.MassStored())),
            o => L.T("O que chegou de outra colônia sai pelo cano de saída desta doca.\n\n{0}", string.Join("\n", System.Linq.Enumerable.Select(System.Linq.Enumerable.Where(((PipeDock)o).inbox.items, i => i != null), i => i.GetProperName() + ": " + GameUtil.GetFormattedMass(i.GetComponent<PrimaryElement>().Mass))))));
        public static StatusItem Full => full ?? (full = Make("Full",
            o => L.T("Uma carga espera espaço"),
            o => L.T("A carga já chegou, mas o tanque de recebimento está cheio. Ligue o cano de saída: ela entra sozinha assim que couber.")));

        public static StatusItem Search => search ?? (search = Make("Search",
            o => L.T("Procurando sinais: {0}%", Mathf.FloorToInt(((IntercolonialHub)o).Progress * 100)),
            o => L.T("Esta central está ouvindo o espaço sozinha. Leva meio ciclo com energia, uma vez só. Se a energia faltar, ela continua de onde parou.")));
        public static StatusItem Contact => contact ?? (contact = Make("Contact",
            o => { int n = ((IntercolonialHub)o).Contacts; return n == 0 ? L.T("Ouvindo o espaço") : n == 1 ? L.T("Em contato com 1 colônia") : L.T("Em contato com {0} colônias", n); },
            o => ((IntercolonialHub)o).Contacts == 0 ? L.T("Ninguém responde agora. Colônias novas aparecem sozinhas quando ligarem a central delas.") : L.T("Clique na central para conversar e trocar.")));
        public static StatusItem Coming => coming ?? (coming = Make("Coming",
            o => L.T("Carga chegando em {0}", CargoDock.Text(((CargoDock)o).Soonest)),
            o => L.T("Uma troca com outra colônia está a caminho. Ela sai pelo tubo desta doca.")));

        public static void Set(KSelectable to, StatusItem item, bool on, object data)
        {
            if (to.HasStatusItem(item) != on) to.ToggleStatusItem(item, on, data);
        }
    }

    static class Crew
    {
        /// <summary>Quem está acordado e por perto reage. Quem dorme, sufoca ou caiu não é incomodado. <paramref name="how"/> diz o que a reação pode interromper.</summary>
        public static void React(GameObject near, Klei.AI.Emote emote, ChoreType how)
        {
            foreach (var m in Components.LiveMinionIdentities.Items)
            {
                if (m == null || (m.transform.position - near.transform.position).magnitude > 12) continue;
                var id = m.GetComponent<KPrefabID>(); var chores = m.GetComponent<ChoreProvider>();
                if (chores == null || id.HasTag(GameTags.Asleep) || id.HasTag(GameTags.HoldingBreath) || id.HasTag(GameTags.Incapacitated) || id.HasTag(GameTags.Dead)) continue;
                new EmoteChore(chores, how, emote);
            }
        }
    }
}
