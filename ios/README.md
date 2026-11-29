# EushullyHub iOS Port (Scaffold)

Aligned with `TomorrowX6/AliceHub`'s `ios/` architecture (SwiftUI launcher + SDL2 + `.NET 10 NativeAOT` `ios-arm64` engine library).

## Build Outline (macOS + Xcode 16+ + .NET 10 SDK)

1. Generate OpenMaid opcode metadata:
   ```bash
   (cd ../openmaid && python3 -X utf8 tools/opcodes_build.py --build)
   ```
2. Publish `Ome.NativeHost` for physical iOS (`ios-arm64`) or Apple Silicon simulator (`iossimulator-arm64`):
   ```bash
   dotnet publish ../native/Ome.NativeHost/Ome.NativeHost.csproj \
     -c Release -r ios-arm64 -p:NativeLib=Shared -o build/ios-arm64/ome_native
   ```
3. Build `SDL2`, `FreeType2`, `libogg`, `libvorbis`, `libarchive`, and `native/eushully_sdl` as iOS static/dynamic libraries against `ios-arm64`.
4. Generate Xcode project via `xcodegen` and sign/sideload `EushullyHub.ipa`.

## Planned iOS Parity with AliceHub
- SwiftUI library & GameDetailView mirroring Android `LauncherActivity` & `GameHubActivity`
- Files.app / iCloud `EushullyHub/Games` & `EushullyHub/Saves` directory sync
- Virtual touch gamepad & floating speed/modifier sheet
