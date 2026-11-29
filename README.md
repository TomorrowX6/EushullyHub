<div align="center">
  <h1>EushullyHub</h1>
  <p><strong>Eushully AGE (SYS4) 多平台原生启动器 · 沿用 AliceHub UI 与原生架构</strong></p>
  <p>
    <img src="https://img.shields.io/badge/Platform-Android%20%28arm64--v8a%29-3DDC84.svg" alt="Android arm64-v8a" />
    <img src="https://img.shields.io/badge/Platform-Linux%20SDL2-1793D1.svg" alt="Linux SDL2" />
    <img src="https://img.shields.io/badge/Platform-iOS%2015%2B%20%28Scaffold%29-007AFF.svg" alt="iOS 15+" />
    <img src="https://img.shields.io/badge/Engine-OpenMaidEngine%20NativeAOT-6366F1.svg" alt="OpenMaidEngine NativeAOT" />
    <img src="https://img.shields.io/badge/License-MIT-blue.svg" alt="MIT License" />
  </p>
</div>

---

**EushullyHub** 是在 **Android (`arm64-v8a`)、Linux（桌面原型）与 iOS（规划/脚手架）** 上原生运行 Eushully **AGE (SYS4)** 游戏的开源启动器与管理工具。沿用 [AliceHub](https://github.com/TomorrowX6/AliceHub) 的界面体系与使用体验，底层基于 MIT 开源的 [OpenMaidEngine](https://github.com/OpenMaid/OpenMaidEngine) 通过 **.NET 10 NativeAOT** 编译为纯原生机器码库（`libome_engine.so`），搭配极薄的 **C11 + SDL2 + FreeType2 + libvorbisfile** 渲染/音频/输入适配层，**无需 Wine、Winlator、Godot 或 Mono JIT**。

> **不包含任何游戏本体**，请自行准备有权使用的游戏文件。

## 支持游戏（首期聚焦《战女神ZERO》）

| 游戏 | Profile ID | 引擎版本 | Catalog Revision | 支持级别 |
| :--- | :--- | :--- | :--- | :--- |
| **战女神ZERO（戦女神ZERO）** | `bg0` | AGE `4.15D` | `S4IC415` | 首发重点（原版 + 2.0 资料片 + `mai/` 开放式汉化完整实测） |
| 战女神VERITA（戦女神VERITA） | `verita` | AGE `4.24D` | `S4IC424` | OpenMaidEngine P3 |
| 姬狩 Dungeon Meister | `himegari` | AGE `4.22D` | `S4IC422` | OpenMaidEngine P3 |
| 神采炼金名匠 | `kamidori` | AGE `4.33G` | `S4IC433` | OpenMaidEngine P3 |
| 创刻的动脉 | `arterial` | AGE `4.38D` | `S4IC438` | OpenMaidEngine P3 |
| 魔导巧壳 | `koukaku` | AGE `4.43B` | `S4IC443` | OpenMaidEngine P3 |
| 天秤的 La DEA | `ladea` | AGE `4.45D` | `S4IC445` | OpenMaidEngine P3 |
| 神之狂想曲 | `rhapsody` | AGE `4.46E` | `S4IC446` | OpenMaidEngine P3 |
| 珊海王的圆环 | `sankai` | AGE `4.48I` | `S4IC448` | OpenMaidEngine P3 |

## 核心特性

- **纯原生 ARM64 引擎**：`OpenMaidEngine` 核心（548 条 AGE opcode、ALF/AAI/AGF/CUR、合成器、文字/Ruby 排版、存档编解码）通过 `.NET 10 NativeAOT` 编译为单文件原生 `libome_engine.so`，零 JIT、零转译。
- **原生中/日编码与 `mai/` 汉化覆盖层**：
  - 自动识别游戏目录下的开放式 `mai/` 汉化补丁（`mai/word.mai` 字符重映射表、`mai/sc/*.BIN` 脚本与 `mai/img/*.AGF` 汉化图片，无需 `AGE_cn.exe` 或 `mai.dll`），自动切换 `Noto Sans/Serif CJK SC` 简体中文字形；
  - 同时支持 `CP932 (Shift-JIS)` 日文原版与 `CP936 (GBK)` 汉化模式切换。
- **AliceHub 同款 UI 与工作流**：
  - 多主题配色（Indigo / Monet / Sakura / Ocean / Forest / Amber / Violet）与深浅模式自动跟随
  - 多格式本地压缩包导入（`.zip` / `.rar` / `.7z` / `.iso`，内置 `libarchive_jni` 与中文/日文文件名修复）
  - **无损汉化补丁 / MOD 管理**：覆盖前自动备份原文件至 `.eushullyhub_backup/`，支持一键还原
  - **Windows PC 兼容存档管理**：按游戏隔离 `SAVE.DAT` / `RT.DAT` / `S4SD` 存档，支持 ZIP 导出与导入
  - **局内悬浮菜单**：`0.5x–8x` 倍速调节、`Ctrl` 持续快进、虚拟手柄开关、实时修改器（内置《战女神ZERO》赛利卡属性预设及任意全局地址读写）

## 从源码构建

### 1. Linux 桌面原型（ARM64 / x64）

需要 `.NET 10 SDK (10.0.404+)`、Python 3.11+、CMake、Ninja、SDL2、FreeType2、libvorbisfile：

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

# 启动《战女神ZERO》（原版 CP932 或汉化 CP936）
./build/linux-arm64/eushully_sdl/eushully-sdl \
  --game-root /path/to/IkusaMegamiZERO \
  --save-dir /path/to/saves/bg0 \
  --game bg0 \
  --codepage 936
```

### 2. Android APK (`arm64-v8a`)

需要 JDK 17、Android SDK (API 34)、Android NDK r27+、`.NET 10 SDK`、CMake 与 Ninja：

```bash
export ANDROID_SDK_ROOT=/path/to/android-sdk
export ANDROID_NDK_HOME="$ANDROID_SDK_ROOT/ndk/27.3.13750724"
./build-shared-libs.sh
(cd project && ./gradlew assembleDebug)
# 输出：project/app/build/outputs/apk/debug/app-debug.apk
```

### 3. iOS IPA（脚手架）

见 [`ios/README.md`](ios/README.md)，通过 `dotnet publish -r ios-arm64` 生成 NativeAOT 原生库并与 SDL2 + SwiftUI 启动器集成。

## 致谢与许可

- [OpenMaid/OpenMaidEngine](https://github.com/OpenMaid/OpenMaidEngine)（MIT License）— AGE (SYS4) 核心引擎与逆向文档
- [TomorrowX6/AliceHub](https://github.com/TomorrowX6/AliceHub) — 启动器 UI 设计、配色体系与 `archive_jni`
- SDL2、FreeType2、libogg/libvorbis、libarchive/xz
