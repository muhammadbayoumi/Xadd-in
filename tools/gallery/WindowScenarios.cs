using System;
using System.Collections.Generic;
using System.Drawing;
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
        }

        private static Scenario Create(string state, Pack pack, ScenarioSize[] sizes, bool pressToggle,
            SidebarCollapse collapse = SidebarCollapse.Hidden, ShellAccount account = null)
        {
            // A state that names no account shows the fixture's; the no-account states pass null on purpose.
            ShellAccount shown = state.EndsWith("-no-account", StringComparison.Ordinal) ? null : account ?? FixtureAccount;
            return new Scenario(
                Surface,
                state,
                sizes,
                ShowMode.Modeless,
                () => Open(pack, collapse, shown),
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

        private static Form Open(Pack pack, SidebarCollapse collapse, ShellAccount account)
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
                    // No pack: Windows' contrast colours, as the add-in draws the window while a contrast theme is on.
                    WindowTheme theme = pack == null ? WindowTheme.Contrast() : WindowTheme.From(pack);
                    view = new WindowView(window, theme, NativeWindowFrameApi.Instance);
                    ShellViews.Mount(window, view, RebarX(), new NoBodies(),
                        new ShellViewInfo("RebarX", null, "Piles.xlsx", account));
                    // The scenario's collapse mode; F's Window row will set it in the add-in (#807 -7846513733, -7861734826).
                    view.SidebarCollapse = collapse;
                }
                WindowView shown = view;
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

        /// <summary>RebarX's groups as the core's tests hold its first version (RebarXFirstVersionTests): its pages, no body.</summary>
        private static WindowContent RebarX()
        {
            var schedule = new WindowPage("rebarx.schedule", "Bar schedule") { Count = 3 };
            var inputs = new WindowPage("rebarx.inputs", "Inputs");
            var piles = new PageElement("rebarx.piles", "Piles", new[] { schedule, inputs });
            return new WindowContent(new[] { new PageGroup("rebarx", "RebarX", PageGroupKind.Module, new[] { piles }) });
        }

        /// <summary>The window, then each part of the view by its type.</summary>
        private static IEnumerable<Marker> Markers(Form form)
        {
            yield return new Marker("The window", form);
            foreach (Control part in Descendants(form))
            {
                string type = part.GetType().Name;
                if (type == "TopRow" || type == "CaptionButtons" || type == "StatusLine" || type == "WidthRoot")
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

        /// <summary>No product content: every page and tab has no body, so the view draws its empty page.</summary>
        private sealed class NoBodies : IShellContent
        {
            public WindowContent Content => new WindowContent(new PageGroup[0]);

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
