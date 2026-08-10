export const meta = {
  name: 'icon-system-study',
  description: 'Comprehensive study of the icon system end to end: pipeline, cache, apply path, data model, measured cost, failure modes — then a design with options',
  phases: [
    { title: 'Map',      detail: 'six parallel readers, one per dimension, grounded in real code and real logs' },
    { title: 'Design',   detail: 'synthesise into a study with costed options and a recommendation' },
    { title: 'Critique', detail: 'adversarial review: feasibility, and over-engineering' },
  ],
}

const ROOT = 'C:\\Users\\Muhammad\\Desktop\\Claude\\mbiXaddin'
const LOGS = 'C:\\Users\\Muhammad\\AppData\\Local\\MBI\\mbiXaddin\\Logs'

const MAP_SCHEMA = {
  type: 'object',
  required: ['dimension', 'summary', 'facts', 'costs', 'problems'],
  properties: {
    dimension: { type: 'string' },
    summary: { type: 'string', description: 'what this part of the system actually does, in prose, 150-300 words' },
    facts: {
      type: 'array',
      description: 'concrete verified facts with file:line. These are the raw material for the design phase.',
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
      description: 'anything measurable: counts, timings, allocations, IO. Quote the number and where it comes from.',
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
  },
}

phase('Map')

const common = `You are studying the icon subsystem of a VSTO Excel add-in at ${ROOT}.

This is a STUDY, not a review. The goal is a complete, accurate picture that a design decision can rest on. Read the real code. Quote file:line for every claim. Where the code documents WHY it does something, capture that reasoning — this codebase writes its rationale in comments and those comments are load-bearing.

Do not propose solutions. Another agent does that. Your job is to establish what is true.

Key files (not exhaustive — follow the code):
  mbiXaddin/Infrastructure/Icon/IconService.cs      (~1700 lines: the engine)
  mbiXaddin/Infrastructure/Icon/IconDomain.cs       (IconSyncStatus, IconPathGuard, IconButtonPolicy)
  mbiXaddin/Infrastructure/Icon/RibbonControlAccessor.cs
  mbiXaddin/UI/Commands/IconCommand.cs
  mbiXaddin/UI/Commands/RibbonButtonApplier.cs
  mbiXaddin/Core/UI/RibbonButtonView.cs             (label + state constants)
  Icons/icons_map.json                              (the manifest: 27 controls, StateIcons, PreloadAssets)
  mbiXaddin/mbiXRibbon.cs                           (ApplyInitialIcons, HandleIconStateTransition, the apply timer)
`

const dims = [
  {
    label: 'map:pipeline',
    d: `DIMENSION: the pipeline, end to end.

Trace every stage from process start to an icon appearing on a button: manifest load (local, then remote), version compare, download, index build, prewarm, readiness signalling, first apply. For each stage record what triggers it, what thread it runs on, what it blocks, and what it signals. Establish precisely what gates the FIRST visible icon and what merely happens nearby. Note which stages run on every start versus only on a version change.`,
  },
  {
    label: 'map:cache',
    d: `DIMENSION: caching and memory.

What is cached, keyed by what, held where, invalidated when, and what is the lifetime? Cover the in-memory image cache, the path index, the manifest cache and the negative/missing-file handling. Establish whether anything persists across process restarts and whether that was a deliberate choice. Quantify: how many Image objects are held, at what sizes, and is anything disposed? Look for the basename-keying decision and the collision machinery built around it (ResolveCollisions / BuildDeclaredPathSet) and record exactly what problem that machinery exists to solve.`,
  },
  {
    label: 'map:apply',
    d: `DIMENSION: how an icon reaches a control.

There are several paths and they must be distinguished precisely: the label-keyed StateIcons lookup, the newer explicit state-key mechanism (AssetStates / NotificationStates), the DirectRefresh path, the startup bulk apply, and the RibbonAudit. For each: what selects the file, what happens on a miss, and is the miss visible or silent? Establish the ordering rules and any documented invariants (for example about which layer owns a control's icon). Note where rasterisation can happen on the UI thread.`,
  },
  {
    label: 'map:model',
    d: `DIMENSION: the data model and its authoring surface.

Study Icons/icons_map.json as a schema: ControlName, FileName, ForceRefresh, StateIcons, PreloadAssets, Version. What does an empty-string StateIcons value mean? What does a FileName with no extension mean? Count everything: controls, state keys, unique files, files reachable only through a state. Establish how the manifest is published and how a client decides to re-download it, and what happens when the Version is not bumped. Also establish what validates this file — which checks run at build time (tests) versus only at runtime (RibbonAudit).`,
  },
  {
    label: 'map:measured',
    d: `DIMENSION: measured behaviour from real logs.

Log directory: ${LOGS} (four files: 20260801, 20260806, 20260807, 20260808).

Extract real numbers, not impressions:
  - every "Icons applied N ms after ribbon load" value, with its date and whether that start was online/offline and whether it followed a rebuild
  - how long the render phase itself takes ("Rendered + cached" lines: count them, and measure first-to-last span per startup)
  - per-render cost, and how it differs between the first run after a rebuild and later runs
  - what happens BEFORE the icon phase: quantify the pre-icon startup segment
  - any icon-related WARN/ERROR: collisions, missing files, binding drift, 404s, audit results
Present a table of every startup you can identify with its timings. State the sample size. Where a number varies a lot, say what correlates with it.`,
  },
  {
    label: 'map:failures',
    d: `DIMENSION: failure modes and history.

What can go wrong, and is it visible when it does? Cover: a missing file, a 404 on download, a manifest whose Version was not bumped, a filename collision, a control named in the manifest that does not exist, an icon applied before the manifest is loaded, cancellation mid-sync, and Excel being busy (COM). For each: what the user sees, what the log says, and whether anything self-heals.

Then use git to establish the HISTORY: run \`git log --oneline -40 -- mbiXaddin/Infrastructure/Icon/ Icons/icons_map.json\` and read the messages. This subsystem has been reworked repeatedly. Identify which problems were already attacked, what the fix was, and whether any fix was later reverted or superseded. That history is essential — a design that re-proposes something already tried and abandoned is worthless.`,
  },
]

const maps = await parallel(dims.map(x => () => agent(
  common + '\n' + x.d,
  { label: x.label, phase: 'Map', schema: MAP_SCHEMA }
)))

const good = maps.filter(Boolean)
log(`mapped ${good.length}/${dims.length} dimensions`)

phase('Design')

const design = await agent(
  `You are a senior architect writing a STUDY of the icon subsystem of a VSTO Excel add-in at ${ROOT}.

The owner's words (Arabic): "this problem needs a comprehensive study of the whole icon system". The trigger was startup latency — the ribbon shows unstyled buttons for 3-10 seconds on every start, and 69 s once on a cold start after a rebuild — but they explicitly do NOT want another point fix. They want the system understood and a considered direction.

Here is what six readers established from the real code and real logs:

${good.map(m => `=== ${m.dimension} ===\n${JSON.stringify(m, null, 1)}`).join('\n\n')}

Write the study. Requirements:

1. **Ground everything.** Every claim traces to a file:line or a log measurement from the maps above. If the maps disagree, say so rather than smoothing it over.

2. **Explain the design as it stands, and be fair to it.** This codebase documents its reasoning in comments. Where a decision looks wrong, check whether the comment explains a constraint you would otherwise miss. Several past "obvious improvements" here were tried and reverted.

3. **Separate the symptom from the structure.** Startup latency is the symptom. Say what the structural properties are that produce it, and which of them are inherent to VSTO/Office and which are ours.

4. **Options, costed.** Give 3-5 genuine options spanning effort levels — from the smallest change that helps to a redesign. For each: what it changes, what it wins (with a number where the maps support one), what it costs, what it risks, and what it would break. Include the option of doing nothing where honest.

5. **Recommend one, and say why the others lose.** The owner has repeatedly asked for a clean, DRY solution and for an opinion rather than a menu.

6. **Say what you are NOT confident about** and what measurement would settle it.

Constraints that are real here: C# 7.3, .NET Framework 4.8 for the add-in project (test projects are net8 and can only link files with no VSTO/WinForms dependency), Office COM must be touched only on the UI thread, and the manifest is delivered from a published copy so any schema change needs a version bump and a publish.

Write it as markdown, ready to be committed as a document. Use headings, tables where they carry numbers, and prose where reasoning matters. No bullet-point soup.`,
  { label: 'design', phase: 'Design', schema: {
    type: 'object',
    required: ['title', 'markdown', 'recommendation', 'openQuestions'],
    properties: {
      title: { type: 'string' },
      markdown: { type: 'string', description: 'the full study document, markdown, 1500-3500 words' },
      recommendation: { type: 'string', description: 'one paragraph: the recommended option and the single strongest reason' },
      openQuestions: { type: 'array', items: { type: 'string' } },
    },
  } }
)

phase('Critique')

const critiques = await parallel([
  () => agent(
    `Adversarially review this study of a VSTO add-in's icon subsystem at ${ROOT}.

STUDY:
${design.markdown}

RECOMMENDATION: ${design.recommendation}

Your lens: FACTUAL ACCURACY AND FEASIBILITY. Open the files and check.
  - Does every file:line cited exist and say what the study claims?
  - Are the numbers right? Recompute the counts from Icons/icons_map.json yourself.
  - Would the recommended option actually work under the real constraints: C# 7.3, .NET 4.8, COM on the UI thread only, a manifest delivered from a published copy?
  - Does it conflict with a documented decision in the code, or re-propose something git history shows was tried and reverted? Check \`git log -- mbiXaddin/Infrastructure/Icon/\`.
  - Does the claimed win survive scrutiny — is the work being deferred actually deferrable, or does something need it sooner than the study assumes?

Report only what you can prove. Quote the code.`,
    { label: 'critique:facts', phase: 'Critique', schema: {
      type: 'object',
      required: ['verdict', 'problems'],
      properties: {
        verdict: { type: 'string', enum: ['sound', 'sound-with-corrections', 'flawed'] },
        problems: {
          type: 'array',
          items: {
            type: 'object',
            required: ['severity', 'claim', 'proof', 'correction'],
            properties: {
              severity: { type: 'string', enum: ['critical', 'high', 'medium', 'low'] },
              claim: { type: 'string' }, proof: { type: 'string' }, correction: { type: 'string' },
            },
          },
        },
      },
    } }
  ),
  () => agent(
    `Adversarially review this study of a VSTO add-in's icon subsystem at ${ROOT}.

STUDY:
${design.markdown}

RECOMMENDATION: ${design.recommendation}

Your lens: PROPORTION. The owner has repeatedly and explicitly demanded that nothing reinvent existing machinery and that the cleanest, DRY-est option wins. This subsystem is already ~1700 lines and has been reworked several times.

Attack:
  - Is the recommendation proportionate to the measured problem? The symptom is 3-10 s on a start, and the worst case was a one-off cold start. Quantify what the recommendation actually buys against that.
  - Does it add a mechanism where an existing one could be extended?
  - Does it introduce state that must be invalidated — and is the invalidation rule simpler than the problem it solves?
  - Is any part of it solving a problem the logs show has never occurred?
  - Conversely, and be honest: is the recommendation too TIMID? Does it leave the structural cause in place so the same issue returns the next time someone adds a button state?

Name what you would cut, what you would keep, and whether a different option in the study is the better call.`,
    { label: 'critique:proportion', phase: 'Critique', schema: {
      type: 'object',
      required: ['verdict', 'cut', 'keep', 'betterOption'],
      properties: {
        verdict: { type: 'string', enum: ['proportionate', 'overbuilt', 'too-timid'] },
        cut: { type: 'array', items: { type: 'string' } },
        keep: { type: 'array', items: { type: 'string' } },
        betterOption: { type: 'string', description: 'if another option in the study is the better call, name it and say why; otherwise say the recommendation stands' },
      },
    } }
  ),
])

return { design, critiques: critiques.filter(Boolean), maps: good }
