"""Round 14's sheet: stage4-r13.md after round 14's review, with main and every open PR read again.

    python -I make_stage4_r14.py <worktree> <head> <review-r14 id> <dispositions-r14 id>

The mock and its code are unchanged, so round 11's cites, found by their text at the head, stand: this maker stops unless
the worktree is still at <head>. It reads main and every open PR at its head, through git and `gh pr list`, and stops
unless:
- main has merged only the PRs it describes, none touching the mock's files;
- the open PRs that share a file with the mock are the four the sheet names, each still a draft;
- each one's conflicts with the mock, and the files it shares, are as the sheet says (for #1595, three conflicts, all main's);
- #1651 holds a main the sheet then names, changes lines inside `TypeFallbacks`, and gives 25 rows in 8 files to
  count_piles_rows.py, against 23 in 7 at the mock's head.
It does not count #1665's header widths: that count is round 8's review's, and the sheet says so. It writes the heads it
read. count_piles_rows.py sits beside this file's folder. File lists come from git, since `gh pr list` lists at most 100
files a PR.
"""
import io
import json
import pathlib
import re
import subprocess
import sys

worktree, head, r14, d14 = sys.argv[1:5]
here = pathlib.Path(__file__).resolve().parent
counter = here.parent / "count_piles_rows.py"
MAIN = "2cbdb4b7"
REPO = "muhammadbayoumi/Xadd-in"


def run(args, ok=(0,)):
    p = subprocess.run(args, capture_output=True, text=True, encoding="utf-8")
    if p.returncode not in ok:
        raise SystemExit("%s: %s" % (" ".join(args[:3]), p.stderr.strip()))
    return p.stdout


def git(*args, ok=(0,)):
    return run(["git", "-C", worktree] + list(args), ok)


if git("rev-parse", "--short=8", "HEAD").strip() != head:
    raise SystemExit("the worktree is not at " + head)
git("fetch", "-q", "origin", "main")
main_now = git("rev-parse", "origin/main").strip()


def conflicts(a, b):
    out = git("merge-tree", "--write-tree", "--name-only", a, b, ok=(0, 1)).split("\n")
    found = []
    for line in out[1:]:
        if not line.strip():
            break
        found.append(line.strip())
    return set(found)


def changed(a, b):
    return set(git("diff", "--name-only", a, b).split())


def names(paths):
    return {p.rsplit("/", 1)[-1] for p in paths}


def method_lines(commit, path, name):
    """The first and last line of a method with a block body, from its declaration to its closing brace."""
    lines = git("show", "%s:%s" % (commit, path)).splitlines()
    starts = [i for i, l in enumerate(lines) if re.search(r"\s%s\(" % name, l) and not l.strip().startswith("//")
              and re.match(r"\s*(internal|private|public|protected)\b", l)]
    if len(starts) != 1:
        raise SystemExit("%s: %s declared %d times" % (path, name, len(starts)))
    depth, opened = 0, False
    for j in range(starts[0], len(lines)):
        depth += lines[j].count("{") - lines[j].count("}")
        opened = opened or "{" in lines[j]
        if opened and depth == 0:
            return starts[0] + 1, j + 1
    raise SystemExit("%s: %s has no closing brace" % (path, name))


def touches(base, sha, path, first, last):
    """Whether the diff from base to sha changes a line of base's from first to last."""
    for m in re.finditer(r"^@@ -(\d+)(?:,(\d+))? ", git("diff", "-U0", base, sha, "--", path), re.M):
        start, count = int(m.group(1)), int(m.group(2) or "1")
        if (count == 0 and first <= start < last) or (count > 0 and start <= last and start + count - 1 >= first):
            return True
    return False


mine = changed(MAIN, head)

# Main's merges since the mock's, read now (as round 11's maker did).
KNOWN = {"1673": "a test of #1626's rounding", "1674": "a progress page"}
merged = re.findall(r"Merge pull request #(\d+)", git("log", "--first-parent", "--format=%s", "%s..%s" % (MAIN, main_now)))
unknown = [n for n in merged if n not in KNOWN]
if unknown:
    raise SystemExit("main merged PRs this maker does not describe: " + ", ".join(unknown))
touched = mine & changed(MAIN, main_now)
if touched:
    raise SystemExit("main's merges touch the mock's files: " + ", ".join(sorted(touched)))
merges = " and ".join("#%s (%s)" % (n, KNOWN[n]) for n in sorted(merged))
main_line = ("Main has since merged %s, up to `%s`, which touch none of the mock's files." % (merges, main_now[:8])
             if merged else "Main has merged nothing since.")

# R14-2: every open PR, its files compared with the mock's through git.
NAMED = ("1595", "1599", "1651", "1665")
prs = json.loads(run(["gh", "pr", "list", "--repo", REPO, "--state", "open", "--limit", "200",
                      "--json", "number,headRefOid,isDraft"]))
sharing, at = {}, {}
for pr in prs:
    n = str(pr["number"])
    git("fetch", "-q", "origin", "refs/pull/%s/head" % n)
    base = git("merge-base", pr["headRefOid"], main_now).strip()
    shared = mine & changed(base, pr["headRefOid"])
    if shared:
        sharing[n] = names(shared)
        at[n] = (pr["headRefOid"], base, pr["isDraft"])
if set(sharing) != set(NAMED):
    raise SystemExit("the open PRs that share the mock's files are %s, not %s" % (sorted(sharing), list(NAMED)))
CONFLICTS = {"1651": {"RebarXDerived.cs"}, "1599": {"RebarXScenarios.cs"}, "1665": set()}
SHARED = {"1595": {"PileScheduleBuilder.cs"}, "1599": {"RebarXScenarios.cs"},
          "1651": {"RebarXDerived.cs", "RebarXScenarios.cs"},
          "1665": {"TableEditor.Input.cs", "RebarXTables.cs", "RebarXDerived.cs"}}
heads, holds = {}, {}
for pr in NAMED:
    sha, base, draft = at[pr]
    if not draft:
        raise SystemExit("#%s is no longer a draft: say so" % pr)
    got = names(conflicts(head, sha))
    if pr == "1595":
        with_main = names(conflicts(MAIN, sha))
        if got != with_main or len(with_main) != 3:
            raise SystemExit("#1595 at %s: %s with the mock, %s with main" % (sha[:8], sorted(got), sorted(with_main)))
    elif got != CONFLICTS[pr]:
        raise SystemExit("#%s at %s conflicts with the mock in %s, not %s" % (pr, sha[:8], sorted(got), sorted(CONFLICTS[pr])))
    if sharing[pr] != SHARED[pr]:
        raise SystemExit("#%s at %s shares %s with the mock, not %s" % (pr, sha[:8], sorted(sharing[pr]), sorted(SHARED[pr])))
    heads[pr], holds[pr] = sha[:8], base[:8]
derived = [p for p in mine if p.endswith("/RebarXDerived.cs")]
if len(derived) != 1:
    raise SystemExit("the mock's RebarXDerived.cs is found %d times" % len(derived))
first, last = method_lines(holds["1651"], derived[0], "TypeFallbacks")
if not touches(holds["1651"], heads["1651"], derived[0], first, last):
    raise SystemExit("#1651 changes no line of TypeFallbacks (lines %d to %d at %s)" % (first, last, holds["1651"]))
for commit, want in ((head, "total 23 rows in 7 files"), (heads["1651"], "total 25 rows in 8 files")):
    if want not in run([sys.executable, "-I", "-X", "utf8", str(counter), worktree, commit]):
        raise SystemExit("count_piles_rows.py at %s no longer gives %r" % (commit, want))

s = io.open(here / "stage4-r13.md", encoding="utf-8").read()
EDITS = [
    ("## #1132 step 3, stage 4 again: the mock-up after round 13", "## #1132 step 3, stage 4 again: the mock-up after round 14"),
    ("- **Round 13 changes**",
     "- **Round 14 changes** (round 14's review, -%s: no must fix, one should fix and three optional, answered in -%s):\n"
     "  - Q3 says, in the window's own words, that no type is chosen only while Pile types is not in the workbook or "
     "could not be read, and that while Pile types is read and holds no type, Cage shows the Pile types table and no "
     "zone table (R14-1).\n"
     "  - This sheet's maker checks that #1651 changes `TypeFallbacks`' own lines, and reads every open PR, stopping if "
     "one the sheet does not name shares a file with the mock (R14-2).\n"
     "  - #1631's body says which record files copy which comments, and its `Waits on` lines take the owner's form "
     "(R14-3).\n"
     "  - The #1132 record gives #1658's reading as the session's, and its update times in UTC (R14-4).\n"
     "- **Round 13 changes**" % (r14, d14)),
    ("  - Q3's zone paragraph says that a zone table shows with no type chosen only while Pile types could not be read: "
     "a Pile types read with no type shows Pile types itself on Cage, with no zone table (R13-1).\n",
     "  - Q3's zone paragraph says that a zone table shows with no type chosen only while Pile types is not in the "
     "workbook or could not be read: while Pile types is read and holds no type, Cage shows the Pile types table and no "
     "zone table (R13-1, in round 14's words).\n"),
    ("  - This sheet reads main and each open PR's head again as it is written, and checks what it says of them (R13-4).\n",
     "  - This sheet reads main and each open PR's head again as it is written, and checks their conflicts, shared "
     "files and counts (R13-4).\n"),
    ("(round 8's review counts six before CSL tube count)",
     "(round 8's review counted six before CSL tube count, at the head it read; no sheet counts them again)"),
    ("**Next:** stage 5's fourteenth round, a new independent reviewer, on round 13's change.",
     "**Next:** stage 5's fifteenth round, a new independent reviewer, on round 14's change."),
]
for old, new in EDITS:
    if s.count(old) != 1:
        raise SystemExit("not once: " + old[:100])
    s = s.replace(old, new)
SHAS = [
    (r"\*\*#1595\*\* \(a draft, at `[0-9a-f]{8}`\)", "**#1595** (a draft, at `%s`)" % heads["1595"]),
    (r"\*\*#1599\*\* \(a draft, at `[0-9a-f]{8}`\)", "**#1599** (a draft, at `%s`)" % heads["1599"]),
    (r"At `[0-9a-f]{8}`, which holds main `[0-9a-f]{8}`,", "At `%s`, which holds main `%s`," % (heads["1651"], holds["1651"])),
    (r"#1651 adds 2 more at `[0-9a-f]{8}`, 25 in 8 files", "#1651 adds 2 more at `%s`, 25 in 8 files" % heads["1651"]),
    (r"\*\*#1665\*\* \(a draft at `[0-9a-f]{8}`,", "**#1665** (a draft at `%s`," % heads["1665"]),
    (r"Main has since merged [^\n]*? which touch none of the mock's files\.", main_line),
]
for pattern, new in SHAS:
    if len(re.findall(pattern, s)) != 1:
        raise SystemExit("not once: " + pattern)
    s = re.sub(pattern, lambda m: new, s)

i = s.index("This is mbi-design's stage 4, drawn again after")
j = s.index("\n", i)
s = s[:i] + (
    "This is mbi-design's stage 4, drawn again after stage 5's fourteenth round (-%s: no must fix, one should fix and "
    "three optional, answered in -%s). Round 13 followed stage 5's thirteenth round (-7977066861, answered in "
    "-7977118443), and round 12 its twelfth (-7976069629, answered in -7976075921). Round 11 followed stage 5's "
    "eleventh round (-7975160843, answered in -7975258874), the check against RebarX UI quality's v26 checklist (#1644 "
    "-7973478070; #1132 -7974516739) and the coordinator's word on the zone tables (#1658 -7974463452). The earlier "
    "rounds' reviews are -7958190804, -7961105501, -7963381028, -7965342838, -7968035777, -7969841129, -7971248995, "
    "-7972543149, -7973125756 and -7974162867, with their dispositions -7958658008, -7961218563, -7964026691, "
    "-7966465997, -7968717133, -7969940328, -7971276235, -7972702364, -7973127462 and -7974170255. Stages 1 to 3 are "
    "-7955014568. Stage 4's earlier drawings are -7956352109, -7959289881, -7961738822, -7964027656, -7966497959, "
    "-7968733231, -7969992619, -7971294513, -7972711836, -7974188828, -7975283389, -7976084706 and -7977141694. Every "
    "open PR was read at its head as this sheet was written; those below are the ones that share a file with the mock."
    % (r14, d14)) + s[j:]
io.open(here / "stage4-r14.md", "w", encoding="utf-8", newline="").write(s)
print("stage4-r14.md:", len(s), "characters; main", main_now[:8], "; heads", heads, "; #1651 holds", holds["1651"],
      "; TypeFallbacks lines", first, "to", last, "; open PRs read", len(prs))
