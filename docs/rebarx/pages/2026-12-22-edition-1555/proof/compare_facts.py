"""#1555's proof: compare #1513's harness facts.json between runs.

usage: python -I compare_facts.py <base facts.json> <other facts.json> [label]
Prints every leaf that differs, then, per case, the bars that changed (by mark), their roles and length deltas, the
weight change, and the notes that changed.
"""
import difflib
import json
import sys


def load(path):
    with open(path, encoding="utf-8-sig") as f:
        return json.load(f)


def leaves(a, b, path=""):
    if isinstance(a, dict) and isinstance(b, dict):
        for k in sorted(set(a) | set(b)):
            if k not in a or k not in b:
                yield path + "." + k, a.get(k, "<absent>"), b.get(k, "<absent>")
            else:
                yield from leaves(a[k], b[k], path + "." + k)
    elif isinstance(a, list) and isinstance(b, list):
        if len(a) != len(b):
            yield path + ".length", len(a), len(b)
        for i, (x, y) in enumerate(zip(a, b)):
            yield from leaves(x, y, "%s[%d]" % (path, i))
    elif a != b:
        yield path, a, b


def main():
    base, other = load(sys.argv[1]), load(sys.argv[2])
    label = sys.argv[3] if len(sys.argv) > 3 else ""
    diffs = [d for d in leaves(base, other) if not d[0].endswith(".file")]
    print("== %s: %d leaves differ" % (label, len(diffs)))
    if not diffs:
        return
    bars_all, changed_all, roles = 0, 0, {}
    for cb, co in zip(base["cases"], other["cases"]):
        assert cb["id"] == co["id"]
        case_changed = []
        for tb, to in zip(cb["types"], co["types"]):
            assert tb["mark"] == to["mark"]
            if len(tb["bars"]) != len(to["bars"]):
                print("  %s %s: bar count %d -> %d" % (cb["id"], tb["mark"], len(tb["bars"]), len(to["bars"])))
            for xb, xo in zip(tb["bars"], to["bars"]):
                bars_all += 1
                if xb != xo:
                    keys = sorted(k for k in xb if xb.get(k) != xo.get(k))
                    case_changed.append((xb["mark"], xb["role"], xb["bar"], xb["length"], xo["length"], keys))
                    roles[xb["role"]] = roles.get(xb["role"], 0) + 1
            nb = (tb.get("export") or {}).get("notes") or []
            no = (to.get("export") or {}).get("notes") or []
            if nb != no:
                for line in difflib.ndiff(nb, no):
                    if line[:1] in "+-":
                        print("  %s %s note %s" % (cb["id"], tb["mark"], line))
        changed_all += len(case_changed)
        kb, ko = cb["kg_total"], co["kg_total"]
        pct = (ko - kb) / kb * 100 if kb else float("nan")
        if case_changed or kb != ko:
            print("  %s: %d bars changed, kg %.3f -> %.3f (%+.3f%%)" % (cb["id"], len(case_changed), kb, ko, pct))
            for mark, role, bar, lb, lo, keys in case_changed:
                print("    %s %s H%s %s -> %s (%+d) %s" % (mark, role, bar, lb, lo, lo - lb, ",".join(keys)))
    print("  bars %d, changed %d, by role %s" % (bars_all, changed_all, roles))
    expected = (".length", ".kg_total", ".kg_per_pile", ".notes", ".notes.length")
    rest = [d for d in diffs if not any(d[0].endswith(e) for e in expected) and ".export.notes[" not in d[0]]
    print("  other leaves that differ: %d" % len(rest))
    for path, x, y in rest[:40]:
        print("    %s: %s -> %s" % (path, repr(x)[:90], repr(y)[:90]))


if __name__ == "__main__":
    main()
