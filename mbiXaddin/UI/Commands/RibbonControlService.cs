/* ========================================================================================================
 * FILE: RibbonControlService.cs
 * NAMESPACE: mbiXaddin.UI.Commands
 * --------------------------------------------------------------------------------------------------------
 * Self-contained service for data-driven Ribbon configuration.
 * Reads SYS_RIBBON_CONTROLS from SQLite and applies rows to:
 *   - RibbonMenu controls    → multi-item dropdown menus (hierarchical, region-filtered)
 *   - RibbonButton controls  → single-action buttons (region-aware label/icon/action)
 *
 * RENAMED FROM: DynamicRibbonService (v1) → RibbonControlService (v2)
 *   Reason: Now handles BOTH menus AND buttons. Old name was menu-specific.
 *
 * ARCHITECTURE:
 *   Section 1:  Public API          — FillMenu, BindButton, RebindAllButtons, Refresh, CurrentRegion
 *   Section 2:  Data Loading        — LoadFromDb, ParseRow, Group by CONTROL_KEY
 *   Section 3:  Region Management   — Populate dropdown, load labels from DB
 *   Section 4:  Menu Construction   — BuildSubMenu, BuildButton (in-menu)
 *   Section 5:  Button Binding      — ApplySingleRowToButton, region-aware row picker
 *   Section 6:  Display Resolution  — ResolveDisplay (3-layer inheritance)
 *   Section 7:  Helpers             — HasAnyButtons, ApplyIcon, click routing
 *
 * USAGE IN RIBBON:
 *   // Construction:
 *   _ribbon = new RibbonControlService(GetDb, GetRegistry, _logger);
 *
 *   // Region dropdown (once):
 *   _ribbon.PopulateRegionDropdown(ddRegion, Factory);
 *
 *   // In ddRegion_SelectionChanged:
 *   _ribbon.CurrentRegion = ddRegion.SelectedItem.Tag.ToString();
 *   _ribbon.RebindAllButtons(myButtonList);  // refresh buttons for new region
 *
 *   // In menu ItemsLoading handlers:
 *   _ribbon.FillMenu(menu, menu.Name);
 *
 *   // Single button binding (once in Load + after region change):
 *   _ribbon.BindButton(btnDiesel);
 *   _ribbon.BindButton(btnBitumen);
 *
 * DESIGN RULES:
 *   - Lazy loading: data loaded on first access, cached until Refresh()
 *   - No direct DB dependency in constructor (Func<> for lazy resolution)
 *   - Thread-safe region switching
 *   - Empty menus hidden automatically
 *   - All display properties inherit via 3-layer chain
 *   - Single buttons: region-aware picker (matching row OR GLOBAL fallback OR disabled)
 *   - Multiple rows on a BUTTON-type control → uses first, logs a warning
 * ======================================================================================================== */

using mbiXaddin.Core.Entities;
using mbiXaddin.Core.Models;
using mbiXaddin.Infrastructure.Database;
using mbiXaddin.Core.Constants;
using mbiXaddin.Core.Logging;
using mbiXaddin.Infrastructure.Services;
using Microsoft.Office.Tools.Ribbon;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using mbiXaddin.Infrastructure.Icon;   // ← new: for IIconService
using mbiXaddin.Core.UI;   // RibbonText.Clamp — enforce the ribbon 1024-char text limit
using Microsoft.Office.Core;      // ← new: for RibbonControlSize (if not already present)

namespace mbiXaddin.UI.Commands
{
    public sealed class RibbonControlService
    {
        private const string SourceName = "RibbonCtrl";

        /// <summary>The config tab this service draws from, as named in log lines.</summary>
        private const string RibbonControlsTab = "SYS_RIBBON_CONTROLS";

        // A menu build slower than this is reported. ~150 ms is roughly where a dropdown stops feeling
        // instant. Warning (not Debug) on purpose: Debug is dropped from the file log in shipped builds,
        // whereas a Warning reaches the log directly in diagnostic builds and otherwise still lands in the
        // 25-entry breadcrumb ring that is attached to the next error report.
        private const long SlowMenuBuildMs = 150;

        // ── Dependencies ──
        // Lazy Func<> for db and registry to survive startup ordering issues.
        // IIconService is eager (non-Func) because it's a resolved DI singleton
        // that must exist before this service is constructed — mandatory per
        // design decision (icons are a core concern, not an optional feature).
        private readonly Func<LocalDbManager> _getDb;
        private readonly Func<IMetadataRegistry> _getRegistry;
        private readonly IIconService _iconService;
        private readonly IActionRouter _router;
        private readonly ILoggerService _log;
        private readonly ExportRegion _exportRegion;   // the Region shared with the export (#836); may be null

        // ── State ──
        private List<RibbonControlEntity> _items;
        private List<RegionEntry> _regions;
        private string _currentRegion = "ALL";
        private readonly object _lock = new object();

        // ── Configuration ──
        private string _regionTableName;
        private string _regionCodeColumn;
        private string _regionLabelColumn;

        // Tracking: which buttons were registered via BindButton (for RebindAllButtons)
        private readonly Dictionary<string, RibbonButton> _boundButtons =
            new Dictionary<string, RibbonButton>(StringComparer.OrdinalIgnoreCase);

        // Tracking: which menus were registered via BindMenu, with the label and tips each was built with,
        // so a region whose row gives none puts the built ones back (#705, #707).
        private readonly Dictionary<string, BoundMenu> _boundMenus =
            new Dictionary<string, BoundMenu>(StringComparer.OrdinalIgnoreCase);

        private sealed class BoundMenu
        {
            public RibbonMenu Menu;
            public string BuiltLabel;
            public string BuiltScreenTip;
            public string BuiltSuperTip;
        }

        // Tracking: which split buttons were registered via BindSplitButton, with their menu buttons (#863)
        private sealed class BoundSplit
        {
            public RibbonSplitButton Split;
            public IReadOnlyList<RibbonButton> Slots;
        }

        private readonly Dictionary<string, BoundSplit> _boundSplits =
            new Dictionary<string, BoundSplit>(StringComparer.OrdinalIgnoreCase);

        // ════════════════════════════════════════════════════════════
        // CONSTRUCTOR
        // ════════════════════════════════════════════════════════════

        /// <summary>
        /// Creates a new RibbonControlService.
        /// Dependencies are lazy (Func) to avoid initialization order issues.
        /// </summary>

        public RibbonControlService(
            Func<LocalDbManager> getDb,
            Func<IMetadataRegistry> getRegistry,
            IIconService iconService,
            IActionRouter router,
            ILoggerService log = null,
            ExportRegion exportRegion = null)
        {
            _getDb = getDb ?? throw new ArgumentNullException(nameof(getDb));
            _getRegistry = getRegistry ?? throw new ArgumentNullException(nameof(getRegistry));
            _iconService = iconService ?? throw new ArgumentNullException(nameof(iconService));
            _router = router ?? throw new ArgumentNullException(nameof(router));
            _log = log;
            _exportRegion = exportRegion;
        }

        // ════════════════════════════════════════════════════════════
        // SECTION 1: PUBLIC API
        // ════════════════════════════════════════════════════════════

        /// <summary>The Region list's name for a code, or null when the list has no such code. Never throws.</summary>
        private string RegionLabel(string code)
        {
            try
            {
                return GetRegions().FirstOrDefault(
                    r => string.Equals(r.Code, code, StringComparison.OrdinalIgnoreCase))?.DisplayName;
            }
            catch (Exception)
            {
                return null;   // GetRegions may read the local database
            }
        }

        /// <summary>
        /// Gets or sets the current region filter.
        /// Setting this invalidates the cached menu — next FillMenu() rebuilds.
        /// Does NOT auto-rebind registered buttons — caller must invoke RebindAllButtons().
        /// </summary>
        public string CurrentRegion
        {
            get => _currentRegion;
            set
            {
                if (string.Equals(_currentRegion, value, StringComparison.OrdinalIgnoreCase))
                    return;
                _currentRegion = value ?? "ALL";
                _exportRegion?.Set(_currentRegion, RegionLabel(_currentRegion));
                _log?.LogDebug($"Region changed to: {_currentRegion}", SourceName);
            }
        }

        /// <summary>
        /// Fills a RibbonMenu with dynamic, region-filtered, hierarchical items
        /// for the given controlKey (XML control name).
        ///
        /// Call from the menu's ItemsLoading handler:
        ///   _ribbon.FillMenu(menu, menu.Name);
        /// </summary>
        /// <param name="menu">The RibbonMenu to populate.</param>
        /// <param name="controlKey">
        /// The VSTO control's Name (e.g., "mnuDynamic", "menu2").
        /// Only rows whose CONTROL_KEY matches this value will populate the menu.
        /// </param>
        public void FillMenu(RibbonMenu menu, string controlKey)
        {
            if (menu == null) return;
            if (string.IsNullOrWhiteSpace(controlKey))
            {
                _log?.LogWarning("FillMenu called with null/empty controlKey.", SourceName);
                return;
            }

            menu.Items.Clear();

            var factory = Globals.Factory.GetRibbonFactory();

            // Every branch below runs on the UI thread inside Office's getContent callback, so its cost
            // IS the delay before the dropdown paints. The cost scales with the user's data volume, which
            // cannot be known from the source, so measure it instead of guessing: one Stopwatch, reported
            // only when it crosses the threshold a user would actually perceive.
            var sw = System.Diagnostics.Stopwatch.StartNew();

            try
            {
                EnsureLoaded();

                // Filter: only rows targeting this control + active. The filters live in MenuRootTips so the
                // menu's hover tooltip reads the same rows (#705).
                var forThisControl = MenuRootTips.ForControl(_items, controlKey);

                if (forThisControl.Count == 0)
                {
                    AddDisabled(menu, factory, "No items configured.");
                    return;
                }

                // Filter by region
                var visible = MenuRootTips.VisibleIn(forThisControl, _currentRegion);

                if (visible.Count == 0)
                {
                    AddDisabled(menu, factory, $"No items for region '{_currentRegion}'.");
                    return;
                }

                // A cell that can never take effect is worth a line in the log — the alternative is an
                // author reloading Excel and finding nothing changed, with nothing to explain it.
                WarnAboutMisplacedLayouts(visible);

                // Build top-level items
                var topLevel = MenuRootTips.TopLevel(visible);

                var registry = _getRegistry();

                // The row that stands for the whole control, if any. MenuRootTips.RootRow is the one place
                // that rule lives: the menu's hover tooltip comes from the same row (#705).
                var root = MenuRootTips.RootRow(topLevel);

                // Flat single-library (per design): when the ONLY top-level node is a Library action,
                // render its data-tree DIRECTLY into the control — no wrapper folder. Preserves the flat
                // Eurocode/Repository menus. Mixed/multiple nodes → each Library becomes a folder sub-menu.
                if (root != null && root.IsLibraryNode)
                {
                    FillLibraryInto(menu, root, registry);
                    return;
                }

                // Same rule for an export tree: sole node → render it flat into the control.
                if (root != null && root.IsExportTreeNode)
                {
                    FillExportTreeInto(menu, root, registry);
                    return;
                }

                // …and for a view list. This is the case the feature exists for: ONE row replacing a
                // container plus one hand-written button per view.
                if (root != null && root.IsViewListNode)
                {
                    FillViewListInto(menu, root, registry);
                    return;
                }

                // An AUTHORED container is NOT inlined, and the three fast paths above are the reason it
                // looked like it should be. A Library/ExportTree/ViewList node names a DATA SOURCE:
                // rendering it inside a wrapper produces "Eurocodes ▸ Eurocodes", a folder whose only job
                // is to be clicked. An ACTION_CLASS='Menu' row is the opposite — it exists to carry a
                // name, and Validate() REQUIRES its LABEL precisely because "menus cannot inherit
                // labels". Dissolving one therefore always discards something an author wrote.
                //
                // It was inlined for one release and mnuBOQ showed what that costs: the folder
                // '[EG] GARB BOQs' vanished along with its icon and both tooltips, and eighteen dated
                // exports were dealt straight onto a menu named 'Standard BOQ' with nothing left saying
                // whose BOQs they were. The shape was unstable too — authoring a second top-level
                // container would have brought the folder back, so the menu changed depth according to
                // how many siblings happened to exist.
                //
                // The wrapper does cost a click when there is exactly one container. That click is what
                // the author asked for by naming it.
                foreach (var item in topLevel)
                {
                    if (item.IsLibraryNode)
                    {
                        var lib = BuildLibrarySubMenu(factory, item, registry);
                        if (lib != null) menu.Items.Add(lib);
                    }
                    else if (item.IsExportTreeNode)
                    {
                        var tree = BuildExportTreeSubMenu(factory, item, registry);
                        if (tree != null) menu.Items.Add(tree);
                    }
                    else if (item.IsViewListNode)
                    {
                        var views = BuildViewListSubMenu(factory, item, registry);
                        if (views != null) menu.Items.Add(views);
                    }
                    else if (item.IsMenuContainer)
                    {
                        var sub = BuildSubMenu(factory, item, visible, registry);
                        if (sub != null) menu.Items.Add(sub);
                    }
                    else
                    {
                        // Regular icons, always. A top-level control has no row of its own, so nothing
                        // can ask for tiles here. This used to read menu.ItemSize off the control, which
                        // only ever answered true because mnuRepository was hard-coded Large in the
                        // Designer; with that line gone the read could never be anything but false, and a
                        // condition that cannot be true is worse than no condition at all.
                        menu.Items.Add(BuildButton(factory, item, registry, largeIcon: false));
                    }
                }

                // Footer count — clickable leaves only. Menu containers, Library folders and export
                // trees are all containers that render a subtree, so none of them is a thing the user
                // can click; counting them made the footer overstate what the menu offers.
                int count = visible.Count(x => !x.IsMenuContainer && !x.IsLibraryNode && !x.IsExportTreeNode && !x.IsViewListNode);
                if (count > 5) AddFooter(menu, factory, count);
            }
            catch (Exception ex)
            {
                _log?.LogWarning($"FillMenu failed for '{controlKey}': {ex.Message}", SourceName);
                AddDisabled(menu, factory, "Error loading menu.");
            }
            finally
            {
                // finally, not a tail call: FillMenu returns early from five separate branches.
                sw.Stop();
                string timing =
                    $"'{controlKey}' built in {sw.ElapsedMilliseconds} ms " +
                    $"(region '{_currentRegion}', {menu.Items.Count} top-level items).";

                // Every build is timed at Debug so a diagnostic session yields a real number per open —
                // "no warning" only tells you it was under the threshold, which is not a measurement.
                // Warning above it, because that is the lowest level the shipped file log still carries.
                if (sw.ElapsedMilliseconds >= SlowMenuBuildMs) _log?.LogWarning("Slow menu build: " + timing, SourceName);
                else _log?.LogDebug("Menu build: " + timing, SourceName);
            }
        }

        /// <summary>
        /// Binds a single RibbonButton to its configuration row.
        /// The button's Name must match a CONTROL_KEY in SYS_RIBBON_CONTROLS.
        ///
        /// Behavior:
        ///   - 1 matching row → apply Label/ScreenTip/SuperTip/Icon/Action
        ///   - Multiple rows (one per region) → pick row matching CurrentRegion, fall back to GLOBAL
        ///   - No match for current region → button becomes DISABLED (greyed)
        ///   - No rows at all → button keeps its XML-defined label, disabled
        ///   - Multiple rows on same CONTROL_KEY+REGION → use first, log warning
        ///
        /// The button is remembered — call RebindAllButtons() after region change to refresh all.
        /// </summary>
        public void BindButton(RibbonButton button)
        {
            if (button == null) return;
            if (string.IsNullOrWhiteSpace(button.Name))
            {
                _log?.LogWarning("BindButton called with null/empty button Name.", SourceName);
                return;
            }

            // Remember for later RebindAllButtons() calls
            _boundButtons[button.Name] = button;

            ApplySingleRowToButton(button);
        }

        /// <summary>
        /// Binds a split button and its menu buttons to its _SYS_RIBBON_CONTROLS row (ACTION_CLASS ViewList):
        /// the click opens the table's first view, the menu buttons its other views (#836). Remembered for
        /// RebindAllButtons. The menu buttons are fixed, because Office freezes a split button's items once
        /// the ribbon has loaded.
        /// </summary>
        public void BindSplitButton(RibbonSplitButton split, IReadOnlyList<RibbonButton> slots)
        {
            if (split == null) return;
            if (string.IsNullOrWhiteSpace(split.Name))
            {
                _log?.LogWarning("BindSplitButton called with null/empty Name.", SourceName);
                return;
            }

            slots = slots ?? Array.Empty<RibbonButton>();
            _boundSplits[split.Name] = new BoundSplit { Split = split, Slots = slots };
            ApplyRowToSplitButton(split, slots);
        }

        /// <summary>
        /// Re-applies configuration to ALL previously registered buttons.
        /// Call this after CurrentRegion changes to refresh button labels/actions per the new region.
        /// </summary>
        public void RebindAllButtons()
        {
            RebindAllMenus();
            if (_boundButtons.Count == 0 && _boundSplits.Count == 0) return;

            foreach (var kvp in _boundButtons)
            {
                try
                {
                    ApplySingleRowToButton(kvp.Value);
                }
                catch (Exception ex)
                {
                    _log?.LogWarning(
                        $"Rebinding button '{kvp.Key}' failed: {ex.Message}", SourceName);
                }
            }

            foreach (var kvp in _boundSplits)
            {
                try
                {
                    ApplyRowToSplitButton(kvp.Value.Split, kvp.Value.Slots);
                }
                catch (Exception ex)
                {
                    _log?.LogWarning(
                        $"Rebinding split button '{kvp.Key}' failed: {ex.Message}", SourceName);
                }
            }

            _log?.LogDebug(
                $"Rebound {_boundButtons.Count} button(s) and {_boundSplits.Count} split button(s) " +
                $"for region '{_currentRegion}'.", SourceName);
        }

        /// <summary>
        /// Registers a data-driven menu so its own button shows the name (LABEL, else its view's LABEL, #707),
        /// SCREEN_TIP and SUPER_TIP of the row that stands for it (see <see cref="MenuRootTips"/>), from the
        /// moment the ribbon loads. FillMenu
        /// reads the rows only when the menu opens, too late for a tooltip. Re-applied by
        /// RebindAllButtons on a region change or a refresh.
        /// </summary>
        public void BindMenu(RibbonMenu menu)
        {
            if (menu == null || string.IsNullOrWhiteSpace(menu.Name)) return;

            if (!_boundMenus.ContainsKey(menu.Name))
                _boundMenus[menu.Name] = new BoundMenu
                {
                    Menu = menu,
                    BuiltLabel = menu.Label,
                    BuiltScreenTip = menu.ScreenTip,
                    BuiltSuperTip = menu.SuperTip,
                };

            try
            {
                ApplyMenuTips(_boundMenus[menu.Name]);
            }
            catch (Exception ex)
            {
                // The rows may not be readable yet on a first run; RebindAllButtons applies them later.
                _log?.LogWarning($"Binding menu tips for '{menu.Name}' failed: {ex.Message}", SourceName);
            }
        }

        private void RebindAllMenus()
        {
            foreach (var bound in _boundMenus.Values)
            {
                try
                {
                    ApplyMenuTips(bound);
                }
                catch (Exception ex)
                {
                    _log?.LogWarning($"Rebinding menu tips for '{bound.Menu?.Name}' failed: {ex.Message}", SourceName);
                }
            }
        }

        private void ApplyMenuTips(BoundMenu bound)
        {
            EnsureLoaded();
            var tips = MenuRootTips.Resolve(_items, bound.Menu.Name, _currentRegion,
                                            bound.BuiltScreenTip, bound.BuiltSuperTip);
            bound.Menu.ScreenTip = RibbonText.Clamp(tips.ScreenTip);
            bound.Menu.SuperTip = RibbonText.Clamp(tips.SuperTip);

            // The name: the row's LABEL, else its view's LABEL, else the Designer's (#707, owner 2026-12-19).
            var registry = _getRegistry();
            string label = MenuRootTips.ResolveLabel(_items, bound.Menu.Name, _currentRegion,
                                                     row => FindView(row, registry)?.LABEL, bound.BuiltLabel);
            if (!string.Equals(bound.Menu.Label, label, StringComparison.Ordinal))
                bound.Menu.Label = label;
        }

        /// <summary>
        /// Populates a RibbonDropDown with available regions.
        /// Safe to call multiple times: clears items first to prevent duplicates.
        /// (This is the FIX for the duplicate-regions bug seen after sync.)
        /// </summary>
        public void PopulateRegionDropdown(RibbonDropDown dropdown, RibbonFactory factory)
        {
            if (dropdown == null || factory == null) return;

            // ALWAYS clear first — prevents duplicates when called after sync/refresh.
            // Previously the old code had `if (Items.Count > 0) return;` which would leak
            // duplicates when `_regions` was refreshed but the UI wasn't cleared.
            dropdown.Items.Clear();

            EnsureLoaded();

            foreach (var region in _regions)
            {
                var item = factory.CreateRibbonDropDownItem();
                item.Label = region.DisplayName;
                item.Tag = region.Code;
                dropdown.Items.Add(item);
            }

            // Select current or first
            for (int i = 0; i < dropdown.Items.Count; i++)
            {
                if (string.Equals(dropdown.Items[i].Tag?.ToString(),
                    _currentRegion, StringComparison.OrdinalIgnoreCase))
                {
                    dropdown.SelectedItemIndex = i;
                    return;
                }
            }

            if (dropdown.Items.Count == 0) return;

            // The stored region is gone from the reloaded list, so fall back to the first entry — and
            // ADOPT it. Previously the selection moved without _currentRegion following, leaving the
            // dropdown reading "Global" while FillMenu and PickRowForCurrentRegion kept filtering on a
            // code the user could no longer see. Writing it through the property keeps every consumer
            // — menus, bound buttons, the country tabs — agreeing with what is on screen.
            dropdown.SelectedItemIndex = 0;

            string fallback = dropdown.Items[0].Tag?.ToString();
            if (!string.IsNullOrEmpty(fallback) &&
                !string.Equals(fallback, _currentRegion, StringComparison.OrdinalIgnoreCase))
            {
                _log?.LogWarning(
                    $"Region '{_currentRegion}' is no longer available — falling back to '{fallback}'.",
                    SourceName);
                CurrentRegion = fallback;
            }
        }

        /// <summary>
        /// Clears cached data — forces reload on next FillMenu(), BindButton(), or PopulateRegionDropdown().
        /// Call after sync completes.
        /// </summary>
        public void Refresh()
        {
            lock (_lock)
            {
                _items = null;
                _regions = null;
            }
            _log?.LogDebug("RibbonControlService cache cleared.", SourceName);
        }

        /// <summary>
        /// Configures region labels to be read from a database table.
        /// If not called, built-in labels are used (GetDefaultRegionLabel).
        ///
        /// Example:
        ///   _ribbon.UseRegionTable("mbiXaddin_Country_Reference", "CountryCode", "CountryName");
        /// </summary>
        public void UseRegionTable(string tableName, string codeColumn, string labelColumn)
        {
            _regionTableName = tableName;
            _regionCodeColumn = codeColumn;
            _regionLabelColumn = labelColumn;
            _regions = null; // force reload
        }

        /// <summary>
        /// Returns the current list of available regions.
        /// </summary>
        public IReadOnlyList<RegionEntry> GetRegions()
        {
            EnsureLoaded();
            return _regions.AsReadOnly();
        }

        // ════════════════════════════════════════════════════════════
        // SECTION 2: DATA LOADING
        // ════════════════════════════════════════════════════════════

        private void EnsureLoaded()
        {
            if (_items != null && _regions != null) return;

            lock (_lock)
            {
                if (_items != null && _regions != null) return;

                LoadMenuItems();
                LoadRegions();
            }
        }

        private void LoadMenuItems()
        {
            _items = new List<RibbonControlEntity>();

            try
            {
                var db = _getDb();
                if (db == null || !db.TableExists("_SYS_RIBBON_CONTROLS")) return;

                var dt = db.ExecuteDataTable(
                    "SELECT * FROM [_SYS_RIBBON_CONTROLS] WHERE IS_ACTIVE = 1 ORDER BY [ORDER];");
                if (dt == null) return;

                foreach (DataRow row in dt.Rows)
                {
                    var item = ParseRow(row);
                    if (item != null) _items.Add(item);
                }
                _log?.LogDebug($"Loaded {_items.Count} ribbon control rows.", SourceName);
            }
            catch (Exception ex)
            {
                _log?.LogWarning($"LoadMenuItems failed: {ex.Message}", SourceName);
            }
        }

        private static RibbonControlEntity ParseRow(DataRow row)
        {
            string key = row["ITEM_KEY"]?.ToString();
            if (string.IsNullOrWhiteSpace(key)) return null;

            return new RibbonControlEntity
            {
                ITEM_KEY = key.Trim(),
                CONTROL_KEY = SafeStr(row, "CONTROL_KEY") ?? "mnuDynamic",
                REGION = SafeStr(row, "REGION") ?? "GLOBAL",
                PARENT_KEY = SafeStr(row, "PARENT_KEY"),
                ORDER = SafeInt(row, "ORDER"),
                // "Export" is the canonical name. The old default was a spelling ActionRouter has never
                // accepted, so a row that omitted the column fell through to "no action configured"
                // while the default implied it would export. Matches the entity's own default.
                ACTION_CLASS = SafeStr(row, "ACTION_CLASS") ?? "Export",
                ACTION_TAG = SafeStr(row, "ACTION_TAG"),

                // This method hand-lists every column: a column added to the entity and the DDL but
                // NOT here is loaded by SELECT * and then silently dropped on the floor.
                MENU_LAYOUT = SafeStr(row, "MENU_LAYOUT"),
                LABEL = SafeStr(row, "LABEL"),
                SCREEN_TIP = SafeStr(row, "SCREEN_TIP"),
                SUPER_TIP = SafeStr(row, "SUPER_TIP"),
                ICON = SafeStr(row, "ICON"),
                SOURCE = SafeStr(row, "SOURCE"),
                LATEST_EDITION = SafeStr(row, "LATEST_EDITION"),
                LATEST_YEAR = SafeStr(row, "LATEST_YEAR"),
                IS_ACTIVE = true
            };
        }

        // ════════════════════════════════════════════════════════════
        // SECTION 3: REGION MANAGEMENT
        // ════════════════════════════════════════════════════════════

        private void LoadRegions()
        {
            // Extract unique region codes from all rows (HashSet prevents duplicates)
            var codes = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "ALL" };

            if (_items != null)
            {
                foreach (var item in _items)
                {
                    if (item.IsGlobal) continue;
                    foreach (var code in item.REGION.Split(','))
                    {
                        string trimmed = code.Trim().ToUpperInvariant();
                        if (trimmed.Length >= 2 && trimmed != "GLOBAL")
                            codes.Add(trimmed);
                    }
                }
            }

            // Also extract from SYS_DATA_SOURCES (if available)
            try
            {
                var db = _getDb();
                if (db != null && db.TableExists("_SYS_DATA_SOURCES"))
                {
                    var dt = db.ExecuteDataTable(
                        "SELECT DISTINCT SOURCE_REGION FROM [_SYS_DATA_SOURCES] " +
                        "WHERE SOURCE_REGION IS NOT NULL AND SOURCE_REGION != '' AND IS_ACTIVE = 1;");

                    if (dt != null)
                        foreach (DataRow row in dt.Rows)
                        {
                            string r = row[0]?.ToString()?.Trim()?.ToUpperInvariant();
                            if (!string.IsNullOrEmpty(r) && r != "GLOBAL" && r.Length >= 2)
                                codes.Add(r);
                        }
                }
            }
            catch { /* intentional: region discovery is best-effort; an empty list disables region filtering */ }

            // Resolve display names
            var labelMap = LoadRegionLabelsFromDb();

            _regions = codes
                .OrderBy(c => c == "ALL" ? "" : c)
                .Select(c => new RegionEntry
                {
                    Code = c,
                    DisplayName = ResolveRegionLabel(c, labelMap)
                })
                .ToList();

            _log?.LogDebug(
                $"Loaded {_regions.Count} regions: {string.Join(", ", _regions.Select(r => r.Code))}",
                SourceName);
        }

        private Dictionary<string, string> LoadRegionLabelsFromDb()
        {
            var labels = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            if (string.IsNullOrEmpty(_regionTableName))
                return labels;

            try
            {
                var db = _getDb();
                if (db == null || !db.TableExists(_regionTableName))
                    return labels;

                string codeCol = _regionCodeColumn ?? "CountryCode";
                string labelCol = _regionLabelColumn ?? "CountryName";

                var dt = db.ExecuteDataTable(
                    $"SELECT [{codeCol}], [{labelCol}] FROM [{_regionTableName}];");

                if (dt == null) return labels;

                foreach (DataRow row in dt.Rows)
                {
                    string code = row[codeCol]?.ToString()?.Trim()?.ToUpperInvariant();
                    string label = row[labelCol]?.ToString()?.Trim();
                    if (!string.IsNullOrEmpty(code) && !string.IsNullOrEmpty(label))
                        labels[code] = label;
                }

                _log?.LogDebug($"Loaded {labels.Count} region labels from {_regionTableName}.", SourceName);
            }
            catch (Exception ex)
            {
                _log?.LogDebug($"Region labels from DB failed: {ex.Message}", SourceName);
            }

            return labels;
        }

        private static string ResolveRegionLabel(string code, Dictionary<string, string> dbLabels)
        {
            if (dbLabels != null && dbLabels.TryGetValue(code, out string dbLabel))
                return dbLabel;
            return GetDefaultRegionLabel(code);
        }

        // Built-in fallback region labels (used when no UseRegionTable mapping is provided).
        private static readonly Dictionary<string, string> DefaultRegionLabels =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["ALL"] = "Global",
                ["EG"] = "Egypt",
                ["SA"] = "Saudi Arabia",
                ["AE"] = "United Arab Emirates",
                ["IQ"] = "Iraq",
                ["LY"] = "Libya",
                ["JO"] = "Jordan",
                ["KW"] = "Kuwait",
                ["QA"] = "Qatar",
                ["BH"] = "Bahrain",
                ["OM"] = "Oman",
                ["YE"] = "Yemen",
                ["SD"] = "Sudan",
                ["TN"] = "Tunisia",
                ["DZ"] = "Algeria",
                ["MA"] = "Morocco",
                ["LB"] = "Lebanon",
                ["SY"] = "Syria",
                ["PS"] = "Palestine",
            };

        private static string GetDefaultRegionLabel(string code)
            => code != null && DefaultRegionLabels.TryGetValue(code, out var label) ? label : (code ?? "?");

        // ════════════════════════════════════════════════════════════
        // SECTION 4: MENU CONSTRUCTION (for multi-row CONTROL_KEY entries)
        // ════════════════════════════════════════════════════════════

        /// <param name="inheritLarge">
        /// The size the PARENT menu is being drawn at. Structure is per-row — a Grouped folder inside a
        /// Nested menu is a legitimate mix and each row keeps its own say — but size is a property of the
        /// menu the user is looking at, so it comes down from above and a child cannot shrink out of it.
        /// </param>
        private RibbonMenu BuildSubMenu(
            RibbonFactory factory,
            RibbonControlEntity menuItem,
            List<RibbonControlEntity> allVisible,
            IMetadataRegistry registry,
            bool inheritLarge = false)
        {
            // Find children (same CONTROL_KEY + this item as PARENT)
            var children = allVisible
                .Where(x => string.Equals(x.PARENT_KEY, menuItem.ITEM_KEY,
                    StringComparison.OrdinalIgnoreCase))
                .OrderBy(x => x.ORDER)
                .ToList();

            if (children.Count == 0) return null;

            // Ensure at least one descendant is a button (not all menus)
            if (!HasAnyButtons(menuItem.ITEM_KEY, allVisible))
                return null;

            var sub = factory.CreateRibbonMenu();
            var display = ResolveDisplay(menuItem, registry);

            sub.Label = display.Label ?? menuItem.ITEM_KEY;
            if (!string.IsNullOrEmpty(display.ScreenTip)) sub.ScreenTip = display.ScreenTip;
            if (!string.IsNullOrEmpty(display.SuperTip)) sub.SuperTip = RibbonText.Clamp(display.SuperTip);
            ApplyIcon(sub, display.Icon, display.IconCell);

            // An AUTHORED menu takes its shape from the same column a data-driven one does. Round one
            // covered only Library and ExportTree, on the reasoning that those own their own renderers —
            // but the sheet does not know that distinction. Filling MENU_LAYOUT on an ACTION_CLASS='Menu'
            // row is the most natural thing an author can do (it is the row that IS a menu), and it did
            // nothing at all: no shape change, and a warning that wrongly called it a button row.
            var layout = ResolveLayout(menuItem);

            // A parent drawn large makes this one large too, whatever its own cell says about size. The
            // row still decides the STRUCTURE — only the size is inherited.
            if (inheritLarge) layout = MenuLayoutParser.WithLargeIcons(layout);

            var drawn = ApplyTileSize(sub, menuItem, layout);
            WarnIfNothingToFlatten(menuItem.ITEM_KEY, children, drawn);

            EmitAuthoredChildren(sub, factory, children, allVisible, registry, drawn, parentPath: null);

            return sub.Items.Count > 0 ? sub : null;
        }

        /// <summary>
        /// Reports a flattening layout that has nothing to flatten — an authored menu whose children are
        /// all leaves, where Grouped, Flat and Nested all draw the identical list.
        ///
        /// <para>
        /// LibraryMenuBuilder, ExportTreeMenuBuilder and ViewListMenuBuilder each own this warning for
        /// their own source. The authored path was the one that did not, and it is the likeliest place to
        /// hit the problem: filling MENU_LAYOUT on the row that IS a menu is the most natural thing an
        /// author can do. They would set Grouped, see no change, and have nothing to read — the exact
        /// silence the other three pay to avoid.
        /// </para>
        /// <para>
        /// Called only at the two ENTRY points, never inside the recursion, so a deep menu reports once
        /// about the level the author actually set the cell on.
        /// </para>
        /// </summary>
        private void WarnIfNothingToFlatten(
            string itemKey, List<RibbonControlEntity> children, MenuLayout layout)
        {
            if (!MenuLayoutParser.IsFlattened(layout)) return;      // Nested asks nothing of the levels
            if (children == null || children.Count == 0) return;    // an empty menu is its own report

            // Only a nested Menu CONTAINER can be folded. A Library/ExportTree/ViewList child renders as
            // its own sub-menu and carries its own shape, so it is not a level this layout can dissolve.
            if (children.Any(c => c.IsMenuContainer)) return;

            _log?.LogWarning(
                $"MENU_LAYOUT '{layout}' on row '{itemKey}' has no effect: none of its {children.Count} " +
                "children is an ACTION_CLASS='Menu' container, so there is no group to fold and this " +
                "renders exactly as Nested would. " +
                "A layout folds levels; it does not create them. Add a child row with " +
                "ACTION_CLASS='Menu' and PARENT_KEY set to this row to give it a level to act on.",
                SourceName);
        }

        /// <summary>
        /// Asks a menu to become Large when the layout wants tiles, and returns the layout that will
        /// ACTUALLY be drawn — <see cref="MenuLayout.Grouped"/> if the platform refused.
        ///
        /// Two call sites need this and they differ in a way that matters: BuildSubMenu always creates its
        /// menu at runtime, where ItemSize is free, while the sole-container fast path fills a menu the
        /// Designer declared, where ItemSize was frozen the moment the ribbon registered its tree. Setting
        /// it there throws InvalidOperationException("Component is read only"), and there is no
        /// getItemSize callback anywhere in VSTO for Invalidate() to re-read — so the refusal is final,
        /// not a retry-later.
        ///
        /// The exception is EXPECTED on that path, which is why it is caught rather than prevented: the
        /// caller cannot tell a designer menu from a runtime one, and asking is the only way to find out.
        /// A debugger set to break on thrown exceptions will still stop here; the warning line in the log
        /// is the proof it was handled.
        /// </summary>
        private MenuLayout ApplyTileSize(RibbonMenu target, RibbonControlEntity row, MenuLayout layout)
        {
            if (target == null || !MenuLayoutParser.UsesLargeIcons(layout)) return layout;

            // Already Large — which is the NORMAL case for a designer menu now that ThisAddIn sets the
            // size from the same column at phase 0. Assigning it again would ask a frozen component to
            // accept a write; whether SetStaticValue short-circuits on an equal value is an
            // implementation detail of VSTO, and if it does not, the catch below would downgrade to
            // Grouped and render a NESTED structure inside a menu that is drawing tiles. Not asking is
            // the only answer that cannot be wrong.
            if (target.ItemSize == Microsoft.Office.Core.RibbonControlSize.RibbonControlSizeLarge)
                return layout;

            try
            {
                target.ItemSize = Microsoft.Office.Core.RibbonControlSize.RibbonControlSizeLarge;
                return layout;
            }
            catch (Exception sizeEx)
            {
                // WithoutLargeIcons, not a hardcoded Grouped. The other two renderers were corrected
                // when the size became its own axis and this one was missed, which made the warning
                // below a lie in two of the three cases: a refused NestedLarge or FlatLarge came out
                // Grouped — a size problem answered by silently changing the structure. Any future
                // *Large variant would have inherited it.
                var fallback = MenuLayoutParser.WithoutLargeIcons(layout);

                _log?.LogWarning(
                    $"Row '{row?.ITEM_KEY}' asked for {layout}, but this menu was declared in the Designer, " +
                    $"where ItemSize is fixed at load ({sizeEx.Message}). Rendering as {fallback} — the " +
                    "structure you asked for, at regular size. Large on a top-level menu is applied at " +
                    "startup instead, so restart Excel once after setting the cell.", SourceName);

                return fallback;
            }
        }

        /// <summary>
        /// Writes an authored menu's children into <paramref name="target"/> in the shape
        /// <paramref name="layout"/> asks for.
        ///
        /// Nested is the original behaviour verbatim: a child container becomes a sub-menu you click into.
        /// Every other layout inlines that container's children here and turns the container itself into a
        /// titled separator carrying its full path — the same trade the data-driven builders make, and the
        /// same path glyph, so a flattened authored menu and a flattened library read identically.
        ///
        /// The layout is NOT re-resolved per child. A shape is a property of the menu the user opens, and
        /// letting a nested container override it would produce a menu that is half flat and half folders
        /// depending on which cells happened to be filled.
        /// </summary>
        private void EmitAuthoredChildren(
            RibbonMenu target,
            RibbonFactory factory,
            List<RibbonControlEntity> children,
            List<RibbonControlEntity> allVisible,
            IMetadataRegistry registry,
            MenuLayout layout,
            string parentPath)
        {
            bool flatten = MenuLayoutParser.IsFlattened(layout);
            bool showHeaders = MenuLayoutParser.ShowsGroupHeaders(layout);
            bool large = MenuLayoutParser.UsesLargeIcons(layout);

            foreach (var child in children)
            {
                if (child.IsLibraryNode)
                {
                    var lib = BuildLibrarySubMenu(factory, child, registry);
                    if (lib != null) target.Items.Add(lib);
                }
                else if (child.IsExportTreeNode)
                {
                    var tree = BuildExportTreeSubMenu(factory, child, registry);
                    if (tree != null) target.Items.Add(tree);
                }
                else if (child.IsViewListNode)
                {
                    var views = BuildViewListSubMenu(factory, child, registry);
                    if (views != null) target.Items.Add(views);
                }
                else if (child.IsMenuContainer)
                {
                    var grandChildren = allVisible
                        .Where(x => string.Equals(x.PARENT_KEY, child.ITEM_KEY, StringComparison.OrdinalIgnoreCase))
                        .OrderBy(x => x.ORDER)
                        .ToList();

                    // An empty container has nothing to inline, so flattening it would delete it silently.
                    // BuildSubMenu returns null for that case, which drops it with the same result as
                    // Nested — one behaviour, not two.
                    if (!flatten || grandChildren.Count == 0)
                    {
                        // inheritLarge, not the child's own cell: the child resolves its own layout for
                        // structure (a Grouped folder inside a Nested menu is a legitimate mix), but SIZE
                        // is a property of the menu the user is looking at. A tree that changed size
                        // halfway down would read as a rendering fault rather than a choice.
                        var nested = BuildSubMenu(factory, child, allVisible, registry, inheritLarge: large);
                        if (nested != null) target.Items.Add(nested);
                        continue;
                    }

                    // The one case where a filled cell is deliberately ignored, so it says so. The child
                    // container is being dissolved into this list; it has no menu of its own left to shape.
                    if (!string.IsNullOrWhiteSpace(child.MENU_LAYOUT))
                        _log?.LogWarning(
                            $"MENU_LAYOUT '{child.MENU_LAYOUT}' on row '{child.ITEM_KEY}' is ignored: its " +
                            $"parent menu is {layout}, so this group is flattened into the parent list and " +
                            "no longer renders a menu of its own. Set the shape on the parent row instead.",
                            SourceName);

                    string label = ResolveDisplay(child, registry).Label ?? child.ITEM_KEY;
                    string path = string.IsNullOrEmpty(parentPath) ? label : parentPath + " ▸ " + label;

                    if (showHeaders)
                    {
                        var header = factory.CreateRibbonSeparator();
                        header.Title = string.IsNullOrEmpty(path) ? "(group)" : path;
                        target.Items.Add(header);
                    }

                    EmitAuthoredChildren(target, factory, grandChildren, allVisible, registry, layout, path);
                }
                else
                {
                    // Tiles forces the parent menu Large; an item's own ControlSize stays Regular, so the
                    // 32px icon has to be asked for explicitly or the tile renders with a 16px image in it.
                    target.Items.Add(BuildButton(factory, child, registry, large));
                }
            }
        }

        private RibbonButton BuildButton(
            RibbonFactory factory,
            RibbonControlEntity item,
            IMetadataRegistry registry,
            bool largeIcon = false)
        {
            var display = ResolveDisplay(item, registry);
            var btn = factory.CreateRibbonButton();

            btn.Label = display.Label ?? item.ITEM_KEY;
            if (!string.IsNullOrEmpty(display.ScreenTip)) btn.ScreenTip = display.ScreenTip;
            if (!string.IsNullOrEmpty(display.SuperTip)) btn.SuperTip = RibbonText.Clamp(display.SuperTip);
            // In a Large menu the parent forces big tiles; the item's own ControlSize stays
            // Regular, so the icon size must be passed explicitly instead of derived.
            ApplyIcon(btn, display.Icon, display.IconCell, largeIcon);

            string actionClass = item.ACTION_CLASS ?? "Export";
            string actionTag = item.ACTION_TAG ?? "";
            btn.Tag = $"{actionClass}|{actionTag}";

            btn.Click += OnDynamicButtonClick;

            return btn;
        }

        // ────────────────────────────────────────────────────────────
        // LIBRARY nodes (ACTION_CLASS="Library") — a BROWSE action peer of Export/Download/Stream.
        // Instead of firing once, it renders the ACTION_TAG entity's rows as a nested data-tree (via
        // the pure LibraryMenuTree + LibraryMenuBuilder adapter). Per-leaf action comes from the row's
        // MENU_ACTION column (default "Download"); ViewKeyFromTag applies a SYS_EXPORT_VIEWS filter.
        // ────────────────────────────────────────────────────────────

        /// <summary>Fills <paramref name="target"/> DIRECTLY with the export tree (flat — no wrapper).
        /// Used when a control's sole top-level node is an ExportTree action.</summary>
        private void FillExportTreeInto(
            RibbonMenu target, RibbonControlEntity item, IMetadataRegistry registry)
        {
            ExportTreeMenuBuilder.Fill(
                target, registry, _getDb(), item.EntityKeyFromTag,
                // Fire-and-forget, exactly like the click handlers: the ribbon callback cannot await,
                // and the router owns its own error reporting.
                (key, path) => { _ = _router.ExecuteExportFilteredAsync(key, path); },
                _iconService, logger: _log, rootLabel: ResolveDisplay(item, registry).Label,
                layout: ResolveLayout(item),
                facetState: _facets.HiddenFor(target?.Name ?? item.CONTROL_KEY),
                onToggleFacet: key => ToggleFacet(target?.Name ?? item.CONTROL_KEY, key));
        }

        /// <summary>
        /// Fills <paramref name="target"/> DIRECTLY with the entity's export views — one item each.
        ///
        /// Routes through Execute("Export", "ENTITY|VIEW"), the tag ActionRouter has always parsed and
        /// exactly what the hand-authored per-view buttons send today. The items move; what a click does
        /// does not. That is what makes a ViewList row safe to run beside the rows it replaces.
        /// </summary>
        private void FillViewListInto(
            RibbonMenu target, RibbonControlEntity item, IMetadataRegistry registry)
        {
            ViewListMenuBuilder.Fill(
                target, registry, item.EntityKeyFromTag,
                tag => _router.Execute("Export", tag),
                _iconService, logger: _log,
                layout: ResolveLayout(item));
        }

        /// <summary>Wraps a view list in a labeled folder sub-menu, for when it sits beside other nodes.</summary>
        private RibbonMenu BuildViewListSubMenu(
            RibbonFactory factory, RibbonControlEntity item, IMetadataRegistry registry)
        {
            var sub = factory.CreateRibbonMenu();
            var display = ResolveDisplay(item, registry);
            sub.Label = display.Label ?? item.EntityKeyFromTag ?? "(views)";
            if (!string.IsNullOrEmpty(display.ScreenTip)) sub.ScreenTip = display.ScreenTip;
            if (!string.IsNullOrEmpty(display.SuperTip)) sub.SuperTip = RibbonText.Clamp(display.SuperTip);
            ApplyIcon(sub, display.Icon, display.IconCell);

            FillViewListInto(sub, item, registry);
            return sub;
        }

        /// <summary>Wraps an export tree in a labeled folder sub-menu, for when it sits beside other nodes.</summary>
        private RibbonMenu BuildExportTreeSubMenu(
            RibbonFactory factory, RibbonControlEntity item, IMetadataRegistry registry)
        {
            var sub = factory.CreateRibbonMenu();
            var display = ResolveDisplay(item, registry);
            sub.Label = display.Label ?? item.EntityKeyFromTag ?? "(export tree)";
            if (!string.IsNullOrEmpty(display.ScreenTip)) sub.ScreenTip = display.ScreenTip;
            ApplyIcon(sub, display.Icon, display.IconCell);
            FillExportTreeInto(sub, item, registry);
            return sub;
        }

        /// <summary>Fills <paramref name="target"/> DIRECTLY with the library's data-tree (flat — no
        /// wrapper). Used when a control's sole top-level node is a Library action.</summary>
        private void FillLibraryInto(
            RibbonMenu target, RibbonControlEntity item, IMetadataRegistry registry)
        {
            // The facet state is keyed by the CONTROL, not the entity: the same library bound to two
            // controls is two menus a reader filters independently, and the control is what they are
            // looking at when they click.
            string controlKey = target?.Name ?? item.CONTROL_KEY;

            LibraryMenuBuilder.Fill(
                target, registry, _getDb(), item.EntityKeyFromTag,
                _router.Execute, _iconService, viewKey: item.ViewKeyFromTag, logger: _log,
                layout: ResolveLayout(item),
                facetState: _facets.HiddenFor(controlKey),
                onToggleFacet: key => ToggleFacet(controlKey, key),
                footer: new LibraryFooterCells(item.SOURCE, item.LATEST_EDITION, item.LATEST_YEAR));
        }

        /// <summary>
        /// Which facet values each control is currently hiding. Session-only and per control, by
        /// design — see MenuFacetState for why that is the whole mitigation, not a shortcut.
        /// </summary>
        private readonly MenuFacetState _facets = new MenuFacetState();

        /// <summary>
        /// Flips one switch and records it at INFO, not Debug.
        ///
        /// This is the only place in the ribbon where a user action makes data disappear from a menu, so
        /// it is the only place where the shipped log — Debug is stripped from it — must be able to
        /// answer "why can I not see that document". Without this line the evidence would be an unticked
        /// box scrolled off the top of a menu that is closed.
        /// </summary>
        private void ToggleFacet(string controlKey, string facetKey)
        {
            bool nowHidden = _facets.Toggle(controlKey, facetKey);

            _log?.LogInfo(
                $"Facet '{facetKey?.Replace('', '=')}' on '{controlKey}' is now " +
                $"{(nowHidden ? "HIDDEN" : "shown")}. {_facets.Count} value(s) hidden in this session; " +
                "restarting Excel clears them all.", SourceName);
        }

        /// <summary>
        /// Everything visible again, after a data sync.
        ///
        /// A hidden key names a VALUE, and a sync can retire the value it names. The filter would then
        /// go on applying to nothing, invisibly, with no switch left in the menu to turn it off — a
        /// setting with no control. Clearing is the only state that cannot strand the reader.
        /// </summary>
        public void ClearFacetFilters() => _facets.ClearAll();

        /// <summary>
        /// Reads MENU_LAYOUT off the row that supplies this menu's content, and says so when the cell
        /// holds something it cannot resolve.
        ///
        /// LogWarning, not LogDebug, and it names the valid spellings — mirroring how ActionRouter
        /// reports an unknown ACTION_CLASS. A misconfigured cell that fails silently sends the author
        /// hunting through the sheet for a shape that never applied; Debug is stripped from the shipped
        /// log, so it would leave no trace at all.
        ///
        /// A BLANK cell is not a defect and is not reported: it means "no opinion", and the menu renders
        /// exactly as it did before this column existed.
        /// </summary>
        private MenuLayout ResolveLayout(RibbonControlEntity item)
        {
            if (item == null) return MenuLayout.Nested;

            var layout = MenuLayoutParser.Parse(item.MENU_LAYOUT, out bool unrecognised);

            if (unrecognised)
                _log?.LogWarning(
                    $"Unknown MENU_LAYOUT '{item.MENU_LAYOUT}' on row '{item.ITEM_KEY}'. " +
                    $"Valid: {MenuLayoutParser.ValidValues}. Rendering as {layout}.", SourceName);

            return layout;
        }

        /// <summary>
        /// Reports a MENU_LAYOUT written on a row that renders no menu.
        ///
        /// The column shapes a MENU, so a row has to RENDER one to honour it: Library, ExportTree, or an
        /// ACTION_CLASS='Menu' container. On an Export or Download row it is a leaf button — there is no
        /// list to lay out — and the cell does nothing.
        ///
        /// Without this the author fills a cell, reloads, sees no change, and has nothing anywhere to tell
        /// them why. That happened on the first real use of this feature: nine cells were filled, five of
        /// them did nothing, and the add-in said nothing about any of them. Three of those five were
        /// Menu-container rows — the most natural place an author would reach for, since that row IS a
        /// menu — and this warning used to compound the problem by calling them button rows. They are
        /// honoured now; only true leaf rows are reported here.
        ///
        /// Called once per menu build over the visible rows, so a misplaced cell is reported wherever it
        /// sits rather than only when its own row happens to be rendered.
        /// </summary>
        private void WarnAboutMisplacedLayouts(IEnumerable<RibbonControlEntity> rows)
        {
            if (rows == null) return;

            foreach (var row in rows)
            {
                if (row == null || string.IsNullOrWhiteSpace(row.MENU_LAYOUT)) continue;
                if (row.IsLibraryNode || row.IsExportTreeNode || row.IsViewListNode || row.IsMenuContainer) continue;

                _log?.LogWarning(
                    $"MENU_LAYOUT '{row.MENU_LAYOUT}' on row '{row.ITEM_KEY}' has no effect: it is a " +
                    $"'{row.ACTION_CLASS}' row, which renders a single button, not a menu. The column " +
                    "shapes a menu's contents, so it applies to a Library, ExportTree or Menu row.",
                    SourceName);
            }
        }

        /// <summary>Wraps a library in a labeled folder sub-menu (its own data-tree). Used when a Library
        /// node sits alongside other nodes, so each library reads as a distinct folder.</summary>
        private RibbonMenu BuildLibrarySubMenu(
            RibbonFactory factory, RibbonControlEntity item, IMetadataRegistry registry)
        {
            var sub = factory.CreateRibbonMenu();
            var display = ResolveDisplay(item, registry);
            sub.Label = display.Label ?? item.ITEM_KEY;
            if (!string.IsNullOrEmpty(display.ScreenTip)) sub.ScreenTip = display.ScreenTip;
            if (!string.IsNullOrEmpty(display.SuperTip)) sub.SuperTip = RibbonText.Clamp(display.SuperTip);
            ApplyIcon(sub, display.Icon ?? "Mso:Folder", display.IconCell);

            FillLibraryInto(sub, item, registry);
            return sub;
        }

        // ════════════════════════════════════════════════════════════
        // SECTION 5: BUTTON BINDING (single-row CONTROL_KEY entries)
        // ────────────────────────────────────────────────────────────
        // Applies one row's config (label/icon/action) directly to an
        // existing XML-defined RibbonButton. Supports region-aware row
        // picking: multiple rows with same CONTROL_KEY but different REGION
        // allow a single button to display different content per region.
        // ════════════════════════════════════════════════════════════

        private void ApplySingleRowToButton(RibbonButton button)
        {
            try
            {
                EnsureLoaded();

                // Find all rows targeting this button (active only)
                var candidates = _items
                    .Where(x => x.IS_ACTIVE &&
                                string.Equals(x.EffectiveControlKey, button.Name,
                                    StringComparison.OrdinalIgnoreCase))
                    .ToList();

                if (candidates.Count == 0)
                {
                    _log?.LogDebug(
                        $"No SYS_RIBBON_CONTROLS rows for button '{button.Name}'. " +
                        $"Button keeps its XML-defined label, disabled.", SourceName);
                    button.Enabled = false;
                    return;
                }

                // Single-button controls must not use ACTION_CLASS="Menu"
                var menuRows = candidates.Where(c => c.IsMenuContainer).ToList();
                if (menuRows.Count > 0)
                {
                    _log?.LogWarning(
                        $"Button '{button.Name}' has {menuRows.Count} row(s) with ACTION_CLASS='Menu'. " +
                        $"Menu containers require a RibbonMenu control, not a RibbonButton. " +
                        $"These rows will be ignored.", SourceName);
                    candidates = candidates.Where(c => !c.IsMenuContainer).ToList();
                    if (candidates.Count == 0)
                    {
                        button.Enabled = false;
                        return;
                    }
                }

                // Region-aware picker:
                //   1. Exact match for current region
                //   2. GLOBAL fallback
                //   3. Disabled
                var pick = PickRowForCurrentRegion(candidates, button.Name);

                if (pick == null)
                {
                    _log?.LogDebug(
                        $"Button '{button.Name}' has no row matching region '{_currentRegion}' or GLOBAL. " +
                        $"Disabled.", SourceName);
                    button.Enabled = false;
                    return;
                }

                // Apply the row to the button
                var registry = _getRegistry();
                var display = ResolveDisplay(pick, registry);

                button.Label = display.Label ?? pick.ITEM_KEY;
                button.ScreenTip = display.ScreenTip ?? button.ScreenTip;
                button.SuperTip = RibbonText.Clamp(display.SuperTip ?? button.SuperTip);
                ApplyOwnedIcon(button, display);

                // Action via Tag (reuse OnDynamicButtonClick)
                string actionClass = pick.ACTION_CLASS ?? "Export";
                string actionTag = pick.ACTION_TAG ?? "";
                button.Tag = $"{actionClass}|{actionTag}";

                // Ensure Click handler attached (idempotent — detach first in case BindButton called twice)
                button.Click -= OnDynamicButtonClick;
                button.Click += OnDynamicButtonClick;

                button.Enabled = true;
            }
            catch (Exception ex)
            {
                _log?.LogWarning(
                    $"ApplySingleRowToButton failed for '{button.Name}': {ex.Message}", SourceName);
                button.Enabled = false;
            }
        }

        /// <summary>
        /// Picks the best row for a single-button CONTROL_KEY:
        ///   1. Exact region match
        ///   2. GLOBAL fallback
        ///   3. null (→ button disabled)
        ///
        /// If multiple rows match the chosen region, takes the first by ORDER
        /// and logs a warning (single-button controls can hold only one config).
        /// </summary>
        private RibbonControlEntity PickRowForCurrentRegion(
            List<RibbonControlEntity> candidates, string buttonName)
        {
            // Step 1: exact region match (or ALL = show everything)
            var exactMatches = candidates
                .Where(x => x.IsVisibleInRegion(_currentRegion))
                .OrderBy(x => x.ORDER)
                .ToList();

            // Prefer non-GLOBAL (region-specific) over GLOBAL when both available
            // for example: with region=EG, pick the "EG" row over the "GLOBAL" row
            var regionSpecific = exactMatches.Where(x => !x.IsGlobal).ToList();
            var pick = regionSpecific.FirstOrDefault() ?? exactMatches.FirstOrDefault();

            if (pick == null) return null;

            // Warn if multiple region-specific rows exist for this button+region
            if (regionSpecific.Count > 1)
            {
                _log?.LogWarning(
                    $"Button '{buttonName}' has {regionSpecific.Count} rows matching region " +
                    $"'{_currentRegion}'. Using first (ORDER={pick.ORDER}, ITEM_KEY='{pick.ITEM_KEY}'). " +
                    $"Others ignored. Single-button controls support only one config per region.",
                    SourceName);
            }

            return pick;
        }

        // ════════════════════════════════════════════════════════════
        // SECTION 6: DISPLAY RESOLUTION (3-layer inheritance)
        // ════════════════════════════════════════════════════════════

        /// <summary>
        /// The SYS_EXPORT_VIEWS row a row's ACTION_TAG names ("ENTITY|VIEW"), or null when the tag names no
        /// view or the view is unknown. Layer 2 of ResolveDisplay, and the second source of a menu's name.
        /// </summary>
        private static ExportViewEntity FindView(RibbonControlEntity item, IMetadataRegistry registry)
        {
            string entityKey = item?.EntityKeyFromTag;
            string viewKey = item?.ViewKeyFromTag;
            if (viewKey == null || entityKey == null || registry == null) return null;

            return registry.Get(entityKey)?.ExportViews?.FirstOrDefault(v =>
                string.Equals(v.VIEW_KEY, viewKey, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// Resolves Label, ScreenTip, SuperTip, Icon using inheritance chain:
        ///   1. SYS_RIBBON_CONTROLS (explicit values)
        ///   2. SYS_EXPORT_VIEWS (if ACTION_TAG contains "|")
        ///   3. SYS_DEFINITIONS.RIBBON_CONFIG (fallback)
        ///   4. SYS_DEFINITIONS.DISPLAY_NAME (last resort for LABEL)
        /// </summary>
        private static DisplayInfo ResolveDisplay(RibbonControlEntity item, IMetadataRegistry registry)
        {
            var result = new DisplayInfo
            {
                Label = item.LABEL,
                ScreenTip = item.SCREEN_TIP,
                SuperTip = item.SUPER_TIP,
                Icon = item.ICON,
                // The row's own cell, until a later layer is the one that gives the icon.
                IconCell = ConfigCell.Name(RibbonControlsTab, item.ITEM_KEY, "ICON"),
            };

            if (result.IsComplete) return result;

            string entityKey = item.EntityKeyFromTag;
            string viewKey = item.ViewKeyFromTag;

            // Layer 2: ExportView (if tag contains "|")
            if (viewKey != null && entityKey != null && registry != null)
            {
                var view = FindView(item, registry);

                if (view != null)
                {
                    result.Label = result.Label ?? view.LABEL;
                    result.ScreenTip = result.ScreenTip ?? view.SCREEN_TIP;
                    result.SuperTip = result.SuperTip ?? view.SUPER_TIP;
                    if (result.Icon == null && view.ICON != null)
                    {
                        result.Icon = view.ICON;
                        result.IconCell = ConfigCell.Name("SYS_EXPORT_VIEWS", entityKey + "." + view.VIEW_KEY, "ICON");
                    }
                }

                if (result.IsComplete) return result;
            }

            // Layer 3: Entity RIBBON_CONFIG + DISPLAY_NAME
            if (entityKey != null && registry != null)
            {
                var ctx = registry.Get(entityKey);
                if (ctx != null)
                {
                    var rb = ctx.Definition?.RIBBON_CONFIG;
                    result.Label = result.Label ?? rb?.Label ?? ctx.DisplayName;
                    result.ScreenTip = result.ScreenTip ?? rb?.ScreenTip;
                    result.SuperTip = result.SuperTip ?? rb?.SuperTip;
                    if (result.Icon == null && rb?.Icon != null)
                    {
                        result.Icon = rb.Icon;
                        result.IconCell = ConfigCell.Name(SystemConstants.Tables.Definitions, entityKey, "RIBBON_CONFIG.Icon");
                    }
                }
            }

            return result;
        }

        // ════════════════════════════════════════════════════════════
        // SECTION 7: HELPERS
        // ════════════════════════════════════════════════════════════

        /// <summary>Checks recursively if a parent has any non-menu descendants.</summary>
        private static bool HasAnyButtons(string parentKey, List<RibbonControlEntity> allVisible)
        {
            foreach (var child in allVisible.Where(x =>
                string.Equals(x.PARENT_KEY, parentKey, StringComparison.OrdinalIgnoreCase)))
            {
                if (!child.IsMenuContainer) return true;
                if (HasAnyButtons(child.ITEM_KEY, allVisible)) return true;
            }
            return false;
        }

        /// <summary>
        /// Applies an icon to a ribbon control (button, menu, split button, toggle).
        /// Decision 2-A: delegates to the single canonical resolver (IconRef) — Mso: prefix first,
        /// then file via IIconService (falling back to a bare OfficeImageId on a miss). This replaced
        /// a local implementation with INVERTED precedence (dot-check first, no fallback) plus three
        /// hand-rolled type-switches now covered by the RibbonControlAccessor registry.
        /// </summary>
        /// <param name="cell">The config cell the icon came from (DisplayInfo.IconCell), named in a failure's line.</param>
        private void ApplyIcon(object control, string icon, string cell, bool? isLarge = null)
            => IconRef.Apply(control, icon, _iconService, _log, cell, isLarge);

        /// <summary>
        /// Applies a data-row icon to a NAMED ribbon control and claims ownership of it, so the icon
        /// service's bulk audit stops re-applying the manifest default over the sheet's choice.
        ///
        /// Ownership is released when the row carries no icon, because then the manifest default IS the
        /// right answer and the audit should keep maintaining it.
        /// </summary>
        private void ApplyOwnedIcon(RibbonComponent button, DisplayInfo display)
        {
            // The line names the picked row's cell; ownership is by the control's name.
            ApplyIcon(button, display.Icon, display.IconCell);
            _iconService?.SetIconOwnedByData(button.Name, !string.IsNullOrWhiteSpace(display.Icon));
        }

        /// <summary>
        /// Applies a split button's ViewList row (#863): the click opens the table's first active view, the
        /// menu buttons its next views, in the table's order. No row for the region, or no view: hidden.
        /// </summary>
        private void ApplyRowToSplitButton(RibbonSplitButton split, IReadOnlyList<RibbonButton> slots)
        {
            try
            {
                EnsureLoaded();

                var candidates = _items
                    .Where(x => x.IS_ACTIVE && x.IsViewListNode &&
                                string.Equals(x.EffectiveControlKey, split.Name,
                                    StringComparison.OrdinalIgnoreCase))
                    .ToList();
                var pick = candidates.Count == 0 ? null : PickRowForCurrentRegion(candidates, split.Name);
                if (pick == null)
                {
                    HideSplit(split, slots);
                    _log?.LogDebug(
                        $"Split button '{split.Name}' has no ViewList row for region '{_currentRegion}'. Hidden.",
                        SourceName);
                    return;
                }

                var entityKey = pick.EntityKeyFromTag;
                var registry = _getRegistry();
                var views = (registry?.Get(entityKey)?.ExportViews ?? new List<ExportViewEntity>())
                    .Where(v => v != null && v.IS_ACTIVE)
                    .Select(ViewListMenuBuilder.Map)
                    .ToList();

                var plan = ViewSplitPlanner.Plan(views, slots.Count);
                if (!plan.Visible)
                {
                    HideSplit(split, slots);
                    _log?.LogWarning(
                        $"Split button '{split.Name}': table '{entityKey}' has no active view. Hidden.", SourceName);
                    return;
                }

                var display = ResolveDisplay(pick, registry);
                split.Label = display.Label ?? pick.ITEM_KEY;
                split.ScreenTip = display.ScreenTip ?? split.ScreenTip;
                split.SuperTip = RibbonText.Clamp(display.SuperTip ?? split.SuperTip);
                ApplyOwnedIcon(split, display);
                split.Tag = "Export|" + entityKey + "|" + plan.ClickView.ViewKey;
                split.Click -= OnDynamicButtonClick;
                split.Click += OnDynamicButtonClick;
                split.Enabled = true;
                split.Visible = true;

                for (int i = 0; i < slots.Count; i++)
                {
                    var slot = slots[i];
                    if (i >= plan.MenuViews.Count)
                    {
                        slot.Visible = false;
                        continue;
                    }

                    var v = plan.MenuViews[i];
                    slot.ScreenTip = null;
                    slot.SuperTip = null;
                    // A slot is reused across rebinds: its icon is the current view's or none (#901 SHOULD-1).
                    slot.Image = null;
                    slot.OfficeImageId = string.Empty;
                    slot.ShowImage = false;
                    ViewListMenuBuilder.ApplyView(slot, v, entityKey, _iconService, isLarge: false);
                    slot.Tag = "Export|" + entityKey + "|" + v.ViewKey;
                    slot.Click -= OnDynamicButtonClick;
                    slot.Click += OnDynamicButtonClick;
                    slot.Enabled = true;
                    slot.Visible = true;
                }

                if (plan.Overflow.Count > 0)
                {
                    string keys = string.Join(", ", plan.Overflow.Select(v => v.ViewKey));
                    _log?.LogWarning(
                        $"Split button '{split.Name}' shows {plan.MenuViews.Count} of " +
                        $"{plan.MenuViews.Count + plan.Overflow.Count} other views of '{entityKey}'. " +
                        $"Not shown: {keys}.", SourceName);
                }
            }
            catch (Exception ex)
            {
                _log?.LogWarning($"ApplyRowToSplitButton failed for '{split.Name}': {ex.Message}", SourceName);
                HideSplit(split, slots);
            }
        }

        private static void HideSplit(RibbonSplitButton split, IReadOnlyList<RibbonButton> slots)
        {
            split.Visible = false;
            foreach (var slot in slots) slot.Visible = false;
        }

        private static void AddDisabled(RibbonMenu menu, RibbonFactory factory, string text)
        {
            var btn = factory.CreateRibbonButton();
            btn.Label = text;
            btn.Enabled = false;
            menu.Items.Add(btn);
        }

        private static void AddFooter(RibbonMenu menu, RibbonFactory factory, int count)
        {
            menu.Items.Add(factory.CreateRibbonSeparator());
            AddDisabled(menu, factory, $"{count} items");
        }

        /// <summary>
        /// Handles clicks on dynamic buttons (both menu items and single buttons).
        /// Extracts ACTION_CLASS and ACTION_TAG from btn.Tag and routes via ActionRouter.
        /// </summary>
        private void OnDynamicButtonClick(object sender, RibbonControlEventArgs e)
        {
            string tag = (sender as RibbonComponent)?.Tag?.ToString() ?? "";

            int sep = tag.IndexOf('|');
            string actionClass = sep > 0 ? tag.Substring(0, sep) : "Export";
            string actionTag = sep >= 0 ? tag.Substring(sep + 1) : tag;

            if (string.IsNullOrEmpty(actionTag))
            {
                Infrastructure.UI.DialogHelper.ShowWarning(
                    "No action configured for this button.", "No Action");
                return;
            }

            try
            {
                _router.Execute(actionClass, actionTag);
            }
            catch (Exception ex)
            {
                Infrastructure.UI.DialogHelper.ShowError(
                    $"Failed to execute '{actionClass}'.\n\n{ex.Message}",
                    "Action Failed");
            }
        }

        // ── Safe DataRow readers ──

        private static string SafeStr(DataRow row, string col)
        {
            if (!row.Table.Columns.Contains(col)) return null;
            var val = row[col];
            if (val == null || val == DBNull.Value) return null;
            string s = val.ToString().Trim();
            return string.IsNullOrEmpty(s) ? null : s;
        }

        private static int SafeInt(DataRow row, string col)
        {
            string s = SafeStr(row, col);
            return s != null && int.TryParse(s, out int i) ? i : 0;
        }

        // ════════════════════════════════════════════════════════════
        // INNER TYPES
        // ════════════════════════════════════════════════════════════

        private sealed class DisplayInfo
        {
            public string Label;
            public string ScreenTip;
            public string SuperTip;
            public string Icon;

            /// <summary>The config cell <see cref="Icon"/> came from (ConfigCell.Name), for a failure's line.</summary>
            public string IconCell;

            public bool IsComplete =>
                Label != null && ScreenTip != null &&
                SuperTip != null && Icon != null;
        }

        /// <summary>
        /// A region entry for the dropdown.
        /// </summary>
        public sealed class RegionEntry
        {
            public string Code { get; set; }
            public string DisplayName { get; set; }
            public override string ToString() => $"{Code} — {DisplayName}";
        }
    }
}