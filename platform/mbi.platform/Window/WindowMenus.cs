using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using mbi.window.core;
using ButtonState = mbi.window.core.ButtonState;

namespace mbi.platform.window
{
    /// <summary>
    /// Every menu of the window's chrome (top row, sidebar, side pane, empty state), made one way (#964): a native
    /// <see cref="ContextMenuStrip"/> drawn by <see cref="WindowRenderer"/> with <see cref="MenuColours"/>, the popover
    /// fill edged in the window's border with the pack's hover and press (Supabase DropdownMenu; part 3's choice menu,
    /// #940). Each item is a place, drawn by <see cref="SlotLook"/>: its glyph, its words, and inactive with its reason
    /// where its use is not decided (#262).
    /// G4 opens from B2, G1 from A2.1's ⌄, and A2.5's ⋯ More lists the open page's other actions (#526); part 4's G5 and
    /// G6 (<see cref="PaneMenus"/>) and C's choice menu (<see cref="EmptyState"/>) are made here too. W-S6 part 5, #961. The
    /// table's row menu (<c>TableEditor</c>) is still built apart, and moves onto this builder in #1025.
    /// </summary>
    internal static class WindowMenus
    {
        /// <summary>A new menu in the window's menu look, named for screen readers.</summary>
        /// <param name="name">The menu's accessible name.</param>
        /// <param name="theme">The colours.</param>
        /// <param name="colours">The page's colours, whose popover fills the menu.</param>
        /// <param name="dpi">The DPI the menu draws at, read when it draws.</param>
        public static ContextMenuStrip New(string name, WindowTheme theme, PageColours colours, Func<int> dpi) => new ContextMenuStrip
        {
            AccessibleName = name,
            ShowItemToolTips = true,
            BackColor = colours.Popover,
            ForeColor = theme.Foreground,
            Renderer = new WindowRenderer(theme, dpi, new MenuColours(theme, colours)),
        };

        /// <summary>
        /// G4, the account menu, as the study groups it (oxygen#7, buttons.md, rows G4): who is signed in, a muted line and
        /// not a command (G4.1); Settings to Send feedback (G4.2 to G4.6); the product's own (G4.9); then Log out alone
        /// (G4.10). Help opens a submenu whose items are not named yet, so its sign shows and it stays inactive.
        /// </summary>
        /// <param name="g4">The window's part G4.</param>
        /// <param name="who">Who is signed in, as B2 shows it; null or empty draws no line.</param>
        /// <param name="theme">The colours.</param>
        /// <param name="dpi">The window's DPI.</param>
        /// <param name="images">Where the menu's icons go, for the caller to free with the menu.</param>
        public static ContextMenuStrip Account(ButtonPart g4, string who, WindowTheme theme, int dpi, List<Image> images)
        {
            ContextMenuStrip menu = New("Account", theme, theme.Page, () => dpi);
            if (!string.IsNullOrEmpty(who))
            {
                menu.Items.Add(Line(who, WindowButtons.AccountLineName, theme));
                menu.Items.Add(new ToolStripSeparator());
            }
            AddGrouped(menu, g4, theme, dpi, images);
            return menu;
        }

        /// <summary>
        /// G1, the page's menu under A2.1's ⌄, grouped by its rows (oxygen#7, buttons.md, rows G1): the product's own
        /// (G1.2), Share and Export (G1.3), Pin to Duplicate (G1.4), Add to project to Give feedback (G1.5), then Delete
        /// alone (G1.6), in the pack's destructive colour while a product gives it an action. G1.1, the muted line that says
        /// when the page's data was read, waits on a product that gives that time (#961).
        /// </summary>
        /// <param name="g1">The window's part G1.</param>
        /// <param name="theme">The colours.</param>
        /// <param name="dpi">The window's DPI.</param>
        /// <param name="images">Where the menu's icons go, for the caller to free with the menu.</param>
        public static ContextMenuStrip Title(ButtonPart g1, WindowTheme theme, int dpi, List<Image> images)
        {
            ContextMenuStrip menu = New("Page menu", theme, theme.Page, () => dpi);
            AddGrouped(menu, g1, theme, dpi, images);
            return menu;
        }

        /// <summary>A2.5's ⋯ More: the open page's actions other than its main one, in its order (<see cref="PageOpener.MorePlaces"/>).</summary>
        /// <param name="places">The places ⋯ More lists.</param>
        /// <param name="theme">The colours.</param>
        /// <param name="dpi">The window's DPI.</param>
        /// <param name="images">Where the menu's icons go, for the caller to free with the menu.</param>
        public static ContextMenuStrip More(IReadOnlyList<ButtonSlot> places, WindowTheme theme, int dpi, List<Image> images)
        {
            if (places == null) throw new ArgumentNullException(nameof(places));
            ContextMenuStrip menu = New(WindowWords.Of(WindowButtons.MoreId), theme, theme.Page, () => dpi);
            foreach (ButtonSlot slot in places) menu.Items.Add(Item(slot, slot.Label ?? WindowWords.Of(slot.Id), theme, dpi, images));
            return menu;
        }

        /// <summary>
        /// A place's menu item: its words, its glyph in its state's colour where it names one Lucide holds, else its words
        /// alone (a product's own item may name no glyph), its state and reason, and a press that presses the place.
        /// </summary>
        public static ToolStripMenuItem Item(ButtonSlot slot, string words, WindowTheme theme, int dpi, List<Image> images)
        {
            var item = new ToolStripMenuItem(words) { Name = slot.Id };
            if (slot.Glyph != null && LucideIcons.Has(slot.Glyph)) images.Add(SlotLook.Put(item, slot, words, theme, dpi));
            else SlotLook.PutState(item, slot, words);
            item.Text = words;
            ButtonSlot pressed = slot;
            item.Click += (s, e) => SlotPress.Press((ToolStripItem)s, pressed);
            return item;
        }

        // A part's places in their groups, a line between two groups: G1's rows are its groups; G4's Settings to Send
        // feedback are one (G4.2 to G4.6), then the product's own (G4.9), then Log out (G4.10). A place is known by its row,
        // not its id, since a product's action put in a place gives it the action's id. A row the part does not draw (G1.1,
        // G4.1: lines, not places) adds nothing.
        private static void AddGrouped(ContextMenuStrip menu, ButtonPart part, WindowTheme theme, int dpi, List<Image> images)
        {
            var rowOf = new Dictionary<ButtonSlot, string>();
            string ownRow = null;
            foreach (ButtonRow row in part.Rows)
            {
                if (row.Own) ownRow = row.Code;
                for (int i = 0; i < row.Buttons.Count; i++) rowOf[part.PlaceOf(row, i)] = row.Code;
            }
            string group = null;
            foreach (ButtonSlot slot in part.Places)
            {
                if (slot.State == ButtonState.Hidden || slot.State == ButtonState.LeftOut) continue;
                string row;
                if (!rowOf.TryGetValue(slot, out row)) row = ownRow;
                string groupOf = GroupOf(row);
                if (group != null && groupOf != group) menu.Items.Add(new ToolStripSeparator());
                group = groupOf;
                ToolStripMenuItem item = Item(slot, slot.Label ?? WindowWords.Of(slot.Id), theme, dpi, images);
                // Delete takes the pack's destructive colour while it can act; inactive, it is greyed like every other item.
                if (row == "G1.6") item.Tag = WindowRenderer.Destructive;
                // Help, Add to project and Details open submenus whose items are not named yet: the submenu's sign shows
                // (buttons.md, rows G1 and G4).
                if (slot.Id == WindowButtons.HelpId || slot.Id == WindowButtons.AddToProjectId || slot.Id == "g1.details")
                    item.DropDownItems.Add(new ToolStripMenuItem(WindowWords.NotDecided) { Enabled = false });
                menu.Items.Add(item);
            }
        }

        // The study's groups (oxygen#7, buttons.md): a row is its own group, but for G4's first five.
        private static string GroupOf(string row)
        {
            switch (row)
            {
                case "G4.2": case "G4.3": case "G4.4": case "G4.5": case "G4.6": return "G4.2-6";
                default: return row;
            }
        }

        // A menu's line that is not a command: muted, read as text (WindowRenderer mutes a label in a drop-down).
        private static ToolStripLabel Line(string words, string name, WindowTheme theme) =>
            new ToolStripLabel(words) { Name = name, ForeColor = theme.MutedForeground, AccessibleRole = AccessibleRole.StaticText };
    }

    /// <summary>
    /// A window menu's fills: the popover, edged in the window's border, the pack's accent over the popover for hover, press
    /// and check (#968; Supabase DropdownMenu). The item the keyboard or the pointer is on is ringed in the theme's focus
    /// colour: the hover fill alone measures 1.10:1 in Clay light and 1.20:1 in Clay dark on the popover, and a ring at 3:1
    /// shows which item is current (#968, WCAG 2.2 1.4.11 and 2.4.7). Moved here from <c>PageArea.cs</c> (#964).
    /// </summary>
    internal sealed class MenuColours : ProfessionalColorTable
    {
        private readonly WindowTheme _t;
        private readonly PageColours _c;

        internal MenuColours(WindowTheme theme, PageColours colours)
        {
            _t = theme;
            _c = colours;
            UseSystemColors = false;
        }

        public override Color ToolStripDropDownBackground => _c.Popover;
        public override Color MenuBorder => _t.Border;
        public override Color MenuItemBorder => _t.Focus;
        public override Color MenuItemSelected => _c.PopoverHover;
        public override Color MenuItemSelectedGradientBegin => _c.PopoverHover;
        public override Color MenuItemSelectedGradientEnd => _c.PopoverHover;
        public override Color MenuItemPressedGradientBegin => _c.PopoverHover;
        public override Color MenuItemPressedGradientMiddle => _c.PopoverHover;
        public override Color MenuItemPressedGradientEnd => _c.PopoverHover;
        // A checked item (G5's open tab, G6's place and Expand; W-S6 part 4, #900): the menu's hover and press fill, the accent
        // over the popover (#968), not Windows' blue.
        public override Color CheckBackground => _c.PopoverHover;
        public override Color CheckSelectedBackground => _c.PopoverHover;
        public override Color CheckPressedBackground => _c.PopoverHover;
        public override Color ButtonSelectedBorder => _c.PopoverHover;
        public override Color ImageMarginGradientBegin => _c.Popover;
        public override Color ImageMarginGradientMiddle => _c.Popover;
        public override Color ImageMarginGradientEnd => _c.Popover;
    }
}
