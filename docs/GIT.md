# Git guidelines

How this community fork names branches and commits and reviews changes to `main`. Pull requests are welcome
([CONTRIBUTING.md](../.github/CONTRIBUTING.md)).

## Branches

| Branch | For | Starts from | Ends in |
|---|---|---|---|
| `main` | The sole long-lived branch, advanced by fast-forward after review and CI | | |
| `feature/<name>` | New behaviour, e.g. `feature/arena-mode` | `main` | `main` |
| `fix/<name>` | A bug fix, e.g. `fix/legend-rank-count` | `main` | `main` |
| `release/<version>` | Getting a release ready: version, notes, signed manifest, e.g. `release/0.1.1` | `main` | `main`, tagged `platform-v<version>` |

- Names are lowercase, with hyphens between words.
- Use one temporary branch per topic. Remove it locally and on both mirrors after checking for unaccounted work and verifying the accepted commit on both remotes.
- Releases use `platform-v<version>`. The optional notifier checks only this fork. It never silently installs a download.
- Outside contributors work on a branch in their own fork. Maintainers branch in the main repository.

## Pull requests and linear history

- Prepare changes on a topic branch and open a pull request for review. Do not use `git merge`
  or create merge commits. Never force-push or rewrite published history or release tags.
- Both `tests` (`python3 tests/run.py --ci`) and `scan` must pass for the exact candidate before promotion.
- `scan` runs `tools/release_scan.py` with the public rules in `tools/release_scan.public.json` over the whole tree and over
  every new commit's message and the files it adds. It looks for Blizzard files and libraries, media outside the allowed
  list, decompiled code, encoded blobs, personal data and email addresses, and wording the project does not use (for
  example offers of payment). Run it locally before you push:
  `python3 tools/release_scan.py --source . --skip-git --allow-no-private-config --strict --trust-public-rules --public-rules tools/release_scan.public.json`.
  A waiver for a real hit goes in the rules file, with a reason, and the owner reviews it.
- Use the trusted scanner and rules for review. Run [LAN CI](LAN-CI.md) in the isolated build environment.
  Review changes to release tooling and privacy rules with the owners listed in [CODEOWNERS](../.github/CODEOWNERS).
- After review, fetch both mirrors. Each new commit must have exactly one parent. Advance the
  default branch only by fast-forward to the tested tip. If either remote advanced, build a new
  linear candidate on the current base and repeat the checks before publishing.
- Commit under one identity per person, with an email that person is happy to have public.

## Commits

```text
<type>: <change>; <change>; <change>

Optional: why, when a change isn't obvious from the diff.
```

| Type | For |
|---|---|
| `feat` | New behaviour |
| `fix` | A bug fix |
| `docs` | Documentation only |
| `release` | Version, manifest, release notes |

Examples:

```text
feat: Arena draft screen; 3-card picks; run rewards
fix: Legend rank counts every NPC with a Legend medal; rank text no longer overlaps
release: 0.1.1

The manifest seq goes to 2; 0.1.0 installs pick the update up on their next launch.
```

- The subject line is short, in the present tense, with no full stop at the end.
- Separate several changes with `;`. If it no longer fits on one line, split it into more commits.
- A body is optional. Write one only when the reason for the change would surprise a reader.

For example:

```text
fix: Legend rank counts every NPC with a Legend medal
```
