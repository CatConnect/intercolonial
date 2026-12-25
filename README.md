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
- **Um jornal** que ninguém pediu.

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
| Conteúdo | Jogo base. Com a DLC Spaced Out! ligada, não funciona |
| Jogadores | 2 a 4, todos na mesma versão do jogo e do mod |
| Amigos | Não inclusos |
| Idioma | Português e inglês |

## Parte séria, prometo que é curta

É uma versão de teste. **Guarde uma cópia do save antes de usar.**

- A 0.9.0 foi testada dentro do jogo na U59, com uma segunda jogadora simulada. Ela se chama Marina e nunca reclamou.
- Na U60, só o código foi comparado com o do jogo. Ninguém abriu esta versão lá ainda.
- Faltam partidas longas entre PCs diferentes e salas com 3 ou 4 pessoas de verdade.
- A troca de anfitrião foi testada por rede local, no mesmo PC. Pela Steam, ainda não.

Deu ruim? [Conte aqui](https://github.com/CatConnect/intercolonial/issues/new/choose). Pode xingar, mas mande o diagnóstico junto: o botão **Copiar diagnóstico** fica na janela Multijogador.

Para depois: um modo desafio, em que o grupo vence ou perde junto, e a opção de cada um jogar no próprio tempo.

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

Power the Intercolonial Hub next to your Printing Pod, wait for a signal, research trading and build a Cargo Dock. Then ship your friends sandstone they did not ask for. There are also repeating contracts, liquid and gas docks, signed artwork, mystery crates, an emergency call for help and a newspaper nobody wanted. [How to install and play](assets/READ-ME.md).

Works over Steam invites, LAN or a VPN such as Radmin. Base game only (Spaced Out! must be off), builds U59-744825 and U60-766861. The interface is in Portuguese or English. Friends not included.

The serious bit: this is a test version. It has been played in-game on U59 against a simulated second player, but not yet in long sessions between real PCs, and nobody has opened it on U60. **Back up your save first.**

## Licença

[MIT](LICENSE): faça o que quiser, play as you want. Feito por fãs, sem ligação com a Klei Entertainment. Oxygen Not Included e a arte que aparece nas imagens são da Klei, e essa parte não é slop. O mod usa os desenhos e sons que já estão no jogo instalado e não distribui nenhum deles.
