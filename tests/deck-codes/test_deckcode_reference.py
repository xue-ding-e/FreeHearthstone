"""Deckstring reference + latest Wild deck fixtures (no client, no network, standard library only).

Run through tests/run.py --suite deck-codes or: python -m unittest discover -s tests/deck-codes
"""
import json
import sys
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "tools"))
import deckcode_reference as ref  # noqa: E402

FIXTURE = ROOT / "tests/deck-codes/latest-wild-decks.json"
SNAPSHOT = ROOT / "tests/deck-codes/official-260747.json"
GOLDEN = ROOT / "tests/deck-codes/expected-260747.json"


class DeckstringReferenceTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.fixture = json.loads(FIXTURE.read_text(encoding="utf-8"))
        cls.snapshot = json.loads(SNAPSHOT.read_text(encoding="utf-8"))
        cls.golden = json.loads(GOLDEN.read_text(encoding="utf-8"))
        cls.by_id = {deck["id"]: deck for deck in cls.fixture["decks"]}

    def test_fixture_has_17_entries_16_unique_codes_13_headings(self):
        self.assertEqual(len(self.fixture["decks"]), 17)
        self.assertEqual(len({d["code"] for d in self.fixture["decks"]}), 16)
        self.assertEqual(len({d["key"] for d in self.fixture["decks"]}), 13)
        self.assertEqual(set(self.by_id), {d["id"] for d in self.fixture["decks"]})

    def test_snapshot_is_pinned_and_covers_every_fixture_dbf(self):
        self.assertEqual(self.snapshot["build"], "260747")
        self.assertEqual(len(self.snapshot["cards"]), 237)
        self.assertEqual(self.snapshot["cardsSha256"], "25e1ab24e5f1fb0da3a7a6259401700b6d585b5d6f2522a099d1f8e9ec116eba")
        snapshot_dbf = {card["dbf"] for card in self.snapshot["cards"]}
        used = set()
        for deck in self.fixture["decks"]:
            decoded = ref.decode_deckstring(deck["code"])
            used.update(decoded["heroes"])
            used.update(row["dbf"] for row in decoded["cards"])
            used.update(row["dbf"] for row in decoded["sideboards"])
            used.update(row["owner"] for row in decoded["sideboards"])
        self.assertEqual(used, snapshot_dbf, "every fixture DBF is pinned; no stale snapshot rows")
        self.assertTrue(all(card["name"] and card["nameZh"] and card["id"] for card in self.snapshot["cards"]))

    def test_all_codes_decode_to_the_pinned_official_content(self):
        errors = ref.verify_fixtures(FIXTURE, SNAPSHOT, GOLDEN)
        self.assertEqual(errors, [])
        self.assertEqual(len(self.golden["decks"]), 17)
        for deck in self.golden["decks"]:
            self.assertNotIn(deck["key"], ("", None))
            self.assertEqual(deck["format"], 1)
            self.assertEqual(deck["formatName"], "WILD")
            self.assertEqual(deck["mainCopies"], 40 if deck["key"] == self.fixture["decks"][-1]["id"] else 30)
            self.assertTrue(all(row["id"] is not None for row in deck["main"]))
            for board in deck["sideboards"]:
                self.assertTrue(all(row["id"] is not None for row in board["cards"]))

    def test_duplicate_headings_keep_their_own_codes_and_golden(self):
        # The legend 暗牧 is four cards different from the first 暗牧; a heading-keyed golden used to collapse them.
        first = ref.decode_deckstring(self.by_id["shadow-priest"]["code"])
        legend = ref.decode_deckstring(self.by_id["shadow-priest-legend"]["code"])
        self.assertNotEqual(first["code"], legend["code"])
        self.assertEqual(len(first["cards"]), 17)  # 4 legendary singles + 13 pairs = 30 copies
        self.assertEqual(len(legend["cards"]), 16)  # one more pair replaces a singleton; still 30 copies
        self.assertEqual(sum(row["count"] for row in first["cards"]), 30)
        self.assertEqual(sum(row["count"] for row in legend["cards"]), 30)

    def test_readable_reference_resolves_real_names_and_sideboards(self):
        result = ref.resolve(ref.decode_deckstring(self.by_id["mech-paladin"]["code"]), self.snapshot)
        self.assertEqual(result["unresolved"], [])
        self.assertEqual(result["formatName"], "WILD")
        self.assertEqual(result["heroes"][0]["id"], "HERO_04")
        self.assertEqual(result["heroes"][0]["nameZh"], "乌瑟尔·光明使者")
        self.assertEqual(result["mainCopies"], 30)
        self.assertEqual(result["sideboardCopies"], 4)
        sky = next(row for row in result["main"] if row["dbf"] == 55047)
        self.assertEqual((sky["id"], sky["count"], sky["name"], sky["nameZh"]), ("DRG_225", 1, "Sky Claw", "空中飞爪"))
        owners = {board["ownerCard"]["id"]: board for board in result["sideboards"]}
        self.assertEqual(set(owners), {"JAIL_397", "TOY_330"})
        self.assertEqual([row["id"] for row in owners["JAIL_397"]["cards"]], ["BOT_907"])
        self.assertEqual([row["id"] for row in owners["TOY_330"]["cards"]], ["TOY_330t95", "TOY_330t98", "TOY_330t11"])
        text = ref.format_text(result)
        self.assertIn("乌瑟尔·光明使者", text)
        self.assertIn("奇利亚斯豪华版3000型", text)
        self.assertIn("主牌 30 张", text)

    def test_wild_tourist_druid_keeps_the_cross_class_mage_card(self):
        result = ref.resolve(ref.decode_deckstring(self.by_id["miracle-druid"]["code"]), self.snapshot)
        self.assertEqual(result["heroes"][0]["id"], "HERO_06")
        go = next(row for row in result["main"] if row["id"] == "VAC_428")
        self.assertEqual((go["name"], go["cardClass"], go["count"]), ("Go with the Flow", "MAGE", 2))
        vistah = next(row for row in result["main"] if row["id"] == "VAC_519")
        self.assertEqual(vistah["cardClass"], "DRUID")

    def test_all_four_sideboard_owners_are_grouped(self):
        long_id = self.fixture["decks"][-1]["id"]
        expected = {
            "mech-paladin": {"JAIL_397": 1, "TOY_330": 3},
            "hundred-armor-warrior": {"ETC_080": 3},
            "odyn-warrior-legend": {"ETC_080": 3},
            self.fixture["decks"][-1]["id"]: {"ETC_080": 3, "TOY_330": 3},
        }
        for deck_id, boards in expected.items():
            result = ref.resolve(ref.decode_deckstring(self.by_id[deck_id]["code"]), self.snapshot)
            self.assertEqual({b["ownerCard"]["id"]: len(b["cards"]) for b in result["sideboards"]}, boards, deck_id)
        result = ref.resolve(ref.decode_deckstring(self.by_id["40-dragon-druid-backup"]["code"]), self.snapshot)
        etc = next(b for b in result["sideboards"] if b["ownerCard"]["id"] == "ETC_080")
        self.assertEqual([row["id"] for row in etc["cards"]], ["CORE_UNG_205", "TIME_024", "BE_009"])

    def test_find_codes_in_annotated_text(self):
        text = "###复制机械骑\n" + self.by_id["mech-paladin"]["code"] + "\n\n（传说高分段）：\n###暗牧\n`" + self.by_id["shadow-priest-legend"]["code"] + "`\n"
        found = ref.find_codes(text)
        self.assertEqual(len(found), 2)
        self.assertEqual([entry["heading"] for entry in found], ["复制机械骑", "暗牧"])
        self.assertEqual(found[1]["decoded"]["code"], self.by_id["shadow-priest-legend"]["code"])

    def test_invalid_inputs_are_refused(self):
        for bad in ("", "hello", "AAE", "AAEBAZ8F!!!!", "AAAA", "AAEBAZ8FBoeuA/mkBMekBp/hBr/5Bp3dBw=="):
            with self.subTest(bad=bad):
                with self.assertRaises(ref.DeckCodeError):
                    ref.decode_deckstring(bad)

    def test_trailing_zero_sideboard_flag_is_accepted(self):
        # Client 37.x main-only codes end with the zero sideboard flag; the old test vector ended at the last bucket.
        raw = ref.decode_deckstring(self.by_id["shadow-priest"]["code"])
        self.assertEqual(raw["trailingBytes"], 0)
        self.assertEqual(raw["sideboards"], [])
        # Re-encode the main-only payload without the flag and check both forms decode identically.
        import base64
        data = base64.b64decode(raw["code"])
        self.assertEqual(data[-1], 0)
        older = base64.b64encode(data[:-1]).decode()
        # ..without the flag the stream ends after the >2-copy bucket, which is also accepted.
        self.assertEqual(ref.decode_deckstring(older)["cards"], raw["cards"])


if __name__ == "__main__":
    unittest.main()
