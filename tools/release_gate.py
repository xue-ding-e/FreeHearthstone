"""Read-only FreeHearthstone release gates. Never upload, sign, or modify a ref."""
import argparse
import base64
import hashlib
import json
import re
import stat
import subprocess
import tarfile
import zipfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
PORTABLE = "FreeHearthstone-Portable.exe"
SETUP = "FreeHearthstone-Setup.exe"
ZIP = "FreeHearthstone-Windows-x64.zip"
CHANNEL = "windows-x64.txt"
ASSETS = (PORTABLE, SETUP, ZIP, "SHA256SUMS.txt", "BUILD.json", CHANNEL)
GATEWAY = {"SoloStone.PlayerGateway.dll", "SoloStone.Server.Protocol.dll",
           "SoloStone.PlayerGateway.deps.json", "SoloStone.PlayerGateway.runtimeconfig.json"}
SUITES = {"installer-python", "client-setup", "community-puzzles", "player-downloads",
          "puzzle-native", "play-settings-save", "collection-settings", "server-core",
          "server-protocol", "server-rules", "server-integration", "fx-harmony"}


def require(ok, reason):
    if not ok:
        raise ValueError(reason)


def regular(path):
    attrs = path.lstat()
    require(stat.S_ISREG(attrs.st_mode) and not getattr(attrs, "st_file_attributes", 0) & 1024,
            "Link or non-file: " + path.name)
    return path


def digest(path):
    h = hashlib.sha256()
    with regular(path).open("rb") as stream:
        for block in iter(lambda: stream.read(1048576), b""):
            h.update(block)
    return h.hexdigest()


def load(path):
    def unique(items):
        obj = dict(items)
        require(len(obj) == len(items), "Duplicate JSON key")
        return obj
    return json.loads(regular(path).read_text(encoding="utf-8-sig"), object_pairs_hook=unique)


def git(repo, *args):
    return subprocess.check_output(["git", "-C", str(repo), *args])


def check_log(log):
    require(re.search(r"^SDK 10\.0\.402 / interfaces lo / uid [1-9]\d*$", log, re.M),
            "Expected the pinned offline non-root worker")
    require(not re.search(r"^(?:FAIL|SKIP|ERROR|Unhandled exception)\b", log, re.M), "Failed or skipped job")
    runs = re.findall(r"^(\d+) of (\d+) suites passed, (\d+) skipped$", log, re.M)
    require(runs == [(str(len(SUITES)), str(len(SUITES)), "0")], "Missing complete suite summary")
    passed = re.findall(r"^PASS\s+([\w-]+)\s+\(\d+(?:\.\d+)?s\)$", log, re.M)
    require(set(passed) == SUITES and len(passed) == len(SUITES), "Wrong suite set")
    totals = re.findall(r"^PASS (\d+) community checks$", log, re.M)
    require(len(totals) == 1 and int(totals[0]) >= 175, "Missing current historical regression coverage")
    for marker in ("PASS release gate safeguards",
                   "PASS FreeHearthstone isolated tests and Linux gateway"):
        require(log.splitlines().count(marker) == 1, "Missing job marker " + marker)


def validate_job(repo, revision, job):
    require(re.fullmatch("[0-9a-f]{40}", revision), "Full commit required")
    record = load(job / "intent.json")
    tree = git(repo, "rev-parse", "--verify", revision + "^{tree}").decode().strip()
    source = regular(job / "source.tgz")
    identity = [revision, tree, digest(source)]
    require([record[k] for k in ("commit", "tree", "sha256")] == identity, "Stale CI receipt")
    script = git(repo, "show", revision + ":.ci/fh-offline-check.sh")
    require(record["inside"] == hashlib.sha256(script).hexdigest() == digest(job / "inside.sh"),
            "Worker script differs from tagged source")
    # Archive bytes are derived independently from the local reviewed commit.
    require(hashlib.sha256(git(repo, "archive", "--format=tar.gz", revision)).hexdigest() == identity[2],
            "CI archive does not belong to this commit")
    with tarfile.open(source, "r:gz") as archive:
        require(archive.pax_headers.get("comment") == revision, "Missing source identity")
    proof = job / "review"
    launch = regular(proof / "launch").read_text().split()
    end = regular(proof / "finished").read_text().split()
    require(len(launch) == 4 and launch[:3] == identity, "Mismatched launch receipt")
    require(len(end) == 2 and end[0] == "0" and end[1] >= launch[3], "CI did not finish successfully")
    check_log(regular(proof / "log").read_text(encoding="utf8"))
    output = proof / "output"
    require({f.name for f in output.iterdir()} == GATEWAY | {"hashes.txt"}, "Unexpected job outputs")
    verified = {}
    for line in regular(output / "hashes.txt").read_text().splitlines():
        sha, name = line.split()
        require(name in GATEWAY and name not in verified and digest(output / name) == sha,
                "Gateway output mismatch")
        verified[name] = sha
    require(set(verified) == GATEWAY, "Missing gateway binary")
    return dict(commit=revision, tree=tree, archive=identity[2], gateway=verified, finished=end[1])


def channel(data, tag, size, sha):
    from cryptography.hazmat.primitives import hashes
    from cryptography.hazmat.primitives.asymmetric import padding, rsa
    require(re.fullmatch(r"platform-v\d+\.\d+\.\d+(?:-preview\.[1-9]\d*)?", tag), "Invalid tag")
    body = f"FreeHearthstone/windows-x64/1\n{tag}\n{size}\n{sha}\n".encode("ascii")
    require(data.startswith(body) and data.endswith(b"\n") and data.count(b"\n") == 5, "Wrong channel")
    key_source = (ROOT / "installer/SoloStone.ClientSetup/SignedUpdates.cs").read_text(encoding="utf8")
    modulus = re.search(r'private const string Modulus = "([^"]+)"', key_source).group(1)
    key = rsa.RSAPublicNumbers(65537, int.from_bytes(base64.b64decode(modulus, validate=True), "big")).public_key()
    require(key.key_size == 3072, "Unexpected signing identity")
    key.verify(base64.b64decode(data[len(body):-1], validate=True), body, padding.PKCS1v15(), hashes.SHA256())


def check_presets(data):
    require(data == b"[]", "Public releases must have an empty server list")


def validate_delivery(directory, revision, tag):
    require(re.fullmatch("[0-9a-f]{40}", revision), "Full commit required")
    require(set(p.name for p in directory.iterdir()) == set(ASSETS), "Expected exactly six release assets")
    files = {k: dict(bytes=regular(directory / k).stat().st_size, sha256=digest(directory / k)) for k in ASSETS}
    meta = load(directory / "BUILD.json")
    require(meta["source"] == revision and meta["version"] == tag and meta["archive"] == ZIP and
            {k: meta[k] for k in ("bytes", "sha256")} == files[ZIP], "Mixed version or build")
    channel((directory / CHANNEL).read_bytes(), tag, meta["bytes"], meta["sha256"])
    sums = (directory / "SHA256SUMS.txt").read_text(encoding="ascii").splitlines()
    require(sorted(sums) == sorted(files[k]["sha256"] + "  " + k for k in (ZIP, PORTABLE, SETUP)),
            "Checksum list mismatch")
    with zipfile.ZipFile(directory / ZIP) as archive:
        names = archive.namelist()
        require(set(names) == set(meta["members"]) and len({p.casefold() for p in names}) == len(names)
                and {"FreeHearthstone.exe", "fh.exe", "FreeHearthstone.servers.json", "licenses/NOTICE"} <= set(names),
                "Missing or duplicate Windows member")
        for item in archive.infolist():
            name = item.filename
            require(not name.startswith("/") and not set(name.split("/")) & {"", ".", ".."}
                    and "\\" not in name and ":" not in name and item.file_size <= 512 * 1024**2, "Invalid ZIP entry")
            data = archive.read(item)
            if name == "FreeHearthstone.servers.json":
                check_presets(data)
            require(meta["members"][name] == dict(bytes=len(data), sha256=hashlib.sha256(data).hexdigest()),
                    "ZIP member digest mismatch")
    receipt = (directory / CHANNEL).read_bytes()
    payload = (directory / ZIP).read_bytes()
    for name in (PORTABLE, SETUP):
        binary = (directory / name).read_bytes()
        require(binary.startswith(b"MZ") and binary.count(receipt) == binary.count(payload) == 1,
                "Wrong embedded ZIP or channel in " + name)
    return files


def validate_assets(items, expected, site):
    seen = set()
    for asset in items:
        name = asset["name"]
        require(name in expected and name not in seen, "Unexpected or duplicate remote asset")
        seen.add(name)
        if site == "github":
            require(asset.get("state") == "uploaded", "Incomplete GitHub upload")
            fingerprint = asset.get("digest") or ""
            require(fingerprint.startswith("sha256:"), "Missing GitHub SHA-256")
            fingerprint = fingerprint[7:]
        else:
            require(site == "cnb" and asset.get("hash_algo") == "sha256", "Invalid CNB hash")
            fingerprint = asset["hash_value"]
        require(expected[name] == {"bytes": int(asset["size"]), "sha256": fingerprint},
                "Remote asset mismatch for " + name)
    return seen


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    sub = parser.add_subparsers(dest="action", required=True)
    job = sub.add_parser("ci")
    job.add_argument("--job", type=Path, required=True)
    job.add_argument("--repo", type=Path, default=ROOT)
    bundle = sub.add_parser("delivery")
    bundle.add_argument("--directory", type=Path, required=True)
    bundle.add_argument("--tag", required=True)
    for cmd in (job, bundle):
        cmd.add_argument("--revision", required=True)
    args = parser.parse_args()
    result = (validate_job(args.repo, args.revision, args.job) if args.action == "ci" else
              validate_delivery(args.directory, args.revision, args.tag))
    print(json.dumps(result, sort_keys=True))


if __name__ == "__main__":
    main()
