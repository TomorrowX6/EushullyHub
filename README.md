<div align="center">
  <h1>EushullyHub</h1>
  <p><strong>Eushully &amp; Anastasia AGE (SYS3 / SYS4) 全系列多平台原生启动器 · 沿用 AliceHub UI 与原生架构</strong></p>
  <p>
    <img src="https://img.shields.io/badge/Platform-Android%20%28arm64--v8a%29-3DDC84.svg" alt="Android arm64-v8a" />
    <img src="https://img.shields.io/badge/Platform-Linux%20SDL2-1793D1.svg" alt="Linux SDL2" />
    <img src="https://img.shields.io/badge/Platform-iOS%2015%2B%20%28Scaffold%29-007AFF.svg" alt="iOS 15+" />
    <img src="https://img.shields.io/badge/Engine-OpenMaidEngine%20NativeAOT-6366F1.svg" alt="OpenMaidEngine NativeAOT" />
    <img src="https://img.shields.io/badge/Games-23%20AGE%20Titles%20%2817%20SYS4%20%2B%206%20SYS3%29-F59E0B.svg" alt="23 AGE Titles" />
    <img src="https://img.shields.io/badge/License-MIT-blue.svg" alt="MIT License" />
  </p>
</div>

---

**EushullyHub** 是在 **Android (`arm64-v8a`)、Linux（桌面原型）与 iOS（规划/脚手架）** 上原生运行 Eushully 及姐妹品牌 Anastasia **全部 23 款 AGE（SYS3 + SYS4）** 游戏的开源启动器与管理工具。沿用 [AliceHub](https://github.com/TomorrowX6/AliceHub) 的界面体系与使用体验，底层基于 MIT 开源的 [OpenMaidEngine](https://github.com/OpenMaid/OpenMaidEngine) 通过 **.NET 10 NativeAOT** 编译为纯原生机器码库（`libome_engine.so`），搭配 **C11 + SDL2 + OpenGL ES 3.0 + FreeType2 + libvorbisfile + FFmpeg WMAv2 (`.XWM`)** 渲染/音频/输入适配层，**无需 Wine、Winlator、Godot 或 Mono JIT**。

> **不包含任何游戏本体**，请自行准备有权使用的游戏文件。

## 支持游戏（全 23 款 Eushully & Anastasia AGE 作品：17 款 SYS4 + 6 款 SYS3）

### AGE SYS4 世代（17 款：2008–2021）

| 游戏 | Profile ID | 引擎版本 | Catalog / ABI | 移植与实测状态 |
| :--- | :--- | :--- | :--- | :--- |
| **战女神ZERO（戦女神ZERO）** | `bg0` | AGE `4.15D` | `S4IC415` / `SYS4415` | 在线安装就绪（原版 + 2.0 + `mai/` 简中） |
| **姬狩 Dungeon Meister** | `himegari` | AGE `4.24J` | `S4IC422` / `SYS4422` | 在线安装就绪（v1.03 + AP01 + `mai/` 简中） |
| **战女神VERITA（戦女神VERITA）** | `verita` | AGE `4.24N` | `S4IC424` / `SYS4424` | 在线安装就绪（Ver2.0 + AP01–03 + `mai/` 简中） |
| **神采炼金名匠** | `kamidori` | AGE `4.33G` | `S4IC433` / `SYS4433` | 在线安装就绪（Ver2.0 + AP01–03 + CP936 简中） |
| **创刻的动脉** | `arterial` | AGE `4.38D` | `S4IC438` / `SYS4438` | 在线安装就绪（Ver2.0 + AP01–04 + 简中） |
| **苍海的皇女们（蒼海の皇女たち）** | `soukai1` | AGE `4.13C` | `S4IC413` / `SYS4413` | 引擎移植完成（100% 指令覆盖，Anastasia） |
| **苍海的女武神（蒼海のヴァルキュリア）** | `soukai2` | AGE `4.24J` | `S4IC424` / `SYS4424-soukai2` | 引擎移植完成（100% 指令覆盖，Anastasia） |
| **战女神VERITA外传** | `verita-gaiden` | AGE `4.24N` | `S4IC424` / `SYS4424` | 引擎移植完成（`S4IC424` 独立分流 + `mai/` 简中） |
| **永焰的战姬（永焔の戦姫）** | `eien` | AGE `4.24N` | `S4IC424` / `SYS4424-eien` | 引擎移植完成（100% 指令覆盖） |
| **魔导巧壳** | `koukaku` | AGE `4.43B` | `S4IC443` / `SYS4443` | 实测通过（v1.03 + AP01 CP932） |
| **天秤的 La DEA（戦女神MEMORIA）** | `ladea` | AGE `4.45D` | `S4IC445` / `SYS4445` | 实测通过（Ver2.0 + AP01–02 + `mai/` 简中） |
| **神之狂想曲（神のラプソディ）** | `rhapsody` | AGE `4.46E` | `S4IC446` / `SYS4446` | 实测通过（v1.01 + AP01 + CP936 简中） |
| **珊海王的圆环** | `sankai` | AGE `4.48I` | `S4IC448` / `SYS4448` | 实测通过（v1.04 + AP01–03 CP932） |
| **天结神缘（天結いキャッスルマイスター）** | `amayui` | AGE `4.60B` | `S4IC450` / `SYS4450` | 引擎移植完成（Live2D Cubism + 简中 `mai/`） |
| **封缄之都古拉塞斯塔** | `fukan` | AGE `4.72` | `S4IC472` / `SYS4472` | 引擎移植完成（`.XWM` 音频 + 40 导出扩展 `AGERC` + `MaiHH.dll` `0x889F` 简中） |
| **天冥的征服者（天冥のコンキスタ）** | `tenmei` | AGE `4.82J` | `S4IC482` / `SYS4482` | 引擎移植完成（Direct2D/DirectWrite 软光栅 + `.XWM` + XInput） |
| **天结迷宫大师（天結いラビリンスマイスター）** | `labyrinth` | AGE `4.85S` | `S4IC485` / `SYS4485` | 引擎移植完成（D2D/DWrite + `.XWM` + 音频口型电平 + 内置修改器预设） |

### 经典 AGE SYS3 世代（6 款：2002–2006，`SYS3INI.BIN` / `DrawMode=0` DirectDraw 2D）

| 游戏 | Profile ID | 引擎版本 | Catalog / ABI | 移植与实测状态 |
| :--- | :--- | :--- | :--- | :--- |
| **战女神2（戦女神2）** | `bg2` | AGE `3.37C` | `S3IC288` / `SYS3288` | 引擎移植完成（DirectDraw 2D + `.ACI` 透明遮罩 + `mai/` 简中 + `S3SD` 存档） |
| **幻燐的姬将军2** | `genrin2` | AGE `3.09H` | `S3IC309` / `SYS3309` | 引擎移植完成（`APPEND.AAI` + DirectDraw 2D + `S3SD` 存档） |
| **空帝战骑（空帝戦騎）** | `kuutei` | AGE `3.21F` | `S3IC321` / `SYS3321` | 引擎移植完成（DirectDraw 2D + `mai/` 简中 + `S3SD` 存档） |
| **冥色隶姬（冥色の隷姫）** | `meishoku` | AGE `3.30D` | `S3IC324` / `SYS3324` | 引擎移植完成（`APPEND.AAI` + DirectDraw 2D + `mai/` 简中） |
| **深山间溪回荡之歌（峰深き瀬にたゆたう唄）** | `tayuuta` | AGE `3.32I` | `S3IC324` / `SYS3324` | 引擎移植完成（DirectDraw 2D + `mai/` 简中） |
| **魔法会拯救世界！（魔法が世界を救います！）** | `mahou` | AGE `3.32A` | `S3IC324` / `SYS3324` | 引擎移植完成（DirectDraw 2D + `S3SD` 存档，Anastasia） |

> 注：早期非 AGE 引擎作品（1999《战女神1》DelphiX、2001《幻燐的姬将军1》`shaft.exe`、以及 Ren'Py 移植版）不属于 AGE SYS3/SYS4 架构。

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
  - 多主题配色（Indigo / Monet / Sakura / Ocean / Forest / Amber / Violet）与深浅模式自动跟随
  - 多格式本地压缩包导入（`.zip` / `.rar` / `.7z` / `.iso`，内置 `libarchive_jni` 与中文/日文文件名修复），自动识别 `SYS4INI.BIN` 与 `SYS3INI.BIN`
  - **无损汉化补丁 / MOD 管理**：覆盖前自动备份原文件至 `.eushullyhub_backup/`，支持一键还原
  - **Windows PC 兼容存档管理**：按游戏隔离 `SAVE.DAT` / `RT.DAT` / `S4SD` / `S3SD` 存档，支持 ZIP 导出与导入
  - **局内悬浮菜单**：`0.5x–8x` 倍速调节、`Ctrl` 持续快进、虚拟手柄开关、实时修改器（内置《战女神ZERO》与《天结迷宫大师》预设及任意全局地址读写）

## 从源码构建

### 1. Linux 桌面原型（ARM64 / x64）

需要 `.NET 10 SDK (10.0.404+)`、Python 3.11+、CMake、Ninja、SDL2、FreeType2、libvorbisfile、libavcodec/libavutil：

```bash
# 生成 opcode 元数据
(cd openmaid && python3 -X utf8 tools/opcodes_build.py --build)

# 编译 NativeAOT 引擎库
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

需要 JDK 17、Android SDK (API 34)、Android NDK r27+、`.NET 10 SDK`、CMake 与 Ninja（构建脚本会自动静态编译仅含 WMAv1/WMAv2/WMAPro 解码器的最小 FFmpeg）：

```bash
export ANDROID_SDK_ROOT=/path/to/android-sdk
export ANDROID_NDK_HOME="$ANDROID_SDK_ROOT/ndk/27.3.13750724"
./build-shared-libs.sh
(cd project && ./gradlew assembleDebug assembleRelease)
# 输出：project/app/build/outputs/apk/{debug,release}/
```

### 3. iOS IPA（脚手架）

见 [`ios/README.md`](ios/README.md)，通过 `dotnet publish -r ios-arm64` 生成 NativeAOT 原生库并与 SDL2 + SwiftUI 启动器集成。

## 致谢与许可

- [OpenMaid/OpenMaidEngine](https://github.com/OpenMaid/OpenMaidEngine)（MIT License）— AGE 核心引擎与逆向文档
- [TomorrowX6/AliceHub](https://github.com/TomorrowX6/AliceHub) — 启动器 UI 设计、配色体系与 `archive_jni`
- SDL2、FreeType2、libogg/libvorbis、FFmpeg (LGPL/MIT wmav1/wmav2/wmapro)、libarchive/xz
