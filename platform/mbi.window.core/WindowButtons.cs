using System;
using System.Collections.Generic;

namespace mbi.window.core
{
    /// <summary>
    /// The window's own buttons as data: the list the owner accepted on 2026-12-12 (#267, issuecomment-7645586986), with
    /// the row the owner added the same day for a product's own in the account menu (issuecomment-7651630187) and the
    /// owner's answer of 2026-12-14 that each of the 32 buttons the nine multi-button rows name has a place of its own
    /// (issuecomment-7689255565), and the row A2.5, ⋯ More, the owner added on 2026-12-16 for a page's further actions
    /// (#526, issuecomment-7750097586). W-S6 part 4 decided D1.4 Move, G6.1's left and right and G6.2 Expand (#900,
    /// the owner's «يمين ويسار (مُوصى به)» and Expand's decision). W-S6 part 5 took out eight places that have no job in an
    /// add-in yet, and with them the rows F2.7, G4.7 and G4.8 (the owner's «الموصى به في السبعة», #961 -7868595598,
    /// point 6). It stands as the table does: 78 rows, 38 fixed and 40 per product, 49 whose use is decided and 29 that
    /// wait, naming 70 places, 33 fixed and 37 per product. The core
    /// holds this one copy of it, so
    /// a change to it is the owner's, and the tests hold it to the table.
    /// <para>
    /// The table's columns are here row by row: the row, its scope and its state, and the buttons it names. What else a
    /// row may be, <see cref="ButtonRow"/> says. Each button holds the study's glyph (muhammadbayoumi/oxygen#7,
    /// drafts/mbi-window/parts/buttons.md) where the study gives the button one. A button holds none where the study gives
    /// it none, a submenu sign alone, or two glyphs, one for each of its states (A1.5). A row that names no button holds
    /// none either, where the study gives the row's per-item buttons one (D1.2, D5.2, D5.3) or its control one (F3.2): the
    /// window gives those rows their glyphs when it draws them.
    /// </para>
    /// </summary>
    public static class WindowButtons
    {
        /// <summary>A1.1's id: the menu.</summary>
        public const string MenuId = "a1.menu";

        /// <summary>A1.2's id: the sidebar toggle.</summary>
        public const string SidebarToggleId = "a1.sidebar-toggle";

        /// <summary>B1a.1's id: New.</summary>
        public const string NewId = "b1a.new";

        /// <summary>B1a.2's id: Search.</summary>
        public const string SearchId = "b1a.search";

        /// <summary>B1a.3's id: Projects.</summary>
        public const string ProjectsId = "b1a.projects";

        /// <summary>B1a.4's id: Artifacts.</summary>
        public const string ArtifactsId = "b1a.artifacts";

        /// <summary>B1a.5's id: Plugins.</summary>
        public const string PluginsId = "b1a.plugins";

        /// <summary>B1a.6's id: the sidebar's More, which shows the top block's items that do not fit.</summary>
        public const string SidebarMoreId = "b1a.more";

        /// <summary>B2.1's id: the account button, which opens the account menu G4.</summary>
        public const string AccountId = "b2.account";

        /// <summary>A2.1's id: the ⌄ beside the open page's title, which opens the page's menu G1.</summary>
        public const string TitleMenuId = "a2.title";

        /// <summary>Not a place of the table: the name of A2's label that holds the open page's title, beside <see cref="TitleMenuId"/>.</summary>
        public const string TitleTextName = "a2.title-text";

        /// <summary>A2.2's id: the open page's main action, until the page puts its own.</summary>
        public const string MainId = "a2.main";

        /// <summary>A2.3's id: Share.</summary>
        public const string ShareId = "a2.share";

        /// <summary>A2.5's id: ⋯ More, which opens the menu of the open page's other actions.</summary>
        public const string MoreId = "a2.more";

        /// <summary>Not a place of the table: the name of G4's line that says who is signed in (G4.1).</summary>
        public const string AccountLineName = "g4.who";

        /// <summary>G4.2's id: Settings, which opens F.</summary>
        public const string SettingsId = "g4.settings";

        /// <summary>G4.4's id: Language, which opens F at its Language section.</summary>
        public const string LanguageId = "g4.language";

        /// <summary>G4.5's id: Help, which opens a submenu.</summary>
        public const string HelpId = "g4.help";

        /// <summary>G1.5's first id: Add to project, which opens a submenu.</summary>
        public const string AddToProjectId = "g1.add-to-project";

        /// <summary>G1.6's id: Delete.</summary>
        public const string DeleteId = "g1.delete";

        /// <summary>A2.4's id: the Activity toggle, which opens and closes D5.</summary>
        public const string ActivityToggleId = "a2.activity-toggle";

        /// <summary>D1.3's id: Open a tab, which opens the menu G5.</summary>
        public const string OpenTabId = "d1.open-tab";

        /// <summary>D1.4's id: Move, which opens the menu G6.</summary>
        public const string MoveId = "d1.move";

        /// <summary>D1.5's id: the side pane's toggle.</summary>
        public const string SidePaneToggleId = "d1.side-pane-toggle";

        /// <summary>D2.1's id: the ⌄ beside the open tab's title, which opens the tab's menu.</summary>
        public const string TabMenuId = "d2.title";

        /// <summary>
        /// Not a place of the table: the name of D2's label that holds the open tab's title, beside <see cref="TabMenuId"/>.
        /// </summary>
        public const string TabTitleName = "d2.title-text";

        /// <summary>Not a place of the table: the name of D2's button that holds the open tab's main button.</summary>
        public const string TabMainName = "d2.main";

        /// <summary>G5.2's id: the Changes tab.</summary>
        public const string ChangesTabId = "g5.changes";

        /// <summary>G5.3's id: the Browser tab.</summary>
        public const string BrowserTabId = "g5.browser";

        /// <summary>G5.4's id: the Files tab.</summary>
        public const string FilesTabId = "g5.files";

        /// <summary>G5.5's id: the Terminal tab.</summary>
        public const string TerminalTabId = "g5.terminal";

        /// <summary>G5.6's id: the Side chat tab.</summary>
        public const string SideChatTabId = "g5.side-chat";

        /// <summary>G5.7's id: the Artifacts tab.</summary>
        public const string ArtifactsTabId = "g5.artifacts";

        /// <summary>Not a place of the table: the name of G6's heading, «Move to».</summary>
        public const string MoveToHeadingName = "g6.heading";

        /// <summary>G6.1's first id: the pane on the page's left.</summary>
        public const string PaneLeftId = "g6.left";

        /// <summary>G6.1's second id: the pane on the page's right.</summary>
        public const string PaneRightId = "g6.right";

        /// <summary>G6.1's third id: the pane above the page.</summary>
        public const string PaneTopId = "g6.top";

        /// <summary>G6.1's fourth id: the pane under the page.</summary>
        public const string PaneBottomId = "g6.bottom";

        /// <summary>G6.2's id: Expand, which gives the pane the page's width too, and Restore.</summary>
        public const string ExpandId = "g6.expand";

        /// <summary>G6.3's id: Move to new window.</summary>
        public const string NewWindowId = "g6.new-window";

        private static readonly ButtonRow[] List =
        {
            Fixed("A1.1", decided: false, Button(MenuId, "menu")),
            Fixed("A1.2", decided: true, Button(SidebarToggleId, "panel-left")),
            Fixed("A1.3", decided: true, Button(NavigationButtons.BackId, "chevron-left")),
            Fixed("A1.4", decided: true, Button(NavigationButtons.ForwardId, "chevron-right")),
            PerProduct("A1.5", decided: false, Button("a1.mode-switch")),
            Fixed("A2.1", decided: true, Button(TitleMenuId, "chevron-down")),
            PerProduct("A2.2", decided: true, Button(MainId)),
            PerProduct("A2.3", decided: false, Button(ShareId, "upload")),
            Fixed("A2.4", decided: true, Button(ActivityToggleId, "list")),
            // ⋯ More: the open page's further actions, Recognize again for RebarX; not in G1 (#526).
            PerProduct("A2.5", decided: true, Button(MoreId, "ellipsis")),
            // Minimize, maximize or restore, close: three buttons, and Windows' own.
            Fixed("A3.1", decided: true),
            PerProduct("B1a.1", decided: false, Button(NewId, "plus")),
            PerProduct("B1a.2", decided: false, Button(SearchId, "search")),
            PerProduct("B1a.3", decided: false, Button(ProjectsId, "archive")),
            PerProduct("B1a.4", decided: false, Button(ArtifactsId, "layers-2")),
            PerProduct("B1a.5", decided: false, Button(PluginsId, "unplug")),
            Fixed("B1a.6", decided: true, Button(SidebarMoreId, "ellipsis")),
            // One fold button for each group, then the groups and their items' children and signs.
            Fixed("B1b.1", decided: true),
            PerProduct("B1b.2", decided: true),
            PerProduct("B1b.3", decided: true),
            Fixed("B2.1", decided: true, Button(AccountId, "chevron-down")),
            // The tabs, one for each open tab, and a chevron beside some kinds of tab.
            Fixed("D1.1", decided: true),
            PerProduct("D1.2", decided: false),
            Fixed("D1.3", decided: true, Button(OpenTabId, "plus")),
            Fixed("D1.4", decided: true, Button(MoveId, "maximize-2")),
            Fixed("D1.5", decided: true, Button(SidePaneToggleId, "panel-right")),
            PerProduct("D2.1", decided: true, Button(TabMenuId, "chevron-down")),
            Own("D2.2"),
            // One row for each running job, with its Cancel and what it made.
            PerProduct("D5.1", decided: true),
            Fixed("D5.2", decided: true),
            PerProduct("D5.3", decided: true),
            PerProduct("E1.1", decided: true, Button("e1.retry", "rotate-cw")),
            // Look, theme, direction: text for now, as the study says.
            Fixed("E2.1", decided: true),
            // E2's place for a product's own items: the open page fills it from PageOpener.StatusItems, never AddOwn (#413 item 36).
            Own("E2.2"),
            Fixed("F1.1", decided: true, Button("f1.close", "x")),
            Fixed("F2.1", decided: true, Button("f2.search", "search")),
            PerProduct("F2.2", decided: false, Button("f2.account", "user"), Button("f2.billing", "credit-card"), Button("f2.usage", "gauge")),
            Fixed("F2.3", decided: true, Button("f2.appearance", "palette")),
            Fixed("F2.4", decided: true, Button("f2.accessibility", "accessibility"), Button("f2.language", "globe")),
            // Wellbeing and Capabilities are taken out until a product names their job, as are F2.7's Plugins and Code, and
            // with them the row (the owner's «الموصى به في السبعة», #961 -7868595598, point 6). The codes after keep their numbers.
            PerProduct("F2.5", decided: false,
                Button("f2.your-claude", "concierge-bell"), Button("f2.notifications", "bell"), Button("f2.privacy", "shield")),
            Own("F2.6"),
            Fixed("F2.8", decided: true, Button("f2.window", "app-window")),
            Fixed("F2.9", decided: true, Button("f2.about", "info")),
            // The settings: a row of a title, a description and a control, as the study lists them.
            Fixed("F3.1", decided: true),
            Fixed("F3.2", decided: true),
            Fixed("F3.3", decided: true),
            Fixed("F3.4", decided: false),
            Fixed("F3.5", decided: false),
            Fixed("F3.6", decided: true),
            Fixed("F3.7", decided: true),
            Fixed("F3.8", decided: true),
            // When it was updated: a muted line, not a button.
            PerProduct("G1.1", decided: true),
            Own("G1.2"),
            // Open in web and Install as app are taken out until a product names their job (#961 -7868595598, point 6).
            PerProduct("G1.3", decided: false, Button("g1.share", "upload"), Button("g1.export", "arrow-down-to-line")),
            PerProduct("G1.4", decided: false, Button("g1.pin", "pin"), Button("g1.rename", "pencil"), Button("g1.duplicate", "copy")),
            PerProduct("G1.5", decided: false,
                Button(AddToProjectId, "archive"), Button("g1.refresh", "rotate-cw"), Button("g1.details", "info"), Button("g1.give-feedback", "megaphone")),
            PerProduct("G1.6", decided: false, Button(DeleteId, "trash-2")),
            Fixed("G2.1", decided: true, Button("g2.cancel")),
            PerProduct("G2.2", decided: true, Button("g2.action")),
            // Who is signed in: a line, not a button.
            PerProduct("G4.1", decided: true),
            Fixed("G4.2", decided: true, Button(SettingsId, "settings")),
            PerProduct("G4.3", decided: false, Button("g4.usage", "gauge")),
            Fixed("G4.4", decided: true, Button(LanguageId, "globe")),
            Fixed("G4.5", decided: false, Button(HelpId, "circle-help")),
            PerProduct("G4.6", decided: false, Button("g4.feedback", "message-circle")),
            // G4.7 Upgrade plan and G4.8 Get apps and extensions are taken out, rows and all, until a product names their job
            // (#961 -7868595598, point 6). The codes after keep their numbers.
            Own("G4.9"),
            PerProduct("G4.10", decided: false, Button("g4.log-out", "log-out")),
            Own("G5.1"),
            PerProduct("G5.2", decided: false, Button(ChangesTabId, "diff")),
            PerProduct("G5.3", decided: false, Button(BrowserTabId, "globe")),
            PerProduct("G5.4", decided: false, Button(FilesTabId, "folder")),
            PerProduct("G5.5", decided: false, Button(TerminalTabId, "terminal")),
            PerProduct("G5.6", decided: false, Button(SideChatTabId, "messages-square")),
            PerProduct("G5.7", decided: false, Button(ArtifactsTabId, "layers-2")),
            Fixed("G6.1", decided: true,
                Button(PaneLeftId, "panel-left"), Button(PaneRightId, "panel-right"), Button(PaneTopId, "panel-top"), Button(PaneBottomId, "panel-bottom")),
            Fixed("G6.2", decided: true, Button(ExpandId, "maximize-2")),
            Fixed("G6.3", decided: false, Button(NewWindowId, "app-window")),
            // File, Edit, View, Go, Help: five items, each opening a submenu. The study's chevron-right is the submenu's sign, not a glyph.
            Fixed("G7.1", decided: false, Button("g7.file"), Button("g7.edit"), Button("g7.view"), Button("g7.go"), Button("g7.help")),
        };

        private static readonly HashSet<string> KnownIds;

        static WindowButtons()
        {
            Rows = Array.AsReadOnly(List);

            // The parts of the window that hold buttons, each where the list first names it, and every button's id.
            var parts = new List<string>();
            KnownIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (ButtonRow row in List)
            {
                if (!parts.Contains(row.Part))
                    parts.Add(row.Part);
                foreach (NamedButton button in row.Buttons)
                    KnownIds.Add(button.Id);
            }
            PartCodes = parts.AsReadOnly();
        }

        /// <summary>The table's rows, in the table's order.</summary>
        public static IReadOnlyList<ButtonRow> Rows { get; }

        /// <summary>
        /// The codes of the parts of the window that hold buttons, as the study codes them from A1 to G7, each where the
        /// list first names it.
        /// </summary>
        public static IReadOnlyList<string> PartCodes { get; }

        // The rows of one part, in the table's order: none where the list has no such part.
        internal static List<ButtonRow> In(string part)
        {
            var rows = new List<ButtonRow>();
            foreach (ButtonRow row in List)
                if (row.Part == part)
                    rows.Add(row);
            return rows;
        }

        // Whether an id is one of the window's list: it belongs to its own row alone (#267, issuecomment-7689255565).
        internal static bool HasId(string id)
        {
            return KnownIds.Contains(id);
        }

        // The table's columns, in its order: the row, its state, and its buttons.
        private static ButtonRow Fixed(string code, bool decided, params NamedButton[] buttons)
        {
            return new ButtonRow(code, ButtonScope.Fixed, decided, buttons);
        }

        private static ButtonRow PerProduct(string code, bool decided, params NamedButton[] buttons)
        {
            return new ButtonRow(code, ButtonScope.PerProduct, decided, buttons);
        }

        // The row where a product's own buttons go.
        private static ButtonRow Own(string code)
        {
            return new ButtonRow(code, ButtonScope.PerProduct, true, own: true);
        }

        private static NamedButton Button(string id, string glyph = null)
        {
            return new NamedButton(id, glyph);
        }
    }
}
