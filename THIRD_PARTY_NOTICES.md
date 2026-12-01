# Third-Party Notices

EushullyHub incorporates or builds upon the following open-source components:

## 1. OpenMaidEngine
- **Repository:** https://github.com/OpenMaid/OpenMaidEngine
- **Upstream Commit:** `c7172e2` (`develop`)
- **License:** MIT License (see `openmaid/LICENSE` and `openmaid/THIRD_PARTY_NOTICES.md`)
- **Usage:** Clean-room AGE (SYS4) VM, opcode metadata, asset/archive loaders, graphics compositor, text/ruby renderer, and save/settings persistence (`Ome.Engine.Devices`, `Ome.Engine`, `Ome.Engine.Vm`).

## 2. AliceHub
- **Repository:** https://github.com/TomorrowX6/AliceHub
- **License:** GNU GPL v2 (see AliceHub upstream repository)
- **Usage:** Launcher UI layouts, visual palette themes (`values/colors*.xml`, `values/styles*.xml`, drawables), and `archive_jni` JNI bridge architecture.

## 3. SDL2 (Simple DirectMedia Layer)
- **URL:** https://libsdl.org/
- **License:** zlib License

## 4. FreeType 2
- **URL:** https://freetype.org/
- **License:** FreeType License (FTL) / GNU GPL v2

## 5. libogg & libvorbis
- **URL:** https://xiph.org/
- **License:** BSD-3-Clause License

## 6. libarchive & xz (liblzma)
- **URL:** https://www.libarchive.org/ , https://tukaani.org/xz/
- **License:** BSD-2-Clause / 0BSD

## 7. .NET 10 NativeAOT Runtime
- **URL:** https://github.com/dotnet/runtime
- **License:** MIT License

## 8. Nintendo Switch build
- **mono-nx rel-3 / .NET 9 Switch runtime (MIT):** https://github.com/exelix11/mono-nx and https://github.com/exelix11/dotnet_runtime
- **devkitPro libnx (ISC) and SDL2_ttf (zlib):** https://github.com/switchbrew/libnx and https://github.com/libsdl-org/SDL_ttf
- **ICU 77.1 (Unicode License V3 and other notices):** https://github.com/unicode-org/icu/tree/release-77-1
- **Noto Sans CJK (SIL Open Font License 1.1):** https://github.com/notofonts/noto-cjk
- **FFmpeg 7.1.5 (LGPL-2.1-or-later):** https://ffmpeg.org/releases/ffmpeg-7.1.5.tar.xz. The Switch artifact includes the exact FFmpeg source archive; use `native/switch/build.sh` from the EushullyHub source to rebuild and relink the application.
