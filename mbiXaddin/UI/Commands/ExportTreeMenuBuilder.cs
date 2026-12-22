/* ========================================================================================================
 * FILE: ExportTreeMenuBuilder.cs
 * NAMESPACE: mbiXaddin.UI.Commands
 * --------------------------------------------------------------------------------------------------------
 * Renders an EXPORT TREE as a ribbon menu: the distinct values of the entity's EXPORT_GROUP columns
 * become nested items, and every item exports the rows beneath it.
 *
 * FLOW (mirrors LibraryMenuBuilder, which enumerates rows; this one aggregates them):
 *   1. Resolve EXPORT_GROUP columns by SEMANTIC_ROLE, ordered by ORDINAL_POS — depth follows the data.
 *   2. SELECT only those columns (plus MENU_ORDER) and read the rows.
 *   3. Hand them to the PURE ExportTreeBuilder (unit-tested) for the node tree.
 *   4. Render here — the only untested part, kept as thin as possible.
 *
 * WHAT IT REPLACES. A category menu used to be one SYS_EXPORT_VIEWS row plus one SYS_RIBBON_CONTROLS
 * row per distinct value: 30 hand-authored rows for the 14-category Sika table, whose WHERE was always
 * category='X' and whose LABEL was always that same X. Adding a library here costs ONE ribbon row
 * (ACTION_CLASS = "ExportTree", ACTION_TAG = ENTITY_KEY) and tagging the grouping columns. New values
 * appear by themselves, so the menu cannot fall behind the data.
 *
 * A ribbon menu cannot itself be clicked, so every level opens with an explicit "Export all (N)" item —
 * that is also what makes the root exportable without a separate button.
 * ======================================================================================================== */

using mbiXaddin.Core.Entities;
using mbiXaddin.Core.Logging;
using mbiXaddin.Core.Models;
using mbiXaddin.Core.UI;               // ExportTreeBuilder, ExportTreeNode, RibbonText
using mbiXaddin.Infrastructure.Database;
using mbiXaddin.Infrastructure.Icon;
using mbiXaddin.Infrastructure.Services;
using Microsoft.Office.Tools.Ribbon;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace mbiXaddin.UI.Commands
{
    public static class ExportTreeMenuBuilder
    {
        private const string SourceName = "ExportTreeMenuBuilder";

        /// <summary>Office built-in folder icon for every group — group nodes are values, so there is no icon to author.</summary>
        private const string GroupIconMso = "Mso:Folder";

        /// <summary>
        /// Fills <paramref name="menu"/> with the entity's export tree.
        /// <paramref name="exportFiltered"/> receives (entityKey, filterPath) — never a SQL string.
        /// Any failure shows a neutral disabled notice; the reason goes to the log.
        /// </summary>
        public static void Fill(
            RibbonMenu menu,
            IMetadataRegistry registry,
            LocalDbManager db,
            string entityKey,
            Action<string, IReadOnlyList<ExportFilterStep>> exportFiltered,
            IIconService iconService = null,
            ILoggerService logger = null,
            string rootLabel = null,
            MenuLayout layout = MenuLayout.Nested,
            IReadOnlyCollection<string> facetState = null,
            Action<string> onToggleFacet = null,
            string itemIcon = null, string itemIconCell = null,
            string allIcon = null, string allIconCell = null)
        {
            if (menu == null || registry == null || exportFiltered == null) return;
            var images = new ItemImages(iconService, itemIcon, itemIconCell, allIcon, allIconCell);

            menu.Items.Clear();
            var factory = Globals.Factory.GetRibbonFactory();

            try
            {
                if (db == null) { AddDisabled(menu, factory, "Data not ready — run a sync first."); return; }

                if (string.IsNullOrEmpty(entityKey))
                {
                    Unavailable(menu, factory, logger,
                        $"No _SYS_RIBBON_CONTROLS binding for control '{menu.Name}'. " +
                        $"Add a row (CONTROL_KEY='{menu.Name}', ACTION_CLASS='ExportTree', ACTION_TAG=ENTITY_KEY).");
                    return;
                }

                var ctx = registry.Get(entityKey);
                if (ctx == null)
                {
                    Unavailable(menu, factory, logger, $"Export-tree entity '{entityKey}' is not registered.");
                    return;
                }

                var groupCols = ctx.GetColumnsByRole(SemanticRole.EXPORT_GROUP)
                                   .OrderBy(c => c.ORDINAL_POS)
                                   .Select(c => c.ATTRIBUTE_KEY)
                                   .ToList();

                if (groupCols.Count == 0)
                {
                    // Named separately from the generic notice: a row that ALSO carries a MENU_LAYOUT
                    // is an author who expected a shape and got an empty menu, and the missing tag is
                    // the reason — not the layout.
                    if (layout != MenuLayout.Nested)
                        logger?.LogWarning(
                            $"'{entityKey}' is set to {layout}, but the layout never applies: the entity " +
                            $"has no EXPORT_GROUP column, so there is no tree to draw at all.", SourceName);

                    Unavailable(menu, factory, logger,
                        $"'{entityKey}' has no column tagged EXPORT_GROUP — there is nothing to group the " +
                        $"menu by. Tag one in SYS_SCHEMA_RULES (SEMANTIC_ROLE = EXPORT_GROUP); tag several " +
                        $"to nest, one level per column, ordered by ORDINAL_POS.");
                    return;
                }

                string orderCol = ctx.GetColumnByRole(SemanticRole.MENU_ORDER)?.ATTRIBUTE_KEY;

                // Attributes, not levels — they never shape the tree, only decide which rows reach it.
                var facetCols = ctx.GetColumnsByRole(SemanticRole.MENU_FACET)
                                   .OrderBy(c => c.ORDINAL_POS)
                                   .Select(c => c.ATTRIBUTE_KEY)
                                   .ToList();

                var rows = ReadRows(db, ctx.EntityKey, groupCols, orderCol, facetCols);
                if (rows.Count == 0) { AddDisabled(menu, factory, "No data — run a sync first."); return; }

                // Before the tree, not after: a hidden row must not reach it, or a node survives with a
                // count that no longer matches what its export would produce — a number that lies.
                var facets = MenuFacets.Build(rows, facetCols, facetState);
                FacetBlockRenderer.Draw(menu, factory, facets, onToggleFacet, logger, ctx.EntityKey, SourceName);

                if (facets.Rows.Count == 0)
                {
                    AddDisabled(menu, factory, $"Every row is filtered out ({facets.TotalRows} hidden).");
                    return;
                }

                var tree = ExportTreeBuilder.Build(facets.Rows, new ExportTreeOptions
                {
                    GroupCols = groupCols,
                    OrderCol = orderCol
                });

                if (tree.Truncated)
                {
                    // Never silent. A capped menu that says nothing reads as "this is everything".
                    logger?.LogWarning(
                        $"Export tree '{entityKey}' hit the {ExportTreeOptions.DefaultMaxNodesPerLevel}-item " +
                        $"per-level cap: {tree.HiddenNodes} value(s) are not shown. Group by a coarser " +
                        $"column, or add a further EXPORT_GROUP level to split them.", SourceName);
                }

                // The root scope is named from what the author already wrote: the ribbon row's LABEL,
                // then the entity's display name, then the key. "Export Sika" beats "Export all".
                string scope = FirstNonBlank(rootLabel, ctx.DisplayName, entityKey);
                AddExportItem(menu, factory, ExportTreeText.ExportItem(scope, tree.TotalRows),
                              tree.TotalRows, entityKey, new List<ExportFilterStep>(), exportFiltered,
                              images, isAll: true, isLarge: MenuLayoutParser.UsesLargeIcons(layout));

                if (tree.Nodes.Count > 0) menu.Items.Add(factory.CreateRibbonSeparator());

                // Tiles needs the menu itself to be Large. Already Large is the normal case for a
                // designer menu — ThisAddIn sets the size from this same column at phase 0, the only
                // moment the property is still writable — and re-assigning it there would ask a frozen
                // component to accept a write it may or may not short-circuit. Not asking is the only
                // answer that cannot be wrong. Otherwise it degrades to Grouped and says why.
                if (MenuLayoutParser.UsesLargeIcons(layout)
                    && menu.ItemSize != Microsoft.Office.Core.RibbonControlSize.RibbonControlSizeLarge)
                {
                    try { menu.ItemSize = Microsoft.Office.Core.RibbonControlSize.RibbonControlSizeLarge; }
                    catch (Exception sizeEx)
                    {
                        logger?.LogWarning(
                            $"'{entityKey}' asked for {layout} but this menu was declared in the Designer, " +
                            $"where ItemSize is fixed at load ({sizeEx.Message}). Rendering as " +
                            $"{MenuLayoutParser.WithoutLargeIcons(layout)} — the structure you asked for, " +
                            "at regular size. Large on a top-level menu is applied at startup instead, " +
                            "so restart Excel once after setting the cell.",
                            SourceName);

                        // Give up the SIZE, never the structure.
                        layout = MenuLayoutParser.WithoutLargeIcons(layout);
                    }
                }

                // A layout can only SHOW itself if the tree has something to reshape. With one
                // EXPORT_GROUP column every node is a leaf — there are no groups to fold or to title —
                // so Nested, Grouped and Flat all emit exactly the same list. The author fills the cell,
                // reloads, sees no difference, and concludes the feature is broken. It is not; the data
                // has one level. Say so, with the fix.
                bool hasGroups = tree.Nodes.Any(n => n.Children != null && n.Children.Count > 0);

                if (MenuLayoutParser.IsFlattened(layout) && !hasGroups)
                    logger?.LogWarning(
                        $"'{entityKey}' is set to {layout}, but its tree is ONE level deep — every value " +
                        $"is directly clickable, so there are no groups to flatten and this renders " +
                        $"identically to {MenuLayout.Nested}. Tag a second column EXPORT_GROUP in " +
                        $"SYS_SCHEMA_RULES to get a level the layout can act on.", SourceName);

                logger?.LogDebug(
                    $"Export tree '{entityKey}': layout={layout}, top-level nodes={tree.Nodes.Count}, " +
                    $"groups={(hasGroups ? "yes" : "none")}, rows={tree.TotalRows}.", SourceName);

                if (MenuLayoutParser.IsFlattened(layout))
                    RenderFlat(menu, factory, tree.Nodes, entityKey, exportFiltered,
                               parentPath: null, showHeaders: MenuLayoutParser.ShowsGroupHeaders(layout),
                               images: images, isLarge: MenuLayoutParser.UsesLargeIcons(layout));
                else
                    Render(menu, factory, tree.Nodes, entityKey, exportFiltered, iconService,
                           isLarge: MenuLayoutParser.UsesLargeIcons(layout), images: images);

                if (tree.Truncated) AddDisabled(menu, factory, $"+{tree.HiddenNodes} more not shown");
            }
            catch (Exception ex)
            {
                Unavailable(menu, factory, logger, $"Error building export tree '{entityKey}': {ex}");
            }
        }

        // ════════════════════════════════════════════════════════════
        // DATA
        // ════════════════════════════════════════════════════════════

        /// <summary>
        /// The grouping columns this tree needs (plus MENU_ORDER when tagged). The SELECT itself is
        /// MenuRowReader's job — the two menu builders share it. No view filter here: an export tree
        /// always spans the whole entity, and each node exports the rows beneath it.
        /// </summary>
        private static List<IReadOnlyDictionary<string, string>> ReadRows(
            LocalDbManager db, string entityKey, IReadOnlyList<string> groupCols, string orderCol,
            IReadOnlyList<string> facetCols = null)
        {
            var cols = groupCols
                .Concat(string.IsNullOrEmpty(orderCol) ? Enumerable.Empty<string>() : new[] { orderCol })
                // Facet columns must be SELECTed or the facet pass sees null on every row and draws
                // nothing — a tagged column that silently does not work.
                .Concat(facetCols ?? Enumerable.Empty<string>());

            return MenuRowReader.Read(db, entityKey, cols);
        }

        // ════════════════════════════════════════════════════════════
        // RENDER
        // ════════════════════════════════════════════════════════════

        /// <param name="isLarge">
        /// Carried into every sub-menu, not applied only at this level: a sub-menu has its own ItemSize,
        /// so a NestedLarge tree would otherwise draw tiles at the top and regular rows one click in.
        /// Every menu here is created at runtime, so none of them is frozen and the write always holds.
        /// </param>
        private static void Render(
            RibbonMenu menu, RibbonFactory factory, IReadOnlyList<ExportTreeNode> nodes,
            string entityKey, Action<string, IReadOnlyList<ExportFilterStep>> exportFiltered,
            IIconService icons, bool isLarge, ItemImages images)
        {
            foreach (var node in nodes)
            {
                if (node.Children == null || node.Children.Count == 0)
                {
                    // A last-level value: clickable, so it carries the count.
                    AddExportItem(menu, factory, ExportTreeText.ValueItem(node.Label, node.RowCount),
                                  node.RowCount, entityKey, node.Path, exportFiltered,
                                  images, isAll: false, isLarge: isLarge);
                    continue;
                }

                // A value that nests further. Office cannot make a menu itself clickable, so its own
                // export lives as the first item inside it.
                // A folder is navigation, not an action — so it carries NO count. The number lives on
                // the items you can actually click, and putting it here too printed it twice, adjacent.
                var sub = factory.CreateRibbonMenu();
                sub.Label = node.Label;
                if (isLarge) sub.ItemSize = Microsoft.Office.Core.RibbonControlSize.RibbonControlSizeLarge;
                IconRef.Apply(sub, GroupIconMso, icons, logger: null, context: SourceName, isLarge: isLarge);

                AddExportItem(sub, factory, ExportTreeText.ExportItem(node.Label, node.RowCount),
                              node.RowCount, entityKey, node.Path, exportFiltered,
                              images, isAll: true, isLarge: isLarge);
                sub.Items.Add(factory.CreateRibbonSeparator());

                Render(sub, factory, node.Children, entityKey, exportFiltered, icons, isLarge, images);

                if (node.ChildrenTruncated)
                    AddDisabled(sub, factory, $"+{node.ChildrenHidden} more not shown");

                menu.Items.Add(sub);
            }
        }

        /// <summary>
        /// The flattened render — Grouped, Tiles and Flat. Everything lands in ONE menu, so depth is
        /// read rather than clicked.
        ///
        /// An export tree flattens differently from a library, and the difference is not cosmetic: a
        /// library's groups are pure navigation, but here EVERY node is clickable — a group's own
        /// "Export all (N)" is a real action over the rows beneath it. Nesting hides that item inside
        /// the sub-menu; flattening has to keep it, so a group contributes a header AND its own export
        /// row. Dropping it would silently remove an action the nested shape offers.
        /// </summary>
        private static void RenderFlat(
            RibbonMenu menu, RibbonFactory factory, IReadOnlyList<ExportTreeNode> nodes,
            string entityKey, Action<string, IReadOnlyList<ExportFilterStep>> exportFiltered,
            string parentPath, bool showHeaders, ItemImages images, bool isLarge)
        {
            foreach (var node in nodes)
            {
                if (node.Children == null || node.Children.Count == 0)
                {
                    AddExportItem(menu, factory, ExportTreeText.ValueItem(node.Label, node.RowCount),
                                  node.RowCount, entityKey, node.Path, exportFiltered,
                                  images, isAll: false, isLarge: isLarge);
                    continue;
                }

                string path = string.IsNullOrEmpty(parentPath)
                    ? node.Label
                    : parentPath + " ▸ " + (node.Label ?? "");

                if (showHeaders)
                {
                    var header = factory.CreateRibbonSeparator();
                    header.Title = string.IsNullOrEmpty(path) ? "(group)" : path;
                    menu.Items.Add(header);
                }

                // The group's own export, kept — see the note above.
                AddExportItem(menu, factory, ExportTreeText.ExportItem(node.Label, node.RowCount),
                              node.RowCount, entityKey, node.Path, exportFiltered,
                              images, isAll: true, isLarge: isLarge);

                RenderFlat(menu, factory, node.Children, entityKey, exportFiltered, path, showHeaders,
                           images, isLarge);

                // The cap notice follows the rows it applies to, rather than sitting inside a sub-menu
                // the user would have to open to find it.
                if (node.ChildrenTruncated)
                    AddDisabled(menu, factory, $"+{node.ChildrenHidden} more not shown");
            }
        }

        private static void AddExportItem(
            RibbonMenu menu, RibbonFactory factory, string label, int count,
            string entityKey, IReadOnlyList<ExportFilterStep> path,
            Action<string, IReadOnlyList<ExportFilterStep>> exportFiltered,
            ItemImages images, bool isAll, bool isLarge)
        {
            var btn = factory.CreateRibbonButton();
            btn.Label = label;   // already composed by ExportTreeText - one place decides the wording
            btn.ScreenTip = RibbonText.Clamp("Exports " + ExportTreeText.RowCount(count) + " to a new sheet");

            // The row's CONTROL_CONFIG chooses the image (#1480): AllIcon on an item that exports a whole
            // group or the whole table, ItemIcon on a value. An empty key leaves the item without one.
            string image = isAll ? images?.All : images?.Item;
            if (!string.IsNullOrWhiteSpace(image))
                IconRef.Apply(btn, image, images.Icons, logger: null,
                              context: isAll ? images.AllCell : images.ItemCell, isLarge: isLarge);

            // The path is carried as an OBJECT on the Tag, never encoded into a string. That is the
            // whole point of the design: a scraped value must not make a round trip through text that
            // something later has to parse or escape.
            btn.Tag = path;
            btn.Click += (s, e) =>
            {
                var p = ((RibbonButton)s).Tag as IReadOnlyList<ExportFilterStep>;
                exportFiltered(entityKey, p ?? new List<ExportFilterStep>());
            };
            menu.Items.Add(btn);
        }

        // ════════════════════════════════════════════════════════════
        // HELPERS
        // ════════════════════════════════════════════════════════════

        /// <summary>The two images a row's CONTROL_CONFIG gives its items (#1480), and the cells they came
        /// from, for the log when one does not resolve.</summary>
        private sealed class ItemImages
        {
            public ItemImages(IIconService icons, string item, string itemCell, string all, string allCell)
            {
                Icons = icons; Item = item; ItemCell = itemCell; All = all; AllCell = allCell;
            }

            public IIconService Icons { get; }
            public string Item { get; }
            public string ItemCell { get; }
            public string All { get; }
            public string AllCell { get; }
        }

        private static string FirstNonBlank(params string[] candidates)
            => candidates?.FirstOrDefault(c => !string.IsNullOrWhiteSpace(c))?.Trim();

        private static void AddDisabled(RibbonMenu menu, RibbonFactory factory, string text)
        {
            var btn = factory.CreateRibbonButton();
            btn.Label = text;
            btn.Enabled = false;
            menu.Items.Add(btn);
        }

        /// <summary>
        /// Neutral notice for the user, real reason to the log. The log matters: Debug.WriteLine is
        /// compiled out of Release, so it was the one channel that vanished exactly where a
        /// misconfiguration is hardest to diagnose.
        /// </summary>
        private static void Unavailable(RibbonMenu menu, RibbonFactory factory, ILoggerService logger, string devDetail)
        {
            logger?.LogWarning(devDetail, SourceName);
            System.Diagnostics.Debug.WriteLine($"[{SourceName}] {devDetail}");
            AddDisabled(menu, factory, "No data available.");
        }
    }
}
