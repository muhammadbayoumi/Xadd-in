# Ribbon Button States — Guide

Reference for the four dynamic ribbon buttons: every **Label** (which is also the `StateIcons` key
in `icons_map.json`), its **ScreenTip**, **when** it appears, **why**, and whether the button is
**enabled**.

## How it works

1. Each button's **Label / ScreenTip / Enabled** is computed by a pure, testable view in
   [`Core/UI/RibbonButtonView.cs`](../mbiXaddin/Core/UI/RibbonButtonView.cs)
   (`LicenseButtonView`, `DataButtonView`, `UpdateButtonView`, `IconButtonView`).
2. The command layer builds the verbose **SuperTip** (multi-line hover tooltip) and pushes the whole
   view onto the COM control through the shared `RibbonButtonApplier` (writes on change; refreshes the
   icon when the Label changes).
3. **Icon selection:** `IconService` picks the icon by the control's **current Label** — it looks the
   Label up in that control's `StateIcons` map. Rules:
   - Label **absent** from `StateIcons`, or present with an **empty** value → the control's **`FileName`
     default icon** is shown. (So you only need to fill the state keys you want visually distinct.)
   - Label present with a **non-empty** value → that icon is shown.
4. **Every Label below is a `StateIcons` key** — keep `icons_map.json` in sync when labels change.

> Design rule: **no two states of a button share a Label** — each state maps to its own key/icon.

---

## btnSubscription — License

Computed by `LicenseButtonView.From`. Tier names come from the profile: `Free / Standard / Premium / Admin`.

| State | Label | ScreenTip | When it appears | Why |
|---|---|---|---|---|
| Blocked | `License Locked` | Locked — update the add-in first | A required add-in update is available (`IsBlockedByRequiredUpdate`) | Whole ribbon is locked until the mandatory update is installed |
| Pending | `Checking License...` | Verifying your license... | `IsLicensePending` — check running, or connectivity not yet resolved, or online with no first result | Verifying the license; the verdict is not in yet |
| Active — verified | `{Tier}` | Licensed: {name} | Active profile **and** the last check was a live server success (`Succeeded`) | Entitlement verified live this session |
| Active — grace | `{Tier} (Grace)` | Licensed (offline, pending verification): {name} | Active **and** `CachedGrace` (signed offline proof) | Entitlement restored from the offline proof; awaiting live re-verification |
| Active — unverified | `{Tier} (Unverified)` | Licensed (last known — re-check failed): {name} | Active **and** last check `Failed` (or not yet re-verified) | A re-check failed; showing the last-known cached entitlement |
| Suspended | `Suspended` | Account Suspended | **Verified** and profile status is Suspended | Server confirmed the account is on hold |
| Expired | `Expired` | Subscription Ended | **Verified** and profile status is Expired | Server confirmed the subscription ended |
| Verify failed | `Retry Verification` | Verification failed — click to retry | Online, last check `Failed`, no usable entitlement | Couldn't verify — this is "could not verify", not "not registered" |
| Offline | `Offline` | Offline — reconnect to verify | Offline with no usable entitlement | No network and nothing to show |
| Not registered | `Subscribe` | Activation Required | Verified status is None (online) | Device not registered — click to activate / copy Device ID |

**Enabled:** disabled while **Blocked**, while a **check is running**, and — during boot — until the
**data lane is ready** (Decision 2-A: the label updates immediately but the button stays locked until
data is ready). Enabled otherwise.

---

## splitbtnData — Data

Computed by `DataButtonView.From` (+ `ReportView` for the online report outcomes).

| State | Label | ScreenTip | When it appears | Why | Enabled |
|---|---|---|---|---|---|
| Blocked | `Data Locked` | Locked — update the add-in first | `IsBlockedByRequiredUpdate` | Locked until the mandatory update is installed | ✗ |
| Initializing | `Loading Data...` | System Initializing | Data lane's first boot pass not done (`!IsDataReady`) | Core services still loading at boot | ✗ |
| Syncing | `Syncing Data...` | Synchronization in Progress | `DataSync.Status == Running` | A sync is downloading/processing data | ✗ |
| No Data | `No Data` | No Connection & No Data | Offline **and** no local tables | First-time setup: offline with nothing cached | ✓ |
| Offline | `Offline` | Connection Lost | Offline, has data, a report exists this session | Synced earlier this session; now offline | ✓ |
| Frozen | `Frozen` | Using Cached Data | Offline, has data, no report this session | Cached from a previous session (may be stale) | ✓ |
| Sync Failed | `Sync Failed` | Last sync failed — click to retry | Online, `DataSync.Status == Failed` | The last sync failed | ✓ |
| Updated | `Data Updated` | Data refreshed from the server | Online, report with `SourcesSynced > 0` | Fresh data was pulled from the server | ✓ |
| No Changes | `No Changes` | Already current — nothing changed | Online, report with `Unchanged > 0` and `Synced == 0` | Server had nothing new | ✓ |
| Limited Access | `Limited Access` | Some sources need a higher plan or your region | Online, report with `(Teasers > 0 or SourcesBlocked > 0)` and `Synced == 0` | Every eligible source was blocked (plan/region/teaser) — no fresh data | ✓ |
| Synchronized | `Synchronized` | Synchronized | Online, report with none of the above outcomes | Sync completed with no specific outcome | ✓ |
| Ready | `Ready` | Cached data — click to sync | Online, has local data, no report yet | Cached data present; not synced yet this session | ✓ |
| Awaiting Sync | `Awaiting Sync` | Connected — preparing to sync | Online, no data, no report | Connected; auto-sync is pending | ✓ |

---

## btnCheckUpdates — Update

Computed by `UpdateButtonView.From` from a coarse `UpdateButtonPhase`.

| Phase | Label | ScreenTip | When it appears | Why | Enabled |
|---|---|---|---|---|---|
| Synchronizing | `Checking Updates...` | Checking the update server | Update lane not ready yet, or `UpdateState == Checking` | Boot/lane check for the latest version | ✗ |
| Installing | `Installing Update...` | Downloading and installing the update | `UpdateState == Installing` | Downloading + installing the update package | ✗ |
| BackgroundReady | `Update Ready` | The update takes effect the next time you open Excel. | `UpdateState == BackgroundReady` | The signed release is staged. Users can finish their work and close Excel normally. | ✗ |
| RestartRequired | `Restart Excel` | How to finish updating Excel safely | `UpdateState == RestartRequired` | Shows instructions for saving work and reopening Excel. All sessions stay open. | ✓ |
| Offline | `Updates Offline` | Offline — can't check for updates | Offline (and not installing/restart) | No network to reach the update server | ✓ |
| Error | `Update Check Failed` | Update check failed — click to retry | `UpdateState == Error` | The check or install errored | ✓ |
| CriticalUpdate | `Critical Update` | Action Required: Critical Update | `UpdateAvailable` **and** `IsUpdateRequired` | A mandatory update is available | ✓ |
| UpdateAvailable | `Update Available` | New Version Available: v{X} | `UpdateAvailable` and not required | An optional update is available | ✓ |
| UpToDate | `Up to Date` | Add-in Up to Date | `UpdateState == UpToDate` | A live check verified there is no newer version | ✓ |
| NotChecked | `Check for Updates` | Not verified yet — click to check | `UpdateState == Idle`, online, ready | Not verified this session (never checked / reset / server unreachable) — never a false "Up to Date" | ✓ |

> Truthfulness: `UpToDate` is set **only** after a genuine verified no-update result. Every
> "couldn't verify" case stays `Idle` → **Check for Updates**, so the button never lies.

---

## btnSyncIcons — Icons

Computed by `IconButtonView.From` from `IconSyncStatus`.

| State | Label | ScreenTip | When it appears | Why | Enabled |
|---|---|---|---|---|---|
| Blocked | `Icons Locked` | Locked — update the add-in first | `IsBlockedByRequiredUpdate` | Locked until the mandatory update is installed | ✗ |
| Checking | `Checking Icons...` | Checking for Icon Updates | `IconState == Checking` | Comparing the local vs remote manifest version | ✗ |
| Syncing | `Downloading Icons...` | Downloading Icons — {percent}% | `IconState == Syncing` | Downloading icon assets | ✗ |
| Offline | `Offline Icons` | Offline — showing cached icons | Offline (and not checking/syncing) | No network; the ribbon shows cached icons | ✓ |
| Cached | `Cached Icons` | Using cached icons — repository not verified | `IconState == Cached` (online but repository unreachable, or first boot from cache) | Cached icons are applied but were not server-verified this attempt | ✓ |
| Error | `Icon Sync Failed` | Icon sync failed — click to retry | `IconState == Error` | The last icon sync errored | ✓ |
| Succeeded | `Icons Updated` | New Icons Applied — v.{ver} | `IconState == Succeeded` | A new icon set was just downloaded | ✓ |
| UpToDate | `Latest Icon Set` | Latest icon set — v.{ver} | `IconState == UpToDate` | Server-verified: you already have the latest set | ✓ |
| Idle | `Synchronize Icons` | Not checked this session — click to sync | `IconState == Idle` | No icon sync has run yet this session | ✓ |

> Truthfulness: `Cached` (offline / repository-unreachable / boot-from-cache) is kept distinct from
> `UpToDate` (server-verified), so the button never claims a completed server sync it didn't do.

---

## icons_map.json — StateIcons keys

Each `ControlName` has a `FileName` default plus a `StateIcons` map (Label → icon file). Keep the keys
equal to the Labels above. Leave a value **empty** to fall back to `FileName` for that state. The
repo-tracked copy lives at [`Icons/icons_map.json`](../Icons/icons_map.json) (not wired into the build).
