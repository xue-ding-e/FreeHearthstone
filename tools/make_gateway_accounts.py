"""Provision a new private v1 account store for a self-hosted FreeHearthstone gateway."""
from __future__ import annotations

import argparse
import base64
import getpass
import hashlib
import json
import os
import re
import secrets
import sys
import tempfile
import unicodedata
import warnings
from pathlib import Path

ITERATIONS = 600_000
USERNAME = re.compile(r"[a-zA-Z0-9][a-zA-Z0-9_.@-]{0,63}")


def provision(output: Path, names: list[str], prompt=getpass.getpass) -> None:
    if not 1 <= len(names) <= 4096 or len(set(names)) != len(names) or not all(USERNAME.fullmatch(n) for n in names):
        raise ValueError("请输入不重复的平台账号名，长度为 1 到 64 个 ASCII 字符。")
    if not output.is_absolute() or not output.parent.is_dir() or output.parent.is_symlink():
        raise ValueError("请使用已存在的受保护目录和完整的目标路径。")
    if output.exists() or output.is_symlink():
        raise ValueError("文件已存在，请选择新文件，以保留原账号库。")
    accounts = []
    with warnings.catch_warnings():
        warnings.simplefilter("error", getpass.GetPassWarning)
        for index, username in enumerate(names, 1):
            value = prompt(f"第 {index} 个平台账号的密码（不要使用战网密码）> ")
            if not 15 <= len(value) <= 128 or any(unicodedata.category(c) in ("Cc", "Cs") for c in value):
                raise ValueError("密码需要 15 到 128 个字符，不能包含控制字符。")
            if value != prompt("请再次输入密码 > "):
                raise ValueError("两次输入不一致。")
            salt = secrets.token_bytes(16)
            digest = hashlib.pbkdf2_hmac("sha256", value.encode("utf-8"), salt, ITERATIONS, 32)
            del value
            accounts.append({
                "username": username,
                "salt": base64.b64encode(salt).decode("ascii"),
                "hash": base64.b64encode(digest).decode("ascii"),
                "iterations": ITERATIONS,
                "enabled": True,
            })
    # Exclusive creation, including the final name. A concurrent writer always wins safely.
    fd, temporary = tempfile.mkstemp(prefix=".fh-accounts-", dir=output.parent)
    try:
        with os.fdopen(fd, "w", encoding="utf-8", newline="\n") as stream:
            json.dump({"schema": 1, "algorithm": "pbkdf2-sha256", "accounts": accounts}, stream, indent=2)
            stream.write("\n")
            stream.flush()
            os.fsync(stream.fileno())
        if os.name == "nt":
            os.rename(temporary, output)  # Windows refuses an existing destination.
        else:
            os.link(temporary, output)
    finally:
        Path(temporary).unlink(missing_ok=True)


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--output", required=True, type=Path, help="私有目录中的新文件绝对路径")
    parser.add_argument("--username", required=True, action="append", help="每个账号分别指定一次")
    args = parser.parse_args()
    if not sys.stdin.isatty() or not sys.stderr.isatty():
        parser.error("请从交互式终端输入密码，不接受命令行或管道中的密码。")
    try:
        provision(args.output, args.username)
    except (EOFError, getpass.GetPassWarning, KeyboardInterrupt):
        raise SystemExit("未完成安全输入，已取消。") from None
    except ValueError as error:
        raise SystemExit(str(error)) from None
    except OSError:
        raise SystemExit("写入失败。请检查输出路径、权限和文件是否已经存在。") from None
    print(f"已创建 {len(args.username)} 个本地账号。服务器配置保持原状。")


if __name__ == "__main__":
    main()
