import hashlib
import json
import tempfile
import unittest
from pathlib import Path

from update_scoop_manifests import update_manifests


SAMPLE_MANIFEST = r'''{
  "version": "2026.12.4",
  "description": "A .NET code formatter: finds .styly.toml and processes C# files.",
  "homepage": "https://github.com/Vraxo/Styly",
  "architecture": {
    "64bit": {
      "url": "https://github.com/Vraxo/Styly/releases/download/v2026.12.4/styly-2026.12.4-win-x64.zip",
      "hash": "8a069bb8b1b38eebdefab81b4998f8968d4ef085838a35a9a3d9dc9d466719ae"
    }
  },
  "bin": [["Styly.exe", "styly"]],
  "notes": "Requires the .NET 11 runtime (x64).",
  "checkver": "github",
  "autoupdate": {
    "url": "https://github.com/Vraxo/Styly/releases/download/v$version/styly-$version-win-x64.zip",
    "hash": {
      "url": "https://github.com/Vraxo/Styly/releases/download/v$version/styly-$version-win-x64.zip.sha256"
    }
  }
}
'''


def digest(data: bytes) -> str:
    return hashlib.sha256(data).hexdigest()


class UpdateScoopManifestTests(unittest.TestCase):
    def setUp(self) -> None:
        self.temp_dir = tempfile.TemporaryDirectory()
        self.bucket_dir = Path(self.temp_dir.name) / "bucket"
        self.bucket_dir.mkdir()
        (self.bucket_dir / "styly.json").write_text(SAMPLE_MANIFEST, encoding="utf-8")
        self.release_hash = digest(b"sample release ZIP")

    def tearDown(self) -> None:
        self.temp_dir.cleanup()

    def test_updates_version_url_and_hash(self) -> None:
        changed = update_manifests(self.bucket_dir, "2026.12.5", self.release_hash)

        self.assertTrue(changed)
        manifest = json.loads((self.bucket_dir / "styly.json").read_text())
        self.assertEqual(manifest["version"], "2026.12.5")
        self.assertEqual(
            manifest["architecture"]["64bit"]["url"],
            "https://github.com/Vraxo/Styly/releases/download/v2026.12.5/"
            "styly-2026.12.5-win-x64.zip",
        )
        self.assertEqual(manifest["architecture"]["64bit"]["hash"], self.release_hash)
        self.assertEqual(manifest["bin"], [[r"Styly.exe", "styly"]])
        self.assertIn("styly-$version-win-x64.zip", manifest["autoupdate"]["url"])

    def test_same_version_is_idempotent(self) -> None:
        args = (self.bucket_dir, "2026.12.5", self.release_hash)
        self.assertTrue(update_manifests(*args))
        before = (self.bucket_dir / "styly.json").read_bytes()

        self.assertFalse(update_manifests(*args))
        self.assertEqual((self.bucket_dir / "styly.json").read_bytes(), before)

    def test_older_release_does_not_roll_back(self) -> None:
        original = (self.bucket_dir / "styly.json").read_bytes()
        changed = update_manifests(self.bucket_dir, "2026.12.3", self.release_hash)

        self.assertFalse(changed)
        self.assertEqual((self.bucket_dir / "styly.json").read_bytes(), original)

    def test_rejects_invalid_hash(self) -> None:
        with self.assertRaisesRegex(ValueError, "SHA-256"):
            update_manifests(self.bucket_dir, "2026.12.5", "not-a-hash")

    def test_repair_same_version_with_new_hash(self) -> None:
        # A same-day re-release keeps the version but must swap the hash.
        changed = update_manifests(self.bucket_dir, "2026.12.4", self.release_hash)

        self.assertTrue(changed)
        manifest = json.loads((self.bucket_dir / "styly.json").read_text())
        self.assertEqual(manifest["version"], "2026.12.4")
        self.assertEqual(manifest["architecture"]["64bit"]["hash"], self.release_hash)


if __name__ == "__main__":
    unittest.main()
