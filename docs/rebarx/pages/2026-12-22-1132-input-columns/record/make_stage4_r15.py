"""Round 15's sheet: stage4-r14.md after round 15's review, on the mock at 1868febd with main 1a54ad34.

    python -I make_stage4_r15.py <worktree> <dispositions-r15 id>

It moves each file:line cite of a file main changed to the same line of text at the new head, and stops if a cited line
is gone. It stops unless main is still 1a54ad34, and unless the open PRs that share a file with the mock are the six it
names, with the conflicts it gives. It writes the heads it read.
"""
import difflib
import io
import json
import pathlib
import re
import subprocess
import sys

worktree, d15 = sys.argv[1:3]
here = pathlib.Path(__file__).resolve().parent
OLD, HEAD, MAIN = "b7248398", "1868febd", "1a54ad34"


def git(*a, ok=(0,)):
    p = subprocess.run(["git", "-C", worktree, *a], capture_output=True, text=True, encoding="utf-8")
    if p.returncode not in ok:
        raise SystemExit("git %s: %s" % (a[0], p.stderr))
    return p.stdout


git("fetch", "-q", "origin", "main")
if not git("rev-parse", "origin/main").startswith(MAIN) or not git("rev-parse", "HEAD").startswith(HEAD):
    raise SystemExit("main or the mock moved")
mine = set(git("diff", "--name-only", MAIN, HEAD).split())
NAMED = {"1702": set(), "1704": set(), "1705": None, "1709": set(), "1651": {"RebarXDerived.cs"}, "1599": {"RebarXScenarios.cs"}}
prs = json.loads(subprocess.run(["gh", "pr", "list", "--repo", "muhammadbayoumi/Xadd-in", "--state", "open", "--limit", "200",
                                 "--json", "number,headRefOid,isDraft"], capture_output=True, text=True, check=True).stdout)
found = {}
for pr in prs:
    n, sha = str(pr["number"]), pr["headRefOid"]
    git("fetch", "-q", "origin", "refs/pull/%s/head" % n)
    if mine & set(git("diff", "--name-only", git("merge-base", sha, MAIN).strip(), sha).split()):
        out = git("merge-tree", "--write-tree", "--name-only", "--no-messages", HEAD, sha, ok=(0, 1)).split()[1:]
        found[n] = (sha[:8], {p.rsplit("/", 1)[-1] for p in out}, "a draft, " if pr["isDraft"] else "", git("merge-base", sha, MAIN)[:8])
if set(found) != set(NAMED) or any(NAMED[n] is not None and found[n][1] != NAMED[n] for n in NAMED):
    raise SystemExit("the open PRs that share the mock's files: %s" % found)
at_head = {n: "%sat `%s`" % (f[2], f[0]) for n, f in found.items()}
c1705 = ("conflicts with it in " + ", ".join("`%s`" % x for x in sorted(found["1705"][1]))) if found["1705"][1] else "no conflict"

s = io.open(here / "stage4-r14.md", encoding="utf-8").read()
tree, touched = git("ls-tree", "-r", "--name-only", HEAD).split("\n"), set(git("diff", "--name-only", OLD, HEAD).split())
moved = []


def move(m):
    paths = [p for p in tree if p == m[1] or p.endswith("/" + m[1])]
    if len(paths) != 1 or paths[0] not in touched:
        return m[0]
    a, b = (git("show", "%s:%s" % (c, paths[0])).splitlines() for c in (OLD, HEAD))
    at = {x.a + k + 1: x.b + k + 1 for x in difflib.SequenceMatcher(None, a, b, autojunk=False).get_matching_blocks()
          for k in range(x.size)}
    new = m[1] + re.sub(r"\d+", lambda q: str(at[int(q[0])]), m[0][len(m[1]) + 1:])
    if "`" + new != m[0]:
        moved.append(new)
    return "`" + new


s = re.sub(r"`([\w./-]+\.cs):\d+(?:-\d+)?`(?:, `:\d+(?:-\d+)?`)*", move, s)


def edit(pattern, new, flags=0):
    global s
    if len(re.findall(pattern, s, flags)) != 1:
        raise SystemExit("not once: " + pattern[:90])
    s = re.sub(pattern, lambda m: new, s, flags=flags)


edit(r"the mock-up after round 14", "the mock-up after round 15")
edit(r"This is mbi-design's stage 4, drawn again after stage 5's fourteenth round",
     "This is mbi-design's stage 4, drawn again after stage 5's fifteenth round (-7980536171: no must fix, one should fix "
     "and five optional, answered in -%s). Round 14's drawing is -7978386464. Round 14 followed stage 5's fourteenth round" % d15)
edit(r"at `b7248398`\.\*\* It never merges\.[^\n]*?which touch none of the mock's files\.",
     "at `1868febd`.** It never merges. It holds main `1a54ad34`, and with it #1607's columns, #1626's box, #1665's grid "
     "headers and #1697's lap words.")
edit(r"\nThe vectors are main's; the mock never changed them\. Line numbers are the mock's at `b7248398`",
     "- #1665 (`88b5c4cb`, #1377 task 3): units in the grid headers, number headers on the right, and columns that fill the "
     "width. #1694 (`4f13986f`): a table definition can set a column's side; no column drawn here sets one. #1697 "
     "(`6d438186`): a bar diameter is written d, no longer Ø, in Settings' Unit and Source. #1595 (`90e4eb43`): a K-04 "
     "suggestion, on no page drawn here. The rest are tests and pages. All in round 15.\n\n"
     "The vectors are main's; the mock never changed them. Line numbers are the mock's at `1868febd`")
edit(r"- \*\*Round 14 changes\*\*",
     "- **Round 15 changes** (round 15's review, -7980536171, answered in -%s):\n"
     "  - All 174 captures were taken again at `1868febd`. 32 of the page's 87 pictures changed: the 14 of Pile types and "
     "Piles, and 18 of Settings (R15-1).\n"
     "  - The page says what 600 × 400 and 1100 × 640 cut in Pile types, and that main shows units in the headers (R15-1).\n"
     "  - Q3's zone outcome with no type chosen names its state: a zone table is read (R15-3).\n"
     "- **Round 14 changes**" % d15)
edit(r"At 600 × 400 the table opens as the window does: CSL tube count is cut and Test pile is out of view, to the right of the results \(R8-1\)\.",
     "The table opens as the window does. At 600 × 400 Bottom cover is cut, and CSL tube count and Test pile are out of view, "
     "to the right of the results; at 1100 × 640 CSL tube count is whole and only Test pile's edge shows (R8-1, R15-1).")
edit(r"All four runs are at `b7248398`:", "All four runs are at `1868febd`:")
edit(r"Against round 9's runs, compared on RGB pixels, only the Settings captures changed: [^\n]*",
     "Against round 14's runs, compared on RGB pixels, 48 of A's 118 captures changed, 4 of B's 20, 4 of C's 20 and 2 of the 16 "
     "before #1504. The model the runs dump changed only where #1697 writes d.")
edit(r"\*\*#1595\*\* \(a draft, at `[0-9a-f]{8}`\) touches [^\n]*? not with #1132's code\.",
     "**#1595** merged as `90e4eb43`, and the mock holds it.")
edit(r"\(`count_piles_rows\.py`: 23 in 7 files at `b7248398`, #1597's two among them; #1651 adds 2 more at `[0-9a-f]{8}`",
     "(`count_piles_rows.py`: 23 in 7 files at `1868febd`, #1597's two among them; #1651 adds 2 more at `%s`" % found["1651"][0])
edit(r"\*\*#1599\*\* \(a draft, at `[0-9a-f]{8}`\)", "**#1599** (%s)" % at_head["1599"])
edit(r"At `[0-9a-f]{8}`, which holds main `[0-9a-f]{8}`,", "At `%s`, which holds main `%s`," % (found["1651"][0], found["1651"][3]))
edit(r"- \*\*#1665\*\* \(a draft at [^\n]*",
     "- **#1665** merged as `88b5c4cb`, and the mock holds it. Its units widen Pile types' headers, which moves the two "
     "inputs further out: the `pile-types` row above says what each size cuts.\n"
     "- **#1697** merged as `6d438186`, and the mock holds it.\n"
     "- **#1705** (%s, #1698): concept v26's font, header band, row lines and taller rows on the input tables. It shares "
     "`TableEditor.Input.cs` and `TableRecord.cs` with the mock: %s. When it merges, every grid and record here takes that "
     "look, and what each size cuts will move. It changes no order, no word and no question of the page.\n"
     "- **#1704** (%s, #1557 part b): the title block's legal owner, built hidden, so no page drawn here shows it. No "
     "conflict.\n"
     "- **#1709** (%s, #1624): a bundle's bar, in `PileScheduleBuilder.cs`. No conflict.\n"
     "- **#1702** (%s, #1635): a new project's Embedment starts at 100 mm, and its Source names the "
     "clauses. It shares `Inputs.cs`, `RebarXSettings.cs` and `RebarXTables.cs` with the mock, with no conflict. When it "
     "merges, Embedment's row will differ from these pictures; it is not one of #1132's inputs."
     % (at_head["1705"], c1705, at_head["1704"], at_head["1709"], at_head["1702"]))
edit(r"\*\*Next:\*\* stage 5's fifteenth round[^\n]*",
     "**Next:** round 15's reviewer re-reads R15-1's fix (the owner's gate, #328 -7980477336).")
io.open(here / "stage4-r15.md", "w", encoding="utf-8", newline="").write(s)
print("stage4-r15.md:", len(s), "characters;", len(moved), "cites moved:", moved)
print("left at", OLD, [l[:120] for l in s.split("\n") if OLD in l])
