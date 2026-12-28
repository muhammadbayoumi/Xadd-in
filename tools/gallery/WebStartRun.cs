using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using mbi.platform.projects;
using mbi.window.webview;
using mbiXaddin.PlatformBridge;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using Newtonsoft.Json;

namespace mbi.gallery
{
    /// <summary>Measures whole web window openings, including the first visible table rows.</summary>
    internal static class WebStartRun
    {
        internal static int Run(string folder, int runs, string file)
        {
            Directory.CreateDirectory(folder);
            string root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "mbi-webstart-" + Guid.NewGuid().ToString("N"))).FullName;
            try
            {
                var times = Enumerable.Range(0, runs).Select(_ => Measure(root, file)).ToArray();
                var report = new
                {
                    bits = IntPtr.Size * 8,
                    webview2 = CoreWebView2Environment.GetAvailableBrowserVersionString(),
                    file = Path.GetFileName(file),
                    runs = times.Select(t => new { t.read, t.window, t.rows }),
                    laterRowsMedian = LaterRowsMedian(times.Select(t => t.rows))
                };
                File.WriteAllText(Path.Combine(folder, "webstart.json"),
                    JsonConvert.SerializeObject(report, Formatting.Indented), new UTF8Encoding(false));
                return 0;
            }
            finally
            {
                // Windows can still hold the browser's files after the last window closes.
                try { Directory.Delete(root, true); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }

        internal static double? LaterRowsMedian(IEnumerable<long> rows)
        {
            long[] later = rows.Skip(1).OrderBy(value => value).ToArray();
            if (later.Length == 0) return null;
            return (later[(later.Length - 1) / 2] + later[later.Length / 2]) / 2.0;
        }

        private static (long? read, long window, long rows) Measure(string root, string file)
        {
            var clock = Stopwatch.StartNew();
            string problem = WebRuntime.Problem();
            if (problem != null) throw new InvalidOperationException(problem);
            var log = new FileLog(Path.Combine(root, "web.log"));
            var store = new ShellSettingsFile(root, log);
            var owner = file == null ? null : WebProduct.RebarX(log);
            using (var engine = new WebEngine(Path.Combine(root, "WebView2"), HoldWatch.Instance))
            using (var projects = owner == null ? null : WebProduct.ProjectsFor(owner, log))
            {
                long? read = null;
                OpenProject copy = null;
                if (projects != null)
                {
                    var opened = projects.OpenAsync(Path.GetFullPath(file)).GetAwaiter().GetResult();
                    if (opened.Project == null) throw new InvalidOperationException(opened.Reason);
                    copy = opened.Project;
                    read = clock.ElapsedMilliseconds;
                }
                using (var window = WebProduct.Open("clay.light", engine, store, log, owner, copy).Window)
                {
                    long shown = clock.ElapsedMilliseconds;
                    Task<string> QueryRows()
                    {
                        var core = window.Controls.OfType<WebView2>().FirstOrDefault()?.CoreWebView2;
                        return core?.ExecuteScriptAsync("!!document.querySelector('.tables tr[data-row]')");
                    }
                    return (read, shown, WaitForRows(window, () => clock.ElapsedMilliseconds, QueryRows));
                }
            }
        }

        internal static long WaitForRows(Form window, Func<long> elapsedMilliseconds, Func<Task<string>> query)
        {
            long? rows = null;
            Exception failure = null;
            bool pending = false;
            using (var timer = new Timer { Interval = 25 })
            {
                timer.Tick += async (sender, args) =>
                {
                    try
                    {
                        if (elapsedMilliseconds() < 60000)
                        {
                            if (pending) return;
                            var request = query();
                            if (request == null) return;
                            pending = true;
                            string answer = await request;
                            pending = false;
                            if (window.IsDisposed || answer != "true") return;
                            long elapsed = elapsedMilliseconds();
                            if (elapsed < 60000) rows = elapsed;
                        }
                        if (!rows.HasValue) failure = new TimeoutException("The page showed no row within 60 seconds.");
                    }
                    catch (Exception ex)
                    {
                        if (window.IsDisposed || failure != null) return;
                        failure = ex;
                    }
                    timer.Stop();
                    window.Dispose();
                };
                timer.Start();
                Application.Run(window);
            }
            if (failure != null) throw failure;
            return rows ?? throw new InvalidOperationException("The window closed before the page showed a row.");
        }
    }
}
