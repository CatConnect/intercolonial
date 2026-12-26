#!/bin/bash
# Envia comandos (um por argumento) ao jogo de desenvolvimento e mostra as respostas.
D="$(cygpath "$TEMP")/intercolonial-dev"
# Um de cada vez: outro comando em andamento perderia as respostas.
for i in $(seq 1 360); do P=$(cat "$D/dono" 2>/dev/null); [ -n "$P" ] && kill -0 "$P" 2>/dev/null || break; sleep 0.25; done
echo $$ > "$D/dono"; trap 'rm -f "$D/dono"' EXIT
: > "$D/out.txt"
printf '%s\n' "$@" end > "$D/tmp.txt"; mv "$D/tmp.txt" "$D/in.txt"
for i in $(seq 1 ${T:-440}); do grep -q "end => FIM" "$D/out.txt" && break; sleep 0.25; done
grep -v "> wait\|> end" "$D/out.txt" | cut -c1-${W:-600}
grep -vE "ilegível|outra versão" "$USERPROFILE/AppData/LocalLow/Klei/Oxygen Not Included/Player.log" | grep -E "Exception|\[ERROR\]" -A4 | head -20
