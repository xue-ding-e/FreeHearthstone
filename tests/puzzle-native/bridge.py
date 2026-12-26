"""Exercise the Windows workshop process and the client-free plugin opening path together."""
import argparse
import base64
import json
from pathlib import Path
import subprocess
import tempfile


def run(tool, assembly, *args, lines=None):
    reply = subprocess.run([tool, str(assembly), *args], input=lines, encoding="utf-8",
                           stdout=subprocess.PIPE, check=True, timeout=90)
    return reply.stdout.splitlines()


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("workshop", type=Path)
    parser.add_argument("native", type=Path)
    parser.add_argument("--dotnet", default="dotnet")
    args = parser.parse_args()
    def request(commands):
        return run(args.dotnet, args.workshop, "--workshop", lines="\n".join(commands) + "\n")

    items = json.loads(request(["list"])[0].split("\t", 1)[1])["items"]
    assert len(items) == 14
    commands = []
    for index, item in enumerate(items):
        commands.extend(["open\t" + item["key"], "game\t" + str(index), "game\t" + str(index + 1)])
    commands.extend(["edit\t1\t25\t5\t1", f"game\t{len(items)}", f"game\t{len(items)+1}"])
    replies = request(commands)
    assert len(replies) == len(commands)
    with tempfile.TemporaryDirectory(prefix="fh-puzzles-") as stage:
        for i in range(len(items) + 1):
            view, stale, offer = replies[i * 3:i * 3 + 3]
            assert view.startswith("view\t") and stale == "error\tstale_puzzle"
            assert offer.startswith("game\t")
            payload = base64.b64decode(offer.split("\t")[1], validate=True)
            assert 0 < len(payload) <= 32768
            spec = json.loads(payload)
            assert spec["schema"] == "fh.puzzle/1" and "path" not in spec
            if i < len(items):
                assert spec["title"] == items[i]["title"]
            else:
                assert spec["one"]["health"] == 25 and spec["one"]["mana"] == 5
            Path(stage, f"{i}.json").write_bytes(payload)
        output = run(args.dotnet, args.native, "--workshop-documents", stage)
        assert output[-1] == f"PASS workshop native openings {len(items)+1}", output[-1:]
        print(f"PASS workshop -> native: {len(items)} bundled puzzles, 1 edited opening, {len(items)+1} stale selections refused")


if __name__ == "__main__":
    main()
