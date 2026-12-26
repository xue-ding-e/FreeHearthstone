"""Offline release-diff and fail-closed printing checks. No client or player data."""
import copy
import csv
import sys
import tempfile
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "tools"))
from constructed_ids import verify_rule_inputs  # noqa: E402
from wild_coverage import classic_plays, compare_release, printing_profiles  # noqa: E402
from verify_native_printings import verify_shards  # noqa: E402


class ReleaseChecks(unittest.TestCase):
    def test_native_shards_require_exact_ids_and_fail_closed(self):
        ids = ["a", "b", "c", "d", "e"]
        with tempfile.TemporaryDirectory() as root:
            folder = Path(root)
            for i in range(2):
                for kind in ("pass", "fail", "skip"):
                    data = "\n".join(ids[i::2]) if kind == "pass" else ""
                    (folder / f"plays.{i}-of-2.{kind}.txt").write_text(data, encoding="ascii")
            for kind, wrong in (("pass", "a\nc\nc"), ("pass", "a\nc"), ("pass", "a\ne\nc"),
                                ("skip", "skipped"), ("fail", "failed")):
                with self.subTest(kind=kind, wrong=wrong):
                    path = folder / f"plays.0-of-2.{kind}.txt"
                    original = path.read_bytes()
                    path.write_text(wrong, encoding="ascii")
                    with self.assertRaises(ValueError):
                        verify_shards(folder, ids, 2)
                    path.write_bytes(original)
            verified = verify_shards(folder, ids, 2)
            self.assertEqual(verified.read_text(encoding="ascii").splitlines(), ids)
            with self.assertRaises(FileExistsError):
                verify_shards(folder, ids, 2)

    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.out = Path(temp.name)
        self.before = [
            dict(id="TEST_01", dbfId=100, collectible=True, type="SPELL", set="TEST", cost=1,
                 cardClass="MAGE", entourage=["TEST_01t"]),
            dict(id="TEST_01t", dbfId=101, type="MINION", set="TEST", attack=1),
            dict(id="TEST_02", dbfId=102, collectible=True, type="HERO", heroPowerDbfId=103),
            dict(id="TEST_02p", dbfId=103, type="HERO_POWER"),
            dict(id="UNRELATED", dbfId=104, type="SPELL")]

    def compare(self, after):
        original = copy.deepcopy(self.before)
        untouched = copy.deepcopy(after)
        count = compare_release(self.before, {"TEST_01", "TEST_02"}, after, self.out)
        self.assertEqual(original, self.before)
        self.assertEqual(untouched, after)
        with (self.out / "新版本待复核.tsv").open(encoding="utf-8-sig") as f:
            changes = list(csv.DictReader(f, delimiter="\t"))
        self.assertEqual(count, len(changes))
        return {r["ID"]: r for r in changes}

    def test_same_data_and_unrelated_mode(self):
        after = copy.deepcopy(self.before)
        after[-1]["text"] = "another mode"
        self.assertEqual({}, self.compare(list(reversed(after))))

    def test_new_removed_repriced_and_fixed_dependencies(self):
        after = copy.deepcopy(self.before)
        after[0]["cost"] = 3
        after[1]["attack"] = 2
        del after[3]
        after.extend([dict(id="NEW_01", dbfId=110, collectible=True, entourage=["NEW_01t", "MISSING"]),
                      dict(id="NEW_01t", dbfId=111, type="MINION")])
        changes = self.compare(after)
        self.assertEqual("cost", changes["TEST_01"]["变更字段"])
        self.assertEqual("attack", changes["TEST_01t"]["变更字段"])
        self.assertEqual("missingHeroPower", changes["TEST_02"]["变更字段"])
        self.assertEqual("已移除", changes["TEST_02p"]["状态"])
        self.assertEqual("新增收藏", changes["NEW_01"]["状态"])
        self.assertEqual("missingEntourage", changes["NEW_01"]["变更字段"])
        self.assertEqual("新增依赖", changes["NEW_01t"]["状态"])

    def test_identity_reuse_and_untrusted_cells(self):
        after = copy.deepcopy(self.before)
        after[0]["dbfId"] = 200
        after.append(dict(id="=1+1", dbfId=100, collectible=True, text="=1+1"))
        changes = self.compare(after)
        self.assertEqual("编号变化", changes["TEST_01"]["状态"])
        self.assertEqual("reusedDbf", changes["'=1+1"]["变更字段"])
        self.assertEqual("100", changes["TEST_01"]["原 DBF"])
        self.assertEqual("200", changes["TEST_01"]["新 DBF"])

    def test_ambiguous_data_rejected(self):
        for row in (dict(id="TEST_01", dbfId=202), dict(id="DUP", dbfId=101),
                    dict(id="BAD\tID", dbfId=202), dict(id="BROKEN", dbfId=True)):
            with self.assertRaises(ValueError):
                self.compare(self.before + [row])

    def test_profile_and_classic_rows_cannot_disappear(self):
        file = self.out / "check.tsv"
        table = self.out / "ids.tsv"
        table.write_text("constructed-ids-v1\t258741\n", encoding="ascii")
        file.write_text("printing-profiles-v1\t258741\tblack-empire\nDBF\tID\n", encoding="utf-8")
        with self.assertRaisesRegex(ValueError, "missing printing profiles"):
            printing_profiles(file, "black-empire", {}, {}, {"TEST_01"}, table)
        with self.assertRaisesRegex(ValueError, "wrong printing profile"):
            printing_profiles(file, "violet-hold", {}, {}, set(), table)
        file.write_text("collectible\tcard_id\tdbf_id\ttype\tregistered\tlegal_play\n"
                        "True\tVAN_TEST\t3\tSPELL\tTrue\tskipped\n", encoding="utf-8")
        with self.assertRaisesRegex(ValueError, "Classic failed"):
            classic_plays(file, {(3, "VAN_TEST"): dict(collectible=True, set="VANILLA", type="SPELL")})

    def test_manual_bindings_reject_unreviewed_numbers_and_effects(self):
        source = self.before[0]
        changed = dict(source, id="BASE", dbfId=110, cost=9)
        file = self.out / "ConstructedPrintings.tsv"
        for row, message in (("TEST_01:102\t-\tcost=1", "Unexpected printing"),
                             ("TEST_01:100\t-\tcost=9", "Unverified delta"),
                             ("TEST_01:100\tBASE:110\t-", "Divergent rule binding")):
            file.write_text("constructed-printings-v1\t258741\n" + row + "\n", encoding="ascii")
            with self.assertRaisesRegex(ValueError, message):
                verify_rule_inputs({"TEST_01": source, "BASE": changed}, {"TEST_01": 100, "BASE": 110}, self.out)
