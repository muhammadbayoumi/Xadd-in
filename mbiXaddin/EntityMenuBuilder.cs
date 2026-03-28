/* ========================================================================================================
 * FILE: EntityMenuBuilder.cs
 * NAMESPACE: mbiXaddin.UI.Commands
 * --------------------------------------------------------------------------------------------------------
 * Intelligent menu factory for entity/source operations.
 *
 * USAGE (one line per button in Ribbon):
 *   EntityMenuBuilder.Show(registry, db, action);                           // all entities
 *   EntityMenuBuilder.Show(registry, db, action, EntityFilter.CostTables);  // filtered
 *   EntityMenuBuilder.Show(registry, db, action, new EntityFilter { Tier = LicenseTier.Free });
 *   EntityMenuBuilder.ShowSources(registry, db, "T_MATERIALS", action);     // sources only
 *
 * FEATURES:
 *   - 15+ built-in filter presets (CostTables, FreeTables, WithErrors, etc.)
 *   - Custom filter via lambda
 *   - Rich ScreenTips with sync status, row count, last sync time, warnings
 *   - Source-level menus for drill-down
 *   - Grouped by domain/type/tier
 *   - Status icons (✅ synced, ⚠ warnings, ❌ failed, ⏳ never synced)
 *   - Works with ANY action: Export, Sync, Delete, Inspect, Copy
 * ======================================================================================================== */

using mbiXaddin.Core.Entities;
using mbiXaddin.Core.Licensing;
using mbiXaddin.Core.Models;
using mbiXaddin.Infrastructure.Database;
using mbiXaddin.Infrastructure.Services;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using SecurityContext = mbiXaddin.Core.Security.SecurityContext;

namespace mbiXaddin.UI.Commands
{
    // ════════════════════════════════════════════════════════════
    // FILTER — describes what to show
    // ════════════════════════════════════════════════════════════

    /// <summary>
    /// Describes which entities to show in the menu.
    /// Combine multiple criteria — all are ANDed together.
    /// Use built-in presets or create custom filters.
    /// </summary>
    public sealed class EntityFilter
    {
        /// <summary>Menu title shown at top (disabled, gray). Null = no title.</summary>
        public string Title { get; set; }

        /// <summary>Filter by LICENSE_TIER. Null = any tier.</summary>
        public LicenseTier? Tier { get; set; }

        /// <summary>Filter by ENTITY_TYPE. Null = any type.</summary>
        public EntityType? Type { get; set; }

        /// <summary>Filter by BUSINESS_DOMAIN. Null = any domain.</summary>
        public BusinessDomain? Domain { get; set; }

        /// <summary>Filter by IS_ACTIVE. Null = any. True = active only.</summary>
        public bool? ActiveOnly { get; set; } = true;

        /// <summary>Filter by specific entity keys (whitelist). Null = no filter.</summary>
        public HashSet<string> EntityKeys { get; set; }

        /// <summary>Filter by single entity key. Null = no filter.</summary>
        public string EntityKey { get; set; }

        /// <summary>Only entities that have at least one source. Default: false.</summary>
        public bool RequireSources { get; set; }

        /// <summary>Only entities that have data (row count > 0). Default: false.</summary>
        public bool RequireData { get; set; }

        /// <summary>Only entities with sync errors/warnings. Default: false.</summary>
        public bool OnlyWithIssues { get; set; }

        /// <summary>Only entities never synced. Default: false.</summary>
        public bool OnlyNeverSynced { get; set; }

        /// <summary>Group items by this criterion. Default: None.</summary>
        public GroupBy GroupBy { get; set; } = GroupBy.None;

        /// <summary>Custom predicate — applied after all other filters.</summary>
        public Func<TableMetadataContext, bool> Custom { get; set; }

        /// <summary>Show source sub-items under each entity. Default: false.</summary>
        public bool ShowSources { get; set; }

        /// <summary>Max items to show. 0 = unlimited.</summary>
        public int MaxItems { get; set; }

        // ── Built-in presets ──────────────────────────────────

        /// <summary>All active entities.</summary>
        public static EntityFilter All => new EntityFilter { Title = "All Tables" };

        /// <summary>Cost tables only.</summary>
        public static EntityFilter CostTables => new EntityFilter
        { Title = "Cost Tables", Type = EntityType.COST };

        /// <summary>Reference tables only.</summary>
        public static EntityFilter RefTables => new EntityFilter
        { Title = "Reference Tables", Type = EntityType.REF };

        /// <summary>Free tier tables.</summary>
        public static EntityFilter FreeTables => new EntityFilter
        { Title = "Free Tables", Tier = LicenseTier.Free };

        /// <summary>Premium/Admin tables.</summary>
        public static EntityFilter PremiumTables => new EntityFilter
        { Title = "Premium Tables", Custom = c => c.Definition.LICENSE_TIER != LicenseTier.Free };

        /// <summary>Tables accessible by current user tier.</summary>
        public static EntityFilter MyTables => new EntityFilter
        {
            Title = "My Tables",
            Custom = c => (int)c.Definition.LICENSE_TIER <= (int)SecurityContext.GetCurrentTier()
        };

        /// <summary>Tables with data.</summary>
        public static EntityFilter WithData => new EntityFilter
        { Title = "Tables with Data", RequireData = true };

        /// <summary>Empty tables (no data).</summary>
        public static EntityFilter Empty => new EntityFilter
        { Title = "Empty Tables", Custom = c => true, RequireData = false };

        /// <summary>Tables that were never synced.</summary>
        public static EntityFilter NeverSynced => new EntityFilter
        { Title = "Never Synced", OnlyNeverSynced = true };

        /// <summary>Tables with sync issues.</summary>
        public static EntityFilter WithIssues => new EntityFilter
        { Title = "Tables with Issues", OnlyWithIssues = true };

        /// <summary>Tables without sources.</summary>
        public static EntityFilter NoSources => new EntityFilter
        { Title = "No Sources", RequireSources = false, Custom = c => !c.HasActiveSources };

        /// <summary>Material domain tables.</summary>
        public static EntityFilter Materials => new EntityFilter
        { Title = "Materials", Domain = BusinessDomain.MATERIAL };

        /// <summary>All tables grouped by type.</summary>
        public static EntityFilter GroupedByType => new EntityFilter
        { Title = "By Type", GroupBy = GroupBy.Type };

        /// <summary>All tables grouped by domain.</summary>
        public static EntityFilter GroupedByDomain => new EntityFilter
        { Title = "By Domain", GroupBy = GroupBy.Domain };

        /// <summary>All tables grouped by tier.</summary>
        public static EntityFilter GroupedByTier => new EntityFilter
        { Title = "By License", GroupBy = GroupBy.Tier };

        /// <summary>All tables with source breakdown.</summary>
        public static EntityFilter Detailed => new EntityFilter
        { Title = "Detailed View", ShowSources = true };

        /// <summary>Single entity by key.</summary>
        public static EntityFilter ByKey(string key) => new EntityFilter
        { EntityKey = key, ActiveOnly = null };
    }

    /// <summary>How to group menu items.</summary>
    public enum GroupBy { None, Type, Domain, Tier, Region }

    // ════════════════════════════════════════════════════════════
    // MENU BUILDER
    // ════════════════════════════════════════════════════════════

    public static class EntityMenuBuilder
    {
        // ── Colors ──
        static readonly Color CSep = Color.FromArgb(220, 220, 220);

        // ════════════════════════════════════════════════════════════
        // PUBLIC API
        // ════════════════════════════════════════════════════════════

        /// <summary>
        /// Shows a context menu with filtered entities. One line in Ribbon:
        ///   EntityMenuBuilder.Show(registry, db, ExportEntity);
        ///   EntityMenuBuilder.Show(registry, db, ExportEntity, EntityFilter.CostTables);
        /// </summary>
        /// <param name="registry">MetadataRegistry — source of entity metadata.</param>
        /// <param name="db">LocalDbManager — for sync state and row counts. Can be null.</param>
        /// <param name="action">Action to execute when user clicks an entity. Receives ENTITY_KEY.</param>
        /// <param name="filter">Filter criteria. Null = all active entities.</param>
        public static void Show(
            MetadataRegistry registry,
            LocalDbManager db,
            Action<string> action,
            EntityFilter filter = null)
        {
            if (registry == null || action == null) return;
            filter = filter ?? EntityFilter.All;

            var entities = ApplyFilter(registry, db, filter);
            if (entities.Count == 0)
            {
                ShowEmpty(filter?.Title ?? "No Results");
                return;
            }

            var menu = BuildMenu(entities, db, action, filter);
            menu.Show(Cursor.Position);
        }

        /// <summary>
        /// Shows a context menu with sources for a specific entity.
        ///   EntityMenuBuilder.ShowSources(registry, db, "T_MATERIALS", SyncSource);
        /// </summary>
        /// <param name="action">Receives SOURCE_KEY.</param>
        public static void ShowSources(
            MetadataRegistry registry,
            LocalDbManager db,
            string entityKey,
            Action<string> action)
        {
            if (registry == null || action == null || string.IsNullOrEmpty(entityKey)) return;

            var ctx = registry.Get(entityKey);
            if (ctx == null || ctx.Sources == null || ctx.Sources.Count == 0)
            {
                ShowEmpty($"No sources for {entityKey}");
                return;
            }

            var menu = new ContextMenuStrip { Font = new Font("Segoe UI", 9.5f), ShowImageMargin = false };

            // Title
            AddTitle(menu, $"Sources: {ctx.DisplayName ?? entityKey}");

            foreach (var src in ctx.Sources.OrderBy(s => s.SOURCE_KEY))
            {
                var info = GetSourceInfo(db, entityKey, src);
                var item = menu.Items.Add($"{info.Icon} {src.DISPLAY_LABEL ?? src.SOURCE_KEY}");
                item.ToolTipText = info.Tip;
                item.Tag = src.SOURCE_KEY;
                item.Click += (s, e) => action(((ToolStripItem)s).Tag?.ToString());
            }

            menu.Show(Cursor.Position);
        }

        /// <summary>
        /// Shows a dual-level menu: Entity → Sources.
        ///   EntityMenuBuilder.ShowWithSources(registry, db, SyncSource);
        /// </summary>
        /// <param name="action">Receives (entityKey, sourceKey).</param>
        public static void ShowWithSources(
            MetadataRegistry registry,
            LocalDbManager db,
            Action<string, string> action,
            EntityFilter filter = null)
        {
            if (registry == null || action == null) return;
            filter = filter ?? EntityFilter.All;
            filter.ShowSources = true;

            var entities = ApplyFilter(registry, db, filter);
            if (entities.Count == 0)
            {
                ShowEmpty(filter?.Title ?? "No Results");
                return;
            }

            var menu = new ContextMenuStrip { Font = new Font("Segoe UI", 9.5f), ShowImageMargin = false };
            if (!string.IsNullOrEmpty(filter.Title)) AddTitle(menu, filter.Title);

            foreach (var item in entities)
            {
                var ctx = item.Context;
                if (ctx.Sources == null || ctx.Sources.Count == 0)
                {
                    var mi = menu.Items.Add($"{item.Icon} {item.Label}");
                    mi.ToolTipText = item.Tip;
                    mi.Enabled = false;
                    continue;
                }

                // Parent = entity name (sub-menu)
                var parent = new ToolStripMenuItem($"{item.Icon} {item.Label}");
                parent.ToolTipText = item.Tip;

                foreach (var src in ctx.Sources.OrderBy(s => s.SOURCE_KEY))
                {
                    var srcInfo = GetSourceInfo(db, ctx.EntityKey, src);
                    var child = parent.DropDownItems.Add($"{srcInfo.Icon} {src.DISPLAY_LABEL ?? src.SOURCE_KEY}");
                    child.ToolTipText = srcInfo.Tip;
                    string ek = ctx.EntityKey, sk = src.SOURCE_KEY;
                    child.Click += (s, e) => action(ek, sk);
                }

                menu.Items.Add(parent);
            }

            menu.Show(Cursor.Position);
        }

        // ════════════════════════════════════════════════════════════
        // FILTER ENGINE
        // ════════════════════════════════════════════════════════════

        private static List<MenuItem> ApplyFilter(MetadataRegistry registry, LocalDbManager db, EntityFilter f)
        {
            var all = registry.GetAll();
            IEnumerable<TableMetadataContext> q = all;

            // ── Standard filters ──
            if (f.ActiveOnly == true) q = q.Where(c => c.IsActive);
            if (f.ActiveOnly == false) q = q.Where(c => !c.IsActive);
            if (f.Tier.HasValue) q = q.Where(c => c.Definition.LICENSE_TIER == f.Tier.Value);
            if (f.Type.HasValue) q = q.Where(c => c.Definition.ENTITY_TYPE == f.Type.Value);
            if (f.Domain.HasValue) q = q.Where(c => c.Definition.BUSINESS_DOMAIN == f.Domain.Value);
            if (f.RequireSources) q = q.Where(c => c.HasActiveSources);
            if (!string.IsNullOrEmpty(f.EntityKey)) q = q.Where(c => string.Equals(c.EntityKey, f.EntityKey, StringComparison.OrdinalIgnoreCase));
            if (f.EntityKeys != null && f.EntityKeys.Count > 0) q = q.Where(c => f.EntityKeys.Contains(c.EntityKey));
            if (f.Custom != null) q = q.Where(f.Custom);

            // ── DB-dependent filters ──
            var list = q.OrderBy(c => c.DisplayName ?? c.EntityKey).ToList();

            if (db != null && (f.RequireData || f.OnlyNeverSynced || f.OnlyWithIssues))
            {
                list = list.Where(c =>
                {
                    var state = GetEntityState(db, c.EntityKey);
                    if (f.RequireData && state.Rows <= 0) return false;
                    if (f.OnlyNeverSynced && state.Status != "NEVER_SYNCED" && state.Status != null) return false;
                    if (f.OnlyWithIssues && !state.HasIssues) return false;
                    return true;
                }).ToList();
            }

            // ── Max items ──
            if (f.MaxItems > 0 && list.Count > f.MaxItems)
                list = list.Take(f.MaxItems).ToList();

            // ── Build menu items with rich info ──
            return list.Select(c => BuildMenuItem(c, db)).ToList();
        }

        // ════════════════════════════════════════════════════════════
        // MENU CONSTRUCTION
        // ════════════════════════════════════════════════════════════

        private static ContextMenuStrip BuildMenu(
            List<MenuItem> items, LocalDbManager db, Action<string> action, EntityFilter filter)
        {
            var menu = new ContextMenuStrip { Font = new Font("Segoe UI", 9.5f), ShowImageMargin = false };

            // ── Title ──
            if (!string.IsNullOrEmpty(filter.Title))
                AddTitle(menu, $"{filter.Title} ({items.Count})");

            // ── Grouped or flat ──
            if (filter.GroupBy != GroupBy.None)
            {
                var groups = GroupItems(items, filter.GroupBy);
                foreach (var grp in groups)
                {
                    // Group separator with label
                    if (menu.Items.Count > 0)
                        menu.Items.Add(new ToolStripSeparator());

                    var header = menu.Items.Add($"── {grp.Key} ──");
                    header.Enabled = false;
                    header.Font = new Font(menu.Font, FontStyle.Bold);
                    header.ForeColor = Color.FromArgb(100, 100, 100);

                    foreach (var mi in grp.Items)
                        AddEntityItem(menu, mi, action, db, filter.ShowSources);
                }
            }
            else
            {
                foreach (var mi in items)
                    AddEntityItem(menu, mi, action, db, filter.ShowSources);
            }

            // ── Footer: count ──
            if (items.Count > 5)
            {
                menu.Items.Add(new ToolStripSeparator());
                var footer = menu.Items.Add($"{items.Count} tables");
                footer.Enabled = false;
                footer.ForeColor = Color.Gray;
                footer.Font = new Font(menu.Font.FontFamily, 8f);
            }

            return menu;
        }

        private static void AddEntityItem(
            ContextMenuStrip menu, MenuItem mi, Action<string> action,
            LocalDbManager db, bool showSources)
        {
            if (showSources && mi.Context.Sources != null && mi.Context.Sources.Count > 0)
            {
                // Sub-menu with sources
                var parent = new ToolStripMenuItem($"{mi.Icon} {mi.Label}");
                parent.ToolTipText = mi.Tip;

                // "Export All" option
                string ek = mi.Context.EntityKey;
                var allItem = parent.DropDownItems.Add($"\u25b6 Export All ({mi.Context.EntityKey})");
                allItem.Font = new Font(menu.Font, FontStyle.Bold);
                allItem.Click += (s, e) => action(ek);
                parent.DropDownItems.Add(new ToolStripSeparator());

                foreach (var src in mi.Context.Sources.OrderBy(s => s.SOURCE_KEY))
                {
                    var srcInfo = GetSourceInfo(db, mi.Context.EntityKey, src);
                    var child = parent.DropDownItems.Add($"{srcInfo.Icon} {src.DISPLAY_LABEL ?? src.SOURCE_KEY}");
                    child.ToolTipText = srcInfo.Tip;
                }

                menu.Items.Add(parent);
            }
            else
            {
                var item = menu.Items.Add($"{mi.Icon} {mi.Label}");
                item.ToolTipText = mi.Tip;
                item.Tag = mi.Context.EntityKey;
                item.Click += (s, e) =>
                {
                    string key = ((ToolStripItem)s).Tag?.ToString();
                    if (!string.IsNullOrEmpty(key)) action(key);
                };
            }
        }

        // ════════════════════════════════════════════════════════════
        // RICH SCREENTIPS
        // ════════════════════════════════════════════════════════════

        private static MenuItem BuildMenuItem(TableMetadataContext ctx, LocalDbManager db)
        {
            var def = ctx.Definition;
            var state = db != null ? GetEntityState(db, ctx.EntityKey) : new EntityState();

            // ── Icon ──
            string icon;
            if (!ctx.IsActive) icon = "\u25cb";                    // ○ inactive
            else if (state.HasIssues) icon = "\u26a0";             // ⚠ issues
            else if (state.Status == "SYNCED") icon = "\u2705";    // ✅ synced
            else if (state.Status == "NEVER_SYNCED" || state.Status == null) icon = "\u23f3"; // ⏳ never
            else if (state.Status == "TEASER") icon = "\uD83D\uDD12";  // 🔒 teaser
            else icon = "\u25cf";                                  // ● default

            // ── Label ──
            string label = ctx.DisplayName ?? ctx.EntityKey;

            // ── ScreenTip — rich multi-line ──
            var tip = new System.Text.StringBuilder();
            tip.AppendLine($"\u250c\u2500 {ctx.EntityKey} \u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500");
            tip.AppendLine($"\u2502 Type: {def?.ENTITY_TYPE?.ToString() ?? "not set"}");
            tip.AppendLine($"\u2502 Domain: {def?.BUSINESS_DOMAIN?.ToString() ?? "not set"}");
            tip.AppendLine($"\u2502 Strategy: {def?.STORAGE_STRATEGY}");
            tip.AppendLine($"\u2502 License: {def?.LICENSE_TIER}");
            tip.AppendLine($"\u2502 Columns: {(ctx.HasColumns ? ctx.Columns.Count : 0)}");
            tip.AppendLine($"\u2502 Sources: {ctx.Sources?.Count ?? 0}");

            // PK info
            var pk = ctx.PrimaryKeyColumn;
            tip.AppendLine($"\u2502 PK: {(pk != null ? $"{pk.ATTRIBUTE_KEY} ({pk.DATA_TYPE})" : "NONE \u26a0")}");

            // Sync status
            tip.AppendLine($"\u251c\u2500 Sync \u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500");
            tip.AppendLine($"\u2502 Status: {state.Status ?? "Never synced"}");
            tip.AppendLine($"\u2502 Rows: {state.Rows}");
            if (!string.IsNullOrEmpty(state.LastSync))
                tip.AppendLine($"\u2502 Last: {state.LastSync}");
            if (!string.IsNullOrEmpty(state.SchemaHash))
                tip.AppendLine($"\u2502 Schema: {state.SchemaHash}");

            // Warnings
            if (pk == null)
                tip.AppendLine($"\u2502 \u26a0 No PK \u2014 MergeUpsert will fail!");
            if (!ctx.HasActiveSources)
                tip.AppendLine($"\u2502 \u26a0 No sources \u2014 table empty!");
            if (def?.ENTITY_TYPE == null)
                tip.AppendLine($"\u2502 \u26a0 No ENTITY_TYPE \u2014 engine skip!");
            if (!ctx.IsActive)
                tip.AppendLine($"\u2502 \u274c INACTIVE");

            // UX Config preview
            if (def?.IsUxResolved == true)
            {
                var ux = def.UX_CONFIG;
                var uxParts = new List<string>();
                if (ux.TabColor != null) uxParts.Add($"Tab={ux.TabColor}");
                if (ux.Direction != null) uxParts.Add($"Dir={ux.Direction}");
                if (ux.ZoomLevel.HasValue) uxParts.Add($"Zoom={ux.ZoomLevel}%");
                if (uxParts.Count > 0)
                    tip.AppendLine($"\u2502 UX: {string.Join(", ", uxParts)}");
            }

            tip.Append($"\u2514\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500");

            return new MenuItem { Context = ctx, Icon = icon, Label = label, Tip = tip.ToString() };
        }

        private static SourceInfo GetSourceInfo(LocalDbManager db, string entityKey, DataSourceEntity src)
        {
            var info = new SourceInfo();

            // Icon
            if (!src.IS_ACTIVE) { info.Icon = "\u25cb"; }
            else { info.Icon = "\u25cf"; }

            // Sync state
            if (db != null)
            {
                try
                {
                    var st = db.GetSyncState(entityKey, src.SOURCE_KEY);
                    if (st != null)
                    {
                        info.Icon = st.SyncStatus == "SYNCED" ? "\u2705"
                            : st.SyncStatus == "TEASER" ? "\uD83D\uDD12" : "\u25cf";

                        info.Status = st.SyncStatus;
                        info.Rows = st.RowCount;
                        info.LastSync = st.SyncedAt?.ToString("yyyy-MM-dd HH:mm");
                    }
                    else
                    {
                        info.Status = "NEVER_SYNCED";
                        info.Icon = "\u23f3";
                    }
                }
                catch { }
            }

            // Profile resolution
            string profLabel;
            if (string.IsNullOrWhiteSpace(src.PROFILE_KEY))
                profLabel = $"{entityKey} (auto)";
            else if (string.Equals(src.PROFILE_KEY, "DEFAULT", StringComparison.OrdinalIgnoreCase))
                profLabel = $"{entityKey} (default)";
            else
                profLabel = src.PROFILE_KEY;

            // Rich tip
            var tip = new System.Text.StringBuilder();
            tip.AppendLine($"Source: {src.SOURCE_KEY}");
            tip.AppendLine($"Profile: {profLabel}");
            tip.AppendLine($"Region: {(string.IsNullOrEmpty(src.SOURCE_REGION) ? "GLOBAL" : src.SOURCE_REGION)}");
            tip.AppendLine($"Version: {src.VERSION_TAG ?? "not set"}");
            tip.AppendLine($"License: {src.MIN_LICENSE_REQ}");
            tip.AppendLine($"Status: {info.Status ?? "Unknown"}");
            tip.AppendLine($"Rows: {info.Rows}");
            if (!string.IsNullOrEmpty(info.LastSync))
                tip.AppendLine($"Last: {info.LastSync}");
            if (!src.IS_ACTIVE)
                tip.AppendLine($"\u26a0 Source is INACTIVE");

            info.Tip = tip.ToString();
            return info;
        }

        // ════════════════════════════════════════════════════════════
        // GROUPING
        // ════════════════════════════════════════════════════════════

        private static List<MenuGroup> GroupItems(List<MenuItem> items, GroupBy groupBy)
        {
            IEnumerable<IGrouping<string, MenuItem>> grouped;

            switch (groupBy)
            {
                case GroupBy.Type:
                    grouped = items.GroupBy(i => i.Context.Definition?.ENTITY_TYPE?.ToString() ?? "Untyped");
                    break;
                case GroupBy.Domain:
                    grouped = items.GroupBy(i => i.Context.Definition?.BUSINESS_DOMAIN?.ToString() ?? "General");
                    break;
                case GroupBy.Tier:
                    grouped = items.GroupBy(i => i.Context.Definition?.LICENSE_TIER.ToString() ?? "Free");
                    break;
                case GroupBy.Region:
                    grouped = items.GroupBy(i =>
                    {
                        var src = i.Context.Sources?.FirstOrDefault();
                        return src != null && !string.IsNullOrEmpty(src.SOURCE_REGION) ? src.SOURCE_REGION : "GLOBAL";
                    });
                    break;
                default:
                    return new List<MenuGroup> { new MenuGroup { Key = "All", Items = items } };
            }

            return grouped.Select(g => new MenuGroup { Key = g.Key, Items = g.ToList() })
                .OrderBy(g => g.Key)
                .ToList();
        }

        // ════════════════════════════════════════════════════════════
        // DB HELPERS
        // ════════════════════════════════════════════════════════════

        private static EntityState GetEntityState(LocalDbManager db, string entityKey)
        {
            var state = new EntityState();
            try
            {
                // Get main entity state
                var main = db.GetSyncState(entityKey, "*");
                if (main != null)
                {
                    state.SchemaHash = main.SchemaHash != null && main.SchemaHash.Length >= 8
                        ? main.SchemaHash.Substring(0, 8) : null;
                }

                // Get source states
                var sources = db.GetEntitySyncStates(entityKey);
                if (sources != null && sources.Count > 0)
                {
                    var synced = sources.Where(s => s.SourceKey != "*").ToList();
                    if (synced.Count > 0)
                    {
                        state.Status = synced.All(s => s.SyncStatus == "SYNCED") ? "SYNCED"
                            : synced.Any(s => s.SyncStatus == "SYNCED") ? "PARTIAL" : synced.First().SyncStatus;
                        state.Rows = synced.Sum(s => s.RowCount);
                        state.LastSync = synced.Max(s => s.SyncedAt)?.ToString("yyyy-MM-dd HH:mm");
                        state.HasIssues = synced.Any(s => s.SyncStatus != "SYNCED" && s.SyncStatus != "SCHEMA_REBUILT" && s.SyncStatus != "SCHEMA_CREATED");
                    }
                    else
                    {
                        state.Status = "NEVER_SYNCED";
                    }
                }
                else
                {
                    state.Status = "NEVER_SYNCED";
                }
            }
            catch { }
            return state;
        }

        // ════════════════════════════════════════════════════════════
        // UI HELPERS
        // ════════════════════════════════════════════════════════════

        private static void AddTitle(ContextMenuStrip menu, string title)
        {
            var ti = menu.Items.Add(title);
            ti.Enabled = false;
            ti.Font = new Font(menu.Font.FontFamily, 9f, FontStyle.Bold);
            ti.ForeColor = Color.FromArgb(24, 95, 165);
            menu.Items.Add(new ToolStripSeparator());
        }

        private static void ShowEmpty(string title)
        {
            var menu = new ContextMenuStrip { Font = new Font("Segoe UI", 9.5f), ShowImageMargin = false };
            AddTitle(menu, title);
            var item = menu.Items.Add("No matching tables found.");
            item.Enabled = false;
            item.ForeColor = Color.Gray;
            menu.Show(Cursor.Position);
        }

        // ════════════════════════════════════════════════════════════
        // DATA MODELS
        // ════════════════════════════════════════════════════════════

        private sealed class MenuItem
        {
            public TableMetadataContext Context;
            public string Icon, Label, Tip;
        }

        private sealed class MenuGroup
        {
            public string Key;
            public List<MenuItem> Items;
        }

        private sealed class EntityState
        {
            public string Status, LastSync, SchemaHash;
            public int Rows;
            public bool HasIssues;
        }

        private sealed class SourceInfo
        {
            public string Icon, Tip, Status;
            public int Rows;
            public string LastSync;
        }
    }
}