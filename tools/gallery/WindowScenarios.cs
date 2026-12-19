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
    /// (W-S6 part 3, #903). Part 3's own states show it with its choice open, loading, and with words of its own, a fixture
    /// marked «Fixture».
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
            // W-S6 part 3 (#903): C's empty state with its choice open, and its skeleton.
            foreach (var pack in new[] { ("clay-light", PackRegistry.ClayLight), ("clay-dark", PackRegistry.ClayDark) })
            {
                yield return Part3(pack.Item1 + "-empty-menu", pack.Item2, null, OpenChoice);
                yield return Part3(pack.Item1 + "-loading", pack.Item2, page => page.State = PageState.Loading, null);
            }
            // MOCK (#961): part 5's states, F and the menus G. Round 2: the floor (600 by 400), A2 and its ⋯ More, G2 as
            // #887's confirm, own items at 0, 1 and many, a long title, the live theme, Mint and the contrast theme.
            ScenarioSize floor = ScenarioSize.Logical(WindowSizes.MinimumWidth, 400);
            ScenarioSize wide = Sizes[2];
            ScenarioSize[] all = { floor, Sizes[0], wide };
            ScenarioSize[] floorWide = { floor, wide };
            ScenarioSize[] only = { wide };
            foreach (var pack in new[] { Tuple.Create("clay-light", PackRegistry.ClayLight), Tuple.Create("clay-dark", PackRegistry.ClayDark) })
            {
                Func<WindowTheme> t = () => WindowTheme.From(pack.Item2);
                string p = pack.Item1 + "-p5-";
                yield return Part5(p + "account-menu", t, v => Highlight(Call(v, "OpenAccountMenu")), new[] { Sizes[1], wide });
                // At 700 and below the sidebar is hidden, so G4 opens from B2 once the toggle shows the sidebar over the page
                // (round 2, MUST 2).
                yield return Part5(p + "account-menu-over-page", t, v => { PressToggle(FormOf(v)); FormOf(v).BeginInvoke((Action)(() => Highlight(Call(v, "OpenAccountMenu")))); }, new[] { floor });
                yield return Part5(p + "account-menu-own", t, v => { Call(v, "PutOwnFixture", 0, 2, null); Call(v, "OpenAccountMenu"); }, only);
                yield return Part5(p + "title-menu", t, v => Call(v, "OpenTitleMenu"), floorWide);
                yield return Part5(p + "title-menu-own-1", t, v => { Call(v, "PutOwnFixture", 1, 0, "Fixture: Read 2 minutes ago"); Call(v, "OpenTitleMenu"); }, only);
                yield return Part5(p + "title-menu-own-3", t, v => { Call(v, "PutOwnFixture", 3, 0, "Fixture: Read 2 minutes ago"); Call(v, "OpenTitleMenu"); }, only);
                yield return Part5(p + "more-menu", t, v => Call(v, "OpenMoreMenu"), floorWide);
                yield return Part5(p + "g2-confirm-887", t, v => ConfirmOver(v), only);
                yield return Part5(p + "settings-appearance", t, v => Call(v, "OpenSettings", (object)null), all);
                yield return Part5(p + "settings-accessibility", t, v => Call(v, "OpenSettings", "f2.accessibility"), floorWide);
                yield return Part5(p + "settings-language", t, v => Call(v, "OpenSettings", "f2.language"), floorWide);
                yield return Part5(p + "settings-window", t, v => Call(v, "OpenSettings", "f2.window"), all);
                yield return Part5(p + "settings-about", t, v => Call(v, "OpenSettings", "f2.about"), floorWide);
                yield return Part5(p + "settings-search", t, v => Search(Call(v, "OpenSettings", (object)null), "side"), floorWide);
                yield return Part5(p + "settings-search-one", t, v => Search(Call(v, "OpenSettings", (object)null), "banner"), only);
                yield return Part5(p + "settings-search-none", t, v => Search(Call(v, "OpenSettings", (object)null), "grid"), only);
                yield return Part5(p + "settings-native-sections", t, v => Native(v), only);
            }
            // The longest title RebarX's fixture can hold, at the floor and at 700 (round 1, SHOULD 12).
            yield return Part5("clay-light-p5-long-title", () => WindowTheme.From(PackRegistry.ClayLight), v => { }, new[] { floor, Sizes[0] }, LongTitle);
            // Theme chosen inside F (Light to Dark), and Office's theme changed while F is open (Dark to Light) (round 1, MUST 9).
            yield return Part5("clay-light-p5-settings-theme-chosen-dark", () => WindowTheme.From(PackRegistry.ClayLight),
                v => Choose(Call(v, "OpenSettings", (object)null), "Dark"), only);
            yield return Part5("clay-dark-p5-settings-office-turned-light", () => WindowTheme.From(PackRegistry.ClayDark),
                v => { Call(v, "OpenSettings", (object)null); v.ApplyTheme(WindowTheme.From(PackRegistry.ClayLight)); }, only);
            // Mint (Supabase's pack) and Windows' contrast theme (round 1, MUST 3).
            foreach (var pack in new[] { Tuple.Create<string, Func<WindowTheme>>("mint-light", () => WindowTheme.From(PackRegistry.SupabaseLight)),
                Tuple.Create<string, Func<WindowTheme>>("mint-dark", () => WindowTheme.From(PackRegistry.SupabaseDark)),
                Tuple.Create<string, Func<WindowTheme>>("contrast", WindowTheme.Contrast) })
            {
                string p = pack.Item1 + "-p5-";
                yield return Part5(p + "account-menu", pack.Item2, v => Highlight(Call(v, "OpenAccountMenu")), only);
                yield return Part5(p + "settings-appearance", pack.Item2, v => Call(v, "OpenSettings", (object)null), only);
                yield return Part5(p + "settings-window", pack.Item2, v => Call(v, "OpenSettings", "f2.window"), only);
            }
            yield return Part3("clay-light-empty-text", PackRegistry.ClayLight, page => { }, null, null, emptyText: true);
        }

        private static Scenario Part3(string state, Pack pack, Action<WindowPage> arrange, Action<Form> press,
            ScenarioSize[] sizes = null, bool emptyText = false)
        {
            return new Scenario(Surface, state, sizes ?? Sizes, ShowMode.Modeless, () => Open(WindowTheme.From(pack), arrange, emptyText, SidebarCollapse.Hidden, FixtureAccount),
                form => form.Visible, Markers, press);
        }

        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Form, WindowView> Views =
            new System.Runtime.CompilerServices.ConditionalWeakTable<Form, WindowView>();

        // The longest page title the fixture holds: a Piles page named as a long element and sheet would name it.
        private const string LongTitle = "Fixture: Bar schedule of bored piles P1 to P48, foundation level, grid lines A to K";

        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Form, Form> Confirms =
            new System.Runtime.CompilerServices.ConditionalWeakTable<Form, Form>();

        private static Scenario Part5(string state, Func<WindowTheme> theme, Action<WindowView> press, ScenarioSize[] sizes, string title = null)
        {
            return new Scenario(Surface, state, sizes, ShowMode.Modeless,
                () => { Form f = Open(theme(), title == null ? null : (Action<WindowPage>)null, false, SidebarCollapse.Hidden, FixtureAccount, title); return f; },
                form => form.Visible && (!Confirms.TryGetValue(form, out Form c) || c.Opacity >= 1.0), Part5Markers, form =>
                {
                    WindowView view;
                    if (!Views.TryGetValue(form, out view)) throw new InvalidOperationException("No view for the window.");
                    if (form.Visible) press(view);
                    else form.Shown += (s, e) => form.BeginInvoke((Action)(() => press(view)));
                });
        }

        // Part 5's markers: the window, then the open menu's items or the sheet's parts.
        private static IEnumerable<Marker> Part5Markers(Form form)
        {
            yield return new Marker("The window", form);
            WindowView view;
            if (!Views.TryGetValue(form, out view)) yield break;
            object opened = typeof(WindowView).GetProperty("Opened", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(view);
            if (Confirms.TryGetValue(form, out Form confirm))
            {
                yield return new Marker("G2: #887's confirm, drawn by today's ModernDialog (#822); part 5 builds none", confirm);
                yield break;
            }
            if (opened is ToolStripDropDown menu)
            {
                yield return new Marker(menu.AccessibleName + " menu", menu);
                yield break;
            }
            if (opened is Form sheet)
            {
                yield return new Marker("F, Settings", sheet);
                var parts = (IEnumerable<Control>)sheet.GetType().GetMethod("Parts", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(sheet, null);
                foreach (Control part in parts) yield return new Marker(part.Name.Length > 0 ? part.Name : part.AccessibleName ?? part.GetType().Name, part);
            }
        }

        // The view's part-5 calls are internal to mbi.platform: called by name, as the gallery reads Pulses.
        private static object Call(WindowView view, string name, params object[] args) =>
            typeof(WindowView).GetMethod(name, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(view, args);

        // G2 over the window: the dialog family's confirm (#887), today's ModernDialog with SX-367's named action (#822).
        // Its words are a fixture for G1's Delete, which is inactive: the picture shows where G2 sits, not a decided text.
        private static void ConfirmOver(WindowView view)
        {
            Form window = null;
            foreach (Form f in Application.OpenForms) if (f is ShellWindow && Views.TryGetValue(f, out WindowView v) && v == view) window = f;
            Form dialog = DialogScenarios.Buzzless(new mbiXaddin.Infrastructure.UI.ModernDialog(
                "Fixture: The page and its tables are removed from this workbook.", "Delete \u201CBar schedule\u201D?", "Delete page"));
            dialog.StartPosition = FormStartPosition.Manual;
            dialog.Shown += (s, e) => dialog.Location = new Point(window.Left + (window.Width - dialog.Width) / 2, window.Top + (window.Height - dialog.Height) / 2);
            Confirms.Add(window, dialog);
            dialog.Show(window);
        }

        private static Form FormOf(WindowView view)
        {
            foreach (Form f in Application.OpenForms) if (f is ShellWindow && Views.TryGetValue(f, out WindowView v) && v == view) return f;
            throw new InvalidOperationException("No window for the view.");
        }

        // The keyboard's highlight on Settings, as a press of the Down key puts it (round 1, MUST 7; #968).
        private static void Highlight(object menu)
        {
            var strip = (ToolStripDropDown)menu;
            foreach (ToolStripItem item in strip.Items) if (item.Name == "g4.settings") item.Select();
        }

        private static void Native(WindowView view)
        {
            Type sheet = typeof(WindowView).Assembly.GetType("mbi.platform.window.SettingsSheet");
            System.Reflection.FieldInfo flag = sheet.GetField("NativeSections", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
            flag.SetValue(null, true);
            try { Call(view, "OpenSettings", (object)null); } finally { flag.SetValue(null, false); }
        }

        private static void Choose(object sheet, string choice) =>
            sheet.GetType().GetMethod("ChooseTheme", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(sheet, new object[] { choice });

        private static void Search(object sheet, string words) =>
            sheet.GetType().GetMethod("SearchFor", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public).Invoke(sheet, new object[] { words });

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
            ShellAccount account, string title = null)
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
                    WindowContent content = RebarX(arrange, emptyText, title);
                    ShellViews.Mount(window, view, content, new NoBodies(content), new ShellViewInfo("RebarX", null, "Piles.xlsx", account));
                    // The scenario's collapse mode; F's Window row will set it in the add-in (#807 -7846513733, -7861734826).
                    view.SidebarCollapse = collapse;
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
        /// page carries its empty state's choice and action, as 6e2 holds them (#497).
        /// </summary>
        private static WindowContent RebarX(Action<WindowPage> arrange, bool emptyText, string title = null)
        {
            // The empty state's choice and action, as RebarXFirstVersionTests holds them: Choose element (Pile, Footing), then
            // Recognize this workbook (6e2, #497).
            var none = new ButtonAction(() => { });
            var choose = new PageChoice("rebarx.choose-element", "Choose element", null, new[]
            {
                new PageAction("rebarx.element.pile", "Pile", null, none),
                new PageAction("rebarx.element.footing", "Footing", null, none),
            });
            // MOCK (#961, round 2): the page's actions as RebarXFirstVersionTests holds them, so A2.2 holds Write schedule and
            // ⋯ More holds Check the inputs and Export the schedule.
            var actions = new[]
            {
                new PageAction("rebarx.check", "Check the inputs", null, none),
                new PageAction("rebarx.write-schedule", "Write schedule", null, new ButtonAction(() => { }, emphasis: ButtonEmphasis.Primary)),
                new PageAction("rebarx.export", "Export the schedule", null, none),
            };
            var page = new WindowPage("rebarx.schedule", title ?? "Bar schedule", actions: actions,
                emptyText: emptyText ? "Fixture: This workbook has no RebarX tables yet. Choose an element, then recognize the workbook." : null,
                emptyAction: new PageAction("rebarx.recognize", "Recognize this workbook", null, none), emptyChoice: choose) { Count = 3 };
            arrange?.Invoke(page);
            var inputs = new WindowPage("rebarx.inputs", "Inputs");
            var piles = new PageElement("rebarx.piles", "Piles", new[] { page, inputs });
            return new WindowContent(new[] { new PageGroup("rebarx", "RebarX", PageGroupKind.Module, new[] { piles }) });
        }

        /// <summary>The window, then each part of the view by its type.</summary>
        private static IEnumerable<Marker> Markers(Form form)
        {
            yield return new Marker("The window", form);
            foreach (Control part in Descendants(form))
            {
                string type = part.GetType().Name;
                if (type == "TopRow" || type == "CaptionButtons" || type == "StatusLine" || type == "WidthRoot"
                    || type == "EmptyState" || type == "Skeleton")
                    yield return new Marker(type, part);
                // B1a while B takes a width, and B1b while B is wider than its icons. Read from B's width, not Visible: a form
                // that is not shown reads every part as not visible (#872's gate, tests SHOULD-5).
                else if (part.Name == "B1a" && SidebarWidth(part) > 0) yield return new Marker("B1a", part);
                // B2, the account button's foot, while B takes a width (part 2c).
                else if (part.Name == "B2" && SidebarWidth(part) > 0) yield return new Marker("B2", part);
                else if (type == "PageTree" && SidebarWidth(part) > DpiScale.ToPixels(WindowSizes.SidebarCompactWidth, DpiOf(form)))
                    yield return new Marker("B1b", part);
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
            public void SystemCommand(IntPtr hwnd, int command) => Native.SystemCommand(hwnd, command);
            public void TrackNonClientLeave(IntPtr hwnd) => Native.TrackNonClientLeave(hwnd);
            public void SetExplorerLook(IntPtr hwnd, bool on, bool dark) => Native.SetExplorerLook(hwnd, on, dark);
            public bool AnimatesClientArea() => false;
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
