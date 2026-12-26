<div align="center">
  <img src="project/app/src/main/res/mipmap-xxxhdpi/ic_launcher.png" width="96" height="96" alt="EushullyHub Icon" />
  <h1>EushullyHub</h1>
  <p><strong>エウシュリー / アナスタシア AGE（SYS3 / SYS4 / SYS5）マルチプラットフォーム・ネイティブランチャー</strong></p>
  <p>
    <a href="https://github.com/TomorrowX6/EushullyHub/actions/workflows/build.yml"><img src="https://github.com/TomorrowX6/EushullyHub/actions/workflows/build.yml/badge.svg" alt="Build" /></a>
    <a href="LICENSE"><img src="https://img.shields.io/badge/License-GPLv2-blue.svg" alt="License: GPLv2" /></a>
    <img src="https://img.shields.io/badge/QQ%20%E3%82%B0%E3%83%AB%E3%83%BC%E3%83%97-383917628-12B7F5.svg" alt="QQ グループ: 383917628" />
    <br />
    <a href="https://github.com/TomorrowX6/EushullyHub/releases"><img src="https://img.shields.io/badge/Platform-Android%20%28arm64--v8a%29-3DDC84.svg" alt="Android arm64-v8a" /></a>
    <a href="https://github.com/TomorrowX6/EushullyHub/releases"><img src="https://img.shields.io/badge/Platform-iOS%2015%2B-007AFF.svg" alt="iOS 15+" /></a>
    <a href="https://github.com/TomorrowX6/EushullyHub/releases"><img src="https://img.shields.io/badge/Platform-Nintendo%20Switch%20Homebrew-E60012.svg" alt="Nintendo Switch Homebrew" /></a>
  </p>
  <p><a href="README.md"><strong>简体中文</strong></a> | <a href="README.en.md"><strong>English</strong></a> | <strong>日本語</strong></p>
</div>

---

**EushullyHub** は、**Android・iOS / iPadOS・Nintendo Switch（Homebrew）** でエウシュリー / アナスタシアの **AGE（SYS3 / SYS4 / SYS5）** 作品をネイティブ実行するオープンソースランチャーです。[OpenMaidEngine](https://github.com/OpenMaid/OpenMaidEngine) を基盤とし、Android / iOS は NativeAOT、Switch は [mono-nx](https://github.com/exelix11/mono-nx) インタプリタで動作するため、Wine・Winlator・x86 変換は不要です。**ゲームデータは一切含まれません**。正規に入手したゲームファイルをご用意ください。

本プロジェクトは学習および交流目的のみで公開されており、個人が独立して開発したものです。公式とは一切関係ありません。関連する商標および著作権はすべて公式に帰属します。

## 主な機能

- **AGE 3 世代ネイティブ動作**：SYS3（3.09H–3.37C）・SYS4（4.13C–4.85S）・SYS5（5.02）の計 24 作品を収録し、`SYS3INI.BIN` / `SYS4INI.BIN` / `SYS5INI.BIN` を自動判別。Android / iOS では **FFmpeg によるゲーム内ムービー再生**（4 系統ミキサー連動）にも対応します。
- **多形式ローカル導入とオンライン導入**：フォルダ、ZIP / 7z / RAR / TAR 圧縮ファイル、`.iso` / `.mdf` / `.bin` / `.img` ディスクイメージに対応（Android / iOS）。任意のオンライン導入はレジューム、同時接続数制御、バックグラウンド維持、SHA-256 検証に対応します。
- **双方向ストレージ移行・カスタムフォント・パッチ管理**：Android はアプリ専用領域と任意の共有ディレクトリの切替に加え、**手動双方向ストレージ移行**に対応。Android / iOS で `.ttf` / `.otf` / `.ttc` フォントを導入でき、CP936 / CP932 / UTF-8 文字コード切替と元ファイル自動バックアップ付きの可逆パッチ適用に対応します。
- **作品別セーブ管理とマルチプロトコル・クラウド同期**：全プラットフォームで作品ごとにセーブを分離管理し ZIP バックアップ / 復元に対応。Android / iOS は **WebDAV / SMB / SFTP / FTP(S) / NFS**、Nintendo Switch は **WebDAV** による双方向クラウドセーブ同期（起動前取得・終了時アップロード・`.conflict-*` 競合保護）に対応します。
- **4 系統独立オーディオミキサー・クリーン撮影・AI リアルタイム翻訳**：全プラットフォームのゲーム内メニューで **マスター / BGM / 効果音 / ボイス** の音量とミュートを独立調整＆永続化可能。ワンタップのクリーンなスクリーンショット（Switch は RGBA PNG 直接保存）、プレイ中の画面常時点灯、Android 版のゲーム内 AI リアルタイム翻訳も備えます。
- **タッチ・フローティングメニュー並び替え・全作品モディファイア**：ビジュアルドラッグ＆ドロップ仮想ゲームパッドエディタ（**ABXY / BAYX** 配列切替・グリッドスナップ対応）＆Bluetooth / USB コントローラー割り当て（Android / iOS）、**フローティングメニューの長押し並び替え**（Android）、Switch 版のお気に入り＆**すべて / お気に入り / インストール済み**フィルタタブ、プリセット・パーティ・アイテム倉庫・グローバル値スキャナー対応のリアルタイムモディファイアを搭載。
- **プライバシー保護・アプリ内更新・ミラー源**：Android / iOS に**プライバシー保護設定**（スクリーンショット / 録画・アプリ切替プレビューを防ぐ**セキュアスクリーン**、および **3×3 パターンロック**）を搭載。Markdown リリースノート描画付きの GitHub Releases チェックに加え、`eushully.000.moe` ミラー（Android F-Droid 源・iOS SideStore / AltStore 源・Switch 更新ミラー）への自動フォールバックに対応します。

## ダウンロード・ミラー源

[最新リリース](https://github.com/TomorrowX6/EushullyHub/releases/latest) からパッケージを入手できます（開発ビルドは [Actions → Build EushullyHub](https://github.com/TomorrowX6/EushullyHub/actions/workflows/build.yml)）。[v0.5.23](https://github.com/TomorrowX6/EushullyHub/releases/tag/v0.5.23) のパッケージとミラー源は以下の通りです：

| プラットフォーム | 動作環境 | パッケージ | リポジトリ / 更新ミラー |
| :--- | :--- | :--- | :--- |
| **Android** | Android 8.0+ · `arm64-v8a` | [EushullyHub-v0.5.23-arm64-v8a.apk](https://github.com/TomorrowX6/EushullyHub/releases/download/v0.5.23/EushullyHub-v0.5.23-arm64-v8a.apk)（直接インストール） | F-Droid / 更新ミラー：`https://eushully.000.moe/store/files/fdroid/repo` |
| **iOS / iPadOS** | iOS / iPadOS 15+ · `arm64` | [EushullyHub-v0.5.23-ios-unsigned.ipa](https://github.com/TomorrowX6/EushullyHub/releases/download/v0.5.23/EushullyHub-v0.5.23-ios-unsigned.ipa)（未署名・サイドロード用） | SideStore / AltStore：`https://eushully.000.moe/store/files/altstore/source.json` |
| **Nintendo Switch** | Homebrew Menu · フルアプリモード | [EushullyHub-v0.5.23-switch.zip](https://github.com/TomorrowX6/EushullyHub/releases/download/v0.5.23/EushullyHub-v0.5.23-switch.zip)（ZIP 全体を SD カードルートへ展開；ゲーム内ムービーはスキップ） | 更新ミラー：`https://eushully.000.moe/store/files/switch/latest.json` |

Linux SDL2 デスクトッププロトタイプはソースコードからビルドできます（リリース配布なし）。

## クイックスタート

> **オンラインダウンロード**は初期状態でオフになっています。初回ガイドまたは「設定」で規約を確認してから有効にしてください。

<details>
<summary><strong>Android ガイド</strong></summary>

1. **導入**：リリース APK を直接インストールするか、セルフホスト更新ミラーから更新を確認できます（Markdown 更新内容表示に対応）。
2. **保存先と取り込み**：「設定 → 保存先」でアプリ専用領域または任意の共有ディレクトリ（既定 `内部ストレージ → EushullyHub`）を切替でき、既存ゲーム・セーブの**手動双方向ストレージ移行**にも対応します。フォルダ・圧縮アーカイブ・ディスクイメージを取り込めます。
3. **クラウド同期・プライバシー・ツール**：**WebDAV / SMB / SFTP / FTP(S) / NFS** クラウドセーブ同期、**プライバシー保護**（セキュアスクリーン + 3×3 パターンロック）、FFmpeg ゲーム内ムービー再生、カスタムフォント（`.ttf/.otf/.ttc`）、4 系統オーディオミキサー、フローティングメニュー長押し並び替え、クリーン撮影、ゲーム内 AI リアルタイム翻訳、仮想ゲームパッド（ABXY/BAYX 切替）、リアルタイムモディファイアを利用できます。

</details>

<details>
<summary><strong>iOS / iPadOS ガイド</strong></summary>

1. **サイドロードと更新**：SideStore / AltStore に `https://eushully.000.moe/store/files/altstore/source.json` を追加するか、未署名 IPA を Sideloadly / TrollStore / LiveContainer 等で導入してください。アプリ内更新チェックでは Markdown リリースノートの表示、SideStore / AltStore 直接起動、IPA のダウンロードと共有が可能です。
2. **ゲームの取り込み**：フォルダ、ZIP / 7z / RAR / TAR、`.iso` / `.mdf` / `.bin` / `.img` ディスクイメージをバックグラウンド保護付きで取り込めます。「ファイル」アプリで `この iPhone/iPad 内 → EushullyHub → Games` にフォルダをコピーしてプル更新することも可能です。
3. **設定とゲーム内ツール**：**WebDAV / SMB / SFTP / FTP(S) / NFS クラウドセーブ**（認証情報は iOS キーチェーン保存）、**プライバシー保護**（セキュアスクリーン + 3×3 パターンロック）、**カスタムフォント管理**、**クラッシュ・エンジンログ閲覧/共有**、**ストレージ・キャッシュ削除**、**オープンソースライセンス**、**画面常時点灯**を設定可能。FFmpeg ゲーム内ムービー再生に対応し、ゲーム内メニューから 4 系統ミキサー、常時点灯切替、ドラッグ＆ドロップ仮想パッドエディタ（ABXY/BAYX ＆ グリッドスナップ）、スクリーンショット、モディファイアを利用できます。

</details>

<details>
<summary><strong>Nintendo Switch 操作ガイド</strong></summary>

- **導入と起動**：Switch 用 ZIP 全体を SD カードのルートに展開してください（NRO 単体コピー不可）。ゲームフォルダを `/switch/eushullyhub/games/` に配置し、直下に `SYS3INI.BIN` / `SYS4INI.BIN` / `SYS5INI.BIN` がある状態にします。HOME メニューから任意のゲームを **R** を押しながら起動し、フルアプリモードの Homebrew Menu から **EushullyHub** を起動してください（アルバム起動は不可）。
- **ライブラリとお気に入り**：方向キー / 左スティックで選択、**ZL / ZR** で **すべて / お気に入り / インストール済み** タブを切替、**A** で詳細、**X** で検索、**Y** で設定、**+** でオンラインカタログ、**−** でローカル導入、**B** で戻る / 終了。作品詳細で **Y** または「お気に入り」を選ぶとお気に入り登録できます。
- **ゲーム内メニュー・ミキサー・撮影**：プレイ中に **+** または **L + R** でメニューを開き、ゲーム速度、Ctrl スキップ固定、**4 系統オーディオミキサー（マスター / BGM / 効果音 / ボイス、各系統ミュート＆永続化）**、**クリーン PNG スクリーンショット**（`/switch/eushullyhub/screenshots/` に保存）、FPS 表示、コントローラー割り当て、リアルタイムモディファイア、ライブラリへ戻る操作を行えます。
- **セーブ管理と WebDAV 同期**：セーブは `/switch/eushullyhub/saves/` に作品別保存され、ZIP 書き出し / 取り込み / 復元に対応。「設定 → WebDAV クラウドセーブ」（`/switch/eushullyhub/webdav.ini`）を設定すると双方向同期・`.conflict-*` 競合保護・起動/終了時の自動同期が利用できます。
- **パッチ・診断・更新ミラー**：`/switch/eushullyhub/patches/<ゲームフォルダ>/patch.zip` でバックアップ付きの可逆パッチを適用できます。更新確認は GitHub API に到達できない場合に `https://eushully.000.moe/store/files/switch/latest.json` へ自動フォールバックします。Switch 版はソフトウェアレンダリングで動作し、現在ゲーム内ムービーはスキップされます。

</details>

<details>
<summary><strong>対応タイトル一覧（24 作品：SYS5 × 1 + SYS4 × 17 + SYS3 × 6）</strong></summary>

| タイトル | ID | エンジン |
| :--- | :--- | :--- |
| **百千の定にかわたれし剋** | `hyakusen` | SYS5 · `5.02` |
| **戦女神ZERO** | `bg0` | SYS4 · `4.15D` |
| **戦女神VERITA** | `verita` | SYS4 · `4.24N` |
| **姫狩りダンジョンマイスター** | `himegari` | SYS4 · `4.24J` |
| **神採りアルケミーマイスター** | `kamidori` | SYS4 · `4.33G` |
| **創刻のアテリアル** | `arterial` | SYS4 · `4.38D` |
| **魔導巧殻 ～闇の月女神は導国で詠う～** | `koukaku` | SYS4 · `4.43B` |
| **戦女神MEMORIA（天秤のLa DEA）** | `ladea` | SYS4 · `4.45D` |
| **神のラプソディ** | `rhapsody` | SYS4 · `4.46E` |
| **珊海王の円環** | `sankai` | SYS4 · `4.48I` |
| **天結いキャッスルマイスター** | `amayui` | SYS4 · `4.60B` |
| **戦女神VERITA 外伝** | `verita-gaiden` | SYS4 · `4.24N` |
| **封緘のグラセスタ** | `fukan` | SYS4 · `4.72` |
| **天冥のコンキスタ** | `tenmei` | SYS4 · `4.82J` |
| **天結いラビリンスマイスター** | `labyrinth` | SYS4 · `4.85S` |
| **永焔の戦姫** | `eien` | SYS4 · `4.24N` |
| **蒼海のヴァルキュリア** | `soukai2` | SYS4 · `4.24J` |
| **蒼海の皇女たち** | `soukai1` | SYS4 · `4.13C` |
| **峰深き瀬にたゆたう唄** | `tayuuta` | SYS3 · `3.32I` |
| **魔法が世界を救います！** | `mahou` | SYS3 · `3.32A` |
| **冥色の隷姫** | `meishoku` | SYS3 · `3.30D` |
| **空帝戦騎 ～黄昏に沈む楔～** | `kuutei` | SYS3 · `3.21F` |
| **幻燐の姫将軍2 ～導かれし魂の系譜～** | `genrin2` | SYS3 · `3.09H` |
| **戦女神2 ～失われし記憶への鎮魂歌～** | `bg2` | SYS3 · `3.37C` |

</details>

<details>
<summary><strong>ソースからのビルド（Android / iOS / Nintendo Switch / Linux）</strong></summary>

### Android APK

JDK 17、Android SDK（API 34）、Android NDK、.NET 10 SDK、Python 3、CMake、Ninja が必要です：

```bash
export ANDROID_SDK_ROOT=/path/to/android-sdk
export ANDROID_NDK_HOME="$ANDROID_SDK_ROOT/ndk/27.3.13750724"
./build-shared-libs.sh
(cd project && ./gradlew assembleDebug assembleRelease)
# 出力：project/app/build/outputs/apk/{debug,release}/
```

署名鍵を設定しないローカル Release ビルドはデバッグ署名となるため、公式 APK への上書き更新はできません。

### iOS IPA / シミュレータ

Apple Silicon Mac、Xcode 26、iOS SDK、Python 3.11+、.NET 10 SDK が必要です。詳細は [ios/README.md](ios/README.md) を参照してください：

```bash
brew install cmake ninja xcodegen
(cd ios && dotnet workload install mobile-librarybuilder --skip-manifest-update)
bash ios/build-app.sh ipa  # ios/build/EushullyHub.ipa（未署名）
bash ios/build-app.sh sim  # arm64 シミュレータ用アプリ
```

### Nintendo Switch NRO

Linux x64 で Docker、.NET SDK 10.0.404、ImageMagick、`fonts-noto-cjk`、curl、zip / unzip を用意して実行します：

```bash
bash native/switch/build.sh
```

`build/switch/EushullyHub-Switch.zip` が生成されます。Homebrew Menu 上のバージョン表記は `EUSHULLY_SWITCH_VERSION`（既定 `0.5.23`）で変更可能です。

### Linux SDL2 デスクトッププロトタイプ（x64 / ARM64）

.NET 10 SDK、Python 3.11+、Clang、zlib 開発パッケージ、CMake、Ninja、pkg-config、SDL2、FreeType2、libvorbis 開発パッケージ、`fonts-noto-cjk` 等が必要です（`.XWM` デコードには任意で `libavcodec-dev`・`libavutil-dev`）。ARM64 では `linux-x64` を `linux-arm64` に置き換えてください：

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

## 謝辞・ライセンス

- [OpenMaid/OpenMaidEngine](https://github.com/OpenMaid/OpenMaidEngine) — AGE コアエンジンと解析ドキュメント
- [TomorrowX6/AliceHub](https://github.com/TomorrowX6/AliceHub) — ランチャー UI 設計、カラーパレット体系、`archive_jni`
- SDL2、FreeType2、libogg/libvorbis、FFmpeg、libarchive/xz、libcurl、libpng

[GNU GPL v2](LICENSE) ライセンスで公開されています（サードパーティのライセンス表記は [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md) を参照）。
