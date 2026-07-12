/* ========================================================================================================
 * FILE: LibraryMenuBuilder.cs
 * NAMESPACE: mbiXaddin.UI.Commands
 * --------------------------------------------------------------------------------------------------------
 * Renders a LIBRARY entity's rows as an N-level ribbon menu of files (e.g. Eurocode PDFs).
 *
 * FLOW:
 *   1. Resolve the role→column map from the entity's SYS_SCHEMA_RULES (by SEMANTIC_ROLE, rename-safe).
 *      Grouping depth = the number of MENU_GROUP columns, ordered by ORDINAL_POS.
 *   2. Build a SELECT of only the role-tagged columns and read the rows from SQLite.
 *   3. Hand the rows to the PURE LibraryMenuTreeBuilder (unit-tested) to get a MenuNode tree.
 *   4. Render the tree to RibbonMenu / RibbonButton (this thin adapter — the only untested part).
 *
 * Leaf click routes via Action(actionName, "ENTITY_KEY|ROW_KEY") so the ActionRouter can resolve the
 * file URL from the SAME entity (Phase 4) — same "entityKey|key" convention ExportService already uses.
 *
 * Adding a new library later = tag the table's columns with MENU_* roles, drop a RibbonMenu control, and
 * add a _SYS_RIBBON_CONTROLS row binding the control to the entity (ACTION_TAG = ENTITY_KEY[|VIEW_KEY],
 * ACTION_CLASS = "MENU_ACTION" or a fixed action). No code changes here.
 *
 * viewKey applies a SYS_EXPORT_VIEWS WHERE_FILTER (multiple filtered lists from one table). actionMode
 * decides the action source: "MENU_ACTION" = per-row from the MENU_ACTION column; a concrete name = fixed.
 * ======================================================================================================== */

using mbiXaddin.Core.Entities;
using mbiXaddin.Core.Models;
using mbiXaddin.Core.UI;               // LibraryMenuTreeBuilder, MenuNode, LibraryRoleMap, RibbonText
using mbiXaddin.Infrastructure.Database;
using mbiXaddin.Infrastructure.Icon;
using mbiXaddin.Infrastructure.Services;
using Microsoft.Office.Tools.Ribbon;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;

namespace mbiXaddin.UI.Commands
{
    public static class LibraryMenuBuilder
    {
        // Office built-in "folder" icon applied to EVERY group sub-menu. Group nodes are derived from
        // column VALUES (not rows), so there is no per-group icon to author — a uniform folder icon makes
        // the hierarchy readable. Change this one id to restyle every library folder.
        private const string GroupIconMso = "Mso:Folder";


        /// <summary>
        /// Fills <paramref name="menu"/> with the LIBRARY entity's rows as a nested file menu.
        /// Action receives (actionName, "ENTITY_KEY|ROW_KEY"). Safe: any failure shows a disabled
        /// notice instead of throwing into the ribbon.
        /// </summary>
        public static void Fill(
            RibbonMenu menu,
            IMetadataRegistry registry,
            LocalDbManager db,
            string entityKey,
            Action<string, string> action,
            IIconService iconService = null,
            string viewKey = null,
            string actionMode = null)
        {
            if (menu == null || registry == null || action == null) return;

            menu.Items.Clear();
            var factory = Globals.Factory.GetRibbonFactory();

            try
            {
                if (db == null) { AddDisabled(menu, factory, "Data not ready — run a sync first."); return; }

                if (string.IsNullOrEmpty(entityKey))
                {
                    Unavailable(menu, factory,
                        $"No _SYS_RIBBON_CONTROLS binding for control '{menu.Name}'. " +
                        $"Add a row (CONTROL_KEY='{menu.Name}', ACTION_TAG=ENTITY_KEY).");
                    return;
                }

                var ctx = registry.Get(entityKey);
                if (ctx == null)
                {
                    Unavailable(menu, factory, $"Library entity '{entityKey}' is not registered in the metadata registry.");
                    return;
                }

                var roles = ResolveRoles(ctx);
                if (string.IsNullOrEmpty(roles.KeyCol))
                {
                    Unavailable(menu, factory,
                        $"'{entityKey}' has no MENU_KEY column or primary key — tag the key column in SYS_SCHEMA_RULES.");
                    return;
                }

                // Action source (data-driven): the binding's ACTION_CLASS decides — the keyword
                // "MENU_ACTION" (or unset) = per-row from the column; a concrete action = fixed for all.
                ApplyActionMode(roles, actionMode);

                // Optional filtered list: a SYS_EXPORT_VIEWS row supplies a WHERE_FILTER.
                var view = string.IsNullOrEmpty(viewKey) ? null : ctx.GetExportView(viewKey);

                var rows = ReadRows(db, ctx.EntityKey, roles, view?.WHERE_FILTER);
                if (rows.Count == 0)
                {
                    AddDisabled(menu, factory, "No documents found.");
                    return;
                }

                var tree = LibraryMenuTreeBuilder.BuildTree(rows, roles);
                Render(menu, factory, tree, ctx.EntityKey, action, iconService);
                AddFooter(menu, factory, tree.Sum(n => n.LeafCount));
            }
            catch (Exception ex)
            {
                Unavailable(menu, factory, $"Error loading library '{entityKey}': {ex}");
            }
        }

        // ════════════════════════════════════════════════════════════
        // ROLE RESOLUTION (by SEMANTIC_ROLE — physical names never hard-coded)
        // ════════════════════════════════════════════════════════════

        private static LibraryRoleMap ResolveRoles(TableMetadataContext ctx)
        {
            string ByRole(SemanticRole role) => ctx.GetColumnByRole(role)?.ATTRIBUTE_KEY;

            return new LibraryRoleMap
            {
                // MENU_KEY, falling back to the declared primary key.
                KeyCol = ByRole(SemanticRole.MENU_KEY) ?? ctx.PrimaryKeyColumn?.ATTRIBUTE_KEY,
                LabelCol = ByRole(SemanticRole.MENU_LABEL),
                ScreenTipCol = ByRole(SemanticRole.MENU_SCREENTIP),
                SuperTipCol = ByRole(SemanticRole.MENU_SUPERTIP),
                IconCol = ByRole(SemanticRole.MENU_ICON),
                ActionCol = ByRole(SemanticRole.MENU_ACTION),
                UrlCol = ByRole(SemanticRole.MENU_URL) ?? ByRole(SemanticRole.MENU_DRIVE_URL),
                OrderCol = ByRole(SemanticRole.MENU_ORDER),

                // The ONLY multi-column role: every MENU_GROUP column becomes one nested level,
                // ordered by ORDINAL_POS → arbitrary depth, driven purely by data.
                GroupCols = ctx.GetColumnsByRole(SemanticRole.MENU_GROUP)
                               .OrderBy(c => c.ORDINAL_POS)
                               .Select(c => c.ATTRIBUTE_KEY)
                               .ToList()
            };
        }

        /// <summary>
        /// Applies the binding's ACTION_CLASS as the ACTION SOURCE:
        ///   "MENU_ACTION" keyword / empty / "ExportEntity" (the generic _SYS_RIBBON_CONTROLS default)
        ///       → per-row: each file's action comes from its MENU_ACTION column value (variable).
        ///   any concrete action name (e.g. "Download") → FIXED: every file uses it (the column is ignored).
        /// </summary>
        private static void ApplyActionMode(LibraryRoleMap roles, string actionMode)
        {
            bool perRow = string.IsNullOrWhiteSpace(actionMode)
                || actionMode.Equals("MENU_ACTION", StringComparison.OrdinalIgnoreCase)
                || actionMode.Equals("ExportEntity", StringComparison.OrdinalIgnoreCase);
            if (perRow) return;                 // keep roles.ActionCol → read the action per row

            roles.ActionCol = null;             // ignore the column → one fixed action for every file
            roles.DefaultAction = actionMode;
        }

        // ════════════════════════════════════════════════════════════
        // DATA READ (only the role-tagged columns)
        // ════════════════════════════════════════════════════════════

        private static List<IReadOnlyDictionary<string, string>> ReadRows(
            LocalDbManager db, string entityKey, LibraryRoleMap roles, string whereFilter = null)
        {
            var cols = new[]
            {
                roles.KeyCol, roles.LabelCol, roles.ScreenTipCol, roles.SuperTipCol,
                roles.IconCol, roles.ActionCol, roles.UrlCol, roles.OrderCol
            }
            .Concat(roles.GroupCols ?? Enumerable.Empty<string>())
            .Where(c => !string.IsNullOrEmpty(c))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

            string select = string.Join(", ", cols.Select(c => $"[{SqlBuilderService.Sanitize(c)}]"));
            string sql = $"SELECT {select} FROM [{SqlBuilderService.Sanitize(entityKey)}]";
            if (!string.IsNullOrWhiteSpace(whereFilter))
                sql += $" WHERE {whereFilter}";   // trusted metadata (SYS_EXPORT_VIEWS), as in ExportEngine
            sql += ";";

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
        // RENDER (tree → ribbon controls)
        // ════════════════════════════════════════════════════════════

        private static void Render(
            RibbonMenu menu, RibbonFactory factory, IReadOnlyList<MenuNode> nodes,
            string entityKey, Action<string, string> action, IIconService icons)
        {
            foreach (var node in nodes)
            {
                if (node.IsLeaf)
                {
                    menu.Items.Add(CreateLeafButton(factory, node, entityKey, action, icons));
                }
                else
                {
                    var sub = factory.CreateRibbonMenu();
                    sub.Label = node.Label ?? "(group)";
                    // Uniform folder icon on every group sub-menu (see GroupIconMso).
                    IconRef.Apply(sub, GroupIconMso, icons, logger: null, context: "LibraryMenuBuilder.Group", isLarge: false);
                    Render(sub, factory, node.Children, entityKey, action, icons);
                    menu.Items.Add(sub);
                }
            }
        }

        private static RibbonButton CreateLeafButton(
            RibbonFactory factory, MenuNode node, string entityKey,
            Action<string, string> action, IIconService icons)
        {
            var btn = factory.CreateRibbonButton();
            btn.Label = node.Label ?? node.Key ?? "(untitled)";
            if (!string.IsNullOrEmpty(node.ScreenTip)) btn.ScreenTip = node.ScreenTip;
            if (!string.IsNullOrEmpty(node.SuperTip)) btn.SuperTip = RibbonText.Clamp(node.SuperTip);

            IconRef.Apply(btn, node.Icon, icons, logger: null, context: "LibraryMenuBuilder", isLarge: false);

            // Tag = "action|ENTITY_KEY|ROW_KEY". On click we pass (action, "ENTITY_KEY|ROW_KEY") so the
            // router resolves the file URL from the entity (Phase 4).
            btn.Tag = $"{node.Action}|{entityKey}|{node.Key}";
            btn.Click += OnLeafClick(action);
            return btn;
        }

        // Separate factory method keeps the closure over `action` explicit and avoids capturing more.
        private static RibbonControlEventHandler OnLeafClick(Action<string, string> action)
            => (s, e) =>
            {
                string tag = ((RibbonButton)s).Tag?.ToString() ?? "";
                int sep = tag.IndexOf('|');
                string actionName = sep > 0 ? tag.Substring(0, sep) : "";
                string key = sep >= 0 ? tag.Substring(sep + 1) : tag;   // "ENTITY_KEY|ROW_KEY"
                action(actionName, key);
            };

        // ════════════════════════════════════════════════════════════
        // HELPERS
        // ════════════════════════════════════════════════════════════

        private static void AddDisabled(RibbonMenu menu, RibbonFactory factory, string text)
        {
            var btn = factory.CreateRibbonButton();
            btn.Label = text;
            btn.Enabled = false;
            menu.Items.Add(btn);
        }

        /// <summary>
        /// Shows the USER a neutral notice, while the technical reason (misconfiguration, exception) goes to
        /// the debug trace only — developer-facing details never leak into the ribbon. Debug.WriteLine is
        /// compiled out of Release builds.
        /// </summary>
        private static void Unavailable(RibbonMenu menu, RibbonFactory factory, string devDetail)
        {
            System.Diagnostics.Debug.WriteLine($"[LibraryMenuBuilder] {devDetail}");
            AddDisabled(menu, factory, "No documents available.");
        }

        private static void AddFooter(RibbonMenu menu, RibbonFactory factory, int count)
        {
            if (count <= 5) return;
            menu.Items.Add(factory.CreateRibbonSeparator());
            AddDisabled(menu, factory, $"{count} documents");
        }
    }
}
