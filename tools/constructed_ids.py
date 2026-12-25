"""Build the public identity table for deckstrings. No client files, text or assets are shipped."""
import argparse
import hashlib
import json
import re
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
TABLE = ROOT / "engine/SabberStoneCore/resources/Data/ConstructedIds.tsv"
PIN = "7106ef0f0de5de78e10b0e8e0358efe6b1db780c90614ef933a2461aa47a7029"
# Nonstandard ID prefixes in this release. Equal names alone are never an alias.
SPECIAL = {"CORE_FIX_SW_084": "SW_084", "CORE_VAN_EX1_561": "EX1_561",
           "CORE_FB_Champs_LOOT_080": "LOOT_080"}


def same_print(a, b):
    if not b or not b.get("collectible"):
        return False
    for key in ("name", "cardClass", "type", "cost", "attack", "race", "spellSchool",
                "classes", "races", "runeCost", "mechanics", "overload", "multiClassGroup"):
        if a.get(key) != b.get(key):
            return False
    # Some weapon/location records carry their uses in health rather than durability.
    if a["type"] in ("LOCATION", "WEAPON"):
        if (a.get("health") or a.get("durability")) != (b.get("health") or b.get("durability")):
            return False
    elif any(a.get(k) != b.get(k) for k in ("health", "durability")):
        return False

    def normalize(text):
        return re.sub(r"</?[bi]>|\[x\]|[\s，。；：]", "", text)

    return normalize(a.get("text", "")) == normalize(b.get("text", ""))


def generate(source):
    raw = source.read_bytes()
    if hashlib.sha256(raw).hexdigest() != PIN:
        raise ValueError("Expected the pinned HearthstoneJSON 258741 zhCN/cards.json")
    cards = json.loads(raw)
    by_id = {c["id"]: c for c in cards}
    by_dbf = {c["dbfId"]: c for c in cards}
    assert len(by_id) == len(cards) == len(by_dbf)
    facts = json.loads((ROOT / "facts/violet-hold-2026-09.json").read_bytes())
    known = {c["id"]: c["dbf"] for c in facts["cards"] + facts["overlay"]["cards"]}
    # This second list is manually reviewed. Re-check, never add new aliases automatically.
    proof = TABLE.with_name("VerifiedReprints.tsv").read_text(encoding="ascii").splitlines()
    if proof[0] != "verified-reprints-v1\t258741":
        raise ValueError("Wrong behavior binding version")
    bound = set()
    definitions = {r["id"]: r for r in facts["cards"] + facts["overlay"]["cards"]}
    for line in proof[1:]:
        target, dbf, behavior, original = line.split("\t")
        for key, number in ((target, dbf), (behavior, original)):
            if known[key] != int(number) or by_id[key]["dbfId"] != int(number):
                raise ValueError("Unexpected DBF " + key)
        if target in bound or not same_print(by_id[target], by_id[behavior]):
            raise ValueError("Divergent reprint " + target)
        a, b = (dict(definitions[key]["tags"]) for key in (target, behavior))
        if any(a.get(t, 0) != b.get(t, 0) for t in (a.keys() | b.keys()) -
               {183, 858, 1413, 1452, 3078, 3633, 201, 203, 1440}):
            raise ValueError("Divergent gameplay tag " + target)
        bound.add(target)
    if len(bound) != 91:
        raise ValueError("Reprint binding count")
    print("verified reprints", len(bound))
    rows = ["constructed-ids-v1\t258741"]
    counts = {"hero": 0, "print": 0, "different": 0}
    for c in sorted(cards, key=lambda x: x["dbfId"]):
        if not c.get("collectible"):
            continue
        key, dbf = c["id"], c["dbfId"]
        if c.get("set") == "HERO_SKINS" and c["type"] == "HERO":
            base = by_id[key[:7]]
            assert re.fullmatch(r"HERO_(0[1-9]|1[01])", base["id"])
            assert base["cardClass"] == c["cardClass"] and known[base["id"]] == base["dbfId"]
            power = by_dbf[c["heroPowerDbfId"]]
            assert power["type"] == "HERO_POWER"
            kind, target, target_dbf, extra = "hero", base["id"], base["dbfId"], power["id"]
        elif c.get("set") == "CORE_HIDDEN" and key not in known:
            if key[:5].upper() != "CORE_":
                raise ValueError(key)
            target = SPECIAL.get(key, key[5:])
            other = by_id[target]
            target_dbf, extra = other["dbfId"], "-"
            assert known.get(target) == target_dbf, key
            kind = "print" if same_print(c, other) else "different"
        else:
            continue
        rows.append("\t".join(map(str, (kind, dbf, key, target_dbf, target, extra))))
        counts[kind] += 1
    print(counts)
    return ("\n".join(rows) + "\n").encode("ascii")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("source", type=Path)
    parser.add_argument("--check", action="store_true")
    args = parser.parse_args()
    result = generate(args.source)
    if args.check:
        if TABLE.read_bytes().replace(b"\r\n", b"\n") != result:
            raise SystemExit("constructed ids differ")
    else:
        TABLE.write_bytes(result)
