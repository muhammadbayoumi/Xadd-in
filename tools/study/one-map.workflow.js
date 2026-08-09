export const meta = {
  name: 'icon-study-one-map',
  description: 'Run ONE dimension of the icon-system study — pass the dimension key as args',
  phases: [{ title: 'Map', detail: 'a single reader, so a session limit can cost at most one agent' }],
}

// One agent per invocation, deliberately. The parallel version of this study lost four agents and both
// critiques to a session limit; the two that survived did so only because they had already been posted
// to the issue. Running one at a time makes every result durable before the next starts.
//
// Invoke with args set to one of: apply | model | measured | failures | pipeline | cache

const ROOT = 'C:\\Users\\Muhammad\\Desktop\\Claude\\mbiXaddin'
const LOGS = 'C:\\Users\\Muhammad\\AppData\\Local\\MBI\\mbiXaddin\\Logs'

const COMMON = `You are studying the icon subsystem of a VSTO Excel add-in at ${ROOT}.

This is a STUDY, not a review. The goal is a complete, accurate picture that a design decision can rest on. Read the real code. Quote file:line for every claim. Where the code documents WHY it does something, capture that reasoning — this codebase writes its rationale in comments and those comments are load-bearing.

Do not propose solutions. A later phase does that. Your job is to establish what is true.

ALREADY ESTABLISHED by two earlier agents — do not re-derive, but do correct anything you find to be wrong:
  - The first visible icon is gated on a chain that never touches the network: local manifest read ->
    one directory scan -> ~125 GDI+ renders -> a UI-thread Post -> IconApplicationPolicy.Decide.
    The remote sync (Lane C) plays no part in the first paint unless there is no local manifest at all.
  - PrewarmIconCache runs INLINE, before readiness is signalled, deliberately: the comment states this
    guarantees the UI-thread apply only ever ASSIGNS cached images, so rendering can never stall Excel.
  - IconsDir is %LocalAppData%\\MBI\\mbiXaddin\\Icons, NOT the repo's Icons/ folder, and nothing seeds
    one from the other. A genuine first run has no local manifest.
  - RebuildIndices is not read-only: on a basename collision it DELETES the shadowing copies on disk.
    FindIconPath keys on basename alone, so the folder inside a manifest path is decorative.
  - Readiness is two separate state mutations (SetIconVersion, then SetIconSyncStatus(Cached)), each
    producing its own snapshot and its own UI-thread Post.

Key files (not exhaustive — follow the code):
  mbiXaddin/Infrastructure/Icon/IconService.cs      (~1700 lines: the engine)
  mbiXaddin/Infrastructure/Icon/IconDomain.cs       (IconSyncStatus, IconPathGuard, IconButtonPolicy)
  mbiXaddin/Infrastructure/Icon/RibbonControlAccessor.cs
  mbiXaddin/UI/Commands/IconCommand.cs
  mbiXaddin/UI/Commands/RibbonButtonApplier.cs
  mbiXaddin/Core/UI/RibbonButtonView.cs             (label + state constants)
  Icons/icons_map.json                              (the manifest)
  mbiXaddin/mbiXRibbon.cs                           (ApplyInitialIcons, HandleIconStateTransition, apply timer)
`

const DIMS = {
  pipeline: `DIMENSION: the pipeline, end to end.

Trace every stage from process start to an icon appearing on a button. For each stage record what triggers it, what thread it runs on, what it blocks, and what it signals. Establish precisely what gates the FIRST visible icon and what merely happens nearby. Note which stages run on every start versus only on a version change.`,

  cache: `DIMENSION: caching and memory.

What is cached, keyed by what, held where, invalidated when, and what is the lifetime? Cover the in-memory image cache, the path index, the manifest cache and the negative/missing-file handling. Establish whether anything persists across process restarts and whether that was deliberate. Quantify: how many Image objects are held, at what sizes, and is anything disposed?`,

  apply: `DIMENSION: how an icon reaches a control.

There are several paths and they must be distinguished precisely: the label-keyed StateIcons lookup, the newer explicit state-key mechanism (AssetStates / NotificationStates), the DirectRefresh path, the startup bulk apply (ApplyAndAuditIcons), and the RibbonAudit. For each: what selects the file, what happens on a miss, and is the miss visible or silent?

Establish the ordering rules and any documented invariants — especially about which layer OWNS a control's icon, since more than one writer exists. Identify every place rasterisation can still happen on the UI thread, and what guards it. Note how RibbonControlAccessor fits in, and what happens when Excel is busy (COM exceptions).`,

  model: `DIMENSION: the data model and its authoring surface.

Study Icons/icons_map.json as a schema: ControlName, FileName, ForceRefresh, StateIcons, PreloadAssets, Version. What does an empty-string StateIcons value mean? What does a FileName with no extension mean (e.g. "Help")? Count everything: controls, state keys, unique files, files reachable only through a state.

Establish how the manifest is published, how a client decides to re-download it, and exactly what happens when the Version is NOT bumped — read the early-return in the sync path. Then establish what VALIDATES this file: which checks run at build time (tests/StateIconCoverageTests.cs) versus only at runtime (RibbonAudit), and what falls through both.`,

  measured: `DIMENSION: measured behaviour from real logs.

Log directory: ${LOGS} (files: 20260801, 20260806, 20260807, 20260808).

IMPORTANT CAVEAT to carry into your findings: all of these come from ONE machine — a Dell Inspiron 3521, Intel i5-3337U (dual-core, 1.8 GHz, 2012 ULV mobile part), 7.9 GB RAM, Windows 11 build 26100, running a DEBUG build with Windows Defender real-time protection enabled. Counts and proportions are portable; milliseconds are not. Say which of your numbers are which.

Extract real numbers, not impressions:
  - every "Icons applied N ms after ribbon load" value, with date, and whether that start was online/offline and whether it followed a rebuild
  - how long the render phase itself takes ("Rendered + cached" lines: count them, and measure first-to-last span per startup)
  - per-render cost, and how it differs between the first run after a rebuild and later runs
  - what happens BEFORE the icon phase: quantify the pre-icon startup segment
  - any icon-related WARN/ERROR: collisions, missing files, binding drift, 404s, audit results (Found/Missing/Orphans)
Present a table of every startup you can identify with its timings. State the sample size. Where a number varies a lot, say what correlates with it.`,

  failures: `DIMENSION: failure modes and history. THIS IS THE MOST IMPORTANT DIMENSION.

Part 1 — failure modes. What can go wrong, and is it visible when it does? Cover: a missing file, a 404 on download, a manifest whose Version was not bumped, a filename collision, a control named in the manifest that does not exist, an icon applied before the manifest is loaded, cancellation mid-sync, and Excel being busy (COM). For each: what the user sees, what the log says, and whether anything self-heals.

Part 2 — history. Run:
    git log --oneline -60 -- mbiXaddin/Infrastructure/Icon/ Icons/icons_map.json mbiXaddin/UI/Commands/IconCommand.cs
and read the messages. Then use \`git show <sha>\` on the ones that look substantial.

This subsystem has been reworked repeatedly. Identify which problems were already attacked, what each fix was, and — critically — whether any approach was TRIED AND LATER REVERTED OR SUPERSEDED. A design that re-proposes an abandoned approach is worthless, so this list is the single most valuable output of the whole study. Where a commit message explains why something was undone, quote it.`,
}

const key = String(args || '').trim()
if (!DIMS[key]) throw new Error('args must be one of: ' + Object.keys(DIMS).join(' | ') + ' — got: ' + JSON.stringify(args))

const SCHEMA = {
  type: 'object',
  required: ['dimension', 'summary', 'facts', 'costs', 'problems'],
  properties: {
    dimension: { type: 'string' },
    summary: { type: 'string', description: 'what this part of the system actually does, in prose, 150-300 words' },
    facts: {
      type: 'array',
      items: {
        type: 'object',
        required: ['fact', 'where'],
        properties: {
          fact: { type: 'string' },
          where: { type: 'string', description: 'file:line' },
          why: { type: 'string', description: 'the documented rationale, if the code states one' },
        },
      },
    },
    costs: {
      type: 'array',
      items: {
        type: 'object',
        required: ['what', 'measure', 'source'],
        properties: { what: { type: 'string' }, measure: { type: 'string' }, source: { type: 'string' } },
      },
    },
    problems: {
      type: 'array',
      items: {
        type: 'object',
        required: ['problem', 'evidence', 'severity'],
        properties: {
          problem: { type: 'string' },
          evidence: { type: 'string', description: 'file:line or a quoted log line' },
          severity: { type: 'string', enum: ['critical', 'high', 'medium', 'low'] },
        },
      },
    },
    reverted: {
      type: 'array',
      description: 'failures dimension only: approaches tried and later reverted or superseded',
      items: {
        type: 'object',
        required: ['approach', 'commit', 'whyUndone'],
        properties: { approach: { type: 'string' }, commit: { type: 'string' }, whyUndone: { type: 'string' } },
      },
    },
  },
}

phase('Map')
log('running dimension: ' + key)

const result = await agent(COMMON + '\n' + DIMS[key], { label: 'map:' + key, phase: 'Map', schema: SCHEMA })

return result
