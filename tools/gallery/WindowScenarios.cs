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
                () => Open(pack),
                form => form.Visible && (menu == null || (opened[0] != null && opened[0].Visible)),
                Markers,
                form =>
                {
                    WindowView view;
                    if (!Views.TryGetValue(form, out view)) throw new InvalidOperationException("The window has no view.");
                    opened[0] = null;
                    arrange(form, view);
                    if (menu != null) form.Shown += (s, e) => form.BeginInvoke((Action)(() =>
                    {
                        try
                        {
                            opened[0] = menu(view);
                            System.IO.File.AppendAllText(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "mbi-menu.log"),
                                state + " " + view.LastShow + " visible=" + opened[0].Visible + " items=" + opened[0].Items.Count + "\n");
                        }
                        catch (Exception ex)
                        {
                            System.IO.File.AppendAllText(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "mbi-menu.log"), state + " " + ex + "\n");
                        }
                    }));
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

        private static Scenario Create(string state, Pack pack, ScenarioSize[] sizes, bool pressToggle)
        {
            return new Scenario(
                Surface,
                state,
                sizes,
                ShowMode.Modeless,
                () => Open(pack),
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

        private static Form Open(Pack pack)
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
                    ShellViews.Mount(window, view, RebarX(), new NoBodies(),
                        new ShellViewInfo("RebarX", null, "Piles.xlsx"));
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

        /// <summary>RebarX's groups as the core's tests hold its first version (RebarXFirstVersionTests): its pages, no body.</summary>
        private static WindowContent RebarX()
        {
            var schedule = new WindowPage("rebarx.schedule", "Bar schedule", opensWithTab: "rebarx.issues") { Count = 3 };
            var inputs = new WindowPage("rebarx.inputs", "Inputs");
            var piles = new PageElement("rebarx.piles", "Piles", new[] { schedule, inputs });
            // The side pane's tabs, as the core's tests hold RebarX's first version (RebarXFirstVersionTests).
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
                if (type == "TopRow" || type == "CaptionButtons" || type == "StatusLine" || type == "WidthRoot")
                    yield return new Marker(type, part);
                // B1a while B takes a width, and B1b while B is wider than its icons. Read from B's width, not Visible: a form
                // that is not shown reads every part as not visible (#872's gate, tests SHOULD-5).
                else if (part.Name == "B1a" && SidebarWidth(part) > 0) yield return new Marker("B1a", part);
                else if (type == "PageTree" && SidebarWidth(part) > DpiScale.ToPixels(WindowSizes.SidebarCompactWidth, DpiOf(form)))
                    yield return new Marker("B1b", part);
                // D and D5 (W-S6 part 4): D1's strips, D2, D3 and D5, while they take a width.
                else if ((part.Name == "D1" || part.Name == "D1.end" || part.Name == "D2" || part.Name == "D3") && part.Width > 0
                    && (part.Name != "D1" || ((ToolStrip)part).Visible))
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
