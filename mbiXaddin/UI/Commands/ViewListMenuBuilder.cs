/* ========================================================================================================
 * FILE: ViewListMenuBuilder.cs
 * NAMESPACE: mbiXaddin.UI.Commands
 * --------------------------------------------------------------------------------------------------------
 * Renders an entity's SYS_EXPORT_VIEWS rows as a ribbon menu (ACTION_CLASS = "ViewList").
 *
 * THE TWIN OF ExportTreeMenuBuilder, WITH A DIFFERENT SOURCE. An export tree DERIVES its items from the
 * data — one per distinct value of an EXPORT_GROUP column. This reads a DECISION: one item per view row,
 * each already carrying the label, tooltips, icon and WHERE_FILTER its author chose. Neither can be
 * expressed as the other; a tree cannot know a view's chosen columns, and a view list cannot invent a
 * category nobody wrote down.
 *
 * NO NEW ROUTER ACTION. A leaf fires Execute("Export", "ENTITY_KEY|VIEW_KEY"), which ActionRouter has
 * always understood — the same call the hand-authored per-view buttons make today. So this changes where
 * the items COME FROM and nothing about what clicking one does, which is what makes it safe to run beside
 * the rows it replaces.
 *
 * MENU_LAYOUT applies as it does everywhere: GROUP_NAME is the single grouping level, Nested makes it
 * folders, Grouped makes it titled separators, Flat drops it. With GROUP_NAME empty — its state on every
 * live view today — the tree is one level and every layout draws the same list, which the log says
 * outright rather than leaving the author to conclude the cell is broken.
 * ======================================================================================================== */

using mbiXaddin.Core.Entities;
using mbiXaddin.Core.Logging;
using mbiXaddin.Core.Models;
using mbiXaddin.Core.UI;
using mbiXaddin.Infrastructure.Icon;
using mbiXaddin.Infrastructure.Services;   // IMetadataRegistry
using Microsoft.Office.Tools.Ribbon;
using System;
using System.Collections.Generic;
using System.Linq;

namespace mbiXaddin.UI.Commands
{
    public static class ViewListMenuBuilder
    {
        private const string SourceName = "ViewListMenuBuilder";

        /// <summary>Office built-in folder icon for a GROUP_NAME sub-menu, matching the other builders.</summary>
        private const string GroupIconMso = "Mso:Folder";

        /// <summary>
        /// Fills <paramref name="menu"/> with one item per active export view of the entity.
        /// </summary>
        /// <param name="exportView">Receives ("ENTITY_KEY|VIEW_KEY") — ActionRouter's existing Export tag.</param>
        public static void Fill(
            RibbonMenu menu,
            IMetadataRegistry registry,
            string entityKey,
            Action<string> exportView,
            IIconService iconService = null,
            ILoggerService logger = null,
            MenuLayout layout = MenuLayout.Nested)
        {
            if (menu == null || registry == null || exportView == null) return;

            menu.Items.Clear();
            var factory = Globals.Factory.GetRibbonFactory();

            try
            {
                if (string.IsNullOrEmpty(entityKey))
                {
                    Unavailable(menu, factory, logger,
                        $"No _SYS_RIBBON_CONTROLS binding for control '{menu.Name}'. " +
                        $"Add a row (CONTROL_KEY='{menu.Name}', ACTION_CLASS='ViewList', ACTION_TAG=ENTITY_KEY).");
                    return;
                }

                var ctx = registry.Get(entityKey);
                if (ctx == null)
                {
                    Unavailable(menu, factory, logger, $"View-list entity '{entityKey}' is not registered.");
                    return;
                }

                // IS_ACTIVE is honoured here and nowhere else in this file: a retired view must vanish
                // from the menu, not appear disabled — it is not a thing the user can enable.
                var views = (ctx.ExportViews ?? new List<ExportViewEntity>())
                    .Where(v => v != null && v.IS_ACTIVE)
                    .Select(Map)
                    .ToList();

                if (views.Count == 0)
                {
                    Unavailable(menu, factory, logger,
                        $"'{entityKey}' has no active rows in SYS_EXPORT_VIEWS — there is nothing to list. " +
                        "Add a view (ENTITY_KEY, VIEW_KEY, LABEL, optional WHERE_FILTER), or bind this " +
                        "control to an ExportTree instead if the items should come from the data.");
                    return;
                }

                var tree = ViewMenuTreeBuilder.Build(views, applyGrouping: !IsUngroupedLayout(layout));

                if (tree.IsPartiallyGrouped)
                    logger?.LogWarning(
                        $"'{entityKey}': some views have GROUP_NAME and some do not. The ungrouped ones are " +
                        "listed last, together — every other placement would imply a group they were never " +
                        "put in. Fill GROUP_NAME on all of them, or on none.", SourceName);

                // Same honesty the other two builders owe: a flattened layout over a tree with no groups
                // emits exactly what Nested emits, and the author has no way to tell that apart from a
                // feature that does not work.
                if (MenuLayoutParser.IsFlattened(layout) && !tree.HasGroups && layout != MenuLayout.Flat
                    && layout != MenuLayout.FlatLarge)
                    logger?.LogWarning(
                        $"'{entityKey}' is set to {layout}, but no view carries a GROUP_NAME — there are no " +
                        $"groups to fold, so this renders identically to {MenuLayout.Nested}. Fill GROUP_NAME " +
                        "in SYS_EXPORT_VIEWS to give the layout a level to act on.", SourceName);

                layout = ApplyTileSize(menu, entityKey, layout, logger);

                Render(menu, factory, tree, entityKey, exportView, iconService, layout);

                if (MenuLayoutParser.ShowsFooter(layout) && tree.TotalViews > 5)
                    AddDisabled(menu, factory, $"{tree.TotalViews} views");

                logger?.LogDebug(
                    $"View list '{entityKey}': layout={layout}, {tree.TotalViews} view(s) in " +
                    $"{tree.Groups.Count} group(s) → drew {menu.Items.Count} items: " +
                    $"{menu.Items.OfType<RibbonMenu>().Count()} sub-menus, " +
                    $"{menu.Items.OfType<RibbonSeparator>().Count()} separators, " +
                    $"{menu.Items.OfType<RibbonButton>().Count()} buttons.", SourceName);
            }
            catch (Exception ex)
            {
                Unavailable(menu, factory, logger, $"Error building view list '{entityKey}': {ex}");
            }
        }

        /// <summary>Flat is the one layout that means "ignore GROUP_NAME entirely".</summary>
        private static bool IsUngroupedLayout(MenuLayout layout)
            => layout == MenuLayout.Flat || layout == MenuLayout.FlatLarge;

        internal static ViewMenuItem Map(ExportViewEntity v) => new ViewMenuItem
        {
            ViewKey = v.VIEW_KEY,
            Label = v.LABEL,
            ScreenTip = v.SCREEN_TIP,
            SuperTip = v.SUPER_TIP,
            Icon = v.ICON,
            GroupName = v.GROUP_NAME,
            SortOrder = v.SORT_ORDER,
        };

        // ════════════════════════════════════════════════════════════
        // RENDER
        // ════════════════════════════════════════════════════════════

        private static void Render(
            RibbonMenu menu, RibbonFactory factory, ViewMenuTree tree,
            string entityKey, Action<string> exportView, IIconService icons, MenuLayout layout)
        {
            bool flatten = MenuLayoutParser.IsFlattened(layout);
            bool headers = MenuLayoutParser.ShowsGroupHeaders(layout);
            bool large = MenuLayoutParser.UsesLargeIcons(layout);

            foreach (var group in tree.Groups)
            {
                // An ungrouped run never gets a folder or a header — there is no name to put on either,
                // and "(group)" would be a label the author never wrote.
                if (!group.IsUngrouped && !flatten)
                {
                    var sub = factory.CreateRibbonMenu();
                    sub.Label = group.Name;
                    if (large) sub.ItemSize = Microsoft.Office.Core.RibbonControlSize.RibbonControlSizeLarge;
                    IconRef.Apply(sub, GroupIconMso, icons, logger: null, context: SourceName, isLarge: large);

                    foreach (var v in group.Items)
                        sub.Items.Add(Leaf(factory, v, entityKey, exportView, icons, large));

                    menu.Items.Add(sub);
                    continue;
                }

                if (!group.IsUngrouped && headers)
                {
                    var header = factory.CreateRibbonSeparator();
                    header.Title = group.Name;
                    menu.Items.Add(header);
                }

                foreach (var v in group.Items)
                    menu.Items.Add(Leaf(factory, v, entityKey, exportView, icons, large));
            }
        }

        private static RibbonButton Leaf(
            RibbonFactory factory, ViewMenuItem v, string entityKey,
            Action<string> exportView, IIconService icons, bool isLarge)
        {
            var btn = factory.CreateRibbonButton();
            ApplyView(btn, v, entityKey, icons, isLarge);

            // The tag ActionRouter has always parsed for a filtered export. Captured by value, because a
            // foreach variable closed over directly is the oldest bug in ribbon building.
            string tag = entityKey + "|" + v.ViewKey;
            btn.Click += (s, e) => exportView(tag);

            return btn;
        }

        /// <summary>Puts a view's label, tips and icon on a button: one rule for a view list's items and
        /// a split button's menu (#863).</summary>
        internal static void ApplyView(RibbonButton btn, ViewMenuItem v, string entityKey,
            IIconService icons, bool isLarge)
        {
            btn.Label = v.DisplayLabel;

            if (!string.IsNullOrEmpty(v.ScreenTip)) btn.ScreenTip = v.ScreenTip;
            if (!string.IsNullOrEmpty(v.SuperTip)) btn.SuperTip = RibbonText.SheetTip(v.SuperTip);
            if (!string.IsNullOrEmpty(v.Icon))
                IconRef.Apply(btn, v.Icon, icons, logger: null,
                    context: ConfigCell.Name("SYS_EXPORT_VIEWS", entityKey + "." + v.ViewKey, "ICON"), isLarge: isLarge);
        }

        /// <summary>
        /// Asks for tiles and reports a refusal, returning the layout that will actually be drawn.
        /// Identical in contract to the other two builders — a designer-declared menu is frozen and gives
        /// up its SIZE, never its structure.
        /// </summary>
        private static MenuLayout ApplyTileSize(
            RibbonMenu menu, string entityKey, MenuLayout layout, ILoggerService logger)
        {
            if (!MenuLayoutParser.UsesLargeIcons(layout)) return layout;

            if (menu.ItemSize == Microsoft.Office.Core.RibbonControlSize.RibbonControlSizeLarge)
                return layout;   // already set at startup — asking again risks a refusal for nothing

            try
            {
                menu.ItemSize = Microsoft.Office.Core.RibbonControlSize.RibbonControlSizeLarge;
                return layout;
            }
            catch (Exception ex)
            {
                var fallback = MenuLayoutParser.WithoutLargeIcons(layout);

                logger?.LogWarning(
                    $"'{entityKey}' asked for {layout}, but this menu's ItemSize is fixed at load " +
                    $"({ex.Message}). Rendering as {fallback} — the structure you asked for, at regular " +
                    "size. Large on a top-level menu is applied at startup, so restart Excel once after " +
                    "setting the cell.", SourceName);

                return fallback;
            }
        }

        // ════════════════════════════════════════════════════════════
        // NOTICES
        // ════════════════════════════════════════════════════════════

        private static void AddDisabled(RibbonMenu menu, RibbonFactory factory, string text)
        {
            var item = factory.CreateRibbonButton();
            item.Label = text;
            item.Enabled = false;
            menu.Items.Add(item);
        }

        /// <summary>A misconfiguration: shown in the menu AND logged, because only one of the two is read.</summary>
        private static void Unavailable(
            RibbonMenu menu, RibbonFactory factory, ILoggerService logger, string reason)
        {
            logger?.LogWarning(reason, SourceName);
            AddDisabled(menu, factory, "Not configured — see the log");
        }
    }
}
