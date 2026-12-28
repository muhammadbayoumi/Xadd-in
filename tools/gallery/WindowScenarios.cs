using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using mbi.platform.hosting;
using mbi.platform.window;
using mbi.window.core;
using mbiXaddin.PlatformBridge;
using Oxygen.Tokens;

namespace mbi.gallery
{
    /// <summary>
    /// The module window as the add-in builds it (ModuleBridge.Shell, ShellHost.Open): a ShellWindow with the shipped
    /// WindowView over it, the drawn frame and Windows' own calls, made inside a Per Monitor v2 block and mounted by
    /// <see cref="ShellViews.Mount"/> as ShellHost does, in Clay light and Clay dark (W-S6 part 1, #306).
    /// The sidebar holds B1a's top block and RebarX's pages as the core's tests hold its first version (W-S6 part 2b, #807):
    /// RebarX > Piles > Bar schedule, with its 3 issues as the row's sign, and Inputs. No page has a body yet, so the page
    /// shows the view's empty state. It is pictured at the root's
    /// sidebar breakpoint, one logical pixel either side (<see cref="WindowSizes.SidebarHiddenUpTo"/>, #754), and wide;
    /// then with A1's toggle pressed once it has its size, as a user presses it (W-S6 part 2a, #807): with the sidebar's
    /// icons wider than 700, and with the sidebar over the page at 700. B2, the account button at the sidebar's foot (part 2c),
    /// shows a fixture account, "Fixture User · Premium", in every state; its own states picture the longest words the
    /// licence can give, a right-to-left name, nobody signed in (the product's mark and name), and Windows' contrast colours,
    /// at 701 where the sidebar first shows.
    /// The open page, Bar schedule, has no body, so C draws its empty state: «Choose element» then «Recognize this workbook»
    /// (W-S6 part 3, #903). Part 3's own states show it with its choice open, loading, and with banners of every kind: the
    /// product's words, and fixtures marked «Fixture» where no product says them yet.
    /// Part 5's states show the account menu, the title menu and ⋯ More open, with the open page's fixture actions, and the
    /// account menu in Windows' contrast colours too (W-S6 part 5, #961).
    /// </summary>
    public static class WindowScenarios
    {
        public const string Surface = "WindowView";

        /// <summary>
        /// The sizes, in logical pixels: 700 wide hides the sidebar and 701 shows its place (Claude's: shown at 701,
        /// hidden at 700), and 1,100 by 600 is a wide window: at 150 % it is 1,650 by 900 pixels, which fits a 1,920 by
        /// 1,080 desktop with its frame and the capture's margin; 1,280 by 720 did not, and was captured clipped (#754).
        /// </summary>
        public static readonly ScenarioSize[] Sizes =
        {
            ScenarioSize.Logical(WindowSizes.SidebarHiddenUpTo, 480),
            ScenarioSize.Logical(WindowSizes.SidebarHiddenUpTo + 1, 480),
            ScenarioSize.Logical(1100, 600),
        };

        /// <summary>Wider than 700, where the toggle hides the open sidebar, or turns it to its icons where the settings say.</summary>
        public static readonly ScenarioSize[] IconSizes = { Sizes[1], Sizes[2] };

        /// <summary>At 700, where the toggle opens the sidebar over the page.</summary>
        public static readonly ScenarioSize[] OverPageSizes = { Sizes[0] };

        /// <summary>At 701, where the sidebar first shows at its full 320: B2's narrowest open row.</summary>
        public static readonly ScenarioSize[] AccountSizes = { Sizes[1] };

        /// <summary>
        /// The account every state shows: a fixture's name, and "Premium", a plan the ribbon's licence button shows
        /// (LicenseButtonView). The name is not the product's words, so it says it is a fixture.
        /// </summary>
        public static readonly ShellAccount FixtureAccount = new ShellAccount("Fixture User", "Premium");

        /// <summary>
        /// The longest words: a long fixture name, and the longest plan the licence button gives an active licence,
        /// "Premium (Unverified)" (LicenseLabels.UnverifiedSuffix).
        /// </summary>
        public static readonly ShellAccount LongAccount =
            new ShellAccount("Fixture: a registered name long enough to need the ellipsis", "Premium (Unverified)");

        /// <summary>A right-to-left name, Arabic for "test user", with a plan the licence button gives.</summary>
        public static readonly ShellAccount ArabicAccount = new ShellAccount("\u0645\u0633\u062A\u062E\u062F\u0645 \u062A\u062C\u0631\u064A\u0628\u064A", "Standard");

        public static IEnumerable<Scenario> All()
        {
            yield return Create("clay-light", PackRegistry.ClayLight, Sizes, pressToggle: false);
            yield return Create("clay-dark", PackRegistry.ClayDark, Sizes, pressToggle: false);
            // Turned off, the sidebar hides fully by default, as Claude's does (#807 -7846441125).
            yield return Create("clay-light-hidden", PackRegistry.ClayLight, IconSizes, pressToggle: true);
            yield return Create("clay-dark-hidden", PackRegistry.ClayDark, IconSizes, pressToggle: true);
            yield return Create("clay-light-icons", PackRegistry.ClayLight, IconSizes, pressToggle: true, SidebarCollapse.Icons);
            yield return Create("clay-dark-icons", PackRegistry.ClayDark, IconSizes, pressToggle: true, SidebarCollapse.Icons);
            yield return Create("clay-light-over-page", PackRegistry.ClayLight, OverPageSizes, pressToggle: true);
            yield return Create("clay-dark-over-page", PackRegistry.ClayDark, OverPageSizes, pressToggle: true);
            // B2's own states (part 2c, #807).
            yield return Create("clay-light-account-long", PackRegistry.ClayLight, AccountSizes, pressToggle: false, account: LongAccount);
            yield return Create("clay-dark-account-long", PackRegistry.ClayDark, AccountSizes, pressToggle: false, account: LongAccount);
            yield return Create("clay-light-account-arabic", PackRegistry.ClayLight, AccountSizes, pressToggle: false, account: ArabicAccount);
            yield return Create("clay-light-no-account", PackRegistry.ClayLight, AccountSizes, pressToggle: false, account: null);
            yield return Create("clay-dark-no-account", PackRegistry.ClayDark, AccountSizes, pressToggle: false, account: null);
            yield return Create("contrast", null, AccountSizes, pressToggle: false);
            // W-S6 part 3 (#903): C's empty state with its choice open, its skeleton, and its banners.
            foreach (var pack in new[] { ("clay-light", PackRegistry.ClayLight), ("clay-dark", PackRegistry.ClayDark) })
            {
                yield return Part3(pack.Item1 + "-empty-menu", pack.Item2, null, OpenChoice);
                yield return Part3(pack.Item1 + "-loading", pack.Item2, page => page.State = PageState.Loading, null);
                yield return Part3(pack.Item1 + "-banners", pack.Item2, ShowBanners, null);
                yield return Part3(pack.Item1 + "-banners-loading", pack.Item2, page => { ShowBanners(page); page.State = PageState.Loading; }, null);
                // Stage 5 round 1, S4: every kind at once (Info with two actions, a Warning that wraps, Excel busy with Retry);
                // read-only shown after the page has opened; the ×'s hover and focus; Arabic words.
                yield return Part3(pack.Item1 + "-kinds", pack.Item2, ShowKinds, null);
                yield return Part3(pack.Item1 + "-read-only-later", pack.Item2, null, ReadOnlyLater, OneSize);
                yield return Part3(pack.Item1 + "-close-hover", pack.Item2, ShowKinds, form => OnShown(form, () => Close(form).Hot = true), WideSize);
                yield return Part3(pack.Item1 + "-close-focus", pack.Item2, ShowKinds, form => OnShown(form, () => { form.Activate(); Close(form).Focus(); }), WideSize);
                yield return Part3(pack.Item1 + "-arabic", pack.Item2, ShowArabic, null);
                // The banners that scroll, scrolled to their end (round 3, R3-S2), at 700: the one that stops the work stays pinned.
                yield return Part3(pack.Item1 + "-kinds-scrolled", pack.Item2, ShowKinds, ScrollToEnd, new[] { Sizes[0] });
                // Scrolled to the end, then the Warning closed, so the rest fits: the bars start at the top again (round 4, S1).
                yield return Part3(pack.Item1 + "-kinds-scrolled-then-fits", pack.Item2, ShowKinds, ScrollThenFit, new[] { Sizes[0] });
            }
            yield return Part3("clay-light-empty-text", PackRegistry.ClayLight, page => { }, null, null, emptyText: true);
            // The empty state's heading, sentence and Primary choice, as RebarX's concept draws its first open (v5, #1224).
            yield return Part3("clay-light-empty-detail", PackRegistry.ClayLight, page => { }, null, null, emptyDetail: true);
            yield return Part3("clay-dark-empty-detail", PackRegistry.ClayDark, page => { }, null, null, emptyDetail: true);
            yield return Part3("clay-light-side-pane", PackRegistry.ClayLight, ShowKinds, OpenSidePane, WideSize);
            yield return Part3("clay-dark-side-pane", PackRegistry.ClayDark, ShowKinds, OpenSidePane, WideSize);
            yield return new Scenario(Surface, "contrast-kinds", Sizes, ShowMode.Modeless,
                () => Open(WindowTheme.Contrast(), ShowKinds, false, SidebarCollapse.Hidden, FixtureAccount), form => form.Visible, Markers, null);
            // W-S6 part 4 (#900): D and D5, as a user reaches each state.
            foreach (var pack in new[] { Tuple.Create("clay-light", PackRegistry.ClayLight), Tuple.Create("clay-dark", PackRegistry.ClayDark) })
            {
                yield return Part4(pack.Item1 + "-pane", pack.Item2, new[] { Sizes[1], Sizes[2] }, (f, v) => v.OpenTab("rebarx.issues"), null);
                yield return Part4(pack.Item1 + "-tab-menu", pack.Item2, new[] { Sizes[2] }, (f, v) => v.OpenTab("rebarx.issues"), v => v.ShowMenu("d1.open-tab", stayOpen: true));
                yield return Part4(pack.Item1 + "-move-menu", pack.Item2, new[] { Sizes[2] }, (f, v) => v.OpenTab("rebarx.issues"), v => v.ShowMenu("d1.move", stayOpen: true));
                yield return Part4(pack.Item1 + "-pane-left", pack.Item2, new[] { Sizes[2] }, (f, v) =>
                {
                    v.OpenTab("rebarx.issues");
                    Press(v.ShowMenu("d1.move"), "g6.left");
                }, null);
                yield return Part4(pack.Item1 + "-expanded", pack.Item2, new[] { Sizes[1], Sizes[2] }, (f, v) =>
                {
                    v.OpenTab("rebarx.issues");
                    Press(v.ShowMenu("d1.move"), "g6.expand");
                }, null);
                yield return Part4(pack.Item1 + "-activity", pack.Item2, new[] { Sizes[2] }, (f, v) => PressActivity(f, v), null);
            }
            // W-S6 part 5 (#961): G4 from B2, G1 from A2.1's ⌄, and A2.5's ⋯ More, each open.
            foreach (var pack in new[] { Tuple.Create("clay-light", PackRegistry.ClayLight), Tuple.Create("clay-dark", PackRegistry.ClayDark) })
            {
                yield return Part5(pack.Item1 + "-p5-account-menu", pack.Item2, new[] { Sizes[1], Sizes[2] },
                    WindowButtons.AccountId);
                yield return Part5(pack.Item1 + "-p5-title-menu", pack.Item2, new[] { Sizes[2] }, WindowButtons.TitleMenuId);
                yield return Part5(pack.Item1 + "-p5-more-menu", pack.Item2, new[] { Sizes[2] }, WindowButtons.MoreId);
            }
            yield return Part5("contrast-p5-account-menu", null, new[] { Sizes[1], Sizes[2] }, WindowButtons.AccountId);
            // #1191: A2.3 is the page's export, a split button, closed and with its chevron's menu open, in Clay (Claude's)
            // and Mint (Supabase's), light and dark, and in Windows' contrast colours.
            foreach (var pack in new[] { Tuple.Create("clay-light", PackRegistry.ClayLight), Tuple.Create("clay-dark", PackRegistry.ClayDark),
                Tuple.Create("mint-light", PackRegistry.SupabaseLight), Tuple.Create("mint-dark", PackRegistry.SupabaseDark),
                Tuple.Create("contrast", (Pack)null) })
            {
                yield return Export(pack.Item1 + "-export", pack.Item2, new[] { Sizes[1], Sizes[2] }, openMenu: false);
                yield return Export(pack.Item1 + "-export-menu", pack.Item2, new[] { Sizes[2] }, openMenu: true);
            }
        }

        // #1191: the open page with its fixture actions and its export at A2.3; the export's menu opened once the window shows,
        // as a press on its chevron opens it. The menu stays open on a desktop that is never active, as ShowMenu's stayOpen.
        private static Scenario Export(string state, Pack pack, ScenarioSize[] sizes, bool openMenu)
        {
            ToolStripSplitButton[] opened = new ToolStripSplitButton[1];
            return new Scenario(
                Surface,
                state,
                sizes,
                ShowMode.Modeless,
                () => Open(pack == null ? WindowTheme.Contrast() : WindowTheme.From(pack), null, false, SidebarCollapse.Hidden,
                    FixtureAccount, pageActions: true, export: true),
                form => form.Visible && (!openMenu || (opened[0] != null && opened[0].DropDown.Visible)),
                Markers,
                form =>
                {
                    opened[0] = null;
                    if (!openMenu) return;
                    form.Shown += (s, e) => form.BeginInvoke((Action)(() =>
                    {
                        ToolStripSplitButton split = ExportSplitOf(form);
                        split.DropDown.AutoClose = false;
                        split.ShowDropDown();
                        opened[0] = split;
                    }));
                });
        }

        /// <summary>A2.3's export split in a window the gallery built.</summary>
        public static ToolStripSplitButton ExportSplitOf(Form form)
        {
            foreach (Control part in Descendants(form))
            {
                if ((part as ToolStrip)?.Items[WindowButtons.ShareId] is ToolStripSplitButton split) return split;
            }
            throw new InvalidOperationException("The window has no export split.");
        }

        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Form, WindowView> Views =
            new System.Runtime.CompilerServices.ConditionalWeakTable<Form, WindowView>();

        // A state reached before the window shows (arrange), and a menu opened once it shows, as a press opens it.
        private static Scenario Part4(string state, Pack pack, ScenarioSize[] sizes, Action<Form, WindowView> arrange, Func<WindowView, ContextMenuStrip> menu)
        {
            ContextMenuStrip[] opened = new ContextMenuStrip[1];
            return new Scenario(
                Surface,
                state,
                sizes,
                ShowMode.Modeless,
                () => Open(WindowTheme.From(pack), null, false, SidebarCollapse.Hidden, FixtureAccount),
                form => form.Visible && (menu == null || (opened[0] != null && opened[0].Visible)),
                Markers,
                form =>
                {
                    WindowView view;
                    if (!Views.TryGetValue(form, out view)) throw new InvalidOperationException("The window has no view.");
                    opened[0] = null;
                    arrange(form, view);
                    if (menu != null) form.Shown += (s, e) => form.BeginInvoke((Action)(() => opened[0] = menu(view)));
                });
        }

        // W-S6 part 5 (#961): a menu opened once the window shows, as a press opens it, over the open page's fixture actions.
        private static Scenario Part5(string state, Pack pack, ScenarioSize[] sizes, string menuId)
        {
            ContextMenuStrip[] opened = new ContextMenuStrip[1];
            return new Scenario(
                Surface,
                state,
                sizes,
                ShowMode.Modeless,
                () => Open(pack == null ? WindowTheme.Contrast() : WindowTheme.From(pack), null, false, SidebarCollapse.Hidden,
                    FixtureAccount, pageActions: true),
                form => form.Visible && opened[0] != null && opened[0].Visible,
                Markers,
                form =>
                {
                    WindowView view;
                    if (!Views.TryGetValue(form, out view)) throw new InvalidOperationException("The window has no view.");
                    opened[0] = null;
                    form.Shown += (s, e) => form.BeginInvoke((Action)(() => opened[0] = view.ShowMenu(menuId, stayOpen: true)));
                });
        }

        // An item of a menu D1 opened, pressed as a click presses it; the menu closes, as it does after a click.
        private static void Press(ContextMenuStrip menu, string id)
        {
            ToolStripItem item = menu.Items[id] ?? throw new InvalidOperationException("The menu has no item " + id + ".");
            item.PerformClick();
            menu.Close();
        }

        // A2.4 pressed, with D5 holding RebarX's write: one running at 40 % and one done, which made the schedule.
        private static void PressActivity(Form form, WindowView view)
        {
            var runs = new ActivityList();
            var running = new ButtonSlot(ButtonScope.PerProduct, "rebarx.write-schedule", null,
                new ButtonAction((token, progress) => { progress.Report(0.4); return new System.Threading.Tasks.TaskCompletionSource<bool>().Task; }));
            running.Press();
            var done = new ButtonSlot(ButtonScope.PerProduct, "rebarx.write-schedule", null,
                new ButtonAction((token, progress) => System.Threading.Tasks.Task.FromResult(true)));
            done.Press();
            ActivityRun ended = runs.Hold("Write schedule", done.Running);
            ended.Made = new PageAction("rebarx.open-schedule", "Bar schedule", "external-link", new ButtonAction(() => { }));
            runs.Hold("Write schedule", running.Running);
            view.ShowRuns(runs);
            foreach (Control part in Descendants(form))
            {
                ToolStripItem toggle = (part as ToolStrip)?.Items["a2.activity-toggle"];
                if (toggle == null) continue;
                toggle.PerformClick();
                return;
            }
            throw new InvalidOperationException("The window has no Activity toggle.");
        }

        private static readonly ScenarioSize[] OneSize = { Sizes[1] };
        private static readonly ScenarioSize[] WideSize = { Sizes[2] };

        private static Scenario Part3(string state, Pack pack, Action<WindowPage> arrange, Action<Form> press,
            ScenarioSize[] sizes = null, bool emptyText = false, bool emptyDetail = false)
        {
            return new Scenario(Surface, state, sizes ?? Sizes, ShowMode.Modeless,
                () => Open(WindowTheme.From(pack), arrange, emptyText, SidebarCollapse.Hidden, FixtureAccount, emptyDetail: emptyDetail),
                form => form.Visible, Markers, press);
        }

        // What the gallery holds of each window it opens: its view and the page it shows, so a scenario can change the page
        // after it has opened and redraw, as a product does.
        private sealed class Held
        {
            public WindowView View;
            public WindowPage Page;
            public ShellViewInfo Info;
        }

        private static void OnShown(Form form, Action act)
        {
            if (form.Visible) act();
            else form.Shown += (s, e) => form.BeginInvoke(act);
        }

        // Fixtures, each marked «Fixture» in the picture: no product says these yet. «Retry» is E1's word (E1.1, #306 -7741492319).
        private static void ShowKinds(WindowPage page)
        {
            var none = new ButtonAction(() => { });
            page.Show(new PageBanner("fixture.info", "Fixture: 3 piles have no bar schedule yet.", BannerKind.Info, new[]
            {
                new PageAction("fixture.make", "Fixture: Make schedules", null, none),
                new PageAction("fixture.show", "Fixture: Show piles", null, none),
            }));
            page.Show(new PageBanner("fixture.lists-left-out",
                "Fixture: 2 choice lists were left out of the new tables, because the workbook already holds names they need: Bar mark and Shape code.",
                BannerKind.Warning, new[] { new PageAction("fixture.show-lists", "Fixture: Show the lists", null, none) }));
            page.Show(new PageBanner("fixture.busy", "Fixture: Excel is busy: a cell is being edited.", BannerKind.StopsWork,
                new[] { new PageAction("fixture.retry", "Retry", null, none) }));
        }

        // The words lead with Arabic, so the first strong letter is right to left; «Fixture» follows them.
        private static void ShowArabic(WindowPage page)
        {
            page.Show(new PageBanner("fixture.ar", "تُركت قائمتا اختيار خارج الجداول الجديدة: علامة السيخ وكود الشكل. (Fixture)",
                BannerKind.Warning, new[] { new PageAction("fixture.ar.show", "اعرض القوائم (Fixture)", null, new ButtonAction(() => { })) }));
        }

        // Read-only arrives after the page has opened: the product shows its banner and redraws; «Recognize this workbook»
        // then reads its place again and is drawn inactive (stage 5 round 1, M2).
        private static void ReadOnlyLater(Form form)
        {
            var held = (Held)form.Tag;
            OnShown(form, () =>
            {
                held.Page.Show(new PageBanner("read-only", "The workbook is read-only, so the window only shows it.", BannerKind.StopsWork));
                held.View.Redraw(held.Info);
            });
        }

        // D, the side pane, open beside the page: the narrowest page (#891). WidthRoot is the view's; reached by its type.
        private static void OpenSidePane(Form form)
        {
            foreach (Control part in Descendants(form))
            {
                if (part.GetType().Name != "WidthRoot") continue;
                Action<WidthShare> open = s => s.OpenSidePane();
                part.GetType().GetMethod("Change").Invoke(part, new object[] { open });
                return;
            }
            throw new InvalidOperationException("The window has no WidthRoot.");
        }

        private static void ScrollToEnd(Form form)
        {
            OnShown(form, () =>
            {
                foreach (Control part in Descendants(form))
                    if (part is ScrollableControl area && area.AutoScroll && part.Parent?.GetType().Name == "BannerStack")
                        area.AutoScrollPosition = new Point(0, 100000);
            });
        }

        private static void ScrollThenFit(Form form)
        {
            ScrollToEnd(form);
            var held = (Held)form.Tag;
            OnShown(form, () => form.BeginInvoke((Action)(() =>
            {
                held.Page.Close("fixture.lists-left-out");
                held.View.Redraw(held.Info);
            })));
        }

        private static BannerCloseHandle Close(Form form)
        {
            foreach (Control part in Descendants(form))
                if (part.Name == "C1.close") return new BannerCloseHandle(part);
            throw new InvalidOperationException("The page has no ×.");
        }

        // The × is the platform's own control; its Hot is set through reflection, for the picture only.
        private sealed class BannerCloseHandle
        {
            private readonly Control _part;
            public BannerCloseHandle(Control part) { _part = part; }
            public bool Hot
            {
                set
                {
                    _part.GetType().GetProperty("Hot", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                        .SetValue(_part, value);
                }
            }
            public void Focus() => _part.Focus();
        }

        // The product's own words: EditService's refusal (platform/mbi.project.core/Editing/EditService.cs:99). The warning is a
        // fixture, marked so: ExcelTableCreation's ChoiceListsLeftOut has no sentence yet (#903 -7863016354, point 5).
        private static void ShowBanners(WindowPage page)
        {
            page.Show(new PageBanner("read-only", "The workbook is read-only, so the window only shows it.", BannerKind.StopsWork));
            page.Show(new PageBanner("lists-left-out", "Fixture: 2 choice lists were left out of the new tables: Bar mark and Shape code.",
                BannerKind.Warning, new[] { new PageAction("fixture.show-lists", "Fixture: Show the lists", null, new ButtonAction(() => { })) }));
        }

        // C1's choice, found by its name and pressed as a click presses it: its menu opens under it.
        private static void OpenChoice(Form form)
        {
            foreach (Control part in Descendants(form))
            {
                if (part.Name != "C1.choice") continue;
                // A menu opens over a shown window only: pressed once the window has shown, as a user presses it.
                var choice = (Button)part;
                if (form.Visible) choice.PerformClick();
                else form.Shown += (s, e) => form.BeginInvoke((Action)choice.PerformClick);
                return;
            }
            throw new InvalidOperationException("The page has no choice to open.");
        }

        private static Scenario Create(string state, Pack pack, ScenarioSize[] sizes, bool pressToggle,
            SidebarCollapse collapse = SidebarCollapse.Hidden, ShellAccount account = null)
        {
            // A state that names no account shows the fixture's; the no-account states pass null on purpose.
            ShellAccount shown = state.EndsWith("-no-account", StringComparison.Ordinal) ? null : account ?? FixtureAccount;
            // No pack: Windows' contrast colours, as the add-in draws the window while a contrast theme is on.
            return new Scenario(
                Surface,
                state,
                sizes,
                ShowMode.Modeless,
                () => Open(pack == null ? WindowTheme.Contrast() : WindowTheme.From(pack), null, false, collapse, shown),
                form => form.Visible,
                Markers,
                pressToggle ? PressToggle : (Action<Form>)null);
        }

        // A1's sidebar toggle, found by its id in the button list (#267) and pressed as a click presses it.
        private static void PressToggle(Form form)
        {
            foreach (Control part in Descendants(form))
            {
                var strip = part as ToolStrip;
                ToolStripItem toggle = strip?.Items[WindowButtons.SidebarToggleId];
                if (toggle == null) continue;
                toggle.PerformClick();
                return;
            }
            throw new InvalidOperationException("The window has no sidebar toggle to press.");
        }

        private static Form Open(WindowTheme theme, Action<WindowPage> arrange, bool emptyText, SidebarCollapse collapse,
            ShellAccount account, bool pageActions = false, bool emptyDetail = false, bool export = false)
        {
            // A shell window always has an owner (Excel's window in the add-in); here a hidden form that is never shown.
            var owner = new Form { ShowInTaskbar = false };
            ShellWindow window = null;
            WindowView view = null;
            try
            {
                // Everything is made inside the block, as ShellHost makes it: a handle made after it would be System aware (#545).
                using (DpiContext.Enter(DpiAwareness.PerMonitorV2, NativeDpiApi.Instance))
                {
                    window = new ShellWindow(NativeShellWindowApi.Instance, owner.Handle, WindowSizes.MinimumWidth, WindowSizes.MinimumHeight);
                    IntPtr unused = window.Handle;
                    view = new WindowView(window, theme, StillFrameApi.Instance);
                    WindowPage schedule;
                    WindowContent content = RebarX(arrange, emptyText, out schedule, pageActions, emptyDetail, export);
                    var info = new ShellViewInfo("RebarX", null, "Piles.xlsx", account);
                    ShellViews.Mount(window, view, content, new NoBodies(content), info);
                    // The scenario's collapse mode; F's Window row will set it in the add-in (#807 -7846513733, -7861734826).
                    view.SidebarCollapse = collapse;
                    window.Tag = new Held { View = view, Page = schedule, Info = info };
                }
                WindowView shown = view;
                Views.Add(window, view);
                window.Disposed += (s, e) =>
                {
                    shown.Dispose();
                    owner.Dispose();
                };
                return window;
            }
            catch
            {
                view?.Dispose();
                window?.Dispose();
                owner.Dispose();
                throw;
            }
        }

        /// <summary>
        /// RebarX's groups as the core's tests hold its first version (RebarXFirstVersionTests): its pages, no body. The open
        /// page carries its empty state's choice and action, as 6e2 holds them (#497). The part 5 states give the open page
        /// three fixture actions, a main one and two for ⋯ More (W-S6 part 5, #961). With <paramref name="emptyDetail"/>,
        /// the empty state draws a heading, a sentence under it and a Primary choice, as RebarX's concept's first open (v5,
        /// #1224). With <paramref name="export"/>, the page has an export at A2.3, in the owner's words for RebarX's (#1191):
        /// «Export PDF», with «Export CAD (DWG + DXF)» in its chevron's menu, as #1194's mock-up drew it.
        /// </summary>
        private static WindowContent RebarX(Action<WindowPage> arrange, bool emptyText, out WindowPage schedule,
            bool pageActions = false, bool emptyDetail = false, bool export = false)
        {
            // The empty state's choice and action, as RebarXFirstVersionTests holds them: Choose element (Pile, Footing), then
            // Recognize this workbook (6e2, #497).
            var none = new ButtonAction(() => { });
            var choose = new PageChoice("rebarx.choose-element", "Choose element", null, new[]
            {
                new PageAction("rebarx.element.pile", "Pile", null, none),
                new PageAction("rebarx.element.footing", "Footing", null, none),
            }, emptyDetail ? ButtonEmphasis.Primary : ButtonEmphasis.Secondary);
            // Recognize this workbook cannot act while a banner stops the work: a fixture of what a product's CanRun says.
            WindowPage page = null;
            var recognize = new ButtonAction(() => { }, () => !page.Banners.Any(b => b.Kind == BannerKind.StopsWork));
            // The open page's actions, fixtures marked so, as no product gives a page any yet (W-S6 part 5, #961): the main one
            // for A2.2, then ⋯ More's, the first with an icon.
            PageAction[] actions = null;
            if (pageActions)
                actions = new[]
                {
                    new PageAction("fixture.write", "Fixture: Write schedule", null, new ButtonAction(() => { }, emphasis: ButtonEmphasis.Primary)),
                    new PageAction("fixture.recognize", "Fixture: Recognize again", "rotate-cw", new ButtonAction(() => { })),
                    new PageAction("fixture.copy", "Fixture: Copy the schedule", null, new ButtonAction(() => { })),
                };
            page = new WindowPage("rebarx.schedule", "Bar schedule",
                actions: actions,
                emptyText: emptyDetail ? "Fixture: No RebarX element in this workbook"
                    : emptyText ? "Fixture: This workbook has no RebarX tables yet. Choose an element, then recognize the workbook." : null,
                opensWithTab: "rebarx.issues",
                emptyAction: new PageAction("rebarx.recognize", "Recognize this workbook", null, recognize), emptyChoice: choose,
                emptyDetail: emptyDetail
                    ? "Fixture: Choose an element to create its tables, or recognize a workbook that RebarX made before." : null,
                export: export
                    ? new PageAction("fixture.export-pdf", "Export PDF", null, new ButtonAction(() => { }),
                        new[] { new PageAction("fixture.export-cad", "Export CAD (DWG + DXF)", null, new ButtonAction(() => { })) })
                    : null) { Count = 3 };
            arrange?.Invoke(page);
            schedule = page;
            var inputs = new WindowPage("rebarx.inputs", "Inputs");
            var piles = new PageElement("rebarx.piles", "Piles", new[] { page, inputs });
            // The side pane's tabs, as the core's tests hold RebarX's first version (RebarXFirstVersionTests); W-S6 part 4 (#900).
            var issues = new SideTab("rebarx.issues", "Issues", new[]
            {
                new PageAction("rebarx.issues.refresh", "Check again", null, new ButtonAction(() => { })),
                new PageAction("rebarx.issues.go-to", "Go to the cell", null, new ButtonAction(() => { }, emphasis: ButtonEmphasis.Primary)),
            });
            var tabs = new[]
            {
                issues,
                new SideTab("rebarx.details", "Details"),
                new SideTab("rebarx.help", "Help"),
                new SideTab("rebarx.drawing", "Drawing", inactive: InactiveReason.NotDecided),
            };
            return new WindowContent(new[] { new PageGroup("rebarx", "RebarX", PageGroupKind.Module, new[] { piles }) }, tabs);
        }

        /// <summary>The window, then each part of the view by its type.</summary>
        private static IEnumerable<Marker> Markers(Form form)
        {
            yield return new Marker("The window", form);
            foreach (Control part in Descendants(form))
            {
                string type = part.GetType().Name;
                if (type == "TopRow" || type == "CaptionButtons" || type == "StatusLine" || type == "WidthRoot"
                    || type == "BannerBar" || type == "EmptyState" || type == "Skeleton")
                    yield return new Marker(type, part);
                // B1a while B takes a width, and B1b while B is wider than its icons. Read from B's width, not Visible: a form
                // that is not shown reads every part as not visible (#872's gate, tests SHOULD-5).
                else if (part.Name == "B1a" && SidebarWidth(part) > 0) yield return new Marker("B1a", part);
                // B2, the account button's foot, while B takes a width (part 2c).
                else if (part.Name == "B2" && SidebarWidth(part) > 0) yield return new Marker("B2", part);
                else if (type == "PageTree" && SidebarWidth(part) > DpiScale.ToPixels(WindowSizes.SidebarCompactWidth, DpiOf(form)))
                    yield return new Marker("B1b", part);
                // D and D5 (W-S6 part 4, #900): D1, D2 and D3 in the pane, D1.end in the top row, and D5, while they take a width;
                // A2 and A2.end (W-S6 part 5, #961): the open page's title, and its actions, while they take a width.
                else if ((part.Name == "D1" || part.Name == "D1.end" || part.Name == "D2" || part.Name == "D3"
                    || part.Name == "A2" || part.Name == "A2.end") && part.Width > 0)
                    yield return new Marker(part.Name, part);
                else if (part.AccessibleName == "Activity" && part.Width > 0) yield return new Marker("D5", part);
                // B, D and D5's places, by the names they are read by, while they take a width.
                else if (part.AccessibleName == "Sidebar" && part.Width > 0) yield return new Marker("Sidebar", part);
            }
        }

        // B's place: the sidebar's parent, named Sidebar for screen readers.
        private static int SidebarWidth(Control part)
        {
            for (Control c = part.Parent; c != null; c = c.Parent)
                if (c.AccessibleName == "Sidebar") return c.Width;
            return 0;
        }

        private static int DpiOf(Form form) => (form as ShellWindow)?.Dpi ?? DpiScale.Default;

        private static IEnumerable<Control> Descendants(Control parent)
        {
            foreach (Control child in parent.Controls)
            {
                yield return child;
                foreach (Control grandchild in Descendants(child)) yield return grandchild;
            }
        }

        /// <summary>
        /// Windows' own frame calls, with «Animation effects» read as off: C's skeleton is captured still, whatever the
        /// desktop's setting (#903 -7863016354, point 6).
        /// </summary>
        private sealed class StillFrameApi : IWindowFrameApi
        {
            public static readonly StillFrameApi Instance = new StillFrameApi();
            private static readonly IWindowFrameApi Native = NativeWindowFrameApi.Instance;

            public IntPtr DefWindowProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam) => Native.DefWindowProc(hwnd, msg, wParam, lParam);
            public int ResizeFrameHeight(IntPtr hwnd) => Native.ResizeFrameHeight(hwnd);
            public int ResizeFrameWidth(IntPtr hwnd) => Native.ResizeFrameWidth(hwnd);
            public int ResizeCornerWidth(IntPtr hwnd) => Native.ResizeCornerWidth(hwnd);
            public bool IsMaximized(IntPtr hwnd) => Native.IsMaximized(hwnd);
            public void FrameChanged(IntPtr hwnd) => Native.FrameChanged(hwnd);
            public bool SetEdgeColour(IntPtr hwnd, Color colour) => Native.SetEdgeColour(hwnd, colour);
            public bool SetCorner(IntPtr hwnd) => Native.SetCorner(hwnd);
            public void SystemCommand(IntPtr hwnd, int command) => Native.SystemCommand(hwnd, command);
            public void TrackNonClientLeave(IntPtr hwnd) => Native.TrackNonClientLeave(hwnd);
            public void SetExplorerLook(IntPtr hwnd, bool on, bool dark) => Native.SetExplorerLook(hwnd, on, dark);
            public bool AnimatesClientArea() => false;
            public bool SetTaskbarIdentity(IntPtr hwnd, string id) => Native.SetTaskbarIdentity(hwnd, id);
        }

        /// <summary>No product body: every page and tab has none, so the view draws the open page's empty state.</summary>
        private sealed class NoBodies : IShellContent
        {
            private readonly WindowContent _content;

            public NoBodies(WindowContent content)
            {
                _content = content;
            }

            // The product's own content, which the view reads again at each Redraw.
            public WindowContent Content => _content;

            public Control CreatePageBody(string pageId) => null;

            public Control CreateTabBody(string tabId) => null;

            public System.Threading.Tasks.Task<mbi.platform.validation.FindingSet> ValidateAsync(mbi.platform.editing.WorkbookSnapshot snapshot,
                System.Threading.CancellationToken cancellation) => System.Threading.Tasks.Task.FromResult(mbi.platform.validation.FindingSet.Empty);

            public void Dispose()
            {
            }
        }
    }
}
