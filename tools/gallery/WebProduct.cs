using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using mbi.platform.designsystem;
using mbi.platform.hosting;
using mbi.platform.modules;
using mbi.platform.projects;
using mbi.platform.validation;
using mbi.platform.window;
using mbi.project.file;
using mbi.rebarx.pages;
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
    /// <summary>The web window with the samples or a saved RebarX workbook. F9 shows the next look.</summary>
    internal static class WebProduct
    {
        internal static IPagedProduct RebarX(IModuleLog log) => new RebarXPaged(log);

        internal static Projects ProjectsFor(IPagedProduct owner, IModuleLog log) =>
            new Projects(new[] { owner.Product }, new ProjectFiles(), TableEditorSamples.Hasher.Instance,
                Scheduler(log), log, () => DateTimeOffset.Now, ShellContextValidation.Debounce);

        private static ValidationScheduler Scheduler(IModuleLog log) =>
            new ValidationScheduler(fault => log.Error("Checking the project failed.", fault));

        /// <summary>Opens a copy, or both samples with DuctX first.</summary>
        /// <exception cref="ArgumentException">There is no such look: words for the person.</exception>
        internal static ProductWindow Open(string look, WebEngine engine, IShellSettingsStore store, IModuleLog log,
                                           IPagedProduct owner = null, OpenProject copy = null)
        {
            int at = PackRegistry.All.ToList().FindIndex(pack => pack.Id == look);
            if (at < 0) throw new ArgumentException("There is no look " + look + ".");
            string Look()
            {
                Pack pack = PackRegistry.All[at];
                return WebMessages.ThemeText(pack.Id, pack.Appearance == "dark", false, PackVariables.Of(pack));
            }

            var product = owner ?? new DuctX();
            byte[] font = File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf"));
            IShellWindowApi api = NativeShellWindowApi.Instance;
            var places = new FramePlaces(account: () => Sample);
            var shown = new ProductWindow(api, NativeDpiApi.Instance, engine, store, log, product.Product.Name, api.Foreground(), WebRun.PlaceId, Look,
                                          NumberFormatInfo.CurrentInfo, font, places);
            WebWindow window = shown.Window;
            window.ShowMark(product.Product.Glyph);
            void Add(IPagedProduct sampleOwner, SampleProject sample)
            {
                var project = new WindowProject(sample, (Validator)sample.Findings, window, log);
                IProductPages pages = sampleOwner.CreatePages(project, sample.Open);
                window.Disposed += (s, e) => ModuleGuard.Run(log, "Closing the project", () =>
                {
                    pages.Dispose();
                    project.Dispose();
                    sample.Dispose();
                });
                shown.Add(new FrameProject(project, pages, LucideIcons.ShapesOf(sampleOwner.Product.Glyph)));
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
            if (copy != null) ProjectCopy.Add(shown, copy, product, log);
            else
            {
                var scheduler = Scheduler(log);
                Add(product, DuctX.Sample(scheduler));
                Add(new PumpX(), PumpX.Sample(scheduler));
            }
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
