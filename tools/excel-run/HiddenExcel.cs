using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Microsoft.Win32;

namespace mbi.excelrun
{
    /// <summary>
    /// An Excel of this program's own, which ends that one process and no other. It is started in safe mode, so no add-in loads in it, and no option of the user's
    /// is set. Excel may keep the starter file among its recent files. A watch on a thread of its own ends it when a step takes too long, or when it shows a dialog: a call into Excel then comes back as an error.
    /// </summary>
    internal sealed class HiddenExcel : IDisposable
    {
        private readonly Process _process;
        private readonly IntPtr _desktop;
        private readonly Thread _watch;
        private readonly HashSet<string> _seen = new HashSet<string>();
        private readonly IntPtr _job;
        private volatile bool _isOver;
        private long _until = long.MaxValue;
        private string _step = "the start";

        /// <summary>Excel's application object, late bound.</summary>
        internal dynamic App { get; private set; }

        /// <summary>Why the watch ended Excel, or null.</summary>
        internal string Ended { get; private set; }

        internal int Id => _process.Id;

        /// <summary>The windows it has shown so far, for the result.</summary>
        internal IReadOnlyList<string> Windows { get { lock (_seen) return _seen.OrderBy(s => s).ToList(); } }

        internal static HiddenExcel Start(string starter, string folder)
        {
            if (DesktopName(GetThreadDesktop(GetCurrentThreadId())).Equals("Default", StringComparison.OrdinalIgnoreCase))
                throw new StopException("This is the desktop that the user sees, and nothing was started. Start it through run.ps1, as README.md says.");
            int open = Process.GetProcessesByName("EXCEL").Length;
            if (open > 0) throw new StopException("Excel is open already (" + open + "). It is not touched, and nothing was started. Close it first.");
            string exe = Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\excel.exe", null, null) as string;
            if (exe == null || !File.Exists(exe)) throw new StopException("Excel's program was not found.");
            // With no add-in, no start-up file and no toolbar of the user's. One switch only: Excel does not promise what two do together.
            return Of(exe, "/safe \"" + starter + "\"", 90, folder, file => string.Equals(file, starter, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// What it was asked for is one thing, and what it did another. Stops where an add-in runs in it, or where a workbook came by itself.
        /// <paramref name="say"/> takes what was looked at first.
        /// </summary>
        internal void MustBeSafe(string starter, Action<string> say)
        {
            string wrong = SafeMode.Wrong(Id, out string seen);
            say(seen);
            if (wrong != null) throw new StopException(wrong);
            foreach (dynamic book in App.Workbooks)
                if (!((string)book.FullName).EndsWith("\\" + Path.GetFileName(starter), StringComparison.OrdinalIgnoreCase) && ((string)book.Path).Length > 0)
                    throw new StopException("This Excel is not in safe mode: it opened a workbook by itself.");
        }

        /// <summary>Any program in Excel's place, so that the watch can be tried without Excel (the command check).</summary>
        internal static HiddenExcel Of(string exe, string arguments, int seconds, string folder = null, Func<string, bool> isOurs = null)
        {
            var one = new HiddenExcel(exe, arguments, seconds) { Folder = folder, IsOurs = isOurs };
            try { one.Reach(seconds); }
            catch (Exception e)
            {
                // Whatever the start came to, no process of it stays.
                if (one.App != null && one.Ended == null) one.Dispose();
                else
                {
                    one.End();
                    one.Rest();
                }
                if (one.Ended != null) throw new StopException(one.Ended);
                if (e is StopException) throw;
                throw new StopException("Excel's start failed, and it was ended: " + e.Message);
            }
            return one;
        }

        private HiddenExcel(string exe, string arguments, int seconds)
        {
            _desktop = GetThreadDesktop(GetCurrentThreadId());
            // Windows ends the job's one program as the job's last handle goes, which is as this program ends, however it ends.
            _job = CreateJobObject(IntPtr.Zero, IntPtr.Zero);
            var limits = new JobLimits { Flags = 0x2000 };
            if (_job == IntPtr.Zero || !SetInformationJobObject(_job, 9, ref limits, Marshal.SizeOf(limits))) throw new StopException("Windows gave no job to hold Excel in. Nothing was started.");
            _watch = new Thread(Watch) { IsBackground = true, Name = "The watch on Excel" };
            _process = Process.Start(new ProcessStartInfo(exe, arguments) { UseShellExecute = false });
            try
            {
                if (!AssignProcessToJobObject(_job, _process.Handle)) throw new StopException("Excel could not be put into this program's job, and it was ended.");
                Limit("the start of Excel", seconds);
                _watch.Start();
                MessageFilter.Register();
            }
            catch (Exception)
            {
                End();
                throw;
            }
        }

        private void Reach(int seconds)
        {
            var clock = Stopwatch.StartNew();
            bool isAsked = false;
            while (App == null)
            {
                if (Ended != null) throw new StopException(Ended);
                if (_process.HasExited) throw new StopException("Excel ended by itself as it started.");
                if (clock.Elapsed.TotalSeconds > seconds + 10) throw new StopException("Excel gave no workbook window.");
                Thread.Sleep(300);
                // Its start page, where safe mode leaves the file aside: Escape there opens an empty workbook, and that serves as well.
                if (!isAsked && clock.Elapsed.TotalSeconds > seconds / 3.0)
                {
                    isAsked = true;
                    foreach (IntPtr main in Mains()) PostMessage(main, 0x0100, (IntPtr)0x1B, IntPtr.Zero);
                }
                foreach (IntPtr sheet in SheetWindows())
                {
                    Guid dispatch = new Guid("00020400-0000-0000-C000-000000000046");
                    if (AccessibleObjectFromWindow(sheet, 0xFFFFFFF0, ref dispatch, out object window) != 0 || window == null) continue;
                    try { App = ((dynamic)window).Application; }
                    catch (COMException) { }
                    if (App != null) break;
                }
            }
            // Its first sheet stands before Excel takes calls: until then it answers each with an error.
            var busy = Stopwatch.StartNew();
            while (true)
            {
                if (Ended != null) throw new StopException(Ended);
                if (_process.HasExited) throw new StopException("Excel ended by itself right after its start.");
                try { if ((bool)App.Ready) break; }
                catch (COMException) { }
                if (busy.Elapsed.TotalSeconds > 30) throw new StopException("Excel started, and was busy for 30 seconds after it.");
                Thread.Sleep(300);
            }
            // Excel's own questions stay on, as at the user's: one that comes is a finding, and the watch sees it.
            App.DisplayAlerts = true;
            // No macro runs, whatever a file holds.
            App.AutomationSecurity = 3;
        }

        /// <summary>What runs now, and how long it may take.</summary>
        internal void Limit(string step, int seconds)
        {
            _step = step;
            Interlocked.Exchange(ref _until, DateTime.UtcNow.AddSeconds(seconds).Ticks);
        }

        /// <summary>Throws where Excel is not there any more.</summary>
        internal void MustLive()
        {
            if (Ended != null) throw new StopException(Ended);
            if (_process.HasExited) throw new StopException("Excel ended by itself during " + _step + ".");
        }

        // A dialog that waits for an answer stays. One that only shows how far an export has come goes by itself, and gets longer.
        private const double Stays = 3, Exports = 25, Unread = 60;

        // Excel's own workbook windows, and the small ones of Office that come and go by themselves: the start picture, tooltips, shadows, the input method.
        private static readonly string[] Known = { "XLMAIN", "MsoSplash", "MSO_BORDEREFFECT_WINDOW_CLASS", "Net UI Tool Window", "Net UI Tool Window Layered", "OfficeTooltip", "tooltips_class32", "IME", "MSCTFIME UI", "Ghost" };

        private void Watch()
        {
            var since = new Dictionary<IntPtr, DateTime>();
            // The notice about the subscription, by its window: asked once for each.
            var notices = new Dictionary<IntPtr, bool>();
            while (!_isOver && !_process.HasExited)
            {
                string why = null;
                if (DateTime.UtcNow.Ticks > Interlocked.Read(ref _until)) why = "The time for " + _step + " was over.";
                EnumDesktopWindows(_desktop, (window, _) =>
                {
                    GetWindowThreadProcessId(window, out int owner);
                    if (owner != _process.Id || !IsWindowVisible(window)) return true;
                    string kind = Text(GetClassName, window), title = Text(GetWindowText, window);
                    lock (_seen) _seen.Add(kind + DialogWords.Title(title));
                    // A dialog, or any other window with a title that nobody named.
                    if (kind == "#32770" || kind == "NUIDialog" || kind.StartsWith("bosa_sdm", StringComparison.Ordinal) || (title.Length > 0 && !Known.Contains(kind)))
                    {
                        if (!since.TryGetValue(window, out DateTime first)) since[window] = first = DateTime.UtcNow;
                        string words = title + Inside(window);
                        bool isExport = words.IndexOf("Publishing", StringComparison.OrdinalIgnoreCase) >= 0 || words.IndexOf("Printing", StringComparison.OrdinalIgnoreCase) >= 0;
                        if ((DateTime.UtcNow - first).TotalSeconds > (isExport ? Exports : Stays))
                        {
                            if (!notices.TryGetValue(window, out bool isNotice))
                            {
                                bool? answer = kind == "NUIDialog" ? DialogWords.IsAboutTheSubscription(window) : false;
                                // Nobody presses anything in it, so it can wait until it says what it is, for a while.
                                if (answer == null && (DateTime.UtcNow - first).TotalSeconds < Unread) return true;
                                notices[window] = isNotice = answer == true;
                            }
                            if (isNotice) { lock (_seen) _seen.Add("(Microsoft's notice about the subscription, left as it is)"); return true; }
                        }
                        if ((DateTime.UtcNow - first).TotalSeconds > (isExport ? Exports : Stays)) why = why ?? "Excel showed a dialog or a window during " + _step + ": " + kind + DialogWords.Title(title) + "." + DialogWords.Of(window, Folder) + ".";
                    }
                    return true;
                }, IntPtr.Zero);
                if (why != null)
                {
                    Ended = why + " This Excel (process " + _process.Id + ") was ended.";
                    End();
                    return;
                }
                Thread.Sleep(200);
            }
        }

        // The words in a dialog, for the result.
        private static string Inside(IntPtr window)
        {
            var words = new List<string>();
            EnumChildWindows(window, (child, _) =>
            {
                string text = Text(GetWindowText, child).Trim();
                if (text.Length > 0 && words.Count < 12) words.Add(text);
                return true;
            }, IntPtr.Zero);
            return words.Count == 0 ? "" : " [" + string.Join(" | ", words) + "]";
        }

        private List<IntPtr> Mains()
        {
            var found = new List<IntPtr>();
            EnumDesktopWindows(_desktop, (window, _) =>
            {
                GetWindowThreadProcessId(window, out int owner);
                if (owner == _process.Id && Text(GetClassName, window) == "XLMAIN") found.Add(window);
                return true;
            }, IntPtr.Zero);
            return found;
        }

        private List<IntPtr> SheetWindows()
        {
            var found = new List<IntPtr>();
            foreach (IntPtr main in Mains())
                EnumChildWindows(main, (child, _) => { if (Text(GetClassName, child) == "EXCEL7") found.Add(child); return true; }, IntPtr.Zero);
            return found;
        }

        // Only the process that was started here: its own handle, never a name.
        private void End()
        {
            try { if (!_process.HasExited) _process.Kill(); }
            catch (Exception e) when (e is InvalidOperationException || e is System.ComponentModel.Win32Exception) { }
            if (!_process.WaitForExit(10000)) Console.Error.WriteLine("Process " + _process.Id + " did not end within ten seconds. Windows ends it with this program.");
        }

        /// <summary>
        /// Closes its workbooks unsaved: those that this run opened or made, and new ones with nothing in them. One that is of neither came from elsewhere, and is
        /// kept as a copy with all that was not saved in it, before it goes. Gives where, or null.
        /// </summary>
        internal string CloseBooks(string home, string keep)
        {
            string stranger = null;
            foreach (object one in ((System.Collections.IEnumerable)App.Workbooks).Cast<object>().ToList())
            {
                dynamic book = one;
                string full = book.FullName;
                bool isOurs = IsOurs(full) || (((string)book.Path).Length == 0 && (bool)book.Saved);
                if (!isOurs)
                {
                    stranger = Path.Combine(home, Prepare.Work, "not-ours-" + DateTime.Now.ToString("HHmmssfff") + (Path.GetExtension(full).Length == 0 ? ".xlsx" : Path.GetExtension(full)));
                    book.SaveCopyAs(stranger);
                }
                if (keep == null || !full.EndsWith(keep, StringComparison.OrdinalIgnoreCase)) book.Close(false);
            }
            return stranger;
        }

        /// <summary>The folder that its workbooks are of.</summary>
        internal string Folder { get; private set; }

        /// <summary>Whether this run opened or made a file.</summary>
        internal Func<string, bool> IsOurs { get; set; }

        public void Dispose()
        {
            Limit("the end of Excel", 30);
            try
            {
                if (App != null && !_process.HasExited)
                {
                    App.DisplayAlerts = false;
                    string stranger = Folder == null ? null : CloseBooks(Folder, null);
                    if (stranger != null) Console.Error.WriteLine("A workbook that is not of this run was open in this Excel. All of it is kept in " + stranger + ".");
                    if ((int)App.Workbooks.Count == 0 || Folder != null) App.Quit();
                }
            }
            catch (Exception e) when (e is COMException || e is InvalidComObjectException || e is Microsoft.CSharp.RuntimeBinder.RuntimeBinderException)
            {
                if (Ended == null) Console.Error.WriteLine("Excel's workbooks were not all closed, and it is ended as it is: " + e.Message);
            }
            App = null;
            GC.Collect();
            GC.WaitForPendingFinalizers();
            if (!_process.WaitForExit(15000)) End();
            Rest();
        }

        // The watch first: it looks at the process that is given back here.
        private void Rest()
        {
            _isOver = true;
            if (_watch.IsAlive) _watch.Join();
            MessageFilter.Revoke();
            CloseHandle(_job);
            _process.Dispose();
        }

        private static string DesktopName(IntPtr desktop)
        {
            var name = new StringBuilder(256);
            return GetUserObjectInformation(desktop, 2, name, name.Capacity * 2, out _) ? name.ToString() : "Default";
        }

        private static string Text(Func<IntPtr, StringBuilder, int, int> ask, IntPtr window)
        {
            var text = new StringBuilder(512);
            ask(window, text, text.Capacity);
            return text.ToString();
        }

        // JOBOBJECT_EXTENDED_LIMIT_INFORMATION, of which only the flag "end them as the job closes" is used.
        [StructLayout(LayoutKind.Sequential)]
        private struct JobLimits
        {
            internal long ProcessTime, JobTime;
            internal uint Flags;
            internal UIntPtr Least, Most;
            internal uint Count;
            internal UIntPtr Processors;
            internal uint Priority, Scheduling;
            internal ulong Reads, Writes, Others, ReadBytes, WrittenBytes, OtherBytes;
            internal UIntPtr ProcessMemory, JobMemory, PeakProcess, PeakJob;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr CreateJobObject(IntPtr security, IntPtr name);
        [DllImport("kernel32.dll")] private static extern bool SetInformationJobObject(IntPtr job, int kind, ref JobLimits limits, int size);
        [DllImport("kernel32.dll")] private static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);
        [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr handle);

        private delegate bool EnumWindow(IntPtr window, IntPtr data);
        [DllImport("user32.dll")] private static extern bool EnumDesktopWindows(IntPtr desktop, EnumWindow each, IntPtr data);
        [DllImport("user32.dll")] private static extern bool EnumChildWindows(IntPtr window, EnumWindow each, IntPtr data);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out int process);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr window);
        [DllImport("user32.dll", EntryPoint = "PostMessageW")] private static extern bool PostMessage(IntPtr window, uint what, IntPtr key, IntPtr more);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr window, StringBuilder text, int size);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr window, StringBuilder text, int size);
        [DllImport("user32.dll")] private static extern IntPtr GetThreadDesktop(uint thread);
        [DllImport("kernel32.dll")] private static extern uint GetCurrentThreadId();
        [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "GetUserObjectInformationW")]
        private static extern bool GetUserObjectInformation(IntPtr handle, int what, StringBuilder text, int size, out int needed);
        [DllImport("oleacc.dll")]
        private static extern int AccessibleObjectFromWindow(IntPtr window, uint what, ref Guid kind, [MarshalAs(UnmanagedType.IDispatch)] out object found);

        /// <summary>A call that Excel turns down as it is busy is made again for up to ten seconds, in place of failing at once.</summary>
        [ComImport, Guid("00000016-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IOleMessageFilter
        {
            [PreserveSig] int HandleInComingCall(int kind, IntPtr caller, int ticks, IntPtr info);
            [PreserveSig] int RetryRejectedCall(IntPtr callee, int ticks, int rejection);
            [PreserveSig] int MessagePending(IntPtr callee, int ticks, int pending);
        }

        private sealed class MessageFilter : IOleMessageFilter
        {
            [DllImport("ole32.dll")] private static extern int CoRegisterMessageFilter(IOleMessageFilter filter, out IOleMessageFilter old);
            internal static void Register() => CoRegisterMessageFilter(new MessageFilter(), out _);
            internal static void Revoke() => CoRegisterMessageFilter(null, out _);
            public int HandleInComingCall(int kind, IntPtr caller, int ticks, IntPtr info) => 0;
            public int RetryRejectedCall(IntPtr callee, int ticks, int rejection) => rejection == 2 && ticks < 10000 ? 200 : -1;
            public int MessagePending(IntPtr callee, int ticks, int pending) => 2;
        }
    }
}
