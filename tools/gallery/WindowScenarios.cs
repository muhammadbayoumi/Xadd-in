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
    /// icons wider than 700, and with the sidebar over the page at 700.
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

        /// <summary>Wider than 700, where the toggle turns the open sidebar to its icons.</summary>
        public static readonly ScenarioSize[] IconSizes = { Sizes[1], Sizes[2] };

        /// <summary>At 700, where the toggle opens the sidebar over the page.</summary>
        public static readonly ScenarioSize[] OverPageSizes = { Sizes[0] };

        public static IEnumerable<Scenario> All()
        {
            yield return Create("clay-light", PackRegistry.ClayLight, Sizes, pressToggle: false);
            yield return Create("clay-dark", PackRegistry.ClayDark, Sizes, pressToggle: false);
            yield return Create("clay-light-icons", PackRegistry.ClayLight, IconSizes, pressToggle: true);
            yield return Create("clay-dark-icons", PackRegistry.ClayDark, IconSizes, pressToggle: true);
            yield return Create("clay-light-over-page", PackRegistry.ClayLight, OverPageSizes, pressToggle: true);
            yield return Create("clay-dark-over-page", PackRegistry.ClayDark, OverPageSizes, pressToggle: true);
            // W-S6 part 3 (#903): C's empty state with its choice open, its skeleton, and its banners.
            foreach (var pack in new[] { ("clay-light", PackRegistry.ClayLight), ("clay-dark", PackRegistry.ClayDark) })
            {
                yield return Part3(pack.Item1 + "-empty-menu", pack.Item2, null, OpenChoice);
                yield return Part3(pack.Item1 + "-loading", pack.Item2, page => page.State = PageState.Loading, null);
                yield return Part3(pack.Item1 + "-banners", pack.Item2, ShowBanners, null);
                yield return Part3(pack.Item1 + "-banners-loading", pack.Item2, page => { ShowBanners(page); page.State = PageState.Loading; }, null);
            }
        }

        private static Scenario Part3(string state, Pack pack, Action<WindowPage> arrange, Action<Form> press)
        {
            return new Scenario(Surface, state, Sizes, ShowMode.Modeless, () => Open(pack, arrange), form => form.Visible, Markers, press);
        }

        // The product's own words: EditService's refusal (platform/mbi.platform/Editing/EditService.cs:99). The warning is a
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

        private static Scenario Create(string state, Pack pack, ScenarioSize[] sizes, bool pressToggle)
        {
            return new Scenario(
                Surface,
                state,
                sizes,
                ShowMode.Modeless,
                () => Open(pack, null),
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

        private static Form Open(Pack pack, Action<WindowPage> arrange)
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
                    view = new WindowView(window, WindowTheme.From(pack), NativeWindowFrameApi.Instance);
                    ShellViews.Mount(window, view, RebarX(arrange), new NoBodies(),
                        new ShellViewInfo("RebarX", null, "Piles.xlsx"));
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
        private static WindowContent RebarX(Action<WindowPage> arrange)
        {
            // The empty state's choice and action, as RebarXFirstVersionTests holds them: Choose element (Pile, Footing), then
            // Recognize this workbook (6e2, #497).
            var none = new ButtonAction(() => { });
            var choose = new PageChoice("rebarx.choose-element", "Choose element", null, new[]
            {
                new PageAction("rebarx.element.pile", "Pile", null, none),
                new PageAction("rebarx.element.footing", "Footing", null, none),
            });
            var schedule = new WindowPage("rebarx.schedule", "Bar schedule",
                emptyAction: new PageAction("rebarx.recognize", "Recognize this workbook", null, none), emptyChoice: choose) { Count = 3 };
            arrange?.Invoke(schedule);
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
                if (type == "TopRow" || type == "CaptionButtons" || type == "StatusLine" || type == "WidthRoot"
                    || type == "BannerBar" || type == "EmptyState" || type == "Skeleton")
                    yield return new Marker(type, part);
                // B1a while B takes a width, and B1b while B is wider than its icons. Read from B's width, not Visible: a form
                // that is not shown reads every part as not visible (#872's gate, tests SHOULD-5).
                else if (part.Name == "B1a" && SidebarWidth(part) > 0) yield return new Marker("B1a", part);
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
