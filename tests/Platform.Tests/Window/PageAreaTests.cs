using System.Linq;
using System.Windows.Forms;
using mbi.platform.hosting;
using mbi.platform.window;
using mbi.window.core;
using Oxygen.Tokens;
using Xunit;

namespace Platform.Tests.Window
{
    /// <summary>
    /// W-S6 part 3 (#903): C, the open page's banners, empty state and skeleton. A button of C reads its place's state and
    /// tells its reason as the window's other places do; at most two banners that stop the work are pinned; the skeleton
    /// pulses as Supabase's animate-pulse only while Windows' «Animation effects» is on. No window is shown.
    /// </summary>
    public partial class WindowPartsTests
    {
        private static PageArea NewPage(bool animates = false) =>
            new PageArea(Dark, Dark.Page, new DrawnFrameTests.FakeApi { Animates = animates }) { Size = new System.Drawing.Size(700, 480) };

        [Fact]
        public void C_s_button_is_inactive_with_its_reason_on_its_own_line_as_the_window_s_other_places()
        {
            bool can = false;
            var recognize = new PageAction("rebarx.recognize", "Recognize this workbook", null,
                new ButtonAction(() => { }, () => can, () => "The workbook is read-only, so the window only shows it."));

            using (var button = new ActionButton(recognize))
            {
                Assert.False(button.Enabled);
                Assert.Equal("The workbook is read-only, so the window only shows it.", button.AccessibleDescription);
                Assert.Equal("Recognize this workbook\nThe workbook is read-only, so the window only shows it.", button.InactiveTip);

                can = true;
                button.Read();

                Assert.True(button.Enabled);
                Assert.Null(button.AccessibleDescription);
                Assert.Null(button.InactiveTip);
            }
        }

        [Fact]
        public void C_s_button_with_no_decided_use_says_not_available_yet()
        {
            using (var button = new ActionButton(new PageAction("rebarx.later", "Later", null, null)))
            {
                Assert.False(button.Enabled);
                Assert.Equal(WindowWords.NotDecided, button.AccessibleDescription);
                Assert.Equal("Later\n" + WindowWords.NotDecided, button.InactiveTip);
            }
        }

        [Fact]
        public void At_most_two_banners_that_stop_the_work_are_pinned_and_the_third_scrolls_first()
        {
            var page = new WindowPage("rebarx.schedule", "Bar schedule");
            page.Show(new PageBanner("fixture.warning", "Fixture: a warning.", BannerKind.Warning));
            page.Show(new PageBanner("read-only", "The workbook is read-only, so the window only shows it.", BannerKind.StopsWork));
            page.Show(new PageBanner("fixture.busy", "Fixture: Excel is busy.", BannerKind.StopsWork));
            page.Show(new PageBanner("fixture.blocked", "Fixture: the workbook is shared.", BannerKind.StopsWork));

            using (PageArea area = NewPage())
            {
                area.Show(page, null);

                BannerBar[] bars = Bars(area);
                Assert.Equal(new[] { "read-only", "fixture.busy" }, bars.Where(b => b.Pinned).Select(b => b.Id));
                Assert.Equal(new[] { "fixture.blocked", "fixture.warning" }, bars.Where(b => !b.Pinned).Select(b => b.Id));
                Assert.All(bars.Where(b => b.Pinned), b => Assert.IsType<BannerStack>(b.Parent));
                Assert.All(bars.Where(b => !b.Pinned), b => Assert.IsNotType<BannerStack>(b.Parent));

                // The product closes one that was pinned: the third moves up, and keeps its control.
                BannerBar blocked = bars.Single(b => b.Id == "fixture.blocked");
                page.Close("read-only");
                area.Show(page, null);

                Assert.True(blocked.Pinned);
                Assert.IsType<BannerStack>(blocked.Parent);
                Assert.Same(blocked, Bars(area).Single(b => b.Id == "fixture.blocked"));
            }
        }

        [Theory]
        [InlineData(0, 1.0)]
        [InlineData(1000, 0.5)]
        [InlineData(2000, 1.0)]
        [InlineData(3000, 0.5)]
        public void The_skeleton_pulses_from_full_to_half_and_back_in_two_seconds(long ms, double opacity)
        {
            Assert.Equal(opacity, Skeleton.Opacity(ms), 3);
        }

        [Fact]
        public void The_skeleton_eases_as_cubic_bezier_0_4_0_0_6_1()
        {
            // A quarter in, the first half is halfway in time; the curve is symmetric, so halfway in its change too.
            Assert.Equal(0.75, Skeleton.Opacity(500), 3);
            // Slow at the start: a tenth of the half moves less than a tenth of the way.
            Assert.True(1 - Skeleton.Opacity(100) < 0.05 * 0.5 * 2);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void The_skeleton_pulses_only_while_Windows_animates(bool animates)
        {
            var page = new WindowPage("rebarx.schedule", "Bar schedule") { State = PageState.Loading };

            using (PageArea area = NewPage(animates))
            {
                area.Show(page, null);

                Skeleton skeleton = Descendants(area).OfType<Skeleton>().Single();
                Assert.Equal(animates, skeleton.Pulses);
                Assert.Equal("Bar schedule", skeleton.AccessibleName);
            }
        }

        // The choice menu is edged in the window's border (Supabase DropdownMenu; #940's gate, adversary SHOULD-1), while the
        // window's own strips draw no border. Drawn to a bitmap: the menu is never shown.
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void The_choice_menu_is_edged_in_the_window_s_border_and_the_window_s_strips_are_not(bool menu)
        {
            WindowTheme theme = Dark;
            ToolStripRenderer renderer = menu
                ? new WindowRenderer(theme, () => 96, new MenuColours(theme, theme.Page))
                : new WindowRenderer(theme, () => 96);
            using (var strip = new ContextMenuStrip { Renderer = renderer, ShowImageMargin = false })
            {
                strip.Items.Add("Pile");
                strip.Items.Add("Footing");
                strip.Size = strip.GetPreferredSize(System.Drawing.Size.Empty);
                using (var bitmap = new System.Drawing.Bitmap(strip.Width, strip.Height))
                {
                    strip.DrawToBitmap(bitmap, new System.Drawing.Rectangle(0, 0, strip.Width, strip.Height));
                    int left = bitmap.GetPixel(0, strip.Height / 2).ToArgb(), right = bitmap.GetPixel(strip.Width - 1, strip.Height / 2).ToArgb();
                    if (menu)
                    {
                        Assert.Equal(theme.Border.ToArgb(), left);
                        Assert.Equal(theme.Border.ToArgb(), right);
                    }
                    else
                    {
                        // No edge: the outermost pixels are the strip's own fill.
                        int fill = ((ToolStripProfessionalRenderer)renderer).ColorTable.ToolStripDropDownBackground.ToArgb();
                        Assert.Equal(fill, left);
                        Assert.Equal(fill, right);
                    }
                }
            }
        }

        private static WindowPage Empty(string id = "rebarx.schedule", string words = "No bars yet.", PageAction action = null,
            PageChoice choice = null, PageState state = PageState.Content) =>
            new WindowPage(id, "Bar schedule", emptyText: words, emptyAction: action, emptyChoice: choice) { State = state };

        private static PageAction Counting(string id, System.Action pressed, bool can = true) =>
            new PageAction(id, "Recognize this workbook", null, new ButtonAction(pressed, () => can, () => "Not now."));

        private static PageChoice Choice(bool can, string firstLabel = "Pile") => new PageChoice("rebarx.make", "Make first", null, new[]
        {
            new PageAction("rebarx.make.pile", firstLabel, null, new ButtonAction(() => { }, () => can, () => "Not now.")),
            new PageAction("rebarx.make.footing", "Footing", null, new ButtonAction(() => { }, () => can, () => "Not now.")),
        });

        private static Control Only(Control content) => content.Controls.Cast<Control>().Single();

        private static string WordsOf(Control state) =>
            Descendants(state).OfType<System.Windows.Forms.Label>().Single().Text;

        // #940 gate, tests SHOULD-2: an Empty page shows its empty state even when the product made a body, and keeps the
        // body, not disposed, for when the page has content again.
        [Fact]
        public void An_empty_page_shows_its_empty_state_and_not_its_body()
        {
            using (PageArea area = NewPage())
            using (var body = new Panel())
            {
                area.Show(Empty(state: PageState.Empty), body);

                Assert.IsType<EmptyState>(Only(area.Content));
                Assert.DoesNotContain(body, Descendants(area));
                Assert.False(body.IsDisposed);
            }
        }

        // #940 gate, tests SHOULD-2: a page with content and no body shows its empty state; with a body, the body alone.
        [Fact]
        public void A_page_with_content_shows_its_body_or_its_empty_state_when_it_has_none()
        {
            using (PageArea area = NewPage())
            using (var body = new Panel())
            {
                area.Show(Empty(), null);
                Assert.IsType<EmptyState>(Only(area.Content));
                Assert.Equal("No bars yet.", WordsOf(area.Content));

                area.Show(Empty(), body);
                Assert.Same(body, Only(area.Content));
            }
        }

        // #940 gate, tests SHOULD-3: the same page in the same empty shape keeps its empty state (and its focus); another
        // page, other words or another choice item make it anew; a Loading page shown again keeps its skeleton.
        [Fact]
        public void The_empty_state_and_the_skeleton_are_kept_while_the_page_and_its_shape_stay()
        {
            using (PageArea area = NewPage())
            {
                area.Show(Empty(choice: Choice(true)), null);
                Control first = Only(area.Content);
                area.Show(Empty(choice: Choice(true)), null);
                Assert.Same(first, Only(area.Content));

                area.Show(Empty(id: "rebarx.inputs", choice: Choice(true)), null);
                Control other = Only(area.Content);
                Assert.NotSame(first, other);

                area.Show(Empty(id: "rebarx.inputs", words: "Nothing to read yet.", choice: Choice(true)), null);
                Control worded = Only(area.Content);
                Assert.NotSame(other, worded);
                Assert.Equal("Nothing to read yet.", WordsOf(worded));

                area.Show(Empty(id: "rebarx.inputs", words: "Nothing to read yet.", choice: Choice(true, "Raft")), null);
                Assert.NotSame(worded, Only(area.Content));

                area.Show(Empty(state: PageState.Loading), null);
                Control skeleton = Only(area.Content);
                Assert.IsType<Skeleton>(skeleton);
                area.Show(Empty(state: PageState.Loading), null);
                Assert.Same(skeleton, Only(area.Content));
            }
        }

        // #940 gate, tests SHOULD-3: a kept empty state takes the product's new action, so a press runs the new job, not
        // the one the product replaced.
        [Fact]
        public void A_kept_empty_state_s_button_runs_the_product_s_new_action()
        {
            int oldPresses = 0, newPresses = 0;
            using (PageArea area = NewPage())
            {
                area.Show(Empty(action: Counting("rebarx.recognize", () => oldPresses++)), null);
                Control kept = Only(area.Content);
                area.Show(Empty(action: Counting("rebarx.recognize", () => newPresses++)), null);
                Assert.Same(kept, Only(area.Content));

                var button = (Button)Descendants(area).Single(c => c.Name == "C1.action");
                button.PerformClick();

                Assert.Equal(1, newPresses);
                Assert.Equal(0, oldPresses);
            }
        }

        // #940 gate, tests SHOULD-3: the choice is pressable only while one of its items can run, read again at each show.
        [Fact]
        public void The_choice_is_pressable_only_while_one_of_its_items_can_run()
        {
            using (PageArea area = NewPage())
            {
                area.Show(Empty(choice: Choice(false)), null);
                Control choice = Descendants(area).Single(c => c.Name == "C1.choice");
                Assert.False(choice.Enabled);

                area.Show(Empty(choice: Choice(true)), null);
                Assert.Same(choice, Descendants(area).Single(c => c.Name == "C1.choice"));
                Assert.True(choice.Enabled);
            }
        }

        // #940 gate, tests SHOULD-4: a theme makes C's empty state anew in the theme's colours. (The focus kept across it
        // needs a shown window, and is not tested here.)
        [Fact]
        public void A_theme_makes_C_s_empty_state_anew_in_the_new_colours()
        {
            WindowTheme light = WindowTheme.From(PackRegistry.ClayLight);
            using (PageArea area = NewPage())
            {
                area.Show(Empty(state: PageState.Empty), null);
                Control before = Only(area.Content);

                area.ApplyTheme(light);

                Control after = Only(area.Content);
                Assert.IsType<EmptyState>(after);
                Assert.NotSame(before, after);
                Assert.Equal(light.Background, after.BackColor);
            }
        }

        // #940 gate, tests SHOULD-4: a DPI makes C's empty state anew in C's 14-pixel words at that DPI.
        [Fact]
        public void A_DPI_makes_C_s_empty_state_anew_in_its_words_at_that_DPI()
        {
            using (PageArea area = NewPage())
            {
                area.ApplyDpi(96);
                area.Show(Empty(state: PageState.Empty), null);
                Assert.Equal(DpiScale.ToPixels(14, 96), Only(area.Content).Font.Size);

                area.ApplyDpi(192);

                Control after = Only(area.Content);
                Assert.Equal(System.Drawing.GraphicsUnit.Pixel, after.Font.Unit);
                Assert.Equal(DpiScale.ToPixels(14, 192), after.Font.Size);
            }
        }

        private static WindowContent Pages(WindowPage schedule, WindowPage inputs) => new WindowContent(new[]
        {
            new PageGroup("rebarx", "RebarX", PageGroupKind.Module, new[] { new PageElement("rebarx.piles", "Piles", new[] { schedule, inputs }) }),
        });

        private static WindowView OpenWithoutBodies(TestWindow window, NoBodies bodies, WindowContent content)
        {
            var view = new WindowView(window, Dark, new DrawnFrameTests.FakeApi());
            System.IntPtr unused = window.Handle;
            window.SetContent(view.Root);
            view.Show(content, bodies, new ShellViewInfo("RebarX", null, "Piles.xlsx"));
            window.ClientSize = new System.Drawing.Size(1000, 600);
            return view;
        }

        // #940 gate, tests SHOULD-2: the window's first page, with no body, shows its own empty state.
        [Fact]
        public void The_window_s_first_page_with_no_body_shows_its_empty_state()
        {
            using (var window = new TestWindow())
            using (WindowView view = OpenWithoutBodies(window, new NoBodies(), Pages(Empty(), Empty(id: "rebarx.inputs", words: "No inputs."))))
            {
                Assert.IsType<EmptyState>(Only(view.PageContent));
                Assert.Equal("No bars yet.", WordsOf(view.PageContent));
            }
        }

        // #940 gate, tests SHOULD-1: a redraw shows the open page's new state, and a page opened after it shows the new
        // content's words, not those of the content the window opened with.
        [Fact]
        public void A_redraw_shows_the_open_page_s_new_state_and_a_page_opened_after_it_the_new_words()
        {
            var bodies = new NoBodies();
            var info = new ShellViewInfo("RebarX", null, "Piles.xlsx");
            using (var window = new TestWindow())
            using (WindowView view = OpenWithoutBodies(window, bodies, Pages(Empty(), Empty(id: "rebarx.inputs", words: "No inputs."))))
            {
                Assert.IsType<EmptyState>(Only(view.PageContent));

                bodies.Drawn = Pages(Empty(state: PageState.Loading), Empty(id: "rebarx.inputs", words: "No inputs."));
                view.Redraw(info);
                Assert.IsType<Skeleton>(Only(view.PageContent));

                bodies.Drawn = Pages(Empty(words: "Recognize the workbook first.", state: PageState.Empty),
                    Empty(id: "rebarx.inputs", words: "Fill the inputs table first."));
                view.Redraw(info);
                Assert.IsType<EmptyState>(Only(view.PageContent));
                Assert.Equal("Recognize the workbook first.", WordsOf(view.PageContent));

                PageTree tree = SidebarOf(view).Pages;
                System.IntPtr unused = tree.Handle;
                tree.SelectedNode = tree.Find("rebarx.inputs");
                Assert.Equal("rebarx.inputs", view.OpenPageId);
                Assert.Equal("Fill the inputs table first.", WordsOf(view.PageContent));
            }
        }

        // #940 gate, tests SHOULD-4: the window's theme and DPI reach C.
        [Fact]
        public void The_window_s_theme_and_DPI_reach_C()
        {
            WindowTheme light = WindowTheme.From(PackRegistry.ClayLight);
            using (var window = new TestWindow())
            using (WindowView view = OpenWithoutBodies(window, new NoBodies(), Pages(Empty(), Empty(id: "rebarx.inputs", words: "No inputs."))))
            {
                view.ApplyTheme(light);
                Assert.Equal(light.Background, view.PageContent.BackColor);
                Assert.Equal(light.Background, Only(view.PageContent).BackColor);

                ChangeDpi(window, 192);
                Assert.Equal(DpiScale.ToPixels(14, 192), Only(view.PageContent).Font.Size);
            }
        }

        /// <summary>A product that makes no page body: each page shows its empty state.</summary>
        private sealed class NoBodies : IShellContent
        {
            public WindowContent Drawn;
            public WindowContent Content => Drawn ?? throw new System.NotSupportedException();
            public Control CreateTabBody(string tabId) => null;
            public Control CreatePageBody(string pageId) => null;

            public System.Threading.Tasks.Task<mbi.platform.validation.FindingSet> ValidateAsync(mbi.platform.editing.WorkbookSnapshot snapshot,
                System.Threading.CancellationToken cancellation) => System.Threading.Tasks.Task.FromResult(mbi.platform.validation.FindingSet.Empty);

            public void Dispose()
            {
            }
        }

        private static BannerBar[] Bars(Control area) => Descendants(area).OfType<BannerBar>().ToArray();

        private static System.Collections.Generic.IEnumerable<Control> Descendants(Control parent)
        {
            foreach (Control child in parent.Controls)
            {
                yield return child;
                foreach (Control grandchild in Descendants(child)) yield return grandchild;
            }
        }
    }
}
