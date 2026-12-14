"""Checks and prepares pull requests of the board run.

board_only.py check <base> <head>
    Prints "boards" when the change only adds new boards, "checked" when it only moves
    .github/upstream-boards-checked, and exits 1 with the reason otherwise. A change passes
    only when:
    - it modifies nothing but the board data, CHANGELOG.md, README.md and the marker,
      without adding, removing or renaming files, and no changed file holds a carriage return;
    - every board already in the data stays exactly as it was, and every added board names
      its boards by SMBIOS product name only (no model, so no code changes), none of them
      known yet;
    - CHANGELOG.md and README.md only gain the lines that "prepare" writes, in the
      Unreleased section and in the list of differences from upstream.

board_only.py prepare <sources.json> <upstream commit> <upstream added lines>
    Takes the board data in the working tree, checks that every product and sensor name of
    its new boards appears in quotes in the lines upstream added, writes the CHANGELOG.md and
    README.md lines for the new boards and the marker, and prints the commit title.
    sources.json maps every new product name to {"pr": <upstream pull request number>,
    "author": "<GitHub login>"}; the workflow looks both up on GitHub.
"""

import collections
import difflib
import json
import re
import subprocess
import sys

BOARDS = "LibreHardwareMonitorLib/Resources/SuperIOBoards.txt"
CHECKED = ".github/upstream-boards-checked"
CHANGELOG = "CHANGELOG.md"
README = "README.md"
UPSTREAM_PULL = "https://github.com/LibreHardwareMonitor/LibreHardwareMonitor/pull/"
NAME = r'[A-Za-z0-9 ._/+()#&-]+'
CHANGELOG_LINE = re.compile(rf"^- Sensor names for the ({NAME}) board, ported from upstream pull request (\d+)\.$")
README_ROW = re.compile(rf"^\| Support the ({NAME}) \| \[(\d+)\]\({re.escape(UPSTREAM_PULL)}(\d+)\) \| ([A-Za-z0-9-]+) \|$")


def git(*args):
    # Bytes, so a carriage return stays visible to the checks.
    return subprocess.run(["git", *args], check=True, capture_output=True).stdout.decode("utf-8")


def split(text):
    """Returns the lines before the first board and the boards, each as a tuple of lines."""
    preamble, blocks, current = [], [], None
    for line in text.split("\n"):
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


def added_boards(base, head):
    """Returns the boards that head adds to base, or the reason it does more than that."""
    if "\r" in base or "\r" in head:
        return None, "the board data holds a carriage return"
    base_preamble, base_blocks = split(base)
    head_preamble, head_blocks = split(head)
    if base_preamble != head_preamble:
        return None, "the lines before the first board changed"

    added = collections.Counter(head_blocks)
    added.subtract(collections.Counter(base_blocks))
    if any(count < 0 for count in added.values()):
        return None, "a board that was in the data changed or was removed"

    known = {normalize(name.strip('"')) for block in base_blocks for name in product_names(block) if name.startswith('"')}
    new_blocks = [block for block, count in added.items() for _ in range(count)]
    names = []
    for block in new_blocks:
        fields = product_names(block)
        if not fields:
            return None, "a new board line is malformed"
        for field in fields:
            if len(field) < 3 or not (field.startswith('"') and field.endswith('"')):
                return None, "a new board names a model instead of a product name in quotes"
            name = field[1:-1]
            if not re.fullmatch(NAME, name):
                return None, "a new product name has characters a product name does not need"
            if normalize(name) in known:
                return None, "a new product name is in the data already"
            known.add(normalize(name))
            names.append(name)
        for line in block[1:]:
            if not re.match(r"^[vtfc]\t", line):
                return None, "a new board has a line that is not a sensor"
    return names, None


def check_boards(base, head):
    """Returns the reason the board data change is not a pure addition of boards, or None."""
    names, reason = added_boards(base, head)
    return reason or (None if names else "no board was added")


def section(lines, heading):
    """Returns the range of lines from a heading to the next heading of the same level."""
    level = heading.split(" ")[0] + " "
    start = lines.index(heading)
    end = next((i for i in range(start + 1, len(lines)) if lines[i].startswith(level)), len(lines))
    return start + 1, end


def inserted(base, head):
    """Returns the lines head inserts into base with their index in head, or None when it changes others."""
    base_lines, head_lines = base.split("\n"), head.split("\n")
    result = []
    for tag, i1, i2, j1, j2 in difflib.SequenceMatcher(None, base_lines, head_lines, autojunk=False).get_opcodes():
        if tag == "insert":
            result.extend((j, head_lines[j]) for j in range(j1, j2))
        elif tag != "equal":
            return None
    return result


def check_text(name, base, head, names):
    """Returns the reason the lines added to CHANGELOG.md or README.md are not the ones prepare writes, or None."""
    if "\r" in head:
        return f"{name} holds a carriage return"
    lines = inserted(base, head)
    if lines is None:
        return f"{name} changed lines it should only gain"
    head_lines = head.split("\n")
    if name == CHANGELOG:
        start, end = section(head_lines, "## Unreleased")
        for index, line in lines:
            match = CHANGELOG_LINE.match(line)
            if not start <= index < end or not (line in ("", "### Added") or match and match.group(1) in names):
                return f"{name} gained a line that does not belong there"
    else:
        start, end = section(head_lines, "## 🔀 Differences from upstream")
        for index, line in lines:
            match = README_ROW.match(line)
            if not start <= index < end or not match or match.group(1) not in names or match.group(2) != match.group(3):
                return f"{name} gained a line that does not belong there"
    return None


def changed_files(base, head):
    entries = git("diff", "--name-status", "-z", "--no-renames", f"{base}...{head}").split("\0")
    return list(zip(entries[0::2], entries[1::2]))


def main(base, head):
    files = changed_files(base, head)
    if not files:
        return "nothing changed", None
    for status, name in files:
        if status != "M" or name not in (BOARDS, CHECKED, CHANGELOG, README):
            return "a file other than the board data, CHANGELOG.md, README.md and the marker changed, or a file was added, removed or renamed", None
    names = {name for _, name in files}

    merge_base = git("merge-base", base, head).strip()
    show = lambda ref, path: git("show", f"{ref}:{path}")

    if CHECKED in names and not re.fullmatch(r"[0-9a-f]{40}\n", show(head, CHECKED)):
        return f"{CHECKED} must hold one commit hash", None

    boards = []
    if BOARDS in names:
        boards, reason = added_boards(show(merge_base, BOARDS), show(head, BOARDS))
        if reason or not boards:
            return reason or "no board was added", None
    for name in (CHANGELOG, README):
        if name in names:
            reason = check_text(name, show(merge_base, name), show(head, name), set(boards))
            if reason:
                return reason, None
    return None, "boards" if boards else "checked"


def from_upstream(base, head, upstream_added):
    """Returns the reason a new board holds a product or sensor name that upstream did not add, or None."""
    _, base_blocks = split(base)
    _, head_blocks = split(head)
    added = collections.Counter(head_blocks)
    added.subtract(collections.Counter(base_blocks))
    for block, count in added.items():
        if count <= 0:
            continue
        names = [field[1:-1] for field in product_names(block)]
        names += [line.split("\t")[1] for line in block[1:] if len(line.split("\t")) > 1]
        for name in names:
            if f'"{name}"' not in upstream_added:
                return "a new board holds a name that upstream did not add"
    return None


def prepare(sources_json, upstream, upstream_added_path):
    if not re.fullmatch(r"[0-9a-f]{40}", upstream):
        sys.exit("The upstream commit must be a full hash.")
    with open(BOARDS, encoding="utf-8", newline="") as file:
        head = file.read()
    base = git("show", f"HEAD:{BOARDS}")
    names, reason = added_boards(base, head)
    if not reason and names:
        with open(upstream_added_path, encoding="utf-8", newline="") as file:
            reason = from_upstream(base, head, file.read())
    if reason:
        sys.exit(f"Needs the owner: {reason}.")

    sources = {}
    if names:
        with open(sources_json, encoding="utf-8") as file:
            data = json.load(file)
        for name in names:
            entry = data.get(name) if isinstance(data, dict) else None
            if not (isinstance(entry, dict) and isinstance(entry.get("pr"), int) and entry["pr"] > 0
                    and isinstance(entry.get("author"), str) and re.fullmatch(r"[A-Za-z0-9-]{1,39}", entry["author"])):
                sys.exit("Needs the owner: a new board has no upstream pull request and author.")
            sources[name] = entry

        lines = read(CHANGELOG)
        start, end = section(lines, "## Unreleased")
        new = [f"- Sensor names for the {name} board, ported from upstream pull request {sources[name]['pr']}." for name in names]
        if "### Added" in lines[start:end]:
            at = lines.index("### Added", start) + 2
            lines[at:at] = new
        else:
            lines[start:start] = ["", "### Added", ""] + new
        write(CHANGELOG, lines)

        lines = read(README)
        start, end = section(lines, "## 🔀 Differences from upstream")
        at = max(i for i in range(start, end) if lines[i].startswith("| ") and UPSTREAM_PULL in lines[i]) + 1
        lines[at:at] = [f"| Support the {name} | [{sources[name]['pr']}]({UPSTREAM_PULL}{sources[name]['pr']}) | {sources[name]['author']} |" for name in names]
        write(README, lines)

    with open(CHECKED, "w", encoding="utf-8", newline="\n") as file:
        file.write(upstream + "\n")
    print(f"Support the {', '.join(names)}" if names else f"Mark upstream as checked for new boards up to {upstream[:7]}")


def read(path):
    with open(path, encoding="utf-8", newline="") as file:
        return file.read().split("\n")


def write(path, lines):
    with open(path, "w", encoding="utf-8", newline="") as file:
        file.write("\n".join(lines))


if __name__ == "__main__":
    if len(sys.argv) == 4 and sys.argv[1] == "check":
        reason, kind = main(sys.argv[2], sys.argv[3])
        if reason:
            print(f"Needs the owner: {reason}.")
            sys.exit(1)
        print(kind)
    elif len(sys.argv) == 5 and sys.argv[1] == "prepare":
        prepare(sys.argv[2], sys.argv[3], sys.argv[4])
    else:
        sys.exit(__doc__)
