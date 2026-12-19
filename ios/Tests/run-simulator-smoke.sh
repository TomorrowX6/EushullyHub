#!/usr/bin/env bash
set -euo pipefail
ios="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
app="$ios/build/app-iphonesimulator/Build/Products/Debug-iphonesimulator/EushullyHub.app"
bundle=io.github.eushullyhub
device="${1:-$(xcrun simctl list devices available -j | python3 -c '
import json, sys
devices = json.load(sys.stdin)["devices"]
for runtime, entries in reversed(list(devices.items())):
    if ".iOS-" in runtime:
        iphone = next((device["udid"] for device in entries if device["name"].startswith("iPhone")), None)
        if iphone:
            print(iphone)
            break
else:
    sys.exit("No available iPhone simulator")
')}"
test -d "$app"
scratch="$(mktemp -d "${TMPDIR:-/tmp}/eushully-library.XXXXXX")"
trap 'rm -rf -- "$scratch"' EXIT
xcrun --sdk macosx swiftc "$ios/App/GameLibrary.swift" "$ios/App/GamepadProfile.swift" \
    "$ios/App/Iso9660Extractor.swift" \
    "$ios/Tests/test_library_storage.swift" -o "$scratch/test-library"
"$scratch/test-library" "$scratch"
xcrun --sdk macosx swiftc "$ios/App/OnlineDownloadState.swift" \
    "$ios/Tests/test_online_download_state.swift" -o "$scratch/test-online-download-state"
"$scratch/test-online-download-state"
xcrun simctl bootstatus "$device" -b
xcrun simctl install "$device" "$app"
container="$(xcrun simctl get_app_container "$device" "$bundle" data)"
smoke() {
    local mode="$1" shot="$container/Documents/$1.bmp"
    rm -f "$shot"
    xcrun simctl launch --terminate-running-process --stdout="$scratch/$mode.stdout" \
        --stderr="$scratch/$mode.stderr" "$device" "$bundle" "--$mode"
    for ((attempt=0; attempt<30; attempt++)); do
        if [[ -s "$shot" ]]; then
            file "$shot" | grep -F 'PC bitmap'
            return
        fi
        sleep 1
    done
    tail -n 100 "$scratch/$mode.stdout" "$scratch/$mode.stderr" || true
    xcrun simctl spawn "$device" log show --last 3m --predicate 'process == "EushullyHub"' || true
    echo "$mode did not produce a bitmap" >&2
    return 1
}
smoke openmaid-selftest
smoke openmaid-windowed-selftest
