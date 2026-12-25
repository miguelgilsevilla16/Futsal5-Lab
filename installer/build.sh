#!/bin/sh
# Publica la app para Windows x64 y genera el instalador con NSIS (makensis).
set -e
cd "$(dirname "$0")/.."
VERSION=${1:-1.1.0}
OUT=/tmp/pub/Futsal5Lab
rm -rf "$OUT"
dotnet publish src/Futsal5Lab.App -c Release -r win-x64 --self-contained true -p:Version="$VERSION" -o "$OUT"
makensis -V2 -DVERSION="$VERSION" -DSRC="$OUT" installer/Futsal5Lab.nsi
