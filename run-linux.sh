#!/usr/bin/env bash
set -euo pipefail

ROOT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
ARCH="$(uname -m)"
if [ "$ARCH" = "aarch64" ] || [ "$ARCH" = "arm64" ]; then
    RID="linux-arm64"
else
    RID="linux-x64"
fi

BIN="${ROOT_DIR}/build/${RID}/eushully_sdl/eushully-sdl"
OME_SO="${ROOT_DIR}/build/${RID}/ome_native/libome_engine.so"

if [ ! -x "$BIN" ] || [ ! -f "$OME_SO" ]; then
    DOTNET_BIN="${DOTNET_BIN:-$(command -v dotnet || echo /root/.dotnet/dotnet)}"
    if [ ! -f "${ROOT_DIR}/openmaid/build/opcodes.json" ]; then
        (cd "${ROOT_DIR}/openmaid" && python3 -X utf8 tools/opcodes_build.py --build)
    fi
    "${DOTNET_BIN}" publish "${ROOT_DIR}/native/Ome.NativeHost/Ome.NativeHost.csproj" \
        -c Release -r "${RID}" -o "${ROOT_DIR}/build/${RID}/ome_native"
    cmake -S "${ROOT_DIR}/native/eushully_sdl" -B "${ROOT_DIR}/build/${RID}/eushully_sdl" \
        -GNinja -DCMAKE_BUILD_TYPE=Release -DOME_ENGINE_LIB="${OME_SO}"
    cmake --build "${ROOT_DIR}/build/${RID}/eushully_sdl"
fi

exec "$BIN" "$@"
