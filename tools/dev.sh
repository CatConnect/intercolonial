#!/bin/bash
# Compila a versão de desenvolvimento, instala e abre o jogo.
cd "$(dirname "$0")/.."
D="$(cygpath "$TEMP")/intercolonial-dev"; mkdir -p "$D"
dotnet build Intercolonial.csproj -c Release -o out/dev -p:Dev=true -v q --nologo > build.log 2>&1 || { grep error build.log | sort -u | cut -c1-300; exit 1; }
if tasklist | grep -qi oxygennot; then echo quit > "$D/in.txt"; for i in $(seq 1 15); do tasklist | grep -qi oxygennot || break; sleep 1; done; fi
tasklist | grep -qi oxygennot && { echo "o jogo ainda está aberto"; exit 1; }
cp out/dev/Intercolonial.dll out/dev/mod.yaml out/dev/mod_info.yaml "$USERPROFILE/Documents/Klei/OxygenNotIncluded/mods/Local/Intercolonial/"
L="$USERPROFILE/AppData/LocalLow/Klei/Oxygen Not Included/Player.log"
python tools/enable.py
rm -f "$D/in.txt"; touch "$D/inicio"
"/c/Program Files (x86)/Steam/steam.exe" -applaunch 457140 "$@" >/dev/null 2>&1 &
sleep 6; for i in $(seq 1 50); do [ "$L" -nt "$D/inicio" ] && grep -q "Rede pronta\|desatualizado" "$L" && break; sleep 1; done
grep -nE "\[Intercolonial\]|Exception|MAIN MENU" "$L" | cut -c1-300 | head -20
