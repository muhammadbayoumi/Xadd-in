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

---

## 🔴 Open — measured, worth doing

### A. Icons appear ~5.3 s after the ribbon does — ✅ FIXED in `72b17b4`, awaiting confirmation
Kept here until a log confirms the new gap. Expect ~2 s (the render itself) instead of 5–6 s.
The original analysis follows.


**Measured:** 5461 ms and 5247 ms on two consecutive starts (10.1 s on a cold one). The ribbon is
on screen and interactive that whole time with unstyled buttons.

**Cause:** [`Bootstrapper.cs:194`](mbiXaddin/Bootstrap/Bootstrapper.cs) awaits Stage 0 (metadata
prime: SQLite + 17 entities) *before* Stage 1 (icons). Icons need only the local manifest and files
on disk — no dependency on metadata. Session 4 breakdown: ribbon at 20:29:00.71, Stage 1 not
starting until 20:29:04.26, icons applied 20:29:06.17. **~3.5 s of the 5.4 is pure waiting**;
actual rendering is ~1.65 s.

**Fix:** run Stage 1 concurrently with Stage 0. The Stage 1 comment already promises
"ZERO network dependency" and "within <1 second".

**Not yet done.** Only measured so far.

### B. Data-driven menu icons are never prewarmed
`PrewarmIconCache` skips any icon without a `ControlName`
([`IconService.cs:1417`](mbiXaddin/Infrastructure/Icon/IconService.cs)), but menu icons come from
`_SYS_RIBBON_CONTROLS.ICON` and `MENU_ICON` — which have none. So they rasterize SVG on the UI
thread on first menu open, and the **Sync Icons button does not fix this** (it warms the wrong set).

Confirmed critical by verification. Bounded per distinct icon, so it shows up as a one-off hitch.

### C. Blocked-update sweep is a one-way latch
[`mbiXRibbon.cs:355`](mbiXaddin/mbiXRibbon.cs) — `if (blocked) { …disable everything… }` with no
`else`. One transient `IsBlockedByRequiredUpdate` disables `ddRegion` and all 21 menus for the rest
of the session; a disabled dynamic menu never raises `ItemsLoading`, so it cannot self-heal.
Confirmed. Pre-existing, rarely reached, but unrecoverable when it happens.

### D. 33 duplicate icon files on disk
Every icon exists twice — root and control folder — so `FindIconPath` warns
`Only the first entry will be reachable`. The copy inside the control folder is unreachable, so
updating it has no effect. Asset cleanup, not code; likely leftovers from `5e41901`.

### E. Footer count includes export-tree nodes
[`RibbonControlService.cs:240`](mbiXaddin/UI/Commands/RibbonControlService.cs) excludes
`IsMenuContainer` and `IsLibraryNode` but not `IsExportTreeNode`, though an export tree is a
container just like a library. `IsExportTreeNode` was added at lines 203/210/218/223/614/619 and
missed here. One line.

### F. Manual sync reports no completion state
`SyncEntityAsync` → `RunEntitySyncCoreAsync` never calls `SetDataSync`. Only the full sync does
(lines 200/304/315/321). So after "Update Table" the ribbon never learns a sync happened. Found
while designing cache invalidation; independent of it.

---

## 🟡 Dormant — real, but currently unreachable

All of these return the moment `RegionDrivenTabs` or `ShowRegionTabs` is flipped on.

| Item | Where |
|------|-------|
| `ALL` hides both country tabs — it matches neither `EG` nor the GCC set, yet it is the default *and* the fallback selection. Contradicts `IsVisibleInRegion`, where ALL means show everything. **This is the root of the original tab bug.** | `mbiXRibbon.cs:566` |
| No fallback `ActivateTab` when hiding — hiding the active tab leaves Excel on a dead tab | `mbiXRibbon.cs:570` |
| Region never persisted, never seeded from the licensed region — so region-driven tabs can never be right at startup | `RibbonControlService.cs:84` |
| `RibbonUI` dereferenced without a null check at both `ActivateTab` sites | `mbiXRibbon.cs:576` |
| `ActivateTab` given hard-coded literals instead of `tab.Name` | `mbiXRibbon.cs:575` |
| `ActivateTab` failures logged at Debug — invisible in shipped builds | `mbiXRibbon.cs:579` |
| Region policy stops at tabs, never reaches groups — the 9 country groups are always visible | `mbiXRibbon.cs:556` |
| Country list duplicated in three places, one of which hard-codes the GCC grouping | `mbiXRibbon.cs:520` |
| Three tabs share one position anchor, so tab order is unspecified as tabs show/hide | Designer |

---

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
