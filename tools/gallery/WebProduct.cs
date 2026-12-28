using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using mbi.platform;
using mbi.platform.designsystem;
using mbi.platform.hosting;
using mbi.platform.modules;
using mbi.platform.projects;
using mbi.platform.validation;
using mbi.platform.window;
using mbi.project.file;
using mbi.rebarx.pages;
using mbi.rebarx.ui;
using mbi.samples;
using mbi.window.core;
using mbi.window.pages;
using mbi.window.web;
using mbi.window.webview;
using mbiXaddin.Infrastructure.UI;
using mbiXaddin.PlatformBridge;
using Microsoft.Win32;
using Oxygen.Tokens;

namespace mbi.gallery
{
    /// <summary>The web window with the samples or a saved RebarX workbook.</summary>
    internal static class WebProduct
    {
        internal static IPagedProduct RebarX(IModuleLog log) => new RebarXPaged(log, SheetFontFile.Read, new RebarXExport(new ExportDialogs(), log));

        private sealed class ExportDialogs : IDialogs
        {
            /// <inheritdoc/>
            public string SaveFile(string title, string fileName, string filter)
            {
                using (var dialog = new SaveFileDialog
                {
                    Title = title, FileName = fileName, Filter = filter, RestoreDirectory = true,
                    OverwritePrompt = true, AddExtension = true
                })
                    return dialog.ShowDialog(Form.ActiveForm) == DialogResult.OK ? dialog.FileName : null;
            }

            /// <inheritdoc/>
            public void Error(string title, string message)
            {
                using (var dialog = new ModernDialog(message, title, MessageBoxIcon.Error, MessageBoxButtons.OK,
                    MessageBoxDefaultButton.Button1, ModernDialog.IsArabic(message) || ModernDialog.IsArabic(title)))
                    dialog.ShowDialog(Form.ActiveForm);
            }

            void IDialogs.Inform(string title, string message) => throw new NotSupportedException();
            void IDialogs.Warn(string title, string message) => throw new NotSupportedException();
            void IDialogs.Success(string title, string message) => throw new NotSupportedException();
            bool IDialogs.Confirm(string title, string message, string label) => throw new NotSupportedException();
            bool IDialogs.Confirm(string title, string message, string label, ButtonEmphasis emphasis) => throw new NotSupportedException();
        }

        internal static Projects ProjectsFor(IPagedProduct owner, IModuleLog log, IRecoveryCopies copies = null) =>
            new Projects(new[] { owner.Product }, new ProjectFiles(), TableEditorSamples.Hasher.Instance,
                Scheduler(log), log, () => DateTimeOffset.Now, ShellContextValidation.Debounce, copies);

        internal static void End(Projects projects)
        {
            try { projects.KeepUnsavedAsync().Wait(TimeSpan.FromSeconds(5)); }
            finally { projects.Dispose(); }
        }

        internal static ProductWindow OpenProjects(string look, WebEngine engine, IShellSettingsStore store, IModuleLog log,
                                                   IPagedProduct owner, Projects projects, IWindowHost host = null)
        {
            var shown = MakeWindow(look, engine, store, log, owner);
            var workbook = projects.All.FirstOrDefault();
            shown.Follow(new WindowProjects(projects, open =>
            {
                var project = new WindowProject(open, (Validator)open.Findings, shown.Window, log);
                var pages = owner.CreatePages(project, open.Work);
                return new FrameProject(project, pages, LucideIcons.ShapesOf(owner.Product.Glyph), ended: () =>
                {
                    try { pages.Dispose(); }
                    finally { project.Dispose(); }
                });
            }), host);
            if (workbook != null) shown.Show(workbook.Key);
            shown.Open();
            return shown;
        }

        private static ValidationScheduler Scheduler(IModuleLog log) =>
            new ValidationScheduler(fault => log.Error("Checking the project failed.", fault));

        private static ProductWindow MakeWindow(string look, WebEngine engine, IShellSettingsStore store, IModuleLog log, IPagedProduct product)
        {
            Pack pack = PackRegistry.All.FirstOrDefault(p => p.Id == look);
            if (look != null && pack == null) throw new ArgumentException("There is no look " + look + ".");
            var signals = new ThemeSignalSource(ReadUserValue, () => SystemInformation.HighContrast, (message, problem) => log.Warning(message));
            byte[] font = File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf"));
            IShellWindowApi api = NativeShellWindowApi.Instance;
            var places = new FramePlaces(account: () => Sample);
            var shown = new ProductWindow(api, NativeDpiApi.Instance, NativeWindowFrameApi.Instance, engine, store, log, product.Product.Name, api.Foreground(), WebRun.PlaceId,
                                          settings => pack != null ? WindowTheme.From(pack) : signals.ThemeFor(settings), product.Product.Name, typeof(WebProduct).Assembly.GetName().Version.ToString(),
                                          NumberFormatInfo.CurrentInfo, font, places);
            shown.Window.ShowMark(product.Product.Glyph);
            return shown;
        }

        /// <summary>Opens a copy, or both samples with DuctX first.</summary>
        /// <param name="look">A pack's id, which the window keeps whatever is chosen in Settings; null for the user's choice and Office's colours.</param>
        /// <param name="engine">The browser.</param>
        /// <param name="store">Where the window's place and the user's choices are kept.</param>
        /// <param name="log">Takes what goes wrong.</param>
        /// <param name="owner">The product of the copy; null for the samples.</param>
        /// <param name="copy">An open project, which the caller closes; null for the samples.</param>
        /// <exception cref="ArgumentException">There is no such look: words for the person.</exception>
        internal static ProductWindow Open(string look, WebEngine engine, IShellSettingsStore store, IModuleLog log,
                                           IPagedProduct owner = null, OpenProject copy = null)
        {
            var product = owner ?? new DuctX();
            var shown = MakeWindow(look, engine, store, log, product);
            WebWindow window = shown.Window;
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
                // The icon family has none by DuctX's own name, wind, and its mark would be blank.
                string glyph = sampleOwner.Product.Glyph;
                shown.Add(new FrameProject(project, pages, LucideIcons.ShapesOf(glyph == "wind" ? "layers-2" : glyph)));
            }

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

        // As ModuleBridge reads it, and as little: nothing is written there.
        private static object ReadUserValue(string key, string name)
        {
            using (RegistryKey opened = Registry.CurrentUser.OpenSubKey(key, false)) return opened?.GetValue(name);
        }

        // The window puts Settings in its menu.
        private static readonly FrameAccount Sample = new FrameAccount("Sample user", "Premium", new FrameButton[0][]);
    }
}
