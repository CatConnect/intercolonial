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

        public static StatusItem Search => search ?? (search = Make("Search",
            o => "Procurando sinais: " + Mathf.FloorToInt(((IntercolonialHub)o).Progress * 100) + "%",
            o => "Esta central está ouvindo o espaço sozinha. Leva meio ciclo com energia, uma vez só. Se a energia faltar, ela continua de onde parou."));
        public static StatusItem Contact => contact ?? (contact = Make("Contact",
            o => { int n = ((IntercolonialHub)o).Contacts; return n == 0 ? "Ouvindo o espaço" : n == 1 ? "Em contato com 1 colônia" : "Em contato com " + n + " colônias"; },
            o => ((IntercolonialHub)o).Contacts == 0 ? "Ninguém responde agora. Colônias novas aparecem sozinhas quando ligarem a central delas." : "Clique na central para conversar e trocar."));
        public static StatusItem Coming => coming ?? (coming = Make("Coming",
            o => "Carga chegando em " + CargoDock.Text(((CargoDock)o).Soonest),
            o => "Uma troca com outra colônia está a caminho. Ela sai pelo tubo desta doca."));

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
