/* ========================================================================================================
 * FILE: RibbonContentBuilder.cs
 * NAMESPACE: mbiXaddin.UI.Commands
 * --------------------------------------------------------------------------------------------------------
 * Entity RibbonMenu factory — builds a dynamic menu of the registered tables from the MetadataRegistry.
 *
 * ═══════════════════════════════════════════════════════════════════════════════════════════════════════
 * QUICK REFERENCE — copy the line you need into your Ribbon's ItemsLoading handler:
 * ═══════════════════════════════════════════════════════════════════════════════════════════════════════
 *
 *   // ── ENTITY MENUS (from MetadataRegistry) — the delegate receives ENTITY_KEY ───────────────────
 *   RibbonContentBuilder.Fill(menu, registry, db, key => route(key));                        // all
 *   RibbonContentBuilder.Fill(menu, registry, db, onKey, EntityFilter.CostTables);           // filtered
 *   RibbonContentBuilder.Fill(menu, registry, db, onKey, EntityFilter.GroupedByDomain);      // grouped
 *   RibbonContentBuilder.Fill(menu, registry, db, onKey, EntityFilter.Detailed);             // with sources
 *
 *   Live use: mbiXRibbon.mnuExport_ItemsLoading builds the per-table "Update Table" menu with it
 *   (key => ActionRouter.Execute("UpdateTable", key)).
 *
 * ═══════════════════════════════════════════════════════════════════════════════════════════════════════
 *
 * ARCHITECTURE:
 *   Section 1: Public API           — Fill (entity menu; delegate receives ENTITY_KEY)
 *   Section 2: EntityFilter         — 15+ presets + custom lambda
 *   Section 5: Filter Engine        — applies EntityFilter criteria
 *   Section 6: Menu Construction    — flat / grouped / with sources / ExpandViews
 *   Section 7: Button Factories     — entity + view buttons
 *   Section 8: Rich ScreenTips      — entity + source tips
 *   Section 10: Grouping            — GroupBy Type/Domain/Tier/Region
 *   Section 11: Helpers             — GetEntityState, icons, AddDisabled/AddFooter
 *
 * NOTE: this file once held a generic menu toolkit (FillFromTable/FillFromQuery/FillCustom/FillSources/
 * FillWithSources + QueryMenuConfig/CustomMenuItem). Those had no callers after the ribbon systems were
 * unified onto RibbonControlService + LibraryMenuBuilder, and were removed. Only the entity-list Fill
 * remains — used by the Update-Table menu.
 * ======================================================================================================== */

using mbiXaddin.Core.Constants;
using mbiXaddin.Core.Entities;
using mbiXaddin.Core.Logging;   // ConfigCell — the one name of a config cell in a log line
using mbiXaddin.Core.Licensing;
using mbiXaddin.Core.Models;
using mbiXaddin.Core.UI;   // RibbonText.Clamp — enforce the ribbon 1024-char text limit
using mbiXaddin.Infrastructure.Icon;
using mbiXaddin.Infrastructure.Database;
using mbiXaddin.Infrastructure.Services;
using Microsoft.Office.Tools.Ribbon;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;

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
        public static EntityFilter CostTables => new EntityFilter { Title = "Cost Tables", Type = EntityType.PRICE_LIST };
        public static EntityFilter RefTables => new EntityFilter { Title = "Reference Tables", Type = EntityType.REFERENCE };
        public static EntityFilter FreeTables => new EntityFilter { Title = "Free Tables", Tier = LicenseTier.Free };
        public static EntityFilter PremiumTables => new EntityFilter { Title = "Premium", Custom = c => c.Definition.LICENSE_TIER != LicenseTier.Free };
        public static EntityFilter WithData => new EntityFilter { Title = "With Data", RequireData = true };
        public static EntityFilter Empty => new EntityFilter { Title = "Empty Tables", Custom = c => true };
        public static EntityFilter NeverSynced => new EntityFilter { Title = "Never Synced", OnlyNeverSynced = true };
        public static EntityFilter WithIssues => new EntityFilter { Title = "With Issues", OnlyWithIssues = true };
        public static EntityFilter NoSources => new EntityFilter { Title = "No Sources", Custom = c => !c.HasActiveSources };
        public static EntityFilter RateXTables => new EntityFilter { Title = "RateX", Domain = BusinessDomain.RateX };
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
            LicenseTier currentTier,
            EntityFilter filter = null,
            IIconService iconService = null)
        {
            if (menu == null || registry == null || action == null) return;
            filter = filter ?? EntityFilter.All;
            menu.Items.Clear();
            var factory = Globals.Factory.GetRibbonFactory();
            var entities = ApplyFilter(registry, db, filter, currentTier);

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

        // ════════════════════════════════════════════════════════════
        // SECTION 5: FILTER ENGINE
        // ════════════════════════════════════════════════════════════

        private static List<EntityItem> ApplyFilter(IMetadataRegistry registry, LocalDbManager db, EntityFilter f, LicenseTier currentTier)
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

            return list.Select(c => BuildEntityItem(c, db, currentTier, statesSnapshot)).ToList();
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
                    subMenu.SuperTip = RibbonText.Clamp(item.Tip);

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
                            grpMenu.Items.Add(CreateViewButton(factory, item.Context.EntityKey, view, action, iconService));
                        subMenu.Items.Add(grpMenu);
                    }

                    if (grouped.Any() && ungrouped.Any())
                        subMenu.Items.Add(factory.CreateRibbonSeparator());

                    foreach (var view in ungrouped.OrderBy(v => v.SORT_ORDER))
                        subMenu.Items.Add(CreateViewButton(factory, item.Context.EntityKey, view, action, iconService));

                    menu.Items.Add(subMenu);
                }
                // ── ShowSources → sub-menu with sources ──
                else if (filter.ShowSources && item.Context.Sources != null && item.Context.Sources.Count > 0)
                {
                    var subMenu = factory.CreateRibbonMenu();
                    subMenu.Label = $"{item.Icon} {item.Label}";
                    subMenu.ScreenTip = item.Context.EntityKey;
                    subMenu.SuperTip = RibbonText.Clamp(item.Tip);

                    // NEW: real icon on the sub-menu.
                    ApplySubMenuIcon(subMenu, item, iconService);    // ← NEW

                    var allBtn = factory.CreateRibbonButton();
                    allBtn.Label = $"▶ Export All";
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
                        srcBtn.SuperTip = RibbonText.Clamp(srcInfo.Tip);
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
            btn.SuperTip = RibbonText.Clamp(item.Tip);
            btn.Tag = item.Context.EntityKey;
            btn.Click += (s, e) => action(((RibbonButton)s).Tag?.ToString());

            // Apply the real icon from RIBBON_CONFIG (distinct from status emoji).
            // ControlSize decides 16px vs 32px.
            string fileIcon = item.Context?.Definition?.RIBBON_CONFIG?.Icon;
            if (!string.IsNullOrEmpty(fileIcon))
            {
                bool isLarge = btn.ControlSize ==
                    Microsoft.Office.Core.RibbonControlSize.RibbonControlSizeLarge;
                ApplyButtonIcon(btn, fileIcon, iconService, item.Context.EntityKey, isLarge);
            }

            return btn;
        }

        private static RibbonButton CreateViewButton(
            RibbonFactory factory, string entityKey, ExportViewEntity view, Action<string> action,
            IIconService iconService = null)
        {
            var btn = factory.CreateRibbonButton();
            btn.Label = view.EffectiveLabel;
            if (!string.IsNullOrEmpty(view.SCREEN_TIP)) btn.ScreenTip = view.SCREEN_TIP;
            if (!string.IsNullOrEmpty(view.SUPER_TIP)) btn.SuperTip = RibbonText.SheetTip(view.SUPER_TIP);
            // Decision 2-A: canonical resolver — view.ICON now supports files AND Mso:/bare ids like
            // every other icon column, instead of the old raw-OfficeImageId-only behavior.
            IconRef.Apply(btn, view.ICON, iconService, logger: null,
                context: ConfigCell.Name("SYS_EXPORT_VIEWS", entityKey + "." + view.VIEW_KEY, "ICON"), isLarge: false);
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
            LicenseTier currentTier,
            IReadOnlyDictionary<string, SyncStateRecord> statesSnapshot = null)
        {
            var def = ctx.Definition;
            // Decision 15-A: use the caller-supplied snapshot (one query for the whole menu) instead
            // of querying per entity.
            var state = db != null ? GetEntityState(db, ctx.EntityKey, statesSnapshot) : new EntityState();

            // TEASER (TASK-006): an entity requiring a higher tier than the current user is shown with a
            // lock (🔒). Clicking it opens the render-time teaser (ExportEngine). The current tier is
            // threaded in from the injected ISecurityContext (A1: no static security kernel); Admin (the
            // highest tier) is never locked.
            bool locked = ctx.IsActive && def != null &&
                          (int)def.LICENSE_TIER > (int)currentTier;

            string icon;
            if (!ctx.IsActive) icon = "○";
            else if (locked) icon = "🔒";
            else if (state.HasIssues) icon = "⚠";
            else if (state.Status == "SYNCED") icon = "✅";
            else if (state.Status == null || state.Status == "NEVER_SYNCED") icon = "⏳";
            else if (state.Status == "TEASER") icon = "🔒";
            else icon = "●";

            var tip = new System.Text.StringBuilder();
            tip.AppendLine($"Strategy: {def?.STORAGE_STRATEGY}");
            tip.AppendLine($"License: {def?.LICENSE_TIER}");
            tip.AppendLine($"Type: {def?.ENTITY_TYPE?.ToString() ?? "not set"}");
            tip.AppendLine($"Domain: {def?.BUSINESS_DOMAIN?.ToString() ?? "not set"}");
            tip.AppendLine($"Columns: {(ctx.HasColumns ? ctx.Columns.Count : 0)}");
            tip.AppendLine($"Sources: {ctx.Sources?.Count ?? 0}");
            var pk = ctx.PrimaryKeyColumn;
            tip.AppendLine($"PK: {(pk != null ? $"{pk.ATTRIBUTE_KEY} ({pk.DATA_TYPE})" : "NONE ⚠")}");
            tip.AppendLine($"──────────────");
            tip.AppendLine($"Status: {state.Status ?? "Never synced"}");
            tip.AppendLine($"Rows: {state.Rows}");
            if (!string.IsNullOrEmpty(state.LastSync)) tip.AppendLine($"Last Sync: {state.LastSync}");
            if (pk == null) tip.AppendLine($"⚠ No PK!");
            if (!ctx.HasActiveSources) tip.AppendLine($"⚠ No sources!");
            if (!ctx.IsActive) tip.AppendLine($"❌ INACTIVE");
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
            var info = new SourceInfo { Icon = src.IS_ACTIVE ? "●" : "○" };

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
                info.Icon = st.SyncStatus == "SYNCED" ? "✅" : "●";
                info.Status = st.SyncStatus;
                info.Rows = st.RowCount;
                info.LastSync = st.SyncedAt?.ToString("yyyy-MM-dd HH:mm");
            }
            else if (db != null || preloadedStates != null)
            {
                // Preserve legacy behaviour: show NEVER only when the caller wanted
                // state info (by passing db or a snapshot). If both are null the
                // caller doesn't care, so we leave the default icon from above.
                info.Icon = "⏳";
                info.Status = "NEVER";
            }

            // Profile label (shared with the ETL info panel via DataSourceEntity.ResolveProfileLabel).
            string profLabel = src.ResolveProfileLabel(entityKey);

            var tip = new System.Text.StringBuilder();
            tip.AppendLine($"Profile: {profLabel}");
            tip.AppendLine($"Region: {(string.IsNullOrEmpty(src.SOURCE_REGION) ? "GLOBAL" : src.SOURCE_REGION)}");
            tip.AppendLine($"Version: {src.VERSION_TAG ?? "not set"}");
            tip.AppendLine($"License: {src.MIN_LICENSE_REQ}");
            tip.AppendLine($"Status: {info.Status ?? "Unknown"}");
            tip.AppendLine($"Rows: {info.Rows}");
            if (!string.IsNullOrEmpty(info.LastSync)) tip.AppendLine($"Last: {info.LastSync}");
            if (!src.IS_ACTIVE) tip.AppendLine($"⚠ INACTIVE");
            info.Tip = tip.ToString().TrimEnd();
            return info;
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
        /// Applies an icon to a button via the canonical resolver (Decision 2-A): "Mso:" prefix →
        /// Office id; contains "." → file via IconService, falling back to a bare Office id on a
        /// miss. One precedence everywhere — see IconRef in Infrastructure/Icon.
        /// </summary>
        private static void ApplyButtonIcon(RibbonButton btn, string icon, IIconService iconService, string entityKey,
            bool isLarge = false)
            => IconRef.Apply(btn, icon, iconService, logger: null,
                context: ConfigCell.Name(SystemConstants.Tables.Definitions, entityKey, "RIBBON_CONFIG.Icon"), isLarge: isLarge);

        /// <summary>
        /// Applies the entity's RIBBON_CONFIG icon to a sub-menu (used when an entity has
        /// ExportViews or ShowSources). Sub-menus are always small. Decision 2-A: same canonical
        /// resolver — an "Mso:" icon now works even when iconService is unavailable (the old local
        /// copy bailed out on a null service before checking the prefix).
        /// </summary>
        private static void ApplySubMenuIcon(RibbonMenu subMenu, EntityItem item, IIconService iconService)
            => IconRef.Apply(subMenu, item?.Context?.Definition?.RIBBON_CONFIG?.Icon, iconService,
                             logger: null,
                             context: ConfigCell.Name(SystemConstants.Tables.Definitions, item?.Context?.EntityKey, "RIBBON_CONFIG.Icon"),
                             isLarge: false);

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
    }
}
