<div align="center">
  <img src="project/app/src/main/res/mipmap-xxxhdpi/ic_launcher.png" width="96" height="96" alt="EushullyHub Icon" />
  <h1>EushullyHub</h1>
  <p><strong>Eushully &amp; Anastasia AGE (SYS3 / SYS4) 全系列多平台原生启动器 · 沿用 AliceHub UI 与原生架构</strong></p>
  <p>
    <a href="https://github.com/TomorrowX6/EushullyHub/actions/workflows/build.yml"><img src="https://github.com/TomorrowX6/EushullyHub/actions/workflows/build.yml/badge.svg" alt="Build" /></a>
    <img src="https://img.shields.io/badge/QQ%20%E4%BA%A4%E6%B5%81%E7%BE%A4-383917628-12B7F5.svg" alt="QQ 交流群: 383917628" />
    <img src="https://img.shields.io/badge/Platform-Android%20%28arm64--v8a%29-3DDC84.svg" alt="Android arm64-v8a" />
    <img src="https://img.shields.io/badge/Platform-Linux%20SDL2-1793D1.svg" alt="Linux SDL2" />
    <img src="https://img.shields.io/badge/Platform-iOS%2015%2B%20%28Scaffold%29-007AFF.svg" alt="iOS 15+" />
    <br />
    <img src="https://img.shields.io/badge/Engine-OpenMaidEngine%20NativeAOT-6366F1.svg" alt="OpenMaidEngine NativeAOT" />
    <img src="https://img.shields.io/badge/Games-23%20AGE%20Titles%20%2817%20SYS4%20%2B%206%20SYS3%29-F59E0B.svg" alt="23 AGE Titles" />
    <img src="https://img.shields.io/badge/License-MIT-blue.svg" alt="MIT License" />
  </p>
</div>

---

**EushullyHub** 是在 **Android (`arm64-v8a`)、Linux（桌面原型）与 iOS（规划/脚手架）** 上原生运行 Eushully 及姐妹品牌 Anastasia **全部 23 款 AGE（SYS3 + SYS4）** 游戏的开源启动器与管理工具。沿用 [AliceHub](https://github.com/TomorrowX6/AliceHub) 的界面体系与使用体验，底层基于 MIT 开源的 [OpenMaidEngine](https://github.com/OpenMaid/OpenMaidEngine) 通过 **.NET 10 NativeAOT** 编译为纯原生机器码库（`libome_engine.so`），搭配 **C11 + SDL2 + OpenGL ES 3.0 + FreeType2 + libvorbisfile + FFmpeg WMAv1/WMAv2/WMAPro (`.XWM`)** 渲染/音频/输入适配层，**无需 Wine、Winlator、Godot 或 Mono JIT**。

> **本仓库不包含任何游戏本体**，请自行准备有权使用的游戏文件。应用内在线下载功能默认关闭，可在首次引导或设置中阅读说明后手动开启。

## 下载与快速上手

- **Android (`arm64-v8a`, Android 8.0+)**：前往 [GitHub Releases（最新版）](https://github.com/TomorrowX6/EushullyHub/releases/latest) 直接下载永久固定签名 APK（开发构建见 [Actions → Build EushullyHub](https://github.com/TomorrowX6/EushullyHub/actions/workflows/build.yml)）。
- **导入或安装游戏**：
  - **本地导入**：支持直接导入游戏目录或 `.zip` / `.rar` / `.7z` / `.iso` 压缩包（内置 `libarchive_jni`，自动识别 `SYS4INI.BIN` 与 `SYS3INI.BIN` 并修复中日文文件名编码）。
  - **在线安装（可选）**：在引导页或设置中开启后，可从内置目录直接下载全部 **23 款** 游戏资源，支持多线程并发、HTTP `Range` 断点续传、SHA-256 逐文件校验与补丁包自动解压。
  - **存储路径**：可在设置中切换应用专用目录或公共存储目录（`内部存储 → EushullyHub`）。

## 支持游戏（全 23 款 Eushully & Anastasia AGE 作品：17 款 SYS4 + 6 款 SYS3）

### AGE SYS4 世代（17 款：2008–2021）

| 游戏 | ID | 引擎版本 | Catalog / ABI | 线上包语言与内容 | 大小 | 特性说明 |
| :--- | :--- | :--- | :--- | :--- | ---: | :--- |
| **战女神ZERO（戦女神ZERO）** | `bg0` | AGE `4.15D` | `S4IC415` / `SYS4415` | 熟肉（Ver2.0 + `mai/`） | 4.29 GB | 内置修改器预设 |
| **战女神VERITA（戦女神VERITA）** | `verita` | AGE `4.24N` | `S4IC424` / `SYS4424` | 熟肉（Ver2.0 + AP01–03 + `mai/`） | 6.05 GB | 内置修改器预设 |
| **姬狩 Dungeon Meister** | `himegari` | AGE `4.24J` | `S4IC422` / `SYS4422` | 熟肉（v1.03 + AP01 + `mai/`） | 2.40 GB | 内置修改器预设 |
| **神采炼金名匠** | `kamidori` | AGE `4.33G` | `S4IC433` / `SYS4433` | 熟肉（Ver2.0 + AP01–03 + CP936） | 4.78 GB | BMP-as-AGF + 内置修改器预设 |
| **创刻的动脉** | `arterial` | AGE `4.38D` | `S4IC438` / `SYS4438` | 熟肉（Ver2.0 + AP01–04 + CP936） | 5.24 GB | 内置修改器预设 |
| **魔导巧壳** | `koukaku` | AGE `4.43B` | `S4IC443` / `SYS4443` | 生肉（v1.03 + AP01） | 6.90 GB | 内置修改器预设 |
| **天秤的 La DEA（戦女神MEMORIA）** | `ladea` | AGE `4.45D` | `S4IC445` / `SYS4445` | 熟肉（Ver2.0 + AP01–02 + `mai/`） | 7.18 GB | 内置修改器预设 |
| **神之狂想曲（神のラプソディ）** | `rhapsody` | AGE `4.46E` | `S4IC446` / `SYS4446` | 熟肉（v1.01 + AP01 + CP936） | 7.70 GB | 内置修改器预设 |
| **珊海王的圆环** | `sankai` | AGE `4.48I` | `S4IC448` / `SYS4448` | 生肉（v1.04 + AP01–03） | 5.58 GB | 内置修改器预设 |
| **天结神缘（天結いキャッスルマイスター）** | `amayui` | AGE `4.60B` | `S4IC450` / `SYS4450` | 熟肉（Ver2.0 + AP01–02 + CP936） | 7.93 GB | Live2D Cubism + 内置修改器预设 |
| **战女神VERITA 外传** | `verita-gaiden` | AGE `4.24N` | `S4IC424` / `SYS4424` | 熟肉（`mai/`） | 0.16 GB | `S4IC424` 独立分流 |
| **封缄之都古拉塞斯塔** | `fukan` | AGE `4.72` | `S4IC472` / `SYS4472` | 熟肉（`mai/` + `0x889F` 映射） | 7.93 GB | `.XWM` 音频 + 40 导出扩展 `AGERC` |
| **天冥的征服者（天冥のコンキスタ）** | `tenmei` | AGE `4.82J` | `S4IC482` / `SYS4482` | 生肉（v1.07 + AP01–03/11） | 8.77 GB | D2D/DWrite UI + `.XWM` + XInput |
| **天结迷宫大师（天結いラビリンスマイスター）** | `labyrinth` | AGE `4.85S` | `S4IC485` / `SYS4485` | 生肉（v1.03 + AP01–02） | 6.97 GB | D2D/DWrite + `.XWM` + 内置修改器预设 |
| **永焰的战姬（永焔の戦姫）** | `eien` | AGE `4.24N` | `S4IC424` / `SYS4424-eien` | 生肉 | 0.59 GB | `S4IC424` 独立分流 |
| **苍海的女武神（蒼海のヴァルキュリア）** | `soukai2` | AGE `4.24J` | `S4IC424` / `SYS4424-soukai2` | 生肉 | 1.91 GB | Anastasia 作品 |
| **苍海的皇女们（蒼海の皇女たち）** | `soukai1` | AGE `4.13C` | `S4IC413` / `SYS4413` | 生肉 | 1.80 GB | Anastasia 作品 |

### 经典 AGE SYS3 世代（6 款：2002–2006，`SYS3INI.BIN` / `DrawMode=0` DirectDraw 2D）

| 游戏 | ID | 引擎版本 | Catalog / ABI | 线上包语言与内容 | 大小 | 特性说明 |
| :--- | :--- | :--- | :--- | :--- | ---: | :--- |
| **深山间溪回荡之歌（峰深き瀬にたゆたう唄）** | `tayuuta` | AGE `3.32I` | `S3IC324` / `SYS3324` | 熟肉（`mai/`） | 2.81 GB | DirectDraw 2D + `S3SD` 存档 |
| **魔法会拯救世界！（魔法が世界を救います！）** | `mahou` | AGE `3.32A` | `S3IC324` / `SYS3324` | 生肉（v1.01） | 1.22 GB | Anastasia + `S3SD` 存档 |
| **冥色隶姬（冥色の隷姫）** | `meishoku` | AGE `3.30D` | `S3IC324` / `SYS3324` | 熟肉（`APPEND.AAI` + `mai/`） | 2.64 GB | DirectDraw 2D + `S3SD` 存档 |
| **空帝战骑（空帝戦騎）** | `kuutei` | AGE `3.21F` | `S3IC321` / `SYS3321` | 熟肉（`mai/`） | 1.68 GB | DirectDraw 2D + `S3SD` 存档 |
| **幻燐的姬将军2** | `genrin2` | AGE `3.09H` | `S3IC309` / `SYS3309` | 生肉（`APPEND.AAI`） | 2.24 GB | DirectDraw 2D + `S3SD` 存档 |
| **战女神2（戦女神2）** | `bg2` | AGE `3.37C` | `S3IC288` / `SYS3288` | 熟肉（`mai/`） | 1.46 GB | DirectDraw 2D + `.ACI` 透明遮罩 + `S3SD` |

> 注：
> - 全部 23 款中，线上包当前含 **14 款中文熟肉 + 9 款日文生肉**（部分旧作如《魔导巧壳》《幻燐2》《天结迷宫大师》的民间汉化封在 Windows x86 加壳 DLL 中，线上提供原生 ARM64 可直接运行的日版基底与官方更新/Append；若导入本地汉化版，启动器会自动识别 `mai/` 与 `CP936` 编码）。
> - 早期非 AGE 引擎作品（1999《战女神1》DelphiX、2001《幻燐的姬将军1》`shaft.exe`、以及 Ren'Py 移植版）不属于 AGE SYS3/SYS4 架构。

## 核心特性

- **纯原生 ARM64 引擎 + 硬件 GPU 渲染 + 全世代覆盖**：
  - `OpenMaidEngine` 核心通过 `.NET 10 NativeAOT` 编译为单文件原生 `libome_engine.so`（WorkstationGC + 移动内存上限约束），零 JIT、零转译；
  - 内置 **OpenGL ES 3.0 (Android) / OpenGL 3.3 Core (Linux)** 批处理 2D/多边形 GPU 渲染器（`gpu_gl.c` + `GpuFrameSubmitter.cs`，支持 FBO 转场/马赛克/着色/混合模式，自动保留无头软光栅回退）；
  - 完整支持 **AGE 3.09H–3.37C (SYS3 DirectDraw 2D / `DrawMode=0` / `.ACI` / `S3SD` v2 存档)**、**AGE 4.13C–4.60B (D3D9 保留对象 / Live2D)** 与 **AGE 4.72–4.85S (Direct2D/DirectWrite UI、40 导出扩展 `AGERC` 巡逻碰撞 AI、XInput)**；
  - 内置 **OGG Vorbis + FFmpeg WMAv1/WMAv2/WMAPro (`.XWM`) 内存流式混音**（`audio_mixer.c`），短音效预解码、长 BGM 实时流式解码，消除切歌卡顿与高内存峰值。
- **原生中/日编码、BMP-as-AGF 与 `mai/` / `MaiHH.dll` 汉化覆盖层**：
  - 自动识别开放式 `mai/` 汉化补丁（`mai/word.mai` 精确 CP932 best-fit 重映射，自动适配 `MaiHH.dll` `0x889F` 与标准 `0x8140` 槽位下界、`mai/sc/*.BIN`、`mai/img/*.AGF`）、根目录散文件覆写（含 BMP 封装 `.AGF` UI 资产）以及 `CP936 (GBK)` / `CP932 (Shift-JIS)` 自动切换；
  - 支持同版本目录（如 `S4IC424` 四作、`S3IC324` 三作）通过标题与 `+0xf0` 全局变量维度自动精准分流；
  - FreeType2 字体栅格化器采用 `OS/2 sTypoAscender` 纵向基线归一化，避免 `NotoSansCJK` 在中文字形下缘裁剪。
- **AliceHub 同款 UI 与工作流**：
  - 多主题配色（Monet 动态取色 / Indigo / Sakura / Ocean / Forest / Amber / Violet）与深浅模式、多语言界面（简中 / 日语 / 英语）自动跟随；
  - 多格式本地压缩包导入（`.zip` / `.rar` / `.7z` / `.iso`，内置 `libarchive_jni`）与 23 款全系列可选在线断点续传安装；
  - **无损汉化补丁 / MOD 管理**：覆盖前自动备份原文件至 `.eushullyhub_backup/`，支持一键还原；
  - **Windows PC 兼容存档管理**：按游戏隔离 `SAVE.DAT` / `RT.DAT` / `S4SD` / `S3SD` 存档，支持 ZIP 导出与导入；
  - **局内悬浮菜单**：`0.5x–8x` 倍速调节、`Ctrl` 持续快进、虚拟手柄开关、实时修改器（内置 11 部作品常用预设及任意全局地址读写）。

<details>
<summary><strong>从源码构建（Linux / Android APK / iOS 脚手架）</strong></summary>

### 1. Linux 桌面原型（ARM64 / x64）

需要 `.NET 10 SDK (10.0.404+)`、Python 3.11+、CMake、Ninja、SDL2、FreeType2、libvorbisfile（可选 `libavcodec-dev` + `libavutil-dev` 以启用 `.XWM` 解码）：

```bash
# 生成 opcode 元数据
(cd openmaid && python3 -X utf8 tools/opcodes_build.py --build)

# 编译 NativeAOT 引擎库（x64 将 linux-arm64 改为 linux-x64）
dotnet publish native/Ome.NativeHost/Ome.NativeHost.csproj -c Release -r linux-arm64 -o build/linux-arm64/ome_native

# 编译 SDL2 原生壳
cmake -S native/eushully_sdl -B build/linux-arm64/eushully_sdl -GNinja \
  -DCMAKE_BUILD_TYPE=Release \
  -DOME_ENGINE_LIB="$(pwd)/build/linux-arm64/ome_native/libome_engine.so"
cmake --build build/linux-arm64/eushully_sdl

# 无游戏文件自检（验证 NativeAOT + FreeType CJK 渲染 + VM）
./build/linux-arm64/eushully_sdl/eushully-sdl --selftest --codepage 936 --headless --shot /tmp/selftest.bmp

# 启动任意已移植游戏（自动识别 SYS4INI.BIN / SYS3INI.BIN）
./build/linux-arm64/eushully_sdl/eushully-sdl \
  --game-root /path/to/GameFolder \
  --save-dir /path/to/saves/game \
  --codepage 936
```

### 2. Android APK (`arm64-v8a`)

需要 JDK 17、Android SDK (API 34)、Android NDK r27+、`.NET 10 SDK`、CMake 与 Ninja（构建脚本会自动交叉编译 SDL2、FreeType2、libogg/libvorbis、libarchive/xz 及仅含 WMAv1/WMAv2/WMAPro 解码器的最小静态 FFmpeg）：

```bash
export ANDROID_SDK_ROOT=/path/to/android-sdk
export ANDROID_NDK_HOME="$ANDROID_SDK_ROOT/ndk/27.3.13750724"
./build-shared-libs.sh
(cd project && ./gradlew assembleDebug assembleRelease)
# 输出：project/app/build/outputs/apk/{debug,release}/
```

### 3. iOS IPA（脚手架）

见 [`ios/README.md`](ios/README.md)，通过 `dotnet publish -r ios-arm64` 生成 NativeAOT 原生库并与 SDL2 + SwiftUI 启动器集成。

</details>

## 致谢与许可

- [OpenMaid/OpenMaidEngine](https://github.com/OpenMaid/OpenMaidEngine)（MIT License）— AGE 核心引擎与逆向文档
- [TomorrowX6/AliceHub](https://github.com/TomorrowX6/AliceHub) — 启动器 UI 设计、配色体系与 `archive_jni`
- SDL2、FreeType2、libogg/libvorbis、FFmpeg (LGPL/MIT wmav1/wmav2/wmapro)、libarchive/xz
