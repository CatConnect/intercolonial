#!/bin/bash
# Imprime o comando de captura para shots/<nome>.png
echo "shot $(cygpath -w "$(dirname "$(realpath "$0")")/../shots/$1.png")"
