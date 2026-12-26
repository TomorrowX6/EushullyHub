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
  <p><strong>简体中文</strong> | <a href="README.en.md"><strong>English</strong></a> | <a href="README.ja.md"><strong>日本語</strong></a></p>
</div>

---

**EushullyHub** 是在 **Android、iOS / iPadOS 和 Nintendo Switch（Homebrew）** 上原生运行 Eushully / Anastasia **AGE（SYS3 / SYS4 / SYS5）** 作品的开源启动器。引擎基于 [OpenMaidEngine](https://github.com/OpenMaid/OpenMaidEngine)：Android 与 iOS 使用 NativeAOT，Switch 使用 [mono-nx](https://github.com/exelix11/mono-nx) 解释执行，无需 Wine、Winlator 或 x86 转译。**应用不包含任何游戏本体**，请自行准备有权使用的游戏文件。

本项目仅供学习与交流使用，由个人独立开发，与官方无任何关联。相关商标及版权均归官方所有。

## 核心特性

- **AGE 三代引擎原生运行**：内置收录 SYS3（3.09H–3.37C）、SYS4（4.13C–4.85S）与 SYS5（5.02）共 24 款作品，自动识别 `SYS3INI.BIN` / `SYS4INI.BIN` / `SYS5INI.BIN`；Android / iOS 支持 **FFmpeg 游戏内影片原生播放**（自动接入四轨混音器）。
- **多格式本地导入与在线安装**：支持文件夹、ZIP / 7z / RAR / TAR 压缩包及 `.iso` / `.mdf` / `.bin` / `.img` 光盘镜像（iOS / Android）；可选在线安装支持断点续传、并发控制、后台任务保活与 SHA-256 校验。
- **灵活存储迁移、自定义字体与汉化补丁**：Android 支持应用私有目录与自定义公共共享目录及**手动双向存储迁移**；Android / iOS 支持导入 `.ttf` / `.otf` / `.ttc` 自定义字体；支持 CP936 / CP932 / UTF-8 编码与无损补丁备份还原。
- **独立存档与多协议云同步**：全端按游戏隔离存档并支持 ZIP 备份与还原；Android / iOS 支持 **WebDAV / SMB / SFTP / FTP(S) / NFS** 双向云存档同步，Nintendo Switch 支持 **WebDAV** 云同步（启动前自动拉取、退出时自动上传，自动保留 `.conflict-*` 冲突副本）。
- **四轨独立混音、纯净截图与 AI 实时翻译**：全端游戏内菜单提供 **主音量 / BGM / 音效 / 语音** 四轨独立混音器与静音开关并持久化；支持一键纯净截图（Switch 直出 RGBA PNG）；支持游玩期间屏幕常亮；Android 端内置局内 AI 实时翻译。
- **手柄、悬浮菜单排序与全作修改器**：iOS / Android 提供可视化拖拽虚拟按键编辑器（支持 **ABXY / BAYX** 布局切换与网格对齐）与蓝牙/USB 手柄映射，Android 支持**局内悬浮菜单长按自定义排序**；Switch 支持收藏夹与 **全部 / 收藏 / 已安装** 筛选标签；全端内置全作材料/道具库修改器与全局变量数值搜索器。
- **隐私保护、应用内更新与自建镜像源**：Android / iOS 内置**隐私保护设置**（**安全屏幕**防截屏/录屏与最近任务遮罩，以及 **3×3 九宫格图案应用锁**）；支持检查 GitHub Releases 更新与 Markdown 更新日志渲染，并内置 `eushully.000.moe` 镜像回退（Android F-Droid 源、iOS SideStore / AltStore 源与 Switch 更新镜像）。

## 下载与软件源

前往 [最新 Release](https://github.com/TomorrowX6/EushullyHub/releases/latest) 获取安装包（开发构建见 [Actions → Build EushullyHub](https://github.com/TomorrowX6/EushullyHub/actions/workflows/build.yml)）。[v0.5.24](https://github.com/TomorrowX6/EushullyHub/releases/tag/v0.5.24) 的安装包与镜像源如下：

| 平台 | 系统要求 | 安装包 | 软件源 / 更新镜像 |
| :--- | :--- | :--- | :--- |
| **Android** | Android 8.0+ · `arm64-v8a` | [EushullyHub-v0.5.24-arm64-v8a.apk](https://github.com/TomorrowX6/EushullyHub/releases/download/v0.5.24/EushullyHub-v0.5.24-arm64-v8a.apk)（直接安装） | F-Droid / 更新镜像：`https://eushully.000.moe/store/files/fdroid/repo` |
| **iOS / iPadOS** | iOS / iPadOS 15+ · `arm64` | [EushullyHub-v0.5.24-ios-unsigned.ipa](https://github.com/TomorrowX6/EushullyHub/releases/download/v0.5.24/EushullyHub-v0.5.24-ios-unsigned.ipa)（未签名，需自行签名侧载） | SideStore / AltStore：`https://eushully.000.moe/store/files/altstore/source.json` |
| **Nintendo Switch** | Homebrew Menu · 完整应用模式 | [EushullyHub-v0.5.24-switch.zip](https://github.com/TomorrowX6/EushullyHub/releases/download/v0.5.24/EushullyHub-v0.5.24-switch.zip)（整包解压至 SD 卡根目录；暂不播放游戏内影片） | 更新镜像：`https://eushully.000.moe/store/files/switch/latest.json` |

Linux SDL2 桌面原型可从源码构建，不提供 Release 安装包。

## 快速上手

> **在线下载**功能默认关闭，可在引导页或设置中阅读说明后开启。

<details>
<summary><strong>Android 使用指南</strong></summary>

1. **安装应用**：直接安装 Release APK，或使用自建更新源自动检查更新（支持 Markdown 更新日志查看与镜像下载）。
2. **存储与导入**：在「设置 → 存储位置」中可切换应用专用目录或自定义公共共享目录（默认 `内部存储 → EushullyHub`），并支持在两者间**手动双向迁移**已有游戏与存档。支持导入游戏目录、压缩包或光盘镜像。
3. **云同步、隐私与局内工具**：支持 **WebDAV / SMB / SFTP / FTP(S) / NFS** 多协议云存档同步、**隐私保护**（安全屏幕 + 3×3 图案应用锁）、FFmpeg 游戏内影片播放、自定义字体（`.ttf/.otf/.ttc`）、局内四轨独立混音、悬浮菜单长按自定义排序、一键纯净截图、局内 AI 实时翻译、自定义虚拟手柄（含 ABXY/BAYX 切换）及全作实时修改器。

</details>

<details>
<summary><strong>iOS / iPadOS 使用指南</strong></summary>

1. **侧载与更新**：在 SideStore / AltStore 添加软件源 `https://eushully.000.moe/store/files/altstore/source.json`，或下载未签名 IPA 使用 Sideloadly / TrollStore / LiveContainer 等工具安装。应用内支持检查更新、查看 Markdown 更新日志、一键跳转 SideStore / AltStore 或下载并分享 IPA。
2. **导入游戏**：支持导入游戏目录、ZIP / 7z / RAR / TAR 压缩包及 `.iso` / `.mdf` / `.bin` / `.img` 光盘镜像，支持后台任务保活；亦可通过「文件」App 将游戏目录复制到 `我的 iPhone/iPad → EushullyHub → Games` 后下拉刷新。
3. **设置与局内工具**：设置中内置 **WebDAV / SMB / SFTP / FTP(S) / NFS 多协议云存档同步**（密码存于 iOS 钥匙串）、**隐私保护**（安全屏幕 + 3×3 图案应用锁）、**自定义字体管理**、**崩溃与引擎日志查看/分享**、**存储与缓存清理**、**开源许可证**与**游玩屏幕常亮**开关；支持 FFmpeg 游戏内影片播放，局内菜单支持四轨独立音频混音、屏幕常亮热切、可视化拖拽虚拟按键编辑器（含 ABXY/BAYX 切换与网格对齐）、一键截图及实时修改器。

</details>

<details>
<summary><strong>Nintendo Switch 操作指南</strong></summary>

- **安装与启动**：将整个 Switch ZIP 解压至 SD 卡根目录（不要只复制 NRO）。将已安装的游戏目录放入 `/switch/eushullyhub/games/`（顶层包含 `SYS3INI.BIN`、`SYS4INI.BIN` 或 `SYS5INI.BIN`）。在 HOME 菜单按住 **R** 启动任意已安装游戏进入完整应用模式 Homebrew Menu（不要从相册启动），然后打开 **EushullyHub**。
- **游戏库与收藏**：方向键/左摇杆浏览，**ZL / ZR** 切换 **全部 / 收藏 / 已安装** 筛选标签，**A** 打开详情，**X** 搜索，**Y** 打开设置，**+** 打开在线目录，**−** 打开本地导入，**B** 返回或退出。在游戏详情中按 **Y** 或选择「收藏」可将作品加入收藏夹。
- **局内菜单、混音与截图**：按 **+** 或 **L + R** 打开游戏内菜单，可调节游戏速度、持续快进、**四轨音频混音器（主音量 / BGM / 音效 / 语音，含独立静音并自动持久化）**、**一键纯净 PNG 截图**（保存至 `/switch/eushullyhub/screenshots/`）、FPS 叠层、改键、实时修改器（预设 / 角色 / 材料道具库 / 数值搜索器）或返回游戏库。
- **存档管理与 WebDAV 云同步**：存档按游戏隔离保存在 `/switch/eushullyhub/saves/`，支持 ZIP 导出/导入/恢复，以及在「设置 → WebDAV 云存档」中配置 `/switch/eushullyhub/webdav.ini` 实现双向同步与 `.conflict-*` 冲突备份（支持启动前与退出时自动同步）。
- **补丁、诊断与更新镜像**：补丁 `patch.zip` 置于 `/switch/eushullyhub/patches/<游戏目录名>/`，覆盖前自动备份并支持还原；检查更新在 GitHub API 不可达或限流时自动回退至 `https://eushully.000.moe/store/files/switch/latest.json`。Switch 版使用软件渲染，目前会跳过游戏内影片。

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

生成 `build/switch/EushullyHub-Switch.zip`。脚本下载并校验固定版本的 mono-nx SDK 和 FFmpeg，并在 devkitPro 容器中构建 NRO。可通过 `EUSHULLY_SWITCH_VERSION` 设置 Homebrew Menu 显示的版本，默认 `0.5.24`。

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
- SDL2、FreeType2、libogg/libvorbis、FFmpeg、libarchive/xz、libcurl、libpng

基于 [GNU GPL v2](LICENSE) 协议开源（第三方许可见 [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md)）。
