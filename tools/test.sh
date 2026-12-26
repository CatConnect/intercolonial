#!/bin/bash
# Roda todos os testes. As partidas ao acaso vão divididas em partes ao mesmo tempo.
cd "$(dirname "$0")/.."
dotnet build tests -c Release -v q --nologo > build-tests.log 2>&1 || { grep -E "error" build-tests.log | sort -u | cut -c1-250; exit 1; }
exe=$(ls tests/bin/Release/*/tests.exe tests/bin/Release/*/*.exe 2>/dev/null | head -1)
"$exe" "$@" | grep -v "^ok"
