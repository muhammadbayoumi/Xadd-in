using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using mbi.platform.designsystem;
using mbi.platform.hosting;
using mbi.platform.modules;
using mbi.platform.validation;
using mbi.platform.window;
using mbi.samples;
using mbi.window.core;
using mbi.window.pages;
using mbi.window.web;
using mbi.window.webview;
using mbiXaddin.PlatformBridge;
using Microsoft.Web.WebView2.WinForms;
using Oxygen.Tokens;

namespace mbi.gallery
{
    /// <summary>The whole web window with DuctX and PumpX, for a person who tries it. F9 shows the next look.</summary>
    internal static class WebProduct
    {
        /// <summary>Opens DuctX first and closes both samples with the window.</summary>
        /// <exception cref="ArgumentException">There is no such look: words for the person.</exception>
        internal static ProductWindow Open(string look, WebEngine engine, IShellSettingsStore store, IModuleLog log)
        {
            int at = PackRegistry.All.ToList().FindIndex(pack => pack.Id == look);
            if (at < 0) throw new ArgumentException("There is no look " + look + ".");
            string Look()
            {
                Pack pack = PackRegistry.All[at];
                return WebMessages.ThemeText(pack.Id, pack.Appearance == "dark", false, PackVariables.Of(pack));
            }

            var product = new DuctX();
            byte[] font = File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf"));
            IShellWindowApi api = NativeShellWindowApi.Instance;
            var places = new FramePlaces(account: () => Sample);
            var shown = new ProductWindow(api, NativeDpiApi.Instance, engine, store, log, product.Name, api.Foreground(), WebRun.PlaceId, Look,
                                          NumberFormatInfo.CurrentInfo, font, places);
            WebWindow window = shown.Window;
            void Add(IPagedProduct owner, SampleProject sample)
            {
                var project = new WindowProject(sample, (Validator)sample.Findings, window, log);
                IProductPages pages = owner.CreatePages(project, sample.Open);
                window.Disposed += (s, e) => ModuleGuard.Run(log, "Closing the project", () =>
                {
                    pages.Dispose();
                    project.Dispose();
                    sample.Dispose();
                });
                shown.Add(new FrameProject(project, pages, LucideIcons.ShapesOf(owner.Product.Glyph)));
            }

            // The browser has the keyboard, and a page that comes back can have another one.
            window.ControlAdded += (s, e) =>
            {
                if (!(e.Control is WebView2 browser)) return;
                browser.KeyDown += (sender, key) => ModuleGuard.Run(log, "Showing the next look", () =>
                {
                    if (key.KeyCode != Keys.F9) return;
                    at = (at + 1) % PackRegistry.All.Count;
                    shown.SendLook();
                });
            };
            var scheduler = new ValidationScheduler(fault => log.Error("Checking the project failed.", fault));
            Add(product, DuctX.Sample(scheduler));
            Add(new PumpX(), PumpX.Sample(scheduler));
            shown.Open();
            return shown;
        }

        // One object, so that its button keeps its number from frame to frame.
        private static readonly FrameAccount Sample = new FrameAccount("Sample user", null, new[]
        {
            new[] { new FrameButton(new ButtonSlot(ButtonScope.Fixed, WindowButtons.SettingsId, "settings", new ButtonAction(() => { }, () => false, () => "Settings come later.")), "Settings") },
        });
    }
}
