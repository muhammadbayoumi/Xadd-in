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
 * add a _SYS_RIBBON_CONTROLS row binding the control to the entity (ACTION_CLASS = "Library",
 * ACTION_TAG = ENTITY_KEY[|VIEW_KEY]). No code changes here.
 *
 * viewKey applies a SYS_EXPORT_VIEWS WHERE_FILTER (multiple filtered lists from one table). Each leaf's
 * action is per-row from the MENU_ACTION column (default "Download") — see LibraryRoleMap.DefaultAction.
 * ======================================================================================================== */

using mbiXaddin.Core.Entities;
using mbiXaddin.Core.Logging;
using mbiXaddin.Core.Models;
using mbiXaddin.Core.UI;               // LibraryMenuTreeBuilder, MenuNode, LibraryRoleMap, RibbonText
using mbiXaddin.Infrastructure.Database;
using mbiXaddin.Infrastructure.Icon;
using mbiXaddin.Infrastructure.Services;
using Microsoft.Office.Tools.Ribbon;
using System;
using System.Collections.Generic;
using System.Linq;

namespace mbiXaddin.UI.Commands
{
    public static class LibraryMenuBuilder
    {
        private const string SourceName = "LibraryMenuBuilder";

        // Office built-in "folder" icon applied to EVERY group sub-menu. Group nodes are derived from
        // column VALUES (not rows), so there is no per-group icon to author — a uniform folder icon makes
        // the hierarchy readable. Change this one id to restyle every library folder.
        private const string GroupIconMso = "Mso:Folder";


        /// <summary>
        /// Fills <paramref name="menu"/> with the LIBRARY entity's rows as a nested file menu.
        /// Action receives (actionName, "ENTITY_KEY|ROW_KEY"). Safe: any failure shows a disabled
        /// notice instead of throwing into the ribbon.
        /// </summary>
        /// <param name="largeItems">
        /// True when the target menu has ItemSize=Large (Data-Types-style tiles): the tree is
        /// rendered FLAT — every group becomes a titled separator header (its name on top, like
        /// "Highlighted" in Excel's Data Types dropdown) followed by its leaves with 32px icons —
        /// instead of nested sub-menus with 16px icons.
        /// </param>
        public static void Fill(
            RibbonMenu menu,
            IMetadataRegistry registry,
            LocalDbManager db,
            string entityKey,
            Action<string, string> action,
            IIconService iconService = null,
            string viewKey = null,
            ILoggerService logger = null,
            bool largeItems = false)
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
                        $"Add a row (CONTROL_KEY='{menu.Name}', ACTION_TAG=ENTITY_KEY).", logger);
                    return;
                }

                var ctx = registry.Get(entityKey);
                if (ctx == null)
                {
                    Unavailable(menu, factory, $"Library entity '{entityKey}' is not registered in the metadata registry.", logger);
                    return;
                }

                var roles = ResolveRoles(ctx);
                if (string.IsNullOrEmpty(roles.KeyCol))
                {
                    Unavailable(menu, factory,
                        $"'{entityKey}' has no MENU_KEY column or primary key — tag the key column in SYS_SCHEMA_RULES.", logger);
                    return;
                }

                // Optional filtered list: a SYS_EXPORT_VIEWS row supplies a WHERE_FILTER.
                var view = string.IsNullOrEmpty(viewKey) ? null : ctx.GetExportView(viewKey);

                var rows = ReadRows(db, ctx.EntityKey, roles, view?.WHERE_FILTER);
                if (rows.Count == 0)
                {
                    AddDisabled(menu, factory, "No documents found.");
                    return;
                }

                var tree = LibraryMenuTreeBuilder.BuildTree(rows, roles);
                WarnAboutMissingActions(tree, ctx.EntityKey, roles, logger);

                if (largeItems)
                {
                    // Flat tile layout; the count footer is skipped — as a large tile it would read
                    // as one more document rather than a status line.
                    RenderFlat(menu, factory, tree, ctx.EntityKey, action, iconService, parentPath: null);
                }
                else
                {
                    Render(menu, factory, tree, ctx.EntityKey, action, iconService);
                    AddFooter(menu, factory, tree.Sum(n => n.LeafCount));
                }
            }
            catch (Exception ex)
            {
                Unavailable(menu, factory, $"Error loading library '{entityKey}': {ex}", logger);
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

        // ════════════════════════════════════════════════════════════
        // DATA READ (only the role-tagged columns)
        // ════════════════════════════════════════════════════════════

        /// <summary>
        /// The role-tagged columns this menu needs. The SELECT itself is MenuRowReader's job —
        /// the two menu builders share it (whereFilter = the view's SYS_EXPORT_VIEWS WHERE body).
        /// </summary>
        private static List<IReadOnlyDictionary<string, string>> ReadRows(
            LocalDbManager db, string entityKey, LibraryRoleMap roles, string whereFilter = null)
        {
            var cols = new[]
            {
                roles.KeyCol, roles.LabelCol, roles.ScreenTipCol, roles.SuperTipCol,
                roles.IconCol, roles.ActionCol, roles.UrlCol, roles.OrderCol
            }
            .Concat(roles.GroupCols ?? Enumerable.Empty<string>());

            return MenuRowReader.Read(db, entityKey, cols, whereFilter);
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

        /// <summary>
        /// Large-menu render (ItemSize=Large): the tree is flattened — every group node becomes a
        /// TITLED SEPARATOR (the section header above its tiles, like "Highlighted" in Excel's Data
        /// Types dropdown) and its leaves follow as large tiles (32px icon on top, label below).
        /// Nested groups keep their full path in the header ("Group ▸ Subgroup").
        /// </summary>
        private static void RenderFlat(
            RibbonMenu menu, RibbonFactory factory, IReadOnlyList<MenuNode> nodes,
            string entityKey, Action<string, string> action, IIconService icons, string parentPath)
        {
            foreach (var node in nodes)
            {
                if (node.IsLeaf)
                {
                    menu.Items.Add(CreateLeafButton(factory, node, entityKey, action, icons, isLarge: true));
                    continue;
                }

                string path = string.IsNullOrEmpty(parentPath)
                    ? node.Label
                    : parentPath + " ▸ " + (node.Label ?? "");

                var header = factory.CreateRibbonSeparator();
                header.Title = string.IsNullOrEmpty(path) ? "(group)" : path;
                menu.Items.Add(header);

                RenderFlat(menu, factory, node.Children, entityKey, action, icons, path);
            }
        }

        private static RibbonButton CreateLeafButton(
            RibbonFactory factory, MenuNode node, string entityKey,
            Action<string, string> action, IIconService icons, bool isLarge = false)
        {
            var btn = factory.CreateRibbonButton();
            btn.Label = node.Label ?? node.Key ?? "(untitled)";
            if (!string.IsNullOrEmpty(node.ScreenTip)) btn.ScreenTip = node.ScreenTip;
            if (!string.IsNullOrEmpty(node.SuperTip)) btn.SuperTip = RibbonText.Clamp(node.SuperTip);

            IconRef.Apply(btn, node.Icon, icons, logger: null, context: SourceName, isLarge: isLarge);

            // No MENU_ACTION means the row was never told what to DO. Rendering it live would fire the
            // router with an empty action and pop "No action configured" at the user - so it is shown
            // disabled, and the ScreenTip says why rather than leaving a dead-looking entry.
            if (string.IsNullOrWhiteSpace(node.Action))
            {
                btn.Enabled = false;
                btn.ScreenTip = "Not available";
                btn.SuperTip = RibbonText.Clamp(
                    "This document has no action configured." + Environment.NewLine + Environment.NewLine +
                    "Set the MENU_ACTION column for this row (e.g. Download).");
                return btn;
            }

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
        private static void Unavailable(RibbonMenu menu, RibbonFactory factory, string devDetail,
                                        ILoggerService logger = null)
        {
            // Debug.WriteLine alone was the whole record, and it is compiled out of Release builds - so a
            // metadata typo produced an empty menu and NO trace of why, anywhere. The logger is the
            // durable channel; the user still sees only the neutral notice.
            logger?.LogWarning(devDetail, SourceName);
            System.Diagnostics.Debug.WriteLine($"[{SourceName}] {devDetail}");
            AddDisabled(menu, factory, "No documents available.");
        }

        /// <summary>
        /// Reports rows whose MENU_ACTION is missing. There is deliberately no default action: guessing
        /// "Download" hid the authoring gap and made a misconfigured library look correct. The leaves
        /// still render - disabled, with the reason on the button - so the document is visibly present
        /// but visibly not wired.
        /// </summary>
        private static void WarnAboutMissingActions(
            IReadOnlyList<MenuNode> tree, string entityKey, LibraryRoleMap roles, ILoggerService logger)
        {
            int missing = CountActionless(tree);
            if (missing == 0) return;

            string why = string.IsNullOrEmpty(roles.ActionCol)
                ? $"'{entityKey}' has no column tagged MENU_ACTION"
                : $"'{entityKey}' has {missing} row(s) with an empty [{roles.ActionCol}]";

            logger?.LogWarning(
                $"{why} - those items are shown disabled. Tag the column in SYS_SCHEMA_RULES " +
                $"(SEMANTIC_ROLE = MENU_ACTION) and give every row a value.", SourceName);
        }

        private static int CountActionless(IReadOnlyList<MenuNode> nodes)
        {
            if (nodes == null) return 0;
            int n = 0;
            foreach (var node in nodes)
                n += node.IsLeaf
                    ? (string.IsNullOrWhiteSpace(node.Action) ? 1 : 0)
                    : CountActionless(node.Children);
            return n;
        }

        private static void AddFooter(RibbonMenu menu, RibbonFactory factory, int count)
        {
            if (count <= 5) return;
            menu.Items.Add(factory.CreateRibbonSeparator());
            AddDisabled(menu, factory, $"{count} documents");
        }
    }
}
