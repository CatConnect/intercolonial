# Intercolonial

Mod de Oxygen Not Included para 2 a 4 pessoas. Cada uma cuida da própria colônia, no próprio asteroide. Vocês dividem o relógio, conversam pelo rádio e trocam mercadorias.

*[English summary](#english)*

[![Testes](https://github.com/CatConnect/intercolonial/actions/workflows/testes.yml/badge.svg)](https://github.com/CatConnect/intercolonial/actions/workflows/testes.yml)
[![Versão](https://img.shields.io/github/v/release/CatConnect/intercolonial?label=vers%C3%A3o)](https://github.com/CatConnect/intercolonial/releases/latest)
[![Licença MIT](https://img.shields.io/badge/licen%C3%A7a-MIT-blue)](LICENSE)

![Dois duplicantes comemoram a chegada de uma carga de alga ao lado da Central Intercolonial](docs/imagens/capa.png)

**[Baixar a última versão](https://github.com/CatConnect/intercolonial/releases/latest)** · [Como instalar e jogar](assets/LEIA-ME.md) · [O que mudou](CHANGELOG.md)

## Como funciona

**Alguém lá fora também está cavando no escuro.** Toda colônia nova começa com uma Central Intercolonial ao lado do Portal, sem energia. Ligue 120 W nela e a antena procura sozinha. Primeiro vem estática, depois um nome pela metade, e então uma voz.

<img src="docs/imagens/radar.png" width="420" alt="Radar da Central com um sinal em 53% e o nome da colônia ainda embaralhado">

**O principal é o comércio.** Pesquise Comércio Básico, construa uma Doca de Carga e marque o que pode sair. Os duplicantes enchem a doca, e a outra colônia vê o que tem nela. A carga chega um ciclo depois do acordo. Se quiser, mande de presente.

<img src="docs/imagens/troca.png" width="620" alt="Janela de troca: 50 kg de Arenito por 50 kg de Alga">

<img src="docs/imagens/central.png" width="270" alt="Painel da Central: contato feito, carga de alga a caminho e a conversa">

**O tempo é um só.** Pausa e velocidade valem para todos, e o jogo mostra quem pausou. Quando um salva, todos salvam o mesmo instante, para continuar outro dia.

<img src="docs/imagens/pausa.png" width="420" alt="Etiqueta Pausado por Marina ao lado dos botões de velocidade">

**A sala fica no menu principal.** Convide pela Steam, ou jogue por rede local e Radmin VPN. O anfitrião escolhe o mundo, e cada um escolhe os próprios duplicantes.

<img src="docs/imagens/sala.png" width="520" alt="Sala com dois jogadores, duas vagas livres e a conversa">

## Compatibilidade

| | |
|---|---|
| Versões do jogo | U59-744825 e U60-766861, na Steam |
| Conteúdo | Jogo base. Não funciona com a DLC Spaced Out! ligada |
| Jogadores | 2 a 4, todos na mesma versão do jogo e do mod |
| Idioma | Português |

## Em que pé está

É uma versão de teste. Guarde uma cópia do save antes de usar.

- A 0.5.1 foi testada dentro do jogo na U59, com um segundo jogador simulado.
- Na U60, só o código foi comparado com o do jogo. Ninguém abriu esta versão lá ainda.
- Faltam partidas longas entre PCs diferentes e salas com 3 ou 4 pessoas.

Jogou e algo deu errado? [Conte aqui](https://github.com/CatConnect/intercolonial/issues/new/choose). Relato de partida real é o que mais ajuda agora.

Para depois: modo desafio, em que as colônias competem, e a opção de cada um jogar no próprio tempo.

## Compilar

Com o jogo instalado e o .NET SDK 8:

```
dotnet build Intercolonial.csproj -c Release -o out/release
dotnet run --project tests
```

Os testes rodam sem o jogo. A organização do código e as ferramentas estão em [docs/desenvolvimento.md](docs/desenvolvimento.md).

## English

Intercolonial is an Oxygen Not Included mod for 2 to 4 players. Everyone runs their own colony on their own asteroid, sharing one clock, a radio chat and a trade network. Power the Intercolonial Hub next to your Printing Pod, wait for a signal, then research trading and build a Cargo Dock to send goods across.

It works over Steam invites, LAN or a VPN such as Radmin. Base game only (Spaced Out! must be off), builds U59-744825 and U60-766861. The interface is in Portuguese for now. This is a test version: it has been played in-game on U59 against a simulated second player, but not yet in long sessions between real PCs, so back up your save first.

## Licença

[MIT](LICENSE). Feito por fãs, sem ligação com a Klei Entertainment. Oxygen Not Included e a arte que aparece nas imagens são da Klei. O mod usa os desenhos e sons que já estão no jogo instalado e não distribui nenhum deles.
