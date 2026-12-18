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
    /// The window has no product content yet, so the page shows the view's empty state. It is pictured at the root's
    /// sidebar breakpoint, one logical pixel either side (<see cref="WindowSizes.SidebarHiddenUpTo"/>, #754), and wide.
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

        public static IEnumerable<Scenario> All()
        {
            yield return Create("clay-light", PackRegistry.ClayLight);
            yield return Create("clay-dark", PackRegistry.ClayDark);
        }

        private static Scenario Create(string state, Pack pack)
        {
            return new Scenario(
                Surface,
                state,
                Sizes,
                ShowMode.Modeless,
                () => Open(pack),
                form => form.Visible,
                Markers);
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
                    ShellViews.Mount(window, view, new WindowContent(new PageGroup[0]), new NoBodies(),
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

        /// <summary>The window, then each part of the view by its type.</summary>
        private static IEnumerable<Marker> Markers(Form form)
        {
            yield return new Marker("The window", form);
            foreach (Control part in Descendants(form))
            {
                string type = part.GetType().Name;
                if (type == "TopRow" || type == "CaptionButtons" || type == "StatusLine" || type == "WidthRoot")
                    yield return new Marker(type, part);
                // B, D and D5's places, by the names they are read by, while they take a width.
                else if (part.AccessibleName == "Sidebar" && part.Width > 0) yield return new Marker("Sidebar", part);
            }
        }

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
