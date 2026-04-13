/* ========================================================================================================
 * FILE: DynamicRibbonService.cs
 * NAMESPACE: mbiXaddin.UI.Commands
 * --------------------------------------------------------------------------------------------------------
 * Self-contained service for building dynamic, region-aware Ribbon menus.
 * Reads SYS_RIBBON_MENU from SQLite, filters by region, builds hierarchy,
 * resolves labels via inheritance chain, and routes actions.
 *
 * ARCHITECTURE:
 *   Section 1:  Public API          — Fill, GetRegions, Refresh, CurrentRegion
 *   Section 2:  Data Loading        — LoadFromDb, ParseRow
 *   Section 3:  Region Management   — ExtractRegions, GetRegionLabel
 *   Section 4:  Menu Construction   — BuildTree, BuildSubMenu, BuildButton
 *   Section 5:  Display Resolution  — ResolveDisplay (3-layer inheritance)
 *   Section 6:  Helpers             — HasAnyButtons, ApplyIcon
 *   Section 7:  Region Labels       — configurable from DB or hardcoded fallback
 *
 * USAGE IN RIBBON:
 *   // In mbiXRibbon.cs — field:
 *   private DynamicRibbonService _dynMenu;
 *
 *   // In InitializeCommands():
 *   _dynMenu = new DynamicRibbonService(GetDb, GetRegistry, _logger);
 *
 *   // In ddRegion handler:
 *   _dynMenu.PopulateRegionDropdown(ddRegion, Factory);
 *
 *   // In ddRegion_SelectionChanged:
 *   _dynMenu.CurrentRegion = ddRegion.SelectedItem.Tag.ToString();
 *
 *   // In mnuDynamic_ItemsLoading:
 *   _dynMenu.Fill(menu);
 *
 * DESIGN RULES:
 *   - Lazy loading: data loaded on first access, cached until Refresh()
 *   - No direct DB dependency in constructor (uses Func<> for lazy resolution)
 *   - Thread-safe region switching
 *   - Empty menus hidden automatically
 *   - All display properties inherit via 3-layer chain
 *   - Region labels configurable from any system table
 * ======================================================================================================== */

using mbiXaddin.Core.Entities;
using mbiXaddin.Core.Models;
using mbiXaddin.Infrastructure.Database;
using mbiXaddin.Infrastructure.Logging;
using mbiXaddin.Infrastructure.Services;
using Microsoft.Office.Tools.Ribbon;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;

namespace mbiXaddin.UI.Commands
{
    public sealed class DynamicRibbonService
    {
        private const string SourceName = "DynRibbon";

        // ── Dependencies (lazy — resolved when needed) ──
        private readonly Func<LocalDbManager> _getDb;
        private readonly Func<IMetadataRegistry> _getRegistry;
        private readonly ILoggerService _log;

        // ── State ──
        private List<RibbonMenuEntity> _items;
        private List<RegionEntry> _regions;
        private string _currentRegion = "ALL";
        private readonly object _lock = new object();

        // ── Configuration ──
        private string _regionTableName;
        private string _regionCodeColumn;
        private string _regionLabelColumn;

        // ════════════════════════════════════════════════════════════
        // CONSTRUCTOR
        // ════════════════════════════════════════════════════════════

        /// <summary>
        /// Creates a new DynamicRibbonService.
        /// Dependencies are lazy (Func) to avoid initialization order issues.
        /// </summary>
        /// <param name="getDb">Factory for LocalDbManager (may return null during early boot)</param>
        /// <param name="getRegistry">Factory for IMetadataRegistry</param>
        /// <param name="log">Logger (nullable)</param>
        public DynamicRibbonService(
            Func<LocalDbManager> getDb,
            Func<IMetadataRegistry> getRegistry,
            ILoggerService log = null)
        {
            _getDb = getDb ?? throw new ArgumentNullException(nameof(getDb));
            _getRegistry = getRegistry ?? throw new ArgumentNullException(nameof(getRegistry));
            _log = log;
        }

        // ════════════════════════════════════════════════════════════
        // SECTION 1: PUBLIC API
        // ════════════════════════════════════════════════════════════

        /// <summary>
        /// Gets or sets the current region filter.
        /// Setting this invalidates the cached menu — next Fill() rebuilds.
        /// </summary>
        public string CurrentRegion
        {
            get => _currentRegion;
            set
            {
                if (string.Equals(_currentRegion, value, StringComparison.OrdinalIgnoreCase))
                    return;
                _currentRegion = value ?? "ALL";
                _log?.LogDebug($"Region changed to: {_currentRegion}", SourceName);
            }
        }

        /// <summary>
        /// Fills a RibbonMenu with dynamic, region-filtered, hierarchical items.
        /// Call this from mnuDynamic_ItemsLoading.
        /// </summary>
        public void Fill(RibbonMenu menu)
        {
            if (menu == null) return;
            menu.Items.Clear();

            var factory = Globals.Factory.GetRibbonFactory();

            try
            {
                EnsureLoaded();

                if (_items == null || _items.Count == 0)
                {
                    AddDisabled(menu, factory, "No menu items configured.");
                    return;
                }

                // Filter by region + active
                var visible = _items
                    .Where(x => x.IS_ACTIVE && x.IsVisibleInRegion(_currentRegion))
                    .ToList();

                if (visible.Count == 0)
                {
                    AddDisabled(menu, factory, $"No items for region '{_currentRegion}'.");
                    return;
                }

                // Build top-level items
                var topLevel = visible
                    .Where(x => x.IsTopLevel)
                    .OrderBy(x => x.ORDER)
                    .ToList();

                var registry = _getRegistry();

                foreach (var item in topLevel)
                {
                    if (item.IsMenu)
                    {
                        var sub = BuildSubMenu(factory, item, visible, registry);
                        if (sub != null) menu.Items.Add(sub);
                    }
                    else
                    {
                        menu.Items.Add(BuildButton(factory, item, registry));
                    }
                }

                // Footer
                int count = visible.Count(x => !x.IsMenu);
                if (count > 5) AddFooter(menu, factory, count);
            }
            catch (Exception ex)
            {
                _log?.LogWarning($"FillDynamic failed: {ex.Message}", SourceName);
                AddDisabled(menu, factory, "Error loading menu.");
            }
        }

        /// <summary>
        /// Populates a RibbonDropDown with available regions.
        /// Call this once during initialization or after Refresh().
        /// </summary>
        public void PopulateRegionDropdown(RibbonDropDown dropdown, RibbonFactory factory)
        {
            if (dropdown == null || factory == null) return;
            if (dropdown.Items.Count > 0) return; // already populated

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

            if (dropdown.Items.Count > 0)
                dropdown.SelectedItemIndex = 0;
        }

        /// <summary>
        /// Clears cached data — forces reload on next Fill() or PopulateRegionDropdown().
        /// Call after sync completes.
        /// </summary>
        public void Refresh()
        {
            lock (_lock)
            {
                _items = null;
                _regions = null;
            }
            _log?.LogDebug("DynamicRibbonService cache cleared.", SourceName);
        }

        /// <summary>
        /// Configures region labels to be read from a database table.
        /// If not called, built-in labels are used (GetDefaultRegionLabel).
        /// 
        /// Example:
        ///   dynMenu.UseRegionTable("MBI_Country_Reference", "CountryCode", "CountryName");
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
            _items = new List<RibbonMenuEntity>();

            try
            {
                var db = _getDb();
                if (db == null || !db.TableExists("_SYS_RIBBON_MENU")) return;

                var dt = db.ExecuteDataTable(
                    "SELECT * FROM [_SYS_RIBBON_MENU] WHERE IS_ACTIVE = 1 ORDER BY [ORDER];");
                if (dt == null) return;

                foreach (DataRow row in dt.Rows)
                {
                    var item = ParseMenuRow(row);
                    if (item != null) _items.Add(item);
                }

                _log?.LogDebug($"Loaded {_items.Count} ribbon menu items.", SourceName);
            }
            catch (Exception ex)
            {
                _log?.LogWarning($"LoadMenuItems failed: {ex.Message}", SourceName);
            }
        }

        private static RibbonMenuEntity ParseMenuRow(DataRow row)
        {
            string key = row["ITEM_KEY"]?.ToString();
            if (string.IsNullOrWhiteSpace(key)) return null;

            return new RibbonMenuEntity
            {
                ITEM_KEY = key.Trim(),
                REGION = SafeStr(row, "REGION") ?? "GLOBAL",
                PARENT_KEY = SafeStr(row, "PARENT_KEY"),
                ORDER = SafeInt(row, "ORDER"),
                ACTION_CLASS = SafeStr(row, "ACTION_CLASS") ?? "ExportEntity",
                ACTION_TAG = SafeStr(row, "ACTION_TAG"),
                LABEL = SafeStr(row, "LABEL"),
                SCREEN_TIP = SafeStr(row, "SCREEN_TIP"),
                SUPER_TIP = SafeStr(row, "SUPER_TIP"),
                ICON = SafeStr(row, "ICON"),
                IS_ACTIVE = true
            };
        }

        // ════════════════════════════════════════════════════════════
        // SECTION 3: REGION MANAGEMENT
        // ════════════════════════════════════════════════════════════

        private void LoadRegions()
        {
            // Extract unique region codes from menu items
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
            catch { }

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

            _log?.LogDebug($"Loaded {_regions.Count} regions: {string.Join(", ", _regions.Select(r => r.Code))}", SourceName);
        }

        /// <summary>
        /// Loads region display names from a configurable DB table.
        /// Returns empty dictionary if table not configured or not found.
        /// </summary>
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
            // Priority 1: from DB table
            if (dbLabels != null && dbLabels.TryGetValue(code, out string dbLabel))
                return dbLabel;

            // Priority 2: built-in fallback
            return GetDefaultRegionLabel(code);
        }

        private static string GetDefaultRegionLabel(string code)
        {
            switch (code?.ToUpperInvariant())
            {
                case "ALL": return "All Regions";
                case "EG": return "Egypt";
                case "SA": return "Saudi Arabia";
                case "AE": return "UAE";
                case "IQ": return "Iraq";
                case "LY": return "Libya";
                case "JO": return "Jordan";
                case "KW": return "Kuwait";
                case "QA": return "Qatar";
                case "BH": return "Bahrain";
                case "OM": return "Oman";
                case "YE": return "Yemen";
                case "SD": return "Sudan";
                case "TN": return "Tunisia";
                case "DZ": return "Algeria";
                case "MA": return "Morocco";
                case "LB": return "Lebanon";
                case "SY": return "Syria";
                case "PS": return "Palestine";
                default: return code ?? "?";
            }
        }

        // ════════════════════════════════════════════════════════════
        // SECTION 4: MENU CONSTRUCTION
        // ════════════════════════════════════════════════════════════

        private RibbonMenu BuildSubMenu(
            RibbonFactory factory,
            RibbonMenuEntity menuItem,
            List<RibbonMenuEntity> allVisible,
            IMetadataRegistry registry)
        {
            // Find children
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
            if (!string.IsNullOrEmpty(display.SuperTip)) sub.SuperTip = display.SuperTip;
            ApplyIcon(sub, display.Icon);

            foreach (var child in children)
            {
                if (child.IsMenu)
                {
                    var nested = BuildSubMenu(factory, child, allVisible, registry);
                    if (nested != null) sub.Items.Add(nested);
                }
                else
                {
                    sub.Items.Add(BuildButton(factory, child, registry));
                }
            }

            return sub.Items.Count > 0 ? sub : null;
        }

        private RibbonButton BuildButton(
            RibbonFactory factory,
            RibbonMenuEntity item,
            IMetadataRegistry registry)
        {
            var display = ResolveDisplay(item, registry);
            var btn = factory.CreateRibbonButton();

            btn.Label = display.Label ?? item.ITEM_KEY;
            if (!string.IsNullOrEmpty(display.ScreenTip)) btn.ScreenTip = display.ScreenTip;
            if (!string.IsNullOrEmpty(display.SuperTip)) btn.SuperTip = display.SuperTip;
            ApplyIcon(btn, display.Icon);

            // Tag encodes both action class and tag for routing
            string actionClass = item.ACTION_CLASS ?? "ExportEntity";
            string actionTag = item.ACTION_TAG ?? "";
            btn.Tag = $"{actionClass}|{actionTag}";

            btn.Click += OnDynamicButtonClick;

            return btn;
        }

        // ════════════════════════════════════════════════════════════
        // SECTION 5: DISPLAY RESOLUTION (3-layer inheritance)
        // ════════════════════════════════════════════════════════════

        /// <summary>
        /// Resolves Label, ScreenTip, SuperTip, Icon using inheritance chain:
        ///   1. SYS_RIBBON_MENU (explicit values)
        ///   2. SYS_EXPORT_VIEWS (if ACTION_TAG contains "|")
        ///   3. SYS_DEFINITIONS.RIBBON_CONFIG (fallback)
        ///   4. SYS_DEFINITIONS.DISPLAY_NAME (last resort for LABEL)
        /// </summary>
        private static DisplayInfo ResolveDisplay(RibbonMenuEntity item, IMetadataRegistry registry)
        {
            var result = new DisplayInfo
            {
                Label = item.LABEL,
                ScreenTip = item.SCREEN_TIP,
                SuperTip = item.SUPER_TIP,
                Icon = item.ICON
            };

            // If all set, no need to search further
            if (result.IsComplete) return result;

            // Parse entity/view from ACTION_TAG
            string entityKey = item.EntityKeyFromTag;
            string viewKey = item.ViewKeyFromTag;

            // Layer 2: ExportView (if tag contains "|")
            if (viewKey != null && entityKey != null && registry != null)
            {
                var ctx = registry.Get(entityKey);
                var view = ctx?.ExportViews?.FirstOrDefault(v =>
                    string.Equals(v.VIEW_KEY, viewKey, StringComparison.OrdinalIgnoreCase));

                if (view != null)
                {
                    result.Label = result.Label ?? view.LABEL;
                    result.ScreenTip = result.ScreenTip ?? view.SCREEN_TIP;
                    result.SuperTip = result.SuperTip ?? view.SUPER_TIP;
                    result.Icon = result.Icon ?? view.ICON;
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
                    result.Icon = result.Icon ?? rb?.Icon;
                }
            }

            return result;
        }

        // ════════════════════════════════════════════════════════════
        // SECTION 6: HELPERS
        // ════════════════════════════════════════════════════════════

        /// <summary>Checks recursively if a parent has any non-menu descendants.</summary>
        private static bool HasAnyButtons(string parentKey, List<RibbonMenuEntity> allVisible)
        {
            foreach (var child in allVisible.Where(x =>
                string.Equals(x.PARENT_KEY, parentKey, StringComparison.OrdinalIgnoreCase)))
            {
                if (!child.IsMenu) return true;
                if (HasAnyButtons(child.ITEM_KEY, allVisible)) return true;
            }
            return false;
        }

        private static void ApplyIcon(dynamic control, string icon)
        {
            if (string.IsNullOrEmpty(icon)) return;
            try
            {
                if (icon.StartsWith("Mso:", StringComparison.OrdinalIgnoreCase))
                    control.OfficeImageId = icon.Substring(4);
            }
            catch { }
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
        /// Handles clicks on dynamic buttons.
        /// Extracts ACTION_CLASS and ACTION_TAG from btn.Tag and routes via ActionRouter.
        /// </summary>
        private static void OnDynamicButtonClick(object sender, RibbonControlEventArgs e)
        {
            var btn = sender as RibbonButton;
            string tag = btn?.Tag?.ToString() ?? "";

            int sep = tag.IndexOf('|');
            string actionClass = sep > 0 ? tag.Substring(0, sep) : "ExportEntity";
            string actionTag = sep >= 0 ? tag.Substring(sep + 1) : tag;

            if (string.IsNullOrEmpty(actionTag))
            {
                Infrastructure.UI.DialogHelper.ShowWarning(
                    "No action configured for this button.", "No Action");
                return;
            }

            try
            {
                ActionRouter.Execute(actionClass, actionTag);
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