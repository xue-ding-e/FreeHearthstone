"""Local, negative release controls. No credentials, network, or real publishing."""
import unittest
from pathlib import Path
from tempfile import TemporaryDirectory

from release_gate import SUITES, check_presets, check_log, validate_assets, validate_delivery


class Gates(unittest.TestCase):
    def setUp(self):
        self.log = "\n".join(["SDK 10.0.402 / interfaces lo / uid 1000",
                              "PASS release gate safeguards",
                              *[f"PASS {name} (5s)" for name in sorted(SUITES)],
                              "12 of 12 suites passed, 0 skipped", "PASS 175 community checks",
                              "PASS FreeHearthstone isolated tests and Linux gateway"])

    def test_all_suites(self):
        check_log(self.log)

    def test_incomplete_or_wrong_workload(self):
        for before, after in (("12 of 12", "11 of 12"), ("0 skipped", "1 skipped"),
                              ("uid 1000", "uid 0"), ("interfaces lo", "interfaces eth0 lo"),
                              ("server-integration", "client-setup"), ("release gate safeguards", "wrong"),
                              ("175 community checks", "100 community checks"),
                              ("175 community checks", "174 community checks"),
                              ("tests and Linux gateway", "still running")):
            with self.subTest(before=before), self.assertRaises(ValueError):
                check_log(self.log.replace(before, after))
        for prefix in ("FAIL previously\n", "SKIP previous test\n", "Unhandled exception\n"):
            with self.assertRaises(ValueError):
                check_log(prefix + self.log)

    def test_public_presets_are_exactly_empty(self):
        check_presets(b"[]")
        for unsafe in (b"", b"null", b"{}", b"[{}]", b"[]\n", b"[] []",
                       b'[{"mode":"gateway","address":"test.invalid"}]'):
            with self.subTest(payload=unsafe), self.assertRaises(ValueError):
                check_presets(unsafe)

    def test_artifacts(self):
        expected = {"bundle": dict(bytes=7, sha256="a" * 64)}
        for site in ("cnb", "github"):
            item = dict(name="bundle", size=7, hash_value="a" * 64, hash_algo="sha256",
                        state="uploaded", digest="sha256:" + "a" * 64)
            self.assertEqual(validate_assets([item], expected, site), set(expected))
            for wrong in ([item, item], [dict(item, size=8)], [dict(item, name="extra")],
                          [dict(item, hash_value="b" * 64, digest="sha256:" + "b" * 64)],
                          [dict(item, hash_algo="", state="starting")]):
                with self.assertRaises(ValueError):
                    validate_assets(wrong, expected, site)

    def test_empty_delivery(self):
        with TemporaryDirectory() as d, self.assertRaises(ValueError):
            validate_delivery(Path(d), "1" * 40, "platform-v0.9.0-preview.1")


if __name__ == "__main__":
    unittest.main()
