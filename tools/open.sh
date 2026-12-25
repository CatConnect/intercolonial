#!/bin/bash
# Abre a colônia de teste com a jogadora simulada em contato.
bash "$(dirname "$0")/dev.sh" | grep -E "error|Exception|Rede pronta" | cut -c1-250
cd "$(dirname "$0")/.."
W=300 T=150 bash tools/cmd.sh "until menu" "wait 1" "click Jogar Versão Antiga" "wait 1" "click MULTIJOGADOR" "wait 1" "click Rede local ou Radmin" "wait 1" "click Criar sala na rede local" "wait 1" "bot join" "wait 1" "load $(cat .colonia59)" "wait 4" "until colony" "wait 1" "nohover" "bot online" "bot clock play ${SPEED:-0}" "power" "hub" "search 299" "until EM CONTATO" "wait 4" | grep -v "=> ok\|cliquei"
