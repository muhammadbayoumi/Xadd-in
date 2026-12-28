using System;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;
using mbi.gallery;
using mbi.platform.hosting;
using mbi.platform.modules;
using mbi.platform.projects;
using mbi.platform.validation;
using mbi.platform.window;
using mbi.project.file;
using mbi.stationx.ui;
using mbi.window.core;
using mbi.window.pages;
using mbi.window.web;
using mbi.window.webview;
using mbiXaddin.Core;
using mbiXaddin.PlatformBridge;

namespace StationX.Preview
{
    internal static partial class Program
    {
        private const string Title = "StationX · Web preview";

        [STAThread]
        private static int Main(string[] args)
        {
            Application.EnableVisualStyles();
            try
            {
                if (args.Length > 1 || (args.Length == 1 && !Workbook(args[0])))
                    throw new ArgumentException("Start with no argument for a new project, or give one StationX .xlsx file.");
                string problem = WebRuntime.Problem();
                if (problem != null) throw new InvalidOperationException(problem);
                string root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "StationX.Preview", "ProjectWindow");
                var log = new FileLog(Path.Combine(root, "preview.log"));
                var scheduler = new ValidationScheduler(error => log.Error("Checking the project failed.", error));
                var owner = new StationXModule();
                using (var engine = new WebEngine(Path.Combine(root, "WebView2"), HoldWatch.Instance))
                {
#if SHARED_PROJECTS
                    RunProjects(engine, owner, scheduler, log, root, args);
#else
                    using (var projects = new Projects(new[] { owner.Product }, new NewFiles(), new Hasher(), scheduler,
                                                      log, () => DateTimeOffset.Now, ShellContextValidation.Debounce))
                    {
                        OpenProject open;
                        if (args.Length == 0) open = projects.New(owner.Product);
                        else
                        {
                            ProjectOpened read = projects.OpenAsync(Path.GetFullPath(args[0])).GetAwaiter().GetResult();
                            open = read.Project ?? throw new InvalidOperationException(read.Reason);
                            CheckRead(open.FileAsOpened);
                        }
                        Show(engine, projects, open, owner, log);
                    }
#endif
                }
                return 0;
            }
            catch (Exception error)
            {
                MessageBox.Show(error.Message, Title, MessageBoxButtons.OK, MessageBoxIcon.Error);
                return 1;
            }
        }

        private static void CheckRead(ProjectFileRead file)
        {
            if (file == null || file.Missing.Count > 0)
                throw new InvalidOperationException("This workbook is missing StationX tables. Open a complete StationX workbook.");
            if (file.Unread.Count > 0)
                throw new InvalidOperationException("The preview could not read all StationX cells. Check the workbook in Excel.");
            if (file.Formulas.Count > 0)
                throw new InvalidOperationException("The preview needs values in StationX tables. Replace formulas with values in a copy of the workbook.");
        }

#if !SHARED_PROJECTS
        private static void Show(WebEngine engine, Projects projects, OpenProject open, StationXModule owner, IModuleLog log)
        {
            var look = new ThemeSignalSource((key, name) => null, () => SystemInformation.HighContrast, log.Error);
            var api = NativeShellWindowApi.Instance;
            byte[] font = File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf"));
            WebWindow window = null;
            bool choosing = false;
            // A file dialog needs its own message loop, away from WebView2's message callback.
            void Save()
            {
                if (choosing || open.IsSaving) return;
                choosing = true;
                window.Post(() => ModuleGuard.Fire(log, "Saving the preview", async () =>
                {
                    try { await SaveAs(window, projects, open, owner); }
                    catch (Exception ex)
                    {
                        log.Error("Saving failed.", ex);
                        MessageBox.Show(window, ex.Message, Title, MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                    finally { choosing = false; }
                }));
            }

            var save = new FrameButton(new ButtonSlot(ButtonScope.Fixed, "stationx.save-as", null, Save), "Save as…");
            var shown = new ProductWindow(api, NativeDpiApi.Instance, NativeWindowFrameApi.Instance, engine,
                                          new Settings(), log, Title, api.Foreground(), owner.Product.Id, look.ThemeFor,
                                          owner.Product.Name, typeof(StationXModule).Assembly.GetName().Version.ToString(),
                                          NumberFormatInfo.CurrentInfo, font, new FramePlaces(top: () => new[] { save }));
            window = shown.Window;
            using (window)
            using (var project = new WindowProject(open, (Validator)open.Findings, window, log))
            using (IProductPages pages = owner.CreatePages(project, open.Work, font, new StationExport(() => window, font, log)))
            {
                string mark = owner.Product.Glyph;
                window.ShowMark(mark);
                var banner = new PageBanner("preview", "Single-project preview · Press Enter and leave the row to finish editing. Save as writes a new workbook.");
                foreach (var group in pages.Content.Groups)
                    foreach (var element in group.Elements)
                        foreach (var page in element.Pages) page.Show(banner);
                shown.Add(new FrameProject(project, pages, LucideIcons.ShapesOf(mark)));
                bool discard = false;
                window.FormClosing += (sender, closing) =>
                {
                    if (closing.CloseReason != CloseReason.UserClosing || discard) return;
                    if (choosing || open.IsSaving) { closing.Cancel = true; return; }
                    closing.Cancel = true;
                    window.Post(() =>
                    {
                        if (MessageBox.Show(window, "Close the preview? Any unsaved changes and unfinished cell edits will be lost.", Title, MessageBoxButtons.YesNo,
                                            MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
                        discard = true;
                        window.Close();
                    });
                };
                shown.Open();
                Application.Run(window);
            }
        }

        private static async Task SaveAs(WebWindow window, Projects projects, OpenProject open, StationXModule owner)
        {
            bool Ready()
            {
                if (owner.IsTyping(open.Work))
                    MessageBox.Show(window, "Press Enter and move off the row, then choose Save as again.", Title);
                else if (!owner.CanSave(open.Work))
                    MessageBox.Show(window, "The StationX table layout cannot be edited or saved by this version.", Title);
                else return true;
                return false;
            }
            if (!Ready()) return;
            using (var dialog = new SaveFileDialog
            {
                Title = "Save a new StationX workbook",
                DefaultExt = "xlsx", Filter = "Excel workbook (*.xlsx)|*.xlsx", RestoreDirectory = true,
                OverwritePrompt = false, FileName = "StationX.xlsx"
            })
            {
                if (dialog.ShowDialog(window) != DialogResult.OK || !Ready()) return;
                if (!Workbook(dialog.FileName) || File.Exists(dialog.FileName))
                {
                    MessageBox.Show(window, "Choose a new name ending in .xlsx. Existing files cannot be replaced.", Title);
                    return;
                }
                var result = await projects.SaveAsAsync(open, dialog.FileName, over: false);
                if (window.IsDisposed) return;
                string saved = "Saved " + dialog.FileName + (result.ResultsReason == null ? "" : Environment.NewLine + result.ResultsReason);
                MessageBox.Show(window, result.Reason ?? saved, Title, MessageBoxButtons.OK,
                                result.Problem == FileProblem.None ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
            }
        }

        // Even if a previously opened path reappears between the dialog and the write, require a new file at the disk.
        private sealed class NewFiles : IProjectFiles
        {
            private readonly ProjectFiles _files = new ProjectFiles();
            public string WholePath(string path) => _files.WholePath(path);
            public Task<ProjectFileOpened> OpenAsync(ProjectFormat format, string path) => _files.OpenAsync(format, path);
            public Task<ProjectFileSaved> SaveAsync(ProjectFormat format, string path, ProjectFileContent content, FileVersion version, bool over)
                => _files.SaveAsync(format, path, content, null, false);
        }

#endif
        private static bool Workbook(string path) => string.Equals(Path.GetExtension(path), ".xlsx", StringComparison.OrdinalIgnoreCase);

        private sealed class Hasher : IContentHasher
        {
            public string Sha256Hex(string text) => HashUtility.Sha256Hex(text);
        }

        // The preview never changes the add-in's stored settings.
        private sealed class Settings : IShellSettingsStore
        {
            private WindowSettings _settings = WindowSettings.Install.WithSidePaneAtStart(true);
            // Two short navigation entries. Give the saved width to the plan instead.
            private KeptParts _parts = new KeptParts(216, 420, false);
            public WindowSettings ReadWindowSettings() => _settings;
            public void ChangeWindowSettings(Func<WindowSettings, WindowSettings> change) => _settings = change(_settings);
            public KeptParts ReadParts() => _parts;
            public void ChangeParts(Func<KeptParts, KeptParts> change) => _parts = change(_parts);
            public WindowPlacementRecord ReadPlacement(string moduleId, string layoutKey) => null;
            public WindowPlacementRecord ReadWindowPlacement(string layoutKey, string oldModuleId) => null;
            public void WriteWindowPlacement(WindowPlacementRecord record) { }
            public void WritePlacement(string moduleId, WindowPlacementRecord record) { }
        }
    }
}
