# Intercolonial

> **this is ai slop mod hur dur. play as you want.**

Sim, foi uma IA que escreveu o código. Um humano mandou, reclamou, mandou refazer e ficou com o crédito. Outra IA revisou e também reclamou. No fim saiu um multiplayer para Oxygen Not Included, e ele funciona. A gente também estranhou.

São 2 a 4 pessoas, cada uma afundando a própria colônia no próprio asteroide. Vocês dividem o relógio, conversam pelo rádio e trocam mercadorias.

*[English, hur dur](#english)*

[![Testes](https://github.com/CatConnect/intercolonial/actions/workflows/testes.yml/badge.svg)](https://github.com/CatConnect/intercolonial/actions/workflows/testes.yml)
[![Versão](https://img.shields.io/github/v/release/CatConnect/intercolonial?include_prereleases&label=vers%C3%A3o)](https://github.com/CatConnect/intercolonial/releases)
[![Licença MIT](https://img.shields.io/badge/licen%C3%A7a-MIT-blue)](LICENSE)

![Dois duplicantes comemoram a chegada de uma carga de alga ao lado da Central Intercolonial](docs/imagens/capa.png)

*Dois duplicantes comemorando alga. É esse o nível.*

**[Baixar o slop](https://github.com/CatConnect/intercolonial/releases)** · [Como instalar e jogar](assets/LEIA-ME.md) · [O que mudou](CHANGELOG.md)

## O que isso faz

**Você liga um rádio e alguém responde.** Toda colônia nova começa com uma Central Intercolonial ao lado do Portal, sem energia. Ligue 120 W nela e a antena procura sozinha. Primeiro vem estática, depois um nome pela metade, e então o seu amigo pedindo comida.

<img src="docs/imagens/radar.png" width="420" alt="Radar da Central com um sinal em 53% e o nome da colônia ainda embaralhado">

**Vocês viram camelôs espaciais.** Pesquise Comércio Básico, construa uma Doca de Carga e marque o que pode sair. A carga chega um ciclo depois do acordo. Dá para mandar presente com bilhete ou caixa-surpresa. O que vai dentro da caixa é entre você e a sua consciência.

<img src="docs/imagens/troca.png" width="620" alt="Janela de troca: 50 kg de Arenito por 50 kg de Alga">

Mais para a frente:

- **Contratos**, para a troca se repetir sozinha e ninguém precisar conversar.
- **Docas de líquidos e gases**, para o seu problema de água suja virar problema dos outros.
- **Obras de arte assinadas**, para todos saberem de quem é a culpa.
- **Pedido de socorro**, para quando o oxigênio acabar. O nome do jogo avisou.
- **Fofoca, apostas e fiado**, para as duas colônias terem motivo de não se falar.
- **Duplicantes que se mudam** de uma colônia para a outra, com talentos, manias e germes. Alguns vão escondidos na encomenda.
- **Aliados e rivais**, com direito a alguém roubando a sua carga no caminho.
- **Bandeira no planeta** para quem chegar primeiro, e pedágio para quem chegar depois. Capitalismo, mas com foguete.
- **Leilão, dote, luto à distância**, e outra chance para quem perdeu a base.
- **Um jornal** que ninguém pediu e que conta tudo isso.

<img src="docs/imagens/central.png" width="270" alt="Painel da Central: contato feito, carga de alga a caminho e a conversa">

**O tempo é um só.** Pausa e velocidade valem para todos, e o jogo mostra quem pausou. Sim, para vocês poderem reclamar da pessoa certa. Quando um salva, todos salvam.

<img src="docs/imagens/pausa.png" width="420" alt="Etiqueta Pausado por Marina ao lado dos botões de velocidade">

**Dá para ir dormir.** Se o anfitrião sair, outro jogador assume a sala. Quem vai embora mais cedo deixa mercadoria com um procurador, e o contrato continua.

**A sala fica no menu principal.** Convide pela Steam, ou jogue por rede local e Radmin VPN, como em 2009.

<img src="docs/imagens/sala.png" width="520" alt="Sala com dois jogadores, duas vagas livres e a conversa">

## Vai rodar aí?

| | |
|---|---|
| Versões do jogo | U59-744825 e U60-766861, na Steam |
| Conteúdo | Jogo base. As DLCs estão na tabela abaixo |
| Jogadores | 2 a 4, todos na mesma versão do jogo e do mod |
| Amigos | Não inclusos |
| Idioma | Português e inglês |

### E as DLCs?

| DLC | Funciona? |
|---|---|
| Spaced Out! | **Não.** Precisa estar desligada |
| Frosty Planet Pack | Deve funcionar, ninguém testou |
| Bionic Booster Pack | Deve funcionar, ninguém testou |
| Prehistoric Planet Pack | Deve funcionar, ninguém testou |
| Aquatic Planet Pack | Deve funcionar, ninguém testou |

Vocês não precisam ter as mesmas. Só não dá para trocar um item que não existe no jogo do outro. E, se o anfitrião escolher um asteroide de uma DLC, todos precisam ter essa DLC.

## Parte séria, prometo que é curta

É uma versão de teste. **Guarde uma cópia do save antes de usar.**

- A 1.5.0 foi testada dentro do jogo na U59, com dois jogos abertos no mesmo PC e com uma jogadora simulada. Ela se chama Marina e nunca reclamou.
- Na U60, só o código foi comparado com o do jogo. Ninguém abriu esta versão lá ainda.
- Todos os testes foram no jogo base, sem nenhuma DLC.
- Faltam partidas longas entre PCs diferentes e salas com 3 ou 4 pessoas de verdade.
- A troca de anfitrião foi testada por rede local, no mesmo PC. Pela Steam, ainda não.

Deu ruim? [Conte aqui](https://github.com/CatConnect/intercolonial/issues/new/choose). Pode xingar, mas mande o diagnóstico junto: o botão **Copiar diagnóstico** fica na janela Multijogador.

## O que vem por aí

O plano era que, a cada ciclo, acontecesse algo que nunca aconteceria jogando sozinho. Da conversa de rádio à pirataria, tudo já entrou. Agora falta gente de verdade jogando.

| Versão | O que entra |
|---|---|
| **1.5.1** Primeira noite | Consertar o que quebrar quando pessoas de verdade jogarem |

Em planejamento, ainda sem lugar na fila: **invasão** entre rivais e um **modo desafio** com objetivo sorteado.

## Quero mexer no slop

Com o jogo instalado e o .NET SDK 8:

```
dotnet build Intercolonial.csproj -c Release -o out/release
dotnet run --project tests
```

Os testes rodam sem o jogo. Sim, o slop tem testes. A organização do código está em [docs/desenvolvimento.md](docs/desenvolvimento.md).

## English

**this is ai slop mod hur dur. play as you want.**

An AI wrote the code, a human kept complaining until it worked, and another AI reviewed it. The result is Oxygen Not Included multiplayer for 2 to 4 players. Everyone ruins their own colony on their own asteroid, sharing one clock, a radio chat and a trade network.

Power the Intercolonial Hub next to your Printing Pod, wait for a signal, research trading and build a Cargo Dock. Then ship your friends sandstone they did not ask for. There are also repeating contracts, liquid and gas docks, signed artwork, mystery crates, an emergency call for help, and a newspaper nobody wanted. Duplicants gossip over the radio, bet, borrow, move to other colonies or stow away in your crates. Colonies can be allies or rivals, race for planets, charge tolls and raid each other's cargo. [How to install and play](assets/READ-ME.md).

Works over Steam invites, LAN or a VPN such as Radmin. Builds U59-744825 and U60-766861. Spaced Out! must be off. The Frosty, Bionic, Prehistoric and Aquatic packs should work, but nobody has tested them. Players do not need the same packs, unless the host picks an asteroid from one. The interface is in Portuguese or English. Friends not included.

Next up: a first real night between real people, and fixing whatever breaks. Invasions and a challenge mode with random goals are still on the drawing board.

The serious bit: this is a test version. It has been played in-game on U59 with two games on one PC and against a simulated player, but not yet in long sessions between separate PCs, and nobody has opened it on U60. **Back up your save first.**

## Licença

[MIT](LICENSE): faça o que quiser, play as you want. Feito por fãs, sem ligação com a Klei Entertainment. Oxygen Not Included e a arte que aparece nas imagens são da Klei, e essa parte não é slop. O mod usa os desenhos e sons que já estão no jogo instalado e não distribui nenhum deles.
