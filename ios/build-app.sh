#!/usr/bin/env bash
set -euo pipefail
ios="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
case "${1:-sim}" in
    sim) sdk=iphonesimulator; configuration=Debug ;;
    ipa) sdk=iphoneos; configuration=Release ;;
    *) echo "Usage: $0 [sim|ipa]" >&2; exit 2 ;;
esac

bash "$ios/build-native.sh" "$sdk"
python3 "$ios/generate-catalog.py" "$ios/build/Catalog"
fonts="$ios/build/Fonts"
mkdir -p "$fonts"
font_url=https://raw.githubusercontent.com/notofonts/noto-cjk/Sans2.004
fetch() {
    local path="$1" output="$2" checksum="$3"
    if ! printf '%s  %s\n' "$checksum" "$output" | shasum -a 256 -c -s; then
        curl --fail --silent --show-error --location --retry 3 "$font_url/$path" -o "$output"
        printf '%s  %s\n' "$checksum" "$output" | shasum -a 256 -c
    fi
}
fetch Sans/OTC/NotoSansCJK-Regular.ttc "$fonts/NotoSansCJK-Regular.ttc" b76b0433203017ca80401b2ee0dd69350349871c4b19d504c34dbdd80541690a
fetch LICENSE "$fonts/OFL.txt" 6a73f9541c2de74158c0e7cf6b0a58ef774f5a780bf191f2d7ec9cc53efe2bf2

EUSHULLY_SDK="$sdk" xcodegen generate --spec "$ios/project.yml"
hvf_ldflags=""
if grep -q '^#define FT_CONFIG_OPTION_HVF' "$ios/build/$sdk/stage/include/freetype2/freetype/config/ftoption.h"; then
    hvf_ldflags=-weak-lhvf
fi
xcodebuild -project "$ios/EushullyHub.xcodeproj" -scheme EushullyHub \
    -configuration "$configuration" -sdk "$sdk" -derivedDataPath "$ios/build/app-$sdk" \
    CODE_SIGNING_ALLOWED=NO HVF_LDFLAGS="$hvf_ldflags" \
    CURRENT_PROJECT_VERSION="${IOS_BUILD_NUMBER:-1}" \
    MARKETING_VERSION="${IOS_MARKETING_VERSION:-0.5.14}" build

app="$ios/build/app-$sdk/Build/Products/$configuration-$sdk/EushullyHub.app"
framework="$app/Frameworks/OpenMaidEngine.framework/OpenMaidEngine"
if [[ ! -x "$framework" ]]; then
    echo "Missing embedded OpenMaid engine: $framework" >&2
    exit 1
fi
link_image="$app/EushullyHub"
if [[ -f "$link_image.debug.dylib" ]]; then
    link_image="$link_image.debug.dylib"
fi
linked_libraries="$(xcrun otool -L "$link_image")"
if ! grep -F '@rpath/OpenMaidEngine.framework/OpenMaidEngine' <<< "$linked_libraries"; then
    printf 'Missing OpenMaid engine link in %s:\n%s\n' "$link_image" "$linked_libraries" >&2
    exit 1
fi
test -x "$app/Frameworks/OmeMovieFFmpeg.framework/OmeMovieFFmpeg"
if ! grep -F '@rpath/OmeMovieFFmpeg.framework/OmeMovieFFmpeg' <<< "$linked_libraries"; then
    printf 'Missing FFmpeg link in %s:\n%s\n' "$link_image" "$linked_libraries" >&2
    exit 1
fi
if [[ "$sdk" == iphoneos ]]; then
    package="$(mktemp -d "$ios/build/package.XXXXXX")"
    trap 'rm -rf "$package"' EXIT
    mkdir "$package/Payload"
    ditto "$app" "$package/Payload/EushullyHub.app"
    rm -f "$ios/build/EushullyHub.ipa"
    (cd "$package" && zip -qry "$ios/build/EushullyHub.ipa" Payload)
    unzip -tq "$ios/build/EushullyHub.ipa"
    echo "Unsigned IPA: $ios/build/EushullyHub.ipa"
fi
