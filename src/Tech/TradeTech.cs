using System.Collections.Generic;
using System.Linq;
using Database;
using HarmonyLib;
using Intercolonial.Buildings;
using UnityEngine;

namespace Intercolonial
{
    /// <summary>Linha "Intercolonial", no fim da árvore de pesquisa do jogo.</summary>
    static class TradeTech
    {
        public const string Trade = "IntercolonialTrade", Freight = "IntercolonialFreight";
        const string FreightItem = "IntercolonialFastFreight", Row = "_IntercolonialRow";
        static Vector2 origin, step, size;

        /// <summary>Frete Rápido pesquisado: a carga chega na metade do tempo.</summary>
        public static bool FastFreight => Db.Get().Techs.Get(Freight).IsComplete();

        static void Text(string id, string name, string desc)
        {
            Strings.Add("STRINGS.RESEARCH.TECHS." + id.ToUpperInvariant() + ".NAME", STRINGS.UI.FormatAsLink(name, id));
            Strings.Add("STRINGS.RESEARCH.TECHS." + id.ToUpperInvariant() + ".DESC", desc);
        }

        static ResourceTreeNode Node(string id, float x, float y, float w, float h) => new ResourceTreeNode { Id = id, nodeX = x, nodeY = y, width = w, height = h };

        [HarmonyPatch(typeof(TechTreeTitles), nameof(TechTreeTitles.Load))]
        static class AddRow
        {
            static void Postfix(TechTreeTitles __instance, TextAsset tree_file)
            {
                // Tudo é medido pela árvore do jogo: a linha nova fica logo abaixo da última.
                var nodes = new List<ResourceTreeNode>();
                foreach (ResourceTreeNode n in new ResourceTreeLoader<ResourceTreeNode>(tree_file)) nodes.Add(n);
                var techs = nodes.Where(n => n.Id[0] != '_').ToList();
                var first = techs.OrderBy(n => n.nodeX).First();
                size = new Vector2(first.width, first.height);
                step = new Vector2(techs.Where(n => n.nodeX > first.nodeX + first.width).Min(n => n.nodeX) - first.nodeX, 0);
                var title = nodes.Where(n => n.Id[0] == '_').OrderBy(n => n.nodeY).First();
                float bottom = techs.Min(n => n.nodeY - n.height) - 60f;
                origin = new Vector2(first.nodeX, bottom - 60f);
                Strings.Add("STRINGS.RESEARCH.TREES.TITLE" + Row.ToUpperInvariant(), "Intercolonial");
                new TechTreeTitle(Row, __instance, "Intercolonial", Node(Row, title.nodeX, bottom, title.width, title.height));
            }
        }

        [HarmonyPatch(typeof(Techs), nameof(Techs.Load))]
        static class AddTechs
        {
            static void Postfix(Techs __instance)
            {
                Text(Trade, "Comércio Básico", "Separar o que sobra para quem precisa, e pedir algo em troca.");
                Text(Freight, "Frete Rápido", "Embalar melhor, despachar antes e receber na metade do tempo.");
                var trade = Add(__instance, Trade, CargoDockConfig.ID, 0, new Dictionary<string, float> { { "basic", 20f } });
                var freight = Add(__instance, Freight, FreightItem, 1, new Dictionary<string, float> { { "basic", 30f }, { "advanced", 20f } });
                freight.requiredTech.Add(trade);
                trade.unlockedTech.Add(freight);
                freight.tier = 2;
            }

            static Tech Add(Techs all, string id, string item, int column, Dictionary<string, float> cost)
            {
                var t = new Tech(id, new List<string> { item }, all) { tier = 1 };
                t.SetNode(Node(id, origin.x + step.x * column, origin.y, size.x, size.y), Row);
                t.AddSearchTerms("comércio, troca, doca, transporte, intercolonial");
                foreach (var c in cost) t.costsByResearchTypeID[c.Key] = c.Value;
                return t;
            }
        }

        [HarmonyPatch(typeof(TechItems), nameof(TechItems.Init))]
        static class AddItem
        {
            static void Postfix(TechItems __instance) => __instance.AddTechItem(FreightItem, "Frete Rápido",
                "As cargas que esta colônia recebe chegam em meio ciclo, em vez de um.", (a, c) => Assets.GetSprite("icon_category_shipping") ?? Assets.GetSprite("overlay_conveyor"));
        }
    }
}
