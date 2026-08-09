# Icon-system study — how to resume it

The study tracked in **issue #24** was cut short by a session limit: **2 of 9 agents finished**. Everything needed to finish it is in this folder.

## What is here

| file | what it is |
|---|---|
| `icon-system-study.workflow.js` | the whole study as a Workflow script — 6 map agents, 1 design, 2 adversarial critiques |
| `post-study-agents.js` | renders finished agent results into markdown ready for `gh issue comment` |

## State when it stopped

| phase | agent | status |
|---|---|---|
| Map | `map:pipeline` | ✅ done — posted to #24 |
| Map | `map:cache` | ✅ done — posted to #24 |
| Map | `map:apply` | ❌ not run |
| Map | `map:model` | ❌ not run |
| Map | `map:measured` | ❌ not run |
| Map | `map:failures` | ❌ not run |
| Design | `design` | ❌ blocked — needs the maps |
| Critique | `critique:facts` | ❌ blocked — needs the design |
| Critique | `critique:proportion` | ❌ blocked — needs the design |

The two finished maps are **not lost**: their full content is posted as comments on #24. That is the durable copy — the workflow's own journal lives in a session-scoped temp directory and does not survive.

## Resuming

### Option A — re-run the whole thing (simplest)

```bash
# from the repo root, in Claude Code
```

Invoke the Workflow tool with `scriptPath` set to `tools/study/icon-system-study.workflow.js`. All nine agents run fresh. The two already-posted maps get regenerated; either accept the duplicates or delete the old comments first.

Cost: roughly 700k–900k agent tokens based on the partial run. Wall clock: ~25 min.

### Option B — run only what is missing (cheaper)

Edit `icon-system-study.workflow.js`:

1. In the `dims` array, delete the `map:pipeline` and `map:cache` entries.
2. In the Design agent's prompt, the maps are interpolated from `good`. Paste the two finished maps in from their #24 comments so the design still sees all six dimensions.

Then invoke Workflow with the edited `scriptPath`.

### Same-session resume (only works if the original run is still in scope)

```
Workflow({ scriptPath: "…/icon-study.js", resumeFromRunId: "wf_4406b423-842" })
```

Completed agents replay from cache instantly. This does **not** work in a new session — the run ID and its journal are gone.

## Posting results as they land

`post-study-agents.js` reads the workflow journal and writes one markdown file per finished map agent, tracking what it has already emitted in `posted.json` so re-running only produces new ones.

Point `J` at the new run's `journal.jsonl` (the Workflow tool prints its transcript directory), then:

```bash
node tools/study/post-study-agents.js
gh issue comment 24 --body-file <each file it names>
```

It does not handle the design or critique results — those have a different shape and are worth writing up by hand anyway.

## Ground rules the study runs under

These are in the workflow prompts and should stay there:

- Every claim needs a `file:line` from real code or a quoted line from a real log.
- Where the code documents *why*, capture that reasoning. This codebase puts its rationale in comments and those comments are load-bearing.
- The `map:failures` agent must read `git log` on the subsystem. It has been reworked repeatedly, and a study that re-proposes an approach already tried and reverted is worthless.
- The proportion critic checks **both** directions: cut anything overbuilt, *and* call the recommendation out if it is too timid to remove the structural cause.

## Measurement caveat

All timings in #24 and #13 come from one machine — a 2012 dual-core i5-3337U, 8 GB RAM, running a **Debug** build with Defender active. Counts and proportions are portable; milliseconds are not. The environment comment on #24 has the full specification.
