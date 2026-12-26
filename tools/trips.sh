#!/bin/bash
# Idas e voltas de um duplicante até a colônia simulada: trips.sh nome vezes
cd "$(dirname "$0")/.."; R=(); for i in $(seq 1 ${2:-3}); do R+=("cabin $1" "to $1" "wait 5" "bot accept" "wait 3" "skip 900" "wait 2" "who" "bot move" "wait 3" "accept" "wait 3" "skip 900" "wait 3"); done
T=${T:-460} W=600 bash tools/cmd.sh "${R[@]}" "who" | grep -v "=> ok"
