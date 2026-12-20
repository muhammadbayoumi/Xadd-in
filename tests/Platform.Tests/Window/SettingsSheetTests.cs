using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using mbi.platform.designsystem;
using mbi.platform.hosting;
using mbi.platform.window;
using mbi.window.core;
using Oxygen.Tokens;
using Xunit;

namespace Platform.Tests.Window
{
    /// <summary>
    /// F's frame (W-S6 part 5b, #1043): the sheet, named Settings, that never shows itself; its header F1 with the title
    /// and × (F1.1); the empty F2 and F3; where Place puts it; its colours in each theme; and closing once, whichever way.
    /// No window is shown: a sheet's handle is made, and nothing is drawn on screen.
    /// </summary>
    public class SettingsSheetTests
    {
        private const int WM_KEYDOWN = 0x0100;

        /// <summary>
        /// Each placement: the DPI, the window below its top row, and the sheet's bounds. The two at 96 DPI pin the rule in
        /// typed pixels; the one at 144 DPI is written from the constants and DpiScale, and Windows' largest window.
        /// </summary>
        public static readonly TheoryData<int, Rectangle, Rectangle> Placements = Placed();

        private static TheoryData<int, Rectangle, Rectangle> Placed()
        {
            var data = new TheoryData<int, Rectangle, Rectangle>
            {
                // 1,100 wide: the width is capped at MostWidth, as 1,100 less two SideInsets leaves 1,036.
                { 96, new Rectangle(100, 145, 1100, 555), new Rectangle(137, 190, 1026, 465) },
                // 700 wide: the width is what the two SideInsets leave, 636.
                { 96, new Rectangle(100, 145, 700, 435), new Rectangle(132, 190, 636, 345) },
            };
            const int dpi = 144;
            int width = Math.Min(DpiScale.ToPixels(SettingsSheet.MostWidth, dpi),
                1700 - 2 * DpiScale.ToPixels(SettingsSheet.SideInset, dpi));
            int height = 800 - 2 * DpiScale.ToPixels(SettingsSheet.Inset, dpi);
            // 1,700 wide: the width is capped at MostWidth, 1,539. WinForms gives a form no more than
            // SystemInformation.MaxWindowTrackSize, Windows' largest window (measured here: 1,300), so where that is narrower
            // the sheet is that wide; its place is still the rule's.
            int widest = Math.Min(width, SystemInformation.MaxWindowTrackSize.Width);
            data.Add(dpi, new Rectangle(100, 145, 1700, 800),
                new Rectangle(100 + (1700 - width) / 2, 145 + (800 - height) / 2, widest, height));
            return data;
        }

        private static WindowTheme Theme(string pack)
        {
            switch (pack)
            {
                case "clay.dark": return WindowTheme.From(PackRegistry.ClayDark);
                case "supabase.light": return WindowTheme.From(PackRegistry.SupabaseLight);
                case "supabase.dark": return WindowTheme.From(PackRegistry.SupabaseDark);
                case "contrast": return WindowTheme.Contrast();
                default: return WindowTheme.From(PackRegistry.ClayLight);
            }
        }

        /// <summary>A sheet in Clay light unless said, its handle made, never shown.</summary>
        private static SettingsSheet Sheet(WindowTheme theme = null, int dpi = 96, string section = null)
        {
            var sheet = new SettingsSheet(theme ?? Theme("clay.light"), dpi, section);
            IntPtr unused = sheet.Handle;
            return sheet;
        }

        private static Control Header(SettingsSheet sheet) => sheet.Controls["F1"];

        private static ToolStrip CloseStrip(SettingsSheet sheet) => (ToolStrip)Header(sheet).Controls["F1.close"];

        private static Label Title(SettingsSheet sheet) => (Label)Header(sheet).Controls["f1.title"];

        /// <summary>Whether the sheet takes the key as Windows hands it a key down: ProcessCmdKey, then ProcessDialogKey.</summary>
        private static bool Handed(SettingsSheet sheet, Keys key)
        {
            Message m = Message.Create(sheet.Handle, WM_KEYDOWN, (IntPtr)key, IntPtr.Zero);
            return sheet.PreProcessMessage(ref m);
        }

        [Fact]
        public void The_sheet_is_named_Settings_and_does_not_show_itself()
        {
            using (SettingsSheet sheet = Sheet())
            {
                string name = WindowWords.Of(WindowButtons.SettingsId);
                Assert.Equal("Settings", name);
                Assert.Equal(name, sheet.Text);
                Assert.Equal(name, sheet.AccessibleName);
                Assert.Equal(name, Title(sheet).Text);
                Assert.False(sheet.Visible);
                Assert.False(sheet.ShowInTaskbar);
                Assert.Equal(FormBorderStyle.None, sheet.FormBorderStyle);
                Assert.Equal(FormStartPosition.Manual, sheet.StartPosition);
            }
        }

        [Fact]
        public void The_open_section_is_the_one_asked_for_else_Appearance()
        {
            using (SettingsSheet asked = Sheet(section: "f2.language"))
            using (SettingsSheet none = Sheet())
            {
                Assert.Equal("f2.language", asked.OpenSection);
                Assert.Equal("f2.appearance", none.OpenSection);
            }
        }

        [Fact]
        public void The_close_button_is_F1_1_s_place()
        {
            using (SettingsSheet sheet = Sheet())
            {
                ToolStrip strip = CloseStrip(sheet);
                ToolStripItem close = Assert.Single(strip.Items.Cast<ToolStripItem>());
                Assert.Equal("f1.close", close.Name);
                Assert.True(close.Enabled);
                Assert.NotNull(close.Image);
                Assert.Equal(WindowWords.Of("f1.close"), close.AccessibleName);
                Assert.Equal("Close", close.AccessibleName);
                Assert.Equal(WindowWords.CloseSettingsTip, close.ToolTipText);
                // Claude's top-bar icon buttons are 28 square (TopRow's ItemSize), and the strip shows the tooltip.
                Assert.Equal(new Size(28, 28), close.Size);
                Assert.True(strip.ShowItemToolTips);
            }
        }

        // F1 is 44 in Claude's parts study (oxygen build_parts_page.py:43-44).
        [Theory]
        [InlineData(96)]
        [InlineData(144)]
        public void The_header_is_44_scaled(int dpi)
        {
            using (SettingsSheet sheet = Sheet(dpi: dpi))
                Assert.Equal(DpiScale.ToPixels(SettingsSheet.HeaderHeight, dpi), Header(sheet).Height);
        }

        // F2's width, the x's 28 and the title's 16 scale with the DPI too (gate of #1135, tests SHOULD-3).
        [Theory]
        [InlineData(96)]
        [InlineData(144)]
        public void F2_the_close_button_and_the_title_scale(int dpi)
        {
            using (SettingsSheet sheet = Sheet(dpi: dpi))
            {
                Assert.Equal(DpiScale.ToPixels(SettingsSheet.NavWidth, dpi), sheet.Sections.Width);
                int side = DpiScale.ToPixels(28, dpi);
                Assert.Equal(new Size(side, side), CloseStrip(sheet).Items["f1.close"].Size);
                Assert.Equal(GraphicsUnit.Pixel, Title(sheet).Font.Unit);
                Assert.Equal(DpiScale.ToPixels(16, dpi), Title(sheet).Font.Size);
            }
        }

        [Theory]
        [MemberData(nameof(Placements))]
        public void Place_centres_the_sheet_inside_its_insets(int dpi, Rectangle under, Rectangle expected)
        {
            using (SettingsSheet sheet = Sheet(dpi: dpi))
            {
                Assert.True(sheet.Place(under));
                Assert.Equal(expected, sheet.Bounds);
            }
        }

        [Fact]
        public void Place_says_whether_the_size_changed()
        {
            using (SettingsSheet sheet = Sheet())
            {
                Assert.True(sheet.Place(new Rectangle(100, 145, 1100, 555)));
                Rectangle before = sheet.Bounds;
                // The same size at another place: only the place moved.
                Assert.False(sheet.Place(new Rectangle(300, 345, 1100, 555)));
                Assert.Equal(before.Size, sheet.Size);
                Assert.NotEqual(before.Location, sheet.Location);
                // Another size: the width, then the height alone (gate of #1135, tests SHOULD-1).
                Assert.True(sheet.Place(new Rectangle(300, 345, 700, 555)));
                Assert.True(sheet.Place(new Rectangle(300, 345, 700, 600)));
            }
        }

        // Windows may give the form another size than the one asked (a tiny one grows to 2 x 2 here; a wide one is capped at
        // its largest window): the same place twice is still no change of size (gate of #1135, code quality SHOULD-1).
        [Fact]
        public void Place_twice_at_a_size_Windows_does_not_give_is_no_change()
        {
            using (SettingsSheet sheet = Sheet())
            {
                var tiny = new Rectangle(0, 0, 10, 10);
                Assert.True(sheet.Place(tiny));
                Assert.False(sheet.Place(tiny));
                Assert.False(sheet.Place(new Rectangle(40, 40, 10, 10)));
            }
        }

        [Fact]
        public void F2_is_220_wide_and_F3_fills_the_rest()
        {
            using (SettingsSheet sheet = Sheet())
            {
                sheet.Place(new Rectangle(0, 0, 1100, 555));
                sheet.PerformLayout();
                Control header = Header(sheet);
                Assert.Equal(DpiScale.ToPixels(SettingsSheet.NavWidth, 96), sheet.Sections.Width);
                Assert.Equal(header.Bottom, sheet.Sections.Top);
                Assert.Equal(sheet.Sections.Right, sheet.Body.Left);
                // F1 on top, F2 at the left under it, F3 filling the rest, inside the room kept for the 1-px edge.
                Assert.Equal(new Padding(1), sheet.Padding);
                Assert.Equal(DockStyle.Top, header.Dock);
                Assert.Equal(DockStyle.Left, sheet.Sections.Dock);
                Assert.Equal(DockStyle.Fill, sheet.Body.Dock);
                Assert.Equal(new Point(1, 1), header.Location);
                Assert.Equal(sheet.ClientSize.Width - 1, header.Right);
                Assert.Equal(sheet.ClientSize.Height - 1, sheet.Sections.Bottom);
                Assert.Equal(sheet.ClientSize.Height - 1, sheet.Body.Bottom);
                Assert.Equal(sheet.ClientSize.Width - 1, sheet.Body.Right);
                Assert.True(sheet.Body.AutoScroll);
                // Search and the sections, then the rows, then ×.
                Assert.Equal(0, sheet.Sections.TabIndex);
                Assert.Equal(1, sheet.Body.TabIndex);
                Assert.Equal(2, header.TabIndex);
                Assert.True(CloseStrip(sheet).TabStop);
            }
        }

        [Fact]
        public void Esc_dismisses_once_and_other_keys_pass()
        {
            using (SettingsSheet sheet = Sheet())
            {
                int raised = 0;
                sheet.Dismissed += (s, e) => raised++;
                Assert.True(sheet.Key(Keys.Escape));
                Assert.Equal(1, raised);
                Assert.False(sheet.Key(Keys.A));
                Assert.True(sheet.Key(Keys.Escape));
                Assert.Equal(1, raised);
            }
        }

        // ProcessDialogKey asks Key first, as WindowRoot's ProcessCmdKey asks its Key.
        [Fact]
        public void Esc_as_Windows_hands_it_is_taken_and_a_letter_passes()
        {
            using (SettingsSheet sheet = Sheet())
            {
                int raised = 0;
                sheet.Dismissed += (s, e) => raised++;
                Assert.False(Handed(sheet, Keys.A));
                Assert.Equal(0, raised);
                Assert.True(Handed(sheet, Keys.Escape));
                Assert.Equal(1, raised);
            }
        }

        [Fact]
        public void The_close_button_dismisses()
        {
            using (SettingsSheet sheet = Sheet())
            {
                int raised = 0;
                sheet.Dismissed += (s, e) => raised++;
                CloseStrip(sheet).Items["f1.close"].PerformClick();
                Assert.Equal(1, raised);
                // Dismiss raised it first, then closed the sheet.
                Assert.True(sheet.IsDisposed);
            }
        }

        [Fact]
        public void Dismiss_twice_raises_once()
        {
            using (SettingsSheet sheet = Sheet())
            {
                int raised = 0;
                sheet.Dismissed += (s, e) => raised++;
                sheet.Dismiss();
                sheet.Dismiss();
                Assert.Equal(1, raised);
                Assert.True(sheet.IsDisposed);
            }
        }

        // Closed another way than Dismiss, as Alt+F4 and Windows' close do: WM_CLOSE reaches OnFormClosed.
        [Fact]
        public void A_close_that_is_not_Dismiss_raises_Dismissed_once()
        {
            using (SettingsSheet sheet = Sheet())
            {
                int raised = 0;
                sheet.Dismissed += (s, e) => raised++;
                sheet.Close();
                Assert.Equal(1, raised);
                sheet.Dismiss();
                Assert.Equal(1, raised);
            }
        }

        [Fact]
        public void The_sheet_refuses_no_theme()
        {
            Assert.Throws<ArgumentNullException>(() => new SettingsSheet(null, 96, null));
            using (SettingsSheet sheet = Sheet())
                Assert.Throws<ArgumentNullException>(() => sheet.ApplyTheme(null));
        }

        [Theory]
        [InlineData("clay.light")]
        [InlineData("clay.dark")]
        [InlineData("supabase.light")]
        [InlineData("supabase.dark")]
        [InlineData("contrast")]
        public void Each_theme_colours_the_sheet(string pack)
        {
            WindowTheme theme = Theme(pack);
            using (SettingsSheet sheet = Sheet())
            {
                sheet.ApplyTheme(theme);
                Control[] parts = { sheet, Header(sheet), sheet.Sections, sheet.Body, CloseStrip(sheet) };
                Assert.All(parts, part => Assert.Equal(theme.Background, part.BackColor));
                Assert.All(parts, part => Assert.Equal(theme.Foreground, part.ForeColor));
                Assert.Equal(theme.Foreground, Title(sheet).ForeColor);
                // The title is text (WCAG 2.2, 1.4.3).
                Assert.True(PackColours.ContrastRatio(theme.Foreground, theme.Background) >= 4.5, "the title's words on the sheet");
            }
        }

        [Fact]
        public void A_new_theme_draws_the_close_button_again()
        {
            using (SettingsSheet sheet = Sheet())
            {
                ToolStrip strip = CloseStrip(sheet);
                ToolStripItem close = strip.Items["f1.close"];
                Image before = close.Image;
                // The strip draws with the window's renderer, made again for the new theme (gate of #1135, tests SHOULD-2).
                ToolStripRenderer renderer = Assert.IsType<WindowRenderer>(strip.Renderer);
                sheet.ApplyTheme(Theme("clay.dark"));
                Assert.IsType<WindowRenderer>(strip.Renderer);
                Assert.NotSame(renderer, strip.Renderer);
                Assert.NotSame(before, close.Image);
                Assert.NotNull(close.Image);
                // The old one is freed once the new one is in place.
                Assert.Throws<ArgumentException>(() => before.Width.ToString());
                // And the place's words stay F1.1's.
                Assert.Equal(WindowWords.Of("f1.close"), close.AccessibleName);
                Assert.Equal(WindowWords.CloseSettingsTip, close.ToolTipText);
            }
        }
    }
}
