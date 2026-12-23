"""Round 13's sheet: stage4-r12.md after round 13's review, with main and the open PRs read again (R13-4).

    python -I make_stage4_r13.py <worktree> <head> <review-r13 id> <dispositions-r13 id>

The mock and its code are unchanged, so round 11's cites, found by their text at the head, stand: this maker stops unless
the worktree is still at <head>. It reads main and each open PR's head again, through git and `gh pr view`, checks every
claim the sheet makes of them, and writes the heads it read. count_piles_rows.py sits beside this file's folder.
"""
import io
import json
import pathlib
import re
import subprocess
import sys

worktree, head, r13, d13 = sys.argv[1:5]
here = pathlib.Path(__file__).resolve().parent
counter = here.parent / "count_piles_rows.py"
MAIN = "2cbdb4b7"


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
    names = []
    for line in out[1:]:
        if not line.strip():
            break
        names.append(line.strip())
    return set(names)


def changed(a, b):
    return set(git("diff", "--name-only", a, b).split())


def names(paths):
    return {p.rsplit("/", 1)[-1] for p in paths}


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

# R13-4: each open PR the sheet names, read at its head now.
CONFLICTS = {"1651": {"RebarXDerived.cs"}, "1599": {"RebarXScenarios.cs"}, "1665": set()}
SHARED = {"1595": {"PileScheduleBuilder.cs"}, "1651": {"RebarXDerived.cs", "RebarXScenarios.cs"},
          "1665": {"TableEditor.Input.cs", "RebarXTables.cs", "RebarXDerived.cs"}}
heads, holds = {}, {}
for pr in ("1595", "1599", "1651", "1665"):
    info = json.loads(run(["gh", "pr", "view", pr, "--repo", "muhammadbayoumi/Xadd-in", "--json", "headRefOid,isDraft,state"]))
    if info["state"] != "OPEN" or not info["isDraft"]:
        raise SystemExit("#%s is no longer an open draft: say so" % pr)
    sha = info["headRefOid"]
    git("fetch", "-q", "origin", "refs/pull/%s/head" % pr)
    got = names(conflicts(head, sha))
    if pr == "1595":
        with_main = names(conflicts(MAIN, sha))
        if got != with_main or len(with_main) != 3:
            raise SystemExit("#1595 at %s: %s with the mock, %s with main" % (sha[:8], sorted(got), sorted(with_main)))
    elif got != CONFLICTS[pr]:
        raise SystemExit("#%s at %s conflicts with the mock in %s, not %s" % (pr, sha[:8], sorted(got), sorted(CONFLICTS[pr])))
    base = git("merge-base", sha, main_now).strip()
    if pr in SHARED and names(mine & changed(base, sha)) != SHARED[pr]:
        raise SystemExit("#%s at %s shares %s with the mock" % (pr, sha[:8], sorted(names(mine & changed(base, sha)))))
    heads[pr], holds[pr] = sha[:8], base[:8]
if "TypeFallbacks" not in git("diff", holds["1651"], heads["1651"], "--", "*RebarXDerived.cs"):
    raise SystemExit("#1651 no longer rewrites TypeFallbacks")
for commit, want in ((head, "total 23 rows in 7 files"), (heads["1651"], "total 25 rows in 8 files")):
    if want not in run([sys.executable, "-I", "-X", "utf8", str(counter), worktree, commit]):
        raise SystemExit("count_piles_rows.py at %s no longer gives %r" % (commit, want))

s = io.open(here / "stage4-r12.md", encoding="utf-8").read()
EDITS = [
    ("## #1132 step 3, stage 4 again: the mock-up after round 12", "## #1132 step 3, stage 4 again: the mock-up after round 13"),
    ("- **Round 12 changes**",
     "- **Round 13 changes** (round 13's review, -%s: no must fix, one should fix and four optional, answered in -%s):\n"
     "  - Q3's zone paragraph says that a zone table shows with no type chosen only while Pile types could not be read: "
     "a Pile types read with no type shows Pile types itself on Cage, with no zone table (R13-1).\n"
     "  - The zone counts name their state: as drawn, the same whether a type is chosen or not; with From–to after the "
     "inputs, where one is. The table's two outcome columns say they are the chosen type's (R13-2).\n"
     "  - The builder's comment and stop messages give the state as the session's own reading, not #1658's (R13-3).\n"
     "  - This sheet reads main and each open PR's head again as it is written, and checks what it says of them (R13-4).\n"
     "  - #1631's title and body describe this round (R13-5).\n"
     "- **Round 12 changes**" % (r13, d13)),
    ("**#1595** (a draft, at `e72cda38`)", "**#1595** (a draft, at `%s`)" % heads["1595"]),
    ("**#1599** (a draft, at `81cbc734`)", "**#1599** (a draft, at `%s`)" % heads["1599"]),
    ("At `92f554c6`, which holds main `2cbdb4b7`,", "At `%s`, which holds main `%s`," % (heads["1651"], holds["1651"])),
    ("#1651 adds 2 more, 25 in 8 files", "#1651 adds 2 more at `%s`, 25 in 8 files" % heads["1651"]),
    ("**#1665** (a draft at `7f3c4f0e`,", "**#1665** (a draft at `%s`," % heads["1665"]),
    ("**Next:** stage 5's thirteenth round, a new independent reviewer, on round 12's change.",
     "**Next:** stage 5's fourteenth round, a new independent reviewer, on round 13's change."),
]
for old, new in EDITS:
    if s.count(old) != 1:
        raise SystemExit("not once: " + old[:100])
    s = s.replace(old, new)
found = re.findall(r"Main has since merged [^\n]*? which touch none of the mock's files\.", s)
if len(found) != 1:
    raise SystemExit("the main line is found %d times" % len(found))
s = s.replace(found[0], main_line)

i = s.index("This is mbi-design's stage 4, drawn again after")
j = s.index("\n", i)
s = s[:i] + (
    "This is mbi-design's stage 4, drawn again after stage 5's thirteenth round (-%s: no must fix, one should fix and "
    "four optional, answered in -%s). Round 12 followed stage 5's twelfth round (-7976069629, answered in "
    "-7976075921). Round 11 followed stage 5's eleventh round (-7975160843, answered in -7975258874), the check against "
    "RebarX UI quality's v26 checklist (#1644 -7973478070; #1132 -7974516739) and the coordinator's word on the zone "
    "tables (#1658 -7974463452). The earlier rounds' reviews are -7958190804, -7961105501, -7963381028, -7965342838, "
    "-7968035777, -7969841129, -7971248995, -7972543149, -7973125756 and -7974162867, with their dispositions "
    "-7958658008, -7961218563, -7964026691, -7966465997, -7968717133, -7969940328, -7971276235, -7972702364, "
    "-7973127462 and -7974170255. Stages 1 to 3 are -7955014568. Stage 4's earlier drawings are -7956352109, "
    "-7959289881, -7961738822, -7964027656, -7966497959, -7968733231, -7969992619, -7971294513, -7972711836, "
    "-7974188828, -7975283389 and -7976084706. The open PRs below were read at their heads as this sheet was written."
    % (r13, d13)) + s[j:]
io.open(here / "stage4-r13.md", "w", encoding="utf-8", newline="").write(s)
print("stage4-r13.md:", len(s), "characters; main", main_now[:8], "; heads", heads, "; #1651 holds", holds["1651"])
