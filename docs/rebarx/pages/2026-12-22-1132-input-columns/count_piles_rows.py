"""Counts the test rows that write Piles rows by position, at a commit.

    python -I count_piles_rows.py <worktree> <commit>

A Piles row is a Sheet.Row inside a Sheet.Read of RebarXTables.Piles, a row of Piles' example table
(Fixtures.cs, PileCells), or a row given to Piles by name (rows[PileTables.Piles] = new[] { ... }), the form round 7's
review found in #1651. A row that stops at Toe (six values or fewer) never reaches Platform's place after Toe, so only rows of
seven values or more need a blank there. Each such row is listed with its line, so the count can be checked by eye.
"""
import re
import subprocess
import sys

worktree, commit = sys.argv[1:3]


def git(*args):
    return subprocess.run(["git", "-C", worktree] + list(args), capture_output=True, text=True, encoding="utf-8",
                          check=True).stdout


def close_of(src, open_at):
    """The index of the parenthesis or brace that closes the one at open_at, skipping strings."""
    pairs = {"(": ")", "{": "}", "[": "]"}
    depth, i, in_str = 0, open_at, None
    while i < len(src):
        c = src[i]
        if in_str:
            if c == "\\":
                i += 2
                continue
            if c == in_str:
                in_str = None
        elif c in "\"'":
            in_str = c
        elif c in pairs:
            depth += 1
        elif c in ")}]":
            depth -= 1
            if depth == 0:
                return i
        i += 1
    raise ValueError("unclosed at %d" % open_at)


def args_of(src, open_at):
    """The top-level arguments of the call whose '(' is at open_at."""
    end = close_of(src, open_at)
    body, out, depth, cur, in_str, i = src[open_at + 1:end], [], 0, "", None, 0
    while i < len(body):
        c = body[i]
        if in_str:
            cur += c
            if c == "\\":
                cur += body[i + 1]
                i += 2
                continue
            if c == in_str:
                in_str = None
        elif c in "\"'":
            in_str = c
            cur += c
        elif c in "({[":
            depth += 1
            cur += c
        elif c in ")}]":
            depth -= 1
            cur += c
        elif c == "," and depth == 0:
            out.append(cur.strip())
            cur = ""
        else:
            cur += c
        i += 1
    if cur.strip():
        out.append(cur.strip())
    return out, end


files = [f for f in git("ls-tree", "-r", "--name-only", commit, "tests").splitlines() if f.endswith(".cs")]
per_file, listed, others = {}, [], []
for f in files:
    src = git("show", "%s:%s" % (commit, f))
    spans = []
    for m in re.finditer(r"Sheet\.Read\(\s*RebarXTables\.Piles\b", src):
        spans.append((m.start(), close_of(src, m.start() + m.group().index("("))))
    for m in re.finditer(r"IEnumerable<object\[\]> PileCells\(\) =>", src):
        spans.append((m.start(), src.index(";", m.end())))
    # Rows given to a table by name, as a dictionary's entry: rows[PileTables.Piles] = new[] { Sheet.Row(...), ... }.
    for m in re.finditer(r"\[\s*(?:PileTables|RebarXTables)\.Piles\s*\]\s*=", src):
        # Only a brace that opens this entry's own value: one past a comma or a semicolon is the next entry's, as in
        # [PileTables.Piles] = PileCells().ToArray(), whose rows PileCells' own span counts (round 8's review, R8-10).
        brace = src.index("{", m.end())
        stops = [i for i in (src.find(",", m.end()), src.find(";", m.end())) if i >= 0]
        if stops and min(stops) < brace:
            continue
        spans.append((m.start(), close_of(src, brace)))
    for a, b in spans:
        for r in re.finditer(r"Sheet\.Row\(", src[a:b]):
            at = a + r.end() - 1
            args, _ = args_of(src, at)
            line = src.count("\n", 0, at) + 1
            if len(args) >= 7:
                per_file[f] = per_file.get(f, 0) + 1
                listed.append("%s:%d  %d values: %s" % (f.split("/")[-1], line, len(args), ", ".join(args)[:110]))
    inside = [(a, b) for a, b in spans]
    for r in re.finditer(r"Sheet\.Row\(", src):
        at = r.end() - 1
        if any(a <= at <= b for a, b in inside):
            continue
        args, _ = args_of(src, at)
        if len(args) >= 7:
            others.append("%s:%d  %d values: %s" % (f.split("/")[-1], src.count("\n", 0, at) + 1, len(args), ", ".join(args)[:100]))
for l in listed:
    print(l)
print("--- other rows of seven values or more, not Piles':")
for l in others:
    print(l)
print("---")
for f, n in sorted(per_file.items()):
    print("%-50s %d" % (f.split("/")[-1], n))
print("total %d rows in %d files" % (sum(per_file.values()), len(per_file)))
