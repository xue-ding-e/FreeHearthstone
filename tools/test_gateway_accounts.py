"""Only temporary, generated identities. Never use the live gateway configuration."""
import base64
import hashlib
import json
import os
from pathlib import Path
import secrets
import stat
import tempfile
import unittest

from make_gateway_accounts import provision


class AccountProvisioning(unittest.TestCase):
    def setUp(self):
        root = tempfile.TemporaryDirectory()
        self.addCleanup(root.cleanup)
        self.path = Path(root.name) / "accounts.v1.json"
        self.phrase = "临时口令 🍵:" + secrets.token_hex(16)

    def test_new_file(self):
        provision(self.path, ["first", "second"], lambda _: self.phrase)
        data = self.path.read_text("utf-8")
        self.assertFalse(self.phrase in data)
        document = json.loads(data)
        self.assertEqual((document["schema"], document["algorithm"]), (1, "pbkdf2-sha256"))
        rows = document["accounts"]
        self.assertEqual([row["username"] for row in rows], ["first", "second"])
        self.assertNotEqual(rows[0]["salt"], rows[1]["salt"])
        for row in rows:
            salt = base64.b64decode(row["salt"], validate=True)
            self.assertEqual(len(salt), 16)
            self.assertEqual(row["iterations"], 600_000)
            self.assertTrue(row["enabled"])
            self.assertEqual(base64.b64decode(row["hash"], validate=True),
                             hashlib.pbkdf2_hmac("sha256", self.phrase.encode(), salt, 600_000, 32))
        if os.name != "nt":
            self.assertEqual(stat.S_IMODE(self.path.stat().st_mode) & 0o077, 0)

    def test_invalid_input_never_creates_partial_file(self):
        for names in ([], ["user", "user"], ["a:b"], ["bad\n"], ["a" * 65]):
            with self.assertRaises(ValueError):
                provision(self.path, names, lambda _: self.phrase)
        for value in ("a" * 14, "a" * 129, self.phrase + "\n", self.phrase + "\x7f"):
            with self.assertRaises(ValueError):
                provision(self.path, ["user"], lambda _: value)
        values = iter([self.phrase, self.phrase + "!"])
        with self.assertRaises(ValueError):
            provision(self.path, ["user"], lambda _: next(values))
        self.assertFalse(self.path.exists())

    def test_existing_and_concurrent_files_are_preserved(self):
        def concurrent_writer(_):
            if not self.path.exists():
                self.path.write_bytes(b"previous")
            return self.phrase
        with self.assertRaises(FileExistsError):
            provision(self.path, ["user"], concurrent_writer)
        with self.assertRaises(ValueError):
            provision(self.path, ["other"], lambda _: self.fail("existing account file"))
        self.assertEqual(self.path.read_bytes(), b"previous")
        self.assertEqual(list(self.path.parent.iterdir()), [self.path])


if __name__ == "__main__":
    unittest.main()
