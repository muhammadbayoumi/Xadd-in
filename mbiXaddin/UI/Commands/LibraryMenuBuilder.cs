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
        /// <param name="layout">
        /// How to draw it — from the row's MENU_LAYOUT cell, not from the control.
        ///
        /// This replaced a `largeItems` bool read off the menu's ItemSize. That worked, but it put the
        /// decision in mbiXRibbon.Designer.cs: reshaping one menu cost a code edit, a rebuild and a
        /// release to every user. The shape is a property of the CONTENT, so it belongs on the row that
        /// supplies the content, exactly as ACTION_CLASS already is.
        /// </param>
        /// <param name="footer">
        /// The source and latest-edition cells of the button's row, drawn under the count (#707).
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
            MenuLayout layout = MenuLayout.Nested,
            IReadOnlyCollection<string> facetState = null,
            Action<string> onToggleFacet = null,
            LibraryFooterCells footer = null)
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

                // Facets run BEFORE the tree is built, not after it is drawn. A hidden row must not
                // reach the tree at all, or an empty group survives its own emptiness — a folder you
                // click into to find nothing, which reads as a broken menu rather than a filter.
                var facets = MenuFacets.Build(rows, roles.FacetCols, facetState);
                FacetBlockRenderer.Draw(menu, factory, facets, onToggleFacet, logger, ctx.EntityKey, SourceName);

                if (facets.Rows.Count == 0)
                {
                    AddDisabled(menu, factory, $"Every document is filtered out ({facets.TotalRows} hidden).");
                    return;
                }

                var tree = LibraryMenuTreeBuilder.BuildTree(facets.Rows, roles);
                WarnAboutMissingActions(tree, ctx.EntityKey, roles, logger);

                // Tiles needs the menu itself to be Large — the icon size alone only picks a bitmap;
                // it is ItemSize that makes Office lay the item out as a tile. Safe to set HERE and
                // only here: this runs from ItemsLoading, and a menu the ribbon created at runtime is
                // not frozen (its Dynamic parent leaves IsContentReadOnly false). A DESIGNER-declared
                // menu is frozen and throws, so the try is not decoration — it is the difference
                // between a top-level menu and a sub-menu, and the caller cannot know which it holds.
                if (MenuLayoutParser.UsesLargeIcons(layout)
                    && menu.ItemSize != Microsoft.Office.Core.RibbonControlSize.RibbonControlSizeLarge)
                {
                    try { menu.ItemSize = Microsoft.Office.Core.RibbonControlSize.RibbonControlSizeLarge; }
                    catch (Exception sizeEx)
                    {
                        var fallback = MenuLayoutParser.WithoutLargeIcons(layout);

                        logger?.LogWarning(
                            $"'{entityKey}' asked for {layout} but this menu's ItemSize is fixed at load " +
                            $"({sizeEx.Message}). Rendering as {fallback} — the structure you asked for, " +
                            "at regular size. Large on a top-level menu is applied at startup instead, so " +
                            "restart Excel once after setting the cell.",
                            SourceName);

                        // Give up the SIZE, never the structure. Falling back to Grouped (as this did)
                        // reshaped a NestedLarge or FlatLarge menu into something nobody asked for.
                        layout = fallback;
                    }
                }

                // Same honesty as the export tree: a flattened layout over a tree with no group nodes
                // emits exactly what Nested does, and an author staring at an unchanged menu has no way
                // to know the data — not the feature — is what has one level.
                bool hasGroups = tree.Any(n => !n.IsLeaf);

                if (MenuLayoutParser.IsFlattened(layout) && !hasGroups)
                    logger?.LogWarning(
                        $"'{entityKey}' is set to {layout}, but its tree has no groups — every row is a " +
                        $"top-level document, so this renders identically to {MenuLayout.Nested}. Tag a " +
                        $"MENU_GROUP column in SYS_SCHEMA_RULES to get a level the layout can act on.",
                        SourceName);

                if (MenuLayoutParser.IsFlattened(layout))
                {
                    RenderFlat(menu, factory, tree, ctx.EntityKey, action, iconService,
                               parentPath: null,
                               showHeaders: MenuLayoutParser.ShowsGroupHeaders(layout),
                               isLarge: MenuLayoutParser.UsesLargeIcons(layout));
                }
                else
                {
                    // Each book's latest edition, read from every row like the newest edition year (#707).
                    // Drawn only where the menu's own footer is (not in the large shapes).
                    var bookLines = MenuLayoutParser.ShowsFooter(layout)
                        ? LibraryMenuFooter.BookLines(rows, roles)
                        : null;

                    Render(menu, factory, tree, ctx.EntityKey, action, iconService,
                           isLarge: MenuLayoutParser.UsesLargeIcons(layout), bookLines: bookLines);
                }

                // What was DRAWN, not what was decided. The two are different claims and only the
                // second was ever logged, so every question about this feature so far — does the
                // layout apply, does it revert, does it flatten every level — needed the counts added
                // back temporarily before it could be answered. Permanent now: sub-menus=0 is the
                // whole definition of a flattened render, and no other line in the log states it.
                logger?.LogDebug(
                    $"Library '{ctx.EntityKey}': layout={layout}, tree depth={Depth(tree)}, " +
                    $"top-level nodes={tree.Count}, groups={(hasGroups ? "yes" : "none")} → drew " +
                    $"{menu.Items.Count} items: {menu.Items.OfType<RibbonMenu>().Count()} sub-menus, " +
                    $"{menu.Items.OfType<RibbonSeparator>().Count()} separators, " +
                    $"{menu.Items.OfType<RibbonButton>().Count()} buttons.", SourceName);

                // Kept for every shape but Tiles, where it would render as one more tile and read as
                // another document rather than a status line. The newest edition is taken from every row
                // read (`rows`), not only the rows the facets let through (`facets.Rows`): hiding a facet
                // must not make the library look behind (#707).
                if (MenuLayoutParser.ShowsFooter(layout))
                    AddFooter(menu, factory, LibraryMenuFooter.Lines(tree, footer,
                        LibraryMenuFooter.NewestYear(rows, roles.EditionYearCol)));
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
                EditionYearCol = ByRole(SemanticRole.MENU_EDITION_YEAR),
                LatestEditionCol = ByRole(SemanticRole.MENU_LATEST_EDITION),
                LatestYearCol = ByRole(SemanticRole.MENU_LATEST_YEAR),

                // The ONLY multi-column role: every MENU_GROUP column becomes one nested level,
                // ordered by ORDINAL_POS → arbitrary depth, driven purely by data.
                GroupCols = ctx.GetColumnsByRole(SemanticRole.MENU_GROUP)
                               .OrderBy(c => c.ORDINAL_POS)
                               .Select(c => c.ATTRIBUTE_KEY)
                               .ToList(),

                // Attributes, not levels. These never touch the tree — they decide which rows reach it.
                FacetCols = ctx.GetColumnsByRole(SemanticRole.MENU_FACET)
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
                roles.IconCol, roles.ActionCol, roles.UrlCol, roles.OrderCol, roles.EditionYearCol,
                roles.LatestEditionCol, roles.LatestYearCol
            }
            .Concat(roles.GroupCols ?? Enumerable.Empty<string>())
            // Facet columns must be SELECTed or the facet pass sees null for every row and draws
            // nothing — a tagged column that silently does not work, which is the failure mode this
            // whole column has spent the week eliminating.
            .Concat(roles.FacetCols ?? Enumerable.Empty<string>());

            return MenuRowReader.Read(db, entityKey, cols, whereFilter);
        }

        // ════════════════════════════════════════════════════════════
        // RENDER (tree → ribbon controls)
        // ════════════════════════════════════════════════════════════

        /// <param name="isLarge">
        /// Carried down into every sub-menu, not just applied at this level. A sub-menu has its own
        /// ItemSize, so without this a NestedLarge menu would draw tiles at the top and regular rows one
        /// click in — which reads as a rendering fault, not a choice. Safe to set on these: every menu
        /// here is created at runtime, so none of them is frozen.
        /// </param>
        /// <param name="bookLines">
        /// Each book's latest-edition line, by top-level folder name (LibraryMenuFooter.BookLines). Null draws none.
        /// </param>
        private static void Render(
            RibbonMenu menu, RibbonFactory factory, IReadOnlyList<MenuNode> nodes,
            string entityKey, Action<string, string> action, IIconService icons, bool isLarge,
            IReadOnlyDictionary<string, string> bookLines = null)
        {
            foreach (var node in nodes)
            {
                if (node.IsLeaf)
                {
                    menu.Items.Add(CreateLeafButton(factory, node, entityKey, action, icons, isLarge: isLarge));
                }
                else
                {
                    var sub = factory.CreateRibbonMenu();
                    sub.Label = node.Label ?? "(group)";
                    if (isLarge) sub.ItemSize = Microsoft.Office.Core.RibbonControlSize.RibbonControlSizeLarge;
                    // Uniform folder icon on every group sub-menu (see GroupIconMso).
                    IconRef.Apply(sub, GroupIconMso, icons, logger: null, context: "LibraryMenuBuilder.Group", isLarge: isLarge);
                    Render(sub, factory, node.Children, entityKey, action, icons, isLarge);

                    // A top-level folder is a book: its sub-menu ends with its latest edition (#707).
                    // Only the top call passes bookLines; the call above passes none, so deeper folders get none.
                    if (bookLines != null && node.Label != null && bookLines.TryGetValue(node.Label, out var bookLine))
                        AddFooter(sub, factory, new[] { bookLine });

                    menu.Items.Add(sub);
                }
            }
        }

        /// <summary>
        /// The flattened render, shared by Grouped, Tiles and Flat — the tree is walked depth-first but
        /// everything lands in ONE menu, so depth is read rather than clicked.
        ///
        /// The three shapes differ by two flags and nothing else, which is why they are one method:
        ///   Grouped = headers, regular icons
        ///   Tiles   = headers, 32px icons (the menu must also be ItemSize=Large — set by the caller)
        ///   Flat    = no headers, regular icons
        /// </summary>
        /// <param name="showHeaders">
        /// Emit a titled separator per group, carrying the full path ("Group ▸ Subgroup") since a flat
        /// list has no other way to say where a leaf came from. False drops grouping entirely.
        /// </param>
        /// <summary>
        /// How many levels the DATA has, which is the only honest answer to "why did nothing change".
        /// A flattened layout over a one-level tree draws exactly what Nested draws, and the difference
        /// between "the feature did nothing" and "there was nothing to do" is invisible in the menu.
        /// </summary>
        private static int Depth(IReadOnlyList<MenuNode> nodes)
        {
            if (nodes == null || nodes.Count == 0) return 0;

            int deepest = 1;
            foreach (var n in nodes)
                if (!n.IsLeaf && n.Children != null)
                {
                    int below = 1 + Depth(n.Children);
                    if (below > deepest) deepest = below;
                }

            return deepest;
        }

        private static void RenderFlat(
            RibbonMenu menu, RibbonFactory factory, IReadOnlyList<MenuNode> nodes,
            string entityKey, Action<string, string> action, IIconService icons, string parentPath,
            bool showHeaders, bool isLarge)
        {
            foreach (var node in nodes)
            {
                if (node.IsLeaf)
                {
                    menu.Items.Add(CreateLeafButton(factory, node, entityKey, action, icons, isLarge: isLarge));
                    continue;
                }

                // Still accumulated when headers are off: a deeper group could re-enable them, and the
                // path costs nothing to carry.
                string path = string.IsNullOrEmpty(parentPath)
                    ? node.Label
                    : parentPath + " ▸ " + (node.Label ?? "");

                if (showHeaders)
                {
                    var header = factory.CreateRibbonSeparator();
                    header.Title = string.IsNullOrEmpty(path) ? "(group)" : path;
                    menu.Items.Add(header);
                }

                RenderFlat(menu, factory, node.Children, entityKey, action, icons, path,
                           showHeaders, isLarge);
            }
        }

        private static RibbonButton CreateLeafButton(
            RibbonFactory factory, MenuNode node, string entityKey,
            Action<string, string> action, IIconService icons, bool isLarge = false)
        {
            var btn = factory.CreateRibbonButton();
            btn.Label = node.Label ?? node.Key ?? "(untitled)";
            if (!string.IsNullOrEmpty(node.ScreenTip)) btn.ScreenTip = node.ScreenTip;
            if (!string.IsNullOrEmpty(node.SuperTip)) btn.SuperTip = RibbonText.SheetTip(node.SuperTip);

            IconRef.Apply(btn, node.Icon, icons, logger: null,
                context: $"library '{entityKey}': node '{node.Key}' icon", isLarge: isLarge);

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

        /// <summary>One separator, then each line as a disabled (grey) item.</summary>
        private static void AddFooter(RibbonMenu menu, RibbonFactory factory, IReadOnlyList<string> lines)
        {
            if (lines == null || lines.Count == 0) return;
            menu.Items.Add(factory.CreateRibbonSeparator());
            foreach (var line in lines)
                AddDisabled(menu, factory, line);
        }
    }
}
