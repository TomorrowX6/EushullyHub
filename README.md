<div align="center">
  <img src="project/app/src/main/res/mipmap-xxxhdpi/ic_launcher.png" width="96" height="96" alt="EushullyHub Icon" />
  <h1>EushullyHub</h1>
  <p><strong>Eushully &amp; Anastasia AGE（SYS3 / SYS4）多平台原生启动器</strong></p>
  <p>
    <a href="https://github.com/TomorrowX6/EushullyHub/actions/workflows/build.yml"><img src="https://github.com/TomorrowX6/EushullyHub/actions/workflows/build.yml/badge.svg" alt="Build" /></a>
    <a href="LICENSE"><img src="https://img.shields.io/badge/License-GPLv2-blue.svg" alt="License: GPLv2" /></a>
    <img src="https://img.shields.io/badge/QQ%20%E4%BA%A4%E6%B5%81%E7%BE%A4-383917628-12B7F5.svg" alt="QQ 交流群: 383917628" />
    <br />
    <a href="https://github.com/TomorrowX6/EushullyHub/releases"><img src="https://img.shields.io/badge/Platform-Android%20%28arm64--v8a%29-3DDC84.svg" alt="Android arm64-v8a" /></a>
    <img src="https://img.shields.io/badge/Platform-Linux%20SDL2-FCC624.svg" alt="Linux SDL2" />
    <img src="https://img.shields.io/badge/Platform-Nintendo%20Switch%20Homebrew-E60012.svg" alt="Nintendo Switch Homebrew" />
    <img src="https://img.shields.io/badge/Platform-iOS%2015%2B%20%28Scaffold%29-007AFF.svg" alt="iOS 15+ (Scaffold)" />
  </p>
</div>

---

**EushullyHub** 是面向 **Android（`arm64-v8a`）、Linux（桌面原型）和 Nintendo Switch Homebrew（实验版）** 的 Eushully / Anastasia AGE（SYS3 + SYS4）开源启动器（iOS 为脚手架）。引擎基于 [OpenMaidEngine](https://github.com/OpenMaid/OpenMaidEngine)：Android 与 Linux 使用 NativeAOT，Switch 使用 [mono-nx](https://github.com/exelix11/mono-nx) 解释执行，无需 Wine、Winlator 或 x86 转译。**不包含任何游戏本体**，请自行准备有权使用的游戏文件。

## 下载

前往 [最新 Release](https://github.com/TomorrowX6/EushullyHub/releases/latest) 获取安装包（开发构建见 [Actions → Build EushullyHub](https://github.com/TomorrowX6/EushullyHub/actions/workflows/build.yml)）：

| 平台 | 系统要求 | 安装包 |
| :--- | :--- | :--- |
| **Android** | Android 8.0+ · `arm64-v8a` | `*.apk` 直接安装 |
| **Linux** | 桌面原型 · `arm64` / `x86_64` | 从源码构建 |
| **Switch** | Homebrew Menu · 完整应用模式 | Actions 中的 `EushullyHub-Switch.zip` |
| **iOS** | iOS 15+ | 脚手架，暂无安装包 |

## 核心特性

- **全系列原生支持**：覆盖 AGE SYS3（3.09H–3.37C）与 SYS4（4.13C–4.85S）全部 23 款作品，自动识别 `SYS4INI.BIN` / `SYS3INI.BIN`，GPU 渲染、零 JIT。
- **多格式本地导入**：支持文件夹与 `.zip` / `.rar` / `.7z` / `.iso`，自动修复中日文文件名编码；可选在线安装，支持断点续传与 SHA-256 校验。
- **汉化与 MOD 管理**：自动识别 `mai/` 汉化补丁与 CP936 / CP932 编码；覆盖前自动备份原文件，支持一键还原。
- **存档互通**：按游戏隔离存档，兼容 Windows PC 版，支持 ZIP 导出与导入。
- **局内菜单**：`0.5x–8x` 倍速、快进、虚拟手柄、实时修改器（内置 11 部作品预设）。

## 快速上手

- **Android**：安装 APK → 导入游戏目录或压缩包（或在设置中开启在线安装）→ 开始游戏。可在设置中切换应用专用目录或共享目录（`内部存储 → EushullyHub`）。
- **Linux**：按下方说明构建后执行 `eushully-sdl --game-root /path/to/GameFolder --save-dir /path/to/saves --codepage 936`。

> **在线下载**功能默认关闭，可在引导页或设置中阅读说明后开启。

### Nintendo Switch Homebrew

1. 从 [Actions](https://github.com/TomorrowX6/EushullyHub/actions/workflows/build.yml) 的成功构建下载 `EushullyHub-Switch` 产物，将其中的 **`EushullyHub-Switch.zip`** 整包解压到 SD 卡根目录（不要只复制 NRO）。产物中的 FFmpeg 源码无需复制。
2. 将已解包的游戏目录复制到 `/switch/eushullyhub/games/`，让每款游戏的目录顶层直接包含 `SYS3INI.BIN` 或 `SYS4INI.BIN`。存档按游戏保存在 `/switch/eushullyhub/saves/`。
3. 从 HOME 菜单按住 **R** 启动任意已安装的游戏进入完整应用模式的 Homebrew Menu（不能从相册启动），选择 **EushullyHub**。

列表用方向键或左摇杆选择，**A** 打开详情（启动、查看路径或设置单款游戏的编码），**X** 搜索，**Y** 打开设置，**B** 返回或退出。局内用触屏或左摇杆 / 方向键移动指针，默认 **A/B** 为左 / 右键，**L/R** 滚轮，**ZR** 按住快进。按 **L + R** 或 **+** 打开游戏内菜单，可调整速度、切换持续快进、改键或确认返回列表。可在设置编辑全局手柄配置，或在游戏详情和游戏内菜单编辑该游戏的配置。

在游戏详情打开存档管理，可查看、删除、导出或恢复存档。将待导入的存档 ZIP 命名为 `import.zip`，放在 `/switch/eushullyhub/save-zips/<游戏目录名>/`；导出使用同一目录下的 `export.zip`。删除、导入和恢复前会把当前存档备份到 `backup.zip`。请先退出游戏再管理存档。

也可将游戏文件夹或 ZIP 放入 `/switch/eushullyhub/imports/`，在库中按 **−** 打开导入列表。应用会暂存文件、验证 AGE 游戏，并显示进度；不会覆盖同名游戏。

要应用 AGE 补丁或翻译，将 `patch.zip` 放入 `/switch/eushullyhub/patches/<游戏目录名>/`，并在游戏详情打开补丁管理。应用前会备份被覆盖的文件；恢复会还原原始文件、删除补丁新增的文件。需要 Windows DLL 或 EXE 的补丁无法在 Switch 上运行。

在游戏库按 **+** 打开在线目录。在线访问默认关闭；阅读并接受条款后，只有手动查询或下载才会联网，可在设置中再次关闭。下载会校验 SHA-256；按 **B** 可暂停，未完成的文件保存在 `/switch/eushullyhub/downloads/`，再次选择相同下载可继续。

游戏卡片优先显示游戏文件夹中的本地封面（例如 `cover.png` 或 `folder.jpg`），其次显示随包提供的已识别游戏封面；没有封面时显示 AGE 引擎标识。

游戏详情中的修改器可设置每款游戏的默认速度、开关全局修改或 Ctrl 快进功能并浏览预设。游戏内按 **+** 或 **L+R** 打开菜单，可调整速度、读写 AGE 全局整数或应用匹配游戏的预设；存档仍由游戏本身写入。

Switch 版使用软件渲染。设置中可切换英语、日语和简体中文、调整默认编码、查看游戏/存档/下载缓存占用、清理下载缓存、查看崩溃日志及开源许可证，或运行无游戏文件的引擎自检；成功时生成 `/switch/eushullyhub/selftest.bmp`。清理下载缓存会移除可继续的下载，但不会删除已安装的游戏或存档。

<details>
<summary><strong>支持游戏（23 款：17 款 SYS4 + 6 款 SYS3）</strong></summary>

在线包含 14 款中文熟肉与 9 款日文生肉；导入本地汉化版时会自动识别。

| 游戏 | ID | 引擎 | 在线包语言 | 大小 |
| :--- | :--- | :--- | :--- | ---: |
| **战女神ZERO（戦女神ZERO）** | `bg0` | SYS4 · `4.15D` | 中文 | 4.29 GB |
| **战女神VERITA（戦女神VERITA）** | `verita` | SYS4 · `4.24N` | 中文 | 6.05 GB |
| **姬狩 Dungeon Meister** | `himegari` | SYS4 · `4.24J` | 中文 | 2.40 GB |
| **神采炼金名匠** | `kamidori` | SYS4 · `4.33G` | 中文 | 4.78 GB |
| **创刻的动脉** | `arterial` | SYS4 · `4.38D` | 中文 | 5.24 GB |
| **魔导巧壳** | `koukaku` | SYS4 · `4.43B` | 日文 | 6.90 GB |
| **天秤的 La DEA（戦女神MEMORIA）** | `ladea` | SYS4 · `4.45D` | 中文 | 7.18 GB |
| **神之狂想曲（神のラプソディ）** | `rhapsody` | SYS4 · `4.46E` | 中文 | 7.70 GB |
| **珊海王的圆环** | `sankai` | SYS4 · `4.48I` | 日文 | 5.58 GB |
| **天结神缘（天結いキャッスルマイスター）** | `amayui` | SYS4 · `4.60B` | 中文 | 7.93 GB |
| **战女神VERITA 外传** | `verita-gaiden` | SYS4 · `4.24N` | 中文 | 0.16 GB |
| **封缄之都古拉塞斯塔** | `fukan` | SYS4 · `4.72` | 中文 | 7.93 GB |
| **天冥的征服者（天冥のコンキスタ）** | `tenmei` | SYS4 · `4.82J` | 日文 | 8.77 GB |
| **天结迷宫大师（天結いラビリンスマイスター）** | `labyrinth` | SYS4 · `4.85S` | 日文 | 6.97 GB |
| **永焰的战姬（永焔の戦姫）** | `eien` | SYS4 · `4.24N` | 日文 | 0.59 GB |
| **苍海的女武神（蒼海のヴァルキュリア）** | `soukai2` | SYS4 · `4.24J` | 日文 | 1.91 GB |
| **苍海的皇女们（蒼海の皇女たち）** | `soukai1` | SYS4 · `4.13C` | 日文 | 1.80 GB |
| **深山间溪回荡之歌（峰深き瀬にたゆたう唄）** | `tayuuta` | SYS3 · `3.32I` | 中文 | 2.81 GB |
| **魔法会拯救世界！（魔法が世界を救います！）** | `mahou` | SYS3 · `3.32A` | 日文 | 1.22 GB |
| **冥色隶姬（冥色の隷姫）** | `meishoku` | SYS3 · `3.30D` | 中文 | 2.64 GB |
| **空帝战骑（空帝戦騎）** | `kuutei` | SYS3 · `3.21F` | 中文 | 1.68 GB |
| **幻燐的姬将军2** | `genrin2` | SYS3 · `3.09H` | 日文 | 2.24 GB |
| **战女神2（戦女神2）** | `bg2` | SYS3 · `3.37C` | 中文 | 1.46 GB |

</details>

<details>
<summary><strong>从源码构建（Linux / Android / Switch / iOS）</strong></summary>

### Nintendo Switch

在 Linux x64 上准备 Docker、.NET SDK 10.0.404、ImageMagick、`fonts-noto-cjk`、curl、zip / unzip，然后运行：

```bash
bash native/switch/build.sh
```

生成 `build/switch/EushullyHub-Switch.zip`。脚本下载并校验固定版本的 mono-nx SDK 和 FFmpeg，并在 devkitPro 容器中构建 NRO。

### Linux（ARM64 / x64）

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

### Android APK

需要 JDK 17、Android SDK (API 34)、Android NDK r27+、`.NET 10 SDK`、CMake 与 Ninja（构建脚本会自动交叉编译 SDL2、FreeType2、libogg/libvorbis、libarchive/xz 及仅含 WMAv1/WMAv2/WMAPro 解码器的最小静态 FFmpeg）：

```bash
export ANDROID_SDK_ROOT=/path/to/android-sdk
export ANDROID_NDK_HOME="$ANDROID_SDK_ROOT/ndk/27.3.13750724"
./build-shared-libs.sh
(cd project && ./gradlew assembleDebug assembleRelease)
# 输出：project/app/build/outputs/apk/{debug,release}/
```

### iOS（脚手架）

见 [`ios/README.md`](ios/README.md)，通过 `dotnet publish -r ios-arm64` 生成 NativeAOT 原生库并与 SDL2 + SwiftUI 启动器集成。

</details>

## 致谢与许可

- [OpenMaid/OpenMaidEngine](https://github.com/OpenMaid/OpenMaidEngine) — AGE 核心引擎与逆向文档
- [TomorrowX6/AliceHub](https://github.com/TomorrowX6/AliceHub) — 启动器 UI 设计、配色体系与 `archive_jni`
- SDL2、FreeType2、libogg/libvorbis、FFmpeg、libarchive/xz

基于 MIT 协议开源（第三方许可见 [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md)）。
