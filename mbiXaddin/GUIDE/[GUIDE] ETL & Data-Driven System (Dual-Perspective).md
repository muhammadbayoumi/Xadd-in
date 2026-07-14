# mbiXaddin — ETL & Data-Driven System Guide (Dual-Perspective)

> **Living documentation.** The add-in is a *data-driven engine*: almost nothing is hard-coded. Six
> authoring tables in Google Sheets (the `SYS_*` sheets) describe **what** tables exist, **what** columns
> they have, **where** the data comes from, **how** to map it, and **how** to present it. The engine reads
> those sheets, syncs the real data into a local SQLite database, and renders it in Excel.
>
> This guide has **two readers**:
> - 🧑‍💻 **The Developer** — needs the rules, schema, state logic, and "why did this happen" diagnostics.
> - 🧑‍🔧 **The Data-Entry Operator** — needs "how do I fill this in", what the errors mean, and why it matters.
>
> Source of truth for the engine internals: `DataIngestionService`, `SyncManager`, `MetadataOrchestrator`,
> `LocalDbManager`, `PipelineDomain` (event/alert vocabulary), and the six `Core/Entities/*Entity.cs` files
> (each carries its own embedded column reference).

---

## 1. THE UNIFIED FEATURE & TABLE MATRIX (10-second lookup)

> **Naming:** the Google-Sheet tabs you edit are named `SYS_*` (no leading underscore). The engine mirrors
> them into local SQLite as `_SYS_*` (leading underscore), alongside the runtime tables. So `SYS_DATA_MAP`
> (sheet) ⇄ `_SYS_DATA_MAP` (database).

### 1a. Authoring tables (you edit these in Google Sheets)

| Table / Feature | State | Why this state? | Developer impact (core rule) | Operator impact (key action) |
|---|---|---|---|---|
| **SYS_DEFINITIONS** (`TableDefinitionEntity`) | 🟢 Active | Root of the model — every entity is declared here | `ENTITY_KEY` = PK; `STORAGE_STRATEGY` decides write mode; `LICENSE_TIER`/`IS_ACTIVE` gate the whole table | Declare each table once: its key, strategy, and access tier |
| **SYS_SCHEMA_RULES** (`SchemaRuleEntity`) | 🟢 Active | Defines the physical columns + integrity | FK→`ENTITY_KEY`; `IS_PK`/`IS_MANDATORY`/`DATA_TYPE`/`LICENSE_TIER`/`IS_VISIBLE` drive DDL, masking, validation | Define every column of every table and its type/visibility |
| **SYS_DATA_SOURCES** (`DataSourceEntity`) | 🟢 Active | Says WHERE data comes from | FK→`ENTITY_KEY`; `SOURCE_URI`+`PROFILE_KEY`+`IS_ACTIVE`+`MIN_LICENSE_REQ`+`SOURCE_REGION` gate the fetch | Point each table at a published Google-Sheet TSV; one table can have many sources |
| **SYS_DATA_MAP** (`DataMapEntity`) | 🟢 Active | Maps source columns → schema columns | Keyed by `PROFILE_KEY`; `SOURCE_EXPRESSION`/`SOURCE_TYPE`/`MATCH_MODE`/`TRANSFORM_CHAIN` build the row map | Tell the engine which source header fills which target column |
| **SYS_EXPORT_VIEWS** (`ExportViewEntity`) | 🟢 Active | Presentation layer for exports | `VIEW_KEY`, `COLUMNS`, `ALIASES` shape what the user sees on export | Choose which columns/labels appear when data is written to a sheet |
| **SYS_RIBBON_CONTROLS** (`RibbonControlEntity`) | 🟢 Active | Data-driven ribbon buttons/menus | `ACTION_CLASS` decides the node behaviour (Export/Download/Stream/Library) | Add ribbon buttons/menus without code |

### 1b. Runtime tables (the engine writes these — do **not** hand-edit)

| Table | State | Why it exists | Developer impact | Operator impact |
|---|---|---|---|---|
| **`_SYS_SYNC_STATE`** | 🟢 Active | One row per (entity, source): last version, hash, tier, row count, status | Atomic write stamps it **only** when data commits (`#6/#7`) | You never touch it; it's how "Up to Date" is decided |
| **`_SYS_PIPELINE_LOG`** | 🟢 Active | The **EVENT** trace of every run (`EVENT_TYPE` = `SYNC_START`, `MAP_RESOLVE`, `INGEST`…) | Vocabulary in `PipelineEventType`/`PipelineEventTypes` | Feeds the live ETL Console/trace you watch during sync |
| **`_SYS_PERSISTENT_ALERTS`** | 🟢 Active | Durable **ALERTS** that survive across runs (`ALERT_TYPE` = `PK_MISSING`…) | Registry = `AlertCatalog`; deduped by `ALERT_TYPE` | The "Review Alerts / Fix in Sheet" list in the ETL Inspector |
| **`_SRC`** (hidden column on every data table) | 🟢 Active | Row provenance — which source produced each row (`#8`) | `EnsureProvenanceColumn` + `DeleteRowsForSource`; stripped from exports | Invisible; lets removing a source delete **only** its rows |

### 1c. Cross-cutting rules & features (the engine behaviour)

| Feature | State | Why this state? | Developer impact | Operator impact |
|---|---|---|---|---|
| **Decision fingerprint v2** (`DecisionFingerprint`) | 🟢 Active (`#5`) | Detects real content changes | Length-prefixed SHA-256 over source+mappings+schema; lazy v1→v2 migration | Editing a mapping/type **without** bumping `VERSION_TAG` still re-syncs |
| **Atomic write + streaming** (`#6/#7`) | 🟢 Active | 32-bit OOM protection + no half-writes | One transaction: truncate+write+state; source streamed to a staging file, peak = one batch | Large sheets sync without crashing; a failed sync never leaves a half-empty table |
| **Multi-source ReplaceAll rebuild** (`#9-full`) | 🟢 Active | Keeps a table coherent across N sources | `RebuildEntityReplaceAll`: truncate once + write all + commit once (all-or-nothing) | Change one region's sheet → the whole table rebuilds atomically |
| **Metadata cache-vs-live** (`#1`) | 🟢 Active | A 24h cache must not act "live" | `MetadataOrigin{Live,Cache}`; only a **live** refresh may delete orphans | Offline still works; deletions defer to the next online sync |
| **License-tier gating** | 🟢 Active | Premium data must not leak | Table+column+source tiers; higher-tier columns masked at ingest, teased at render | A Free user sees "Upgrade Required" placeholders, not real premium data |
| **Region gating** | 🟢 Active | Restrict sources by geography | `SecurityContext.IsRegionMatch(SOURCE_REGION)` | Set `SOURCE_REGION` to an ISO code or `GLOBAL` |
| **SyncFreq scheduling** | 🟡 Active / Conditional | Only bites non-`Manual` sources | Fingerprint is checked **before** the freq gate, so a version change overrides the schedule (`#4`). ⚠️ The `DataSourceEntity` inline comment "SyncFreq NOT used" is **stale** | `Daily`/`Weekly` skip if recently synced; `Manual` = only on demand |
| **Duplicate `SOURCE_KEY` alert** | 🟢 Active | `SOURCE_KEY` must be globally unique | Global `GroupBy`; count>1 → persistent Error alert (provenance would be ambiguous) | Never reuse a `SOURCE_KEY` across rows |
| **Publish-race version echo** | 🔴 Inactive (cancelled) | Owner dropped it from the plan | Not implemented — publisher discipline covers it | N/A |
| **`SourceType` = RestApi / LocalSqlite** | 🔴 Declared, not wired | Enum values reserved for the future | Fetch path currently streams HTTP TSV only | Use `GoogleSheetTsv` (published TSV) |

---

## 2. THE DEVELOPER PERSPECTIVE (Under the Hood)

### 2.1 System architecture & constraints

**The dependency chain (a source cannot be synced unless every link is valid):**

```
SYS_DEFINITIONS.ENTITY_KEY  ◄── SYS_SCHEMA_RULES.ENTITY_KEY        (columns of the table)
        ▲                   ◄── SYS_DATA_SOURCES.TARGET_ENTITY_KEY (where data comes from)
        │                          │
        │                          └─ PROFILE_KEY ──► SYS_DATA_MAP.PROFILE_KEY (how to map)
        └───────────────────────── SYS_EXPORT_VIEWS.ENTITY_KEY / SYS_RIBBON_CONTROLS (presentation)
```

- **`SYS_DEFINITIONS`** — `ENTITY_KEY` is the PK. `STORAGE_STRATEGY ∈ {ReplaceAll, MergeUpsert, Append}`
  (`UpdateStrategy`, default `MergeUpsert`). `LICENSE_TIER` + `IS_ACTIVE` gate the whole entity at
  `IngestEntityAsync` **GATE 1**.
- **`SYS_SCHEMA_RULES`** — one row per physical column. `IS_PK`, `IS_MANDATORY`, `DATA_TYPE`,
  `LICENSE_TIER`, `IS_VISIBLE` drive the generated DDL (`SqlBuilderService`), the physical `BuildSchemaHash`
  drift check, tier masking, and validation. A **PK column with no mapping** raises `PK_MISSING` and blocks sync.
- **`SYS_DATA_SOURCES`** — 10 columns (see the embedded reference in `DataSourceEntity.cs`). `SOURCE_KEY`
  is the global PK; `SOURCE_URI` must be `http(s)`/TSV; `PROFILE_KEY` selects the mapping; blank/`DEFAULT`
  resolves to the target entity (`ResolveProfileKey`).
- **`SYS_DATA_MAP`** — keyed by `PROFILE_KEY`. `TARGET_ATTRIBUTE_KEY` must exist in `SYS_SCHEMA_RULES` or the
  mapping is **silently ignored** and raises `ORPHAN_MAPPING`.

### 2.2 State logic & activation

| Gate | Where | Turned ON/OFF by |
|---|---|---|
| Table allowed | `IngestEntityAsync` GATE 1 | `LICENSE_TIER` (tier check) + `IS_ACTIVE` |
| Has active sources | GATE 1b | any `SYS_DATA_SOURCES` row with `IS_ACTIVE=true` |
| Source eligible | `IsSourceEligible` | `MIN_LICENSE_REQ` (tier) + `IS_ACTIVE` + `IsRegionMatch(SOURCE_REGION)` |
| Needs re-ingest | `SourceNeedsReingest` | tier-stale **or** `DecisionFingerprint` v2 changed (no download needed) |
| Sync due | `IngestionSkipPolicy` + `GetSyncInterval` | `CONTEXT_PROPS.SyncFreq` vs `_SYS_SYNC_STATE.SyncedAt` — **checked after** the fingerprint, so a content change overrides the schedule |

### 2.3 Rule engine & triggers (trace the logic)

- **"If a PK column in `SYS_SCHEMA_RULES` has no `SYS_DATA_MAP` row → block."** `ValidateMappingCompleteness`
  fails; a `PK_MISSING` persistent alert is raised; the source returns `Fail` (no write).
- **"If a mapping targets a column not in the schema → ignore it + warn."** `BuildExecutionPlan` skips the
  action and raises `ORPHAN_MAPPING`.
- **"If `STORAGE_STRATEGY=ReplaceAll` and the entity has >1 source → atomic rebuild."** A pre-scan
  (`SourceNeedsReingest`, no downloads) decides; if **any** eligible source changed, **all** eligible
  sources are force-ingested and written in ONE transaction (`RebuildEntityReplaceAll`). Any single failure
  rolls the whole rebuild back — the previous generation stays intact.
- **"If a source is removed from the sheet → delete only its rows."** `CleanOrphanStates` calls
  `DeleteRowsForSource(_SRC=key)` — but **only** under a *live* metadata refresh (`AllowOrphanCleanup`);
  an offline/cache run defers deletion (owner rule: never wipe an offline user's data).
- **"If the source is large → never OOM."** The download **streams** to a staging file (peak ≈ one HTTP
  buffer); Phase 2 reads it row-by-row and writes bounded batches inside the atomic session. The write lock
  is held only over local disk→DB, never the network.

### 2.4 The two observability axes

| Axis | Table | Vocabulary | Purpose |
|---|---|---|---|
| **EVENT** | `_SYS_PIPELINE_LOG.EVENT_TYPE` | `PipelineEventType` → `PipelineEventTypes.ToToken` (`SYNC_START`, `MAP_RESOLVE`, `INGEST`, `ROW_DROP`, `TYPE_CONVERT_FAIL`…) | The chronological trace of one run (live ETL Console) |
| **ALERT** | `_SYS_PERSISTENT_ALERTS.ALERT_TYPE` | `AlertCatalog` (`PK_MISSING`, `MANDATORY_UNMAPPED`, `ORPHAN_MAPPING`, `KEY_SPACES`, `SCHEMA_CHANGED`, `INVALID_JSON`, `VALIDATION_FAIL`, `VALIDATION_WARN`) | Durable, deduped issues shown in the ETL Inspector's "Review Alerts" |

Each `AlertDescriptor` carries `Category` (`UserData` = fix in sheet, `Configuration` = cross-sheet fix,
`System` = restart/admin), `DefaultSeverity`, a badge, and a plain-language `Description`. **Adding an alert
= one entry in `AlertCatalog`.**

### 2.5 Debugging & troubleshooting ("Why did this happen?")

> The DB is `%LOCALAPPDATA%\<vendor>\<storage>\Data\<storage>_Local.db` (see `Paths.DatabaseFullPath`).
> `_SRC` and `SOURCE_URI` are internal — expect them to be hidden/stripped in exports.

| Symptom | Root-cause query |
|---|---|
| "Table is empty after sync" | `SELECT SourceKey, SyncStatus, RowCount FROM _SYS_SYNC_STATE WHERE EntityKey='T_X';` — 0/absent rows means every source skipped or failed |
| "It says Up to Date but the sheet changed" | Compare the stored fingerprint: `SELECT DecisionHash FROM _SYS_SYNC_STATE WHERE EntityKey='T_X';` — if it starts `v2:` and didn't change, the *data-determining* inputs didn't change (headers-only edits don't count) |
| "Which source produced this bad row?" | `SELECT _SRC, COUNT(*) FROM T_X GROUP BY _SRC;` |
| "What went wrong this run?" | `SELECT EVENT_TYPE, MESSAGE FROM _SYS_PIPELINE_LOG WHERE ENTITY_KEY='T_X' ORDER BY rowid DESC LIMIT 50;` |
| "What persistent issues are open?" | `SELECT ALERT_TYPE, SEVERITY, MESSAGE FROM _SYS_PERSISTENT_ALERTS WHERE ENTITY_KEY='T_X';` |
| "Column came out all NULL" | Look for `MAP_FAIL` (header not found) or `TYPE_CONVERT_FAIL` events for that column |

---

## 3. THE DATA-ENTRY OPERATOR PERSPECTIVE (No-Code Guide)

> You work **only** in the Google Sheets (`SYS_*` tabs). You never touch the database or the code.

### 3.1 The four-step recipe to make a new data table appear in Excel

**1) Declare the table — `SYS_DEFINITIONS`**

| ENTITY_KEY | STORAGE_STRATEGY | LICENSE_TIER | IS_ACTIVE |
|---|---|---|---|
| `T_MATERIAL_PRICES` | `MergeUpsert` | `Free` | `true` |

- **Why it matters:** nothing exists until it's declared here.
- **Strategy cheat-sheet:** `ReplaceAll` = wipe & reload every sync · `MergeUpsert` = update-or-insert by PK
  (best for multi-region) · `Append` = keep adding rows.

**2) Define the columns — `SYS_SCHEMA_RULES`** (one row per column)

| ENTITY_KEY | ATTRIBUTE_KEY | DATA_TYPE | IS_PK | IS_MANDATORY | IS_VISIBLE |
|---|---|---|---|---|---|
| `T_MATERIAL_PRICES` | `item_code` | `Text` | `true` | `true` | `true` |
| `T_MATERIAL_PRICES` | `unit_price` | `Number` | `false` | `true` | `true` |

- **Why it matters:** this becomes the real table structure. **Every table needs exactly one PK.**

**3) Point at the data — `SYS_DATA_SOURCES`**

| SOURCE_KEY | TARGET_ENTITY_KEY | PROFILE_KEY | SOURCE_URI | IS_ACTIVE | DISPLAY_LABEL |
|---|---|---|---|---|---|
| `T_MATERIAL_PRICES_KSA_2025` | `T_MATERIAL_PRICES` | `KSA_2025` | `https://docs.google.com/…/export?format=tsv&gid=…` | `true` | `KSA Prices Q1 2025` |

- **Why it matters:** this is the live feed. Publish your sheet via **File → Share → Publish to web → TSV**.

**4) Map the columns — `SYS_DATA_MAP`**

| PROFILE_KEY | TARGET_ATTRIBUTE_KEY | SOURCE_EXPRESSION | SOURCE_TYPE |
|---|---|---|---|
| `KSA_2025` | `item_code` | `Item Code` | `Header` |
| `KSA_2025` | `unit_price` | `Price (SAR)` | `Header` |

- **Why it matters:** the engine can't guess which sheet column is which. `SOURCE_EXPRESSION` = the **exact
  header text** in your source sheet.

Press **Sync** in the ribbon → the table appears in Excel.

### 3.2 Do's and Don'ts (these cause errors)

| ✅ Do | ❌ Don't |
|---|---|
| Give every table exactly one `IS_PK=true` column | Leave the PK unmapped in `SYS_DATA_MAP` → **`PK_MISSING`**, sync blocked |
| Make `SOURCE_EXPRESSION` match the source header **exactly** | Mistype the header → the column comes out empty (`MAP_FAIL`) |
| Keep `SOURCE_KEY` globally unique | Reuse a `SOURCE_KEY` → **duplicate-key** Error alert |
| Use `snake_case` for `ATTRIBUTE_KEY` | Put spaces in keys → **`KEY_SPACES`** warning |
| Write valid JSON in config cells | Malformed JSON (missing quote / trailing comma) → **`INVALID_JSON`** |
| Reference an existing `ENTITY_KEY` | Point a source at a table that isn't declared → nothing syncs |

### 3.3 Error Resolution Center (plain language)

| You see | What it means | How to fix |
|---|---|---|
| **PK** `PK_MISSING` | Your table's primary-key column has no mapping | Add a `SYS_DATA_MAP` row for the PK column |
| **REQ** `MANDATORY_UNMAPPED` | A required column has no mapping → rows would be blank there | Add a mapping row for that column |
| **ORPHAN** `ORPHAN_MAPPING` | A mapping points at a column that doesn't exist in `SYS_SCHEMA_RULES` | Fix the `TARGET_ATTRIBUTE_KEY` spelling or add the column to the schema |
| **JSON** `INVALID_JSON` | A config cell (`CONTEXT_PROPS`, `RIBBON_CONFIG`, `EXPORT_CONFIG`, `UX_CONFIG`) has bad JSON | Check for missing quotes, trailing commas, or an array where an object was expected |
| **SPACES** `KEY_SPACES` | An `ATTRIBUTE_KEY` contains spaces | Rename it to `snake_case` |
| **SCHEMA** `SCHEMA_CHANGED` | You added/removed/renamed a column since last sync | Informational — the DB adjusted; check your export views still list valid columns |
| **VALID** `VALIDATION_FAIL/WARN` | A row failed an entity validation rule | Read the message — it names the exact field and fix |
| "Table appears **empty**" | Every source was skipped (inactive / wrong region / higher tier) or failed to download | Check `IS_ACTIVE=true`, your license tier, `SOURCE_REGION`, and that the TSV URL opens in a browser |
| "Shows **Upgrade Required**" | The table/column needs a higher license tier than yours | Expected — premium data is masked for lower tiers |

---

## 4. DYNAMIC SYSTEM BEHAVIOR (the "Why" flow)

```
OPERATOR presses Sync (or startup)
        │
        ▼
[SyncManager.ExecuteAsync]  ── single coordinator: network probe + license re-check
        │
        ▼
[Metadata refresh]  live?  ──no──►  serve CACHE (MetadataOrigin.Cache) → NO orphan deletions this run
        │ yes (Live)
        ▼
For each ENTITY → IngestEntityAsync
        │
        ├─ GATE 1: table allowed?      ──no──►  render as teaser ("Upgrade Required"), skip
        ├─ GATE 1b: any active source? ──no──►  table left empty (logged)
        │
        ▼  PHASE 1 (parallel, ≤2–3 downloads)  — per source
        ├─ eligible? (tier + IS_ACTIVE + region) ──no──►  Skip (not a failure)
        ├─ content changed? (fingerprint v2, no download) ──no──►  Skip "Up to Date"
        │        └─ else, SyncFreq gate: due? ──no──► Skip "Not Due"   (version change overrides this)
        ├─ STREAM download → staging file (peak = 8 KB) ; empty? ──►  Fail "empty response"
        ├─ read header → build plan → validate
        │        └─ PK unmapped? ──►  Fail + PK_MISSING alert
        │        └─ orphan mapping? ──►  warn + ORPHAN_MAPPING (column ignored)
        ▼  PHASE 2 (sequential, atomic)  — per source, ONE transaction
        ├─ read staging file row-by-row → map → bounded batches → WriteBatch
        │        └─ TYPE_CONVERT_FAIL / TRANSFORM_FAIL ──►  cell stored NULL + event
        ├─ 0 valid rows? ──►  roll back, keep old data, DON'T advance version
        ├─ commit: truncate(if ReplaceAll)+rows+state, ALL-or-NOTHING
        │        (multi-source ReplaceAll → RebuildEntityReplaceAll: all sources in ONE tx)
        ▼
[stamp _SYS_SYNC_STATE]  version + hash + tier + row count  (only on a committed write)
        │
        ▼
DATA VISIBLE IN EXCEL  +  EVENTS in _SYS_PIPELINE_LOG  +  open issues in _SYS_PERSISTENT_ALERTS
```

**One-line summary of the "why":** a table only fills when *declared → schema'd → sourced → mapped*, the
user's *tier/region* allow it, the *content actually changed* (or is scheduled/forced), and the write
*commits atomically* — and every decision along the way is traceable in the two observability tables.

---

### Appendix — where to read more

- Per-column references: the embedded guide at the bottom of each `Core/Entities/*Entity.cs`.
- Event/alert vocabulary: `Infrastructure/Pipeline/PipelineDomain.cs` (`PipelineEventType`, `AlertCatalog`).
- The rendered ETL Inspector: `UI/TaskPane/EtlInfoBuilder.cs` (Info view) + `EtlConsoleBuilder.cs` (live trace).
- Sync internals & data-safety defects (#1–#10, #13): `docs/SYNC_VERSION_CHANGE_ARCHITECTURE_REVIEW_AR.md`.
