#!/usr/bin/env bash
set -euo pipefail

# Build OpenMaidEngine NativeAOT library for iOS arm64 / iossimulator-arm64 on macOS.
ROOT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
RID="${1:-ios-arm64}"
OUT_DIR="${ROOT_DIR}/build/${RID}/ome_native"

if [ ! -f "${ROOT_DIR}/openmaid/build/opcodes.json" ]; then
    (cd "${ROOT_DIR}/openmaid" && python3 -X utf8 tools/opcodes_build.py --build)
fi

mkdir -p "${OUT_DIR}"
dotnet publish "${ROOT_DIR}/native/Ome.NativeHost/Ome.NativeHost.csproj" \
    -c Release \
    -r "${RID}" \
    -p:NativeLib=Shared \
    -o "${OUT_DIR}"

echo "==> Built iOS NativeAOT library in ${OUT_DIR}"
ls -lh "${OUT_DIR}"
