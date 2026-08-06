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
using System.Data;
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
            string rootLabel = null)
        {
            if (menu == null || registry == null || exportFiltered == null) return;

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
                    Unavailable(menu, factory, logger,
                        $"'{entityKey}' has no column tagged EXPORT_GROUP — there is nothing to group the " +
                        $"menu by. Tag one in SYS_SCHEMA_RULES (SEMANTIC_ROLE = EXPORT_GROUP); tag several " +
                        $"to nest, one level per column, ordered by ORDINAL_POS.");
                    return;
                }

                string orderCol = ctx.GetColumnByRole(SemanticRole.MENU_ORDER)?.ATTRIBUTE_KEY;

                var rows = ReadRows(db, ctx.EntityKey, groupCols, orderCol);
                if (rows.Count == 0) { AddDisabled(menu, factory, "No data — run a sync first."); return; }

                var tree = ExportTreeBuilder.Build(rows, new ExportTreeOptions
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
                              tree.TotalRows, entityKey, new List<ExportFilterStep>(), exportFiltered);

                if (tree.Nodes.Count > 0) menu.Items.Add(factory.CreateRibbonSeparator());

                Render(menu, factory, tree.Nodes, entityKey, exportFiltered, iconService);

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

        private static List<IReadOnlyDictionary<string, string>> ReadRows(
            LocalDbManager db, string entityKey, IReadOnlyList<string> groupCols, string orderCol)
        {
            var cols = groupCols
                .Concat(string.IsNullOrEmpty(orderCol) ? Enumerable.Empty<string>() : new[] { orderCol })
                .Where(c => !string.IsNullOrEmpty(c))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            string select = string.Join(", ", cols.Select(c => $"[{SqlBuilderService.Sanitize(c)}]"));
            string sql = $"SELECT {select} FROM [{SqlBuilderService.Sanitize(entityKey)}];";

            var dt = db.ExecuteDataTable(sql);
            var result = new List<IReadOnlyDictionary<string, string>>(dt?.Rows.Count ?? 0);
            if (dt == null) return result;

            foreach (DataRow row in dt.Rows)
            {
                var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (DataColumn c in dt.Columns)
                {
                    var v = row[c];
                    d[c.ColumnName] = (v == null || v == DBNull.Value) ? null : v.ToString();
                }
                result.Add(d);
            }
            return result;
        }

        // ════════════════════════════════════════════════════════════
        // RENDER
        // ════════════════════════════════════════════════════════════

        private static void Render(
            RibbonMenu menu, RibbonFactory factory, IReadOnlyList<ExportTreeNode> nodes,
            string entityKey, Action<string, IReadOnlyList<ExportFilterStep>> exportFiltered, IIconService icons)
        {
            foreach (var node in nodes)
            {
                if (node.Children == null || node.Children.Count == 0)
                {
                    // A last-level value: clickable, so it carries the count.
                    AddExportItem(menu, factory, ExportTreeText.ValueItem(node.Label, node.RowCount),
                                  node.RowCount, entityKey, node.Path, exportFiltered);
                    continue;
                }

                // A value that nests further. Office cannot make a menu itself clickable, so its own
                // export lives as the first item inside it.
                // A folder is navigation, not an action — so it carries NO count. The number lives on
                // the items you can actually click, and putting it here too printed it twice, adjacent.
                var sub = factory.CreateRibbonMenu();
                sub.Label = node.Label;
                IconRef.Apply(sub, GroupIconMso, icons, logger: null, context: SourceName, isLarge: false);

                AddExportItem(sub, factory, ExportTreeText.ExportItem(node.Label, node.RowCount),
                              node.RowCount, entityKey, node.Path, exportFiltered);
                sub.Items.Add(factory.CreateRibbonSeparator());

                Render(sub, factory, node.Children, entityKey, exportFiltered, icons);

                if (node.ChildrenTruncated)
                    AddDisabled(sub, factory, $"+{node.ChildrenHidden} more not shown");

                menu.Items.Add(sub);
            }
        }

        private static void AddExportItem(
            RibbonMenu menu, RibbonFactory factory, string label, int count,
            string entityKey, IReadOnlyList<ExportFilterStep> path,
            Action<string, IReadOnlyList<ExportFilterStep>> exportFiltered)
        {
            var btn = factory.CreateRibbonButton();
            btn.Label = label;   // already composed by ExportTreeText - one place decides the wording
            btn.ScreenTip = RibbonText.Clamp("Exports " + ExportTreeText.RowCount(count) + " to a new sheet");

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
