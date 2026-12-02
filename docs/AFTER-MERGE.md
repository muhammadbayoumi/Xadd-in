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
| 2 | **resume an interrupted run** | a parked patch still on disk means a previous run stopped while holding the signing override. Its existence is the resume flag, and it is restored before anything else moves |
| 3 | **record the baseline** HEAD and DLL | a baseline taken after the pull cannot tell you whether the pull changed anything |
| 4 | **fetch**, and only fetch — *before* the park | every comparison below reads `origin/main`, and only a fetch moves it. Skip this and a 19-commit-stale checkout reports *up to date*. A fetch writes only remote-tracking refs, so it is safe to run first |
| 5 | **name the files that would block** | computed from the **fetched** ref. Computed before the fetch, it affirms a fast-forward that then fails — the first version of the script did exactly that |
| 6 | **park the csproj delta as a patch** | git writes the patch itself (`--output=`), because `Out-File -Encoding utf8` adds a BOM and CRLF that `git apply` refuses. `apply --check --reverse` then proves the capture is faithful **before** the revert destroys the original. Never a whole-file copy: the legacy csproj **is** the compile manifest — 167 explicit `<Compile Include>` items — so a pre-merge copy silently drops every file the merge *added*. Never `git stash`: that stack is shared by every worktree of this `.git` |
| 7 | **`merge --ff-only`** | an assertion, not a convenience: it refuses rather than inventing a merge commit on `main`. Plain `git pull` does not refuse |
| 8 | **re-apply the patch**, three-way | and a `finally` re-applies it on **every** exit, including the unexpected ones. A conflicting three-way apply leaves conflict markers that still contain the override's text, so the script checks for `UU` and stops with the resolution printed rather than reporting success |
| 9 | **prove the tree** | `merge-base --is-ancestor <merge> HEAD`, and `rev-list --left-right --count HEAD...@{u}` must print `0  0`. This closes detached HEAD, divergence, local commits and the wrong-worktree case |
| 10 | **fingerprint the tree** | so step 13 can tell whether anything wrote to it *while the build ran*. Visual Studio flushing an editor buffer held since before the pull is a real second writer |
| 11 | **Excel still closed** | re-asserted: the build rewrites the HKCU registration |
| 12 | **build** `/t:Build`, Debug, this csproj only | `/t:Compile` leaves the manifests stale. `/t:Rebuild` tears down the registration first and restamps the DLL unconditionally, destroying the signal step 14 depends on. The `.slnx` drags in ten test projects, any one of which can block the build |
| 13 | **re-assert the fingerprint** | a tree that changed around the build voids the run |
| 14 | **prove the DLL moved** — where it should have | only when the range touched something under `mbiXaddin`. A docs-only merge legitimately produces the same bytes, and the first version called that "the 23:20 failure" |
| 15 | **re-fetch and re-assert `0 0`** | closes the interval. A merge that landed during the run passes every earlier proof |
| 16 | **clear the render cache** if icons moved | its key is the icon manifest version, **not** the build (#63), so bitmaps rendered from the old code can mask a merged icon fix. The deletion is verified, not assumed |
| 17 | **open Excel once, then `-Verify`** | nothing before the reopen says anything about what is running |

---|---|---|
| 1 | **Excel closed**, proven by the process list | a process loads the assembly **once**; a reopened workbook in a live Excel keeps the old code. A hidden or crashed `EXCEL.EXE` counts. |
| 2 | **record the baseline** HEAD and DLL time | a baseline taken after the pull cannot tell you whether the pull changed anything |
| 3 | **park the local csproj delta as a patch** | the legacy csproj **is** the compile manifest — it lists all 167 `<Compile Include>` items — so restoring a pre-merge copy of it silently drops every file the merge *added*. A whole-file copy is the wrong tool; `git diff` → `git apply --3way` is the right one. Not `git stash`: that stack is shared by every worktree of this `.git`. |
| 4 | **fetch**, and only fetch | every later comparison reads `origin/main`, and only a fetch moves it. Skip this and a 19-commit-stale checkout reports *up to date* |
| 5 | **`merge --ff-only`** | an assertion, not a convenience: it refuses rather than inventing a merge commit on `main`. Plain `git pull` does not refuse |
| 6 | **re-apply the parked patch** | the signing override is machine-local and gitignored (`*.pfx`), so it can never arrive from git. Lose it and the next build fails at signing — *after* writing the DLL |
| 7 | **prove the tree** | `merge-base --is-ancestor <merge> HEAD`, and `rev-list --left-right --count HEAD...@{u}` must print `0  0`. This closes detached HEAD, divergence, local commits and the wrong-worktree case |
| 8 | **fingerprint the tree** | so step 10 can tell whether anything wrote to it *while the build ran*. Visual Studio flushing an editor buffer it has held since before the pull is a real second writer |
| 9 | **build** `/t:Build`, Debug, this csproj only | `/t:Compile` leaves the manifests stale. `/t:Rebuild` tears down the registration first and restamps the DLL unconditionally, which destroys the signal step 11 depends on. The `.slnx` drags in ten test projects, any one of which can block the build |
| 10 | **re-assert the fingerprint** | a tree that changed around the build voids the run |
| 11 | **prove the DLL moved** | against the step-2 baseline, not against the clock. A DLL byte-identical to the pre-pull one, after commits came in, is the 2026-12-01 failure exactly |
| 12 | **re-fetch and re-assert `0 0`** | closes the interval. A merge that landed during the run passes every earlier proof |
| 13 | **clear the render cache** if icons moved | its key is the icon manifest version, **not** the build, so bitmaps rendered from the old code can mask a merged icon fix |
| 14 | **open Excel once, then `-Verify`** | nothing before the reopen says anything about what is running |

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
| `/t:Rebuild` | slow, and it restamps the DLL whether or not anything compiled — destroying the proof in step 11 |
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
