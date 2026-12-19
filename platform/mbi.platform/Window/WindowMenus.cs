using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using mbi.window.core;

namespace mbi.platform.window
{
    /// <summary>
    /// MOCK (W-S6 part 5 stage 4, #961; never merges). The window's G menus, made one way: a native
    /// <see cref="ContextMenuStrip"/> drawn by <see cref="WindowRenderer"/> with part 3's <see cref="MenuColours"/> (popover
    /// fill, the window's border, the pack's hover), each item a place drawn by <see cref="SlotLook"/>: its glyph, and
    /// inactive with its reason where its use is not decided (#262). G4 opens from B2, G1 from A2.1's ⌄, and A2.5's ⋯ More
    /// lists the page's other actions (#526).
    /// </summary>
    internal static class WindowMenus
    {
        /// <summary>The window's shortcut for Settings, Claude's (oxygen buttons.md, G4.2).</summary>
        internal const string SettingsKeys = "Ctrl+,";

        /// <summary>G4, the account menu: who is signed in, then the part's places in the study's groups.</summary>
        public static ContextMenuStrip Account(ButtonPart g4, string who, WindowTheme theme, int dpi, Font font, List<Image> images)
        {
            ContextMenuStrip menu = New("Account", theme, dpi, font);
            if (!string.IsNullOrEmpty(who)) menu.Items.Add(Line(who, "g4.who", theme));
            menu.Items.Add(new ToolStripSeparator());
            bool lastOwn = false;
            foreach (ButtonSlot slot in g4.Places)
            {
                // The study's groups: Settings to Send feedback; Upgrade plan and Get apps; the product's own; Log out.
                bool own = slot.Label != null;
                if (slot.Id == "g4.upgrade" || slot.Id == "g4.log-out" || (own && !lastOwn)) menu.Items.Add(new ToolStripSeparator());
                lastOwn = own;
                ToolStripMenuItem item = Slot(slot, theme, dpi, images);
                if (slot.Id == "g4.settings") item.ShortcutKeyDisplayString = SettingsKeys;
                // Help opens a submenu whose items are not decided: its sign shows, and it opens nothing.
                if (slot.Id == "g4.help") item.DropDownItems.Add(new ToolStripMenuItem(WindowWords.NotDecided) { Enabled = false });
                menu.Items.Add(item);
            }
            return menu;
        }

        /// <summary>
        /// G1, the title menu: a muted line where the page says when its data was read, then the part's places, Delete last
        /// and alone, in the pack's destructive colour.
        /// </summary>
        public static ContextMenuStrip Title(ButtonPart g1, string updated, WindowTheme theme, int dpi, Font font, List<Image> images)
        {
            ContextMenuStrip menu = New("Page", theme, dpi, font);
            if (!string.IsNullOrEmpty(updated))
            {
                menu.Items.Add(Line(updated, "g1.updated", theme));
                menu.Items.Add(new ToolStripSeparator());
            }
            string group = null;
            foreach (ButtonSlot slot in g1.Places)
            {
                string row = slot.Label != null ? "G1.2" : RowOf(slot.Id);
                if (group != null && row != group) menu.Items.Add(new ToolStripSeparator());
                group = row;
                ToolStripMenuItem item = Slot(slot, theme, dpi, images);
                // Delete takes the pack's destructive colour while it is active; inactive, Windows greys it like every other
                // (round 1, SHOULD 14: the sheet now says so).
                if (slot.Id == "g1.delete") item.ForeColor = theme.Page.StopText;
                if (slot.Id == "g1.add-to-project" || slot.Id == "g1.details")
                    item.DropDownItems.Add(new ToolStripMenuItem(WindowWords.NotDecided) { Enabled = false });
                menu.Items.Add(item);
            }
            return menu;
        }

        /// <summary>A2.5's ⋯ More: the page's actions other than its main one, in its order (PageOpener.MorePlaces).</summary>
        public static ContextMenuStrip More(IReadOnlyList<ButtonSlot> places, WindowTheme theme, int dpi, Font font, List<Image> images)
        {
            ContextMenuStrip menu = New("More actions", theme, dpi, font);
            foreach (ButtonSlot slot in places) menu.Items.Add(Slot(slot, theme, dpi, images));
            return menu;
        }

        private static string RowOf(string id)
        {
            switch (id)
            {
                case "g1.share": case "g1.export": case "g1.open-in-web": return "G1.3";
                case "g1.pin": case "g1.install-as-app": case "g1.rename": case "g1.duplicate": return "G1.4";
                case "g1.delete": return "G1.6";
                default: return "G1.5";
            }
        }

        private static ToolStripLabel Line(string words, string name, WindowTheme theme) =>
            new ToolStripLabel(words) { Name = name, ForeColor = theme.MutedForeground, AccessibleRole = AccessibleRole.StaticText };

        private static ContextMenuStrip New(string name, WindowTheme theme, int dpi, Font font) => new ContextMenuStrip
        {
            AccessibleName = name,
            ShowItemToolTips = true,
            Font = font,
            // A contrast theme keeps Windows' own menu colours (profile §3).
            Renderer = theme.IsContrast ? (ToolStripRenderer)new ToolStripProfessionalRenderer(new ProfessionalColorTable { UseSystemColors = true })
                : new WindowRenderer(theme, () => dpi, new MenuColours(theme, theme.Page)),
        };

        private static ToolStripMenuItem Slot(ButtonSlot slot, WindowTheme theme, int dpi, List<Image> images)
        {
            string words = slot.Label ?? WindowWords.Of(slot.Id);
            var item = new ToolStripMenuItem(words) { Name = slot.Id };
            // A product's own item may name no glyph: it is drawn with its words only.
            if (slot.Glyph != null && LucideIcons.Has(slot.Glyph)) images.Add(SlotLook.Put(item, slot, words, theme, dpi));
            else SlotLook.PutState(item, slot, words);
            item.DisplayStyle = ToolStripItemDisplayStyle.ImageAndText;
            item.Text = words;
            ButtonSlot pressed = slot;
            item.Click += (s, e) => pressed.Press();
            return item;
        }
    }
}
