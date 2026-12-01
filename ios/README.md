# EushullyHub for iOS

The iPhone/iPad app uses a SwiftUI launcher, SDL2 for the game window and input,
and the same .NET 10 NativeAOT OpenMaid engine as Android and Linux. The
launcher-to-engine handoff and unsigned IPA build follow AliceHub's iOS port.

## Build

Use an Apple Silicon Mac with Xcode 26, the iOS SDK, Python 3.11+, and the .NET
10 SDK. Install the iOS Simulator runtime in Xcode to run the simulator build.

```bash
brew install cmake ninja xcodegen
(cd ios && dotnet workload install mobile-librarybuilder --skip-manifest-update)
bash ios/build-app.sh ipa
bash ios/build-app.sh sim
bash ios/Tests/run-simulator-smoke.sh
```

The device package is `ios/build/EushullyHub.ipa`. It is **unsigned** and
must be signed before it can be installed on a device. CI publishes the
package as `EushullyHub-<sha>-ios-unsigned.ipa` inside the
`EushullyHub-ios-unsigned` artifact. To open the generated project in Xcode,
first run the build script for the SDK you intend to use, then open
`ios/EushullyHub.xcodeproj`.

## Use

- Import a folder or ZIP, 7z, RAR, or TAR archive containing an already installed game. You can also
  copy each game into its own folder in **Files → On My iPhone/iPad →
  EushullyHub → Games**, then pull down to refresh the library.
- Tap a title to play. The game runs in landscape with direct touch input and
  on-screen controls for Escape, hold-to-skip, and returning to the library.
- Search and sort the library by catalog, title, or release year. The game
  detail screen can uninstall the game without touching its saves.
- Use **Settings** to change language, appearance, text encoding and speed. For saves, use the
  game's **Save files** screen to back up or restore a ZIP, manage individual
  files, or find the folder in Files. Single-file imports do not overwrite saves.
- Use **Mods and patches** to apply a local patch or an available online
  Chinese patch, and restore the original files to uninstall it.
- Configure global or per-game touch and controller mappings under **Gamepad
  and touch controls**. In a running game, use the top-center game menu to
  edit the profile, change speed, or read and write engine variables.
  The menu and the default controller R3 shortcut save a game screenshot in
  **Files → On My iPhone/iPad → EushullyHub → Screenshots**. Compatible
  controllers can optionally vibrate for mapped button presses. Touch controls
  and the floating menu hide during full-screen movies.

Game assets are not included. Use the catalog or Settings to enable online
installation after reading the terms. Downloads support pause, resume and
discard, and the app verifies their checksums before installation.
Device and simulator builds bundle the LGPL FFmpeg movie decoder and xWMA
audio codecs in `OmeMovieFFmpeg.framework`. The framework includes the
license and upstream source pin. The simulator smoke test also checks that
the NativeAOT engine can load the packaged movie decoder.
Bundled Noto Sans CJK is distributed under the SIL Open Font License, included
in the app's `Fonts` folder.
