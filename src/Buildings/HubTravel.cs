using System.Linq;
using Intercolonial.Core;
using Intercolonial.UI;
using UnityEngine;

namespace Intercolonial.Buildings
{
    /// <summary>As mudanças de duplicantes vistas da Central: convite, partida, chegada e notícias de quem foi.</summary>
    public sealed partial class IntercolonialHub
    {
        static bool IsMove(Deal d) => d.Give.Concat(d.Get).Any(g => People.Is(g.Tag));

        /// <returns>Falso se não é mudança de ninguém.</returns>
        bool OnMove(TradeEvent e, Deal d)
        {
            if (!IsMove(d)) return false;
            var g = d.Give.Concat(d.Get).First(x => People.Is(x.Tag)); Person.Learn(new[] { g }); bool mine = d.Give.Contains(g);
            string who = Ui.Safe(d.With), name = Person.NameOf(g.Tag), key = "trade" + d.Id; ulong player = Trading.PlayerOf(d.Colony), uid = People.Uid(g.Tag);
            string icon = g.Tag; if (OnSneak(e, d, g, mine, name, uid, player)) { if (e == TradeEvent.Arrived && Folk.Find(uid) is MinionIdentity s) Meeting(s); return true; }
            switch (e)
            {
                case TradeEvent.Offered:
                    Talk(); Sounds.Near(Sounds.Signal);
                    if (d.Way == 2) { Notify(key, L.T("{0} pede abrigo", name), Person.Of(g.Tag)?.About + "\n\n" + L.T("As coisas não vão bem em {0}. \"{1}\"\n\nClique para responder.", who, Ui.Safe(d.Note)), NotificationType.Bad); return true; }
                    Notify(key, L.T("{0} quer se mudar para cá", name), Person.Of(g.Tag)?.About + "\n\n" + L.T("Vem de {0}, de mala pronta e para sempre.\n\nClique para responder.", who), NotificationType.Event); return true;
                case TradeEvent.Closed:
                    Sounds.Ui(Sounds.Closed);
                    if (!mine) { Notify(key, L.T("{0} está a caminho", name), d.Way == 2 ? L.T("Partiu de {0} com a roupa do corpo.", who) : L.T("Partiu de {0} e chega pela Cabine de Viagem.", who), NotificationType.Good, true); return true; }
                    Trading.Void(uid); Folk.Left(uid, d.Colony); Report(d.Way == 2 ? "refuge" : "left", d.With, name, icon, player);
                    Notify(key, L.T("{0} partiu para {1}", name, who), L.T("A cama ficou vazia. As notícias virão pelo rádio."), NotificationType.Neutral); return true;
                case TradeEvent.Arrived:
                    Sounds.Ui(Sounds.Arrived); Trading.Forget(d.Colony, uid); Report(d.Way == 2 ? "shelter" : "came", d.With, name, icon, player); Trading.Post(d.Colony, "settled", uid.ToString(), name);
                    Notify(key, L.T("{0} chegou", name), L.T("Veio de {0} com tudo o que sabe e tudo o que irrita.", who), NotificationType.Good, false, Folk.Find(uid)?.gameObject); if (Folk.Find(uid) is MinionIdentity m) Meeting(m); return true;
                case TradeEvent.Refused: Sounds.Ui(Sounds.Undone); Notify(key, L.T("{0} não quis receber {1}", who, name), L.T("A mala já está sendo desfeita. Ninguém vai tocar no assunto."), NotificationType.Neutral, true); return true;
                case TradeEvent.Withdrawn: Notify(key, L.T("{0} desistiu da mudança", name), L.T("Continua morando em {0}.", who), NotificationType.Neutral, true); return true;
                default: Notify(key, L.T("A viagem de {0} não deu certo", name), L.T("Ninguém se perdeu: cada um continua onde estava."), NotificationType.BadMinor); return true;
            }
        }

        /// <summary>Notícia de alguém que morava aqui.</summary>
        bool OnFolkMail(Partner p, Letter l, string who, string safe)
        {
            ulong.TryParse(l[0], out ulong uid); var left = Folk.Gone(uid); string name = Ui.Safe(l[1]);
            if (l.Kind == "settled")
            {
                Notify("settled" + uid, L.T("{0} chegou bem em {1}", name, safe), L.T("Já escolheu uma cama e reclamou da comida."), NotificationType.Good, true); return true;
            }
            if (l.Kind == "kept") { Notify("settled" + uid, L.T("{0} ficou em {1}", name, safe), L.T("Lá deixaram ficar. Aqui a cama já tem dono novo."), NotificationType.Neutral, true); return true; }
            if (l.Kind != "dead" || left == null) return false;
            left.Dead = true; Trading.Forget(p.Colony, uid); Report("lost", who, L.T("{0}, que um dia morou aqui, não está mais entre eles.", name), "", p.Player); Talk(); Grieve(uid, name, safe, true);
            Notify("dead" + uid, L.T("{0} morreu em {1}", name, safe), L.T("Partiu daqui no ciclo {0}. Ainda tem uma caneca com esse nome no refeitório.", left.Since), NotificationType.Bad);
            return true;
        }
    }
}
