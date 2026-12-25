#!/usr/bin/env python3
"""Client-free Hearthstone deckstring reference converter (Python 3.10+, standard library only).

Decodes the version-1 deckstring format (the format the Hearthstone client writes) and resolves
every DBF id through a pinned official HearthstoneJSON snapshot, so a deck code can be inspected
and compared without starting the game, installing a package or using the network.

    python tools/deckcode_reference.py decode "### Deck\nAAEBA..."
    python tools/deckcode_reference.py decode path/to/deck.txt --json
    python tools/deckcode_reference.py verify-fixtures
    python tools/deckcode_reference.py fetch-snapshot --build 260747

A snapshot is intentionally small: it contains only the DBF ids the checked-in fixtures use, with
the official English and Simplified Chinese names and the fields needed to identify a card.
"""
from __future__ import annotations

import argparse
import base64
import datetime
import hashlib
import json
import re
import sys
import urllib.request
from pathlib import Path
from typing import Any

ROOT = Path(__file__).resolve().parent.parent
DEFAULT_FIXTURE = ROOT / "tests" / "deck-codes" / "latest-wild-decks.json"
DEFAULT_SNAPSHOT = ROOT / "tests" / "deck-codes" / "official-260747.json"
DEFAULT_GOLDEN = ROOT / "tests" / "deck-codes" / "expected-260747.json"
API = "https://api.hearthstonejson.com/v1/{build}/{locale}/cards.json"

# PegasusShared.FormatType values accepted by the client's v1 reader.
FORMATS = {1: "WILD", 2: "STANDARD", 3: "CLASSIC", 4: "TWIST"}
MAX_ENTRIES = 400
MAX_CODE_LENGTH = 1024


class DeckCodeError(ValueError):
    """The text is not a deckstring this reader accepts."""


def _varint(data: bytes, offset: int) -> tuple[int, int]:
    value = shift = 0
    while True:
        if offset >= len(data):
            raise DeckCodeError("truncated varint")
        byte = data[offset]
        offset += 1
        value |= (byte & 0x7F) << shift
        if not byte & 0x80:
            return value, offset
        shift += 7
        if shift >= 64:
            raise DeckCodeError("varint too long")


def _count(data: bytes, offset: int) -> tuple[int, int]:
    value, offset = _varint(data, offset)
    if value > MAX_ENTRIES:
        raise DeckCodeError("too many entries")
    return value, offset


def decode_deckstring(code: str) -> dict[str, Any]:
    """Decode one raw version-1 deckstring into its numeric fields (no card data)."""
    text = "".join((code or "").split())
    if len(text) < 8 or len(text) > MAX_CODE_LENGTH or len(text) % 4 or not text.startswith("AAE"):
        raise DeckCodeError("not a version-1 deckstring")
    if not re.fullmatch(r"[A-Za-z0-9+/]+={0,2}", text):
        raise DeckCodeError("not base64")
    try:
        data = base64.b64decode(text, validate=True)
    except Exception as error:  # binascii.Error is an Exception subclass
        raise DeckCodeError("invalid base64: " + str(error)) from error
    offset = 0
    if data[:1] != b"\x00":
        raise DeckCodeError("invalid reserved byte")
    offset = 1
    version, offset = _varint(data, offset)
    if version != 1:
        raise DeckCodeError(f"unsupported deckstring version {version}")
    fmt, offset = _varint(data, offset)
    if fmt not in FORMATS:
        raise DeckCodeError(f"unsupported format {fmt}")
    heroes = []
    n_heroes, offset = _varint(data, offset)
    if n_heroes < 1 or n_heroes > 16:
        raise DeckCodeError(f"invalid hero count {n_heroes}")
    for _ in range(n_heroes):
        hero, offset = _varint(data, offset)
        heroes.append(hero)

    cards: list[dict[str, int]] = []
    for copies in (1, 2):
        n, offset = _count(data, offset)
        for _ in range(n):
            card, offset = _varint(data, offset)
            cards.append({"dbf": card, "count": copies})
    n, offset = _count(data, offset)
    for _ in range(n):
        card, offset = _varint(data, offset)
        count, offset = _varint(data, offset)
        cards.append({"dbf": card, "count": count})

    sideboards: list[dict[str, int]] = []
    # Client 37.x writes a sideboard flag byte (0 = none, 1 = present) after the main deck. Older
    # writers sometimes stop after the main deck instead; both are accepted.
    if offset < len(data) and data[offset] in (0, 1):
        has_sideboards = data[offset] == 1
        offset += 1
        if has_sideboards:
            for copies in (1, 2):
                n, offset = _count(data, offset)
                for _ in range(n):
                    card, offset = _varint(data, offset)
                    owner, offset = _varint(data, offset)
                    sideboards.append({"dbf": card, "count": copies, "owner": owner})
            n, offset = _count(data, offset)
            for _ in range(n):
                # The client's >2-copy sideboard row is (count, card, owner); upstream python-hearthstone
                # currently names the first two fields in the other order. No supplied code needs this
                # branch (all sideboard rows are single copies).
                count, offset = _varint(data, offset)
                card, offset = _varint(data, offset)
                owner, offset = _varint(data, offset)
                sideboards.append({"dbf": card, "count": count, "owner": owner})

    if any(row["dbf"] <= 0 or row["count"] <= 0 for row in cards):
        raise DeckCodeError("invalid main-deck row")
    if any(row["dbf"] <= 0 or row["count"] <= 0 or row["owner"] <= 0 for row in sideboards):
        raise DeckCodeError("invalid sideboard row")
    return {
        "code": text,
        "version": version,
        "format": fmt,
        "formatName": FORMATS[fmt],
        "heroes": heroes,
        "cards": cards,
        "sideboards": sideboards,
        "trailingBytes": len(data) - offset,
        "bytes": len(data),
    }


def find_codes(text: str) -> list[dict[str, Any]]:
    """Find raw codes in annotated text (``### Heading`` followed by its code, or bare codes)."""
    found: list[dict[str, Any]] = []
    heading = ""
    section = ""
    for line in (text or "").lstrip("\ufeff").splitlines():
        stripped = line.strip()
        if stripped.startswith("###"):
            heading = stripped[3:].strip()
            continue
        candidate = stripped.strip("`").strip()
        if not candidate:
            continue
        try:
            decoded = decode_deckstring(candidate)
        except DeckCodeError:
            if stripped.startswith("（") or stripped.startswith("(") or stripped.startswith("#"):
                section = stripped.strip("（）()# ").strip() or section
            continue
        found.append({"heading": heading, "section": section, "decoded": decoded})
    return found


def load_snapshot(path: Path = DEFAULT_SNAPSHOT) -> dict[str, Any]:
    return json.loads(Path(path).read_text(encoding="utf-8"))


def _card_view(row: dict[str, Any] | None, dbf: int) -> dict[str, Any]:
    if row is None:
        return {"dbf": dbf, "resolved": False, "id": None, "name": None, "nameZh": None}
    return {
        "dbf": dbf,
        "resolved": True,
        "id": row.get("id"),
        "name": row.get("name"),
        "nameZh": row.get("nameZh"),
        "set": row.get("set"),
        "cardClass": row.get("cardClass"),
        "type": row.get("type"),
        "rarity": row.get("rarity"),
        "cost": row.get("cost"),
        "collectible": row.get("collectible", False),
    }


def resolve(decoded: dict[str, Any], snapshot: dict[str, Any]) -> dict[str, Any]:
    """Resolve a numeric decode through the official snapshot, keeping the raw rows."""
    by_dbf = {int(card["dbf"]): card for card in snapshot.get("cards", [])}
    main = [dict(_card_view(by_dbf.get(row["dbf"]), row["dbf"]), count=row["count"]) for row in decoded["cards"]]
    side = [dict(_card_view(by_dbf.get(row["dbf"]), row["dbf"]), count=row["count"],
                 owner=row["owner"], ownerCard=_card_view(by_dbf.get(row["owner"]), row["owner"])) for row in decoded["sideboards"]]
    # Group sideboard rows by owner, preserving the code order within each owner.
    boards: dict[int, dict[str, Any]] = {}
    for row in side:
        board = boards.setdefault(row["owner"], {"owner": row["owner"], "ownerCard": row["ownerCard"], "cards": []})
        board["cards"].append({k: row[k] for k in ("dbf", "count", "id", "name", "nameZh", "resolved")})
    heroes = [_card_view(by_dbf.get(h), h) for h in decoded["heroes"]]
    return {
        "code": decoded["code"],
        "version": decoded["version"],
        "format": decoded["format"],
        "formatName": decoded["formatName"],
        "heroes": heroes,
        "main": main,
        "sideboards": list(boards.values()),
        "mainCopies": sum(row["count"] for row in main),
        "sideboardCopies": sum(row["count"] for row in side),
        "unresolved": sorted({row["dbf"] for row in main + side if not row["resolved"]} | {h["dbf"] for h in heroes if not h["resolved"]}),
    }


def _display_name(row: dict[str, Any]) -> str:
    en = row.get("name") or "?"
    zh = row.get("nameZh")
    return f"{zh} / {en}" if zh and zh != en else en


def format_text(result: dict[str, Any]) -> str:
    lines = []
    hero = result["heroes"][0] if result["heroes"] else {}
    lines.append(f"格式: {result['formatName']} ({result['format']})  英雄: {_display_name(hero)} [{hero.get('id')}]")
    lines.append(f"主牌 {result['mainCopies']} 张 / {len(result['main'])} 种，备选牌 {result['sideboardCopies']} 张")
    for row in result["main"]:
        if row["resolved"]:
            lines.append(f"  {row['count']}x {_display_name(row)}  [{row['id']}]  费用 {row.get('cost')}  {row.get('set')}  dbf={row['dbf']}")
        else:
            lines.append(f"  {row['count']}x <未在官方快照中> dbf={row['dbf']}")
    if result["sideboards"]:
        lines.append("备选牌（副牌）:")
        for board in result["sideboards"]:
            owner = board["ownerCard"]
            lines.append(f"  {_display_name(owner)} [{owner.get('id')}] dbf={board['owner']}:")
            for row in board["cards"]:
                if row["resolved"]:
                    lines.append(f"    {row['count']}x {_display_name(row)} [{row['id']}] dbf={row['dbf']}")
                else:
                    lines.append(f"    {row['count']}x <未在官方快照中> dbf={row['dbf']}")
    if result["unresolved"]:
        lines.append("未解析 DBF: " + ", ".join(str(x) for x in result["unresolved"]))
    return "\n".join(lines)


def golden_from_decoded(key: str, result: dict[str, Any]) -> dict[str, Any]:
    """Compact, stable expected content used by both the Python and C# tests."""
    return {
        "key": key,
        "format": result["format"],
        "formatName": result["formatName"],
        "heroDbf": result["heroes"][0]["dbf"],
        "heroId": result["heroes"][0]["id"],
        "mainCopies": result["mainCopies"],
        "sideboardCopies": result["sideboardCopies"],
        "main": [{"dbf": r["dbf"], "id": r["id"], "count": r["count"]} for r in result["main"]],
        "sideboards": [
            {"ownerDbf": b["owner"], "ownerId": b["ownerCard"]["id"],
             "cards": [{"dbf": r["dbf"], "id": r["id"], "count": r["count"]} for r in b["cards"]]}
            for b in result["sideboards"]
        ],
    }


def golden_from_fixture(fixture: dict[str, Any], snapshot: dict[str, Any]) -> dict[str, Any]:
    seen: dict[str, dict[str, Any]] = {}
    for deck in fixture["decks"]:
        # Key by the fixture entry id, not the heading: the same archetype can have two different codes
        # (e.g. the legend 暗牧 is four cards different from the first 暗牧) and both need their own golden.
        key = deck["id"]
        seen[key] = golden_from_decoded(key, resolve(decode_deckstring(deck["code"]), snapshot))
    return {"schemaVersion": 1, "sourceBuild": snapshot.get("build"), "decks": list(seen.values())}


def _download(build: str, locale: str) -> tuple[list[dict[str, Any]], str]:
    url = API.format(build=build, locale=locale)
    with urllib.request.urlopen(url, timeout=120) as response:
        raw = response.read()
    return json.loads(raw.decode("utf-8")), hashlib.sha256(raw).hexdigest()


def fetch_snapshot(fixture_path: Path, snapshot_path: Path, build: str = "latest") -> dict[str, Any]:
    """Fetch official HearthstoneJSON data and keep only the DBF ids the fixtures use."""
    fixture = json.loads(Path(fixture_path).read_text(encoding="utf-8"))
    needed: set[int] = set()
    for deck in fixture["decks"]:
        decoded = decode_deckstring(deck["code"])
        needed.update(decoded["heroes"])
        needed.update(row["dbf"] for row in decoded["cards"])
        needed.update(row["dbf"] for row in decoded["sideboards"])
        needed.update(row["owner"] for row in decoded["sideboards"])
    en, en_hash = _download(build, "enUS")
    zh, _ = _download(build, "zhCN")
    en_by = {int(card["dbfId"]): card for card in en if card.get("dbfId") is not None}
    zh_by = {int(card["dbfId"]): card for card in zh if card.get("dbfId") is not None}
    missing = sorted(needed - en_by.keys())
    rows = []
    for dbf in sorted(needed):
        card = en_by.get(dbf)
        if card is None:
            continue
        rows.append({
            "dbf": dbf,
            "id": card.get("id"),
            "name": card.get("name"),
            "nameZh": zh_by.get(dbf, {}).get("name"),
            "set": card.get("set"),
            "cardClass": card.get("cardClass"),
            "type": card.get("type"),
            "rarity": card.get("rarity"),
            "cost": card.get("cost"),
            "collectible": bool(card.get("collectible", False)),
        })
    # The CLI resolves "latest" to the pinned concrete build after verifying its hash; a direct
    # caller passing a concrete build gets that build in the source URL.
    resolved_build = str(build)
    snapshot = {
        "schemaVersion": 1,
        "source": "HearthstoneJSON",
        "build": resolved_build,
        "locale": "enUS",
        "zhLocale": "zhCN",
        "url": API.format(build=resolved_build, locale="enUS"),
        "cardsSha256": en_hash,
        "fetched": datetime.date.today().isoformat(),
        "note": "Trimmed to the DBF ids used by the checked-in latest-deck fixtures. Official card names belong to Blizzard Entertainment.",
        "cards": rows,
    }
    Path(snapshot_path).write_text(json.dumps(snapshot, ensure_ascii=False, indent=2) + "\n", encoding="utf-8", newline="\n")
    return {"needed": len(needed), "written": len(rows), "missing": missing, "build": resolved_build, "sha256": en_hash}


def verify_fixtures(fixture_path: Path, snapshot_path: Path, golden_path: Path | None) -> list[str]:
    errors: list[str] = []
    fixture = json.loads(Path(fixture_path).read_text(encoding="utf-8"))
    snapshot = load_snapshot(snapshot_path)
    seen: dict[str, dict[str, Any]] = {}
    for deck in fixture["decks"]:
        try:
            result = resolve(decode_deckstring(deck["code"]), snapshot)
        except DeckCodeError as error:
            errors.append(f"{deck['id']}: {error}")
            continue
        if result["unresolved"]:
            errors.append(f"{deck['id']}: unresolved DBFs {result['unresolved']}")
        if deck["code"] not in result["code"]:
            errors.append(f"{deck['id']}: code changed in decode")
        seen[deck["id"]] = golden_from_decoded(deck["id"], result)
    if golden_path is not None and Path(golden_path).exists():
        golden = json.loads(Path(golden_path).read_text(encoding="utf-8"))
        expected = {row["key"]: row for row in golden.get("decks", [])}
        for key, row in seen.items():
            if key not in expected:
                errors.append(f"golden missing {key}")
            elif expected[key] != row:
                errors.append(f"golden differs for {key}")
        for key in expected:
            if key not in seen:
                errors.append(f"golden has unknown deck {key}")
    return errors


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--snapshot", type=Path, default=DEFAULT_SNAPSHOT)
    sub = parser.add_subparsers(dest="command", required=True)

    decode = sub.add_parser("decode", help="decode one code, annotated text, or a text file")
    decode.add_argument("input", help="raw code, annotated deck text, or path to a text file")
    decode.add_argument("--json", action="store_true", help="emit JSON instead of readable text")

    sub.add_parser("verify-fixtures", help="decode every fixture and compare against the checked-in golden")

    fetch = sub.add_parser("fetch-snapshot", help="fetch official HearthstoneJSON and rewrite the compact snapshot")
    fetch.add_argument("--build", default="latest", help="HearthstoneJSON build directory, or 'latest'")
    fetch.add_argument("--fixture", type=Path, default=DEFAULT_FIXTURE)
    fetch.add_argument("--out", type=Path, default=DEFAULT_SNAPSHOT)

    regen = sub.add_parser("write-golden", help="rewrite the expected-content golden from fixture + snapshot")
    regen.add_argument("--fixture", type=Path, default=DEFAULT_FIXTURE)
    regen.add_argument("--out", type=Path, default=DEFAULT_GOLDEN)

    args = parser.parse_args(argv)
    if args.command == "decode":
        arg = args.input
        path = Path(arg) if len(arg) < 500 and "\n" not in arg else None
        text = path.read_text(encoding="utf-8") if path is not None and path.is_file() else arg
        try:
            entries = find_codes(text)
            if not entries:
                decoded = decode_deckstring(text.strip())
                entries = [{"heading": "", "decoded": decoded}]
        except DeckCodeError as error:
            print(f"deckcode_reference: {error}", file=sys.stderr)
            return 2
        snapshot = load_snapshot(args.snapshot)
        results = [{"heading": e["heading"], **resolve(e["decoded"], snapshot)} for e in entries]
        if args.json:
            print(json.dumps(results, ensure_ascii=False, indent=2))
        else:
            for index, result in enumerate(results):
                if len(results) > 1:
                    print(("## " + result["heading"]) if result["heading"] else f"## #{index + 1}")
                print(format_text(result))
                print()
        return 1 if any(result["unresolved"] for result in results) else 0
    if args.command == "verify-fixtures":
        errors = verify_fixtures(DEFAULT_FIXTURE, args.snapshot, DEFAULT_GOLDEN)
        if errors:
            print("FAIL:\n  " + "\n  ".join(errors), file=sys.stderr)
            return 1
        fixture = json.loads(DEFAULT_FIXTURE.read_text(encoding="utf-8"))
        golden = json.loads(DEFAULT_GOLDEN.read_text(encoding="utf-8"))
        print(f"OK {len(fixture['decks'])} entries / {len(golden['decks'])} golden decks; snapshot build {load_snapshot(args.snapshot).get('build')}")
        return 0
    if args.command == "write-golden":
        fixture = json.loads(args.fixture.read_text(encoding="utf-8"))
        golden = golden_from_fixture(fixture, load_snapshot(args.snapshot))
        args.out.write_text(json.dumps(golden, ensure_ascii=False, indent=2) + "\n", encoding="utf-8", newline="\n")
        print(f"wrote {args.out} ({len(golden['decks'])} decks)")
        return 0
    if args.command == "fetch-snapshot":
        # An explicit build is pinned by URL. The current latest directory is 260747; refuse to
        # silently mislabel a different latest build as 260747.
        if args.build == "latest":
            try:
                with urllib.request.urlopen("https://api.hearthstonejson.com/v1/latest/enUS/cards.json", timeout=60) as response:
                    probe_hash = hashlib.sha256(response.read()).hexdigest()
            except Exception as error:
                print(f"cannot check latest build: {error}", file=sys.stderr)
                return 2
            pinned = json.loads(DEFAULT_SNAPSHOT.read_text(encoding="utf-8"))
            if probe_hash != pinned.get("cardsSha256"):
                print("latest HearthstoneJSON changed; pass --build <build> explicitly and update the pin", file=sys.stderr)
                return 2
            args.build = str(pinned.get("build"))
        result = fetch_snapshot(args.fixture, args.out, args.build)
        print(json.dumps(result, ensure_ascii=False, indent=2))
        return 0
    return 2


if __name__ == "__main__":
    raise SystemExit(main())
