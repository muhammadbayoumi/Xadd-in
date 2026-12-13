using System;
using System.Collections.Generic;

namespace mbi.window.core
{
    /// <summary>
    /// The window's own buttons as data: the list the owner accepted on 2026-12-12 (#267, issuecomment-7645586986), with
    /// the row the owner added the same day for a product's own in the account menu (issuecomment-7651630187). It stands
    /// as the table does: 80 rows, 38 fixed and 42 per product, 45 whose use is decided and 35 that wait. The core holds
    /// this one copy of it, so a change to it is the owner's, and the tests hold it to the table.
    /// <para>
    /// The table's columns are here row by row: the row, its scope and its state, and the id of its button where it is one.
    /// What else a row may be, <see cref="ButtonRow"/> says. The glyphs are the study's (muhammadbayoumi/oxygen#7,
    /// drafts/mbi-window/parts/buttons.md), where the study gives the row one.
    /// </para>
    /// </summary>
    public static class WindowButtons
    {
        private static readonly ButtonRow[] List =
        {
            Fixed("A1.1", decided: false, id: "a1.menu", glyph: "menu"),
            Fixed("A1.2", decided: true, id: "a1.sidebar-toggle", glyph: "panel-left"),
            Fixed("A1.3", decided: true, id: NavigationButtons.BackId, glyph: "chevron-left"),
            Fixed("A1.4", decided: true, id: NavigationButtons.ForwardId, glyph: "chevron-right"),
            PerProduct("A1.5", decided: false, id: "a1.mode-switch"),
            Fixed("A2.1", decided: true, id: "a2.title", glyph: "chevron-down"),
            PerProduct("A2.2", decided: true, id: "a2.main"),
            PerProduct("A2.3", decided: false, id: "a2.share", glyph: "upload"),
            Fixed("A2.4", decided: true, id: "a2.activity-toggle", glyph: "list"),
            // Minimize, maximize or restore, close: three buttons, and Windows' own.
            Fixed("A3.1", decided: true),
            PerProduct("B1a.1", decided: false, id: "b1a.new", glyph: "plus"),
            PerProduct("B1a.2", decided: false, id: "b1a.search", glyph: "search"),
            PerProduct("B1a.3", decided: false, id: "b1a.projects", glyph: "archive"),
            PerProduct("B1a.4", decided: false, id: "b1a.artifacts", glyph: "layers-2"),
            PerProduct("B1a.5", decided: false, id: "b1a.plugins", glyph: "unplug"),
            Fixed("B1a.6", decided: true, id: "b1a.more", glyph: "ellipsis"),
            // One fold button for each group, then the groups and their items' children and signs.
            Fixed("B1b.1", decided: true),
            PerProduct("B1b.2", decided: true),
            PerProduct("B1b.3", decided: true),
            Fixed("B2.1", decided: true, id: "b2.account", glyph: "chevron-down"),
            // The tabs, one for each open tab, and a chevron beside some kinds of tab.
            Fixed("D1.1", decided: true),
            PerProduct("D1.2", decided: false),
            Fixed("D1.3", decided: true, id: "d1.open-tab", glyph: "plus"),
            Fixed("D1.4", decided: false, id: "d1.move", glyph: "maximize-2"),
            Fixed("D1.5", decided: true, id: "d1.side-pane-toggle", glyph: "panel-right"),
            PerProduct("D2.1", decided: true, id: "d2.title", glyph: "chevron-down"),
            Own("D2.2"),
            // One row for each running job, with its Cancel and what it made.
            PerProduct("D5.1", decided: true),
            Fixed("D5.2", decided: true),
            PerProduct("D5.3", decided: true),
            PerProduct("E1.1", decided: true, id: "e1.retry", glyph: "rotate-cw"),
            // Look, theme, direction: text for now, as the study says.
            Fixed("E2.1", decided: true),
            Own("E2.2"),
            Fixed("F1.1", decided: true, id: "f1.close", glyph: "x"),
            Fixed("F2.1", decided: true, id: "f2.search", glyph: "search"),
            PerProduct("F2.2", decided: false),
            Fixed("F2.3", decided: true, id: "f2.appearance", glyph: "palette"),
            Fixed("F2.4", decided: true),
            PerProduct("F2.5", decided: false),
            Own("F2.6"),
            PerProduct("F2.7", decided: false),
            Fixed("F2.8", decided: true, id: "f2.window", glyph: "app-window"),
            Fixed("F2.9", decided: true, id: "f2.about", glyph: "info"),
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
            PerProduct("G1.3", decided: false),
            PerProduct("G1.4", decided: false),
            PerProduct("G1.5", decided: false),
            PerProduct("G1.6", decided: false, id: "g1.delete", glyph: "trash-2"),
            Fixed("G2.1", decided: true, id: "g2.cancel"),
            PerProduct("G2.2", decided: true, id: "g2.action"),
            // Who is signed in: a line, not a button.
            PerProduct("G4.1", decided: true),
            Fixed("G4.2", decided: true, id: "g4.settings", glyph: "settings"),
            PerProduct("G4.3", decided: false, id: "g4.usage", glyph: "gauge"),
            Fixed("G4.4", decided: true, id: "g4.language", glyph: "globe"),
            Fixed("G4.5", decided: false, id: "g4.help"),
            PerProduct("G4.6", decided: false, id: "g4.feedback", glyph: "message-circle"),
            PerProduct("G4.7", decided: false, id: "g4.upgrade", glyph: "circle-arrow-up"),
            PerProduct("G4.8", decided: false, id: "g4.get-apps", glyph: "monitor-smartphone"),
            Own("G4.9"),
            PerProduct("G4.10", decided: false, id: "g4.log-out", glyph: "log-out"),
            Own("G5.1"),
            PerProduct("G5.2", decided: false, id: "g5.changes", glyph: "diff"),
            PerProduct("G5.3", decided: false, id: "g5.browser", glyph: "globe"),
            PerProduct("G5.4", decided: false, id: "g5.files", glyph: "folder"),
            PerProduct("G5.5", decided: false, id: "g5.terminal", glyph: "terminal"),
            PerProduct("G5.6", decided: false, id: "g5.side-chat", glyph: "messages-square"),
            PerProduct("G5.7", decided: false, id: "g5.artifacts", glyph: "layers-2"),
            Fixed("G6.1", decided: false),
            Fixed("G6.2", decided: false, id: "g6.expand", glyph: "maximize-2"),
            Fixed("G6.3", decided: false, id: "g6.new-window", glyph: "app-window"),
            // File, Edit, View, Go, Help: five items, each opening a submenu.
            Fixed("G7.1", decided: false),
        };

        static WindowButtons()
        {
            Rows = Array.AsReadOnly(List);

            // The parts of the window that hold buttons, each where the list first names it.
            var parts = new List<string>();
            foreach (ButtonRow row in List)
                if (!parts.Contains(row.Part))
                    parts.Add(row.Part);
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

        // The table's columns, in its order: the row, its state, and its button's id and glyph.
        private static ButtonRow Fixed(string code, bool decided, string id = null, string glyph = null)
        {
            return new ButtonRow(code, ButtonScope.Fixed, decided, id, glyph);
        }

        private static ButtonRow PerProduct(string code, bool decided, string id = null, string glyph = null)
        {
            return new ButtonRow(code, ButtonScope.PerProduct, decided, id, glyph);
        }

        // The row where a product's own buttons go.
        private static ButtonRow Own(string code)
        {
            return new ButtonRow(code, ButtonScope.PerProduct, true, own: true);
        }
    }
}
