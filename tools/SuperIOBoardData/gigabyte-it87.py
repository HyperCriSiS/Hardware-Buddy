"""Turns the Gigabyte sensor templates of the it87 driver fork into board entries of SuperIOBoards.txt.

Usage: gen.py <configs dir> <Identification.cs> <SuperIOBoards.txt> <out file>
Only facts are taken: which input of which chip carries which name, and the scaling of a voltage.
"""
import collections, glob, os, re, sys

configs, ident_file, table_file, out_file = sys.argv[1:5]

CHIPS = {"it8613": "IT8613E", "it8620": "IT8620E", "it8625": "IT8625E", "it8628": "IT8628E", "it8631": "IT8631E", "it8638": "IT8638E", "it8655": "IT8655E",
         "it8665": "IT8665E", "it8686": "IT8686E", "it8688": "IT8688E", "it8689": "IT8689E", "it8696": "IT8696E", "it8790": "IT8790E", "it8792": "IT8792E",
         "it87952": "IT87952E", "it8728": "IT8728F", "it8721": "IT8721F", "it8771": "IT8771E", "it8772": "IT8772E"}
# Scaling of the template as the resistor pair the table wants: value * (1 + Ri / Rf).
DIVIDERS = {None: ("0", "1"), 1.649: ("6.5", "10"), 1.65: ("6.5", "10"), 6.0: ("5", "1"), 2.5: ("1.5", "1"), 2.0: ("10", "10")}

def norm(name):
    """The form the library compares product names in: upper case, without the GA- prefix and the -CF suffix."""
    n = name.strip().upper()
    if n.startswith("GA-"): n = n[3:]
    if n.endswith("-CF"): n = n[:-3]
    return n

known_names = {norm(n) for n in re.findall(r'name\.Equals\("([^"]+)"', open(ident_file, encoding="utf-8-sig").read())}
table = open(table_file, encoding="utf-8").read()

stanzas = []          # (boards by SIV, chips with SIV, lines)
unknown_chips, unknown_factors = collections.Counter(), collections.Counter()
for path in sorted(glob.glob(os.path.join(configs, "*.conf"))):
    siv, boards, pending = None, collections.OrderedDict(), None
    for raw in open(path, encoding="utf-8"):
        line = raw.rstrip("\n")
        m = re.match(r"# SIV 0x([0-9A-Fa-f]{8})", line)
        if m:
            if pending is not None:
                pending = None
                boards = collections.OrderedDict()
            siv = m.group(1).lower(); boards[siv] = []
            continue
        m = re.match(r"#   (.+)$", line)
        if m and siv and not line.startswith("#   Motherboards:"):
            boards[siv].append(m.group(1).strip())
            continue
        if line.startswith("chip "):
            pending = {"file": os.path.basename(path), "boards": boards, "chips": re.findall(r'"(\w+?)_([0-9a-f]{8})-\*"', line), "lines": []}
            stanzas.append(pending)
            continue
        if pending is not None and line.startswith("    ") and not line.strip().startswith("#"):
            pending["lines"].append(line.strip())

# A board name that stands under several SIV IDs with different sensor lists cannot be told apart by its name.
by_name = collections.defaultdict(set)
for i, s in enumerate(stanzas):
    for chip, siv in s["chips"]:
        for b in s["boards"].get(siv, []):
            by_name[(norm(b), "main" if chip not in ("it8792", "it87952", "it8790") else "second")].add(i)
ambiguous = {n for (n, kind), ids in by_name.items() if len(ids) > 1}

entries, stats = [], collections.Counter()
taken = set()
for s in stanzas:
    labels, factor, ignored = {}, {}, set()
    for l in s["lines"]:
        m = re.match(r'label\s+(in|temp|fan|pwm)(\d+)\s+"([^"]+)"', l)
        if m:
            labels[(m.group(1), int(m.group(2)))] = m.group(3); continue
        m = re.match(r"compute\s+in(\d+)\s+@\s*\*\s*([0-9.]+)", l)
        if m:
            factor[int(m.group(1))] = float(m.group(2)); continue
        m = re.match(r"ignore\s+(in|temp|fan|pwm)(\d+)", l)
        if m:
            ignored.add((m.group(1), int(m.group(2)))); continue
        stats["line not understood: " + l.split()[0]] += 1
    chips = []
    names = []
    for chip, siv in s["chips"]:
        if chip not in CHIPS:
            unknown_chips[chip] += 1; continue
        if CHIPS[chip] not in chips:
            chips.append(CHIPS[chip])
        for b in s["boards"].get(siv, []):
            if norm(b) in ambiguous:
                stats["board skipped: name under several templates"] += 1
            elif norm(b) in known_names:
                stats["board skipped: has a model already"] += 1
            elif "," in b or '"' in b or "\t" in b:
                stats["board skipped: name not writable"] += 1
            elif norm(b) not in names:
                names.append(norm(b))
    names = [n for n in names if (n, tuple(chips)) not in taken]
    if not chips or not names:
        continue
    for n in names:
        taken.add((n, tuple(chips)))
    rows = []
    bad = False
    for (kind, n), text in sorted(labels.items(), key=lambda x: ("in temp fan pwm".split().index(x[0][0]), x[0][1])):
        if (kind, n) in ignored:
            continue
        if kind == "in":
            f = factor.get(n)
            if f not in DIVIDERS:
                unknown_factors[f] += 1; bad = True; continue
            rows.append("v\t%s\t%d\t%s\t%s\t0\t0" % (text, n, *DIVIDERS[f]))
        else:
            rows.append("%s\t%s\t%d" % ({"temp": "t", "fan": "f", "pwm": "c"}[kind], text, n - 1))
    if bad:
        stats["template skipped: scaling not known"] += 1
        continue
    entries.append("board\t%s\tGigabyte\t0,1\t%s\n%s\n" % (",".join(chips), ",".join('"%s"' % n for n in names), "\n".join(rows)))
    stats["boards written"] += len(names)
    stats["templates written"] += 1

open(out_file, "w", encoding="utf-8", newline="\n").write("".join(entries))
print("distinct boards written", len({n for n, _ in taken}))
print("stanzas", len(stanzas), "distinct names", len({n for n, _ in by_name}), "ambiguous", len(ambiguous))
for k, v in sorted(stats.items()): print(" ", v, k)
print("unknown chips", dict(unknown_chips), "unknown factors", dict(unknown_factors))
