# #1379 stage 5, round 3: the brief for every reviewer

You are reviewing a mock-up of RebarX's Drawing pane in the mbi window of the Xadd-in Excel add-in. This is stage 5 of the `mbi-design` skill. Rounds 1 and 2 ran before you, and their fixes are on the mock.

Let S stand for `<scratchpad>`.

## Read first
- **The skills:**
  - `<skills>/mbi-design/SKILL.md`: stage 5's eleven axes and the six classes (S, T, M, R, G, N);
  - `<skills>/mbi-review/SKILL.md`: how to rank a finding as must fix, should fix or optional.
- **The profile:** `.claude/mbi-design-profile.md` in the worktree, and everything it names:
  - the design system's pin and how to read it;
  - the writing guide;
  - the platform's states.
- **The reference sheet:** `S/review/sheet-v3.md`.

## The mock-up
- **The code:** the worktree `<worktree>` at **72fee667**, on branch `claude/1379-drawing-pane-mock`.
  - The branch never merges.
  - `git diff 6c42ab85..72fee667` is the mock over today's main.
  - Main's files are cited at the SHA the sheet gives.
- **The pictures:**
  - `S/final5/`: 94 single captures at 150 %, 47 states at two sizes each, and `markers.md`, which names every marker;
  - `S/comp-final5/`: the same states composed side by side.
- **The log:** `S/tmp-final5/mbix-1379-o1a.jsonl`, one JSON line per state and size. `S/tmp-try21/mbix-1379-o1a.jsonl` adds the `first=` field for three states.

## Rules
- **Read only.**
  - Change nothing in the worktree.
  - Push nothing, post nothing on GitHub, and message no one.
  - Read-only `gh` and `git` commands are fine.
- **No new captures.** Use the pictures and the log. If a question needs a capture they do not hold, write it in your report as a question for the session that ordered the review.
- **Where to write:** your report goes to `S/review/round3/<your letter>.md`. Scripts, crops and notes go under `S/review/round3/<your letter>/`.
- **Each finding:**
  - an id: your letter, the rank and a number, for example H-M1, H-S2, H-O3;
  - the axis;
  - the claim;
  - the evidence, cited at the SHA: `file:line`, a picture's file with the coordinates, or a line of the log;
  - the fix you would accept.
- **A must fix needs a demonstration:** a picture, a line of the log, or a script's output.
- **Work outside this study** is marked «outside: file it», not fixed.
- **Already filed:** #1591, #1592, #1593, the comment on #1517, and the issues the sheet names. Report one of these only if you find it wrong or incomplete.
- **What you return:** at most 30 lines. Give the counts (must, should, optional), then one line per must and per should. The full report stays in your file.
