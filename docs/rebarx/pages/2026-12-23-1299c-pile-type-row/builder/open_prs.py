"""The open PRs that change a file this branch changes, and where each meets this branch's lines (#1299 part c, stage 5).

    python -I open_prs.py <worktree> <main> <head> <out>

<main> is the main the branch holds (its last merge of main), <head> the branch's commit. For each open PR (gh pr list), its
head is fetched from refs/pull/N/head, and its own change, its head against its merge-base with main as GitHub has it now,
is replayed onto <main> (git merge-tree --merge-base), so its hunks and this branch's lines are counted in the same file:
<main>'s. A PR meets this branch in a file where a hunk of that replay, with its 3 lines of context, reaches a line this
branch changes (git diff -U0 <main> <head>); 'apart' where none does. A file whose replay conflicts with <main> is marked
so. This branch's own PR, the one whose head is the worktree's branch, is left out, and the header names it. Read-only on
GitHub; locally it writes git objects and the worktree's FETCH_HEAD, and no ref.
"""
import datetime
import json
import re
import subprocess
import sys

root, main, head, out = sys.argv[1:5]
REPO = "muhammadbayoumi/Xadd-in"


def run(*args, ok=(0,)):
    p = subprocess.run(args, cwd=root, capture_output=True, text=True, encoding="utf-8")
    if p.returncode not in ok:
        raise SystemExit("%s failed (%d): %s" % (" ".join(args), p.returncode, p.stderr.strip()[:400]))
    return p


def git(*args, ok=(0,)):
    return run("git", *args, ok=ok).stdout


HUNK = re.compile(r"^@@ -(\d+)(?:,(\d+))? \+\d+(?:,\d+)? @@", re.M)


def spans(diff):
    """Each hunk's lines in the old file, as (first, last); a hunk that removes nothing touches the lines on each side."""
    found = []
    for m in HUNK.finditer(diff):
        start, count = int(m.group(1)), int(m.group(2) if m.group(2) is not None else 1)
        found.append((start, start + count - 1) if count > 0 else (start, start + 1))
    return found


def places(theirs, ours):
    """The places where the PR's hunks reach this branch's changes: each hunk that reaches one, and hunks that reach the same
    change of this branch are one place (one hunk of the PR can reach two changes of this branch, and two of its hunks one)."""
    met = [{j for j, (c, d) in enumerate(ours) if a <= d and c <= b} for a, b in theirs]
    met = [m for m in met if m]
    groups = []
    for m in met:
        joined = [g for g in groups if g & m]
        for g in joined:
            groups.remove(g)
            m = m | g
        groups.append(m)
    return len(groups)


when = datetime.datetime.now(datetime.timezone.utc).strftime("%Y-%m-%dT%H:%MZ")
run("git", "fetch", "-q", "origin", "main")
github_main = git("rev-parse", "origin/main").strip()
main = git("rev-parse", main).strip()
head = git("rev-parse", head).strip()
branch = git("rev-parse", "--abbrev-ref", "HEAD").strip()
mine = [f for f in git("diff", "--name-only", main, head).splitlines() if f]
mine_spans = {f: spans(git("diff", "-U0", main, head, "--", f)) for f in mine}

prs = json.loads(run("gh", "pr", "list", "--repo", REPO, "--state", "open", "--limit", "300",
                     "--json", "number,isDraft,headRefOid,headRefName,title").stdout)
own = [p["number"] for p in prs if p["headRefName"] == branch]
lines = []
others = sorted((p for p in prs if p["number"] not in own), key=lambda p: p["number"])
# Every head in one fetch: FETCH_HEAD has a line for each, its commit first and the ref's name in quotes.
heads = {}
if others:
    run("git", "fetch", "-q", "origin", *["refs/pull/%d/head" % p["number"] for p in others])
    fetch_head = git("rev-parse", "--path-format=absolute", "--git-path", "FETCH_HEAD").strip()
    with open(fetch_head, encoding="utf-8") as fh:
        for line in fh:
            m = re.match(r"([0-9a-f]{40})\t[^\t]*\t'refs/pull/(\d+)/head'", line)
            if m:
                heads[int(m.group(2))] = m.group(1)
for pr in others:
    n = pr["number"]
    if n not in heads:
        raise SystemExit("no head fetched for #%d" % n)
    pr_head = heads[n]
    base = git("merge-base", github_main, pr_head).strip()
    theirs = [f for f in git("diff", "--name-only", base, pr_head).splitlines() if f]
    shared = [f for f in mine if f in theirs]
    if not shared:
        continue
    merged = run("git", "merge-tree", "--write-tree", "--name-only", "--merge-base=" + base, main, pr_head, ok=(0, 1))
    out_lines = merged.stdout.splitlines()
    tree = out_lines[0].strip()
    conflicted = set()
    if merged.returncode == 1:
        for line in out_lines[1:]:
            if not line.strip():
                break
            conflicted.add(line.strip())
    parts = []
    for f in shared:
        hunks = spans(git("diff", "-U3", main, tree, "--", f))
        meets = places(hunks, mine_spans[f])
        name = f.rsplit("/", 1)[-1]
        parts.append((name + " meets %d" % meets if meets else name + " apart") + (" (conflicts with main)" if f in conflicted else ""))
    moved = "" if pr_head.startswith(pr["headRefOid"][:8]) else " (moved from %s while measured)" % pr["headRefOid"][:8]
    lines.append("#%d draft=%s head=%s %s%s :: %s" % (n, "true" if pr["isDraft"] else "false", pr_head[:8], pr["title"][:80], moved,
                                                      "; ".join(parts)))

header = ("# open PRs on %s that change a file this branch changes (git diff --name-only %s %s), as gh pr list and git gave "
          "them at %s; each PR's own change (its head against its merge-base with main %s) is replayed onto %s (git "
          "merge-tree), and 'meets N' names each file where a hunk of it, with its 3 lines of context, reaches a line this "
          "branch changes (git diff -U0 %s %s), N the places: hunks that reach the same change of this branch are one; "
          "'apart' where none does; this branch's own PR (%s, head %s) is left out; made by open_prs.py"
          % (REPO, main[:8], head[:8], when, github_main[:8], main[:8], main[:8], head[:8],
             ", ".join("#%d" % n for n in own) or "none open", branch))
with open(out, "w", encoding="utf-8", newline="\n") as fh:
    fh.write(header + "\n" + "".join(line + "\n" for line in lines))
print(header)
print("\n".join(lines))
