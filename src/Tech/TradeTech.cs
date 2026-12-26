using Intercolonial.Core;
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
        public const string Trade = "IntercolonialTrade", Freight = "IntercolonialFreight", Deals = "IntercolonialContracts", Pipes = "IntercolonialPipedTrade", Travel = "IntercolonialTravel";
        const string FreightItem = "IntercolonialFastFreight", DealsItem = "IntercolonialRepeat", Row = "_IntercolonialRow";
        static Vector2 origin, step, size, down;

        /// <summary>Frete Rápido pesquisado: a carga chega na metade do tempo.</summary>
        public static bool FastFreight => Db.Get().Techs.Get(Freight).IsComplete();

        /// <summary>Contratos pesquisado: uma proposta pode se repetir. Aceitar um contrato não exige a pesquisa.</summary>
        public static bool Contracts => Db.Get().Techs.Get(Deals).IsComplete();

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
                // Duas linhas: a segunda fica à mesma distância que as do jogo.
                down = new Vector2(0, techs.SelectMany(a => techs.Where(b => b.nodeX == a.nodeX && b.nodeY < a.nodeY).Select(b => a.nodeY - b.nodeY)).Min());
                float bottom = techs.Min(n => n.nodeY - n.height) - 60f;
                origin = new Vector2(first.nodeX, bottom - 60f);
                Strings.Add("STRINGS.RESEARCH.TREES.TITLE" + Row.ToUpperInvariant(), "Intercolonial");
                new TechTreeTitle(Row, __instance, "Intercolonial", Node(Row, title.nodeX, bottom, title.width, title.height + down.y));
            }
        }

        [HarmonyPatch(typeof(Techs), nameof(Techs.Load))]
        static class AddTechs
        {
            static void Postfix(Techs __instance)
            {
                Text(Trade, L.T("Comércio Básico"), L.T("Separar o que sobra para quem precisa, e pedir algo em troca."));
                Text(Pipes, L.T("Comércio Encanado"), L.T("Água de um lado, oxigênio do outro. A gravidade não opinou."));
                Text(Freight, L.T("Frete Rápido"), L.T("Embalar melhor, despachar antes e receber na metade do tempo."));
                Text(Deals, L.T("Contratos"), L.T("Combinar uma vez só e deixar a troca se repetir. Ninguém precisa ler as letras miúdas."));
                Text(Travel, L.T("Viagens"), L.T("Dobrar um duplicante ao meio não funciona. Uma cabine funciona."));
                var trade = Add(__instance, Trade, CargoDockConfig.ID, 0, new Dictionary<string, float> { { "basic", 20f } });
                var freight = Add(__instance, Freight, FreightItem, 1, new Dictionary<string, float> { { "basic", 30f }, { "advanced", 20f } });
                var pipes = Add(__instance, Pipes, LiquidDockConfig.ID, 1, new Dictionary<string, float> { { "basic", 40f }, { "advanced", 20f } }, 1);
                pipes.unlockedItemIDs.Add(GasDockConfig.ID); pipes.requiredTech.Add(trade); trade.unlockedTech.Add(pipes); pipes.tier = 2;
                freight.requiredTech.Add(trade);
                trade.unlockedTech.Add(freight);
                freight.tier = 2;
                var deals = Add(__instance, Deals, DealsItem, 2, new Dictionary<string, float> { { "basic", 40f }, { "advanced", 30f } });
                deals.requiredTech.Add(freight); freight.unlockedTech.Add(deals); deals.tier = 3;
                var travel = Add(__instance, Travel, CabinConfig.ID, 2, new Dictionary<string, float> { { "basic", 50f }, { "advanced", 50f } }, 1);
                travel.requiredTech.Add(pipes); pipes.unlockedTech.Add(travel); travel.tier = 3;
            }

            static Tech Add(Techs all, string id, string item, int column, Dictionary<string, float> cost, int row = 0)
            {
                var t = new Tech(id, new List<string> { item }, all) { tier = 1 };
                t.SetNode(Node(id, origin.x + step.x * column, origin.y - down.y * row, size.x, size.y), Row);
                t.AddSearchTerms(L.T("comércio, troca, doca, transporte, intercolonial"));
                foreach (var c in cost) t.costsByResearchTypeID[c.Key] = c.Value;
                return t;
            }
        }

        [HarmonyPatch(typeof(TechItems), nameof(TechItems.Init))]
        static class AddItem
        {
            static void Postfix(TechItems __instance)
            {
                __instance.AddTechItem(DealsItem, L.T("Repetir uma troca"),
                    L.T("Uma proposta de troca pode se repetir quantas vezes você quiser, ou até alguém encerrar o contrato."), (a, c) => Assets.GetBuildingDef("LogicTimerSensor")?.GetUISprite() ?? Assets.GetSprite("icon_category_shipping") /* o relógio da automação: a troca que se repete */);
                __instance.AddTechItem(FreightItem, L.T("Frete Rápido"),
                L.T("As cargas que esta colônia recebe chegam em meio ciclo, em vez de um."), (a, c) => Assets.GetSprite("icon_category_shipping") ?? Assets.GetSprite("overlay_conveyor"));
            }
        }
    }
}
