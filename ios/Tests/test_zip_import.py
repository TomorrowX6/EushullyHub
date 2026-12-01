import ctypes
from pathlib import Path
import stat
import subprocess
import tempfile
import unittest
import zipfile


class ZipImportTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        scratch = tempfile.TemporaryDirectory()
        cls.addClassCleanup(scratch.cleanup)
        library = Path(scratch.name) / "zip_import.so"
        source = Path(__file__).resolve().parents[1] / "App" / "ZipImport.c"
        subprocess.run(
            ["cc", "-std=c11", "-Wall", "-Wextra", "-Werror", "-shared", "-fPIC",
             str(source), "-o", str(library), "-larchive"],
            check=True,
        )
        cls.extract = ctypes.CDLL(str(library)).eushully_extract_zip
        cls.extract.argtypes = [ctypes.c_char_p, ctypes.c_char_p, ctypes.c_char_p, ctypes.c_int]
        cls.extract.restype = ctypes.c_int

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


if __name__ == "__main__":
    unittest.main()
