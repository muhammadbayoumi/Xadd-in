/* ========================================================================================================
 * FILE: RibbonContentBuilder.cs
 * NAMESPACE: mbiXaddin.UI.Commands
 * --------------------------------------------------------------------------------------------------------
 * Universal RibbonMenu factory — builds dynamic menus from ANY data source.
 *
 * ═══════════════════════════════════════════════════════════════════════════════════════════════════════
 * QUICK REFERENCE — copy the line you need into your Ribbon's ItemsLoading handler:
 * ═══════════════════════════════════════════════════════════════════════════════════════════════════════
 *
 *   // ── ENTITY MENUS (from MetadataRegistry) ──────────────────────────────────────────────────────
 *   RibbonContentBuilder.Fill(menu, registry, db, ExportEntity);                           // all
 *   RibbonContentBuilder.Fill(menu, registry, db, ExportEntity, EntityFilter.CostTables);  // filtered
 *   RibbonContentBuilder.Fill(menu, registry, db, ExportEntity, EntityFilter.GroupedByDomain); // grouped
 *   RibbonContentBuilder.Fill(menu, registry, db, ExportEntity, EntityFilter.Detailed);    // with sources
 *
 *   // ── SOURCE MENUS (drill into one entity's sources) ────────────────────────────────────────────
 *   RibbonContentBuilder.FillSources(menu, registry, db, "T_MATERIALS", SyncSource);
 *
 *   // ── ENTITY → SOURCE dual menu ────────────────────────────────────────────────────────────────
 *   RibbonContentBuilder.FillWithSources(menu, registry, db, (ek, sk) => SyncEntitySource(ek, sk));
 *
 *   // ── DATABASE TABLE MENU (any SQLite table → menu with grouping) ───────────────────────────────
 *   RibbonContentBuilder.FillFromTable(menu, db, "MBI_Sheet_Library", new QueryMenuConfig
 *   {
 *       KeyColumn      = "SheetKey",
 *       LabelColumn    = "label",
 *       ScreenTipCol   = "screentip",
 *       SuperTipCol    = "supertip",
 *       GroupCol        = "UI_GROUP",
 *       OrderCol        = "UI_ORDER",
 *       ActionCol       = "onAction",
 *       IconCol         = "ICON_KEY",
 *       EnabledCol      = "IsActive",
 *       WhereClause     = "IsActive = 1"
 *   }, RouteAction);
 *
 *   // ── RAW SQL MENU ──────────────────────────────────────────────────────────────────────────────
 *   RibbonContentBuilder.FillFromQuery(menu, db,
 *       "SELECT SheetKey, label, screentip, supertip, UI_GROUP FROM MY_TABLE",
 *       new QueryMenuConfig { KeyColumn="SheetKey", LabelColumn="label", GroupCol="UI_GROUP" },
 *       RouteAction);
 *
 *   // ── CUSTOM LIST MENU (any in-memory data) ─────────────────────────────────────────────────────
 *   RibbonContentBuilder.FillCustom(menu, myItems, DoSomething, groupByGroup: true);
 *
 * ═══════════════════════════════════════════════════════════════════════════════════════════════════════
 *
 * ARCHITECTURE:
 *   Section 1: Public API           — Fill, FillSources, FillFromTable, FillFromQuery, FillCustom
 *   Section 2: EntityFilter         — 15+ presets + custom lambda
 *   Section 3: QueryMenuConfig      — configurable column mapping for any DB table
 *   Section 4: CustomMenuItem       — simple POCO for FillCustom
 *   Section 5: Filter Engine        — applies EntityFilter criteria
 *   Section 6: Menu Construction    — flat / grouped / with sources
 *   Section 7: Rich ScreenTips      — entity + source tips
 *   Section 8: DB Query Builder     — reads any table with column config
 *   Section 9: Helpers              — GetEntityState, profile resolution, AddDisabled
 * ======================================================================================================== */

using mbiXaddin.Core.Entities;
using mbiXaddin.Core.Licensing;
using mbiXaddin.Core.Models;
using mbiXaddin.Infrastructure.Icon;
using mbiXaddin.Infrastructure.Database;
using mbiXaddin.Infrastructure.Services;
using Microsoft.Office.Tools.Ribbon;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
// SecurityContext alias removed — MyTables was dead code and has been deleted

namespace mbiXaddin.UI.Commands
{
    // ════════════════════════════════════════════════════════════
    // SECTION 2: ENTITY FILTER
    // ════════════════════════════════════════════════════════════

    /// <summary>
    /// Describes which entities to show. All criteria are ANDed.
    /// Use built-in presets or build custom filters.
    /// </summary>
    public sealed class EntityFilter
    {
        public string Title { get; set; }
        public LicenseTier? Tier { get; set; }
        public EntityType? Type { get; set; }
        public BusinessDomain? Domain { get; set; }
        public bool? ActiveOnly { get; set; } = true;
        public string EntityKey { get; set; }
        public HashSet<string> EntityKeys { get; set; }
        public bool RequireSources { get; set; }
        public bool RequireData { get; set; }
        public bool OnlyWithIssues { get; set; }
        public bool OnlyNeverSynced { get; set; }
        public GroupBy GroupBy { get; set; } = GroupBy.None;
        public bool ShowSources { get; set; }
        public Func<TableMetadataContext, bool> Custom { get; set; }
        public int MaxItems { get; set; }
        /// <summary>Expand ExportViews into sub-menus. Default: false.</summary>
        public bool ExpandViews { get; set; }

        /// <summary>Open linked entities alongside main entity. Default: false.</summary>
        public bool IncludeLinked { get; set; }

        // ── Built-in presets ──
        public static EntityFilter All => new EntityFilter { Title = "All Tables" };
        public static EntityFilter CostTables => new EntityFilter { Title = "Cost Tables", Type = EntityType.COST };
        public static EntityFilter RefTables => new EntityFilter { Title = "Reference Tables", Type = EntityType.REF };
        public static EntityFilter FreeTables => new EntityFilter { Title = "Free Tables", Tier = LicenseTier.Free };
        public static EntityFilter PremiumTables => new EntityFilter { Title = "Premium", Custom = c => c.Definition.LICENSE_TIER != LicenseTier.Free };
        public static EntityFilter WithData => new EntityFilter { Title = "With Data", RequireData = true };
        public static EntityFilter Empty => new EntityFilter { Title = "Empty Tables", Custom = c => true };
        public static EntityFilter NeverSynced => new EntityFilter { Title = "Never Synced", OnlyNeverSynced = true };
        public static EntityFilter WithIssues => new EntityFilter { Title = "With Issues", OnlyWithIssues = true };
        public static EntityFilter NoSources => new EntityFilter { Title = "No Sources", Custom = c => !c.HasActiveSources };
        public static EntityFilter Materials => new EntityFilter { Title = "Materials", Domain = BusinessDomain.MATERIAL };
        public static EntityFilter GroupedByType => new EntityFilter { Title = "By Type", GroupBy = GroupBy.Type };
        public static EntityFilter GroupedByDomain => new EntityFilter { Title = "By Domain", GroupBy = GroupBy.Domain };
        public static EntityFilter GroupedByTier => new EntityFilter { Title = "By License", GroupBy = GroupBy.Tier };
        public static EntityFilter Detailed => new EntityFilter { Title = "Detailed", ShowSources = true };
        public static EntityFilter ByKey(string key) => new EntityFilter { EntityKey = key, ActiveOnly = null };
        public static EntityFilter ByKeys(params string[] keys) => new EntityFilter
        { EntityKeys = new HashSet<string>(keys, StringComparer.OrdinalIgnoreCase) };
        public static EntityFilter WithViews => new EntityFilter { Title = "With Views", ExpandViews = true };
        public static EntityFilter FullExport => new EntityFilter { Title = "Full Export", ExpandViews = true, IncludeLinked = true };
    }

    public enum GroupBy { None, Type, Domain, Tier, Region }

    // ════════════════════════════════════════════════════════════
    // SECTION 3: QUERY MENU CONFIG
    // ════════════════════════════════════════════════════════════

    /// <summary>
    /// Maps database columns to menu item properties.
    /// Use with FillFromTable / FillFromQuery for any SQLite table.
    /// Only KeyColumn is required — all others are optional.
    /// </summary>
    public sealed class QueryMenuConfig
    {
        // ── Required ──
        /// <summary>Column used as the unique identifier. Passed to the action delegate.</summary>
        public string KeyColumn { get; set; } = "Key";

        // ── Display ──
        /// <summary>Column for button label. Falls back to KeyColumn if null.</summary>
        public string LabelColumn { get; set; }

        /// <summary>Column for ScreenTip (title tooltip). Null = no screentip.</summary>
        public string ScreenTipCol { get; set; }

        /// <summary>Column for SuperTip (body tooltip). Null = no supertip.</summary>
        public string SuperTipCol { get; set; }

        /// <summary>Column for Office icon ID. Null = no icon.</summary>
        public string IconCol { get; set; }

        // ── Grouping & Ordering ──
        /// <summary>Column to group items into sub-menus. Null = flat list.</summary>
        public string GroupCol { get; set; }

        /// <summary>Column to order items within groups. Null = alphabetical.</summary>
        public string OrderCol { get; set; }

        // ── Behavior ──
        /// <summary>Column containing the action/class name to route clicks. Null = use default action.</summary>
        public string ActionCol { get; set; }

        /// <summary>Column for enabled/disabled state (1/true = enabled). Null = all enabled.</summary>
        public string EnabledCol { get; set; }

        // ── SQL ──
        /// <summary>WHERE clause appended to auto-built query. Used only by FillFromTable.</summary>
        public string WhereClause { get; set; }

        /// <summary>Extra columns to SELECT (available via Tag for custom processing).</summary>
        public List<string> ExtraColumns { get; set; }
        /// <summary>Column for small description text below label.</summary>
        public string DescriptionCol { get; set; }

        /// <summary>Column for download URL or external link.</summary>
        public string UrlCol { get; set; }

        /// <summary>Column for visibility (1/true = visible). Null = all visible.</summary>
        public string VisibleCol { get; set; }

        /// <summary>Column for control size ("Large"/"Regular"). Only for top-level buttons.</summary>
        public string SizeCol { get; set; }

        // ── Helpers ──
        /// <summary>Returns all non-null column names for building SELECT.</summary>
        internal IEnumerable<string> AllColumns()
        {
            yield return KeyColumn;
            if (LabelColumn != null) yield return LabelColumn;
            if (ScreenTipCol != null) yield return ScreenTipCol;
            if (SuperTipCol != null) yield return SuperTipCol;
            if (DescriptionCol != null) yield return DescriptionCol;
            if (GroupCol != null) yield return GroupCol;
            if (OrderCol != null) yield return OrderCol;
            if (ActionCol != null) yield return ActionCol;
            if (IconCol != null) yield return IconCol;
            if (EnabledCol != null) yield return EnabledCol;
            if (VisibleCol != null) yield return VisibleCol;
            if (UrlCol != null) yield return UrlCol;
            if (SizeCol != null) yield return SizeCol;
            if (ExtraColumns != null)
                foreach (var c in ExtraColumns) yield return c;
        }
        // ── Presets ──
        /// <summary>Config for MBI_Sheet_Library table.</summary>
        public static QueryMenuConfig SheetLibrary => new QueryMenuConfig
        {
            KeyColumn = "SheetKey",
            LabelColumn = "label",
            ScreenTipCol = "screentip",
            SuperTipCol = "supertip",
            GroupCol = "UI_GROUP",
            OrderCol = "UI_ORDER",
            ActionCol = "onAction",
            IconCol = "ICON_KEY",
            EnabledCol = "IsActive",
            WhereClause = "IsActive = 1"
        };
    }

    // ════════════════════════════════════════════════════════════
    // SECTION 4: CUSTOM MENU ITEM
    // ════════════════════════════════════════════════════════════

    /// <summary>
    /// واصف عنصر Ribbon ديناميكي — يصف أي محتوى يُضاف للقوائم أو الأزرار.
    /// المحتوى قد يكون: جدول، صف في جدول، زر، منيو، أو منيو داخل منيو.
    /// الـ Action يحدد السلوك: export, download, stream, open, أو أي أمر مخصص.
    /// 
    /// أي model جديد ينفذ هذا الـ interface يعمل تلقائياً مع CreateRibbonItem.
    /// </summary>
    public interface IRibbonItemDescriptor
    {
        string Key { get; }
        string Label { get; }
        string ScreenTip { get; }
        string SuperTip { get; }
        string Action { get; }
        string Icon { get; }
        bool Enabled { get; }
    }

    /// <summary>
    /// A simple data item for building menus from any in-memory source.
    /// </summary>
    public sealed class CustomMenuItem : IRibbonItemDescriptor
    {
        public string Key { get; set; }
        public string Label { get; set; }
        public string ScreenTip { get; set; }
        public string SuperTip { get; set; }
        public string Group { get; set; }
        public string Action { get; set; }
        public string Icon { get; set; }
        public bool Enabled { get; set; } = true;
        public CustomMenuItem() { }
        public CustomMenuItem(string key, string label) { Key = key; Label = label; }
    }

    // ════════════════════════════════════════════════════════════
    // ENTITY MENU BUILDER
    // ════════════════════════════════════════════════════════════

    public static class RibbonContentBuilder
    {
        // ════════════════════════════════════════════════════════════
        // SECTION 1: PUBLIC API
        // ════════════════════════════════════════════════════════════

        // ── ENTITY MENUS ─────────────────────────────────────────

        /// <summary>
        /// Fills a RibbonMenu with entity buttons from MetadataRegistry.
        /// Action receives ENTITY_KEY.
        /// </summary>
        public static void Fill(
            RibbonMenu menu,
            IMetadataRegistry registry,
            LocalDbManager db,
            Action<string> action,
            EntityFilter filter = null,
            IIconService iconService = null)
        {
            if (menu == null || registry == null || action == null) return;
            filter = filter ?? EntityFilter.All;
            menu.Items.Clear();
            var factory = Globals.Factory.GetRibbonFactory();
            var entities = ApplyFilter(registry, db, filter);

            if (entities.Count == 0)
            {
                AddDisabled(menu, factory, "No tables found. Run a sync first.");
                return;
            }

            if (filter.GroupBy != GroupBy.None)
                BuildGrouped(menu, factory, entities, db, action, filter, iconService);
            else
                BuildFlat(menu, factory, entities, db, action, filter, iconService);

            AddFooter(menu, factory, entities.Count);
        }

        /// <summary>
        /// Fills a RibbonMenu with sources for a single entity.
        /// Action receives SOURCE_KEY.
        /// </summary>
        public static void FillSources(
            RibbonMenu menu,
            IMetadataRegistry registry,
            LocalDbManager db,
            string entityKey,
            Action<string> action,
            IIconService iconService = null)
        {
            if (menu == null || registry == null || action == null) return;
            menu.Items.Clear();
            var factory = Globals.Factory.GetRibbonFactory();

            var ctx = registry.Get(entityKey);
            if (ctx == null || ctx.Sources == null || ctx.Sources.Count == 0)
            {
                AddDisabled(menu, factory, $"No sources for {entityKey}");
                return;
            }

            // Preload sync states once to avoid N queries inside the loop below.
            // db==null is a valid scenario (tests, degraded mode); keep snapshot null then.
            var statesSnapshot = db?.GetAllSyncStates();

            foreach (var src in ctx.Sources.OrderBy(s => s.SOURCE_KEY))
            {
                var info = GetSourceInfo(db, entityKey, src, statesSnapshot);
                var btn = factory.CreateRibbonButton();
                btn.Label = $"{info.Icon} {src.DISPLAY_LABEL ?? src.SOURCE_KEY}";
                btn.ScreenTip = src.SOURCE_KEY;
                btn.SuperTip = info.Tip;
                btn.Tag = src.SOURCE_KEY;
                btn.Click += (s, e) => action(((RibbonButton)s).Tag?.ToString());
                menu.Items.Add(btn);
            }
        }

        /// <summary>
        /// Fills a RibbonMenu with entities, each having a sub-menu of sources.
        /// Action receives (ENTITY_KEY, SOURCE_KEY).
        /// </summary>
        public static void FillWithSources(
            RibbonMenu menu,
            IMetadataRegistry registry,
            LocalDbManager db,
            Action<string, string> action,
            EntityFilter filter = null)
        {
            if (menu == null || registry == null || action == null) return;
            filter = filter ?? EntityFilter.All;
            filter.ShowSources = true;
            menu.Items.Clear();
            var factory = Globals.Factory.GetRibbonFactory();
            var entities = ApplyFilter(registry, db, filter);

            if (entities.Count == 0)
            {
                AddDisabled(menu, factory, "No tables found.");
                return;
            }

            // Preload sync states once — the nested loop below could have caused
            // ~N*M queries (entities × sources) on every menu rebuild.
            var statesSnapshot = db?.GetAllSyncStates();

            foreach (var item in entities)
            {
                var ctx = item.Context;
                if (ctx.Sources == null || ctx.Sources.Count == 0) continue;

                var subMenu = factory.CreateRibbonMenu();
                subMenu.Label = $"{item.Icon} {item.Label}";
                subMenu.ScreenTip = ctx.EntityKey;
                subMenu.SuperTip = item.Tip;

                foreach (var src in ctx.Sources.OrderBy(s => s.SOURCE_KEY))
                {
                    var srcInfo = GetSourceInfo(db, ctx.EntityKey, src, statesSnapshot);
                    var srcBtn = factory.CreateRibbonButton();
                    srcBtn.Label = $"{srcInfo.Icon} {src.DISPLAY_LABEL ?? src.SOURCE_KEY}";
                    srcBtn.ScreenTip = src.SOURCE_KEY;
                    srcBtn.SuperTip = srcInfo.Tip;
                    string ek = ctx.EntityKey, sk = src.SOURCE_KEY;
                    srcBtn.Click += (s, e) => action(ek, sk);
                    subMenu.Items.Add(srcBtn);
                }
                menu.Items.Add(subMenu);
            }
        }

        // ── DATABASE TABLE MENUS ─────────────────────────────────

        /// <summary>
        /// Fills a RibbonMenu from a SQLite table using configurable column mapping.
        /// Builds SELECT automatically from config. Supports grouping, ordering, icons, actions.
        ///
        /// Simple action (key only):
        ///   FillFromTable(menu, db, "MY_TABLE", config, key => DoSomething(key));
        ///
        /// Routed action (action + key):
        ///   FillFromTable(menu, db, "MY_TABLE", config, (action, key) => Route(action, key));
        /// </summary>
        public static void FillFromTable(
            RibbonMenu menu,
            LocalDbManager db,
            string tableName,
            QueryMenuConfig config,
            Action<string> action)
        {
            FillFromTable(menu, db, tableName, config, (actionName, key) => action(key));
        }

        /// <summary>
        /// Fills a RibbonMenu from a SQLite table with action routing.
        /// Action receives (actionClassName, key).
        /// </summary>
        public static void FillFromTable(
            RibbonMenu menu,
            LocalDbManager db,
            string tableName,
            QueryMenuConfig config,
            Action<string, string> action, IIconService iconService = null)
        {
            if (menu == null || db == null || config == null || action == null) return;

            // Build SELECT from config
            var cols = config.AllColumns().Distinct(StringComparer.OrdinalIgnoreCase);
            string select = string.Join(", ", cols.Select(c => $"[{c}]"));
            string sql = $"SELECT {select} FROM [{tableName}]";
            if (!string.IsNullOrEmpty(config.WhereClause))
                sql += $" WHERE {config.WhereClause}";
            if (!string.IsNullOrEmpty(config.OrderCol))
                sql += $" ORDER BY [{config.GroupCol ?? config.OrderCol}], [{config.OrderCol}]";
            else if (!string.IsNullOrEmpty(config.GroupCol))
                sql += $" ORDER BY [{config.GroupCol}]";

            FillFromQuery(menu, db, sql, config, action, iconService);
        }

        /// <summary>
        /// Fills a RibbonMenu from a raw SQL query with configurable column mapping.
        /// Simple action (key only).
        /// </summary>
        public static void FillFromQuery(
            RibbonMenu menu,
            LocalDbManager db,
            string sql,
            QueryMenuConfig config,
            Action<string> action)
        {
            FillFromQuery(menu, db, sql, config, (actionName, key) => action(key));
        }

        /// <summary>
        /// Fills a RibbonMenu from a raw SQL query with configurable column mapping.
        /// Routed action receives (actionClassName, key).
        /// </summary>
        public static void FillFromQuery(
            RibbonMenu menu,
            LocalDbManager db,
            string sql,
            QueryMenuConfig config,
            Action<string, string> action,
            IIconService iconService = null)
        {
            if (menu == null || db == null || config == null || action == null) return;
            menu.Items.Clear();
            var factory = Globals.Factory.GetRibbonFactory();

            try
            {
                var dt = db.ExecuteDataTable(sql);
                if (dt == null || dt.Rows.Count == 0)
                {
                    AddDisabled(menu, factory, "No items found.");
                    return;
                }

                var items = ParseQueryResults(dt, config);

                if (!string.IsNullOrEmpty(config.GroupCol) &&
                    items.Any(i => !string.IsNullOrEmpty(i.Group)))
                {
                    // Grouped
                    var groups = items.GroupBy(i => i.Group ?? "Other").OrderBy(g => g.Key);
                    foreach (var grp in groups)
                    {
                        var subMenu = factory.CreateRibbonMenu();
                        subMenu.Label = grp.Key;
                        foreach (var item in grp)
                            subMenu.Items.Add(CreateRibbonItem(factory, item, action, iconService));  // ← NEW
                        menu.Items.Add(subMenu);
                    }
                }
                else
                {
                    // Flat
                    foreach (var item in items)
                        menu.Items.Add(CreateRibbonItem(factory, item, action, iconService));  // ← NEW
                }

                AddFooter(menu, factory, items.Count);
            }
            catch (Exception ex)
            {
                AddDisabled(menu, factory, $"Error: {ex.Message}");
            }
        }

        // ── CUSTOM LIST MENUS ────────────────────────────────────

        /// <summary>
        /// Fills a RibbonMenu from a custom in-memory list.
        /// Simple action (key only).
        /// </summary>
        public static void FillCustom(
            RibbonMenu menu,
            IEnumerable<CustomMenuItem> items,
            Action<string> action,
            bool groupByGroup = false)
        {
            FillCustom(menu, items, (actionName, key) => action(key), groupByGroup);
        }

        /// <summary>
        /// Fills a RibbonMenu from a custom in-memory list.
        /// Routed action receives (action, key) if item.Action is set.
        /// </summary>
        public static void FillCustom(
            RibbonMenu menu,
            IEnumerable<CustomMenuItem> items,
            Action<string, string> action,
            bool groupByGroup = false,
            IIconService iconService = null)
        {
            if (menu == null || items == null || action == null) return;
            menu.Items.Clear();
            var factory = Globals.Factory.GetRibbonFactory();
            var list = items.ToList();

            if (list.Count == 0)
            {
                AddDisabled(menu, factory, "No items available.");
                return;
            }

            if (groupByGroup && list.Any(i => !string.IsNullOrEmpty(i.Group)))
            {
                foreach (var grp in list.GroupBy(i => i.Group ?? "Other").OrderBy(g => g.Key))
                {
                    var subMenu = factory.CreateRibbonMenu();
                    subMenu.Label = grp.Key;
                    foreach (var item in grp)
                        subMenu.Items.Add(CreateRibbonItem(factory, item, action, iconService));  // ← NEW
                    menu.Items.Add(subMenu);
                }
            }
            else
            {
                foreach (var item in list)
                    menu.Items.Add(CreateRibbonItem(factory, item, action, iconService));     // ← NEW
            }

            AddFooter(menu, factory, list.Count);
        }

        // ════════════════════════════════════════════════════════════
        // SECTION 5: FILTER ENGINE
        // ════════════════════════════════════════════════════════════

        private static List<EntityItem> ApplyFilter(IMetadataRegistry registry, LocalDbManager db, EntityFilter f)
        {
            IEnumerable<TableMetadataContext> q = registry.GetAll();

            if (f.ActiveOnly == true) q = q.Where(c => c.IsActive);
            if (f.ActiveOnly == false) q = q.Where(c => !c.IsActive);
            if (f.Tier.HasValue) q = q.Where(c => c.Definition.LICENSE_TIER == f.Tier.Value);
            if (f.Type.HasValue) q = q.Where(c => c.Definition.ENTITY_TYPE == f.Type.Value);
            if (f.Domain.HasValue) q = q.Where(c => c.Definition.BUSINESS_DOMAIN == f.Domain.Value);
            if (f.RequireSources) q = q.Where(c => c.HasActiveSources);
            if (!string.IsNullOrEmpty(f.EntityKey))
                q = q.Where(c => string.Equals(c.EntityKey, f.EntityKey, StringComparison.OrdinalIgnoreCase));
            if (f.EntityKeys != null && f.EntityKeys.Count > 0)
                q = q.Where(c => f.EntityKeys.Contains(c.EntityKey));
            if (f.Custom != null) q = q.Where(f.Custom);

            // Filter by IsVisibleInMenu (respects IS_ACTIVE + IS_VISIBLE + RIBBON_CONFIG.IsVisible)
            q = q.Where(c => c.Definition.IsVisibleInMenu);

            var list = q
                .OrderBy(c => c.Definition.EffectiveGroup ?? string.Empty)
                .ThenBy(c => c.Definition.EffectiveOrder)
                .ThenBy(c => c.Definition.EffectiveLabel)
                .ToList();


            // Decision 15-A: load the sync-state snapshot ONCE and reuse it for both the filter
            // predicate AND BuildEntityItem below. Previously BuildEntityItem (L630) queried the DB
            // per entity (GetEntityState without a snapshot) → N+1 queries on the UI thread when a
            // menu with many entities is opened.
            var statesSnapshot = db?.GetAllSyncStates();

            if (db != null && (f.RequireData || f.OnlyNeverSynced || f.OnlyWithIssues))
            {
                list = list.Where(c =>
                {
                    var state = GetEntityState(db, c.EntityKey, statesSnapshot);
                    if (f.RequireData && state.Rows <= 0) return false;
                    if (f.OnlyNeverSynced && state.Status != null && state.Status != "NEVER_SYNCED") return false;
                    if (f.OnlyWithIssues && !state.HasIssues) return false;
                    return true;
                }).ToList();
            }

            if (f.MaxItems > 0 && list.Count > f.MaxItems)
                list = list.Take(f.MaxItems).ToList();

            return list.Select(c => BuildEntityItem(c, db, statesSnapshot)).ToList();
        }

        // ════════════════════════════════════════════════════════════
        // SECTION 6: MENU CONSTRUCTION
        // ════════════════════════════════════════════════════════════

        private static void BuildFlat(
                            RibbonMenu menu, RibbonFactory factory,
                            List<EntityItem> items, LocalDbManager db,
                            Action<string> action, EntityFilter filter,
                            IIconService iconService = null)                  // ← NEW
        {
            // Preload sync states once for the entire grouped-export menu build.
            // The inner ShowSources branch below reads many src states in a loop.
            var statesSnapshot = db?.GetAllSyncStates();

            foreach (var item in items)
            {
                // ── ExportViews → sub-menu ──
                if (filter.ExpandViews && item.Context.HasExportViews)
                {
                    var subMenu = factory.CreateRibbonMenu();
                    subMenu.Label = $"{item.Icon} {item.Label}";
                    subMenu.ScreenTip = item.Context.EntityKey;
                    subMenu.SuperTip = item.Tip;

                    // NEW: real icon on the sub-menu too
                    ApplySubMenuIcon(subMenu, item, iconService);     // ← NEW

                    // Group views by GROUP_NAME
                    var views = item.Context.ExportViews;
                    var grouped = views.Where(v => !string.IsNullOrEmpty(v.GROUP_NAME))
                        .GroupBy(v => v.GROUP_NAME);
                    var ungrouped = views.Where(v => string.IsNullOrEmpty(v.GROUP_NAME));

                    foreach (var grp in grouped.OrderBy(g => g.Key))
                    {
                        var grpMenu = factory.CreateRibbonMenu();
                        grpMenu.Label = grp.Key;
                        foreach (var view in grp.OrderBy(v => v.SORT_ORDER))
                            grpMenu.Items.Add(CreateViewButton(factory, item.Context.EntityKey, view, action));
                        subMenu.Items.Add(grpMenu);
                    }

                    if (grouped.Any() && ungrouped.Any())
                        subMenu.Items.Add(factory.CreateRibbonSeparator());

                    foreach (var view in ungrouped.OrderBy(v => v.SORT_ORDER))
                        subMenu.Items.Add(CreateViewButton(factory, item.Context.EntityKey, view, action));

                    menu.Items.Add(subMenu);
                }
                // ── ShowSources → sub-menu with sources ──
                else if (filter.ShowSources && item.Context.Sources != null && item.Context.Sources.Count > 0)
                {
                    var subMenu = factory.CreateRibbonMenu();
                    subMenu.Label = $"{item.Icon} {item.Label}";
                    subMenu.ScreenTip = item.Context.EntityKey;
                    subMenu.SuperTip = item.Tip;

                    // NEW: real icon on the sub-menu.
                    ApplySubMenuIcon(subMenu, item, iconService);    // ← NEW

                    var allBtn = factory.CreateRibbonButton();
                    allBtn.Label = $"\u25b6 Export All";
                    allBtn.Tag = item.Context.EntityKey;
                    allBtn.Click += (s, e) => action(((RibbonButton)s).Tag?.ToString());
                    subMenu.Items.Add(allBtn);
                    subMenu.Items.Add(factory.CreateRibbonSeparator());

                    foreach (var src in item.Context.Sources.OrderBy(s => s.SOURCE_KEY))
                    {
                        var srcInfo = GetSourceInfo(db, item.Context.EntityKey, src, statesSnapshot);
                        var srcBtn = factory.CreateRibbonButton();
                        srcBtn.Label = $"{srcInfo.Icon} {src.DISPLAY_LABEL ?? src.SOURCE_KEY}";
                        srcBtn.ScreenTip = src.SOURCE_KEY;
                        srcBtn.SuperTip = srcInfo.Tip;
                        subMenu.Items.Add(srcBtn);
                    }
                    menu.Items.Add(subMenu);
                }
                // ── Default → single button ──
                else
                {
                    menu.Items.Add(CreateEntityButton(factory, item, action, iconService));   // ← pass through
                }
            }
        }

        private static void BuildGrouped(
            RibbonMenu menu, RibbonFactory factory,
            List<EntityItem> items, LocalDbManager db,
            Action<string> action, EntityFilter filter,
            IIconService iconService = null)
        {
            foreach (var grp in GroupItems(items, filter.GroupBy))
            {
                var subMenu = factory.CreateRibbonMenu();
                subMenu.Label = $"{grp.Key} ({grp.Items.Count})";
                foreach (var item in grp.Items)
                    subMenu.Items.Add(CreateEntityButton(factory, item, action, iconService));
                menu.Items.Add(subMenu);
            }
        }

        // ════════════════════════════════════════════════════════════
        // SECTION 7: BUTTON FACTORIES
        // ════════════════════════════════════════════════════════════

        private static RibbonButton CreateEntityButton(
            RibbonFactory factory,
            EntityItem item,
            Action<string> action,
            IIconService iconService = null)   // ← NEW (optional for backward-compat within MenuBuilder)
        {
            var btn = factory.CreateRibbonButton();

            // Label retains the status emoji (✓ ⚠ ⏳ 🔒) since it conveys sync state;
            // the entity's visual icon (PNG/SVG) is applied separately on top.
            btn.Label = $"{item.Icon} {item.Label}";
            btn.ScreenTip = item.Context.EntityKey;
            btn.SuperTip = item.Tip;
            btn.Tag = item.Context.EntityKey;
            btn.Click += (s, e) => action(((RibbonButton)s).Tag?.ToString());

            // Apply the real icon from RIBBON_CONFIG (distinct from status emoji).
            // ControlSize decides 16px vs 32px.
            string fileIcon = item.Context?.Definition?.RIBBON_CONFIG?.Icon;
            if (!string.IsNullOrEmpty(fileIcon))
            {
                bool isLarge = btn.ControlSize ==
                    Microsoft.Office.Core.RibbonControlSize.RibbonControlSizeLarge;
                ApplyButtonIcon(btn, fileIcon, iconService, isLarge);
            }

            return btn;
        }
        /// <summary>
        /// ينشئ عنصر Ribbon بنمط Action(actionName, key).
        /// يعمل مع أي model ينفذ IRibbonItemDescriptor:
        /// QueryItem, CustomMenuItem, أو أي نوع مستقبلي.
        /// </summary>
        private static RibbonButton CreateRibbonItem(
            RibbonFactory factory, IRibbonItemDescriptor item,
            Action<string, string> action,
            IIconService iconService = null)
        {
            var btn = factory.CreateRibbonButton();
            btn.Label = item.Label ?? item.Key;
            btn.Enabled = item.Enabled;
            btn.Tag = $"{item.Action ?? ""}|{item.Key}";
            if (item.ScreenTip != null) btn.ScreenTip = item.ScreenTip;
            if (item.SuperTip != null) btn.SuperTip = item.SuperTip;

            ApplyButtonIcon(btn, item.Icon, iconService);

            btn.Click += (s, e) =>
            {
                string tag = ((RibbonButton)s).Tag?.ToString() ?? "";
                int sep = tag.IndexOf('|');
                string actName = sep > 0 ? tag.Substring(0, sep) : "";
                string key = sep >= 0 ? tag.Substring(sep + 1) : tag;
                action(actName, key);
            };
            return btn;
        }


        private static RibbonButton CreateViewButton(
            RibbonFactory factory, string entityKey, ExportViewEntity view, Action<string> action)
        {
            var btn = factory.CreateRibbonButton();
            btn.Label = view.EffectiveLabel;
            if (!string.IsNullOrEmpty(view.SCREEN_TIP)) btn.ScreenTip = view.SCREEN_TIP;
            if (!string.IsNullOrEmpty(view.SUPER_TIP)) btn.SuperTip = view.SUPER_TIP;
            if (!string.IsNullOrEmpty(view.ICON))
            {
                try { btn.OfficeImageId = view.ICON; } catch { /* [EXPECTED] Invalid MSO ID — ignore, button works without icon. */ }
            }
            btn.Tag = $"{entityKey}|{view.VIEW_KEY}";
            btn.Click += (s, e) => action(((RibbonButton)s).Tag?.ToString());
            return btn;
        }


        // ════════════════════════════════════════════════════════════
        // SECTION 8: RICH SCREENTIPS (Entities + Sources)
        // ════════════════════════════════════════════════════════════

        private static EntityItem BuildEntityItem(
            TableMetadataContext ctx,
            LocalDbManager db,
            IReadOnlyDictionary<string, SyncStateRecord> statesSnapshot = null)
        {
            var def = ctx.Definition;
            // Decision 15-A: use the caller-supplied snapshot (one query for the whole menu) instead
            // of querying per entity.
            var state = db != null ? GetEntityState(db, ctx.EntityKey, statesSnapshot) : new EntityState();

            string icon;
            if (!ctx.IsActive) icon = "\u25cb";
            else if (state.HasIssues) icon = "\u26a0";
            else if (state.Status == "SYNCED") icon = "\u2705";
            else if (state.Status == null || state.Status == "NEVER_SYNCED") icon = "\u23f3";
            else if (state.Status == "TEASER") icon = "\uD83D\uDD12";
            else icon = "\u25cf";

            var tip = new System.Text.StringBuilder();
            tip.AppendLine($"Strategy: {def?.STORAGE_STRATEGY}");
            tip.AppendLine($"License: {def?.LICENSE_TIER}");
            tip.AppendLine($"Type: {def?.ENTITY_TYPE?.ToString() ?? "not set"}");
            tip.AppendLine($"Domain: {def?.BUSINESS_DOMAIN?.ToString() ?? "not set"}");
            tip.AppendLine($"Columns: {(ctx.HasColumns ? ctx.Columns.Count : 0)}");
            tip.AppendLine($"Sources: {ctx.Sources?.Count ?? 0}");
            var pk = ctx.PrimaryKeyColumn;
            tip.AppendLine($"PK: {(pk != null ? $"{pk.ATTRIBUTE_KEY} ({pk.DATA_TYPE})" : "NONE \u26a0")}");
            tip.AppendLine($"\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500");
            tip.AppendLine($"Status: {state.Status ?? "Never synced"}");
            tip.AppendLine($"Rows: {state.Rows}");
            if (!string.IsNullOrEmpty(state.LastSync)) tip.AppendLine($"Last Sync: {state.LastSync}");
            if (pk == null) tip.AppendLine($"\u26a0 No PK!");
            if (!ctx.HasActiveSources) tip.AppendLine($"\u26a0 No sources!");
            if (!ctx.IsActive) tip.AppendLine($"\u274c INACTIVE");
            if (def?.IsUxResolved == true)
            {
                var ux = def.UX_CONFIG;
                var parts = new List<string>();
                if (ux.TabColor != null) parts.Add($"Tab={ux.TabColor}");
                if (ux.Direction != null) parts.Add($"Dir={ux.Direction}");
                if (ux.ZoomLevel.HasValue) parts.Add($"Zoom={ux.ZoomLevel}%");
                if (parts.Count > 0) tip.AppendLine($"UX: {string.Join(", ", parts)}");
            }

            return new EntityItem
            {
                Context = ctx,
                Icon = icon,
                Label = def.EffectiveLabel,
                Tip = tip.ToString().TrimEnd()
            };
        }

        private static SourceInfo GetSourceInfo(
            LocalDbManager db,
            string entityKey,
            DataSourceEntity src,
            IReadOnlyDictionary<string, SyncStateRecord> preloadedStates = null)
        {
            var info = new SourceInfo { Icon = src.IS_ACTIVE ? "\u25cf" : "\u25cb" };

            // Prefer the pre-loaded snapshot (one DB hit for the whole menu rebuild).
            // Fall back to a direct query if the caller didn't provide it.
            SyncStateRecord st = null;
            if (preloadedStates != null)
            {
                preloadedStates.TryGetValue($"{entityKey}|{src.SOURCE_KEY}", out st);
            }
            else if (db != null)
            {
                try { st = db.GetSyncState(entityKey, src.SOURCE_KEY); }
                catch { /* fall through — st stays null, UI shows NEVER */ }
            }

            if (st != null)
            {
                info.Icon = st.SyncStatus == "SYNCED" ? "\u2705" : "\u25cf";
                info.Status = st.SyncStatus;
                info.Rows = st.RowCount;
                info.LastSync = st.SyncedAt?.ToString("yyyy-MM-dd HH:mm");
            }
            else if (db != null || preloadedStates != null)
            {
                // Preserve legacy behaviour: show NEVER only when the caller wanted
                // state info (by passing db or a snapshot). If both are null the
                // caller doesn't care, so we leave the default icon from above.
                info.Icon = "\u23f3";
                info.Status = "NEVER";
            }

            // Profile resolution
            string profLabel;
            if (string.IsNullOrWhiteSpace(src.PROFILE_KEY))
                profLabel = $"{entityKey} (auto)";
            else if (string.Equals(src.PROFILE_KEY, "DEFAULT", StringComparison.OrdinalIgnoreCase))
                profLabel = $"{entityKey} (default)";
            else
                profLabel = src.PROFILE_KEY;

            var tip = new System.Text.StringBuilder();
            tip.AppendLine($"Profile: {profLabel}");
            tip.AppendLine($"Region: {(string.IsNullOrEmpty(src.SOURCE_REGION) ? "GLOBAL" : src.SOURCE_REGION)}");
            tip.AppendLine($"Version: {src.VERSION_TAG ?? "not set"}");
            tip.AppendLine($"License: {src.MIN_LICENSE_REQ}");
            tip.AppendLine($"Status: {info.Status ?? "Unknown"}");
            tip.AppendLine($"Rows: {info.Rows}");
            if (!string.IsNullOrEmpty(info.LastSync)) tip.AppendLine($"Last: {info.LastSync}");
            if (!src.IS_ACTIVE) tip.AppendLine($"\u26a0 INACTIVE");
            info.Tip = tip.ToString().TrimEnd();
            return info;
        }

        // ════════════════════════════════════════════════════════════
        // SECTION 9: DB QUERY PARSER
        // ════════════════════════════════════════════════════════════

        private static List<QueryItem> ParseQueryResults(System.Data.DataTable dt, QueryMenuConfig config)
        {
            var items = new List<QueryItem>(dt.Rows.Count);

            foreach (DataRow row in dt.Rows)
            {
                var item = new QueryItem
                {
                    Key = GetCol(row, config.KeyColumn),
                    Label = GetCol(row, config.LabelColumn) ?? GetCol(row, config.KeyColumn),
                    ScreenTip = GetCol(row, config.ScreenTipCol),
                    SuperTip = GetCol(row, config.SuperTipCol),
                    Group = GetCol(row, config.GroupCol),
                    Action = GetCol(row, config.ActionCol),
                    Icon = GetCol(row, config.IconCol),
                    Order = GetIntCol(row, config.OrderCol),
                    Enabled = config.EnabledCol == null || IsEnabled(row, config.EnabledCol)
                };
                items.Add(item);
            }

            // Sort by order within groups
            return items.OrderBy(i => i.Group ?? "").ThenBy(i => i.Order).ThenBy(i => i.Label).ToList();
        }

        private static string GetCol(DataRow row, string colName)
        {
            if (string.IsNullOrEmpty(colName)) return null;
            if (!row.Table.Columns.Contains(colName)) return null;
            var val = row[colName];
            if (val == DBNull.Value || val == null) return null;
            return val.ToString().Trim();
        }

        private static int GetIntCol(DataRow row, string colName)
        {
            string val = GetCol(row, colName);
            if (val == null) return 9999;
            return int.TryParse(val, out int i) ? i : 9999;
        }

        private static bool IsEnabled(DataRow row, string colName)
        {
            string val = GetCol(row, colName);
            if (val == null) return true;
            return val == "1" || string.Equals(val, "true", StringComparison.OrdinalIgnoreCase);
        }

        // ════════════════════════════════════════════════════════════
        // SECTION 10: GROUPING
        // ════════════════════════════════════════════════════════════

        private static List<MenuGroup> GroupItems(List<EntityItem> items, GroupBy groupBy)
        {
            IEnumerable<IGrouping<string, EntityItem>> grouped;
            switch (groupBy)
            {
                case GroupBy.None:
                    // Group by RIBBON_CONFIG.Group if available
                    grouped = items.GroupBy(i => i.Context.Definition?.EffectiveGroup ?? "Other");
                    break;
                case GroupBy.Type: grouped = items.GroupBy(i => i.Context.Definition?.ENTITY_TYPE?.ToString() ?? "Untyped"); break;
                case GroupBy.Domain: grouped = items.GroupBy(i => i.Context.Definition?.BUSINESS_DOMAIN?.ToString() ?? "General"); break;
                case GroupBy.Tier: grouped = items.GroupBy(i => i.Context.Definition?.LICENSE_TIER.ToString() ?? "Free"); break;
                case GroupBy.Region:
                    grouped = items.GroupBy(i =>
                    {
                        var s = i.Context.Sources?.FirstOrDefault();
                        return s != null && !string.IsNullOrEmpty(s.SOURCE_REGION) ? s.SOURCE_REGION : "GLOBAL";
                    }); break;
                default: return new List<MenuGroup> { new MenuGroup { Key = "All", Items = items } };
            }
            return grouped.Select(g => new MenuGroup { Key = g.Key, Items = g.ToList() }).OrderBy(g => g.Key).ToList();
        }

        // ════════════════════════════════════════════════════════════
        // SECTION 11: HELPERS
        // ════════════════════════════════════════════════════════════
        /// <summary>
        /// Applies an icon to a button — file-based image if fileName contains '.',
        /// otherwise falls back to MSO OfficeImageId.
        /// Convention matches IconService: dot = file, no dot = MSO ID.
        /// </summary>
        /// <summary>
        /// Applies an icon to a button. Resolution order:
        ///   1. "Mso:XXX" prefix → strip, set as OfficeImageId
        ///   2. contains "."     → file via IconService (with isLarge respected)
        ///   3. otherwise        → treat as bare OfficeImageId (Office built-in)
        /// Convention aligned with RibbonControlService.ApplyIcon for consistency.
        /// </summary>
        private static void ApplyButtonIcon(RibbonButton btn, string icon, IIconService iconService, bool isLarge = false)
        {
            if (string.IsNullOrEmpty(icon)) return;

            // (1) Explicit Mso: prefix
            if (icon.StartsWith("Mso:", StringComparison.OrdinalIgnoreCase))
            {
                try { btn.OfficeImageId = icon.Substring(4); } catch { /* invalid MSO ID */ }
                return;
            }

            // (2) File reference
            bool isFile = icon.Contains(".");
            if (isFile && iconService != null)
            {
                var img = iconService.GetIcon(icon, isLarge);
                if (img != null)
                {
                    btn.Image = img;
                    btn.ShowImage = true;
                    return;
                }
                // Image missing on disk — fall through to OfficeImageId silently.
            }

            // (3) Bare Office built-in
            try { btn.OfficeImageId = icon; } catch { /* invalid MSO ID — ignore */ }
        }

        /// <summary>
        /// Applies the entity's RIBBON_CONFIG icon to a sub-menu (used when an
        /// entity has ExportViews or ShowSources).
        /// Silently no-ops if the entity has no Icon or iconService is unavailable.
        /// </summary>
        private static void ApplySubMenuIcon(RibbonMenu subMenu, EntityItem item, IIconService iconService)
        {
            string fileIcon = item?.Context?.Definition?.RIBBON_CONFIG?.Icon;
            if (string.IsNullOrEmpty(fileIcon) || iconService == null) return;

            if (fileIcon.StartsWith("Mso:", StringComparison.OrdinalIgnoreCase))
            {
                try { subMenu.OfficeImageId = fileIcon.Substring(4); }
                catch { /* intentional: an unknown built-in Mso image id is non-fatal — leave the default icon */ }
                return;
            }

            if (fileIcon.Contains("."))
            {
                var img = iconService.GetIcon(fileIcon, isLarge: false);
                if (img != null)
                {
                    subMenu.Image = img;
                    return;
                }
            }

            try { subMenu.OfficeImageId = fileIcon; }
            catch { /* intentional: an unknown built-in Mso image id is non-fatal — leave the default icon */ }
        }

        private static EntityState GetEntityState(
            LocalDbManager db,
            string entityKey,
            IReadOnlyDictionary<string, SyncStateRecord> preloadedStates = null)
        {
            var state = new EntityState();
            try
            {
                List<SyncStateRecord> sources;

                if (preloadedStates != null)
                {
                    // Filter the pre-loaded snapshot by entity — one pass over the dict.
                    sources = preloadedStates.Values
                        .Where(s => string.Equals(s.EntityKey, entityKey,
                            StringComparison.OrdinalIgnoreCase))
                        .ToList();
                }
                else
                {
                    sources = db?.GetEntitySyncStates(entityKey);
                }

                if (sources != null)
                {
                    var synced = sources.Where(s => s.SourceKey != "*").ToList();
                    if (synced.Count > 0)
                    {
                        state.Status = synced.All(s => s.SyncStatus == "SYNCED") ? "SYNCED" : "PARTIAL";
                        state.Rows = synced.Sum(s => s.RowCount);
                        state.LastSync = synced.Max(s => s.SyncedAt)?.ToString("yyyy-MM-dd HH:mm");
                        state.HasIssues = synced.Any(s =>
                            s.SyncStatus != "SYNCED" &&
                            s.SyncStatus != "SCHEMA_REBUILT" &&
                            s.SyncStatus != "SCHEMA_CREATED");
                    }
                }
            }
            catch (System.Exception ex)
            {
                // State aggregation is best-effort — return the default (NEVER) state on any failure.
                // Static helper with no ILoggerService in scope, so trace to the debug sink rather
                // than swallowing silently (project rule: no empty catch).
                System.Diagnostics.Debug.WriteLine($"[RibbonContentBuilder] Entity state aggregation failed for '{entityKey}': {ex.Message}");
            }
            return state;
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
            if (count > 5)
            {
                menu.Items.Add(factory.CreateRibbonSeparator());
                AddDisabled(menu, factory, $"{count} items");
            }
        }

        // ── Internal Data Models ──
        private sealed class EntityItem { public TableMetadataContext Context; public string Icon, Label, Tip; }
        private sealed class MenuGroup { public string Key; public List<EntityItem> Items; }
        private sealed class EntityState { public string Status, LastSync; public int Rows; public bool HasIssues; }
        private sealed class SourceInfo { public string Icon, Tip, Status; public int Rows; public string LastSync; }
        private sealed class QueryItem : IRibbonItemDescriptor
        {
            public string Key { get; set; }
            public string Label { get; set; }
            public string ScreenTip { get; set; }
            public string SuperTip { get; set; }
            public string Group { get; set; }
            public string Action { get; set; }
            public string Icon { get; set; }
            public int Order { get; set; }
            public bool Enabled { get; set; }
        }
    }
}