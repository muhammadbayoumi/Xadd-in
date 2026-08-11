using mbiXaddin.Core;
using mbiXaddin.Core.Entities;
using mbiXaddin.Core.Logging;
using mbiXaddin.Core.UI;              // ExportFilterStep / ExportFilterSql
using System.Collections.Generic;
using mbiXaddin.Infrastructure.Services;
using mbiXaddin.Infrastructure.Engines;
using mbiXaddin.Infrastructure.UI;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace mbiXaddin.UI.Commands
{
    /// <summary>
    /// Central router — maps action names to service calls.
    /// Add new engines here without touching Ribbon code.
    ///
    /// READINESS GATE:
    ///   Every Execute call is gated by IsDataUsable(): the metadata registry must be populated.
    ///   That is the actual precondition — every action resolves its entity through the registry,
    ///   and the SQLite connection is opened before the registry is primed from it.
    ///
    ///   It deliberately does NOT wait for the whole boot pipeline. The pipeline finishes only after
    ///   the network sync and the validation of every entity: measured at 14.3 s and 35.6 s on two
    ///   consecutive starts. The registry is primed from the local cache about 3.5 s in — the
    ///   bootstrapper logs "UI usable immediately" at that point — so gating on BootStatus.Ready left
    ///   a menu that opened and rendered normally but swallowed every click for another half minute.
    ///   Actions are safe in that window: they read data that is already on disk. If the sync then
    ///   changes a table the user just acted on, that is a staleness notification to raise, not a
    ///   reason to make the ribbon inert while it runs.
    ///
    /// 2-A: this used to be a static service-locator class (it pulled engines from
    /// AddinServices.Get at call time). It is now an injectable singleton with explicit
    /// constructor dependencies, so its routing/gating logic can be unit-tested with fake
    /// engines and a fake state — no Excel and no DI container required.
    /// </summary>
    public interface IActionRouter
    {
        /// <summary>Routes an action by name to the matching engine. Safe to call from any
        /// Ribbon handler — no-ops until the metadata registry has been primed.</summary>
        void Execute(string actionName, string key);

        /// <summary>
        /// The entities the user has acted on that <paramref name="report"/> has since re-ingested,
        /// and clears the record so each sync is reported once.
        ///
        /// Actions are allowed to run before the boot sync finishes, against data already on disk.
        /// That is safe, but it means a table can be re-ingested moments after the user pulled from
        /// it — this is how the UI learns which of the user's own actions the sync just superseded.
        /// Entities the sync left untouched are not reported, so an ordinary no-change sync is silent.
        /// </summary>
        IReadOnlyList<string> TakeStaleEntities(DataSyncReport report);

        /// <summary>
        /// Exports an entity filtered by an export-tree node. Separate from <see cref="Execute"/> on
        /// purpose: the filter is column/value data that gets BOUND, and flattening it into the string
        /// key that Execute takes would put scraped values back into SQL text.
        /// </summary>
        Task ExecuteExportFilteredAsync(string entityKey, IReadOnlyList<ExportFilterStep> path);
    }

    public sealed class ActionRouter : IActionRouter
    {
        private const string SourceName = "ActionRouter";

        private readonly ExportEngine _export;
        private readonly DownloadEngine _download;
        private readonly IAddinState _state;
        private readonly ILoggerService _logger;
        private readonly IMetadataRegistry _registry;
        private readonly SyncManager _sync;

        // Entities the user has acted on since the last sync was reported. Read on the UI thread when
        // a sync finishes, written on whatever thread served the action, hence the lock. Bounded by
        // the number of distinct entities, and emptied by every TakeStaleEntities call.
        private readonly HashSet<string> _entitiesUsed =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly object _usedLock = new object();

        public ActionRouter(
            ExportEngine export,
            DownloadEngine download,
            IAddinState state,
            ILoggerService logger,
            IMetadataRegistry registry,
            SyncManager sync)
        {
            _export = export ?? throw new ArgumentNullException(nameof(export));
            _download = download ?? throw new ArgumentNullException(nameof(download));
            _state = state ?? throw new ArgumentNullException(nameof(state));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _registry = registry ?? throw new ArgumentNullException(nameof(registry));
            _sync = sync ?? throw new ArgumentNullException(nameof(sync));
        }

        /// <summary>
        /// The only accepted action names, in their canonical spelling. Used by the switch below for
        /// the error message, so the list a misconfigured author is shown can never drift from the
        /// list the router actually honours.
        /// </summary>
        private static readonly string[] KnownActions = { "Download", "Stream", "Export", "UpdateTable" };

        public void Execute(string actionName, string key)
        {
            // ── Readiness Gate (centralized for ALL callers) ──
            // Every caller (Ribbon clicks, Sheet-driven menus, future shortcuts) is protected
            // automatically without repeating the check at each site.
            if (!IsDataUsable())
            {
                // Warning, not Debug: a dropped click leaves no other trace — the control looks
                // enabled and simply does nothing — and Debug is stripped from the shipped file log,
                // so this was previously invisible in exactly the builds users report from.
                _logger.LogWarning(
                    $"Action '{actionName}' ignored — the metadata registry is still empty.", SourceName);
                return;
            }

            // Recorded once here rather than in each branch: every action below reads the entity named
            // by the leading segment of the key, so this is the one place that knows the user touched
            // it. See TakeStaleEntities.
            NoteEntityUsed(key);

            // ONE canonical spelling per action. The aliases ExportService and DownloadService were
            // removed once the sheet was unified on Export — three spellings of the same action (24
            // ExportService, 18 Export, 2 EXPORT) made every query over this column a trap, and an
            // alias that only some rows use is drift waiting to happen. Comparison stays
            // case-insensitive, so Export / EXPORT / export all still route.
            switch ((actionName ?? "").ToUpperInvariant())
            {
                case "DOWNLOAD":
                    _ = ExecuteDownloadAsync(key, DownloadMode.Cached);
                    break;

                case "STREAM":
                    _ = ExecuteDownloadAsync(key, DownloadMode.Stream);
                    break;

                case "EXPORT":
                    _ = ExecuteExportAsync(key);
                    break;

                case "UPDATETABLE":
                    _ = ExecuteUpdateTableAsync(key);
                    break;

                default:
                    // Logged as well as shown. The dialog reaches whoever is at the keyboard; the log is
                    // what survives to be read later, and it is the only record in a Release build.
                    // Both vocabularies, kept apart. A menu class is equally valid in ACTION_CLASS but is
                    // never routed here — it is read when the menu is built — so listing all eight
                    // together would imply Library is clickable. Listing only the four the router owns is
                    // what sent an author who mistyped "ViewList" looking for a feature that does exist.
                    string menuClasses = string.Join(", ", RibbonControlEntity.MenuActionClasses);

                    _logger.LogWarning(
                        $"Unknown ACTION_CLASS/onAction '{actionName}' for key '{key}'. " +
                        $"Clickable: {string.Join(", ", KnownActions)}. " +
                        $"Menu-producing (not routed here): {menuClasses}.", SourceName);

                    DialogHelper.ShowWarning(
                        $"No action configured for '{actionName}'.\n\n" +
                        "Please set the 'ACTION_CLASS' column in the Google Sheet.\n\n" +
                        $"Actions that run on click: {string.Join(", ", KnownActions)}\n\n" +
                        $"Classes that build a menu instead: {menuClasses}",
                        "Unknown Action");
                    break;
            }
        }

        /// <summary>
        /// True when the add-in is fully booted and ready for data actions.
        /// Single source of truth for "are we ready?" — used by all Router callers.
        /// </summary>
        /// <summary>
        /// Records the entity a key names. Every action key is either "ENTITY_KEY" or
        /// "ENTITY_KEY|SOMETHING" (row key for downloads, view key for exports), so the leading
        /// segment is the entity in all forms.
        /// </summary>
        private void NoteEntityUsed(string key)
        {
            if (string.IsNullOrWhiteSpace(key)) return;

            int sep = key.IndexOf('|');
            string entityKey = (sep > 0 ? key.Substring(0, sep) : key).Trim();
            if (entityKey.Length == 0) return;

            lock (_usedLock) _entitiesUsed.Add(entityKey);
        }

        /// <inheritdoc />
        public IReadOnlyList<string> TakeStaleEntities(DataSyncReport report)
        {
            lock (_usedLock)
            {
                // Diagnostic for the "table changed but no notice" case: without both sides printed,
                // a miss is indistinguishable from a key-format mismatch, an empty record, or a report
                // that never carried the entity. Debug-level — one line per finished sync.
                var ingestedLines = (report?.Entries ?? new List<DataSyncEntityLine>())
                    .Where(e => e.RowsIngested > 0)
                    .Select(e => e.EntityKey + ":" + e.RowsIngested);

                _logger.LogDebug(
                    "Staleness check — used: [" + string.Join(", ", _entitiesUsed) + "] | " +
                    "ingested: [" + string.Join(", ", ingestedLines) + "]",
                    SourceName);

                if (_entitiesUsed.Count == 0) return Array.Empty<string>();

                // Only entities this run actually re-ingested rows for. A source that was unchanged,
                // not due, or skipped left the user's data exactly as they saw it — reporting those
                // would make the notice fire on every sync and train the user to ignore it.
                var changed = report?.Entries?
                    .Where(e => e.RowsIngested > 0 && !string.IsNullOrEmpty(e.EntityKey))
                    .Select(e => e.EntityKey);

                var stale = changed == null
                    ? Array.Empty<string>()
                    : changed.Where(_entitiesUsed.Contains)
                             .Distinct(StringComparer.OrdinalIgnoreCase)
                             .ToArray();

                // Cleared whether or not anything was stale: these actions have now been measured
                // against a completed sync, so they must not be re-evaluated by the next one.
                _entitiesUsed.Clear();
                return stale;
            }
        }

        private bool IsDataUsable()
        {
            try
            {
                // Registry populated ⇒ the local cache was primed ⇒ SQLite is connected and every
                // entity key an action can name is resolvable. Nothing an action does needs the
                // network sync that BootStatus.Ready waits for.
                return _registry.Count > 0;
            }
            catch
            {
                // If the registry itself isn't usable yet, no action can resolve its entity.
                return false;
            }
        }

        // ═══════════════════════════════════════════════════════════
        // Download / Stream
        // ═══════════════════════════════════════════════════════════

        private async Task ExecuteDownloadAsync(string key, DownloadMode mode)
        {
            // Make the status bar visible for this user-initiated action: under the Background origin
            // BeginScope is silent, so without this the user sees no "Downloading…/Opening…" and may
            // think the add-in hung. BeginUserAction flips the origin for the whole operation.
            using (_state.BeginUserAction())
            try
            {
                // Library items pass "ENTITY_KEY|ROW_KEY" so the file URL/name are resolved from THAT
                // entity's MENU_* columns. Legacy callers pass a bare key → default source table.
                string rowKey = key;
                DownloadSourceConfig config = null;

                int sep = key?.IndexOf('|') ?? -1;
                if (sep > 0)
                {
                    string entityKey = key.Substring(0, sep);
                    rowKey = key.Substring(sep + 1);
                    config = BuildLibraryConfig(entityKey);
                    if (config == null)
                    {
                        DialogHelper.ShowWarning(
                            $"'{entityKey}' is not configured for downloads (missing a MENU_URL column).",
                            "Not Available");
                        return;
                    }
                }

                var result = await _download.DownloadAndOpenAsync(rowKey, mode, config: config).ConfigureAwait(true);
                if (!result.Success)
                    DialogHelper.ShowError(
                        $"The file could not be downloaded.\n\n" +
                        $"Details: {result.ErrorMessage}",
                        "Download Failed");
            }
            catch (Exception ex)
            {
                _logger.LogError($"Download failed: {key}", ex, SourceName);
            }
        }

        /// <summary>
        /// Builds a <see cref="DownloadSourceConfig"/> from a LIBRARY entity's MENU_* semantic roles
        /// (resolved via the metadata registry). Returns null when the entity is unknown or has no
        /// MENU_URL column — the binding is by ROLE, never by a hard-coded physical column name.
        /// </summary>
        private DownloadSourceConfig BuildLibraryConfig(string entityKey)
        {
            var ctx = _registry?.Get(entityKey);
            if (ctx == null) return null;

            // Prefer a ready direct URL (MENU_URL); otherwise a Drive share link (MENU_DRIVE_URL) that the
            // engine converts to a direct-download URL. The role tells us which — no URL sniffing.
            string urlCol = ctx.GetColumnByRole(SemanticRole.MENU_URL)?.ATTRIBUTE_KEY;
            bool convertDrive = false;
            if (string.IsNullOrEmpty(urlCol))
            {
                urlCol = ctx.GetColumnByRole(SemanticRole.MENU_DRIVE_URL)?.ATTRIBUTE_KEY;
                convertDrive = !string.IsNullOrEmpty(urlCol);
            }
            if (string.IsNullOrEmpty(urlCol)) return null;   // no URL of either kind → nothing to download

            string keyCol = ctx.GetColumnByRole(SemanticRole.MENU_KEY)?.ATTRIBUTE_KEY
                            ?? ctx.PrimaryKeyColumn?.ATTRIBUTE_KEY;
            if (string.IsNullOrEmpty(keyCol)) return null;

            // Base name for the cached file; its extension comes from the MENU_FORMAT column (below),
            // which is authoritative for the file type (e.g. PDF) — not guessed from the name or URL.
            string nameCol = ctx.GetColumnByRole(SemanticRole.MENU_LABEL)?.ATTRIBUTE_KEY ?? keyCol;
            string formatCol = ctx.GetColumnByRole(SemanticRole.MENU_FORMAT)?.ATTRIBUTE_KEY;

            // Save files into folders that MIRROR the menu hierarchy: <library>/<group1>/<group2>/…
            // (the same MENU_GROUP columns that build the nested menu, ordered by ORDINAL_POS).
            var folderCols = ctx.GetColumnsByRole(SemanticRole.MENU_GROUP)
                .OrderBy(c => c.ORDINAL_POS)
                .Select(c => c.ATTRIBUTE_KEY)
                .ToList();

            return new DownloadSourceConfig
            {
                TableName = entityKey,
                KeyColumn = keyCol,
                UrlColumn = urlCol,
                NameColumn = nameCol,
                FormatColumn = formatCol,
                ConvertDriveUrl = convertDrive,
                BaseDir = Paths.LibraryDir,
                RootFolder = ctx.DisplayName,
                FolderColumns = folderCols
            };
        }

        // ═══════════════════════════════════════════════════════════
        // Export
        // ═══════════════════════════════════════════════════════════

        /// <summary>
        /// Exports an entity filtered by an export-tree node — the generated, parameterized path.
        /// <para>
        /// It does NOT go through Execute(actionName, key). That signature carries a string, and the
        /// whole point of this path is that the filter never becomes one: the node hands over column
        /// and value objects, and they are bound. Squeezing them into "entityKey|something" would
        /// reintroduce exactly the escaping problem the design removes.
        /// </para>
        /// </summary>
        public async Task ExecuteExportFilteredAsync(
            string entityKey, IReadOnlyList<ExportFilterStep> path)
        {
            if (!IsDataUsable())
            {
                _logger.LogWarning(
                    $"Filtered export of '{entityKey}' ignored — the metadata registry is still empty.", SourceName);
                return;
            }

            NoteEntityUsed(entityKey);

            using (_state.BeginUserAction())
            try
            {
                var filter = ExportFilterSql.Build(path);
                _logger.LogDebug(
                    $"Filtered export '{entityKey}': WHERE {(string.IsNullOrEmpty(filter.Where) ? "(all rows)" : filter.Where)} " +
                    $"with {filter.Parameters.Count} bound value(s).", SourceName);

                await _export.SafeRenderFilteredToSheetAsync(entityKey, filter, includeLinked: true)
                    .ConfigureAwait(true);
            }
            catch (Exception ex)
            {
                _logger.LogWarning($"Filtered export failed for '{entityKey}': {ex.Message}", SourceName);
                DialogHelper.ShowError(
                    $"Failed to export from '{entityKey}'." + Environment.NewLine + Environment.NewLine +
                    $"Details: {ex.Message}",
                    "Export Failed");
            }
        }

        private async Task ExecuteExportAsync(string key)
        {
            // Keep the status bar visible for this user-initiated export (see ExecuteDownloadAsync).
            using (_state.BeginUserAction())
            try
            {
                // Parse "entityKey|viewKey" format from RibbonContentBuilder.
                int sep = key?.IndexOf('|') ?? -1;
                if (sep > 0)
                {
                    string entityKey = key.Substring(0, sep);
                    string viewKey = key.Substring(sep + 1);
                    await _export.SafeRenderToSheetAsync(
                        entityKey, viewKey: viewKey, includeLinked: true)
                        .ConfigureAwait(true);
                }
                else
                {
                    await _export.SafeRenderToSheetAsync(key, includeLinked: true).ConfigureAwait(true);
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning($"Export failed for '{key}': {ex.Message}", SourceName);
                DialogHelper.ShowError(
                    $"Failed to export '{key}' to Excel.\n\n" +
                    $"Details: {ex.Message}",
                    "Export Failed");
            }
        }

        // ═══════════════════════════════════════════════════════════
        // Update Table (per-entity sync)
        // ═══════════════════════════════════════════════════════════

        /// <summary>
        /// Syncs ONE table on demand (the "Update Table" menu under the Data split-button). Reuses
        /// SyncManager.SyncEntityAsync — which already guards concurrency and opens its own status scope.
        /// Wrapped in BeginUserAction so the status bar stays visible for this user-initiated action.
        /// </summary>
        private async Task ExecuteUpdateTableAsync(string key)
        {
            // The Update menu is built from entity keys (RibbonContentBuilder.Fill), so `key` is a bare
            // ENTITY_KEY. Defensive: if a "ENTITY|VIEW" ever arrives, sync the entity (views aren't synced).
            int sep = key?.IndexOf('|') ?? -1;
            string entityKey = sep > 0 ? key.Substring(0, sep) : key;

            using (_state.BeginUserAction())
            try
            {
                // Route through the single coordinator (defect #10): a user-initiated Update Table now
                // gets the SAME pre-flight (network probe + license re-check) as a full sync.
                var result = (await _sync.ExecuteAsync(SyncRequest.Entity(entityKey)).ConfigureAwait(true)).Entity;
                if (result != null && result.Skipped)
                    DialogHelper.ShowWarning(
                        $"'{entityKey}' was not updated.\n\n{result.FailReason}",
                        "Update Skipped");
            }
            catch (Exception ex)
            {
                _logger.LogError($"Update failed for '{entityKey}'.", ex, SourceName);
                DialogHelper.ShowError(
                    $"Failed to update '{entityKey}'.\n\n" +
                    $"Details: {ex.Message}",
                    "Update Failed");
            }
        }
    }
}
