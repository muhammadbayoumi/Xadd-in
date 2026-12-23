"""Apply an edit list to a file. Each edit replaces whole lines: OLD must occur exactly once, or FROM once with THROUGH
(the last lines cut, kept out) or BEFORE (the lines the cut stops at, kept) after it. Nothing is written unless every
edit applies. Usage: python -I apply_edits.py <file> <edits> [--check]"""
import pathlib, re, sys

target, spec = pathlib.Path(sys.argv[1]), pathlib.Path(sys.argv[2]).read_text(encoding="utf-8")
check_only = sys.argv[3:] == ["--check"]
raw = target.read_bytes().decode("utf-8")
crlf = "\r\n" in raw
t = raw.replace("\r\n", "\n")

edits, cur, section = [], None, None
for line in spec.replace("\r\n", "\n").splitlines(keepends=True):
    m = re.match(r"^@@@ (EDIT|OLD|FROM|THROUGH|BEFORE|NEW|END)\b ?(.*)$", line.rstrip("\n"))
    if m:
        kind = m.group(1)
        if kind == "EDIT":
            cur = {"name": m.group(2)}
            edits.append(cur)
            section = None
        elif kind == "END":
            section = None
        else:
            section = kind
            cur[kind] = ""
        continue
    if section:
        cur[section] += line

problems = []
for e in edits:
    new = e.get("NEW", "")
    if "OLD" in e:
        n = t.count(e["OLD"])
        if n != 1:
            problems.append("%s: OLD found %d times" % (e["name"], n))
            continue
        t = t.replace(e["OLD"], new)
        continue
    n = t.count(e.get("FROM", "\0"))
    if n != 1:
        problems.append("%s: FROM found %d times" % (e["name"], n))
        continue
    s = t.index(e["FROM"])
    stop = e.get("THROUGH", e.get("BEFORE"))
    k = t.find(stop, s) if stop else -1
    if k < 0:
        problems.append("%s: its end not found after FROM" % e["name"])
        continue
    end = k + len(stop) if "THROUGH" in e else k
    t = t[:s] + new + t[end:]

if problems:
    print("NOT APPLIED:\n  " + "\n  ".join(problems))
    sys.exit(1)
if not check_only:
    target.write_bytes((t.replace("\n", "\r\n") if crlf else t).encode("utf-8"))
print("%s %d edits" % ("checked" if check_only else "applied", len(edits)))
