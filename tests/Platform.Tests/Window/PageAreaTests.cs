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
    /// tells its reason as the window's other places do; every banner that stops the work is pinned; the skeleton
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

            using (var button = new ActionButton(recognize, WindowTheme.From(PackRegistry.ClayLight), 96))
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
            using (var button = new ActionButton(new PageAction("rebarx.later", "Later", null, null), WindowTheme.From(PackRegistry.ClayLight), 96))
            {
                Assert.False(button.Enabled);
                Assert.Equal(WindowWords.NotDecided, button.AccessibleDescription);
                Assert.Equal("Later\n" + WindowWords.NotDecided, button.InactiveTip);
            }
        }

        // C1.4, the owner's option 1 (#903 -7864192036): «a banner that stops the work is pinned at the top, in the product's
        // order», with no cap (#938 gate, architecture SHOULD-1 and requirements SHOULD-1).
        [Fact]
        public void Every_banner_that_stops_the_work_is_pinned_in_the_product_s_order_and_the_others_scroll()
        {
            var page = new WindowPage("rebarx.schedule", "Bar schedule");
            page.Show(new PageBanner("fixture.warning", "Fixture: a warning.", BannerKind.Warning));
            page.Show(new PageBanner("read-only", "The workbook is read-only, so the window only shows it.", BannerKind.StopsWork));
            page.Show(new PageBanner("fixture.busy", "Fixture: Excel is busy.", BannerKind.StopsWork));
            page.Show(new PageBanner("fixture.info", "Fixture: an info.", BannerKind.Info));
            page.Show(new PageBanner("fixture.blocked", "Fixture: the workbook is shared.", BannerKind.StopsWork));
            page.Show(new PageBanner("fixture.failed", "Fixture: the last write failed.", BannerKind.StopsWork));

            using (PageArea area = NewPage())
            {
                area.Show(page, null);

                BannerBar[] bars = Bars(area);
                BannerStack stack = Descendants(area).OfType<BannerStack>().Single();
                Assert.Equal(new[] { "read-only", "fixture.busy", "fixture.blocked", "fixture.failed" },
                    bars.Where(b => b.Pinned).OrderBy(b => b.TabIndex).Select(b => b.Id));
                Assert.Equal(new[] { "fixture.warning", "fixture.info" },
                    bars.Where(b => !b.Pinned).OrderBy(b => b.TabIndex).Select(b => b.Id));
                Assert.All(bars.Where(b => b.Pinned), b => Assert.Same(stack, b.Parent));
                Assert.All(bars.Where(b => !b.Pinned), b => Assert.NotSame(stack, b.Parent));
                // Pinned top to bottom in the product's order.
                Assert.Equal(new[] { "read-only", "fixture.busy", "fixture.blocked", "fixture.failed" },
                    bars.Where(b => b.Pinned).OrderBy(b => b.Top).Select(b => b.Id));

                // The product closes one that was pinned: the others stay pinned, in order, and keep their controls.
                BannerBar blocked = bars.Single(b => b.Id == "fixture.blocked");
                BannerBar failed = bars.Single(b => b.Id == "fixture.failed");
                page.Close("read-only");
                area.Show(page, null);

                Assert.Same(blocked, Bars(area).Single(b => b.Id == "fixture.blocked"));
                Assert.Same(failed, Bars(area).Single(b => b.Id == "fixture.failed"));
                Assert.Equal(new[] { "fixture.busy", "fixture.blocked", "fixture.failed" },
                    Bars(area).Where(b => b.Pinned).OrderBy(b => b.Top).Select(b => b.Id));
                Assert.All(Bars(area).Where(b => b.Pinned), b => Assert.Same(stack, b.Parent));
            }
        }

        // #938 gate, code-quality MUST-1: Tab never stops on a banner or the skeleton, which draw no focus; it stops on each
        // banner's actions, then its ×, pinned banners first.
        [Fact]
        public void Tab_stops_at_the_banners_buttons_and_never_at_a_banner_or_the_skeleton()
        {
            var none = new ButtonAction(() => { });
            var page = new WindowPage("rebarx.schedule", "Bar schedule") { State = PageState.Loading };
            page.Show(new PageBanner("fixture.info", "Fixture: 3 piles have no bar schedule yet.", BannerKind.Info, new[]
            {
                new PageAction("fixture.make", "Fixture: Make schedules", null, none),
                new PageAction("fixture.show", "Fixture: Show piles", null, none),
            }));
            page.Show(new PageBanner("fixture.busy", "Fixture: Excel is busy.", BannerKind.StopsWork,
                new[] { new PageAction("fixture.retry", "Retry", null, none) }));
            page.Show(new PageBanner("read-only", "The workbook is read-only, so the window only shows it.", BannerKind.StopsWork));

            using (PageArea area = NewPage())
            {
                area.Show(page, null);

                var walk = new System.Collections.Generic.List<Control>();
                for (Control c = area.GetNextControl(null, true); c != null; c = area.GetNextControl(c, true)) walk.Add(c);

                Assert.Contains(walk, c => c is BannerBar);
                Assert.Contains(walk, c => c is Skeleton);
                Assert.All(walk.Where(c => c is BannerBar || c is Skeleton), c => Assert.False(c.TabStop, c.GetType().Name));
                string[] stops = walk.Where(c => c.TabStop && (c is Button || c.Name == "C1.close"))
                    .Select(c => ((BannerBar)c.Parent).Id + "/" + c.Name).ToArray();
                Assert.Equal(new[] { "fixture.busy/fixture.retry", "fixture.info/fixture.make", "fixture.info/fixture.show", "fixture.info/C1.close" }, stops);
            }
        }

        // #938 gate, code-quality SHOULD-1: a word wider than the box, here a path, wraps inside the box as measured.
        [Fact]
        public void A_long_path_in_a_banner_wraps_inside_its_box()
        {
            const string path = @"C:\Users\someone\Documents\Projects\Bridges\Piles\Schedules\Pile-schedule-revision-12-final.xlsx";
            var page = new WindowPage("rebarx.schedule", "Bar schedule");
            page.Show(new PageBanner("fixture.path", "Fixture: " + path + " is read-only.", BannerKind.Warning));

            using (PageArea area = NewPage())
            {
                area.Size = new System.Drawing.Size(400, 480);
                area.Show(page, null);

                BannerBar bar = Bars(area).Single();
                System.Drawing.Rectangle box = bar.TextBox;
                System.Drawing.Size measured = TextRenderer.MeasureText(bar.AccessibleName, bar.Font,
                    new System.Drawing.Size(box.Width, 0), BannerBar.Wrap);
                int line = TextRenderer.MeasureText("Ag", bar.Font, new System.Drawing.Size(int.MaxValue, 0), BannerBar.Wrap).Height;

                Assert.True(box.Width > 0 && box.Width < 400);
                Assert.True(measured.Width <= box.Width, measured.Width + " > " + box.Width);
                Assert.True(box.Height >= 3 * line, box.Height + " < three lines of " + line);
                Assert.True(box.Bottom <= bar.Height);
            }
        }

        // #938 gate, tests SHOULD-1: a × closes its banner on the page it was pressed on, never on a page opened since; the
        // focus it held goes to the banner now in its place (the next), else the one before, else the page.
        [Fact]
        public void Closing_a_banner_moves_the_focus_to_the_next_else_the_one_before_and_never_closes_on_another_page()
        {
            var page = new WindowPage("rebarx.schedule", "Bar schedule");
            foreach (string id in new[] { "a", "b", "c" })
                page.Show(new PageBanner("fixture." + id, "Fixture: banner " + id + ".", BannerKind.Info));

            using (PageArea area = NewPage())
            {
                Control focused = null;
                area.TakeFocus = c => { focused = c; return true; };
                area.Show(page, null);

                // A × pressed on a page that is no longer shown closes nothing.
                var stale = new WindowPage("rebarx.schedule", "Bar schedule");
                area.CloseBanner(stale, "fixture.a", true);
                Assert.Equal(3, page.Banners.Count);
                Assert.Null(focused);

                area.CloseBanner(page, "fixture.b", true);
                Assert.Equal(new[] { "fixture.a", "fixture.c" }, page.Banners.Select(b => b.Id));
                Assert.Equal("C1.close", focused.Name);
                Assert.Equal("fixture.c", ((BannerBar)focused.Parent).Id);

                focused = null;
                area.CloseBanner(page, "fixture.c", true);
                Assert.Equal("fixture.a", ((BannerBar)focused.Parent).Id);

                // Without the focus, the focus is not moved.
                focused = null;
                area.CloseBanner(page, "fixture.a", false);
                Assert.Empty(page.Banners);
                Assert.Null(focused);
            }
        }

        // The order behind «the one before» is the order on screen: pinned first. Closing the last banner that scrolls
        // gives the focus to the one above it, never to a pinned banner the product showed later.
        [Fact]
        public void Closing_the_last_banner_gives_the_focus_to_the_one_above_it_on_screen()
        {
            var page = new WindowPage("rebarx.schedule", "Bar schedule");
            page.Show(new PageBanner("fixture.a", "Fixture: banner a.", BannerKind.Info));
            page.Show(new PageBanner("fixture.b", "Fixture: banner b.", BannerKind.Info));
            page.Show(new PageBanner("fixture.busy", "Fixture: Excel is busy.", BannerKind.StopsWork,
                new[] { new PageAction("fixture.retry", "Retry", null, new ButtonAction(() => { })) }));

            using (PageArea area = NewPage())
            {
                Control focused = null;
                area.TakeFocus = c => { focused = c; return true; };
                area.Show(page, null);

                area.CloseBanner(page, "fixture.b", true);

                Assert.Equal("C1.close", focused.Name);
                Assert.Equal("fixture.a", ((BannerBar)focused.Parent).Id);
            }
        }

        // #938 gate, tests SHOULD-2: only Info and Warning have a × (Fluent IsClosable); it is named «Close», and Enter,
        // Space and UI Automation's Invoke press it.
        [Fact]
        public void The_close_is_on_info_and_warning_only_named_close_and_pressed_by_enter_space_and_invoke()
        {
            var page = new WindowPage("rebarx.schedule", "Bar schedule");
            page.Show(new PageBanner("fixture.busy", "Fixture: Excel is busy.", BannerKind.StopsWork));
            page.Show(new PageBanner("fixture.info", "Fixture: an info.", BannerKind.Info));
            page.Show(new PageBanner("fixture.warning", "Fixture: a warning.", BannerKind.Warning));
            page.Show(new PageBanner("fixture.other", "Fixture: another info.", BannerKind.Info));

            using (PageArea area = NewPage())
            {
                System.IntPtr unused = area.Handle;
                area.Show(page, null);

                System.Func<string, Control[]> closes = id =>
                    Descendants(Bars(area).Single(b => b.Id == id)).Where(c => c.Name == "C1.close").ToArray();
                Assert.Empty(closes("fixture.busy"));
                Assert.Single(closes("fixture.info"));
                Assert.Single(closes("fixture.warning"));
                Assert.Equal(WindowWords.CloseBanner, closes("fixture.info")[0].AccessibilityObject.Name);
                Assert.Equal(WindowWords.Press, closes("fixture.info")[0].AccessibilityObject.DefaultAction);

                closes("fixture.info")[0].AccessibilityObject.DoDefaultAction();
                Application.DoEvents();
                Assert.DoesNotContain(page.Banners, b => b.Id == "fixture.info");

                PressKey(closes("fixture.warning")[0], Keys.Enter);
                Application.DoEvents();
                Assert.DoesNotContain(page.Banners, b => b.Id == "fixture.warning");

                PressKey(closes("fixture.other")[0], Keys.Space);
                Application.DoEvents();
                Assert.Equal(new[] { "fixture.busy" }, page.Banners.Select(b => b.Id));
            }
        }

        private static void PressKey(Control control, Keys key) =>
            typeof(Control).GetMethod("OnKeyDown", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .Invoke(control, new object[] { new KeyEventArgs(key) });

        // #938 gate, tests SHOULD-3: the banners take at most half of C's height, and the rest scrolls (round 2, R2-M1).
        [Fact]
        public void The_banners_take_at_most_half_of_C_and_the_rest_scrolls()
        {
            var page = new WindowPage("rebarx.schedule", "Bar schedule");
            page.Show(new PageBanner("fixture.busy", "Fixture: Excel is busy.", BannerKind.StopsWork));
            for (int i = 0; i < 9; i++) page.Show(new PageBanner("fixture.info" + i, "Fixture: info " + i + ".", BannerKind.Info));

            using (PageArea area = NewPage())
            {
                area.Show(page, null);

                BannerStack stack = Descendants(area).OfType<BannerStack>().Single();
                Panel scroll = stack.Controls.OfType<Panel>().Single();
                Assert.True(stack.Height > 0 && stack.Height <= area.Height / 2, stack.Height + " > half of " + area.Height);
                Assert.True(scroll.AutoScroll);
                Assert.True(scroll.Height < scroll.AutoScrollMinSize.Height);
                Assert.True(area.Content.Height >= area.Height / 2);
            }
        }

        // #938 gate, tests SHOULD-4: a banner made anew in the same shape keeps its bar; new words make a new bar.
        [Fact]
        public void A_banner_made_anew_in_the_same_shape_keeps_its_bar_and_new_words_make_a_new_one()
        {
            System.Func<string, PageBanner> make = words => new PageBanner("fixture.info", words, BannerKind.Info,
                new[] { new PageAction("fixture.make", "Fixture: Make schedules", null, new ButtonAction(() => { })) });
            var page = new WindowPage("rebarx.schedule", "Bar schedule");
            page.Show(make("Fixture: 3 piles have no bar schedule yet."));

            using (PageArea area = NewPage())
            {
                area.Show(page, null);
                BannerBar first = Bars(area).Single();

                page.Show(make("Fixture: 3 piles have no bar schedule yet."));
                area.Show(page, null);
                Assert.Same(first, Bars(area).Single());

                page.Show(make("Fixture: 2 piles have no bar schedule yet."));
                area.Show(page, null);
                BannerBar worded = Bars(area).Single();
                Assert.NotSame(first, worded);
                Assert.Equal("Fixture: 2 piles have no bar schedule yet.", worded.AccessibleName);
            }
        }

        // #938 gate re-review, tests SHOULD-1: the same id and words that come back with another kind make a new bar, in the
        // kind's place: pinned, with no ×. A kept bar never moves, so only the kind check in Shows keeps it right.
        [Fact]
        public void A_banner_that_comes_back_with_another_kind_gets_a_new_bar_in_that_kind_s_place()
        {
            const string words = "Fixture: the workbook is shared.";
            var page = new WindowPage("rebarx.schedule", "Bar schedule");
            page.Show(new PageBanner("fixture.shared", words, BannerKind.Warning));

            using (PageArea area = NewPage())
            {
                area.Show(page, null);
                BannerBar warning = Bars(area).Single();
                Assert.False(warning.Pinned);
                Assert.Single(Descendants(warning).OfType<BannerClose>());

                page.Show(new PageBanner("fixture.shared", words, BannerKind.StopsWork));
                area.Show(page, null);

                BannerBar stops = Bars(area).Single();
                Assert.NotSame(warning, stops);
                Assert.True(stops.Pinned);
                Assert.IsType<BannerStack>(stops.Parent);
                Assert.Empty(Descendants(stops).OfType<BannerClose>());
            }
        }

        // #938 gate, tests SHOULD-5: the skeleton starts 16 below the banners, else at the page's padding (stage 5 round 1, O1).
        [Fact]
        public void The_skeleton_starts_16_under_banners_else_at_the_page_s_padding()
        {
            var page = new WindowPage("rebarx.schedule", "Bar schedule") { State = PageState.Loading };
            page.Show(new PageBanner("fixture.info", "Fixture: an info.", BannerKind.Info));

            using (PageArea area = NewPage())
            {
                area.Show(page, null);
                Skeleton skeleton = Descendants(area).OfType<Skeleton>().Single();
                Assert.Equal(16, skeleton.BarsTop);

                page.Close("fixture.info");
                area.Show(page, null);
                Assert.Same(skeleton, Descendants(area).OfType<Skeleton>().Single());
                Assert.Equal(PageArea.Gap, skeleton.BarsTop);
            }
        }

        // #938 gate, tests SHOULD-6: each kind's fill, words, icon colour and edge (C1, Fluent InfoBar's severities).
        [Theory]
        [InlineData("clay-light")]
        [InlineData("clay-dark")]
        [InlineData("contrast")]
        public void Each_banner_kind_takes_its_own_fill_words_icon_and_edge(string pack)
        {
            PageColours c = pack == "contrast" ? WindowTheme.Contrast().Page
                : WindowTheme.From(pack == "clay-light" ? PackRegistry.ClayLight : PackRegistry.ClayDark).Page;

            Assert.Equal(c.Card, c.Fill(BannerKind.Info));
            Assert.Equal(c.WarningFill, c.Fill(BannerKind.Warning));
            Assert.Equal(c.StopFill, c.Fill(BannerKind.StopsWork));
            Assert.Equal(c.Foreground, c.Text(BannerKind.Info));
            Assert.Equal(c.WarningText, c.Text(BannerKind.Warning));
            Assert.Equal(c.StopText, c.Text(BannerKind.StopsWork));
            Assert.Equal(c.Info, c.Icon(BannerKind.Info));
            Assert.Equal(c.WarningText, c.Icon(BannerKind.Warning));
            Assert.Equal(c.StopText, c.Icon(BannerKind.StopsWork));
            Assert.Equal(c.InfoEdge, c.Edge(BannerKind.Info));
            Assert.Equal(c.WarningEdge, c.Edge(BannerKind.Warning));
            Assert.Equal(c.StopEdge, c.Edge(BannerKind.StopsWork));
        }

        [Fact]
        public void The_clay_packs_tell_the_kinds_apart()
        {
            // The kinds' lookups above can only tell a swap where the pack's colours differ: Clay's do.
            foreach (PageColours c in new[] { WindowTheme.From(PackRegistry.ClayLight).Page, WindowTheme.From(PackRegistry.ClayDark).Page })
            {
                Assert.NotEqual(c.WarningFill, c.StopFill);
                Assert.NotEqual(c.WarningEdge, c.StopEdge);
                Assert.NotEqual(c.Foreground, c.Info);
            }
        }

        [Theory]
        [InlineData(BannerKind.Info, "info")]
        [InlineData(BannerKind.Warning, "triangle-alert")]
        [InlineData(BannerKind.StopsWork, "circle-x")]
        public void Each_banner_kind_takes_its_own_icon(BannerKind kind, string icon)
        {
            using (var bar = new BannerBar(Dark, Dark.Page, new PageBanner("fixture.kind", "Fixture: a banner.", kind), (id, focused) => { }, 96))
                Assert.Equal(icon, bar.IconName);
        }

        // #938 gate, performance note: a banner the product closed is removed and disposed while a new one is added in the
        // same show; the stack's layout must never measure the bar that is gone.
        [Fact]
        public void A_show_that_drops_a_banner_and_adds_one_never_lays_out_the_bar_that_is_gone()
        {
            var page = new WindowPage("rebarx.schedule", "Bar schedule");
            page.Show(new PageBanner("fixture.busy", "Fixture: Excel is busy.", BannerKind.StopsWork,
                new[] { new PageAction("fixture.retry", "Retry", null, new ButtonAction(() => { })) }));
            page.Show(new PageBanner("fixture.info", "Fixture: 3 piles have no bar schedule yet.", BannerKind.Info));

            using (PageArea area = NewPage())
            {
                area.Show(page, null);
                BannerBar gone = Bars(area).Single(b => b.Id == "fixture.busy");
                // The probe: once disposed, the bar is moved to a place no layout gives; a layout that touches it moves it back.
                var probe = new System.Drawing.Rectangle(0, 0, 1, 1);
                gone.Disposed += (s, e) => gone.Bounds = probe;

                page.Close("fixture.busy");
                page.Show(new PageBanner("read-only", "The workbook is read-only, so the window only shows it.", BannerKind.StopsWork,
                    new[] { new PageAction("fixture.retry", "Retry", null, new ButtonAction(() => { })) }));
                area.Show(page, null);

                Assert.True(gone.IsDisposed);
                Assert.Equal(probe, gone.Bounds);
                Assert.Equal(new[] { "fixture.info", "read-only" }, Bars(area).Select(b => b.Id).OrderBy(id => id));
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
            PageChoice choice = null, PageState state = PageState.Content, string detail = null) =>
            new WindowPage(id, "Bar schedule", emptyText: words, emptyDetail: detail, emptyAction: action, emptyChoice: choice) { State = state };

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

        // #1236 gate, tests SHOULD-1: a page's sentence reaches C's empty state through the page, and a change to the
        // sentence alone, on the same page, makes the state anew with the new sentence; the same sentence keeps it.
        [Fact]
        public void A_page_s_empty_detail_is_shown_kept_while_it_stays_and_made_anew_when_it_changes()
        {
            using (PageArea area = NewPage())
            {
                area.Show(Empty(detail: "Recognize the workbook to list its bars."), null);
                Control first = Only(area.Content);
                Assert.Equal("Recognize the workbook to list its bars.", DetailOf(first));
                area.Show(Empty(detail: "Recognize the workbook to list its bars."), null);
                Assert.Same(first, Only(area.Content));

                area.Show(Empty(detail: "Fill the inputs table to list its bars."), null);
                Control second = Only(area.Content);
                Assert.NotSame(first, second);
                Assert.Equal("Fill the inputs table to list its bars.", DetailOf(second));
            }
        }

        private static string DetailOf(Control state) =>
            Descendants(state).Single(c => c.Name == "C1.detail").Text;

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

        // #1366: WinForms' Control.Font keeps a font equal to the one it holds, so a DPI pass at the DPI C already had disposed
        // the font its banners still held, and a banner drawn after it would paint a red X ("Parameter is not valid").
        [Fact]
        public void The_same_DPI_twice_leaves_C_s_banners_a_font_they_can_draw_with()
        {
            using (PageArea area = NewPage())
            {
                area.ApplyDpi(96);
                area.ApplyDpi(96);
                Control banners = area.Controls.OfType<BannerStack>().Single();
                Assert.True(DeleteFontHandle(banners.Font.ToHfont()));

                area.ApplyDpi(192);
                Assert.True(DeleteFontHandle(banners.Font.ToHfont()));
                Assert.Equal(DpiScale.ToPixels(14, 192), banners.Font.Size);
            }
        }

        [System.Runtime.InteropServices.DllImport("gdi32.dll", EntryPoint = "DeleteObject")]
        [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
        private static extern bool DeleteFontHandle(System.IntPtr handle);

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
