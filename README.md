<div align="center">
  <img src="project/app/src/main/res/mipmap-xxxhdpi/ic_launcher.png" width="96" height="96" alt="EushullyHub Icon" />
  <h1>EushullyHub</h1>
  <p><strong>Eushully &amp; Anastasia AGE（SYS3 / SYS4 / SYS5）多平台原生启动器</strong></p>
  <p>
    <a href="https://github.com/TomorrowX6/EushullyHub/actions/workflows/build.yml"><img src="https://github.com/TomorrowX6/EushullyHub/actions/workflows/build.yml/badge.svg" alt="Build" /></a>
    <a href="LICENSE"><img src="https://img.shields.io/badge/License-GPLv2-blue.svg" alt="License: GPLv2" /></a>
    <img src="https://img.shields.io/badge/QQ%20%E4%BA%A4%E6%B5%81%E7%BE%A4-383917628-12B7F5.svg" alt="QQ 交流群: 383917628" />
    <br />
    <a href="https://github.com/TomorrowX6/EushullyHub/releases"><img src="https://img.shields.io/badge/Platform-Android%20%28arm64--v8a%29-3DDC84.svg" alt="Android arm64-v8a" /></a>
    <a href="https://github.com/TomorrowX6/EushullyHub/releases"><img src="https://img.shields.io/badge/Platform-iOS%2015%2B-007AFF.svg" alt="iOS 15+" /></a>
    <a href="https://github.com/TomorrowX6/EushullyHub/releases"><img src="https://img.shields.io/badge/Platform-Nintendo%20Switch%20Homebrew-E60012.svg" alt="Nintendo Switch Homebrew" /></a>
  </p>
</div>

---

**EushullyHub** 是在 **Android、iOS / iPadOS 和 Nintendo Switch（Homebrew）** 上运行 Eushully / Anastasia **AGE（SYS3 / SYS4 / SYS5）** 游戏的开源启动器。引擎基于 [OpenMaidEngine](https://github.com/OpenMaid/OpenMaidEngine)：Android 与 iOS 使用 NativeAOT，Switch 使用 [mono-nx](https://github.com/exelix11/mono-nx) 解释执行，无需 Wine、Winlator 或 x86 转译。**不包含任何游戏本体**，请自行准备有权使用的游戏文件。

## 下载

前往 [最新 Release](https://github.com/TomorrowX6/EushullyHub/releases/latest) 获取安装包（开发构建见 [Actions → Build EushullyHub](https://github.com/TomorrowX6/EushullyHub/actions/workflows/build.yml)）。[v0.5.13](https://github.com/TomorrowX6/EushullyHub/releases/tag/v0.5.13) 的安装包如下：

| 平台 | 系统要求 | 安装包 |
| :--- | :--- | :--- |
| **Android** | Android 8.0+ · `arm64-v8a` | [EushullyHub-v0.5.13-arm64-v8a.apk](https://github.com/TomorrowX6/EushullyHub/releases/download/v0.5.13/EushullyHub-v0.5.13-arm64-v8a.apk)（直接安装） |
| **iOS / iPadOS** | iOS / iPadOS 15+ · `arm64` | [EushullyHub-v0.5.13-ios-unsigned.ipa](https://github.com/TomorrowX6/EushullyHub/releases/download/v0.5.13/EushullyHub-v0.5.13-ios-unsigned.ipa)（未签名，需自行签名侧载） |
| **Nintendo Switch** | Homebrew Menu · 完整应用模式 | [EushullyHub-v0.5.13-switch.zip](https://github.com/TomorrowX6/EushullyHub/releases/download/v0.5.13/EushullyHub-v0.5.13-switch.zip)（整包解压至 SD 卡根目录；暂不播放游戏内影片） |

Linux SDL2 桌面原型可从源码构建，不提供 Release 安装包。

## 核心特性

- **AGE 原生运行**：游戏目录收录 SYS3（3.09H–3.37C）、SYS4（4.13C–4.85S）与 SYS5（5.02）共 24 款作品，自动识别 `SYS3INI.BIN` / `SYS4INI.BIN` / `SYS5INI.BIN`。
- **本地导入与在线安装**：支持导入已安装的游戏目录或 ZIP（其他格式因平台而异）；可选在线安装，支持断点续传与 SHA-256 校验。
- **汉化与 MOD 管理**：支持 CP936 / CP932 / UTF-8 编码；应用补丁覆盖文件前会备份，支持还原。
- **存档管理**：按游戏隔离存档，支持 ZIP 导出与导入。
- **游戏内控制**：可调整速度、快进和自定义按键，支持全作材料/道具修改器与全局变量数值搜索器。

## 快速上手

- **Android**：安装 APK（可直接覆盖升级 v0.4.1）→ 导入游戏目录或压缩包 → 开始游戏。可在设置中切换应用专用目录或共享目录（`内部存储 → EushullyHub`）。
- **iOS / iPadOS**：签名侧载 IPA 后，导入已安装的游戏目录或 ZIP / 7z / RAR / TAR 压缩包。也可在「文件」App 中将每款游戏复制到「我的 iPhone / iPad → EushullyHub → Games」下的独立目录，然后回到应用下拉刷新。
- **Nintendo Switch**：将整个 ZIP 解压至 SD 卡根目录（不要只复制 NRO）。将已安装的游戏目录放入 `/switch/eushullyhub/games/`，每款游戏的目录顶层须包含 `SYS3INI.BIN`、`SYS4INI.BIN` 或 `SYS5INI.BIN`。从 HOME 菜单按住 **R** 启动已安装的游戏，以完整应用模式进入 Homebrew Menu（不要从相册启动），然后选择 **EushullyHub**。

> **在线下载**功能默认关闭，可在引导页或设置中阅读说明后开启。

<details>
<summary><strong>Nintendo Switch 操作指南</strong></summary>

列表用方向键或左摇杆选择，**A** 打开详情（启动、查看路径或设置单款游戏的编码），**X** 搜索，**Y** 打开设置，**B** 返回或退出。局内用触屏或左摇杆 / 方向键移动指针，默认 **A/B** 为左 / 右键，**L/R** 滚轮，**ZR** 按住快进。按 **L + R** 或 **+** 打开游戏内菜单，可调整速度、切换持续快进、改键或确认返回列表。可在设置编辑全局手柄配置，或在游戏详情和游戏内菜单编辑该游戏的配置。

存档按游戏保存在 `/switch/eushullyhub/saves/`。在游戏详情打开存档管理，可查看、删除、导出或恢复存档。将待导入的存档 ZIP 命名为 `import.zip`，放在 `/switch/eushullyhub/save-zips/<游戏目录名>/`；导出使用同一目录下的 `export.zip`。删除、导入或恢复成功后，可在 `backup.zip` 找到操作前的存档。如果导入或恢复失败且无法自动回滚，请先从错误提示所示路径另存 `recovery-*.zip`，再将它作为 `import.zip` 导入。请先退出游戏再管理存档。

也可将游戏文件夹或 ZIP 放入 `/switch/eushullyhub/imports/`，在库中按 **−** 打开导入列表。应用会暂存文件、验证 AGE 游戏，并显示进度；不会覆盖同名游戏。

要应用 AGE 补丁或翻译，将 `patch.zip` 放入 `/switch/eushullyhub/patches/<游戏目录名>/`，并在游戏详情打开补丁管理。应用前会备份被覆盖的文件；恢复会还原原始文件、删除补丁新增的文件。需要 Windows DLL 或 EXE 的补丁无法在 Switch 上运行。

在游戏库按 **+** 打开在线目录。在线访问默认关闭；阅读并接受条款后，只有手动查询或下载才会联网，可在设置中再次关闭。下载会校验 SHA-256；按 **B** 可暂停，未完成的文件保存在 `/switch/eushullyhub/downloads/`，再次选择相同下载可继续。

游戏卡片优先显示游戏文件夹中的本地封面（例如 `cover.png` 或 `folder.jpg`），其次显示随包提供的已识别游戏封面；没有封面时显示 AGE 引擎标识。

游戏详情中的修改器可设置每款游戏的默认速度、开关全局修改或 Ctrl 快进功能并浏览预设。游戏内按 **+** 或 **L+R** 打开菜单，可调整速度、读写 AGE 全局整数或应用匹配游戏的预设；存档仍由游戏本身写入。

Switch 版使用软件渲染，目前会跳过游戏内影片（包括开场动画等）。设置中可切换英语、日语和简体中文、调整默认编码、查看游戏/存档/下载缓存占用、清理下载缓存、查看崩溃日志及开源许可证，或运行无游戏文件的引擎自检；成功时生成 `/switch/eushullyhub/selftest.bmp`。清理下载缓存会移除可继续的下载，但不会删除已安装的游戏或存档。

</details>

<details>
<summary><strong>支持游戏（24 款：1 款 SYS5 + 17 款 SYS4 + 6 款 SYS3）</strong></summary>

| 游戏 | ID | 引擎 |
| :--- | :--- | :--- |
| **万千定数孤注破晓之刻（百千の定にかわたれし剋）** | `hyakusen` | SYS5 · `5.02` |
| **战女神ZERO（戦女神ZERO）** | `bg0` | SYS4 · `4.15D` |
| **战女神VERITA（戦女神VERITA）** | `verita` | SYS4 · `4.24N` |
| **姬狩 Dungeon Meister** | `himegari` | SYS4 · `4.24J` |
| **神采炼金名匠** | `kamidori` | SYS4 · `4.33G` |
| **创刻的动脉** | `arterial` | SYS4 · `4.38D` |
| **魔导巧壳** | `koukaku` | SYS4 · `4.43B` |
| **天秤的 La DEA（戦女神MEMORIA）** | `ladea` | SYS4 · `4.45D` |
| **神之狂想曲（神のラプソディ）** | `rhapsody` | SYS4 · `4.46E` |
| **珊海王的圆环** | `sankai` | SYS4 · `4.48I` |
| **天结神缘（天結いキャッスルマイスター）** | `amayui` | SYS4 · `4.60B` |
| **战女神VERITA 外传** | `verita-gaiden` | SYS4 · `4.24N` |
| **封缄之都古拉塞斯塔** | `fukan` | SYS4 · `4.72` |
| **天冥的征服者（天冥のコンキスタ）** | `tenmei` | SYS4 · `4.82J` |
| **天结迷宫大师（天結いラビリンスマイスター）** | `labyrinth` | SYS4 · `4.85S` |
| **永焰的战姬（永焔の戦姫）** | `eien` | SYS4 · `4.24N` |
| **苍海的女武神（蒼海のヴァルキュリア）** | `soukai2` | SYS4 · `4.24J` |
| **苍海的皇女们（蒼海の皇女たち）** | `soukai1` | SYS4 · `4.13C` |
| **深山间溪回荡之歌（峰深き瀬にたゆたう唄）** | `tayuuta` | SYS3 · `3.32I` |
| **魔法会拯救世界！（魔法が世界を救います！）** | `mahou` | SYS3 · `3.32A` |
| **冥色隶姬（冥色の隷姫）** | `meishoku` | SYS3 · `3.30D` |
| **空帝战骑（空帝戦騎）** | `kuutei` | SYS3 · `3.21F` |
| **幻燐的姬将军2** | `genrin2` | SYS3 · `3.09H` |
| **战女神2（戦女神2）** | `bg2` | SYS3 · `3.37C` |

</details>

<details>
<summary><strong>从源码构建（Android / iOS / Nintendo Switch / Linux）</strong></summary>

### Android APK

需要 JDK 17、Android SDK（API 34）、Android NDK、.NET 10 SDK、Python 3、CMake 与 Ninja：

```bash
export ANDROID_SDK_ROOT=/path/to/android-sdk
export ANDROID_NDK_HOME="$ANDROID_SDK_ROOT/ndk/27.3.13750724"
./build-shared-libs.sh
(cd project && ./gradlew assembleDebug assembleRelease)
# 输出：project/app/build/outputs/apk/{debug,release}/
```

本地 Release 构建未配置发布密钥时会使用调试签名，不能覆盖安装官方 APK。

### iOS IPA / 模拟器

需要 Apple Silicon Mac、Xcode 26、iOS SDK、Python 3.11+ 与 .NET 10 SDK。模拟器构建另需在 Xcode 中安装 iOS 模拟器运行时。详见 [iOS 构建与使用说明](ios/README.md)：

```bash
brew install cmake ninja xcodegen
(cd ios && dotnet workload install mobile-librarybuilder --skip-manifest-update)
bash ios/build-app.sh ipa  # ios/build/EushullyHub.ipa（未签名）
bash ios/build-app.sh sim  # arm64 模拟器应用
```

### Nintendo Switch NRO

在 Linux x64 上准备 Docker、.NET SDK 10.0.404、ImageMagick、`fonts-noto-cjk`、curl、zip / unzip，然后运行：

```bash
bash native/switch/build.sh
```

生成 `build/switch/EushullyHub-Switch.zip`。脚本下载并校验固定版本的 mono-nx SDK 和 FFmpeg，并在 devkitPro 容器中构建 NRO。可通过 `EUSHULLY_SWITCH_VERSION` 设置 Homebrew Menu 显示的版本，默认 `0.5.12`。

### Linux SDL2 桌面原型（x64 / ARM64）

需要 .NET 10 SDK、Python 3.11+、Clang、zlib 开发库、CMake、Ninja、pkg-config、SDL2、FreeType2、libvorbis 开发库以及用于自检的 CJK 字体（例如 `fonts-noto-cjk`）。可选安装 `libavcodec-dev` 和 `libavutil-dev` 以启用 `.XWM` 解码。以下以 x64 为例；ARM64 将 `linux-x64` 替换为 `linux-arm64`：

```bash
# 生成 opcode 元数据
(cd openmaid && python3 -X utf8 tools/opcodes_build.py --build)

# 编译 NativeAOT 引擎库
dotnet publish native/Ome.NativeHost/Ome.NativeHost.csproj -c Release -r linux-x64 -o build/linux-x64/ome_native

# 编译 SDL2 原生壳
cmake -S native/eushully_sdl -B build/linux-x64/eushully_sdl -GNinja \
  -DCMAKE_BUILD_TYPE=Release \
  -DOME_ENGINE_LIB="$(pwd)/build/linux-x64/ome_native/libome_engine.so"
cmake --build build/linux-x64/eushully_sdl

# 无游戏文件自检（验证 NativeAOT + FreeType CJK 渲染 + VM）
./build/linux-x64/eushully_sdl/eushully-sdl --selftest --codepage 936 --headless --shot /tmp/selftest.bmp --max-frames 30

# 启动任意已移植游戏（自动识别 SYS5INI.BIN / SYS4INI.BIN / SYS3INI.BIN）
./build/linux-x64/eushully_sdl/eushully-sdl \
  --game-root /path/to/GameFolder \
  --save-dir /path/to/saves/game \
  --codepage 936
```

</details>

## 致谢与许可

- [OpenMaid/OpenMaidEngine](https://github.com/OpenMaid/OpenMaidEngine) — AGE 核心引擎与逆向文档
- [TomorrowX6/AliceHub](https://github.com/TomorrowX6/AliceHub) — 启动器 UI 设计、配色体系与 `archive_jni`
- SDL2、FreeType2、libogg/libvorbis、FFmpeg、libarchive/xz

基于 [GNU GPL v2](LICENSE) 协议开源（第三方许可见 [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md)）。
