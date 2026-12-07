#!/usr/bin/env bash
# Compila GhostHost.dll y genera los parcheadores autocontenidos (Linux y Windows) en ./dist
# Uso: ./build.sh /ruta/a/tu/servidor     (carpeta con TerrariaServer.exe y FNA.dll, version 1.4.6.2)
set -euo pipefail
SERVER_DIR="${1:?Uso: ./build.sh /ruta/al/servidor (con TerrariaServer.exe y FNA.dll)}"
[ -f "$SERVER_DIR/TerrariaServer.exe" ] || { echo "No hay TerrariaServer.exe en $SERVER_DIR"; exit 1; }
HERE="$(cd "$(dirname "$0")" && pwd)"
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1

rm -rf "$HERE/build" "$HERE/dist"; mkdir -p "$HERE/build" "$HERE/dist"
dotnet build "$HERE/src/GhostHost/GhostHost.csproj" -c Release -p:ServerDir="$SERVER_DIR" -o "$HERE/build/ghosthost"
for rid in linux-x64 win-x64; do
  dotnet publish "$HERE/src/Patcher/Patcher.csproj" -c Release -r "$rid" --self-contained true \
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true \
    -p:GhostHostDll="$HERE/build/ghosthost/GhostHost.dll" -o "$HERE/build/$rid"
done
cp "$HERE/build/linux-x64/ghosthost-patcher"     "$HERE/dist/ghosthost-patcher-linux-x64"
cp "$HERE/build/win-x64/ghosthost-patcher.exe"   "$HERE/dist/ghosthost-patcher-win-x64.exe"
chmod +x "$HERE/dist/ghosthost-patcher-linux-x64"
( cd "$HERE/dist" && sha256sum * > SHA256SUMS )
ls -la "$HERE/dist"
