"""Build the public identity table for deckstrings. No client files, text or assets are shipped."""
import argparse
import hashlib
import json
import re
from collections import Counter
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
TABLE = ROOT / "engine/SabberStoneCore/resources/Data/ConstructedIds.tsv"
PIN = "7106ef0f0de5de78e10b0e8e0358efe6b1db780c90614ef933a2461aa47a7029"
# Nonstandard ID prefixes in this release. Equal names alone are never an alias.
SPECIAL = {"CORE_FIX_SW_084": "SW_084", "CORE_VAN_EX1_561": "EX1_561",
           "CORE_FB_Champs_LOOT_080": "LOOT_080"}
# Independent numeric definitions in ReservePrintings.Load. These must never
# become aliases merely because a future snapshot changes an original.
RESERVE = {"CORE_ICC_466": 95744, "CORE_ICC_910": 95757, "CORE_MAW_017": 118027}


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


def verify_rule_inputs(by_id, known, folder=TABLE.parent):
    """Check manually reviewed bindings and recipes without proposing replacements."""
    def read(name, header):
        lines = (folder / name).read_text(encoding="ascii").splitlines()
        if not lines or lines[0] != header + "\t258741":
            raise ValueError(f"Unexpected version for {name}")
        return (line.split("\t") for line in lines[1:] if not line.startswith("#"))

    def lookup(pair):
        key, number = pair.split(":")
        if known.get(key) != int(number) or by_id.get(key, {}).get("dbfId") != int(number):
            raise ValueError("Unexpected printing ID or DBF " + pair)
        return by_id[key]

    editions, bindings = set(), 0
    for physical, source, changes in read("ConstructedPrintings.tsv", "constructed-printings-v1"):
        card = lookup(physical)
        if physical in editions or not card.get("collectible") or (source == "-") == (changes == "-"):
            raise ValueError("Invalid printing change " + physical)
        editions.add(physical)
        if source != "-":
            if source == physical or not same_print(card, lookup(source)):
                raise ValueError("Divergent rule binding " + physical + " to " + source)
            bindings += 1
            continue
        body = card.get("health") or card.get("durability") or 0
        expected = {"cost": str(card.get("cost", 0)), "overload": str(card.get("overload", 0)),
                    "body": f"{card.get('attack', 0)}/{body}", "races": ",".join(card.get("races", []))}
        for keyword in ("taunt", "charge"):
            if keyword.upper() in card.get("mechanics", []):
                expected[keyword] = ""
        seen = set()
        for token in changes.split(" "):
            key, _, value = token.partition("=")
            if key in seen or expected.get(key) != value:
                raise ValueError(f"Unverified delta {physical} {token}")
            seen.add(key)
    if (len(editions), bindings) != (150, 85):
        raise ValueError("Review the 258741 printing update inventory")

    families, recipes, references = Counter(), set(), set()
    for source, season, hero, marker, main, side in read("SingleCardDecks.tsv", "single-card-decks-v1"):
        owner = lookup(source)["id"]
        key = owner, season, hero
        if key in recipes or (owner == "TOY_700") != (marker != "-"):
            raise ValueError(f"Duplicate or invalid recipe {key}")
        recipes.add(key)
        families[owner, season] += 1
        references.add(source)
        if marker != "-":
            if lookup(marker).get("cardClass") != hero:
                raise ValueError("Wrong recipe marker " + marker)
            references.add(marker)
        entries = []
        for slot in main.split(" "):
            pair, sep, count = slot.partition("*")
            copies = int(count) if sep else 1
            if not 1 <= copies <= 40 or lookup(pair)["id"] in ("BOT_914", "DAL_800", "TOY_700"):
                raise ValueError("Invalid recipe entry " + slot)
            entries.extend([pair] * copies)
            references.add(pair)
        sizes = {("JAIL", "PRIEST"): 20, ("TOY", "ROGUE"): 22, ("TOY", "SHAMAN"): 40, ("TOY", "WARLOCK"): 20}
        if len(entries) != sizes.get((season, hero), 30):
            raise ValueError(f"Unexpected fixed deck length {key}")
        if side != "-":
            parent, *picks = side.split(" ")
            if parent not in entries or not picks:
                raise ValueError("Missing sideboard or owner " + parent)
            for pair in picks:
                lookup(pair)
                references.add(pair)
    if families != {("BOT_914", "BE"): 11, ("BOT_914", "JAIL"): 11,
                    ("DAL_800", "DAL"): 5, ("TOY_700", "TOY"): 11}:
        raise ValueError("Incomplete deck recipes")
    print(f"verified printing changes={len(editions)} bindings={bindings} deltas={len(editions)-bindings} "
          f"recipes={len(recipes)} distinct recipe references={len(references)}")


def generate(source):
    raw = source.read_bytes()
    if hashlib.sha256(raw).hexdigest() != PIN:
        raise ValueError("Expected the pinned HearthstoneJSON 258741 zhCN/cards.json")
    cards = json.loads(raw)
    by_id = {c["id"]: c for c in cards}
    by_dbf = {c["dbfId"]: c for c in cards}
    if not len(by_id) == len(cards) == len(by_dbf):
        raise ValueError("Duplicate public ID or DBF")
    facts = json.loads((ROOT / "facts/violet-hold-2026-09.json").read_bytes())
    known = {c["id"]: c["dbf"] for c in facts["cards"] + facts["overlay"]["cards"]}
    for key, dbf in RESERVE.items():
        if key in known or by_id[key]["dbfId"] != dbf or by_id[key]["set"] != "CORE_HIDDEN":
            raise ValueError("Review historical printing " + key)
        known[key] = dbf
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
    verify_rule_inputs(by_id, known)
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
            if kind == "print" and c["rarity"] != other["rarity"]:
                if "LEGENDARY" in (c["rarity"], other["rarity"]):
                    raise ValueError("Review deck limit for " + key)
                extra = c["rarity"]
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
