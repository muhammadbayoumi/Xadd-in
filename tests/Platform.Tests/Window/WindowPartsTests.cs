using System;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using mbi.platform.hosting;
using mbi.platform.window;
using mbi.window.core;
using Oxygen.Tokens;
using Xunit;

namespace Platform.Tests.Window
{
    /// <summary>
    /// A3's caption buttons, the top row's and the status line's skeleton, and the view that puts them on the shell window
    /// (W-S6 part 1, #306). No window is shown: a handle is made where a test needs one, and nothing is drawn on screen.
    /// </summary>
    public partial class WindowPartsTests
    {
        private const int SC_MINIMIZE = 0xF020;
        private const int SC_MAXIMIZE = 0xF030;
        private const int SC_RESTORE = 0xF120;
        private const int SC_CLOSE = 0xF060;
        private const int HTCAPTION = 2;
        private const int HTMAXBUTTON = 9;

        private static WindowTheme Dark => WindowTheme.From(PackRegistry.ClayDark);

        [Theory]
        [InlineData(96, 46)]
        [InlineData(144, 69)]
        [InlineData(168, 81)] // 80.5: half away from zero, as DpiScale rounds every other size of the shell
        public void Each_caption_button_is_46_logical_pixels_wide(int dpi, int pixels)
        {
            using (var caption = new CaptionButtons(Dark, new DrawnFrameTests.FakeApi()))
            {
                caption.ApplyDpi(dpi);
                caption.Size = new Size(caption.PixelWidth, 40);
                Assert.Equal(pixels * 3, caption.PixelWidth);
                Assert.Equal(CaptionPart.Minimize, caption.PartAt(new Point(pixels - 1, 5)));
                Assert.Equal(CaptionPart.Maximize, caption.PartAt(new Point(pixels, 5)));
                Assert.Equal(CaptionPart.Close, caption.PartAt(new Point(pixels * 3 - 1, 5)));
                Assert.Equal(CaptionPart.None, caption.PartAt(new Point(pixels * 3, 5)));
            }
        }

        [Fact]
        public void Each_caption_button_sends_Windows_own_command()
        {
            var api = new DrawnFrameTests.FakeApi();
            using (var form = new Form())
            using (var caption = new CaptionButtons(Dark, api))
            {
                form.Controls.Add(caption);
                IntPtr unused = form.Handle;
                caption.Press(CaptionPart.Minimize);
                caption.Press(CaptionPart.Maximize);
                caption.Press(CaptionPart.Close);
                Assert.Equal(new[] { SC_MINIMIZE, SC_MAXIMIZE, SC_CLOSE }, api.Commands);
            }
        }

        [Fact]
        public void Maximise_restores_a_maximised_window()
        {
            var api = new DrawnFrameTests.FakeApi { Maximized = true };
            using (var form = new Form { WindowState = FormWindowState.Maximized })
            using (var caption = new CaptionButtons(Dark, api))
            {
                form.Controls.Add(caption);
                IntPtr unused = form.Handle;
                caption.Press(CaptionPart.Maximize);
                Assert.Equal(new[] { SC_RESTORE }, api.Commands);
            }
        }

        [Fact]
        public void Maximise_reads_Windows_own_state_of_the_window()
        {
            // Windows maximises a window (Win+Up, a double-click on the title, Aero Snap) without
            // WinForms' WindowState always following, so the button asks Windows itself.
            var api = new DrawnFrameTests.FakeApi { Maximized = true };
            using (var form = new Form())
            using (var caption = new CaptionButtons(Dark, api))
            {
                form.Controls.Add(caption);
                IntPtr unused = form.Handle;
                Assert.Equal("Restore", caption.AccessibilityObject.GetChild(1).Name);
                caption.Press(CaptionPart.Maximize);
                api.Maximized = false;
                Assert.Equal("Maximize", caption.AccessibilityObject.GetChild(1).Name);
                caption.Press(CaptionPart.Maximize);
                Assert.Equal(new[] { SC_RESTORE, SC_MAXIMIZE }, api.Commands);
            }
        }

        [Fact]
        public void The_caption_buttons_are_three_push_buttons_named_as_Windows_names_its_own()
        {
            using (var form = new Form())
            using (var caption = new CaptionButtons(Dark, new DrawnFrameTests.FakeApi()))
            {
                form.Controls.Add(caption);
                AccessibleObject a = caption.AccessibilityObject;
                Assert.Equal(3, a.GetChildCount());
                Assert.Equal(new[] { "Minimize", "Maximize", "Close" },
                    Enumerable.Range(0, 3).Select(i => a.GetChild(i).Name).ToArray());
                Assert.All(Enumerable.Range(0, 3), i => Assert.Equal(AccessibleRole.PushButton, a.GetChild(i).Role));
            }
        }

        [Fact]
        public void The_frame_s_states_reach_the_caption_buttons()
        {
            using (var caption = new CaptionButtons(Dark, new DrawnFrameTests.FakeApi()))
            {
                ICaptionSurface surface = caption;
                surface.Hover = CaptionPart.Maximize;
                surface.Pressed = CaptionPart.Maximize;
                surface.WindowActive = false;
                Assert.Equal(CaptionPart.Maximize, caption.Hover);
                Assert.Equal(CaptionPart.Maximize, caption.Pressed);
                Assert.False(caption.WindowActive);
            }
        }

        [Theory]
        [InlineData(96)]
        [InlineData(144)]
        [InlineData(240)] // 112.5: 113, half away from zero
        public void The_top_row_is_45_logical_pixels_high_and_its_caption_sits_at_its_end(int dpi)
        {
            using (var row = new TopRow(Dark, new ButtonPart("A1", id => null), new DrawnFrameTests.FakeApi()))
            {
                row.ApplyDpi(dpi);
                row.Width = 1000;
                row.PerformLayout();
                Assert.Equal(DpiScale.ToPixels(WindowSizes.TopRowHeight, dpi), row.Height);
                Assert.Equal(1000, row.Caption.Right);
                // The 1-pixel line under the row is the row's own, so the caption stops above it.
                Assert.Equal(row.Height - 1, row.Caption.Height);
            }
        }

        [Fact]
        public void The_top_row_answers_maximise_there_the_caption_s_other_buttons_as_client_and_the_rest_as_caption()
        {
            using (var form = new Form { StartPosition = FormStartPosition.Manual, Bounds = new Rectangle(0, 0, 1000, 600) })
            using (var row = new TopRow(Dark, new ButtonPart("A1", id => null), new DrawnFrameTests.FakeApi()) { Dock = DockStyle.Top })
            {
                form.Controls.Add(row);
                IntPtr unused = form.Handle;
                form.PerformLayout();
                Point origin = row.PointToScreen(Point.Empty);
                Rectangle max = row.Caption.MaximizeBounds;
                Point maxCentre = row.Caption.PointToScreen(new Point(max.Left + max.Width / 2, max.Height / 2));
                Point minCentre = row.Caption.PointToScreen(new Point(5, 5));

                Assert.Equal(HTMAXBUTTON, row.ZoneAt(maxCentre));
                Assert.Equal(DrawnFrame.HTCLIENT, row.ZoneAt(minCentre));
                Assert.Equal(HTCAPTION, row.ZoneAt(new Point(origin.X + 200, origin.Y + 10)));
                Assert.Equal(DrawnFrame.HTCLIENT, row.ZoneAt(new Point(origin.X + 200, origin.Y + row.Height + 10)));
            }
        }

        [Fact]
        public void The_status_line_is_40_logical_pixels_high_and_shows_the_line_s_words()
        {
            using (var line = new StatusLine(Dark))
            {
                line.ApplyDpi(144);
                Assert.Equal(WindowSizes.StatusLineHeight * 144 / 96, line.Height);
                line.ApplyDpi(150); // 62.5: 63, half away from zero
                Assert.Equal(63, line.Height);
                line.ShowLine(new LineMessage(LineState.Running, "Calculating"));
                Assert.Equal("Calculating", line.LineText);
                line.ShowLine(LineMessage.Ready);
                Assert.Equal(string.Empty, line.LineText);
            }
        }

        [Fact]
        public void A_contrast_theme_takes_Windows_own_colours()
        {
            WindowTheme contrast = WindowTheme.Contrast();
            Assert.Equal("contrast", contrast.Name);
            Assert.Equal(SystemColors.Window, contrast.Background);
            Assert.Equal(SystemColors.WindowText, contrast.Foreground);
            Assert.Equal(SystemColors.WindowText, contrast.Glyph);
            Assert.Equal(SystemColors.WindowText, contrast.MutedForeground);
            Assert.Equal(SystemColors.GrayText, contrast.InactiveForeground);
            Assert.Equal(SystemColors.WindowText, contrast.Border);
            Assert.Equal(SystemColors.Highlight, contrast.Hover);
            Assert.Equal(SystemColors.Highlight, contrast.Pressed);
            Assert.Equal(SystemColors.HighlightText, contrast.HoverForeground);
            Assert.Equal(SystemColors.Highlight, contrast.CloseHover);
            Assert.Equal(SystemColors.HighlightText, contrast.CloseHoverForeground);
            Assert.True(contrast.IsContrast);
            Assert.Equal(SystemColors.WindowText, contrast.Focus);
            Assert.Equal(SystemColors.WindowText, contrast.IconForeground);
            Assert.Equal(SystemColors.HighlightText, contrast.IconHover);
            Assert.Equal(SystemColors.GrayText, contrast.IconDisabled);
        }

        // Each role is the Oxygen token the reference sheet names (#306), laid over the background as WindowTheme lays it.
        [Theory]
        [InlineData("clay.light")]
        [InlineData("clay.dark")]
        public void Each_role_is_its_Oxygen_token(string id)
        {
            Pack pack = id == "clay.dark" ? PackRegistry.ClayDark : PackRegistry.ClayLight;
            var t = new WinFormsColors(pack.Colors);
            WindowTheme theme = WindowTheme.From(pack);
            Color bg = t.Background;
            Assert.Equal(id, theme.Name);
            Assert.Equal(bg, theme.Background);
            Assert.Equal(Over(bg, t.Foreground), theme.Foreground);
            Assert.Equal(Over(bg, t.Foreground), theme.Glyph);
            Assert.Equal(Over(bg, t.MutedForeground), theme.MutedForeground);
            Assert.Equal(Over(bg, t.TertiaryForeground), theme.InactiveForeground);
            Assert.Equal(Over(bg, t.Border), theme.Border);
            Assert.Equal(Over(bg, t.Accent), theme.Hover);
            Assert.Equal(Over(bg, t.Accent), theme.Pressed);
            Assert.Equal(theme.Glyph, theme.HoverForeground);
            Assert.Equal(Over(bg, t.Destructive), theme.CloseHover);
            Assert.Equal(Over(Over(bg, t.Destructive), t.DestructiveForeground), theme.CloseHoverForeground);
            Assert.False(theme.IsContrast);
            Assert.Equal(Over(bg, t.Ring), theme.Focus);
            Assert.Equal(theme.InactiveForeground, theme.IconForeground);
            Assert.Equal(theme.MutedForeground, theme.IconHover);
            Assert.Equal(Over(bg, Color.FromArgb(128, theme.InactiveForeground)), theme.IconDisabled);
            // The roles that tell the parts apart are not one colour (a role that took another's token would match it).
            Assert.NotEqual(theme.Foreground, theme.MutedForeground);
            Assert.NotEqual(theme.Foreground, theme.InactiveForeground);
            Assert.NotEqual(theme.Hover, theme.CloseHover);
            Assert.NotEqual(theme.Glyph, theme.CloseHoverForeground);
        }

        private static Color Over(Color under, Color over)
        {
            if (over.A == 255) return over;
            float a = over.A / 255f;
            return Color.FromArgb(
                (int)Math.Round(over.R * a + under.R * (1 - a)),
                (int)Math.Round(over.G * a + under.G * (1 - a)),
                (int)Math.Round(over.B * a + under.B * (1 - a)));
        }

        [Fact]
        public void A_pack_s_theme_is_opaque_and_its_edge_is_its_border()
        {
            foreach (Pack pack in new[] { PackRegistry.ClayDark, PackRegistry.ClayLight })
            {
                WindowTheme t = WindowTheme.From(pack);
                Assert.Equal(pack.Appearance == "dark", t.IsDark);
                Assert.All(new[] { t.Background, t.Foreground, t.Border, t.Hover, t.Pressed, t.CloseHover }, c => Assert.Equal(255, c.A));
                Assert.Equal(t.Border, t.Edge);
            }
        }

        // A real hidden owner, never shown: the window's handle is created owned by it, so a made-up handle would fail.
        private sealed class TestWindow : ShellWindow
        {
            private readonly Form _owner;

            public TestWindow() : this(new Form { ShowInTaskbar = false })
            {
            }

            private TestWindow(Form owner) : base(new Platform.Tests.Hosting.FakeShellWindowApi(), owner.Handle, 600, 400)
            {
                _owner = owner;
            }

            protected override void Dispose(bool disposing)
            {
                base.Dispose(disposing);
                if (disposing) _owner.Dispose();
            }

            protected override void ShowCore(IWin32Window owner)
            {
            }

            public void Send(ref Message m) => WndProc(ref m);
        }

        private const int WM_DPICHANGED = 0x02E0;

        // Windows' WM_DPICHANGED for this window: the new DPI in wParam's words, the suggested rectangle in lParam.
        private static void ChangeDpi(TestWindow window, int dpi)
        {
            IntPtr rect = Marshal.AllocHGlobal(16);
            try
            {
                Marshal.WriteInt32(rect, 0, 0);
                Marshal.WriteInt32(rect, 4, 0);
                Marshal.WriteInt32(rect, 8, 900);
                Marshal.WriteInt32(rect, 12, 600);
                var m = Message.Create(window.Handle, WM_DPICHANGED, new IntPtr((dpi << 16) | dpi), rect);
                window.Send(ref m);
            }
            finally
            {
                Marshal.FreeHGlobal(rect);
            }
        }

        private static WindowContent OnePage() => new WindowContent(new[]
        {
            new PageGroup("g", "Group", PageGroupKind.Module, new[]
            {
                new PageElement("e", "Element", new[] { new WindowPage("p1", "First"), new WindowPage("p2", "Second") }),
            }),
        });

        [Fact]
        public void The_view_puts_the_top_row_the_page_and_the_status_line_on_the_window_and_takes_its_frame()
        {
            var api = new DrawnFrameTests.FakeApi();
            using (var window = new TestWindow())
            using (var view = new WindowView(window, Dark, api))
            {
                IntPtr unused = window.Handle;
                window.Frame = view.Frame;
                view.Show(new WindowContent(new PageGroup[0]), new Bodies(), new ShellViewInfo("StationX", null, "Book1"));
                Assert.IsType<DrawnFrame>(view.Frame);
                Assert.Contains(view.Root.Controls.OfType<TopRow>(), c => c.Dock == DockStyle.Top);
                // Under the top row, the root that shares the width, with the status line under the page only (#754).
                WidthRoot root = Assert.Single(view.Root.Controls.OfType<WidthRoot>());
                Assert.Equal(DockStyle.Fill, root.Dock);
                Assert.Same(view.WidthRoot, root);
                Assert.Same(root.PageColumn, view.Page.Parent);
                Assert.Contains(root.PageColumn.Controls.OfType<StatusLine>(), c => c.Dock == DockStyle.Bottom);
                // The frame is taken once the handle exists: Windows asks WM_NCCALCSIZE again and the edge takes the theme.
                Assert.True(api.FrameChangedAsked >= 1);
                Assert.Equal(Dark.Edge, api.Edges.Last());
            }
        }

        [Fact]
        public void In_ShellHost_s_order_Show_takes_the_frame_of_a_window_whose_handle_came_first()
        {
            // ShellHost makes the window's handle, then the view, sets Frame, then calls Show (ShellHost.cs, Open): the
            // window's HandleCreated has passed before the view listens, so Show alone takes the frame.
            var api = new DrawnFrameTests.FakeApi();
            using (var window = new TestWindow())
            {
                IntPtr unused = window.Handle;
                using (var view = new WindowView(window, Dark, api))
                {
                    window.Frame = view.Frame;
                    Assert.Equal(0, api.FrameChangedAsked);
                    view.Show(new WindowContent(new PageGroup[0]), new Bodies(), new ShellViewInfo("StationX", null, "Book1"));
                    Assert.Equal(1, api.FrameChangedAsked);
                    Assert.Equal(new[] { Dark.Edge }, api.Edges);
                }
            }
        }

        [Fact]
        public void A_DPI_change_of_the_open_window_resizes_the_top_row_and_the_status_line()
        {
            using (var window = new TestWindow())
            using (var view = new WindowView(window, Dark, new DrawnFrameTests.FakeApi()))
            {
                IntPtr unused = window.Handle;
                view.Show(new WindowContent(new PageGroup[0]), new Bodies(), new ShellViewInfo("StationX", null, "Book1"));
                ChangeDpi(window, 168);
                Assert.Equal(DpiScale.ToPixels(WindowSizes.TopRowHeight, 168), view.Root.Controls.OfType<TopRow>().Single().Height);
                Assert.Equal(DpiScale.ToPixels(WindowSizes.StatusLineHeight, 168), view.WidthRoot.PageColumn.Controls.OfType<StatusLine>().Single().Height);
                Assert.Equal(DpiScale.ToLogical(view.WidthRoot.ClientSize.Width, 168), view.WidthRoot.LogicalWidth);
                // B's rows follow (#872's gate, tests SHOULD-1).
                Sidebar sidebar = view.WidthRoot.Sidebar.Controls.OfType<Sidebar>().Single();
                Assert.Equal(DpiScale.ToPixels(PageTree.RowHeight, 168), sidebar.Pages.ItemHeight);
                Assert.All(sidebar.TopBlock.Items.Cast<ToolStripItem>(),
                    item => Assert.Equal(DpiScale.ToPixels(PageTree.RowHeight, 168), item.Height));
            }
        }

        [Fact]
        public void A_DPI_change_of_the_open_window_shares_its_width_again_at_the_new_DPI()
        {
            using (var window = new TestWindow())
            using (var view = new WindowView(window, Dark, new DrawnFrameTests.FakeApi()))
            {
                IntPtr unused = window.Handle;
                window.SetContent(view.Root);
                view.Show(new WindowContent(new PageGroup[0]), new Bodies(), new ShellViewInfo("StationX", null, "Book1"));
                // 1,000 wide: within a CI runner's 1,024-pixel screen, which caps a window's width.
                window.ClientSize = new Size(1000, 600);
                int pixels = view.WidthRoot.ClientSize.Width;
                Assert.Equal(1000, pixels);
                Assert.Equal(1000, view.WidthRoot.LogicalWidth);
                Assert.Equal(320, view.WidthRoot.Sidebar.Width);
                // The same 1,000 pixels hold 800 logical pixels at 125 %: the sidebar stays, 400 pixels wide.
                ChangeDpi(window, 120);
                Assert.Equal(pixels, view.WidthRoot.ClientSize.Width);
                Assert.Equal(800, view.WidthRoot.LogicalWidth);
                Assert.Equal(400, view.WidthRoot.Sidebar.Width);
            }
        }

        [Fact]
        public void A_disposed_view_no_longer_listens_to_the_window()
        {
            var api = new DrawnFrameTests.FakeApi();
            using (var window = new TestWindow())
            {
                var view = new WindowView(window, Dark, api);
                TopRow top = view.Root.Controls.OfType<TopRow>().Single();
                int before = top.Height;
                view.Dispose();
                // The handle is made after the view went: HandleCreated takes no frame.
                IntPtr unused = window.Handle;
                Assert.Equal(0, api.FrameChangedAsked);
                Assert.Empty(api.Edges);
                // A DPI change and a resize reach nothing of the view's.
                ChangeDpi(window, 192);
                window.Size = new Size(800, 500);
                Assert.Equal(before, top.Height);
            }
        }

        [Fact]
        public void Show_opens_the_first_page_s_body_and_names_the_window_in_its_text_only()
        {
            var body = new Panel();
            var bodies = new Bodies { Body = body };
            using (var window = new TestWindow())
            using (var view = new WindowView(window, Dark, new DrawnFrameTests.FakeApi()))
            {
                view.Show(OnePage(), bodies, new ShellViewInfo("RebarX", null, "Piles.xlsx"));
                Assert.Equal("p1", bodies.Asked);
                Assert.Same(view.PageContent, body.Parent);
                Assert.Equal("Piles.xlsx - RebarX", window.Text);
            }
            Assert.True(body.IsDisposed);
        }

        [Fact]
        public void Show_with_no_page_draws_an_empty_page()
        {
            var bodies = new Bodies();
            using (var window = new TestWindow())
            using (var view = new WindowView(window, Dark, new DrawnFrameTests.FakeApi()))
            {
                view.Show(new WindowContent(new PageGroup[0]), bodies, new ShellViewInfo("StationX", null, "Book1"));
                Assert.Null(bodies.Asked);
                Assert.Empty(view.PageContent.Controls);
            }
        }

        [Fact]
        public void A_new_theme_redraws_the_parts_and_gives_Windows_the_edge()
        {
            var api = new DrawnFrameTests.FakeApi();
            using (var window = new TestWindow())
            using (var view = new WindowView(window, Dark, api))
            {
                IntPtr unused = window.Handle;
                WindowTheme light = WindowTheme.From(PackRegistry.ClayLight);
                view.ApplyTheme(light);
                Assert.Same(light, view.Theme);
                Assert.Equal(light.Edge, api.Edges.Last());
                Assert.Equal(light.Background, view.Root.Controls.OfType<TopRow>().Single().BackColor);
                Assert.Equal(light.Background, view.WidthRoot.Sidebar.BackColor);
            }
        }

        [Fact]
        public void Disposing_the_view_lets_the_window_go_on_without_it()
        {
            using (var window = new TestWindow())
            {
                var view = new WindowView(window, Dark, new DrawnFrameTests.FakeApi());
                view.Dispose();
                view.Dispose();
                Assert.True(view.Root.IsDisposed);
                window.Size = new Size(800, 500);
            }
        }

        private sealed class Bodies : IShellContent
        {
            public Control Body;
            public string Asked;
            public WindowContent Content => throw new NotSupportedException();
            public Control CreateTabBody(string tabId) => null;

            public System.Threading.Tasks.Task<mbi.platform.validation.FindingSet> ValidateAsync(mbi.platform.editing.WorkbookSnapshot snapshot,
                System.Threading.CancellationToken cancellation) => System.Threading.Tasks.Task.FromResult(mbi.platform.validation.FindingSet.Empty);
            public Control CreatePageBody(string pageId)
            {
                Asked = pageId;
                return Body;
            }
            public void Dispose()
            {
            }
        }
        // Office's UI Theme value (#306 -7806971430, Oxygen decision 0027): 0 Colorful, 3 Dark Gray, 4 Black, 5 White.
        [Theory]
        [InlineData(4, true, "clay.dark")]   // Black
        [InlineData(3, true, "clay.dark")]   // Dark Gray
        [InlineData(5, false, "clay.light")] // White
        [InlineData(0, false, "clay.light")] // Colorful
        public void The_window_starts_in_Office_s_light_or_dark(int uiTheme, bool windowsAppsLight, string pack)
        {
            Assert.Equal(pack, WindowTheme.ForStart(false, uiTheme, windowsAppsLight).Name);
        }

        [Fact]
        public void Office_White_opens_light_while_Windows_apps_are_dark()
        {
            // This machine's own reading on 2026-12-17: UI Theme 5, AppsUseLightTheme 0.
            Assert.Equal("clay.light", WindowTheme.ForStart(false, 5, false).Name);
        }

        [Theory]
        [InlineData(null, true, "clay.light")]
        [InlineData(null, false, "clay.dark")]
        [InlineData(6, true, "clay.light")]
        [InlineData(6, false, "clay.dark")]
        [InlineData(-1, false, "clay.dark")]
        [InlineData(1, true, "clay.light")]
        public void Use_system_setting_or_an_unknown_value_follows_Windows_app_mode(int? uiTheme, bool windowsAppsLight, string pack)
        {
            Assert.Equal(pack, WindowTheme.ForStart(false, uiTheme, windowsAppsLight).Name);
        }

        [Theory]
        [InlineData(4)]
        [InlineData(5)]
        [InlineData(null)]
        public void A_contrast_theme_comes_before_Office_s(int? uiTheme)
        {
            Assert.Equal("contrast", WindowTheme.ForStart(true, uiTheme, true).Name);
        }
    }
}
