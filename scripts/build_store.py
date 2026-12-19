#!/usr/bin/env python3
"""
Build self-hosted multi-platform update mirrors & repositories for EushullyHub
from GitHub Release artifacts:
  - Android F-Droid / update mirror under fdroid/repo/
  - iOS SideStore / AltStore source under altstore/ (when --ipa is provided)
  - Nintendo Switch latest metadata & bundle under switch/ (when --switch-zip is provided)

All outputs are staged into --out (never committed to git) so they can be uploaded
under store/{fdroid/repo/, altstore/, switch/} of the existing Hugging Face dataset
(Miku2233/eu-assets, served via https://eushully.000.moe/store/files/...) without
touching any game CDN directories or Cloudflare Workers.
"""

from __future__ import annotations

import argparse
import atexit
import base64
import datetime
import email.utils
import hashlib
import http.client
import json
import math
import os
import plistlib
import re
import shutil
import subprocess
import tempfile
import time
import urllib.error
import urllib.parse
import urllib.request
import zipfile
from pathlib import Path
from typing import Any, Callable


REPO_ROOT = Path(__file__).resolve().parent.parent
DEFAULT_BASE_URL = "https://eushully.000.moe/store/files"
DEFAULT_GITHUB_REPO = "TomorrowX6/EushullyHub"
DEFAULT_WEBSITE = "https://github.com/TomorrowX6/EushullyHub"
DEFAULT_PACKAGE_ID = "io.github.eushullyhub"
DEFAULT_IOS_BUNDLE_ID = "io.github.eushullyhub"
DEFAULT_ICON_PATH = REPO_ROOT / "project/app/src/main/res/mipmap-xxxhdpi/ic_launcher.png"
TRANSIENT_HTTP_STATUSES = frozenset({408, 429, 500, 502, 503, 504})


def _parse_retry_after(
    header_value: str | None,
    *,
    now: float | None = None,
    max_delay: float = 60.0,
) -> float | None:
    if not header_value:
        return None
    raw = header_value.strip()
    if not raw:
        return None
    try:
        seconds = float(raw)
    except ValueError:
        seconds = None
    if seconds is not None:
        if not math.isfinite(seconds):
            return None
        return max(0.0, min(seconds, max_delay))
    try:
        dt = email.utils.parsedate_to_datetime(raw)
    except (TypeError, ValueError, IndexError, OverflowError):
        return None
    if dt is None:
        return None
    if dt.tzinfo is None:
        dt = dt.replace(tzinfo=datetime.timezone.utc)
    now_ts = time.time() if now is None else now
    delay = dt.timestamp() - now_ts
    if not math.isfinite(delay):
        return None
    return max(0.0, min(delay, max_delay))


def fetch_url_with_retry(
    url: str,
    *,
    timeout: float = 30.0,
    retries: int = 4,
    base_delay: float = 1.5,
    max_delay: float = 30.0,
    headers: dict[str, str] | None = None,
    opener: Callable[..., Any] | None = None,
    sleep_fn: Callable[[float], None] = time.sleep,
    now_fn: Callable[[], float] = time.time,
) -> bytes:
    """Fetch a URL with bounded exponential backoff on transient HTTP/network failures."""
    if retries < 1:
        raise ValueError("retries must be >= 1")
    req_headers = {"User-Agent": "EushullyHub-CI/1.0"}
    if headers:
        req_headers.update(headers)
    open_fn = opener if opener is not None else urllib.request.urlopen

    last_exc: Exception | None = None
    for attempt in range(1, retries + 1):
        req = urllib.request.Request(url, headers=req_headers)
        try:
            with open_fn(req, timeout=timeout) as resp:
                return resp.read()
        except urllib.error.HTTPError as exc:
            last_exc = exc
            retry_after = exc.headers.get("Retry-After") if exc.headers else None
            is_transient = exc.code in TRANSIENT_HTTP_STATUSES
            try:
                exc.close()
            except Exception:
                pass
            if not is_transient or attempt >= retries:
                raise
            delay = _parse_retry_after(retry_after, now=now_fn(), max_delay=max_delay)
            if delay is None:
                delay = min(max_delay, base_delay * (2 ** (attempt - 1)))
            sleep_fn(delay)
        except (urllib.error.URLError, TimeoutError, OSError, http.client.HTTPException) as exc:
            last_exc = exc
            if attempt >= retries:
                raise
            delay = min(max_delay, base_delay * (2 ** (attempt - 1)))
            sleep_fn(delay)

    assert last_exc is not None
    raise last_exc


def sha256_file(path: Path) -> str:
    h = hashlib.sha256()
    with path.open("rb") as f:
        for chunk in iter(lambda: f.read(1024 * 1024), b""):
            h.update(chunk)
    return h.hexdigest()


def sha256_bytes(data: bytes) -> str:
    return hashlib.sha256(data).hexdigest()


def find_build_tool(name: str) -> str | None:
    found = shutil.which(name)
    if found:
        return found
    for root in (
        os.environ.get("ANDROID_HOME"),
        os.environ.get("ANDROID_SDK_ROOT"),
        "/root/.cache/android-sdk",
        "/usr/local/lib/android/sdk",
    ):
        if not root:
            continue
        p = Path(root) / "build-tools"
        if p.is_dir():
            candidates = sorted(p.glob(f"*/{name}"), reverse=True)
            if candidates:
                return str(candidates[0])
    return None


def normalize_tag(raw: str) -> str:
    s = raw.strip().lower()
    s = re.sub(r"^main-", "", s)
    s = re.sub(r"^v(?=\d)", "", s)
    return s


def version_from_tag(tag: str) -> str:
    clean = tag.strip()
    if clean.startswith(("v", "V")) and len(clean) > 1 and clean[1].isdigit():
        return clean[1:]
    return clean


def check_version_code_monotonic(
    apk_info: dict[str, Any],
    tag: str,
    live_index_url: str,
    *,
    fetcher: Callable[..., bytes] = fetch_url_with_retry,
) -> None:
    """Refuse to publish a lower versionCode than the live mirror for a different release tag."""
    try:
        raw = fetcher(live_index_url, timeout=30.0)
        live = json.loads(raw.decode("utf-8"))
        pkgs = live["packages"][apk_info["packageName"]]
    except Exception as exc:
        print(f"::warning::cannot compare versionCode with live mirror ({exc}); skipping monotonic check")
        return

    live_code = max((int(p.get("versionCode", 0)) for p in pkgs), default=0)
    live_tags = set()
    for p in pkgs:
        if int(p.get("versionCode", 0)) == live_code:
            if p.get("releaseTag"):
                live_tags.add(normalize_tag(str(p["releaseTag"])))
            if p.get("versionName"):
                live_tags.add(normalize_tag(str(p["versionName"])))

    new_code = int(apk_info["versionCode"])
    same_release = (
        normalize_tag(tag) in live_tags
        or normalize_tag(str(apk_info["versionName"])) in live_tags
    )
    if same_release:
        if new_code != live_code:
            print(f"::warning::re-publishing {tag} with versionCode {new_code} (live: {live_code})")
        return
    if new_code <= live_code:
        raise SystemExit(
            f"APK versionCode {new_code} for {tag} is not higher than live mirror ({live_code}); "
            "refusing to publish a non-monotonic versionCode."
        )
    print(f"versionCode {new_code} > live {live_code}: ok")


def inspect_apk(apk_path: Path, aapt2_bin: str | None = None, apksigner_bin: str | None = None) -> dict[str, Any]:
    aapt2 = aapt2_bin or find_build_tool("aapt2")
    if not aapt2:
        raise RuntimeError("aapt2 not found in PATH or ANDROID_HOME")
    badging = subprocess.check_output([aapt2, "dump", "badging", str(apk_path)], text=True)

    pkg_m = re.search(
        r"package:\s+name='([^']+)'\s+versionCode='(\d+)'\s+versionName='([^']+)'",
        badging,
    )
    if not pkg_m:
        raise RuntimeError(f"Could not parse package header from aapt2 output for {apk_path}")

    min_sdk_m = re.search(r"sdkVersion:'(\d+)'", badging)
    target_sdk_m = re.search(r"targetSdkVersion:'(\d+)'", badging)
    native_m = re.search(r"native-code:\s*(.+)", badging)

    permissions: list[dict[str, Any]] = []
    for line in badging.splitlines():
        if line.startswith("uses-permission:"):
            nm = re.search(r"name='([^']+)'", line)
            ms = re.search(r"maxSdkVersion='(\d+)'", line)
            if nm:
                entry: dict[str, Any] = {"name": nm.group(1)}
                if ms:
                    entry["maxSdkVersion"] = int(ms.group(1))
                permissions.append(entry)

    features: list[dict[str, str]] = []
    for line in badging.splitlines():
        if line.startswith("  uses-feature:"):
            fm = re.search(r"name='([^']+)'", line)
            if fm:
                features.append({"name": fm.group(1)})

    nativecode = re.findall(r"'([^']+)'", native_m.group(1)) if native_m else ["arm64-v8a"]

    apksigner = apksigner_bin or find_build_tool("apksigner")
    if not apksigner:
        raise RuntimeError("apksigner not found in PATH or ANDROID_HOME")
    cert_out = subprocess.check_output(
        [apksigner, "verify", "--print-certs", "--print-certs-pem", str(apk_path)],
        text=True,
    )
    sha256_m = re.search(r"Signer #1 certificate SHA-256 digest:\s*([0-9a-fA-F]{64})", cert_out)
    ders: list[bytes] = [
        base64.b64decode(re.sub(r"\s+", "", m.group(1)))
        for m in re.finditer(
            r"-----BEGIN CERTIFICATE-----(.*?)-----END CERTIFICATE-----",
            cert_out,
            re.S,
        )
    ]
    if not ders:
        raise RuntimeError(f"Could not extract PEM certificate from apksigner output for {apk_path}")

    if sha256_m:
        signer_sha256 = sha256_m.group(1).lower()
        signer_der = next((d for d in ders if hashlib.sha256(d).hexdigest().lower() == signer_sha256), None)
        if signer_der is None:
            raise RuntimeError(f"Could not match DER certificate to digest {signer_sha256}")
    else:
        signer_der = ders[0]
        signer_sha256 = hashlib.sha256(signer_der).hexdigest().lower()

    sig_v1 = hashlib.md5(signer_der.hex().encode("ascii")).hexdigest()

    return {
        "packageName": pkg_m.group(1),
        "versionCode": int(pkg_m.group(2)),
        "versionName": pkg_m.group(3),
        "minSdkVersion": int(min_sdk_m.group(1)) if min_sdk_m else 26,
        "targetSdkVersion": int(target_sdk_m.group(1)) if target_sdk_m else 34,
        "nativecode": nativecode,
        "permissions": permissions,
        "features": features,
        "signerSha256": signer_sha256,
        "sigV1": sig_v1,
        "size": apk_path.stat().st_size,
        "sha256": sha256_file(apk_path),
    }


def inspect_ipa(ipa_path: Path, default_version: str = "0.5.0") -> dict[str, Any]:
    with zipfile.ZipFile(ipa_path) as zf:
        plist_entry = next(
            (n for n in zf.namelist() if re.match(r"^Payload/[^/]+\.app/Info\.plist$", n)),
            None,
        )
        if not plist_entry:
            raise RuntimeError(f"Could not locate Payload/*.app/Info.plist inside {ipa_path}")
        pl = plistlib.loads(zf.read(plist_entry))
    return {
        "bundleIdentifier": str(pl.get("CFBundleIdentifier") or DEFAULT_IOS_BUNDLE_ID),
        "displayName": str(pl.get("CFBundleDisplayName") or pl.get("CFBundleName") or "EushullyHub"),
        "version": str(pl.get("CFBundleShortVersionString") or default_version),
        "buildVersion": str(pl.get("CFBundleVersion") or "1"),
        "minOSVersion": str(pl.get("MinimumOSVersion") or "15.0"),
        "gitCommit": str(pl.get("EushullyHubGitCommit") or ""),
        "size": ipa_path.stat().st_size,
        "sha256": sha256_file(ipa_path),
    }


def export_keystore_fingerprint(keystore: Path, alias: str, storepass: str) -> str:
    env = {**os.environ, "EUSHULLYHUB_FDROID_STOREPASS": storepass}
    der = subprocess.check_output(
        [
            "keytool", "-exportcert",
            "-keystore", str(keystore),
            "-storetype", "PKCS12",
            "-alias", alias,
            "-storepass:env", "EUSHULLYHUB_FDROID_STOREPASS",
        ],
        env=env,
    )
    return hashlib.sha256(der).hexdigest().upper()


def make_signed_jar(
    json_filename: str,
    json_bytes: bytes,
    out_jar: Path,
    keystore: Path,
    alias: str,
    storepass: str,
    keypass: str,
) -> None:
    if out_jar.exists():
        out_jar.unlink()
    with zipfile.ZipFile(out_jar, "w", compression=zipfile.ZIP_DEFLATED) as zf:
        zi = zipfile.ZipInfo(json_filename, date_time=(2026, 1, 1, 0, 0, 0))
        zi.compress_type = zipfile.ZIP_DEFLATED
        zf.writestr(zi, json_bytes)
    env = {
        **os.environ,
        "EUSHULLYHUB_FDROID_STOREPASS": storepass,
        "EUSHULLYHUB_FDROID_KEYPASS": keypass,
    }
    subprocess.run(
        [
            "jarsigner",
            "-keystore", str(keystore),
            "-storetype", "PKCS12",
            "-storepass:env", "EUSHULLYHUB_FDROID_STOREPASS",
            "-keypass:env", "EUSHULLYHUB_FDROID_KEYPASS",
            "-digestalg", "SHA-256",
            "-sigalg", "SHA256withRSA",
            str(out_jar),
            alias,
        ],
        check=True,
        stdout=subprocess.DEVNULL,
        env=env,
    )


_VERIFY_FDROID_JAR_JAVA = r'''
import java.io.*;
import java.security.*;
import java.security.cert.*;
import java.util.jar.*;

public class VerifyFdroidJar {
    public static void main(String[] args) throws Exception {
        File f = new File(args[0]);
        String entryName = args[1];
        String expectedFp = args[2].toLowerCase();
        try (JarFile jf = new JarFile(f, true)) {
            JarEntry je = jf.getJarEntry(entryName);
            if (je == null) throw new RuntimeException("Missing entry: " + entryName);
            Attributes attrs = je.getAttributes();
            if (attrs == null) throw new RuntimeException("Missing attributes for " + entryName);
            for (Object k : attrs.keySet()) {
                String ks = k.toString();
                if ("MD5-Digest".equals(ks) || "SHA1-Digest".equals(ks))
                    throw new RuntimeException("Forbidden digest: " + ks);
            }
            byte[] buf = new byte[8192];
            try (InputStream is = jf.getInputStream(je)) {
                while (is.read(buf) != -1) {}
            }
            CodeSigner[] signers = je.getCodeSigners();
            if (signers == null || signers.length != 1)
                throw new RuntimeException("Expected 1 codeSigner, got " + (signers == null ? 0 : signers.length));
            java.util.List<? extends java.security.cert.Certificate> certs = signers[0].getSignerCertPath().getCertificates();
            if (certs.size() != 1)
                throw new RuntimeException("Expected 1 cert, got " + certs.size());
            X509Certificate cert = (X509Certificate) certs.get(0);
            byte[] enc = cert.getEncoded();
            if (enc.length < 256) throw new RuntimeException("Certificate too short: " + enc.length);
            MessageDigest md = MessageDigest.getInstance("SHA-256");
            byte[] dig = md.digest(enc);
            StringBuilder sb = new StringBuilder();
            for (byte b : dig) sb.append(String.format("%02x", b));
            String fp = sb.toString();
            if (!expectedFp.equals(fp))
                throw new RuntimeException("Fingerprint mismatch: " + fp + " != " + expectedFp);
            System.out.println("VERIFIED " + f.getName() + " (" + entryName + ") fp=" + fp.toUpperCase());
        }
    }
}
'''

_VERIFIER_CLASS_DIR: Path | None = None


def _cleanup_verifier_class_dir() -> None:
    global _VERIFIER_CLASS_DIR
    if _VERIFIER_CLASS_DIR is not None:
        shutil.rmtree(_VERIFIER_CLASS_DIR, ignore_errors=True)
        _VERIFIER_CLASS_DIR = None


atexit.register(_cleanup_verifier_class_dir)


def _get_verifier_class_dir() -> Path:
    global _VERIFIER_CLASS_DIR
    if _VERIFIER_CLASS_DIR is not None and (_VERIFIER_CLASS_DIR / "VerifyFdroidJar.class").is_file():
        return _VERIFIER_CLASS_DIR
    td = Path(tempfile.mkdtemp(prefix="eushullyhub-verify-fdroid-"))
    try:
        src = td / "VerifyFdroidJar.java"
        src.write_text(_VERIFY_FDROID_JAR_JAVA, encoding="utf-8")
        subprocess.run(["javac", str(src)], check=True)
    except BaseException:
        shutil.rmtree(td, ignore_errors=True)
        raise
    _VERIFIER_CLASS_DIR = td
    return td


def verify_fdroid_jar(jar_path: Path, expected_json_name: str, expected_fp_upper: str) -> None:
    """Strictly verify signed JAR against F-Droid's JarIndexVerifier + EntryVerifier rules."""
    subprocess.run(["jarsigner", "-verify", str(jar_path)], check=True, stdout=subprocess.DEVNULL)
    with zipfile.ZipFile(jar_path) as zf:
        names = set(zf.namelist())
        if expected_json_name not in names:
            raise RuntimeError(f"{jar_path} missing {expected_json_name}")
        manifest = zf.read("META-INF/MANIFEST.MF").decode("utf-8", errors="replace")
        if "SHA1-Digest" in manifest or "MD5-Digest" in manifest:
            raise RuntimeError(f"{jar_path} MANIFEST.MF contains forbidden digest algorithm")
        if "SHA-256-Digest" not in manifest:
            raise RuntimeError(f"{jar_path} MANIFEST.MF missing SHA-256-Digest")

    class_dir = _get_verifier_class_dir()
    subprocess.run(
        ["java", "-cp", str(class_dir), "VerifyFdroidJar", str(jar_path), expected_json_name, expected_fp_upper],
        check=True,
    )


def ensure_square_icon(src_icon: Path, dst_icon: Path, size: int = 512) -> None:
    dst_icon.parent.mkdir(parents=True, exist_ok=True)
    try:
        from PIL import Image

        with Image.open(src_icon).convert("RGBA") as im:
            im = im.resize((size, size), Image.Resampling.LANCZOS)
            im.save(dst_icon, format="PNG", optimize=True)
    except ImportError:
        shutil.copy2(src_icon, dst_icon)


def parse_published_dt(raw: str | None) -> datetime.datetime:
    if not raw or not raw.strip():
        return datetime.datetime.now(datetime.timezone.utc)
    s = raw.strip()
    if s.endswith("Z"):
        s = s[:-1] + "+00:00"
    dt = datetime.datetime.fromisoformat(s)
    if dt.tzinfo is None:
        dt = dt.replace(tzinfo=datetime.timezone.utc)
    return dt.astimezone(datetime.timezone.utc)


def parse_published_ms(raw: str | None) -> int:
    return int(parse_published_dt(raw).timestamp() * 1000)


def build_fdroid_repo(
    out_root: Path,
    base_url: str,
    github_repo: str,
    website_url: str,
    tag: str,
    published_ms: int,
    release_notes: str,
    apk_src: Path,
    icon_src: Path,
    apk_info: dict[str, Any],
    keystore: Path | None,
    alias: str,
    storepass: str,
    keypass: str,
) -> dict[str, Any]:
    repo_dir = out_root / "fdroid" / "repo"
    repo_dir.mkdir(parents=True, exist_ok=True)
    repo_address = f"{base_url.rstrip('/')}/fdroid/repo"

    pkg_id = apk_info["packageName"]
    apk_filename = apk_src.name
    shutil.copy2(apk_src, repo_dir / apk_filename)

    repo_icon_rel = "/icons/repo-icon.png"
    app_icon_rel = f"/icons/{pkg_id}.png"
    ensure_square_icon(icon_src, repo_dir / "icons" / "repo-icon.png", 512)
    ensure_square_icon(icon_src, repo_dir / "icons" / f"{pkg_id}.png", 512)
    for dpi, px in ((640, 256), (480, 192), (320, 128), (240, 96), (160, 64), (120, 48)):
        ensure_square_icon(icon_src, repo_dir / f"icons-{dpi}" / "repo-icon.png", px)
        ensure_square_icon(icon_src, repo_dir / f"icons-{dpi}" / f"{pkg_id}.png", px)
    repo_icon_sha = sha256_file(repo_dir / "icons" / "repo-icon.png")
    repo_icon_size = (repo_dir / "icons" / "repo-icon.png").stat().st_size
    app_icon_sha = sha256_file(repo_dir / "icons" / f"{pkg_id}.png")
    app_icon_size = (repo_dir / "icons" / f"{pkg_id}.png").stat().st_size

    now_ms = max(int(time.time() * 1000), published_ms)
    summary_zh = "Eushully & Anastasia AGE（SYS3 / SYS4 / SYS5）多平台原生启动器"
    summary_en = "Native multi-platform launcher for Eushully & Anastasia AGE (SYS3–SYS5) games"
    summary_ja = "Eushully & Anastasia AGE（SYS3 / SYS4 / SYS5）ネイティブランチャー"
    desc_zh = (
        "EushullyHub 是基于 OpenMaidEngine 的开源启动器与管理工具，在 Android 上原生运行 Eushully / Anastasia "
        "AGE（SYS3 / SYS4 / SYS5）游戏，支持本地导入、WebDAV 云存档、AI 实时机翻、MOD/补丁与手柄配置。"
        "安装包不含游戏本体，请自行准备有权使用的游戏资源。"
    )
    desc_en = (
        "EushullyHub is an open-source native launcher for Eushully and Anastasia AGE (SYS3/SYS4/SYS5) games "
        "on Android, powered by OpenMaidEngine with local/ISO import, WebDAV save sync, real-time AI translation, "
        "MOD/patch management, and customizable controllers. No game data is included."
    )
    desc_ja = (
        "EushullyHub は Android で Eushully / Anastasia AGE（SYS3 / SYS4 / SYS5）作品をネイティブ実行する"
        "オープンソースランチャーです。ゲーム導入、WebDAV セーブ同期、リアルタイム AI 翻訳、コントローラー設定に対応します。"
        "ゲーム本体は含まれません。"
    )
    whats_new_text = release_notes.strip() or f"Release {tag} ({apk_info['versionName']})"

    index_v2 = {
        "repo": {
            "name": {
                "en-US": "EushullyHub F-Droid Repo",
                "zh-CN": "EushullyHub 官方更新镜像源",
                "ja-JP": "EushullyHub 公式更新リポジトリ",
            },
            "description": {
                "en-US": "Official self-hosted Android update mirror & F-Droid repository for EushullyHub.",
                "zh-CN": "EushullyHub 官方自建更新镜像与 F-Droid 仓库，提供 Android 原生 APK 更新。",
                "ja-JP": "EushullyHub 公式セルフホスト更新ミラー・F-Droid リポジトリ。",
            },
            "icon": {
                "en-US": {
                    "name": repo_icon_rel,
                    "sha256": repo_icon_sha,
                    "size": repo_icon_size,
                }
            },
            "address": repo_address,
            "webBaseUrl": website_url,
            "timestamp": now_ms,
            "categories": {
                "Games": {
                    "name": {
                        "en-US": "Games",
                        "zh-CN": "游戏",
                        "ja-JP": "ゲーム",
                    }
                }
            },
        },
        "packages": {
            pkg_id: {
                "metadata": {
                    "added": published_ms,
                    "lastUpdated": published_ms,
                    "categories": ["Games"],
                    "license": "GPL-2.0-only",
                    "authorName": "TomorrowX6",
                    "authorWebSite": f"https://github.com/{github_repo.split('/')[0]}",
                    "webSite": website_url,
                    "sourceCode": f"https://github.com/{github_repo}",
                    "issueTracker": f"https://github.com/{github_repo}/issues",
                    "changelog": f"https://github.com/{github_repo}/releases",
                    "preferredSigner": apk_info["signerSha256"],
                    "name": {
                        "en-US": "EushullyHub",
                        "zh-CN": "EushullyHub",
                        "ja-JP": "EushullyHub",
                    },
                    "summary": {
                        "en-US": summary_en,
                        "zh-CN": summary_zh,
                        "ja-JP": summary_ja,
                    },
                    "description": {
                        "en-US": desc_en,
                        "zh-CN": desc_zh,
                        "ja-JP": desc_ja,
                    },
                    "icon": {
                        "en-US": {"name": app_icon_rel, "sha256": app_icon_sha, "size": app_icon_size},
                        "zh-CN": {"name": app_icon_rel, "sha256": app_icon_sha, "size": app_icon_size},
                        "ja-JP": {"name": app_icon_rel, "sha256": app_icon_sha, "size": app_icon_size},
                    },
                },
                "versions": {
                    apk_info["sha256"]: {
                        "added": published_ms,
                        "file": {
                            "name": f"/{apk_filename}",
                            "sha256": apk_info["sha256"],
                            "size": apk_info["size"],
                        },
                        "manifest": {
                            "versionName": apk_info["versionName"],
                            "versionCode": apk_info["versionCode"],
                            "usesSdk": {
                                "minSdkVersion": apk_info["minSdkVersion"],
                                "targetSdkVersion": apk_info["targetSdkVersion"],
                            },
                            "signer": {"sha256": [apk_info["signerSha256"]]},
                            "usesPermission": apk_info["permissions"],
                            "nativecode": apk_info["nativecode"],
                            "features": apk_info["features"],
                        },
                        "whatsNew": {
                            "en-US": whats_new_text,
                            "zh-CN": whats_new_text,
                            "ja-JP": whats_new_text,
                        },
                    }
                },
            }
        },
    }

    index_v2_bytes = json.dumps(index_v2, ensure_ascii=False, separators=(",", ":")).encode("utf-8")
    (repo_dir / "index-v2.json").write_bytes(index_v2_bytes)

    entry_obj = {
        "timestamp": now_ms,
        "version": 20002,
        "maxAge": 14,
        "index": {
            "name": "/index-v2.json",
            "sha256": sha256_bytes(index_v2_bytes),
            "size": len(index_v2_bytes),
            "numPackages": 1,
        },
        "diffs": {},
    }
    entry_bytes = json.dumps(entry_obj, ensure_ascii=False, separators=(",", ":")).encode("utf-8")
    (repo_dir / "entry.json").write_bytes(entry_bytes)

    v1_perms = [[p["name"], p.get("maxSdkVersion")] for p in apk_info["permissions"]]
    index_v1 = {
        "repo": {
            "timestamp": now_ms,
            "version": 20001,
            "maxage": 14,
            "name": "EushullyHub F-Droid Repo",
            "icon": "repo-icon.png",
            "address": repo_address,
            "description": "Official self-hosted Android update mirror & F-Droid repository for EushullyHub.",
        },
        "requests": {"install": [], "uninstall": []},
        "apps": [
            {
                "categories": ["Games"],
                "suggestedVersionName": apk_info["versionName"],
                "suggestedVersionCode": str(apk_info["versionCode"]),
                "description": desc_en,
                "summary": summary_en,
                "issueTracker": f"https://github.com/{github_repo}/issues",
                "license": "GPL-2.0-only",
                "name": "EushullyHub",
                "sourceCode": f"https://github.com/{github_repo}",
                "webSite": website_url,
                "changelog": f"https://github.com/{github_repo}/releases",
                "authorName": "TomorrowX6",
                "added": published_ms,
                "lastUpdated": published_ms,
                "packageName": pkg_id,
                "icon": f"{pkg_id}.png",
                "localized": {
                    "en-US": {"name": "EushullyHub", "summary": summary_en, "description": desc_en, "whatsNew": whats_new_text},
                    "zh-CN": {"name": "EushullyHub", "summary": summary_zh, "description": desc_zh, "whatsNew": whats_new_text},
                    "ja-JP": {"name": "EushullyHub", "summary": summary_ja, "description": desc_ja, "whatsNew": whats_new_text},
                },
            }
        ],
        "packages": {
            pkg_id: [
                {
                    "added": published_ms,
                    "apkName": apk_filename,
                    "releaseTag": tag,
                    "hash": apk_info["sha256"],
                    "hashType": "sha256",
                    "minSdkVersion": apk_info["minSdkVersion"],
                    "targetSdkVersion": apk_info["targetSdkVersion"],
                    "nativecode": apk_info["nativecode"],
                    "packageName": pkg_id,
                    "sig": apk_info["sigV1"],
                    "signer": apk_info["signerSha256"],
                    "size": apk_info["size"],
                    "uses-permission": v1_perms,
                    "features": [f["name"] for f in apk_info["features"]],
                    "versionCode": apk_info["versionCode"],
                    "versionName": apk_info["versionName"],
                }
            ]
        },
    }
    index_v1_bytes = json.dumps(index_v1, ensure_ascii=False, separators=(",", ":")).encode("utf-8")
    (repo_dir / "index-v1.json").write_bytes(index_v1_bytes)

    fingerprint = None
    if keystore is not None:
        fingerprint = export_keystore_fingerprint(keystore, alias, storepass)
        make_signed_jar("entry.json", entry_bytes, repo_dir / "entry.jar", keystore, alias, storepass, keypass)
        make_signed_jar("index-v1.json", index_v1_bytes, repo_dir / "index-v1.jar", keystore, alias, storepass, keypass)
        verify_fdroid_jar(repo_dir / "entry.jar", "entry.json", fingerprint)
        verify_fdroid_jar(repo_dir / "index-v1.jar", "index-v1.json", fingerprint)
    else:
        print("Notice: --fdroid-keystore not provided; staged JSON + APK mirror without signed entry.jar / index-v1.jar.")

    result: dict[str, Any] = {
        "repoUrl": repo_address,
        "indexV1Url": f"{repo_address}/index-v1.json",
        "signedJar": fingerprint is not None,
        "apk": apk_info,
    }
    if fingerprint:
        result["fingerprint"] = fingerprint
        result["deepLink"] = f"fdroidrepos://{repo_address.removeprefix('https://')}?fingerprint={fingerprint}"
    return result


def build_altstore_repo(
    out_root: Path,
    base_url: str,
    github_repo: str,
    website_url: str,
    tag: str,
    published_iso: str,
    release_notes: str,
    ipa_src: Path,
    icon_src: Path,
) -> dict[str, Any]:
    alt_dir = out_root / "altstore"
    alt_dir.mkdir(parents=True, exist_ok=True)
    ipa_info = inspect_ipa(ipa_src, default_version=version_from_tag(tag))

    ipa_filename = ipa_src.name
    shutil.copy2(ipa_src, alt_dir / ipa_filename)
    ensure_square_icon(icon_src, alt_dir / "icon.png", 512)

    base = base_url.rstrip("/")
    source_url = f"{base}/altstore/source.json"
    icon_url = f"{base}/altstore/icon.png"
    ipa_url = f"{base}/altstore/{urllib.parse.quote(ipa_filename, safe='')}"
    ver_desc = release_notes.strip() or f"EushullyHub {tag} (Build {ipa_info['buildVersion']})"

    source = {
        "name": "EushullyHub",
        "identifier": f"{ipa_info['bundleIdentifier']}.source",
        "subtitle": "Eushully & Anastasia AGE（SYS3–SYS5）原生启动器",
        "description": "EushullyHub 官方自建 SideStore / AltStore 源，提供 iOS / iPadOS 原生版更新（不含游戏本体）。",
        "iconURL": icon_url,
        "website": website_url,
        "tintColor": "#3F5BE8",
        "sourceURL": source_url,
        "featuredApps": [ipa_info["bundleIdentifier"]],
        "apps": [
            {
                "name": "EushullyHub",
                "bundleIdentifier": ipa_info["bundleIdentifier"],
                "developerName": "TomorrowX6",
                "subtitle": "Eushully & Anastasia AGE（SYS3–SYS5）原生启动器",
                "localizedDescription": (
                    "EushullyHub 是基于 OpenMaidEngine 的开源启动器与管理工具，在 iOS / iPadOS 上原生运行 "
                    "Eushully / Anastasia AGE（SYS3 / SYS4 / SYS5）游戏，支持本地导入、WebDAV 云存档、"
                    "AI 实时机翻、MOD/补丁与自定义虚拟/实体手柄。\n\n"
                    "纯开源启动器（GNU GPL-2.0），不含任何游戏本体。"
                ),
                "iconURL": icon_url,
                "tintColor": "#3F5BE8",
                "category": "games",
                "beta": False,
                "version": ipa_info["version"],
                "versionDate": published_iso,
                "versionDescription": ver_desc,
                "downloadURL": ipa_url,
                "size": ipa_info["size"],
                "appPermissions": {
                    "entitlements": [],
                    "privacy": {},
                },
                "versions": [
                    {
                        "version": ipa_info["version"],
                        "buildVersion": ipa_info["buildVersion"],
                        "date": published_iso,
                        "localizedDescription": ver_desc,
                        "downloadURL": ipa_url,
                        "size": ipa_info["size"],
                        "minOSVersion": ipa_info["minOSVersion"],
                        "sha256": ipa_info["sha256"],
                    }
                ],
            }
        ],
        "news": [],
    }

    payload = json.dumps(source, ensure_ascii=False, indent=2) + "\n"
    (alt_dir / "source.json").write_text(payload, encoding="utf-8")

    return {
        "sourceUrl": source_url,
        "sidestoreLink": f"sidestore://source?url={urllib.parse.quote(source_url, safe='')}",
        "altstoreLink": f"altstore://source?url={urllib.parse.quote(source_url, safe='')}",
        "ipa": ipa_info,
    }


def build_switch_repo(
    out_root: Path,
    base_url: str,
    github_repo: str,
    tag: str,
    published_iso: str,
    release_notes: str,
    switch_zip_src: Path,
) -> dict[str, Any]:
    sw_dir = out_root / "switch"
    sw_dir.mkdir(parents=True, exist_ok=True)
    zip_filename = switch_zip_src.name
    dst_zip = sw_dir / zip_filename
    shutil.copy2(switch_zip_src, dst_zip)

    size = dst_zip.stat().st_size
    digest = sha256_file(dst_zip)
    encoded_name = urllib.parse.quote(zip_filename, safe="")
    download_url = f"{base_url.rstrip('/')}/switch/{encoded_name}"
    github_url = (
        f"https://github.com/{github_repo}/releases/download/"
        f"{urllib.parse.quote(tag, safe='')}/{encoded_name}"
    )
    version = version_from_tag(tag)
    notes = release_notes.strip() or f"EushullyHub {tag}"

    latest = {
        "tag": tag,
        "version": version,
        "published": published_iso,
        "filename": zip_filename,
        "download_url": download_url,
        "github_url": github_url,
        "sha256": digest,
        "size": size,
        "notes": notes,
    }
    (sw_dir / "latest.json").write_text(
        json.dumps(latest, ensure_ascii=False, indent=2) + "\n",
        encoding="utf-8",
    )
    return {
        "latestUrl": f"{base_url.rstrip('/')}/switch/latest.json",
        **latest,
    }


def main() -> int:
    ap = argparse.ArgumentParser(description="Build EushullyHub multi-platform update mirrors (F-Droid / AltStore / Switch)")
    ap.add_argument("--tag", required=True, help="GitHub Release tag (e.g. v0.5.21)")
    ap.add_argument("--published", default="", help="ISO-8601 release timestamp")
    ap.add_argument("--release-notes", default="", help="Release notes markdown text")
    ap.add_argument("--apk", required=True, type=Path, help="Signed release APK path")
    ap.add_argument("--ipa", type=Path, default=None, help="Optional iOS release IPA path")
    ap.add_argument("--switch-zip", type=Path, default=None, help="Optional Nintendo Switch release ZIP path")
    ap.add_argument("--icon", type=Path, default=DEFAULT_ICON_PATH, help="App icon PNG path")
    ap.add_argument("--base-url", default=DEFAULT_BASE_URL, help="Public CDN base URL")
    ap.add_argument("--github-repo", default=DEFAULT_GITHUB_REPO, help="GitHub owner/repo")
    ap.add_argument("--website", default=DEFAULT_WEBSITE, help="Project website URL")
    ap.add_argument("--fdroid-keystore", type=Path, default=None, help="Optional PKCS12 F-Droid repo keystore")
    ap.add_argument("--fdroid-alias", default=os.environ.get("FDROID_KEY_ALIAS", "fdroid"))
    ap.add_argument("--fdroid-storepass", default=os.environ.get("FDROID_KEYSTORE_PASSWORD", ""))
    ap.add_argument("--fdroid-keypass", default=os.environ.get("FDROID_KEY_PASSWORD", ""))
    ap.add_argument("--live-fdroid-index", default="", help="Optional live index-v1.json URL for monotonic check")
    ap.add_argument("--aapt2", default=None, help="Optional explicit aapt2 binary path")
    ap.add_argument("--apksigner", default=None, help="Optional explicit apksigner binary path")
    ap.add_argument("--out", required=True, type=Path, help="Output staging directory")
    args = ap.parse_args()

    if not args.apk.is_file():
        raise SystemExit(f"APK not found: {args.apk}")
    if not args.icon.is_file():
        raise SystemExit(f"Icon not found: {args.icon}")
    if args.ipa is not None and not args.ipa.is_file():
        raise SystemExit(f"IPA not found: {args.ipa}")
    if args.switch_zip is not None and not args.switch_zip.is_file():
        raise SystemExit(f"Switch ZIP not found: {args.switch_zip}")

    apk_info = inspect_apk(args.apk, aapt2_bin=args.aapt2, apksigner_bin=args.apksigner)
    if apk_info["packageName"] != DEFAULT_PACKAGE_ID:
        raise SystemExit(
            f"Unexpected APK packageName {apk_info['packageName']} (expected {DEFAULT_PACKAGE_ID})"
        )

    if args.live_fdroid_index:
        check_version_code_monotonic(apk_info, args.tag, args.live_fdroid_index)

    out_root = args.out.resolve()
    out_root.mkdir(parents=True, exist_ok=True)
    published_dt = parse_published_dt(args.published)
    published_iso = published_dt.strftime("%Y-%m-%dT%H:%M:%SZ")
    published_ms = int(published_dt.timestamp() * 1000)

    keystore = args.fdroid_keystore
    if keystore is not None and not keystore.is_file():
        raise SystemExit(f"F-Droid keystore not found: {keystore}")

    fdroid_summary = build_fdroid_repo(
        out_root=out_root,
        base_url=args.base_url,
        github_repo=args.github_repo,
        website_url=args.website,
        tag=args.tag,
        published_ms=published_ms,
        release_notes=args.release_notes,
        apk_src=args.apk,
        icon_src=args.icon,
        apk_info=apk_info,
        keystore=keystore,
        alias=args.fdroid_alias,
        storepass=args.fdroid_storepass,
        keypass=args.fdroid_keypass or args.fdroid_storepass,
    )
    summary: dict[str, Any] = {
        "tag": args.tag,
        "published": published_iso,
        "baseUrl": args.base_url.rstrip("/"),
        **fdroid_summary,
        "fdroid": fdroid_summary,
    }
    if args.ipa is not None:
        summary["altstore"] = build_altstore_repo(
            out_root=out_root,
            base_url=args.base_url,
            github_repo=args.github_repo,
            website_url=args.website,
            tag=args.tag,
            published_iso=published_iso,
            release_notes=args.release_notes,
            ipa_src=args.ipa,
            icon_src=args.icon,
        )
    if args.switch_zip is not None:
        summary["switch"] = build_switch_repo(
            out_root=out_root,
            base_url=args.base_url,
            github_repo=args.github_repo,
            tag=args.tag,
            published_iso=published_iso,
            release_notes=args.release_notes,
            switch_zip_src=args.switch_zip,
        )

    (out_root / "build-summary.json").write_text(
        json.dumps(summary, ensure_ascii=False, indent=2) + "\n",
        encoding="utf-8",
    )
    platforms = ["fdroid"]
    if "altstore" in summary:
        platforms.append("altstore")
    if "switch" in summary:
        platforms.append("switch")
    print(f"Staged EushullyHub mirrors ({', '.join(platforms)}) for {args.tag} into {out_root}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
