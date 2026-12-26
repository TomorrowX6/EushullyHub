<div align="center">
  <img src="project/app/src/main/res/mipmap-xxxhdpi/ic_launcher.png" width="96" height="96" alt="EushullyHub Icon" />
  <h1>EushullyHub</h1>
  <p><strong>Open-source multi-platform native launcher for Eushully &amp; Anastasia AGE (SYS3 / SYS4 / SYS5)</strong></p>
  <p>
    <a href="https://github.com/TomorrowX6/EushullyHub/actions/workflows/build.yml"><img src="https://github.com/TomorrowX6/EushullyHub/actions/workflows/build.yml/badge.svg" alt="Build" /></a>
    <a href="LICENSE"><img src="https://img.shields.io/badge/License-GPLv2-blue.svg" alt="License: GPLv2" /></a>
    <img src="https://img.shields.io/badge/QQ%20Group-383917628-12B7F5.svg" alt="QQ Group: 383917628" />
    <br />
    <a href="https://github.com/TomorrowX6/EushullyHub/releases"><img src="https://img.shields.io/badge/Platform-Android%20%28arm64--v8a%29-3DDC84.svg" alt="Android arm64-v8a" /></a>
    <a href="https://github.com/TomorrowX6/EushullyHub/releases"><img src="https://img.shields.io/badge/Platform-iOS%2015%2B-007AFF.svg" alt="iOS 15+" /></a>
    <a href="https://github.com/TomorrowX6/EushullyHub/releases"><img src="https://img.shields.io/badge/Platform-Nintendo%20Switch%20Homebrew-E60012.svg" alt="Nintendo Switch Homebrew" /></a>
  </p>
  <p><a href="README.md"><strong>简体中文</strong></a> | <strong>English</strong> | <a href="README.ja.md"><strong>日本語</strong></a></p>
</div>

---

**EushullyHub** is an open-source launcher for running Eushully / Anastasia **AGE (SYS3 / SYS4 / SYS5)** games natively on **Android, iOS / iPadOS, and Nintendo Switch (Homebrew)**. Powered by [OpenMaidEngine](https://github.com/OpenMaid/OpenMaidEngine) (NativeAOT on Android & iOS, [mono-nx](https://github.com/exelix11/mono-nx) on Switch), it executes games natively without Wine, Winlator, or x86 translation. **No game files are included** — please supply legally obtained game data.

This project is for educational and discussion purposes only. It is independently developed by an individual and is not affiliated with the official developers. All related trademarks and copyrights belong to their respective official owners.

## Key Features

- **Native AGE SYS3 / SYS4 / SYS5 execution**: Built-in catalog of 24 titles across SYS3 (3.09H–3.37C), SYS4 (4.13C–4.85S), and SYS5 (5.02), automatically detecting `SYS3INI.BIN`, `SYS4INI.BIN`, and `SYS5INI.BIN`, plus native **FFmpeg in-game movie playback** on Android & iOS (routed through the 4-bus audio mixer).
- **Multi-format local import & online installation**: Import installed folders, ZIP / 7z / RAR / TAR archives, and `.iso` / `.mdf` / `.bin` / `.img` disc images (Android / iOS). Optional online installation supports resumable downloads, concurrency controls, background activity protection, and SHA-256 verification.
- **Flexible storage migration, custom fonts & patches**: Switch between app-private and custom shared storage on Android with **manual two-way storage migration**; import `.ttf` / `.otf` / `.ttc` custom fonts on Android & iOS; configure CP936 / CP932 / UTF-8 text encoding; apply reversible patches with automatic original-file backups.
- **Isolated saves & multi-protocol cloud sync**: Per-game isolated saves with ZIP backup/restore, plus two-way **WebDAV / SMB / SFTP / FTP(S) / NFS** cloud save sync on Android & iOS and **WebDAV** cloud sync on Nintendo Switch (pre-launch pull, post-exit push, and automatic `.conflict-*` conflict preservation).
- **Independent 4-bus audio mixer, clean screenshots & live AI translation**: Persistent in-game **Master / BGM / SE / Voice** audio mixer with per-bus mute across all platforms; one-tap clean screenshots (crisp RGBA PNG directly on Switch); Keep Screen Awake during gameplay; built-in live AI translation on Android.
- **Touch controls, reorderable floating menu & full-catalog modifiers**: Visual drag-and-drop virtual gamepad editor (**ABXY / BAYX** toggle + grid snap) and Bluetooth/USB controller remapping (Android / iOS), **long-press floating menu reordering** (Android), Favorites & **All / Favorites / Installed** filter tabs (Switch), and live modifiers covering presets, party stats, material/item banks, and a global value scanner.
- **Mobile privacy lock, updates & self-hosted mirrors**: Built-in **Privacy Settings** on Android & iOS (**Secure Screen** blocking screenshots/recording and Recents/App Switcher previews, plus a **3×3 pattern App Lock**); checks GitHub Releases with Markdown release notes and automatically falls back to `eushully.000.moe` mirrors (F-Droid, SideStore / AltStore, and Switch mirror).

## Downloads & Mirrors

Download packages from the [latest release](https://github.com/TomorrowX6/EushullyHub/releases/latest) (development builds are in [Actions → Build EushullyHub](https://github.com/TomorrowX6/EushullyHub/actions/workflows/build.yml)). Packages and mirrors for [v0.5.23](https://github.com/TomorrowX6/EushullyHub/releases/tag/v0.5.23):

| Platform | Requirements | Package | Repository / Mirror |
| :--- | :--- | :--- | :--- |
| **Android** | Android 8.0+ · `arm64-v8a` | [EushullyHub-v0.5.23-arm64-v8a.apk](https://github.com/TomorrowX6/EushullyHub/releases/download/v0.5.23/EushullyHub-v0.5.23-arm64-v8a.apk) (direct install) | F-Droid / mirror: `https://eushully.000.moe/store/files/fdroid/repo` |
| **iOS / iPadOS** | iOS / iPadOS 15+ · `arm64` | [EushullyHub-v0.5.23-ios-unsigned.ipa](https://github.com/TomorrowX6/EushullyHub/releases/download/v0.5.23/EushullyHub-v0.5.23-ios-unsigned.ipa) (unsigned IPA for sideloading) | SideStore / AltStore: `https://eushully.000.moe/store/files/altstore/source.json` |
| **Nintendo Switch** | Homebrew Menu · Full-application mode | [EushullyHub-v0.5.23-switch.zip](https://github.com/TomorrowX6/EushullyHub/releases/download/v0.5.23/EushullyHub-v0.5.23-switch.zip) (extract full ZIP to SD root; in-game movies skipped) | Update mirror: `https://eushully.000.moe/store/files/switch/latest.json` |

A Linux SDL2 desktop prototype can be built from source (no prebuilt release archive).

## Getting Started

> **Online download** is disabled by default and can be enabled in Onboarding or Settings after reading the terms.

<details>
<summary><strong>Android Guide</strong></summary>

1. **Install**: Install the release APK directly, or track updates via the self-hosted update mirror (with in-app Markdown release notes).
2. **Storage & import**: Switch between app-private storage and a custom shared folder (default `Internal Storage → EushullyHub`) in **Settings → Storage**, with **manual two-way storage migration** for existing games and saves. Import local game folders, archives, or disc images.
3. **Cloud sync, privacy & tools**: Configure **WebDAV / SMB / SFTP / FTP(S) / NFS** cloud saves, **Privacy Lock** (Secure Screen + 3×3 pattern lock), FFmpeg in-game movie playback, custom fonts (`.ttf/.otf/.ttc`), in-game 4-bus audio mixer, long-press floating menu reordering, clean screenshots, live AI translation, visual virtual gamepad (ABXY/BAYX), and live modifiers.

</details>

<details>
<summary><strong>iOS / iPadOS Guide</strong></summary>

1. **Sideload & update**: Add `https://eushully.000.moe/store/files/altstore/source.json` in SideStore or AltStore, or install the unsigned IPA via Sideloadly, TrollStore, or LiveContainer. In-app update checks display Markdown release notes, offer SideStore/AltStore deep links, and can download & share the IPA directly.
2. **Import games**: Import folders, ZIP / 7z / RAR / TAR archives, or `.iso` / `.mdf` / `.bin` / `.img` disc images with background activity protection; or copy game folders into `On My iPhone/iPad → EushullyHub → Games` via the Files app and pull to refresh.
3. **Settings & in-game tools**: Includes **WebDAV / SMB / SFTP / FTP(S) / NFS cloud saves** (Keychain-secured credentials), **Privacy Settings** (Secure Screen + 3×3 pattern App Lock), **Custom fonts**, **Crash & engine log viewer/exporter**, **Storage & cache cleaner**, **Open-source licenses**, and **Keep screen awake**. Plays in-game movies via FFmpeg, and the in-game menu provides the 4-bus audio mixer, live screen-awake toggle, visual drag-and-drop gamepad editor (ABXY/BAYX + grid snap), screenshots, and live modifiers.

</details>

<details>
<summary><strong>Nintendo Switch Guide</strong></summary>

- **Install & launch**: Extract the entire Switch ZIP to the SD card root (not just the NRO). Place extracted game folders under `/switch/eushullyhub/games/` with `SYS3INI.BIN`, `SYS4INI.BIN`, or `SYS5INI.BIN` at the top level. Hold **R** while launching an installed title from the HOME Menu to open Homebrew Menu in full-application mode (do not use Album applet mode), then launch **EushullyHub**.
- **Library & Favorites**: Navigate with D-pad/left stick, press **ZL / ZR** to switch **All / Favorites / Installed** filter tabs, **A** for details, **X** to search, **Y** for Settings, **+** for Online catalog, **−** for local imports, and **B** to go back/exit. Press **Y** inside a game's details (or select **Favorite**) to star/unstar it.
- **In-game menu, mixer & screenshots**: Press **+** or **L + R** during gameplay to open the in-game menu for speed control, latched Ctrl skip, the **4-bus Audio Mixer (Master / BGM / SE / Voice with per-bus mute & persistence)**, **Take screenshot** (saves clean RGBA PNGs to `/switch/eushullyhub/screenshots/`), FPS overlay, controller remapping, live modifiers (presets, party stats, items, value scanner), or returning to the library.
- **Save manager & WebDAV sync**: Saves are isolated under `/switch/eushullyhub/saves/` with ZIP export/import/restore. Configure **Settings → WebDAV cloud saves** (`/switch/eushullyhub/webdav.ini`) for two-way sync with automatic `.conflict-*` preservation and optional auto-sync on launch/exit.
- **Patches, diagnostics & update mirror**: Place `patch.zip` in `/switch/eushullyhub/patches/<folder>/` for reversible patching. Update checks automatically fall back to `https://eushully.000.moe/store/files/switch/latest.json` when GitHub API is unreachable or rate-limited. The Switch build uses software rendering and currently skips in-game movies.

</details>

<details>
<summary><strong>Supported Games (24 titles: 1 SYS5 + 17 SYS4 + 6 SYS3)</strong></summary>

| Title | ID | Engine |
| :--- | :--- | :--- |
| **Hyakusen no Sadame ni Kawatareshi Koku (百千の定にかわたれし剋)** | `hyakusen` | SYS5 · `5.02` |
| **Ikusa Megami ZERO (戦女神ZERO)** | `bg0` | SYS4 · `4.15D` |
| **Ikusa Megami VERITA (戦女神VERITA)** | `verita` | SYS4 · `4.24N` |
| **Himegari Dungeon Meister (姫狩りダンジョンマイスター)** | `himegari` | SYS4 · `4.24J` |
| **Kamidori Alchemy Meister (神採りアルケミーマイスター)** | `kamidori` | SYS4 · `4.33G` |
| **Soukoku no Arterial (創刻のアテリアル)** | `arterial` | SYS4 · `4.38D` |
| **Madou Koukaku (魔導巧殻)** | `koukaku` | SYS4 · `4.43B` |
| **Tenbin no La DEA (戦女神MEMORIA)** | `ladea` | SYS4 · `4.45D` |
| **Kami no Rhapsody (神のラプソディ)** | `rhapsody` | SYS4 · `4.46E` |
| **Sankaiou no Yubiwa (珊海王の円環)** | `sankai` | SYS4 · `4.48I` |
| **Amayui Castle Meister (天結いキャッスルマイスター)** | `amayui` | SYS4 · `4.60B` |
| **Ikusa Megami VERITA Gaiden (戦女神VERITA 外伝)** | `verita-gaiden` | SYS4 · `4.24N` |
| **Fuukan no Miyako Gracester (封緘のグラセスタ)** | `fukan` | SYS4 · `4.72` |
| **Tenmei no Conquista (天冥のコンキスタ)** | `tenmei` | SYS4 · `4.82J` |
| **Amayui Labyrinth Meister (天結いラビリンスマイスター)** | `labyrinth` | SYS4 · `4.85S` |
| **Eien no Senki (永焔の戦姫)** | `eien` | SYS4 · `4.24N` |
| **Soukai no Valkyria (蒼海のヴァルキュリア)** | `soukai2` | SYS4 · `4.24J` |
| **Soukai no Koujotachi (蒼海の皇女たち)** | `soukai1` | SYS4 · `4.13C` |
| **Mine Fukaki Se ni Tayutau Uta (峰深き瀬にたゆたう唄)** | `tayuuta` | SYS3 · `3.32I` |
| **Mahou ga Sekai o Sukuimasu! (魔法が世界を救います！)** | `mahou` | SYS3 · `3.32A` |
| **Meishoku no Reiki (冥色の隷姫)** | `meishoku` | SYS3 · `3.30D` |
| **Kuutei Senki (空帝戦騎)** | `kuutei` | SYS3 · `3.21F` |
| **Genrin no Hime Shougun 2 (幻燐の姫将軍2)** | `genrin2` | SYS3 · `3.09H` |
| **Ikusa Megami 2 (戦女神2)** | `bg2` | SYS3 · `3.37C` |

</details>

<details>
<summary><strong>Building from Source (Android / iOS / Nintendo Switch / Linux)</strong></summary>

### Android APK

Requires JDK 17, Android SDK (API 34), Android NDK, .NET 10 SDK, Python 3, CMake, and Ninja:

```bash
export ANDROID_SDK_ROOT=/path/to/android-sdk
export ANDROID_NDK_HOME="$ANDROID_SDK_ROOT/ndk/27.3.13750724"
./build-shared-libs.sh
(cd project && ./gradlew assembleDebug assembleRelease)
# Output: project/app/build/outputs/apk/{debug,release}/
```

Local Release builds without a release keystore are signed with a debug key and cannot upgrade official APKs in place.

### iOS IPA / Simulator

Requires an Apple Silicon Mac, Xcode 26, iOS SDK, Python 3.11+, and .NET 10 SDK. See [ios/README.md](ios/README.md) for details:

```bash
brew install cmake ninja xcodegen
(cd ios && dotnet workload install mobile-librarybuilder --skip-manifest-update)
bash ios/build-app.sh ipa  # ios/build/EushullyHub.ipa (unsigned)
bash ios/build-app.sh sim  # arm64 simulator app
```

### Nintendo Switch NRO

On Linux x64 with Docker, .NET SDK 10.0.404, ImageMagick, `fonts-noto-cjk`, curl, and zip/unzip:

```bash
bash native/switch/build.sh
```

Produces `build/switch/EushullyHub-Switch.zip`. Override the Homebrew Menu version string via `EUSHULLY_SWITCH_VERSION` (default `0.5.23`).

### Linux SDL2 Desktop Prototype (x64 / ARM64)

Requires .NET 10 SDK, Python 3.11+, Clang, zlib dev, CMake, Ninja, pkg-config, SDL2, FreeType2, libvorbis dev, and a CJK font such as `fonts-noto-cjk` (optionally `libavcodec-dev` + `libavutil-dev` for `.XWM`). Replace `linux-x64` with `linux-arm64` on ARM64:

```bash
(cd openmaid && python3 -X utf8 tools/opcodes_build.py --build)
dotnet publish native/Ome.NativeHost/Ome.NativeHost.csproj -c Release -r linux-x64 -o build/linux-x64/ome_native
cmake -S native/eushully_sdl -B build/linux-x64/eushully_sdl -GNinja \
  -DCMAKE_BUILD_TYPE=Release \
  -DOME_ENGINE_LIB="$(pwd)/build/linux-x64/ome_native/libome_engine.so"
cmake --build build/linux-x64/eushully_sdl
./build/linux-x64/eushully_sdl/eushully-sdl --selftest --codepage 936 --headless --shot /tmp/selftest.bmp --max-frames 30
./build/linux-x64/eushully_sdl/eushully-sdl --game-root /path/to/GameFolder --save-dir /path/to/saves/game --codepage 936
```

</details>

## Credits & License

- [OpenMaid/OpenMaidEngine](https://github.com/OpenMaid/OpenMaidEngine) — AGE engine core and reverse-engineering docs
- [TomorrowX6/AliceHub](https://github.com/TomorrowX6/AliceHub) — Launcher UI design, palette system, and `archive_jni`
- SDL2, FreeType2, libogg/libvorbis, FFmpeg, libarchive/xz, libcurl, libpng

Licensed under [GNU GPL v2](LICENSE) (see [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md) for third-party licenses).
