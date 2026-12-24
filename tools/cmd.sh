#!/bin/bash
# Envia comandos (um por argumento) ao jogo de desenvolvimento e mostra as respostas.
D="$(cygpath "$TEMP")/intercolonial-dev"; : > "$D/out.txt"
printf '%s\n' "$@" end > "$D/tmp.txt"; mv "$D/tmp.txt" "$D/in.txt"
for i in $(seq 1 ${T:-440}); do grep -q "end => FIM" "$D/out.txt" && break; sleep 0.25; done
grep -v "> wait\|> end" "$D/out.txt" | cut -c1-${W:-600}
grep -E "Exception|\[ERROR\]" -A4 "$USERPROFILE/AppData/LocalLow/Klei/Oxygen Not Included/Player.log" | head -20
