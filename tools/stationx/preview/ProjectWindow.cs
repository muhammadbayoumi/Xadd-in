#if SHARED_PROJECTS
using System;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;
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
using mbiXaddin.PlatformBridge;

namespace StationX.Preview
{
    internal static partial class Program
    {
        // RebarX and StationX can mount on the same host contract. The host supplies file
        // dialogs, pending-cell completion, project navigation, save shortcuts and closing.
        private static void RunProjects(WebEngine engine, StationXModule owner, IValidationScheduler scheduler,
                                        IModuleLog log, string root, string[] args)
        {
            using (var recovery = new RecoveryFolder(Path.Combine(root, "Recovery"), log))
            using (var projects = new Projects(new[] { owner.Product }, new StationFiles(), new Hasher(), scheduler,
                                               log, () => DateTimeOffset.Now, ShellContextValidation.Debounce, recovery))
            {
                OpenProject requested = null;
                if (args.Length > 0)
                {
                    var opened = projects.OpenAsync(Path.GetFullPath(args[0])).GetAwaiter().GetResult();
                    requested = opened.Project ?? throw new InvalidOperationException(opened.Reason);
                }
                var look = new ThemeSignalSource((key, name) => null, () => SystemInformation.HighContrast, log.Error);
                var api = NativeShellWindowApi.Instance;
                byte[] font = File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf"));
                var shown = new ProductWindow(api, NativeDpiApi.Instance, NativeWindowFrameApi.Instance, engine,
                    new Settings(), log, Title, api.Foreground(), owner.Product.Id, look.ThemeFor, owner.Product.Name,
                    typeof(StationXModule).Assembly.GetName().Version.ToString(), NumberFormatInfo.CurrentInfo, font);
                using (var window = shown.Window)
                {
                    string mark = owner.Product.Glyph;
                    window.ShowMark(mark);
                    var exporter = new StationExport(() => window, font, log);
                    FrameProject Make(OpenProject open)
                    {
                        var project = new WindowProject(open, (Validator)open.Findings, window, log);
                        IProductPages pages = null;
                        try
                        {
                            pages = owner.CreatePages(project, open.Work, font, exporter);
                            var notice = new PageBanner("stationx.workbook",
                                "Save rebuilds this .xlsx from the project and report. Extra sheets and formatting are not kept.");
                            foreach (var group in pages.Content.Groups)
                                foreach (var section in group.Elements)
                                    foreach (var page in section.Pages) page.Show(notice);
                            return new FrameProject(project, pages, LucideIcons.ShapesOf(mark), ended: () =>
                            {
                                pages.Dispose();
                                project.Dispose();
                            });
                        }
                        catch
                        {
                            pages?.Dispose();
                            project.Dispose();
                            throw;
                        }
                    }
                    shown.Follow(new WindowProjects(projects, Make));
                    if (requested != null) shown.Show(requested.Key);
                    shown.Open();
                    Application.Run(window);
                }
                // A program shutdown can skip interactive closing. Keep remaining work for the next session.
                projects.KeepUnsavedAsync().GetAwaiter().GetResult();
            }
        }

        // Apply the same checks to command-line opens, Open…, and a re-read of a changed file.
        // Preserve the platform's file version and explicit overwrite decision on every save.
        private sealed class StationFiles : IProjectFiles
        {
            private readonly ProjectFiles _files = new ProjectFiles();
            public string WholePath(string path) => _files.WholePath(path);

            public async Task<ProjectFileOpened> OpenAsync(ProjectFormat format, string path)
            {
                var file = await _files.OpenAsync(format, path).ConfigureAwait(false);
                if (file.Problem == FileProblem.None) CheckRead(file.Version.Content);
                return file;
            }

            public Task<ProjectFileSaved> SaveAsync(ProjectFormat format, string path, ProjectFileContent content, FileVersion version, bool over)
            {
                if (!Workbook(path)) throw new InvalidOperationException("Choose a StationX .xlsx file.");
                if (content.Results == null) throw new InvalidOperationException("Check the StationX table layout before saving.");
                return _files.SaveAsync(format, path, content, version, over);
            }
        }
    }
}
#endif
