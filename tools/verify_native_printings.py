"""Run one functional native-play fixture per official Wild printing, then verify every ID."""
import argparse
from concurrent.futures import ThreadPoolExecutor
import hashlib
import json
import os
from pathlib import Path
import subprocess

from constructed_ids import PIN


ROOT = Path(__file__).resolve().parents[1]


def expected_ids(path):
    raw = path.read_bytes()
    if hashlib.sha256(raw).hexdigest() != PIN:
        raise ValueError("Expected the pinned zhCN 258741 identity file")
    pairs = [(row["dbfId"], row["id"]) for row in json.loads(raw)
             if row.get("collectible") and row.get("set") not in ("HERO_SKINS", "VANILLA")
             and row["type"] in ("SPELL", "WEAPON", "HERO", "MINION", "LOCATION")]
    if len(pairs) != 7161 or len({k for k, _ in pairs}) != len(pairs) or len({k for _, k in pairs}) != len(pairs):
        raise ValueError("Inconsistent 258741 printing identities")
    return [key for _, key in sorted(pairs)]


def verify_shards(directory, ids, jobs):
    for i in range(jobs):
        stem = "plays" if jobs == 1 else f"plays.{i}-of-{jobs}"
        for suffix in ("fail", "skip"):
            if (directory / f"{stem}.{suffix}.txt").read_text(encoding="utf-8-sig").strip():
                raise ValueError(f"Native printing {suffix} in shard {i}")
        actual = (directory / f"{stem}.pass.txt").read_text(encoding="utf-8-sig").splitlines()
        expected = ids[i::jobs]
        if actual != expected:
            missing = sorted(set(expected) - set(actual))
            raise ValueError(f"Native printing shard {i} has extra, duplicated, missing or out-of-order IDs: {missing[:8]}")
    target = directory / "native-play-ids.txt"
    with target.open("x", encoding="ascii", newline="\n") as output:
        output.writelines(key + "\n" for key in ids)
    return target


def run(dll, names, directory, jobs):
    if jobs < 1 or jobs > 8:
        raise ValueError("Specify one to eight workers")
    ids = expected_ids(names)
    directory.mkdir(parents=True)
    env = dict(os.environ, FREE_TEST_PUBLIC_IDENTITIES=str(names), SOLOSTONE_TEST_CLIENT_BUILD="37.2.0.258741")
    # Each process has its own game and report files. No player data or online account is needed.
    def shard(i):
        with (directory / f"shard-{i}.log").open("xb") as output:
            result = subprocess.run(["dotnet", str(dll), "--wild-printings-sweep", str(directory / "plays"),
                                     str(i), str(jobs)], cwd=ROOT, env=env, stdout=output, stderr=subprocess.STDOUT,
                                    timeout=3600)
        return result.returncode

    with ThreadPoolExecutor(max_workers=jobs) as pool:
        statuses = list(pool.map(shard, range(jobs)))
    if any(statuses):
        raise RuntimeError(f"Native fixture failures by shard: {statuses}. Inspect the private test reports.")
    verify_shards(directory, ids, jobs)
    print(f"PASS 258741 native plays: {len(ids)} distinct printings, {jobs} shards, zero skips or failures")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("assembly", type=Path, help="local NativeMatchTests.dll built with client transport")
    parser.add_argument("names", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("--jobs", default=4, type=int)
    args = parser.parse_args()
    run(args.assembly.resolve(strict=True), args.names.resolve(strict=True), args.output.resolve(), args.jobs)
