#!/bin/bash
# Abre a colônia de teste com a jogadora simulada em contato. Com "entrar", o jogo já está no menu.
cd "$(dirname "$0")/.."
if [ "$1" != entrar ]; then bash tools/dev.sh > out/dev.log 2>&1; grep -E "error|Exception|Rede pronta|aberto" out/dev.log | cut -c1-250; grep -q "Rede pronta" out/dev.log || exit 1; fi
W=300 T=${T:-300} bash tools/cmd.sh "until menu" "wait 1" "click Jogar Versão Antiga" "wait 1" "click MULTIJOGADOR" "wait 1" "click Rede local ou Radmin" "wait 1" "click Criar sala na rede local" "wait 1" "bot join" "wait 1" "load ${SAVE:-$(cat .colonia59)}" "wait 4" "until colony" "wait 1" "nohover" "bot online" "bot clock play ${SPEED:-0}" "power" "hub" "search 299" "until EM CONTATO" "wait 4" | grep -v "=> ok\|cliquei"
