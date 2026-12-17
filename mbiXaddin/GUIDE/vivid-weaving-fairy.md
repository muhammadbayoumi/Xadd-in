# Grand System Review & Living User Guide — Senior-Architect Plan

## Context

The mbiXaddin VSTO add-in is metadata-driven: users author 6 system tables on **Google Sheets** →
synced to a **SQLite cache** (`_SYS_*`) → loaded into an **in-memory registry** → drives the Excel
ribbon + export. This session exposed a recurring, dangerous class of defect: the three
representations of a table's schema — **Google Sheet columns ↔ entity `[JsonProperty]` ↔ SQLite DDL** —
are maintained **by hand and drift apart**:

- `EntityToRow` = `JObject.FromObject(entity)`, so every `[JsonProperty]` becomes an INSERT column.
  A model column with no matching DDL column **crashes** `BulkInsert` (the "no column named HEADER_TEXT"
  crash, now fixed via the VIEW_CONFIG consolidation).
- A confirmed live latent instance remains: **`DataMapEntity.RowFilter`** exists only in the entity —
  not in the sheet, not in the DDL — so it can never be populated **and** will crash any non-empty
  `_SYS_DATA_MAP` sync.
- Several columns are wired in code + DB but **absent from the user's sheet**, so their features are
  silently dormant: `SYS_EXPORT_VIEWS.EXPORT_STYLE / GROUP_NAME / SORT_ORDER`,
  `SYS_DATA_SOURCES.RIBBON_CONFIG`.

Beyond schema, the codebase carries large god-classes (11 files >1000 LOC), uneven test coverage, and
inconsistent vocab/naming. And there is no single, always-accurate place that explains the system to
either the **developer** or the **data-entry author**.

**Goal:** a phased, safety-first architectural review that (a) makes schema drift structurally
impossible to ship silently, (b) fixes the known defects, (c) decomposes the god-classes with tests,
and (d) grows a **living, self-truthful in-app guide (`MBIGuideView`)** for both audiences as we go.

## Governing principles

1. **Safety net before surgery** — build the automated drift guard first; then every later change is
   caught if it regresses the schema contract.
2. **Single source of truth** — the entity `[JsonProperty]` set + `ConfigVocabulary` + the DDL are the
   truth; the guard and the guide are *generated from them* so they cannot lie.
3. **Tiny, build-green, one-commit-per-piece** — MSBuild green + `dotnet test` green on every commit
   (established cadence). Reuse before adding: `ConfigValidator`/`ConfigIssue`/`ConfigVocabulary`
   (Core/Configuration), `EtlStyles` (HTML), `MetadataOrchestrator.Tier1SchemaVersion` (schema rebuild),
   `LocalDbManager` (DB access), `UserGuideView` (guide shell).
4. **Guide-as-you-go** — each phase updates the relevant `MBIGuideView` page with real examples.

---

## PHASE 0 — Safety net: schema-integrity guard  *(do first)*

**Deliverable:** an automated three-way check `Sheet ↔ Entity ↔ DDL` that fails loud, not silent.

- New pure helper `SchemaIntegrityCheck` (Core.Configuration, next to `ConfigValidator`): for each SYS
  entity, reflect its `[JsonProperty]` names (reuse the exact pattern in `ConfigValidator.KnownKeys`),
  subtract the deliberate exclusions (`MetadataOrchestrator.SourceExcludeCols`, e.g. `SOURCE_URI`), and
  compare to the live DDL columns via `PRAGMA table_info([_SYS_*])` (through `LocalDbManager`).
  Produce `ConfigIssue`s: **Error** = entity-property-without-column (crash risk, e.g. `RowFilter`);
  **Warning** = column-without-property (dead column).
- Wire it into: (1) `MetadataOrchestrator.EnsureTier1Tables` at startup (log + persistent alert), and
  (2) the ETL **Review Alerts** section (`EtlInfoBuilder.BuildReviewAlerts`) so it shows in the panel.
- Unit tests in `tests/Core.Tests` (feed a fake column set, assert the two mismatch directions).

**Critical files:** `Core/Configuration/SchemaIntegrityCheck.cs` (new),
`Infrastructure/Services/MetadataOrchestrator.cs`, `Infrastructure/Database/LocalDbManager.cs`,
`UI/TaskPane/EtlInfoBuilder.cs`, `tests/Core.Tests/`.

## PHASE 1 — Schema & data-model audit + fixes

- **Fix `RowFilter` orphan** — fold it into the `PROCESS_CONFIG` bag (`MapProcessConfig`) so it needs no
  physical column and is validated like other bags; remove the stray `[JsonProperty("RowFilter")]`.
  (Alternative if row-filtering is unused: delete it — decide during execution.)
- **Dormant columns** — per the review decision, for `EXPORT_STYLE / GROUP_NAME / SORT_ORDER`
  (`_SYS_EXPORT_VIEWS`) and `RIBBON_CONFIG` (`_SYS_DATA_SOURCES`): either add the sheet columns (keep the
  feature) or remove from entity+DDL+sheet (simplify). Any DDL change bumps `Tier1SchemaVersion`.
- **Vocabulary/naming unification** — reconcile `LICENSE_TIER` vs `MIN_LICENSE_REQ`, `SORT_ORDER` vs
  `[ORDER]`; move remaining "Allowed:" doc-comment lists into `ConfigVocabulary` (single source).
- **Config-bag consistency** — confirm every JSON bag (UX/SYS/RIBBON/EXPORT/VIEW/PROCESS/CONTEXT) is
  validated by `ConfigValidator` and rendered in the guide.
- **Ribbon-display duplication** — `LABEL/SCREEN_TIP/SUPER_TIP/ICON` exist as physical columns (Views,
  RibbonControls) AND inside `RIBBON_CONFIG` bags (Definitions, Sources): document the intended split
  or unify on `RibbonDisplayConfig`.

## PHASE 2 — Correctness & robustness audit

- Sweep silent fallbacks (e.g. the linked-view→full-table fallback, now logged) and bare `catch {}`
  outside `_Archive`.
- Extend entity `Validate()` methods + `ConfigValidator` coverage to every bag/field.
- Security pass: `SOURCE_URI` RAM-only handling, licensing gates (tier/region), and confirm
  `IdentityTelemetry` email-harvest path stays DORMANT/consent-gated (GDPR).

## PHASE 3 — Architecture & decomposition (SRP)

Decompose the god-classes into testable units, biggest/most-central first, preserving behavior:
`DataIngestionService` (1676) → download/parse/plan/map/write phases; then `MetadataOrchestrator`
(1314), `PipelineLogger` (1265; removed 2026-07-15, 1ff07e37), `ExportEngine` (1218), `LogViewerPanel` (1629), `IconService` (1361),
`EtlInfoBuilder` (1428), `RibbonContentBuilder` (1157), `LocalDbManager` (1067),
`ValidationOrchestrator` (1032), `RibbonControlService` (1016). Enforce layer boundaries: Core (pure) /
Infrastructure (IO+interop) / UI.

## PHASE 4 — Test coverage

Pure-class wins next: `DataSanitizer`, `ConfigResolver` (same linked-source net8 pattern as
`Core.Tests`); then the units extracted in Phase 3; then a golden-path sync→export integration test.

## PHASE 5 — Observability & UX polish

ETL Info / Console / Review Alerts refinements; finish the logging roadmap's optional phases.

## PHASE 6 *(continuous)* — `MBIGuideView`: the genius living panel

Rename `UserGuideView` → **`MBIGuideView`** (its shell already does dropdown multi-page navigation and
is explicitly built for "Future pages"). Two audiences, tagged per page: **Developer** (how it works)
and **Data-entry** (how to fill the sheets). Pages, **auto-generated from code so they can't go stale**:

- **Schema Reference** (rebuild `SchemaGuidePanel`) — every SYS table's columns generated by reflecting
  the entity `[JsonProperty]` + the DDL, with the Phase-0 guard status inline.
- **Config Bags** — for each bag type (`ExportConfig`, `TableUxConfig`, ...): fields, allowed values
  from `ConfigVocabulary`, and copy-paste JSON examples.
- **Styles & Export** — banner styles (lit swatches, reusing `StyleColor`), VIEW_CONFIG, header/footer,
  multi-line `\n`, the compact `"T_X|V_Y"` linked syntax.
- **Validation / Review Alerts** — what L1–L4 catch, with before/after examples.
- **Workflow** — Google Sheet → sync → registry → ribbon/export, end to end.
- **Troubleshooting** — the real errors seen this session (invalid JSON, `TRUE` vs `true`, linked view
  not applied, schema drift) with fixes.

Rendered with `EtlStyles` (same design system as ETL Info); reachable from the ribbon/TaskPane.
**Critical files:** `UI/TaskPane/Views/UserGuideView.cs` → `MBIGuideView.cs`, `SchemaGuidePanel.cs`,
`UI/TaskPane/EtlStyles.cs`, `UI/TaskPane/TaskPaneManager.cs` (registration/entry point).

---

## Definition of done (every commit)

- `MSBuild /p:Configuration=Debug` green; `dotnet test tests/Core.Tests` green.
- No new schema drift (Phase-0 guard reports clean).
- Touched feature's `MBIGuideView` page updated with a working example.
- One coherent commit per piece; commit messages quote-free; memory updated for non-obvious decisions.

## Verification

- **Build/tests:** MSBuild (VS18 path) + `dotnet test` after each piece.
- **Schema guard:** unit tests for both mismatch directions; live check that `RowFilter` is flagged
  before the fix and clean after.
- **Live Excel smoke (user):** re-sync after a `Tier1SchemaVersion` bump; export an entity/view; open
  `MBIGuideView` and confirm each page renders with correct, current data.
- **Guide truthfulness:** deliberately add a throwaway entity property with no column → the guard flags
  it AND the Schema page shows the drift, proving the guide reflects reality.