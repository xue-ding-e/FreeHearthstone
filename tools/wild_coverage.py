"""Audit the release index against pinned public facts. Never opens a player profile."""
import argparse
import csv
import hashlib
import json
import re
from collections import Counter
from pathlib import Path

from constructed_ids import PIN, TABLE, same_print

ROOT = Path(__file__).resolve().parents[1]


def verify(ok, text):
    if not ok:
        raise ValueError(text)


def printing_profiles(path, catalog, official, ids, expected, table=TABLE):
    aliases = {}
    identity_rows = table.read_text(encoding="ascii").splitlines()
    verify(identity_rows and identity_rows[0] == "constructed-ids-v1\t258741", "wrong constructed identities")
    for line in identity_rows[1:]:
        kind, dbf, key, target_dbf, target, _ = line.split("\t")
        if kind == "print":
            verify(key not in aliases and (int(dbf), key) in official and
                   same_print(official[int(dbf), key], official.get((int(target_dbf), target))), "divergent alias " + key)
            aliases[key] = target
    verify(set(aliases) == {key for key, (_, flags, _, _) in ids.items() if flags & 128}, "alias census")
    seen = set()
    with path.open(encoding="utf-8-sig", newline="") as f:
        verify(f.readline().rstrip("\r\n") == f"printing-profiles-v1\t258741\t{catalog}", "wrong printing profile")
        schools = {None: 0, "ARCANE": 1, "FIRE": 2, "FROST": 3, "NATURE": 4, "HOLY": 5, "SHADOW": 6, "FEL": 7}
        for row in csv.DictReader(f, delimiter="\t"):
            key, dbf = row["ID"], int(row["DBF"])
            verify(key in expected and key not in seen and ids[key][0] == dbf, "unexpected profile " + key)
            seen.add(key)
            card, flags = official[dbf, key], ids[key][1]
            classes = sorted(card.get("classes") or [card.get("cardClass", "INVALID")])
            check = {"Type": card["type"], "Classes": "+".join(classes), "Cost": card.get("cost", 0),
                     "Rarity": card["rarity"], "Armor": card.get("armor", 0), "SpellSchool": schools[card.get("spellSchool")],
                     "Attack": card.get("attack", 0), "Races": "+".join(sorted(card.get("races", []))),
                     "Implemented": int(bool(flags & 8)), "Wild": int(bool(flags & 2)),
                     "Standard": int(bool(flags & 1)), "RulesID": aliases.get(key, key)}
            if card["type"] in ("WEAPON", "LOCATION"):
                # Legacy definitions store weapon and location uses differently.
                uses = card.get("durability") or card.get("health") or 0
                verify((int(row["Durability"]) or int(row["Health"])) == uses, "durability drift " + key)
            else:
                check.update(Health=card.get("health", 0), Durability=card.get("durability", 0))
            # These three printings have the keyword only in referencedTags.
            # Do not infer Overload from a reference to another card's cost.
            amount = card.get("overload", 0)
            if (dbf, key) in {(59558, "SCH_615"), (64321, "SW_033"), (130974, "BE_302")}:
                printed = re.search(r"过载[：:]（(\d+)）", re.sub(r"<[^>]*>|\s", "", card["text"]))
                verify(printed and "OVERLOAD" in card.get("referencedTags", []), "missing overload text " + key)
                amount = int(printed.group(1))
            check["Overload"] = amount
            for field, value in check.items():
                verify(row[field] == str(value), f"{key}/{dbf} {field} engine={row[field]} expected={value}")
    verify(seen == expected, "missing printing profiles " + str(sorted(expected - seen)[:10]))
    return len(seen)


def classic_plays(path, official):
    wanted = {pair for pair, card in official.items() if card.get("collectible") and card["set"] == "VANILLA"}
    seen = set()
    with path.open(encoding="utf-8-sig", newline="") as f:
        for row in csv.DictReader(f, delimiter="\t"):
            if row["collectible"] != "True":
                continue
            pair = int(row["dbf_id"]), row["card_id"]
            verify(pair in wanted and pair not in seen and row["type"] == official[pair]["type"],
                   "unexpected Classic printing " + str(pair))
            verify(row["registered"] == "True" and row["legal_play"] == "passed", "Classic failed " + str(pair))
            seen.add(pair)
    verify(seen == wanted, "Classic census incomplete")
    return len(seen)


def compare_release(records, known, candidate, out):
    """Compare untrusted same-locale public data, without installing it or changing admission."""
    def unique(rows):
        verify(isinstance(rows, list) and rows, "empty public catalog")
        by_id, by_dbf = {}, {}
        for row in rows:
            verify(isinstance(row, dict), "invalid public definition")
            key, dbf = row.get("id"), row.get("dbfId")
            verify(isinstance(key, str) and key and not any(ord(char) < 32 for char in key)
                   and type(dbf) is int and dbf > 0, "invalid public identity")
            verify(key not in by_id and dbf not in by_dbf, f"duplicate identity {key}/{dbf}")
            by_id[key], by_dbf[dbf] = row, key
        return by_id, by_dbf

    before, old_ids = unique(records)
    after, new_ids = unique(candidate)
    # Follow public fixed dependencies (choice tokens, generated cards and hero powers)
    # even when the current engine has never seen the new ID.
    tracked = set(known)
    for table, dbfs in ((before, old_ids), (after, new_ids)):
        tracked.update(k for k, v in table.items() if v.get("collectible"))
        queue, seen = list(tracked), set()
        while queue:
            key = queue.pop()
            if key in seen:
                continue
            seen.add(key)
            card = table.get(key, {})
            links = card.get("entourage", [])
            verify(isinstance(links, list) and all(isinstance(v, str) for v in links), "bad entourage " + key)
            power = card.get("heroPowerDbfId")
            queue.extend(links)
            if power in dbfs:
                queue.append(dbfs[power])
        tracked.update(seen)

    fields = ("collectible", "name", "set", "cardClass", "classes", "type", "rarity", "cost",
              "attack", "health", "durability", "armor", "race", "races", "spellSchool", "runeCost",
              "mechanics", "referencedTags", "overload", "multiClassGroup", "text", "collectionText",
              "entourage", "heroPowerDbfId", "spellDamage", "howToEarn", "howToEarnGolden")
    changes = []
    for key in sorted(tracked):
        a, b = before.get(key), after.get(key)
        if a is None and b is None:
            continue  # Legacy-only engine ID absent from both input files.
        old, new = (a or {}).get("dbfId", ""), (b or {}).get("dbfId", "")
        if not b:
            kind = "已移除"
        elif not a:
            kind = "新增收藏" if b.get("collectible") else "新增依赖"
        elif old != new:
            kind = "编号变化"
        else:
            kind = "定义变化"
        delta = [k for k in fields if a and b and a.get(k) != b.get(k)]
        if b and old_ids.get(new, key) != key:
            delta.append("reusedDbf")
        if b and "heroPowerDbfId" in b and b["heroPowerDbfId"] not in new_ids:
            delta.append("missingHeroPower")
        if b and any(v not in after for v in b.get("entourage", [])):
            delta.append("missingEntourage")
        if kind != "定义变化" or delta:
            # Emit field names only. Unapproved text and raw catalogs stay outside the report.
            safe = "'" + key if key.lstrip().startswith(("=", "+", "-", "@")) else key
            changes.append((kind, safe, old, new, ",".join(delta)))
    out.mkdir(parents=True, exist_ok=True)
    with (out / "新版本待复核.tsv").open("w", encoding="utf-8-sig", newline="") as f:
        writer = csv.writer(f, delimiter="\t", lineterminator="\n")
        writer.writerow(["状态", "ID", "原 DBF", "新 DBF", "变更字段"])
        writer.writerows(changes)
    return len(changes)


def audit(index, source, out, profiles=None, classic=None, catalog="black-empire", native=None):
    data = source.read_bytes()
    verify(hashlib.sha256(data).hexdigest() == PIN, "Use the pinned public 258741 zhCN cards.json")
    records = json.loads(data)
    official = {(v["dbfId"], v["id"]): v for v in records}
    with index.open(encoding="utf-8-sig", newline="") as file:
        rows = csv.reader(file, delimiter="\t", quoting=csv.QUOTE_NONE)
        verify(next(rows) == ["arena-card-index-v1", catalog], "wrong build or format")
        ids, numbers = {}, set()
        for num, key, cls, card_set, raw, label in rows:
            n, flag = int(num), int(raw)
            verify(n not in numbers and key not in ids, "duplicate " + key)
            verify(not flag & ~2047, "unknown index flag " + key)
            if flag & (1 | 2 | 32 | 64 | 128 | 256 | 512 | 1024):
                ref = official.get((n, key))
                verify(ref and ref.get("name") == label, "name or DBF mismatch " + key)
                if flag & (512 | 1024):
                    verify(flag in (520, 1032) and ref["type"] == "MINION" and not ref.get("collectible"),
                           "invalid component " + key)
            verify(not (flag & 3) or (flag & 8 and flag & 32 and not flag & (64 | 256)), "admission " + key)
            ids[key] = (n, flag, label, cls)
            numbers.add(n)

    def with_flag(yes, no=0):
        return {key for key, (_, flags, _, _) in ids.items() if flags & yes and not flags & no}

    modules, art = with_flag(512), with_flag(1024)
    verify(modules == {f"TOY_330t{i}" for i in range(92, 100)} and art == {f"TOY_330t{i}" for i in range(5, 13)},
           "unexpected module/art inventory")
    portraits = with_flag(64)
    verify(portraits == {v["id"] for v in records if v.get("collectible") and
                         v.get("set") == "HERO_SKINS" and v.get("type") == "HERO"}, "portrait census")
    expected = {v["id"] for v in records if v.get("collectible") and v.get("set") not in ("HERO_SKINS", "VANILLA")
                and v.get("type") in ("SPELL", "WEAPON", "LOCATION", "MINION", "HERO")}
    prints, conflicts = with_flag(128), with_flag(256)
    collection = with_flag(32, 128)
    playable = with_flag(2, 128)
    standard = with_flag(1, 128)
    verify(expected == collection | prints | conflicts, "missing printings " + str(sorted(expected-collection-prints-conflicts)[:15]))
    verify(not (portraits & collection or conflicts & playable or standard - playable), "format leak")
    pending = collection - playable
    verify(not (collection & prints or prints & conflicts or conflicts & collection), "overlapping identity groups")
    verify(all(ids[k][1] & 32 and ids[k][1] & 8 and ids[k][1] & 2 for k in prints), "unplayable reprint")
    extra = []
    if profiles:
        count = printing_profiles(profiles, catalog, official, ids, expected)
        extra.append(f"| 核对职业、费用、身材、稀有度、种族、护甲、派系、过载和准入的印刷 | {count:,} |")
    if native:
        played = native.read_text(encoding="ascii").splitlines()
        verify(len(played) == len(expected) and set(played) == expected, "native play report does not cover this catalog")
        extra.append(f"| 逐张完成原生出牌、选择及读档检查的印刷 | {len(played):,} |")
    if classic:
        count = classic_plays(classic, official)
        extra.append(f"| 本机经典卡表逐张出牌通过 | {count:,} |")
    fixture = json.loads((ROOT / "tests/deck-codes/expected-260747.json").read_text(encoding="utf8"))["decks"]
    sample = []
    frequency = Counter()
    for d in fixture:
        rows = [(v["id"], v["count"], None) for v in d["main"]]
        rows += [(v["id"], v.get("count", 1), b.get("ownerId")) for b in d["sideboards"] for v in b["cards"]]
        owners = {key for key, _, owner in rows if owner is None and ids[key][1] & 16}
        verify(owners == {owner for _, _, owner in rows if owner}, "unbound sideboard in " + d["key"])
        for owner in owners:
            slots = [key for key, qty, parent in rows if parent == owner for _ in range(qty)]
            verify(len(slots) == (1 if owner == "JAIL_397" else 3), "slot count " + owner)
            if owner == "TOY_330":
                verify(len(set(slots) & modules) == 2 and len(set(slots) & art) == 1,
                       "incomplete module/art selection in " + d["key"])
        missing = []
        for key, count, owner in rows:
            flag = ids[key][1]
            supported = key in modules | art if owner == "TOY_330" else bool(flag & (2 if owner else 2 | 4))
            if not supported:
                missing.append((key, count))
        frequency.update({key for key, count in missing})
        titles = "、".join(f"{ids[key][2]} ({key}) ×{count}" for key, count in missing)
        sample.append(f"| {d['key']} | {d['mainCopies']} | {d['sideboardCopies']} | "
                      f"{sum(count for key,count in missing)} | {titles or '卡表无缺项'} |")

    counts = Counter(official[ids[key][0], key]["set"] for key in collection)
    ready = Counter(official[ids[key][0], key]["set"] for key in playable)
    summary = [
        "# FreeHearthstone 狂野覆盖核对表", "",
        f"适用资料为 37.2.0.258741，卡池为 `{catalog}`。每个编号单独核对，名称按该版本简体中文资料读取。",
        "本表统计规则准入。没有逐张人工测试画面，也没有计算胜率。", "",
        "| 范围 | 数量 |", "| --- | ---: |",
        f"| 非经典构筑印刷总数，含等效历史编号 | {len(expected):,} |",
        f"| 普通可收藏编号 | {len(collection):,} |", f"| 其中可进入狂野候选池 | {len(playable):,} |",
        f"| 其中仍需补齐效果或副牌规则 | {len(pending):,} |", f"| 标准候选池 | {len(standard):,} |",
        f"| 可识别的英雄身份，含 11 个基础英雄 | {len(portraits)} |",
        f"| 另识别的等效历史印刷编号，不重复发卡 | {len(prints)} |",
        f"| 尚未实现独立效果的冲突编号 | {len(conflicts)} |", *extra,
        "", "职业、数量、符文、套牌规模、副牌归属、所有权、卡池开放时间和房间限制继续独立校验。",
        *([] if not conflicts else ["印刷版本存在差异的编号为 " + "、".join(sorted(conflicts)) + "。", ""]),
        "", "## 反馈套牌", "",
        "保留此前的 17 条记录，其中有一组重复。这里列出卡表缺项。完整副牌和构筑由服务端及插件测试单独验证。",
        "这些是回归测试标签。玩家档案中不会自动添加测试套牌。", "",
        "| 样本 | 主牌 | 副牌 | 待支持张数 | 具体缺项 |", "| --- | ---: | ---: | ---: | --- |", *sample,
        "", "## 按资料中的卡牌系列划分", "",
        "系列列使用卡表原始标识。历史包的实际开包范围由旧记录决定，与本表分开。", "",
        "| 系列 ID | 可收藏 | 狂野准入 | 缺项 |", "| --- | ---: | ---: | ---: |",
        *[f"| {k} | {counts[k]} | {ready[k]} | {counts[k]-ready[k]} |" for k in sorted(counts)],
        "", f"发行索引 SHA256 为 `{hashlib.sha256(index.read_bytes()).hexdigest()}`。", "",
    ]
    out.mkdir(parents=True, exist_ok=True)
    (out / "狂野覆盖核对表.md").write_text("\n".join(summary), encoding="utf8", newline="\n")
    with (out / "狂野待支持清单.tsv").open("w", encoding="utf-8-sig", newline="") as f:
        writer = csv.writer(f, delimiter="\t", lineterminator="\n")
        writer.writerow(["DBF", "ID", "官方名称", "职业", "系列", "反馈条数", "状态"])
        for key in sorted(pending | conflicts, key=lambda k: (-frequency[k], ids[k][0])):
            n, flags, title, cls = ids[key]
            writer.writerow([n, key, "'" + title if title.startswith(("=", "+", "-", "@")) else title,
                             cls, official[n, key]["set"], frequency[key], "版本差异" if key in conflicts else "规则待补"])
    print(f"PASS official={len(expected)} collection={len(collection)} wild={len(playable)} standard={len(standard)} "
          f"pending={len(pending)} aliases={len(prints)} conflicts={len(conflicts)} portraits={len(portraits)}")
    return records, set(ids)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("index", type=Path)
    parser.add_argument("source", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("--catalog", choices=["black-empire", "violet-hold"], default="black-empire")
    parser.add_argument("--profiles", type=Path, help="engine printing-profiles TSV from --card-coverage-report")
    parser.add_argument("--classic-coverage", type=Path, help="ClassicCards --coverage TSV, read only")
    parser.add_argument("--native-plays", type=Path, help="native-play-ids.txt from verify_native_printings.py")
    parser.add_argument("--compare", type=Path, help="also inspect a newer zhCN cards.json without changing the 258741 pin")
    args = parser.parse_args()
    records, known = audit(args.index, args.source, args.output, args.profiles, args.classic_coverage, args.catalog, args.native_plays)
    if args.compare:
        verify(args.compare.stat().st_size <= 96 * 1024 * 1024, "candidate exceeds 96 MiB")
        count = compare_release(records, known, json.loads(args.compare.read_bytes()), args.output)
        print(f"candidate review rows={count}")
        if count:
            raise SystemExit(1)
