import ctypes
import io
import json
import locale
from pathlib import Path
import stat
import subprocess
import sys
import tarfile
import tempfile
import unittest
import zipfile

Cancelled = ctypes.CFUNCTYPE(ctypes.c_int)


class ZipImportTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        scratch = tempfile.TemporaryDirectory()
        cls.addClassCleanup(scratch.cleanup)
        library = Path(scratch.name) / "zip_import.so"
        source = Path(__file__).resolve().parents[1] / "App" / "ZipImport.c"
        cmd = [
            "cc", "-std=c11", "-Wall", "-Wextra", "-Werror", "-shared", "-fPIC",
            str(source), "-o", str(library), "-larchive",
        ]
        if sys.platform == "darwin":
            cmd.append("-liconv")
        subprocess.run(cmd, check=True)
        lib = ctypes.CDLL(str(library))
        cls.extract = lib.eushully_extract_zip
        cls.extract.argtypes = [ctypes.c_char_p, ctypes.c_char_p, ctypes.c_char_p, ctypes.c_int]
        cls.extract.restype = ctypes.c_int
        cls.extract_bounded = lib.eushully_extract_zip_bounded
        cls.extract_bounded.argtypes = [ctypes.c_char_p, ctypes.c_char_p, ctypes.c_uint64,
                                        Cancelled, ctypes.c_char_p, ctypes.c_int]
        cls.extract_bounded.restype = ctypes.c_int
        cls.extract_archive = lib.eushully_extract_archive
        cls.extract_archive.argtypes = [ctypes.c_char_p, ctypes.c_char_p, ctypes.c_char_p,
                                        ctypes.c_char_p, ctypes.c_int]
        cls.extract_archive.restype = ctypes.c_int
        cls.zip_open = lib.eushully_zip_open
        cls.zip_open.argtypes = [ctypes.c_char_p]
        cls.zip_open.restype = ctypes.c_void_p
        cls.zip_add = lib.eushully_zip_add
        cls.zip_add.argtypes = [ctypes.c_void_p, ctypes.c_char_p, ctypes.c_char_p]
        cls.zip_add.restype = ctypes.c_int
        cls.zip_close = lib.eushully_zip_close
        cls.zip_close.argtypes = [ctypes.c_void_p]
        cls.zip_close.restype = ctypes.c_int

    def setUp(self):
        scratch = tempfile.TemporaryDirectory()
        self.addCleanup(scratch.cleanup)
        self.base = Path(scratch.name)
        self.stage = self.base / "stage"
        self.stage.mkdir()
        self.archive = self.base / "game.zip"

    def extract_to(self, destination):
        message = ctypes.create_string_buffer(512)
        result = self.extract(bytes(self.archive), bytes(destination), message, len(message))
        return result, message.value.decode()

    def test_extracts_game_under_symlinked_documents(self):
        alias = self.base / "alias"
        alias.symlink_to(self.base, target_is_directory=True)
        with zipfile.ZipFile(self.archive, "w", compression=zipfile.ZIP_DEFLATED) as archive:
            archive.writestr("Game/SYS4INI.BIN", b"game catalog")
            archive.writestr("Game/", b"")
        self.assertEqual(self.extract_to(alias / self.stage.name), (0, ""))
        self.assertEqual((self.stage / "Game" / "SYS4INI.BIN").read_bytes(), b"game catalog")

    def test_rejects_parent_traversal(self):
        with zipfile.ZipFile(self.archive, "w") as archive:
            archive.writestr("../outside", b"unexpected")
        result, message = self.extract_to(self.stage)
        self.assertNotEqual(result, 0)
        self.assertIn("unsafe path", message)
        self.assertFalse((self.base / "outside").exists())

    def test_limits_total_uncompressed_bytes(self):
        with zipfile.ZipFile(self.archive, "w", compression=zipfile.ZIP_DEFLATED) as archive:
            archive.writestr("first", b"x" * 4096)
            archive.writestr("second", b"x" * 4096)
        self.assertLess(self.archive.stat().st_size, 4096)
        message = ctypes.create_string_buffer(512)
        status = self.extract_bounded(bytes(self.archive), bytes(self.stage), 4096,
                                      Cancelled(), message, len(message))
        self.assertEqual(status, -3)
        self.assertIn(b"Not enough free storage space", message.value)
        self.assertEqual((self.stage / "first").stat().st_size, 4096)
        self.assertFalse((self.stage / "second").exists())

    def test_cancels_between_data_blocks(self):
        with zipfile.ZipFile(self.archive, "w") as archive:
            archive.writestr("large", b"x" * 250_000)
        calls = 0

        @Cancelled
        def cancelled():
            nonlocal calls
            calls += 1
            return calls == 3

        message = ctypes.create_string_buffer(512)
        status = self.extract_bounded(bytes(self.archive), bytes(self.stage), 250_000,
                                      cancelled, message, len(message))
        self.assertEqual(status, -4)
        self.assertEqual(calls, 3)

    def test_extracts_xz_compressed_tar_only_in_archive_mode(self):
        self.archive = self.base / "game.tar.xz"
        payload = b"game catalog"
        with tarfile.open(self.archive, "w:xz") as archive:
            item = tarfile.TarInfo("Game/SYS4INI.BIN")
            item.size = len(payload)
            archive.addfile(item, io.BytesIO(payload))
        message = ctypes.create_string_buffer(512)
        self.assertNotEqual(self.extract_to(self.stage)[0], 0)
        status = self.extract_archive(bytes(self.archive), bytes(self.stage), None, message, len(message))
        self.assertEqual((status, message.value), (0, b""))
        self.assertEqual((self.stage / "Game" / "SYS4INI.BIN").read_bytes(), payload)

    def test_save_zip_keeps_relative_names_and_round_trips(self):
        source = self.base / "save.bin"
        source.write_bytes(b"saved game" * 20_000)
        writer = self.zip_open(bytes(self.archive))
        self.assertIsNotNone(writer)
        self.assertEqual(self.zip_add(writer, bytes(source), b"SAVE/slot1.bin"), 0)
        self.assertEqual(self.zip_close(writer), 0)
        with zipfile.ZipFile(self.archive) as archive:
            self.assertEqual(archive.namelist(), ["SAVE/slot1.bin"])
            self.assertEqual(archive.read("SAVE/slot1.bin"), source.read_bytes())
        self.assertEqual(self.extract_to(self.stage), (0, ""))
        self.assertEqual((self.stage / "SAVE" / "slot1.bin").read_bytes(), source.read_bytes())

    def test_rejects_symlink_entry(self):
        with zipfile.ZipFile(self.archive, "w") as archive:
            link = zipfile.ZipInfo("link")
            link.create_system = 3
            link.external_attr = (stat.S_IFLNK | 0o777) << 16
            archive.writestr(link, "..")
        result, message = self.extract_to(self.stage)
        self.assertNotEqual(result, 0)
        self.assertIn("unsupported entry", message)
        self.assertFalse((self.stage / "link").is_symlink())

    def test_cjk_utf8_extraction_and_save_backup_roundtrip_under_c_locale(self):
        previous_locale = locale.setlocale(locale.LC_ALL)
        locale.setlocale(locale.LC_ALL, "C")
        self.addCleanup(locale.setlocale, locale.LC_ALL, previous_locale)
        before_codeset = locale.nl_langinfo(locale.CODESET)
        self.assertNotIn("UTF", before_codeset.upper())

        entry_name = "戦女神/中文_セーブ.bin"
        payload = b"cjk save payload" * 1024
        with zipfile.ZipFile(self.archive, "w", compression=zipfile.ZIP_DEFLATED) as archive:
            archive.writestr("戦女神/", b"")
            archive.writestr(entry_name, payload)

        self.assertEqual(self.extract_to(self.stage), (0, ""))
        self.assertEqual(locale.nl_langinfo(locale.CODESET), before_codeset)
        extracted = self.stage / "戦女神" / "中文_セーブ.bin"
        self.assertEqual(extracted.read_bytes(), payload)

        tar_archive = self.base / "cjk.tar.xz"
        tar_stage = self.base / "tar_stage"
        tar_stage.mkdir()
        with tarfile.open(tar_archive, "w:xz") as archive:
            item = tarfile.TarInfo(entry_name)
            item.size = len(payload)
            archive.addfile(item, io.BytesIO(payload))
        message = ctypes.create_string_buffer(512)
        status = self.extract_archive(bytes(tar_archive), bytes(tar_stage), None, message, len(message))
        self.assertEqual((status, message.value), (0, b""))
        self.assertEqual(locale.nl_langinfo(locale.CODESET), before_codeset)
        self.assertEqual((tar_stage / "戦女神" / "中文_セーブ.bin").read_bytes(), payload)

        backup_zip = self.base / "backup.zip"
        backup_name = "セーブ/中文_スロット1.bin"
        writer = self.zip_open(bytes(backup_zip))
        self.assertIsNotNone(writer)
        self.assertEqual(self.zip_add(writer, bytes(extracted), backup_name.encode("utf-8")), 0)
        self.assertEqual(self.zip_close(writer), 0)
        self.assertEqual(locale.nl_langinfo(locale.CODESET), before_codeset)

        with zipfile.ZipFile(backup_zip) as archive:
            self.assertEqual(archive.namelist(), [backup_name])
            info = archive.getinfo(backup_name)
            self.assertNotEqual(info.flag_bits & 0x800, 0)
            self.assertEqual(archive.read(backup_name), payload)

        roundtrip_stage = self.base / "roundtrip"
        roundtrip_stage.mkdir()
        self.archive = backup_zip
        self.assertEqual(self.extract_to(roundtrip_stage), (0, ""))
        self.assertEqual(locale.nl_langinfo(locale.CODESET), before_codeset)
        self.assertEqual((roundtrip_stage / "セーブ" / "中文_スロット1.bin").read_bytes(), payload)

    def test_extracts_legacy_shift_jis_and_gbk_zip_filenames(self):
        import struct, zlib

        def build_raw_zip(entries):
            out = bytearray()
            central = bytearray()
            for raw_name, body in entries:
                offset = len(out)
                crc = zlib.crc32(body) & 0xFFFFFFFF
                # Local file header (flag_bits = 0: legacy non-UTF-8 filename bytes)
                out += struct.pack(
                    "<IHHHHHIIIHH",
                    0x04034B50, 20, 0, 0, 0, 0, crc, len(body), len(body), len(raw_name), 0
                )
                out += raw_name + body
                # Central directory header
                central += struct.pack(
                    "<IHHHHHHIIIHHHHHII",
                    0x02014B50, 20, 20, 0, 0, 0, 0, crc, len(body), len(body),
                    len(raw_name), 0, 0, 0, 0, 0, offset
                )
                central += raw_name
            cd_offset = len(out)
            out += central
            out += struct.pack(
                "<IHHHHIIH",
                0x06054B50, 0, 0, len(entries), len(entries), len(central), cd_offset, 0
            )
            return bytes(out)

        sjis_zip = self.base / "verita_sjis.zip"
        sjis_name = "戦女神VERITA/説明書.txt".encode("cp932")
        sjis_ini = "戦女神VERITA/SYS4INI.BIN".encode("cp932")
        sjis_zip.write_bytes(build_raw_zip([(sjis_name, b"readme"), (sjis_ini, b"S4IC424")]))
        sjis_out = self.base / "sjis_stage"
        sjis_out.mkdir()
        message = ctypes.create_string_buffer(512)
        status = self.extract_archive(bytes(sjis_zip), bytes(sjis_out), None, message, len(message))
        self.assertEqual((status, message.value), (0, b""))
        self.assertTrue(any(p.name == "SYS4INI.BIN" and p.read_bytes() == b"S4IC424" for p in sjis_out.rglob("*")))

        gbk_zip = self.base / "verita_gbk.zip"
        gbk_name = "战女神VERITA/安装说明.txt".encode("gbk")
        gbk_ini = "战女神VERITA/SYS4INI.BIN".encode("gbk")
        gbk_zip.write_bytes(build_raw_zip([(gbk_name, b"cn-readme"), (gbk_ini, b"S4IC424")]))
        gbk_out = self.base / "gbk_stage"
        gbk_out.mkdir()
        status = self.extract_archive(bytes(gbk_zip), bytes(gbk_out), None, message, len(message))
        self.assertEqual((status, message.value), (0, b""))
        self.assertTrue(any(p.name == "SYS4INI.BIN" and p.read_bytes() == b"S4IC424" for p in gbk_out.rglob("*")))


class BundledCatalogTests(unittest.TestCase):
    def test_generator_packages_android_catalog_and_artwork(self):
        with tempfile.TemporaryDirectory() as directory:
            output = Path(directory)
            generator = Path(__file__).resolve().parents[1] / "generate-catalog.py"
            subprocess.run(["python3", str(generator), str(output)], check=True)
            catalog = json.loads((output / "catalog.json").read_text(encoding="utf-8"))
            self.assertEqual(catalog[0]["id"], "bg0")
            self.assertTrue(catalog[0]["supportsOnlineBaseInstall"])
            self.assertTrue(all((output / entry["artwork"]).is_file() for entry in catalog))
            self.assertTrue(all(entry["titleZh"] and entry["titleJa"] and entry["titleEn"] for entry in catalog))
            gold = catalog[0]["modifierPresets"][0]
            self.assertEqual(gold["labelEn"], "Gold")
            self.assertEqual(gold["address"], 0x8B159)
            self.assertEqual(gold["quickValues"], [100000, 1000000, 9999999])
            by_id = {entry["id"]: entry for entry in catalog}
            fukan_party = by_id["fukan"]["characterModifier"]
            self.assertEqual(fukan_party["flagBase"], 0x11DE7D)
            self.assertEqual(len(fukan_party["characters"]), 34)
            self.assertEqual(len(fukan_party["stats"]), 9)
            self.assertEqual(fukan_party["stats"][2]["baseAddress"], 0xBD386)
            self.assertEqual(fukan_party["stats"][2]["stride"], 7)
            item_games = [entry["id"] for entry in catalog if "itemModifier" in entry]
            self.assertEqual(len(item_games), 20)
            self.assertEqual(sum(len(by_id[gid]["itemModifier"]["banks"]) for gid in item_games), 24)
            hyakusen_entry = by_id["hyakusen"]
            self.assertEqual(hyakusen_entry["engineBuild"], "AGE 5.02")
            self.assertEqual(len(hyakusen_entry["characterModifier"]["characters"]), 13)
            self.assertEqual(hyakusen_entry["itemModifier"]["banks"][0]["stockBase"], 0x163C63)
            tayuuta_bank = by_id["tayuuta"]["itemModifier"]["banks"][0]
            self.assertEqual(tayuuta_bank["storageMode"], "SLOT_WAREHOUSE")
            self.assertEqual(tayuuta_bank["slotCount"], 500)
            self.assertEqual(tayuuta_bank["nameStride"], 6)
            self.assertEqual(tayuuta_bank["defaultDurBase"], 0x125E2F)
            sankai_res = by_id["sankai"]["itemModifier"]["banks"][0]
            self.assertEqual(sankai_res["storageMode"], "RESOURCES_7")
            self.assertEqual(len(sankai_res["fixedEntries"]), 7)
            kuutei_bank = by_id["kuutei"]["itemModifier"]["banks"][0]
            self.assertEqual(kuutei_bank["storageMode"], "CARD_DECK_UNLOCK")
            self.assertEqual(kuutei_bank["weaponDeckBase"], 0x3D53)
            terms = json.loads((output / "online-terms.json").read_text(encoding="utf-8"))
            self.assertEqual(set(terms), {"en", "ja", "zh-Hans"})
            for translation in terms.values():
                self.assertTrue(translation["title"] and translation["agree"])
                self.assertGreater(len(translation["msg"].splitlines()), 4)


if __name__ == "__main__":
    unittest.main()
