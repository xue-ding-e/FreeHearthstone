"""Exercise fh.exe and MCP against the same running offline practice client.

Run explicitly with a disposable save at Home. This test does not start a
game, dismiss consent, open an online session, or interact with another match.
"""
import argparse
import json
import queue
import subprocess
import threading
import time
from pathlib import Path


class Live:
    def __init__(self, cli):
        self.cli = cli
        self.messages = queue.Queue()
        self.process = subprocess.Popen([cli, "mcp"], text=True, encoding="utf-8",
                                        stdin=subprocess.PIPE, stdout=subprocess.PIPE)
        self.sequence = 0
        threading.Thread(target=self._read, daemon=True).start()

    def _read(self):
        for data in self.process.stdout:
            self.messages.put(data)
        self.messages.put(None)

    def _rpc(self, method, params, notify=False):
        self.sequence += 1
        msg = {"jsonrpc": "2.0", "method": method, "params": params}
        if not notify:
            msg["id"] = self.sequence
        self.process.stdin.write(json.dumps(msg) + "\n")
        self.process.stdin.flush()
        if notify:
            return
        raw = self.messages.get(timeout=100)
        if not raw:
            raise RuntimeError("MCP closed before returning a result")
        row = json.loads(raw)
        assert row.get("id") == self.sequence and "result" in row, row.get("error")
        return row["result"]

    def __enter__(self):
        self._rpc("initialize", {"protocolVersion": "2025-11-25", "capabilities": {},
                                  "clientInfo": {"name": "fh-live-check", "version": "1"}})
        self._rpc("notifications/initialized", {}, True)
        return self

    def __exit__(self, *args):
        self.process.stdin.close()
        assert self.process.wait(timeout=20) == 0

    def command(self, *args):
        result = subprocess.run([self.cli, "live", *map(str, args)], timeout=100,
                                text=True, encoding="utf-8", capture_output=True)
        reply = json.loads(result.stdout)
        assert result.returncode == 0 and reply["ok"], reply.get("error")
        return reply["result"]

    def call(self, name, args=None, error=None):
        msg = self._rpc("tools/call", {"name": name, "arguments": args or {}})
        row = msg["structuredContent"]
        assert bool(msg["isError"]) == bool(error) and row.get("error") == error, row.get("error")
        return row.get("result")

    def wait(self, check, timeout=60):
        until = time.monotonic() + timeout
        while time.monotonic() < until:
            view = self.call("game_puzzle_status")
            if check(view):
                return view
            time.sleep(.35)
        raise RuntimeError("unexpected state " + str((view["scene"], view["status"], view["steps"])))

    def act(self, view, card, target=0):
        index = next(i for i, opt in enumerate(view["options"])
                     if (opt["card"] or opt["kind"]) == card and opt["target"] == target)
        data = {"action": "act", "revision": view["revision"], "option": index}
        assert self.call("game_puzzle_action", data)["status"] == "submitted"
        self.call("game_puzzle_action", data, error="stale_puzzle_view")


def run(test):
    home = test.command("status")
    assert home["home"] and home["scene"] == "HUB" and not home["library"], "start at an idle Home"
    assert len(home["entries"]) >= 14
    assert test.call("game_puzzle_status")["revision"] == home["revision"]
    assert test.command("open", home["revision"])["status"] == "submitted"
    selection = test.wait(lambda s: s["library"])
    assert test.command("start", selection["revision"], "01-sunrise")["status"] == "submitted"

    def ready(key, count):
        view = test.wait(lambda s: s["entry"] == key and s["steps"] == count and s["ready"])
        assert view["input"] and view["plane"] and view["presented"] and not view["intro"]
        assert view["packet"] == view["expected_packet"] and not view["mulligan"]
        return view

    opening = ready("01-sunrise", 0)
    assert {c["card"] for c in opening["hand"]} == {"DMF_058", "CS2_008"}
    test.act(opening, "DMF_058")
    one = ready("01-sunrise", 1)
    assert one["undo"] and one["mana"] == 0
    assert test.command("undo", one["revision"])["status"] == "submitted"
    restored = ready("01-sunrise", 0)
    assert restored["mana"] == 2 and restored["enemy_health"] == 2
    test.act(restored, "DMF_058")
    one = ready("01-sunrise", 1)
    test.act(one, "CS2_008", one["enemy_hero"])
    solved = test.wait(lambda s: s["status"] == "solved")
    assert solved["enemy_health"] <= 0
    print("PASS live opening, undo, stale revision, targeted lethal")
    assert test.command("next", solved["revision"])["status"] == "submitted"
    clear = ready("02-empty", 0)
    assert clear["enemy_board"]
    assert test.command("exit", clear["revision"])["status"] == "submitted"
    home = test.wait(lambda s: s["home"] and not s["library"])
    assert test.command("start", home["revision"], "11-frost")["status"] == "submitted"
    first = ready("11-frost", 0)
    test.act(first, "end_turn")
    failed = test.wait(lambda s: s["status"] == "failed")
    assert test.command("restart", failed["revision"])["status"] == "submitted"
    test.act(ready("11-frost", 0), "CS2_026")
    test.act(ready("11-frost", 1), "end_turn")
    second = ready("11-frost", 2)
    assert second["turn"] == 3 and len(second["enemy_board"]) == 1
    test.act(second, "CS2_029", second["enemy_board"][0]["id"])
    test.act(ready("11-frost", 3), "end_turn")
    survived = test.wait(lambda s: s["status"] == "solved")
    assert survived["health"] >= 3
    assert test.command("exit", survived["revision"])["status"] == "submitted"
    test.wait(lambda s: s["home"] and s["scene"] == "HUB" and not s["library"])
    print("PASS live next, survival failure, retry, two attack turns, exit")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("fh", type=Path)
    with Live(parser.parse_args().fh.resolve(strict=True)) as session:
        run(session)
