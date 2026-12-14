"""Decides whether a pull request only adds new boards and may merge without the owner.

Usage: board_only.py <base ref> <head ref>

Prints "boards" when new boards were added, "checked" when only the upstream marker of
the board run moved, and exits 1 with the reason otherwise. A change passes only when:
- it touches nothing but the board data, CHANGELOG.md, README.md and
  .github/upstream-boards-checked,
- CHANGELOG.md and README.md only gain lines,
- every board already in the data stays exactly as it was, and
- every added board names its boards by SMBIOS product name only (no model, so no
  code changes) and none of these names is in the data yet.
"""

import collections
import re
import subprocess
import sys

BOARDS = "LibreHardwareMonitorLib/Resources/SuperIOBoards.txt"
CHECKED = ".github/upstream-boards-checked"
APPEND_ONLY = {"CHANGELOG.md", "README.md"}


def git(*args):
    return subprocess.run(["git", *args], check=True, capture_output=True, text=True).stdout


def split(text):
    """Returns the lines before the first board and the boards, each as a tuple of lines."""
    preamble, blocks, current = [], [], None
    for line in text.replace("\r", "").split("\n"):
        if line.startswith("board\t"):
            current = [line]
            blocks.append(current)
        elif current is None:
            preamble.append(line)
        else:
            current.append(line)
    while blocks and blocks[-1][-1] == "":
        blocks[-1].pop()
    return preamble, [tuple(block) for block in blocks]


def normalize(name):
    name = name.strip().upper()
    if name.startswith("GA-"):
        name = name[3:]
    if name.endswith("-CF"):
        name = name[:-3]
    return name


def product_names(block):
    fields = block[0].split("\t")
    return fields[4].split(",") if len(fields) == 5 else []


def check_boards(base, head):
    """Returns the reason the board data change is not a pure addition, or None."""
    base_preamble, base_blocks = split(base)
    head_preamble, head_blocks = split(head)
    if base_preamble != head_preamble:
        return "the lines before the first board changed"

    added = collections.Counter(head_blocks)
    added.subtract(collections.Counter(base_blocks))
    if any(count < 0 for count in added.values()):
        return "a board that was in the data changed or was removed"

    known = {normalize(name.strip('"')) for block in base_blocks for name in product_names(block) if name.startswith('"')}
    new_blocks = [block for block, count in added.items() for _ in range(count)]
    if not new_blocks:
        return "no board was added"

    for block in new_blocks:
        names = product_names(block)
        if not names:
            return f"the board line is malformed: {block[0]}"
        for name in names:
            if len(name) < 3 or not (name.startswith('"') and name.endswith('"')):
                return f"{name} is a model, not a product name in quotes"
            if normalize(name.strip('"')) in known:
                return f"{name} is in the data already"
            known.add(normalize(name.strip('"')))
        for line in block[1:]:
            if not re.match(r"^[vtfc]\t", line):
                return f"a new board has a line that is not a sensor: {line!r}"
    return None


def main(base, head):
    files = git("diff", "--name-only", f"{base}...{head}").split()
    if not files:
        return "nothing changed", None

    for name in files:
        if name not in APPEND_ONLY | {BOARDS, CHECKED}:
            return f"{name} may not change", None

    append_only = sorted(APPEND_ONLY & set(files))
    for line in git("diff", "--numstat", f"{base}...{head}", "--", *append_only).splitlines() if append_only else []:
        added, removed, name = line.split("\t")
        if removed != "0":
            return f"{name} lost lines", None

    if CHECKED in files and not re.fullmatch(r"[0-9a-f]{40}\n?", git("show", f"{head}:{CHECKED}")):
        return f"{CHECKED} must hold one commit hash", None

    if BOARDS not in files:
        return None, "checked"

    merge_base = git("merge-base", base, head).strip()
    reason = check_boards(git("show", f"{merge_base}:{BOARDS}"), git("show", f"{head}:{BOARDS}"))
    return (reason, None) if reason else (None, "boards")


if __name__ == "__main__":
    reason, kind = main(sys.argv[1], sys.argv[2])
    if reason:
        print(f"Needs the owner: {reason}.")
        sys.exit(1)
    print(kind)
