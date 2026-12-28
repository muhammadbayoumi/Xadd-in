using System;
using System.Collections.Generic;
using System.IO;
using System.Windows.Forms;
using mbi.platform.hosting;
using mbi.platform.modules;
using mbi.platform.projects;
using mbi.project.file;
using mbi.testing;
using mbi.window.webview;
using mbiXaddin.PlatformBridge;

namespace mbi.gallery
{
    internal static class Program
    {
        /// <summary>No argument: the picker. Web: RebarX's sheets in the web window (WebRun). WebPages: the whole web window with the samples or RebarX (WebProduct). Anything else is a command a script runs: see <see cref="RunCommand"/>.</summary>
        [STAThread]
        private static int Main(string[] args)
        {
            ScenarioHost.PrepareProcess();

            GalleryArguments parsed = GalleryArguments.Parse(args);
            if (parsed.Command == GalleryCommand.Picker)
            {
                using (var picker = new PickerForm(ScenarioCatalog.All)) Application.Run(picker);
                return 0;
            }
            if (parsed.Command == GalleryCommand.Web) return ShowWeb((engine, store, log) => WebRun.Open(RebarXScenarios.SampleSheets(parsed.Look, parsed.Type, log), engine, store, log));
            if (parsed.Command == GalleryCommand.WebPages) return ShowPages(parsed);
            if (parsed.Command == GalleryCommand.WebProjects) return ShowProjects(parsed);
            return RunCommand(parsed, ScenarioCatalog.All, Console.Error);
        }

        private static string GalleryFolder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "mbi.gallery");

        private static int ShowProjects(GalleryArguments args)
        {
            Projects projects = null;
            try
            {
                return ShowWeb((engine, store, log) =>
                {
                    var owner = WebProduct.RebarX(log);
                    var copies = new RecoveryFolder(Path.Combine(GalleryFolder, "projects"), log);
                    projects = WebProduct.ProjectsFor(owner, log, copies);
                    if (args.File != null)
                    {
                        var opened = projects.OpenAsync(Path.GetFullPath(args.File)).GetAwaiter().GetResult();
                        if (opened.Project == null) throw new InvalidOperationException(opened.Reason);
                    }
                    return WebProduct.OpenProjects(args.Look, engine, store, log, owner, projects).Window;
                });
            }
            // The recovery folder is left to Windows (#1956, design 4.4).
            finally { if (projects != null) WebProduct.End(projects); }
        }

        private static int ShowPages(GalleryArguments args)
        {
            Projects projects = null;
            try
            {
                return ShowWeb((engine, store, log) =>
                {
                    if (args.File == null) return WebProduct.Open(args.Look, engine, store, log).Window;
                    var owner = WebProduct.RebarX(log);
                    projects = WebProduct.ProjectsFor(owner, log);
                    var opened = projects.OpenAsync(Path.GetFullPath(args.File)).GetAwaiter().GetResult();
                    if (opened.Project == null) throw new InvalidOperationException(opened.Reason);
                    return WebProduct.Open(args.Look, engine, store, log, owner, opened.Project).Window;
                });
            }
            finally { projects?.Dispose(); }
        }

        /// <summary>--web and --web-pages: shows the window and waits until it is closed, then 0; or 1 when it could not be opened, with the reason in a dialog.</summary>
        private static int ShowWeb(Func<WebEngine, IShellSettingsStore, IModuleLog, WebWindow> open)
        {
            string root = GalleryFolder;
            try
            {
                string problem = WebRuntime.Problem();
                if (problem != null) throw new InvalidOperationException(problem);
                var log = new FileLog(Path.Combine(root, "web.log"));
                using (var engine = new WebEngine(Path.Combine(root, "WebView2"), HoldWatch.Instance))
                    Application.Run(open(engine, new ShellSettingsFile(root, log), log));
                return 0;
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "mbi gallery", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return 1;
            }
        }

        /// <summary>
        /// --budget &lt;minutes&gt; &lt;folder&gt;: SP-S7's measurement into budget.json, then 0, or 1 when a budget broke
        /// (the reasons are in the file) or the run could not finish (on <paramref name="error"/>).
        /// --web-start &lt;runs&gt; &lt;folder&gt; [file.xlsx]: opening times into webstart.json, then 0, or 1 with the reason on error.
        /// --capture &lt;folder&gt;: every picture, then 0, or 1 when one is missing (the reason is in capture.json,
        /// or on <paramref name="error"/> when the run could not start, such as a folder it cannot write). Anything
        /// else: the usage on <paramref name="error"/>, then 2. Any script on the interactive desktop: 3 (below). A script reads the code and the reason, so nothing
        /// here opens a dialog that would hold it waiting.
        /// </summary>
        internal static int RunCommand(GalleryArguments parsed, IReadOnlyList<Scenario> scenarios, TextWriter error)
        {
            return RunCommand(parsed, scenarios, error, HiddenDesktop.Refusal);
        }

        /// <summary>
        /// As above, with the desktop check given: a capture, budget or web-start run opens windows, so it asks
        /// <paramref name="refusal"/> first and, when that refuses (the owner's desktop, #1316), writes the reason on
        /// <paramref name="error"/> and exits 3 before anything opens. The picker is the owner's own, and is not asked.
        /// </summary>
        internal static int RunCommand(GalleryArguments parsed, IReadOnlyList<Scenario> scenarios, TextWriter error, Func<string, string> refusal)
        {
            string command;
            switch (parsed.Command)
            {
                case GalleryCommand.Budget: command = "budget"; break;
                case GalleryCommand.Capture: command = "capture"; break;
                case GalleryCommand.WebStart: command = "web-start"; break;
                default:
                    error.WriteLine(GalleryArguments.Help);
                    return 2;
            }

            string refused = refusal("The gallery's " + command);
            if (refused != null)
            {
                error.WriteLine(refused);
                return 3;
            }

            try
            {
                if (parsed.Command == GalleryCommand.WebStart)
                    return WebStartRun.Run(parsed.Folder, parsed.Runs, parsed.File);
                if (parsed.Command == GalleryCommand.Budget)
                    return CanvasBudgetRun.Run(parsed.Folder, TimeSpan.FromMinutes(parsed.Minutes));
                return CaptureRun.Run(scenarios, parsed.Folder);
            }
            catch (Exception ex)
            {
                error.WriteLine(ex);
                return 1;
            }
        }
    }
}
