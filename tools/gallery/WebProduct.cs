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
        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<IPagedProduct, WindowDispatcher> Dispatchers =
            new System.Runtime.CompilerServices.ConditionalWeakTable<IPagedProduct, WindowDispatcher>();

        private sealed class WindowDispatcher : IUiDispatcher
        {
            internal IUiDispatcher Window;
            /// <inheritdoc/>
            public bool IsUiThread => Window.IsUiThread;
            /// <inheritdoc/>
            public void Post(Action action) => Window.Post(action);
        }

        internal static IPagedProduct RebarX(IModuleLog log)
        {
            var dispatcher = new WindowDispatcher();
            var product = new RebarXPaged(log, SheetFontFile.Read, new RebarXExport(new ExportDialogs(), log, () => Scheduler(log),
                workbook: CreateResultWorkbook(), hasher: TableEditorSamples.Hasher.Instance, ui: dispatcher), new PictureDecoder());
            Dispatchers.Add(product, dispatcher);
            return product;
        }

        internal static IResultWorkbook CreateResultWorkbook() => new ResultWorkbook();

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

            /// <inheritdoc/>
            public string ChooseFolder(string title) => FolderDialog.Show(title, Form.ActiveForm?.Handle ?? IntPtr.Zero);

            /// <inheritdoc/>
            public bool Confirm(string title, string message, string label) => Confirm(title, message, label, ButtonEmphasis.Primary);

            /// <inheritdoc/>
            public bool Confirm(string title, string message, string label, ButtonEmphasis emphasis)
            {
                Form owner = Form.ActiveForm;
                int dpi = owner == null ? DpiScale.Default : NativeShellWindowApi.Instance.DpiOf(owner.Handle);
                AlertCard.CheckConfirmLabel(label, dpi);
                var signals = new ThemeSignalSource(ReadUserValue, () => SystemInformation.HighContrast,
                    (warning, problem) => System.Diagnostics.Trace.TraceWarning(warning));
                return AlertCard.ShowAlone(owner, dpi, signals.ThemeFor(WindowSettings.Install), NativeWindowFrameApi.Instance,
                    NativeDpiApi.Instance, title, message, label,
                    emphasis == ButtonEmphasis.Destructive ? emphasis : ButtonEmphasis.Primary, null) == DialogResult.OK;
            }
        }

        internal static Projects ProjectsFor(IPagedProduct owner, IModuleLog log, IRecoveryCopies copies = null) =>
            new Projects(new[] { owner.Product }, new ProjectFiles(), TableEditorSamples.Hasher.Instance,
                Scheduler(log), log, () => DateTimeOffset.Now, ShellContextValidation.Debounce, copies);

        /// <summary>Opens the workbook that the command names, with its unsaved work of last time, before there is a window.</summary>
        /// <exception cref="InvalidOperationException">It cannot be opened: words for the person.</exception>
        internal static OpenProject OpenFile(Projects projects, string file)
        {
            // The unsaved work of last time comes first: with its file open already it would stay away. All of it runs on the thread pool, so this thread may wait.
            projects.BringBackAsync().GetAwaiter().GetResult();
            var opened = projects.OpenAsync(Path.GetFullPath(file)).GetAwaiter().GetResult();
            return opened.Project ?? throw new InvalidOperationException(opened.Reason);
        }

        /// <summary>The window has closed: the copies of what is unsaved are brought up to date, for five seconds at most. The last whole one counts, also where that was not enough.</summary>
        internal static void End(Projects projects)
        {
            try { projects.KeepUnsavedAsync().Wait(TimeSpan.FromSeconds(5)); }
            finally { projects.Dispose(); }
        }

        /// <summary>Opens the window on the real projects of a list. The caller ends the list, once the window has closed.</summary>
        /// <param name="first">The project of <see cref="OpenFile"/>, which shows first; null for none.</param>
        /// <param name="host">Asks for the names of files; null for Windows' own dialogs.</param>
        internal static ProductWindow OpenProjects(string look, WebEngine engine, IShellSettingsStore store, IModuleLog log,
                                                   IPagedProduct owner, Projects projects, OpenProject first = null, IWindowHost host = null)
        {
            var shown = MakeWindow(look, engine, store, log, owner);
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
            if (first != null) shown.Show(first.Key);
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
            if (Dispatchers.TryGetValue(product, out var dispatcher)) dispatcher.Window = shown.Window;
            shown.ShowMark(product.Product.Glyph);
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
