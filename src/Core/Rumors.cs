using System;

namespace Intercolonial.Core
{
    /// <summary>
    /// Fofoca: o que um duplicante conta da colônia de lá. Só o que aconteceu de verdade, e nunca um número.
    /// Quem conta manda o assunto e o nome; o texto é escrito por quem ouve, no idioma dele.
    /// </summary>
    public static class Rumors
    {
        /// <summary>Os assuntos que acontecem, do mais comentado ao menos. Os outros são manias, e só enchem o silêncio.</summary>
        public static int Weight(string kind)
        {
            switch (kind)
            {
                case "dead": return 9; case "break": return 7; case "rocket": return 7; case "wet": return 6; case "new": return 5;
                case "art": return 5; case "tech": return 4; case "sick": return 4; case "soaked": return 3; case "floor": return 3;
                default: return 0;
            }
        }

        /// <param name="seed">Escolhe entre os jeitos de contar.</param>
        /// <param name="what">O nome da obra ou da pesquisa, quando há.</param>
        public static string Tell(string kind, string who, string what, int seed)
        {
            bool a = (seed & 1) == 0;
            switch (kind)
            {
                case "dead": return a ? L.T("{0} não está mais entre eles. Estão todos falando baixo.", who) : L.T("Perderam {0}. Ninguém quis sentar na cadeira vazia.", who);
                case "break": return a ? L.T("{0} surtou no meio do expediente. Fingiram que não viram.", who) : L.T("{0} teve um dia daqueles. A mobília também.", who);
                case "rocket": return a ? L.T("Mandaram um foguete para cima! E ele foi mesmo para cima.") : L.T("Um foguete saiu de lá. Todo mundo olhando para o alto, ninguém trabalhando.");
                case "wet": return a ? L.T("Parece que {0} não chegou ao banheiro. De novo.", who) : L.T("{0} jura que aquela poça já estava lá.", who);
                case "new": return a ? L.T("Saiu gente nova do Portal deles: {0}. Já reclamou da comida.", who) : L.T("{0} chegou lá hoje e perguntou onde fica a saída.", who);
                case "art": return a ? L.T("{0} terminou uma obra-prima: {1}. Teve quem chorasse. Podia ser a tinta.", who, what) : L.T("{0} fez {1} e agora só responde a \"artista\".", who, what);
                case "tech": return a ? L.T("Descobriram {0}. Ainda não descobriram para que serve.", what) : L.T("Passaram a noite estudando e entenderam {0}. Mais ou menos.", what);
                case "sick": return a ? L.T("{0} devolveu o almoço. Em público.", who) : L.T("{0} passou mal. O chão também não está bem.", who);
                case "soaked": return a ? L.T("{0} anda pingando pela base inteira.", who) : L.T("{0} caiu na água. Diz que foi um mergulho.", who);
                case "floor": return a ? L.T("{0} dormiu no chão e acordou com as costas de outra pessoa.", who) : L.T("Falta cama por lá. {0} descobriu do jeito difícil.", who);
                case "Snorer": return a ? L.T("{0} ronca tanto que já pensaram que era broca.", who) : L.T("O ronco de {0} atravessa três paredes. Mediram.", who);
                case "Flatulence": return a ? L.T("Ninguém mais divide elevador com {0}.", who) : L.T("{0} culpa o cano de gás. Não tem cano de gás.", who);
                case "SmallBladder": return a ? L.T("{0} conhece todos os banheiros pelo nome.", who) : L.T("{0} não pode ouvir uma torneira.", who);
                case "Narcolepsy": return a ? L.T("{0} dormiu no meio de uma frase. Estão esperando o final.", who) : L.T("{0} cochilou em pé. Usaram de cabide.", who);
                case "Loner": return a ? L.T("{0} pediu para ninguém saber que falamos disso.", who) : L.T("{0} passou a folga conversando com uma parede. Os dois pareciam felizes.", who);
                case "Foodie": return a ? L.T("{0} mandou devolver a Barra de Lama. Com um bilhete.", who) : L.T("{0} deu uma estrela para o refeitório. De cinco mil.", who);
                case "ScaredyCat": return a ? L.T("{0} se assustou com a própria sombra. A sombra também.", who) : L.T("{0} dorme com a luz acesa e o capacete na cabeça.", who);
                case "BingeEater": return a ? L.T("Trancaram a geladeira. {0} levou para o lado pessoal.", who) : L.T("{0} foi só \"beliscar\". Fizeram um minuto de silêncio pela despensa.", who);
                case "NightOwl": return a ? L.T("{0} só acorda depois que todos já desistiram do dia.", who) : L.T("{0} dá bom-dia na hora do jantar.", who);
                case "StarryEyed": return a ? L.T("{0} fala com as estrelas. Diz que elas respondem melhor que a gente.", who) : L.T("{0} passou a folga olhando para cima. Bateu na porta.", who);
                default: return a ? L.T("Nenhum desastre por lá. Estão desconfiados.") : L.T("Ciclo calmo do outro lado. {0} bocejou no microfone.", who);
            }
        }
    }
}
