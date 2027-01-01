using System;
using System.Collections.Generic;

namespace mbi.window.web
{
    /// <summary>
    /// Messages between the window and its page. Each carries its name in <c>t</c> and the protocol in <c>v</c>.
    /// The page's list of the same names is in <c>app/src/host.ts</c>. A name that says nothing of its fields gets them with
    /// the task that first sends it. A change of a table has a number, and <see cref="Answer"/> gives it back.
    /// </summary>
    public static class WebMessages
    {
        /// <summary>The protocol version shared by the window and the page.</summary>
        public const int Protocol = 1;

        /// <summary>
        /// The page reports its <c>protocol</c> number. A page loaded again sends this again and has lost
        /// everything the window sent it.
        /// </summary>
        public const string Ready = "ready";

        /// <summary>The page reports an error in <c>text</c> and its location in <c>at</c>, both strings.</summary>
        public const string Failed = "failed";

        /// <summary>
        /// In the specified <c>room</c>, <c>entity</c> names what is picked in the drawing and is empty when nothing is picked. The drawing was
        /// written for <c>project</c>, and for its <c>page</c> or the side pane's <c>tab</c>; the other of the two is empty.
        /// </summary>
        public const string Picked = "picked";

        /// <summary>A button, a menu's row or a card's answer was pressed.</summary>
        public const string Press = "press";

        /// <summary>A page or a side tab was opened.</summary>
        public const string Open = "open";

        /// <summary>An edge was dragged, or moved by a key.</summary>
        public const string Drag = "drag";

        /// <summary>Move a tab into its own native window.</summary>
        public const string Detach = "detach";

        /// <summary>Show a tab in the title bar, select the page again, or return a tab to its pane.</summary>
        public const string Pin = "pin";

        /// <summary>One command for the visible catalogue page.</summary>
        public const string ItemCommand = "itemCommand";
        /// <summary>A field change or decision in the optional form before starting a project.</summary>
        public const string ProjectSetup = "projectSetup";

        /// <summary>The active catalogue page and its rows.</summary>
        public const string ItemList = "itemList";

        /// <summary>A single tab in a window with a native title bar.</summary>
        public const string Standalone = "standalone";

        /// <summary>The user chose <c>value</c> for the setting <c>id</c>, both strings. A button's value is empty.</summary>
        public const string Setting = "setting";

        /// <summary>Where the table's cursor is. The selection stays the page's: paste, clear and delete name their own cells or rows.</summary>
        public const string Select = "select";

        /// <summary>The text in the open cell, which the window has not taken yet, or that no cell is open.</summary>
        public const string Draft = "draft";

        /// <summary>A value was typed. On the new-row line it adds the row.</summary>
        public const string Typed = "typed";

        /// <summary>An option was chosen on one line of a record topic.</summary>
        public const string Switch = "switch";

        /// <summary>The page has sent any text of the open cell for this turn.</summary>
        public const string Finished = "finished";

        /// <summary>A row is to be added, as the Add button does.</summary>
        public const string Add = "add";

        /// <summary>Rows are to be deleted.</summary>
        public const string Delete = "delete";

        /// <summary>Paste at a cell, without the text: the window reads the clipboard itself, for Excel's exact numbers never reach a page.</summary>
        public const string Paste = "paste";

        /// <summary>Fill down from the first selected row or the row above.</summary>
        public const string Fill = "fill";

        /// <summary>The selected cells are to be emptied.</summary>
        public const string Clear = "clear";

        /// <summary>One step back.</summary>
        public const string Undo = "undo";

        /// <summary>One step forward again.</summary>
        public const string Redo = "redo";

        /// <summary>Another choice in the row over a drawing or a table.</summary>
        public const string Choose = "choose";

        /// <summary>The window sends a text <c>id</c>, flags <c>dark</c> and <c>contrast</c>, and an object of text <c>values</c>.</summary>
        public const string Theme = "theme";

        /// <summary>The window sends the drawing's ordered <c>parts</c>.</summary>
        public const string Drawing = "drawing";

        /// <summary>The window sends words for the page in the string <c>text</c>.</summary>
        public const string Words = "words";

        /// <summary>All that stands round the page: its pages, buttons, banners, tabs and status.</summary>
        public const string Frame = "frame";

        /// <summary>The widths of the regions, and which of them are hidden.</summary>
        public const string Widths = "widths";

        /// <summary>
        /// The settings as they are now, in ordered <c>sections</c> of rows. The flag <c>open</c> opens their card; false changes
        /// only what an open card shows.
        /// </summary>
        public const string Settings = "settings";

        /// <summary>Whether the page draws a mark beside the open row.</summary>
        public const string PageBar = "pageBar";

        /// <summary>The topics of a record and what their rows show.</summary>
        public const string Record = "record";

        /// <summary>A topic opened on the page or reached through history.</summary>
        public const string Topic = "topic";

        /// <summary>The optional picture over the tables, independent of their contents.</summary>
        public const string Sketch = "sketch";

        /// <summary>A whole table: its columns and its rows.</summary>
        public const string Table = "table";

        /// <summary>Only the rows of the table that changed, came or went.</summary>
        public const string Rows = "rows";

        /// <summary>What became of a change, by its number: every cell that changed, and the words of a refusal.</summary>
        public const string Answer = "answer";

        /// <summary>Put the cursor on a row, a cell or the new-row line, or give a table the keyboard alone.</summary>
        public const string Go = "go";

        /// <summary>A row action ended without a cell to go to.</summary>
        public const string Pressed = "pressed";

        /// <summary>What each room holds beside its drawing: choices, notes, or why there is none.</summary>
        public const string Pane = "pane";

        /// <summary>What is marked in the drawing, which is not sent again.</summary>
        public const string Marked = "marked";

        /// <summary>The state of the three buttons in the title bar.</summary>
        public const string Caption = "caption";

        /// <summary>Ask the page to finish the open cell and reply with the turn.</summary>
        public const string Finish = "finish";

        /// <summary>The open tab's complete list of issues, its check state, note and optional row to focus.</summary>
        public const string Findings = "findings";

        /// <summary>The open tab's read-only names and values.</summary>
        public const string Facts = "facts";

        /// <summary>Message names the page sends to the window.</summary>
        public static readonly IReadOnlyList<string> ToWindow = Array.AsReadOnly(new[]
        {
            Ready, Failed, Picked, Press, Open, Topic, Drag, Setting, Select,
            Draft, Typed, Switch, Add, Delete, Paste, Fill, Clear, Undo, Redo, Choose, Finished, Detach, Pin, ItemCommand, ProjectSetup
        });

        /// <summary>Message names the window sends to the page.</summary>
        public static readonly IReadOnlyList<string> ToPage = Array.AsReadOnly(new[]
        {
            Theme, Drawing, Words, Frame, Widths, Settings, Record, Topic, Table, Rows,
            Answer, Go, Pane, Marked, Caption, Finish, Findings, Facts, Pressed, Standalone, PageBar, Sketch, ItemList
        });

        /// <summary>Writes the state of the title bar buttons for the page to draw.</summary>
        public static string CaptionText(string over, bool held, bool active, bool maximized)
            => Message(Caption).Add("over", over).Add("held", held).Add("active", active).Add("maximized", maximized).ToString();

        /// <summary>Writes the theme message, keeping the supplied order of the values.</summary>
        public static string ThemeText(string id, bool dark, bool contrast, IEnumerable<KeyValuePair<string, string>> values)
        {
            if (values == null) throw new ArgumentNullException(nameof(values));
            var entries = new JsonText();
            foreach (var pair in values) entries.Add(pair.Key, pair.Value);
            return Message(Theme).Add("id", id).Add("dark", dark).Add("contrast", contrast).Add("values", entries).ToString();
        }

        /// <summary>Writes a standalone drawing for the side room.</summary>
        public static string DrawingText(string caption, string svg, string hidden = null)
            => DrawingText("side", new[] { Part(caption, svg, 0, hidden) });

        internal static JsonText Part(string caption, string svg, int height, string hidden)
            => new JsonText().Add("caption", caption).Add("svg", svg).Add("height", height).Add("hidden", hidden ?? "");

        internal static string DrawingText(string room, IEnumerable<JsonText> parts)
            => Message(Drawing).Add("room", room).Add("parts", parts).ToString();

        /// <summary>Writes the complete words message.</summary>
        public static string WordsText(string text) => Message(Words).Add("text", text).ToString();

        /// <summary>A message with its name and the protocol. A lane adds its own fields, in a class of its own.</summary>
        internal static JsonText Message(string name) => new JsonText().Add("t", name).Add("v", Protocol);
    }
}
