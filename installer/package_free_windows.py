"""Assemble a Windows candidate from the reviewed output of Build-FreeHearthstone."""
import argparse
import hashlib
import json
from pathlib import Path
import re
import stat
import subprocess
import zipfile


ROOT = Path(__file__).resolve().parents[1]
ARCHIVE = "FreeHearthstone-Windows-x64.zip"
PROGRAMS = ("FreeHearthstone.exe", "fh.exe", "FreeHearthstone.servers.json")
REPORTS = ("狂野覆盖核对表.md", "狂野待支持清单.tsv")
GUIDES = {
    "00-玩家完整指引.md": "docs/free/PLAY.md",
    "01-交给对方AI.md": "docs/free/AGENT.md",
    "02-谜题格式.md": "docs/free/PUZZLES.md",
    "skills/freehearthstone/SKILL.md": "community/skills/freehearthstone/SKILL.md",
    "skills/freehearthstone/agents/openai.yaml": "community/skills/freehearthstone/agents/openai.yaml",
    "licenses/NOTICE": "NOTICE",
    "licenses/LICENSE": "LICENSE",
    "licenses/LICENSE-ADDITIONAL-PERMISSION.md": "LICENSE-ADDITIONAL-PERMISSION.md",
    "licenses/Rune.md": "arena/NOTICES.md",
}


def check(ok, message):
    if not ok:
        raise ValueError(message)


def sha(data):
    return hashlib.sha256(data).hexdigest()


def git(*args):
    return subprocess.check_output(["git", "-C", str(ROOT), *args])


def release_sources(revision):
    # Documentation and examples come from exactly the build commit, never a checkout
    # containing local design files, custom puzzles, deployment notes or player data.
    check(re.fullmatch("[0-9a-f]{40}", revision) and git("rev-parse", "HEAD").decode().strip() == revision,
          "Build and distribution source revisions must match")
    sources = dict(GUIDES)
    for path in git("ls-tree", "-rz", "--name-only", revision, "--", "LICENSES", "community/examples").decode().split("\0"):
        if re.fullmatch(r"community/examples/[a-zA-Z0-9_-]+\.json", path):
            sources["examples/" + Path(path).name] = path
        if re.fullmatch(r"LICENSES/[a-zA-Z0-9_.-]+\.txt", path):
            sources["licenses/" + Path(path).name] = path
    result = {name: git("show", revision + ":" + path) for name, path in sources.items()}
    # Retain the same member names accepted by the previous signed updater.
    guide = "00-玩家完整指引.md"
    online = f"https://github.com/xue-ding-e/FreeHearthstone/blob/{revision}/server/examples/arena/"
    events = git("show", revision + ":docs/free/TOURNAMENT.md").decode("utf-8")
    result[guide] = (result[guide].decode("utf-8").replace("(TOURNAMENT.md)", "(#赛事操作与权限)") +
        "\n\n## 赛事操作与权限\n\n" + events.replace("../../server/examples/arena/", online)).encode("utf-8")
    return result


def regular(path, folder=False):
    info = path.lstat()
    check(not getattr(info, "st_file_attributes", 0) & stat.FILE_ATTRIBUTE_REPARSE_POINT and
          (stat.S_ISDIR(info.st_mode) if folder else stat.S_ISREG(info.st_mode)), "Unexpected link or file type: " + path.name)
    return path


def members(stage, version, revision, sources):
    pins = json.loads(regular(stage / "pins.json").read_text(encoding="utf-8-sig"))
    info = json.loads(regular(stage / "tool-info.json").read_text(encoding="utf-8-sig"))["result"]
    check(pins["source_revision"] == revision and pins["version"] == version and
          pins["tag"] == "runtime-v" + version and info["version"] == "platform-v" + version and
          info["product"] == "FreeHearthstone", "Mixed build or version")
    check(sum(name.startswith("examples/") for name in sources) == info["puzzles"] and info["puzzles"] >= 8,
          "Bundled puzzle catalog mismatch")
    output = regular(stage / "windows-x64", True)
    check({p.name for p in output.iterdir()} == set(PROGRAMS), "Unexpected Windows program or missing release file")
    files = {name: regular(output / name).read_bytes() for name in PROGRAMS}
    settings = json.loads(files["FreeHearthstone.servers.json"])
    check(isinstance(settings, list) and len(settings) <= 16 and
          all(isinstance(item, dict) and set(item) == {"address", "mode", "boardPublicKey"} and
              item["mode"] == "gateway" and re.fullmatch(r"[a-z0-9.-]{4,253}(:[0-9]{1,5})?", item["address"]) and
              re.fullmatch("[A-Za-z0-9+/]{122}==", item["boardPublicKey"]) for item in settings),
          "Unexpected preset data")
    report = regular(stage / "coverage", True)
    for name in REPORTS:
        files["coverage/" + name] = regular(report / name).read_bytes()
    check(len(files["coverage/" + REPORTS[1]].decode("utf-8-sig").splitlines()) == 1, "Unresolved Wild coverage")
    check(sha(regular(stage / "catalog.tsv").read_bytes()) in files["coverage/" + REPORTS[0]].decode("utf-8"),
          "Coverage belongs to a different index")
    return {**files, **sources}


def write_zip(path, files):
    check(len({name.casefold() for name in files}) == len(files), "Duplicate Windows file names")
    with zipfile.ZipFile(path, "x") as archive:
        for name, data in sorted(files.items()):
            item = zipfile.ZipInfo(name, (2000, 1, 1, 0, 0, 0))
            item.create_system = 3
            item.external_attr = 0o100644 << 16
            archive.writestr(item, data, compress_type=zipfile.ZIP_DEFLATED, compresslevel=6)
    with zipfile.ZipFile(path) as archive:
        check(archive.namelist() == sorted(files) and all(archive.read(key) == data for key, data in files.items()),
              "Distribution archive failed read-back")


def package(stage, version, revision):
    stage = regular(stage, True).resolve()
    check(not stage.is_relative_to(ROOT), "Use the private build directory outside the source tree")
    files = members(stage, version, revision, release_sources(revision))
    dest = stage / "delivery"
    dest.mkdir()
    archive = dest / ARCHIVE
    write_zip(archive, files)
    receipt = {
        "version": "platform-v" + version, "source": revision, "archive": ARCHIVE,
        "bytes": archive.stat().st_size, "sha256": sha(archive.read_bytes()),
        "members": {k: {"sha256": sha(v), "bytes": len(v)} for k, v in sorted(files.items())},
    }
    (dest / "BUILD.json").write_text(json.dumps(receipt, ensure_ascii=False, indent=2) + "\n", encoding="utf-8", newline="\n")
    print("Verified", ARCHIVE, len(files), "members", receipt["sha256"])


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("stage", type=Path)
    parser.add_argument("version")
    parser.add_argument("revision")
    arguments = parser.parse_args()
    package(arguments.stage, arguments.version, arguments.revision)
