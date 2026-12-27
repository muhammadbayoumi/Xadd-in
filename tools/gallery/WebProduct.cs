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
using Microsoft.Win32;
using Oxygen.Tokens;

namespace mbi.gallery
{
    /// <summary>The whole web window with DuctX, the made-up product, for a person who tries it.</summary>
    internal static class WebProduct
    {
        /// <summary>Opens the window with DuctX's sample in it. Its project is closed with it.</summary>
        /// <param name="look">A pack's id, which the window keeps whatever is chosen in Settings; null for the user's choice and Office's colours.</param>
        /// <param name="engine">The browser.</param>
        /// <param name="store">Where the window's place and the user's choices are kept.</param>
        /// <param name="log">Takes what goes wrong.</param>
        /// <exception cref="ArgumentException">There is no such look: words for the person.</exception>
        internal static ProductWindow Open(string look, WebEngine engine, IShellSettingsStore store, IModuleLog log)
        {
            Pack pack = PackRegistry.All.FirstOrDefault(p => p.Id == look);
            if (look != null && pack == null) throw new ArgumentException("There is no look " + look + ".");
            var signals = new ThemeSignalSource(ReadUserValue, () => SystemInformation.HighContrast, (message, problem) => log.Warning(message));

            var product = new DuctX();
            byte[] font = File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf"));
            IShellWindowApi api = NativeShellWindowApi.Instance;
            var places = new FramePlaces(account: () => Sample);
            var shown = new ProductWindow(api, NativeDpiApi.Instance, engine, store, log, product.Name, api.Foreground(), WebRun.PlaceId,
                                          settings => pack != null ? WindowTheme.From(pack) : signals.ThemeFor(settings), product.Name, typeof(WebProduct).Assembly.GetName().Version.ToString(),
                                          NumberFormatInfo.CurrentInfo, font, places);
            WebWindow window = shown.Window;
            SampleProject sample = DuctX.Sample(new ValidationScheduler(fault => log.Error("Checking the project failed.", fault)));
            var project = new WindowProject(sample, (Validator)sample.Findings, window, log);
            IProductPages pages = product.CreatePages(project, sample.Open);
            window.Disposed += (s, e) => ModuleGuard.Run(log, "Closing the project", () =>
            {
                pages.Dispose();
                project.Dispose();
                sample.Dispose();
            });
            // The icon family has none by DuctX's own name, wind, and the mark would be blank.
            shown.Add(new FrameProject(project, pages, LucideIcons.ShapesOf("layers-2")));
            shown.Open();
            return shown;
        }

        // As ModuleBridge reads it, and as little: nothing is written there.
        private static object ReadUserValue(string key, string name)
        {
            using (RegistryKey opened = Registry.CurrentUser.OpenSubKey(key, false)) return opened?.GetValue(name);
        }

        // The window puts Settings in its menu.
        private static readonly FrameAccount Sample = new FrameAccount("Sample user", null, new FrameButton[0][]);
    }
}
