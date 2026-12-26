# Desenvolvimento

## Preparar

- Oxygen Not Included instalado pela Steam. O projeto usa as DLLs do jogo, que não ficam neste repositório.
- .NET SDK 8 ou mais novo.
- Para as ferramentas em `tools/`: Git Bash e Python 3. O `montage.py` também pede Pillow.

Se o jogo estiver em outra pasta, informe com `-p:GameDir="D:\Steam\steamapps\common\OxygenNotIncluded"`.

## Pastas

| Pasta | O que tem |
|---|---|
| `src/Core` | Sala, relógio, trocas, protocolo e rede local. Não depende do jogo, por isso dá para testar sozinho. |
| `src/Net` | Liga o `Core` à Steam e à rede local. |
| `src/Buildings` | Central Intercolonial, docas, Cabine de Viagem e o estoque das trocas. |
| `src/UI` | Sala, painel da Central, radar, janelas de troca e de relações, jornal e conversa. |
| `src/SpaceMap.cs` | Vizinhos, bandeiras e o céu igual para todos no Mapa Estelar. |
| `src/Person.cs` | Guarda e recria um duplicante que muda de colônia. |
| `src/Tech` | As pesquisas do mod. |
| `src/Patches` | Mudanças no jogo feitas com Harmony. |
| `src/Dev` | Ferramentas de teste. Só entram com `-p:Dev=true`. |
| `tests` | Testes do `Core`. |

## Testar

`dotnet run --project tests` cobre sala, troca de anfitrião, protocolo, relógio, trocas, contratos, procurador, reconexão, saves em grupo e traduções. Também manda 20 mil mensagens corrompidas para conferir que nada cai.

Todo texto que aparece no jogo vai dentro de `L.T("...")`, em português, com a tradução em `src/Core/English.cs`. O teste avisa quando falta ou sobra uma.

Para testar dentro do jogo, use a versão de desenvolvimento. Ela traz uma jogadora simulada, a Marina, que entra na sala, conversa e negocia, e aceita comandos de fora do jogo:

```
bash tools/dev.sh
bash tools/cmd.sh "until menu" "click MULTIJOGADOR" "wait 1" "$(bash tools/shot.sh sala)"
```

`dev.sh` compila, instala por cima do mod local e abre o jogo. Os comandos estão em `src/Dev`. Use uma colônia de teste.

## Gerar o pacote

```
dotnet build Intercolonial.csproj -c Release -o out/release
python tools/package.py
```

O zip sai em `dist/`. O script para se achar ferramenta de teste na DLL ou se as versões não baterem.

Ao mudar a versão, troque em `src/Mod.cs`, `Intercolonial.csproj`, `assets/mod_info.yaml` e `assets/LEIA-ME.md`. Se a mudança mexer nas mensagens de rede, aumente também `Codec.Protocol`.

## Cuidado com as versões do jogo

A mesma DLL roda na U59 e na U60. Valores de `enum` e constantes do jogo são gravados na DLL ao compilar, então os que mudam entre versões precisam ser lidos com o jogo aberto. Veja `src/GameVersion.cs`.
