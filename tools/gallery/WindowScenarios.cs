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
    /// WindowView over it, the drawn frame and Windows' own calls, in Clay light and Clay dark (W-S6 part 1, #306).
    /// The window has no product content yet, so the page shows the view's empty state.
    /// </summary>
    public static class WindowScenarios
    {
        public const string Surface = "WindowView";

        // ModuleBridge's minimum, and a size above it at 100 %.
        private const int MinimumWidth = 600;
        private const int MinimumHeight = 400;
        private static readonly ScenarioSize Default = new ScenarioSize("960x640", new Size(960, 640));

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
                new[] { Default },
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
                window = new ShellWindow(NativeShellWindowApi.Instance, owner.Handle, MinimumWidth, MinimumHeight);
                IntPtr unused = window.Handle;
                view = new WindowView(window, WindowTheme.From(pack), NativeWindowFrameApi.Instance);
                window.Frame = view.Frame;
                window.SetContent(view.Root);
                view.Show(new WindowContent(new PageGroup[0]), new NoBodies(), new ShellViewInfo("RebarX", null, "Piles.xlsx"));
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
                if (type == "TopRow" || type == "CaptionButtons" || type == "StatusLine") yield return new Marker(type, part);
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

            public void Dispose()
            {
            }
        }
    }
}
