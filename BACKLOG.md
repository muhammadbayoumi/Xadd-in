# Backlog — ribbon performance & startup

Everything found while investigating "the buttons are slow" (6 Aug 2026). Nothing here is lost;
items move between sections rather than being deleted.

Status legend: 🔴 live · 🟡 dormant (real, but currently unreachable) · ✅ done · ❌ refuted

---

## ✅ Done

| # | Item | Commit |
|---|------|--------|
| 1 | `mnuVendor` / `mnuSubContractor` missing `Dynamic = true` — both menus were permanently empty in every region, silently | `24537bb` |
| 2 | One shared row reader for both menu builders (`MenuRowReader`) — the two `ReadRows` were byte-identical after the SELECT | `727335a` |
| 3 | Menu-build stopwatch in `FillMenu` | `609f713` |
| 4 | Icon-apply timer (ribbon load → first apply) | `c58bf4f` |
| 5 | Log every menu build at Debug, not only slow ones — a threshold alone is not a measurement | `3a18a2c` |
| 6 | Actions gated on the registry being primed instead of full boot; both rejection paths promoted Debug → Warning | `61793f8` |
| 7 | `INotificationCenter` + ribbon notification button; staleness notice as its first caller | `738c89d` |
| 8 | Icons render concurrently with the registry prime instead of after it (~3.5 s off startup) | `72b17b4` |
| 9 | `report.Complete()` before `ToSnapshot` — every `DataSyncReport` had `FinishedAt = null` and `Duration = 0`, so the status bar always read "Done (0.0s)" | `a9cbd44` |
| 10 | Notification list: always-visible control, one row per notice, per-row dismissal, state carried by the icon; 5 files consolidated to 3 | `f50d51e` |
| 11 | `IsUserAction` carried to `DataSyncReport`; no staleness notice for a sync the user started | `ae6707b` |
| 12 | **A** — icon stage moved to first in the pipeline (it was still behind the licence seed opening SQLite) | below |
| 13 | **B** — `PrewarmIconCache` now warms `PreloadAssets` and entries without a `ControlName` | below |
| 14 | **C** — required-update sweep made reversible; only what it switched off is restored | below |
| 15 | **D** — zero filename collisions in the repo | below |
| 16 | **E** — `IsExportTreeNode` excluded from the footer count | below |
| 17 | **F** — "Update Table" now reports its outcome via `SetDataSync` | below |
| 18 | `StateIcons` can key off an explicit state instead of the label, so a fixed-label control keeps the manifest as its source of truth | `7f51e32` |
| 19 | Filename collisions are now RESOLVED, not just logged — the manifest names the survivor and the stale copies are deleted | `ee9db73` |
| 20 | Region-driven country tabs restored, with all nine dormant defects fixed as part of it | `47b9f1f` |
| 21 | Assets button driven through `RibbonButtonView` + `RibbonButtonApplier` like its four siblings — drops a hand-rolled UI marshaller, an uncancellable settle timer and the missing `RibbonText.Clamp` (277 → 159 lines) | `3a164b6` |
| 22 | A 404 on the asset manifest no longer reports "No connection" — `StatusCode` was carried and discarded | `9278330` |
| 23 | Owners could re-enable controls **through** a required-update lock (`RebindAllButtons`, `NotificationPresenter.Render`); the blind restore could not undo it | `84df11c` |
| 24 | "Update Table" tooltip always claimed 0.0s — the report was built after the work it was timing | `fc3db85` |
| 25 | `StateIconCoverageTests` extended to the explicit-state controls; `AssetButtonView` covered (21 cases) | `84df11c`, `88cdd89` |

---

## 🔴 Open — measured, worth doing

_Items A-F are all fixed; see the Done table. What follows is what remains._

### The asset channel is delivery-only — that is the design, not a gap
A review agent flagged "nothing consumes `TryGetAssetPath`" as critical and it was escalated without
checking the premise. It is wrong. The channel was specified as **delivery only**: verify on each
start that the files on the machine match what is published, fetch what changed, and let the button
report it. Each file is then read by a different feature, and those features may not exist yet. An
unconsumed asset is a normal state here, exactly as an unread icon is.

What the channel deliberately does NOT do, unlike icons: no rendering, no assignment, no cache warm,
no gate in the boot pipeline. Lane D runs alongside the others and opens nothing.

`countriesV4.json`'s first consumer is the Region list behind `ddRegion` (#854): `CountryCatalog`
reads its names and ISO keys, and the table and hard-coded values it replaced are gone.

### Confirm the icon gap on a real start
The stage was moved twice: first ahead of the metadata prime (~3.5 s), then ahead of the licence
seed that opens SQLite (~1.4 s more). Measured before the second move: 5642 ms, of which 2.8 s was
everything ahead of the stage and 2.6 s the icon work itself. Expect roughly 3 s now, and the floor
is the render — cutting further means rendering fewer icons at startup, not reordering.

### ~~Runtime icon duplicates~~ — ✅ fixed in `ee9db73`
`RebuildIndices` detected collisions and only logged them; it now resolves them. The manifest names
which relative path is correct, that copy survives and the rest are deleted — and only when the
manifest names exactly one of them, so an ambiguous case is never resolved by guessing.

Dry-run against the real runtime folder before shipping: 103 files, 49 colliding basenames, **all 49
resolved unambiguously**, none ambiguous, none unnamed. 103 → 54, matching the manifest exactly.

Tracked with the startup gap in [#13](https://github.com/muhammadbayoumi/Xadd-in/issues/13).

## 🟡 Dormant — ✅ all fixed and the feature is back on (47b9f1f)

The two parking flags are gone. Every item below was fixed as part of re-enabling, not just
unparked.

| Item | Resolution |
|------|-----------|
| `ALL` hid both country tabs — **the root bug** | ALL now shows both, matching `IsVisibleInRegion` |
| No fallback `ActivateTab` when hiding | A tab about to be hidden hands focus to `tabRateX` first |
| `RibbonUI` dereferenced without a null check | `ActivateTabSafely` null-guards it |
| Hard-coded `"tabEgypt"` literals | Uses `tab.Name` |
| `ActivateTab` failures logged at Debug | Now Warning, so they survive the shipped file log |
| Country list duplicated | `TabForRegion` is the single region→tab map |
| `RefreshDynamicRibbon` never re-applied the policy | It does now |
| Dropdown could desync from `_currentRegion` | `PopulateRegionDropdown` adopts its fallback and logs it |
| Tabs vanish permanently if init fails | They ship visible; ALL shows both anyway |

The Repository toggle had the same three activation defects and now routes through the same helper.

Still open from that cluster:

- **Region is never persisted, nor seeded from the licensed region.** `_currentRegion` starts at
  `"ALL"` every session. `ISecurityContext.GetCurrentRegion()` already knows the licensed region and
  the ribbon never reads it, so an Egypt-licensed user starts on Global every time.
- **Region policy stops at tabs and never reaches groups** — the 9 country groups inside tabGCC are
  all visible regardless of which Gulf country is selected.
- **Three tabs share one position anchor**, so their order is unspecified as they show and hide.

## 🔴 Open — after the first release

### Icon delivery: let the server decide what changed, and retire `ForceRefresh`

Tracked in [#25](https://github.com/muhammadbayoumi/Xadd-in/issues/25). Deliberately **not** before
the release — the owner chose the minimum intervention, and `ba13cfc` shipped only the warning.

Three coarsenesses, one cause: nothing knows whether an individual file changed.

- `IconService.cs:509` — `versionMismatch` alone triggers a download, so bumping the manifest version
  re-fetches **all 63 files** for every user. There is no per-file comparison.
- `PrepareRenderCache` keys the render cache by manifest **version**, so the same bump also discards
  126 good rendered masters. That session then re-renders cold: 335–1054 ms here, ~2.4 s on the 2012
  dual-core a user reported from.
- `ForceRefresh` is a **verb stored in a state file**. Written to mean "fetch this one again now",
  nothing clears it, and it ships inside the published manifest — so it re-downloads on every sync,
  for every user, until somebody remembers. It exists only because the system has to ask the author a
  question the server can already answer.

**The server already answers it.** Probed live: `raw.githubusercontent.com` returns
`ETag: W/"0fad52…f3cb"` — 64 hex characters, the SHA-256 of the content — and honours
`If-None-Match` with `304`. The content identity is on the wire for free.

Proposal: store each file's ETag; on a version bump **only**, request each file conditionally; `304`
means do not download *and* do not discard its render; key the render cache per file. Then delete
`ForceRefresh` entirely.

| Situation | Today | With this |
|---|---|---|
| Boot, version unchanged | 1 request, then stop | **1, then stop — identical** |
| Boot, version changed | 1 + **63 full downloads** | 1 + 63 **conditional**, only changed files transfer |

The fast path at `IconService.cs:416` returns before touching a file, so this adds **zero** requests
to a normal start — the concern that prompted the design. Changing one icon becomes one download, one
render, and 125 masters adopted from disk.

Migration: the first bump after this ships has no stored ETags, so it behaves exactly as today. The
saving starts with the bump after that.

Rejected alternative: per-file SHA-256 written into the manifest by a publish script — one request
instead of 63, verifiable offline, but **a forgotten step reproduces the `ForceRefresh` failure
exactly**: a stale hash means a new icon silently never reaches anyone. The ETag leaves nothing to
forget.

## 🔴 Open — lower value

- **`RefreshDynamicRibbon` runs 2–3× per session** — clears the cache then immediately re-reads it.
  Observed: `cache cleared` ×8 and `Loaded 53 ribbon control rows` ×11 across 3 sessions.
- **Cold `EnsureLoaded` = 6 serialized SQLite round-trips on the UI thread.**
- **`ResolveDisplay` takes the registry lock twice for the same key**, plus a linear ExportViews scan, per item.
- **`RibbonContentBuilder` reads `_SYS_SYNC_STATE` twice per open.**
- **`_items` published before it is populated and read outside the lock** — a background rebuild can
  observe it half-filled. `LocalDbManager`'s "concurrent reads allowed" comment is also wrong; it is
  an exclusive lock.
- **`menu.Items.Clear()` and `GetRibbonFactory()` sit outside the `try`**, and the `catch` can itself throw.
- **`AddDisabled` / `AddFooter` triplicated** byte-for-byte across three builders.
- **`group3` hidden *and* disabled item-by-item** — two mechanisms for one intent.

---

## ❌ Refuted — do not re-open without new evidence

Each was rejected by a verifier reading the real code.

| Claim | Why it was rejected |
|-------|---------------------|
| Uncached per-open library `SELECT` is the cause of the slowness | **Mechanism real, impact refuted by measurement.** 21 menu opens: 0–59 ms, worst case `mnuEurocode` at 59 ms cold, 2 ms warm. **The cache is not needed** — this also avoids the staleness risk it would introduce. |
| `InvalidateControl` storm from `Items.Clear()`/`Add()` inside `getContent` | IL mechanism is real; consequence, severity and attribution are all wrong |
| `menu.Enabled = false` is a one-way latch | Real — and already fixed in `cbbdf4d`. The revert was correct. |
| `FillMenu` LINQ passes / `HasAnyButtons` O(N²) | Overstated; not the cause |
| No negative caching for missing icon files | Load-bearing mechanic described incorrectly |
| Region predicate duplicated in two shapes | Genuine but trivial |
| `_boundButtons` is a "half-registry" | Correct observation, wrong conclusion |
| Tab findings (4 of them) | Dead code behind `RegionDrivenTabs = false` |
| `AssetService` is a copy of `IconService` | **Wrong-abstraction trade, not duplication.** The two share HTTP, storage and the traversal guard through the services they both call; only the version compare is written twice, deliberately, so a data fix never forces an icon re-check. `IconService` is ~1500 lines because it also renders and caches bitmaps — none of which applies to a JSON dataset. |
| `RunEntitySyncCoreAsync` hard-codes `IsUserAction = true`, so reports lie | **Refuted as a present bug** — every production caller already passes `true`. Real as a latent trap (both entry points are public), so the parameter was plumbed through anyway in `fc3db85`. The genuine defect the same review found was the 0.0s duration. |

---

## Not our bug

- **Sync timeout (21:10, 6 Aug).** `TIMEOUT ERROR: no response within 60s` fetching
  `SYS_SCHEMA_RULES` from Google Sheets — `TaskCanceledException`. Network, not code: no commit this
  session touched HTTP, sync or metadata fetch. The cache fallback engaged correctly.
- **Data/config validation failures.** 701 ERROR + 45 FATAL in one day's log, all authoring issues:
  missing `DISPLAY_HEADER` on `T_SIKAEGSHOP.category_l1/l2/_ar`, missing `PROFILE_KEY` on
  `SRC_Diesel` (that table will stay empty after sync), empty `ENTITY_KEY`, and **10 rejected
  `RibbonControlEntity` rows** — those ribbon rows are silently dead data.

---

## Verification notes

Two traps that cost time; both now in memory.

1. **Excel loads `bin\Debug`**, per `HKCU:\…\Excel\Addins\mbiXaddin`. Building Release verifies
   nothing. The manifest must be re-signed too, or a newer DLL will not load — check that
   `.dll.manifest` and `.vsto` are newer than `.dll` after every build.
2. **The csproj carries a local signing override.** `ManifestKeyFile` points at
   `mbiXaddin_1_TemporaryKey.pfx` in the working tree — that is the developer's own setup so they can
   build and run locally; the real `mbiXaddin_Key.pfx` is not on the machine. **Do not revert it.**
   Leave it in the working tree and keep it out of commits, since the committed csproj must keep the
   real certificate for releases.
3. **Visual Studio rewrites the designer.** It once silently deleted a property
   (`btnDiesel.ControlSize`) inside a 500-line reorder. Diff that file order-insensitively — sort the
   trimmed non-comment lines of both versions and compare the multisets — never line by line.
4. **Grepping a DLL for a string literal fails with ASCII tools.** .NET stores literals as UTF-16, so
   `grep "Slow menu build"` finds nothing even when present, while type names (UTF-8) do match — which
   makes the result look inconsistent. This cost an hour of wrong conclusions; search UTF-16 bytes.
