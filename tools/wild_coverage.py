"""Audit the release index against pinned public facts. Never opens a player profile."""
import argparse
import csv
import hashlib
import json
from collections import Counter
from pathlib import Path

from constructed_ids import PIN

ROOT = Path(__file__).resolve().parents[1]


def verify(ok, text):
    if not ok:
        raise ValueError(text)


def audit(index, source, out):
    data = source.read_bytes()
    verify(hashlib.sha256(data).hexdigest() == PIN, "Use the pinned public 258741 zhCN cards.json")
    records = json.loads(data)
    official = {(v["dbfId"], v["id"]): v for v in records}
    with index.open(encoding="utf-8-sig", newline="") as file:
        rows = csv.reader(file, delimiter="\t", quoting=csv.QUOTE_NONE)
        verify(next(rows) == ["arena-card-index-v1", "black-empire"], "wrong build or format")
        ids, numbers = {}, set()
        for num, key, cls, card_set, raw, label in rows:
            n, flag = int(num), int(raw)
            verify(n not in numbers and key not in ids, "duplicate " + key)
            if flag & (1 | 2 | 32 | 64 | 128 | 256):
                ref = official.get((n, key))
                verify(ref and ref.get("name") == label, "name or DBF mismatch " + key)
            verify(not (flag & 3) or (flag & 8 and flag & 32 and not flag & (64 | 256)), "admission " + key)
            ids[key] = (n, flag, label, cls)
            numbers.add(n)

    def with_flag(yes, no=0):
        return {key for key, (_, flags, _, _) in ids.items() if flags & yes and not flags & no}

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
    fixture = json.loads((ROOT / "tests/deck-codes/expected-260747.json").read_text(encoding="utf8"))["decks"]
    sample = []
    frequency = Counter()
    for d in fixture:
        rows = [(v["id"], v["count"]) for v in d["main"]]
        rows += [(v["id"], v.get("count", 1)) for b in d["sideboards"] for v in b["cards"]]
        missing = [(key, count) for key, count in rows if not ids[key][1] & (2 | 4)]
        frequency.update({key for key, count in missing})
        titles = "、".join(f"{ids[key][2]} ({key}) ×{count}" for key, count in missing)
        sample.append(f"| {d['key']} | {d['mainCopies']} | {d['sideboardCopies']} | "
                      f"{sum(count for key,count in missing)} | {titles or '卡表无缺项'} |")

    counts = Counter(official[ids[key][0], key]["set"] for key in collection)
    ready = Counter(official[ids[key][0], key]["set"] for key in playable)
    summary = [
        "# FreeHearthstone 狂野覆盖核对表", "",
        "适用资料为 37.2.0.258741。每个编号单独核对，名称按该版本简体中文资料读取。只统计玩家构筑范围。",
        "本表统计规则准入。没有逐张人工测试画面，也没有计算胜率。", "",
        "| 范围 | 数量 |", "| --- | ---: |",
        f"| 普通可收藏编号 | {len(collection):,} |", f"| 其中可进入狂野候选池 | {len(playable):,} |",
        f"| 其中仍需补齐效果或副牌规则 | {len(pending):,} |", f"| 标准候选池 | {len(standard):,} |",
        f"| 可识别的英雄身份，含 11 个基础英雄 | {len(portraits)} |",
        f"| 另识别的等效历史印刷编号，不重复发卡 | {len(prints)} |",
        f"| 存在实际差异的历史印刷编号，保留原码并拒绝自动替换 | {len(conflicts)} |",
        "", "职业、数量、符文、套牌规模、副牌归属、房间限制继续独立校验。全开档只在独立副本里显示全收藏。",
        "印刷版本存在差异的编号为 " + "、".join(sorted(conflicts)) + "。", "",
        "## 反馈套牌", "",
        "保留此前的 17 条记录，其中有一组重复。只列缺项，未收录的组件可能需要与套牌主牌一起实现。",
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


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("index", type=Path)
    parser.add_argument("source", type=Path)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    audit(args.index, args.source, args.output)
