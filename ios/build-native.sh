#!/usr/bin/env bash
set -euo pipefail

ios="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
root="$(dirname "$ios")"
case "${1:-ios-arm64}" in
    ios-arm64|iphoneos) rid=ios-arm64; sdk=iphoneos; platforms=iPhoneOS ;;
    iossimulator-arm64|iphonesimulator) rid=iossimulator-arm64; sdk=iphonesimulator; platforms=iPhoneSimulator ;;
    *) echo "Usage: $0 [ios-arm64|iossimulator-arm64]" >&2; exit 2 ;;
esac
min_os=15.0
build="$ios/build/$sdk"
framework="$build/stage/Frameworks/OpenMaidEngine.framework"
xcrun --sdk "$sdk" --show-sdk-version

(cd "$root/openmaid" && python3 -X utf8 tools/opcodes_build.py --build)
(cd "$ios" && dotnet publish "$root/native/Ome.NativeHost/Ome.NativeHost.csproj" \
    -c Release -r "$rid" -p:NativeLib=Shared -p:AppleMinOSVersion="$min_os" \
    -p:SharedLibraryInstallName=@rpath/OpenMaidEngine.framework/OpenMaidEngine \
    -o "$build/ome_native")

mkdir -p "$framework"
cp "$build/ome_native/libome_engine.dylib" "$framework/OpenMaidEngine"
chmod +x "$framework/OpenMaidEngine"
plutil -create xml1 "$framework/Info.plist"
plutil -insert CFBundleIdentifier -string io.github.eushullyhub.openmaid "$framework/Info.plist"
plutil -insert CFBundleExecutable -string OpenMaidEngine "$framework/Info.plist"
plutil -insert CFBundleName -string OpenMaidEngine "$framework/Info.plist"
plutil -insert CFBundlePackageType -string FMWK "$framework/Info.plist"
plutil -insert CFBundleShortVersionString -string 1.0 "$framework/Info.plist"
plutil -insert CFBundleVersion -string 1 "$framework/Info.plist"
plutil -insert MinimumOSVersion -string "$min_os" "$framework/Info.plist"
plutil -insert CFBundleSupportedPlatforms -json "[\"$platforms\"]" "$framework/Info.plist"

cmake -S "$ios" -B "$build/dependencies" -G Ninja \
    -DCMAKE_SYSTEM_NAME=iOS -DCMAKE_OSX_SYSROOT="$sdk" \
    -DCMAKE_OSX_ARCHITECTURES=arm64 -DCMAKE_OSX_DEPLOYMENT_TARGET="$min_os" \
    -DCMAKE_BUILD_TYPE=Release -DEUSHULLY_STAGE="$build/stage"
cmake --build "$build/dependencies"
