#!/usr/bin/env bash
set -euo pipefail

root=$(cd -- "$(dirname -- "$0")/../.." && pwd)
cd "$root"
build="$root/build/switch"
downloads="$build/downloads"
mkdir -p "$downloads"

fetch() {
    local url=$1 sha=$2 output=$3
    if [[ ! -f "$output" ]] || ! printf '%s  %s\n' "$sha" "$output" | sha256sum --check --status; then
        curl --fail --location --retry 3 --silent --show-error "$url" -o "$output.part"
        printf '%s  %s\n' "$sha" "$output.part" | sha256sum --check
        mv -- "$output.part" "$output"
    fi
}

mono_commit=fec057748af9121d5cf363e772e817908d57c191
runtime_commit=d75fa786b88e10f45ca9263773d84e47033cfb01
runtime_sources="https://raw.githubusercontent.com/exelix11/dotnet_runtime/$runtime_commit"
ffmpeg_version=7.1.5
ffmpeg_archive="ffmpeg-$ffmpeg_version.tar.xz"
fetch "https://codeload.github.com/exelix11/mono-nx/tar.gz/$mono_commit" \
    d35835fec63bb7b3d5735d82fe32eadd8771c6d159fdb2ed21ca20e0ff8a6ec0 "$downloads/mono-nx.tar.gz"
fetch https://github.com/exelix11/mono-nx/releases/download/rel-3/mono-nx-sdk-linux-x64.zip \
    3248d136503e50af337b0ba373771d471fb48a85bf777b5010e570f47de2c098 "$downloads/mono-nx-sdk.zip"
fetch "$runtime_sources/LICENSE.TXT" \
    cfc21f5e8bd655ae997eec916138b707b1d290b83272c02a95c9f821b8c87310 "$downloads/dotnet-license.txt"
fetch "$runtime_sources/THIRD-PARTY-NOTICES.TXT" \
    fa3e9d0a2c52476f04fe798d7dc4f6e7edb7b68a3d2f4d5f59a39bce957eedc8 "$downloads/dotnet-notices.txt"
fetch https://raw.githubusercontent.com/unicode-org/icu/release-77-1/LICENSE \
    451167c55c0fa447cc2d5632714f5e3c567fe4f1e1badefab2c1333852198aca "$downloads/icu-license.txt"
fetch "https://ffmpeg.org/releases/$ffmpeg_archive" \
    de668509caf9e35e3cd162473441fdb29538c6d96ed080292b3cf9e6fc5d558f "$downloads/$ffmpeg_archive"

inputs="$build/inputs"
mkdir -p "$inputs/mono-src"
tar -xf "$downloads/mono-nx.tar.gz" -C "$inputs/mono-src" --strip-components=1
unzip -oq "$downloads/mono-nx-sdk.zip" -d "$inputs/mono-sdk"

convert project/app/src/main/res/mipmap-xxxhdpi/ic_launcher.png \
    -resize 256x256 -background '#141827' -alpha remove -alpha off -strip -quality 91 "$inputs/icon.jpg"

docker run --rm -u "$(id -u):$(id -g)" -v "$root:/src" -w /src \
    devkitpro/devkita64:20260219@sha256:1fc388c3a0d34bd2045a6dadcb1020e069d5f876a187fd705de14b4440c00282 bash -euc '
    export PATH="$DEVKITPRO/portlibs/switch/bin:$DEVKITPRO/devkitA64/bin:$DEVKITPRO/tools/bin:$PATH"
    (cd openmaid && python3 -X utf8 tools/opcodes_build.py --build)
    aarch64-none-elf-cmake -G Ninja -S native/switch -B build/switch/native \
        -DCMAKE_BUILD_TYPE=Release \
        -DEUSHULLY_SWITCH_VERSION="$3" \
        -DEUSHULLY_BUILD_COMMIT="$2" \
        -DMONO_NX_SOURCE=/src/build/switch/inputs/mono-src \
        -DMONO_NX_SDK=/src/build/switch/inputs/mono-sdk \
        -DSWITCH_ICON=/src/build/switch/inputs/icon.jpg \
        -Dffmpeg_source="/src/build/switch/downloads/$1"
    cmake --build build/switch/native
' -- "$ffmpeg_archive" "$(git rev-parse HEAD)" "${EUSHULLY_SWITCH_VERSION:-}"

dotnet publish native/Ome.NativeHost/Ome.NativeHost.csproj -c Release \
    -p:EushullySwitch=true -o "$build/publish" --nologo

stage=$(mktemp -d "$build/package.XXXXXX")
trap 'rm -rf -- "$stage"' EXIT
app="$stage/switch/eushullyhub"
runtime="$app/runtime"
licenses="$app/licenses"
sdk="$inputs/mono-sdk"
assemblies="$sdk/dotnet_runtime/artifacts/bin"
mkdir -p "$app/"{games,saves,fonts,licenses} "$runtime/"{corelib,framework,engine,etc}
mkdir -p "$app/artwork"
install -m 644 project/app/src/main/res/drawable-nodpi/ic_game_*.webp "$app/artwork/"
install -m 644 "$build/native/EushullyHub.nro" "$app/EushullyHub.nro"
install -m 644 native/switch/config.ini "$runtime/config.ini"
install -m 644 "$assemblies/mono/libnx.arm64.Debug/System.Private.CoreLib.dll" "$runtime/corelib/"
install -m 644 "$assemblies/runtime/net9.0-libnx-Debug-arm64/"*.dll "$runtime/framework/"
install -m 644 "$build/publish/"*.dll "$runtime/engine/"
install -m 644 "$sdk/icu/libnx/share/icu/77.1/icudt77l.dat" "$runtime/etc/"
install -m 644 /usr/share/fonts/opentype/noto/NotoSansCJK-Regular.ttc "$app/fonts/"
install -m 644 /usr/share/doc/fonts-noto-cjk/copyright "$licenses/fonts-noto-cjk.txt"
install -m 644 "$inputs/mono-src/LICENSE" "$licenses/mono-nx.txt"
install -m 644 "$downloads/"{dotnet-license,dotnet-notices,icu-license}.txt "$licenses/"
tar -xOf "$downloads/$ffmpeg_archive" "ffmpeg-$ffmpeg_version/COPYING.LGPLv2.1" > "$licenses/ffmpeg.txt"
install -m 644 LICENSE THIRD_PARTY_NOTICES.md "$licenses/"
printf 'EushullyHub sources: https://github.com/TomorrowX6/EushullyHub/tree/%s\n' \
    "$(git rev-parse HEAD)" > "$licenses/sources.txt"

test "$(dd if="$app/EushullyHub.nro" bs=1 skip=16 count=4 status=none)" = NRO0
for file in "$runtime/engine/"{libome_engine,Ome.Engine,Ome.Engine.Devices,Ome.Engine.Vm}.dll \
            "$runtime/framework/"{System.Runtime,System.Text.Encoding.CodePages}.dll "$app/artwork/ic_game_bg0.webp"; do
    test -s "$file"
done
(cd "$stage" && zip -qr "$stage/EushullyHub-Switch.zip" switch)
unzip -tq "$stage/EushullyHub-Switch.zip"
mv -f "$stage/EushullyHub-Switch.zip" "$build/"
printf 'Switch package: %s\n' "$build/EushullyHub-Switch.zip"
