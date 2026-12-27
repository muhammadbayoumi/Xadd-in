# After a merge: getting it into Excel, and proving it got there

The question this answers: **is the add-in that opens in my Excel from after the last merge?**

On 2026-12-01 the answer was no, four times, and nothing said so. On 2026-12-02 it was yes. The only
difference was the order of two steps.

---

## The three commands

```powershell
powershell.exe -ExecutionPolicy Bypass -File tools\after-merge.ps1 -Merge <merge-commit-sha>
```

Then open Excel once, let the add-in finish loading, and:

```powershell
powershell.exe -ExecutionPolicy Bypass -File tools\after-merge.ps1 -Verify
```

The merge SHA comes off the PR page:

```powershell
gh pr view <N> --json mergeCommit -q .mergeCommit.oid
```

`-Plan` prints the whole order with the live state it would act on and changes nothing. Run it first
if you want to see what it will do.

---

## Why this is a script and not a checklist

Six agents mapped the chain from a merge on GitHub to code running in Excel. They found **49 steps and
45 ways for it to go wrong — 34 of which produce no error you would ever see.** Three adversaries then
found **ten scenarios in which every step passes and Excel still runs pre-merge code.**

A procedure with 34 silent failure modes is not something a person follows correctly. The order has to
be enforced.

---

## The order, and why each edge exists

| | step | why it is there, and not elsewhere |
|---|---|---|
| 1 | **Excel closed**, proven by the process list | a process loads the assembly **once**; a reopened workbook in a live Excel keeps the old code. A hidden or crashed `EXCEL.EXE` counts. |
| 2 | **resume an interrupted run** | a parked patch still on disk means a previous run stopped while holding the signing override. Its existence is the resume flag. The script then reads the csproj's `git status --porcelain`, staged and unstaged together, and the file itself, because `git restore --staged` turns `UU` into an unstaged change without touching the file. It acts on what it finds: still **unmerged** (`UU`) from a conflict, so stop and **keep the patch**, and say which of two states the file is in: it still holds conflict markers, or it was edited without the command that records the resolution (that command is printed either way); no longer `UU` but **still holding conflict markers**, so stop and keep the patch again — an unstaged change is not taken for a resolved file until the file is read and has no markers in it; a plain local change with no markers, so say so and delete the stale patch; clean, so re-apply the patch before anything else moves |
| 3 | **record the baseline** HEAD and DLL | a baseline taken after the pull cannot tell you whether the pull changed anything. So the run writes it to a file and deletes it only when it prints its success line. A run that resumes after a stop past the pull — a conflict at step 8, Excel at step 11, the re-fetch at step 15 — says so and compares against the **pre-pull** DLL, not the one the pull left. The first version took a new baseline on every run, so a resumed `-SkipBuild` run read *0 compiled files changed* and passed on a DLL nobody rebuilt. A resumed run also checks the DLL against its **own** start — the HEAD and hash where that run began, held in memory and never written to the baseline file — because the kept baseline alone cannot tell a DLL rebuilt after the stopped run from one built for this run's pull: a new compiled change, pulled by the resumed run, read as *changed* and passed without being in the DLL (#483). A file that outlives its run is not resumed either: a finished run's state file names the baseline it used, so if that deletion ever fails the next run records a new baseline rather than compare against one whose pull was already built. A kept baseline whose commit the repository no longer has stops the run: a range git cannot name comes back empty, and empty would read as *nothing compiled changed* |
| 4 | **fetch**, and only fetch — *before* the park | every comparison below reads `origin/main`, and only a fetch moves it. Skip this and a 19-commit-stale checkout reports *up to date*. A fetch writes only remote-tracking refs, so it is safe to run first. Right after it the run requires the checkout to be on `main` with `origin/main` as its upstream, because every comparison below reads `@{u}`: on a detached HEAD, on any other branch, or on a `main` that tracks something else, it stops and names the command that fixes it |
| 5 | **name the files that would block** | computed from the **fetched** ref. Computed before the fetch, it affirms a fast-forward that then fails — the first version of the script did exactly that |
| 6 | **park the csproj delta as a patch** | git writes the patch itself (`--output=`), because `Out-File -Encoding utf8` adds a BOM and CRLF that `git apply` refuses. `apply --check --reverse` then proves the capture is faithful **before** the revert destroys the original. Never a whole-file copy: the legacy csproj **is** the compile manifest — every `<Compile Include>` is listed in it by hand — so a pre-merge copy silently drops every file the merge *added*. Never `git stash`: that stack is shared by every worktree of this `.git` |
| 7 | **`merge --ff-only`** | an assertion, not a convenience: it refuses rather than inventing a merge commit on `main`. Plain `git pull` does not refuse |
| 8 | **re-apply the patch**, three-way | and a `finally` re-applies it on **every** exit, including the unexpected ones. A conflicting three-way apply leaves conflict markers that still contain the override's text, so the script checks for `UU` and stops with the resolution printed rather than reporting success. It reads the file for markers here as well: a patch parked from a file that already held them comes back clean, and with them. That resolution has two steps, in this order: edit the markers out first, *then* `git restore --staged -- mbiXaddin/mbiXaddin.csproj`, **not** `git add`. The command records a resolution; it does not make one. Run first, it leaves the markers in the file, and the next run stops at step 2 and keeps the patch. Done in order, it leaves the resolved file unstaged, which is what step 2 of the next run looks for. Run the script again, and it clears the patch and goes on |
| 9 | **prove the tree** | `merge-base --is-ancestor <merge> HEAD`, and `rev-list --left-right --count HEAD...@{u}` must print `0  0`. This closes detached HEAD, divergence, local commits and the wrong-worktree case. Once the add-in carries the web window, the same step stops where its built page is older than its sources, since that page is built in batches (#1969) |
| 10 | **fingerprint the tree** | so step 13 can tell whether anything wrote to it *while the build ran*. Visual Studio flushing an editor buffer held since before the pull is a real second writer |
| 11 | **Excel still closed** | re-asserted: the build rewrites the HKCU registration |
| 12 | **build** `/t:Build`, the registered configuration (Debug in practice), this csproj only | `/t:Compile` leaves the manifests stale. `/t:Rebuild` tears down the registration first and restamps the DLL unconditionally, destroying the signal step 14 depends on. The `.slnx` drags in ten test projects, any one of which can block the build. After the build both of its risks are proven again: no `EXCEL.EXE` has come up, and the registration, read back, still names this checkout. Step 14 hashes the DLL at the path the registration named when the run began, which says nothing if another checkout's build has moved the key since |
| 13 | **re-assert the fingerprint** | a tree that changed around the build voids the run |
| 14 | **prove the DLL moved** — where it should have | only when the range touched something under `mbiXaddin`. A docs-only merge legitimately produces the same bytes, and the first version called that "the 23:20 failure". With `-SkipBuild`, for a build Visual Studio did, the DLL is held against the baseline, which was taken before the pull: if compiled files came in and the DLL still has the baseline's bytes, the script stops and says to build in Visual Studio, **then run the script again with `-SkipBuild`**, rather than judge a build that never ran. That re-run proves the DLL moved against the same kept baseline, and so reaches step 16 and clears the render cache. The first version ended this remedy with `-Verify`, which proves a load and clears nothing: after a stop here, a merged icon fix stayed masked by the old cache whatever the owner ran next. A resumed run also checks the DLL against its **own** start — the HEAD and hash where that run began, held in memory and never written to the baseline file — because the kept baseline alone cannot tell a DLL rebuilt after the stopped run from one built for this run's pull: a new compiled change, pulled by the resumed run, read as *changed* and passed without being in the DLL (#483) |
| 15 | **re-fetch and re-assert `0 0`** | closes the interval. A merge that landed during the run passes every earlier proof |
| 16 | **clear the render cache** if icons moved | its key is the icon manifest version, **not** the build (#63), so bitmaps rendered from the old code can mask a merged icon fix. The deletion is verified, not assumed |
| 17 | **open Excel once, then `-Verify`** | nothing before the reopen says anything about what is running |

The script builds with `/t:Build` on purpose. [`.claude/mbi-review-profile.md`](../.claude/mbi-review-profile.md) §4 says "`/t:Compile`, never `/t:Build`", but that rule is for a reviewer proving a change compiles; see [#65](https://github.com/muhammadbayoumi/Xadd-in/issues/65).

---

## What `-Verify` reads, strongest last

1. **the registration** — where Excel loads from, and whether Office has demoted it (`LoadBehavior 2`
   means the last load *failed*; that is a stop, not something to repair) or put it on Excel's
   Disabled Items list
2. **the binary** — its write time against the upstream's commits, after fetching
3. **the markers** — a string literal the merge introduced, searched in the built binary, with a
   control literal that must be in *every* build. If the control is absent the **search** is broken,
   not the build
4. **the shadow copy** — `%LOCALAPPDATA%\assembly\dl3` holds one copy per build Excel has *loaded*.
   A SHA-256 match against `bin\Debug` is the only check here that speaks about the running process
5. **the log** — one fact only: whether the session that logged started *after* the build

**A check that cannot run is not a pass.** The first version of the verifier reported every *"could
not check"* as a bare warning, so with four of five checks silent and the add-in disabled it said
yes and exited 0. Every such branch now records **UNKNOWN**, printed under its own heading, and the
verdict is a pass only if checks 1, 4 and 5 actually ran.

### What the log cannot do

`AssemblyFileVersion` is hand-edited per release (`Directory.Build.props:31` says so). It read
`1.0.1.78` on both sides of every fix merged on 2026-12-01, and four sessions that day logged it while
running a binary 1h40m old. **The version in the log does not identify a build.** The session start
time is the only build-relevant thing in there.

---

## Ruled out — do not do these

Each was checked on this machine. Several are harmful, not merely wasteful.

| don't | because |
|---|---|
| `git stash` | the stack is shared by every worktree of this `.git`, and other sessions can pop it |
| `git reset --hard`, `git clean -xfd` | destroys the machine-local signing override, which is gitignored and unrecoverable |
| delete `bin` and `obj` | the failure here was stale **source**, never stale intermediates |
| `/t:Rebuild` | slow, and it restamps the DLL whether or not anything compiled — destroying the proof in step 14 |
| build the `.slnx` | a failing test project then blocks a build whose only job is to get the add-in into Excel |
| `nuget restore` every time | `packages.config` was untouched by the merge range; restore only when it changes |
| `use-addin.ps1 -Dev` after a build | a successful full build writes that registration itself |
| `use-addin.ps1 -Repair` routinely | `LoadBehavior 2` is a symptom; repairing a 3 is a no-op that trains you to skip the step that matters |
| clear `%LOCALAPPDATA%\Apps\2.0` | nothing is there. The `\|vstolocal` suffix loads the solution in place; there is no ClickOnce store copy, verified |
| re-accept the VSTO trust prompt | the trust entry keys on (URL, publisher key) and neither changes on a rebuild with the same key |
| bump `addinVersion` | it does not identify a build, and it must move in two files in lockstep or `VersionConsistencyTests` fails |
| delete the SQLite database | it self-invalidates on a DDL fingerprint; deleting it destroys local data for nothing |
| reboot, or repair Office | nothing holds the DLL once `EXCEL.EXE` is gone, and a reboot destroys the evidence that would name the cause |

---

## The honest limit

Everything above is a reading of **one moment**. `bin\Debug` and the single `HKCU` registration are
shared mutable state that Excel re-reads at *every* start, and this procedure leaves no residual
evidence: any later write to `bin\Debug` puts you back where you started, silently.

The durable fix is [#57](https://github.com/muhammadbayoumi/Xadd-in/issues/57) — the add-in logging its
own identity at startup. For a development build that needs no MSBuild plumbing at all:
`Assembly.Location` plus `File.GetLastWriteTime` of it, logged as the first line of every session.
Then every one of checks 2 to 5 collapses into reading line 1 of the log, and a symptom report carries
its own build with it.

Until that lands, this is the check.

---

*Related: [#42](https://github.com/muhammadbayoumi/Xadd-in/issues/42) (the Excel pass),
[#55](https://github.com/muhammadbayoumi/Xadd-in/issues/55) (the log's own reliability),
[#57](https://github.com/muhammadbayoumi/Xadd-in/issues/57) (build identity),
`tools/use-addin.ps1` (switching and repairing the registration).*
