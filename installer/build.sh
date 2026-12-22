#!/bin/sh
# Publica la app para Windows x64 y genera el instalador con NSIS (makensis).
set -e
cd "$(dirname "$0")/.."
VERSION=${1:-1.0.0}
OUT=/tmp/pub/AnalizadorMatch
rm -rf "$OUT"
dotnet publish src/AnalizadorMatch.App -c Release -r win-x64 --self-contained true -p:Version="$VERSION" -o "$OUT"
cp COPYING "$OUT/LICENSE.txt"
cp docs/MANUAL.pdf "$OUT/Guia-rapida.pdf"
makensis -V2 -DVERSION="$VERSION" -DSRC="$OUT" installer/AnalizadorMatch.nsi
