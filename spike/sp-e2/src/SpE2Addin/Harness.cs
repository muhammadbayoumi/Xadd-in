using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using Office = Microsoft.Office.Core;
using Excel = Microsoft.Office.Interop.Excel;

namespace SpE2
{
    /// <summary>
    /// The automation object the driver calls through COMAddIn.Object. Calls from the driver arrive on an RPC
    /// thread; every one is sent to Excel's main thread (OnMain), where Xadd-in's own code runs. The harness
    /// owns the event log (Application-level events, each tagged with thread, whether it arrived inside the
    /// driver's step call or after it returned, and whether the spike's own write is on the stack) and runs
    /// the suites step by step: the driver calls Step(i), waits with Excel's message loop free, then After().
    /// </summary>
    [ComVisible(true)]
    [ClassInterface(ClassInterfaceType.AutoDispatch)]
    public partial class Harness
    {
        private readonly Connect _c;
        internal Excel.Application App => _c.App;
        private readonly Control _ui;
        internal readonly uint MainThread;
        internal readonly EventLog Log;
        private Suite _suite;
        private SpikeWindow _window;
        private readonly Timer _timer = new Timer();
        private Action _timerAction;
        internal Action WindowAction;

        [DllImport("kernel32.dll")] internal static extern uint GetCurrentThreadId();

        public Harness(Connect c)
        {
            _c = c;
            MainThread = GetCurrentThreadId();
            _ui = new Control();
            _ui.CreateControl();
            IntPtr forceHandle = _ui.Handle;
            Log = new EventLog(this);
            Log.Hook(App);
            _timer.Tick += (s, e) => { _timer.Stop(); var a = _timerAction; _timerAction = null; try { a?.Invoke(); } catch (Exception ex) { Log.Note("timer action error " + U.Err(ex)); } };
        }

        private T OnMain<T>(Func<T> f) => _ui.InvokeRequired ? (T)_ui.Invoke(f) : f();

        internal string ThreadTag()
        {
            uint t = GetCurrentThreadId();
            return t == MainThread ? "main" : "thread " + t + " (" + System.Threading.Thread.CurrentThread.GetApartmentState() + ")";
        }

        public string Where() => ThreadTag();

        public string Info() => OnMain(() =>
        {
            var sb = new StringBuilder();
            sb.AppendLine("excel.version=" + App.Version);
            sb.AppendLine("excel.build=" + App.Build);
            sb.AppendLine("process.is64bit=" + Environment.Is64BitProcess + " intptr=" + IntPtr.Size);
            sb.AppendLine("process.id=" + Process.GetCurrentProcess().Id);
            sb.AppendLine("clr=" + Environment.Version);
            sb.AppendLine("thread.culture=" + CultureInfo.CurrentCulture.Name + " ui=" + CultureInfo.CurrentUICulture.Name);
            sb.AppendLine("excel.decimalSeparator=" + App.DecimalSeparator + " thousandsSeparator=" + App.ThousandsSeparator + " useSystemSeparators=" + App.UseSystemSeparators);
            sb.AppendLine("excel.international.decimal=" + U.Try(() => ((object[])App.International)?.Length));
            sb.AppendLine("excel.visible=" + App.Visible + " interactive=" + App.Interactive + " ready=" + U.Try(() => App.Ready));
            sb.AppendLine("excel.calculation=" + U.Try(() => App.Calculation) + " automationSecurity=" + U.Try(() => App.AutomationSecurity));
            sb.AppendLine("excel.autoExpandListRange=" + U.Try(() => App.AutoCorrect.AutoExpandListRange));
            var addins = new List<string>();
            foreach (Office.COMAddIn a in App.COMAddIns) { if (a.Connect) addins.Add(a.ProgId); }
            sb.AppendLine("comAddins.connected=" + string.Join(",", addins));
            return sb.ToString();
        });

        // ---------------------------------------------------------------- the step protocol

        /// <summary>Creates the suite and returns its step names, one per line.</summary>
        public string Begin(string suite, string outDir) => OnMain(() =>
        {
            try { _suite = Suites.Create(this, suite, outDir); return string.Join("\n", _suite.StepNames()); }
            catch (Exception ex) { _suite = null; return "ERROR " + U.Err(ex) + "\n" + ex.StackTrace; }
        });

        public string Step(int i) => OnMain(() => _suite == null ? "no suite" : _suite.RunStep(i));

        public string After() => OnMain(() => _suite == null ? "" : _suite.CollectAfter());

        public string Finish() => OnMain(() =>
        {
            if (_suite == null) return "no suite";
            try { return _suite.Finish(); }
            finally { _suite = null; }
        });

        /// <summary>Adds a line the driver measured itself to the running suite's record.</summary>
        public string Note(string text) => OnMain(() => { _suite?.Md.P(text); return "ok"; });

        // ---------------------------------------------------------------- deferred work on the main thread

        /// <summary>Runs a named action from a WinForms timer tick on Excel's main thread, after delayMs.</summary>
        public string Later(string what, int delayMs) => OnMain(() =>
        {
            Action a = Suites.Deferred(this, what);
            if (a == null) return "unknown " + what;
            _timerAction = a;
            _timer.Stop(); _timer.Interval = Math.Max(1, delayMs); _timer.Start();
            return "scheduled " + what;
        });

        public string Events() => OnMain(() => Log.Dump());

        public string ProbeMso(string idMso) => OnMain(() => U.Try(() => App.CommandBars.GetEnabledMso(idMso)));

        // ---------------------------------------------------------------- the visible run's helpers

        /// <summary>Screen rectangle (pixels) of a cell on the active sheet: left,top,right,bottom.</summary>
        public string CellRect(string address) => OnMain(() =>
        {
            var ws = (Excel.Worksheet)App.ActiveSheet;
            var r = ws.Range[address];
            var pane = App.ActiveWindow.ActivePane;
            double l = (double)r.Left, t = (double)r.Top, w = (double)r.Width, h = (double)r.Height;
            int x1 = pane.PointsToScreenPixelsX((int)Math.Round(l)), y1 = pane.PointsToScreenPixelsY((int)Math.Round(t));
            int x2 = pane.PointsToScreenPixelsX((int)Math.Round(l + w)), y2 = pane.PointsToScreenPixelsY((int)Math.Round(t + h));
            return x1 + "," + y1 + "," + x2 + "," + y2;
        });

        public string ShowWindowNearExcel() => OnMain(() =>
        {
            if (_window == null || _window.IsDisposed) _window = new SpikeWindow(() => { var a = WindowAction; try { a?.Invoke(); } catch (Exception ex) { Log.Note("window action error " + U.Err(ex)); } });
            GetWindowRect(new IntPtr(App.Hwnd), out var r);
            _window.Location = new Point(r.Right - 330, r.Top + (r.Bottom - r.Top) / 2);
            if (!_window.Visible) _window.Show(new Win32Owner(new IntPtr(App.Hwnd)));
            return _window.RunButton.Handle.ToInt64().ToString(CultureInfo.InvariantCulture);
        });

        public string HideWindow() => OnMain(() => { try { _window?.Hide(); } catch { } return "ok"; });

        [StructLayout(LayoutKind.Sequential)] private struct RECT { public int Left, Top, Right, Bottom; }
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr h);

        public string ActivateExcel() => OnMain(() => SetForegroundWindow(new IntPtr(App.Hwnd)).ToString());

        /// <summary>The ribbon button: runs the armed window action (the visible run arms it).</summary>
        public void RunArmed(string from) { var a = WindowAction; try { a?.Invoke(); } catch (Exception ex) { Log.Note("ribbon action error " + U.Err(ex)); } }

        public void Shutdown()
        {
            _timer.Stop();
            try { _suite?.CloseBooks(); } catch { }
            try { Log.Unhook(); } catch { }
            try { _window?.Close(); } catch { }
            _window = null;
        }
    }

    /// <summary>
    /// Application-level events, each tagged: which thread, inside the driver's step call or after it returned,
    /// and whether the spike's own write (Probe.Write) was on the stack when Excel raised it.
    /// </summary>
    internal sealed class EventLog
    {
        private readonly Harness _h;
        private Excel.AppEvents_Event _ev;
        private readonly List<string> _lines = new List<string>();
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        public bool Enabled = true;
        public bool InsideStep;
        public string WriteTag;          // set by Probe.Write around a write
        public int WriteDepth;           // stack frames at the write site
        public string CancelBeforeCloseOf; // a workbook name whose next WorkbookBeforeClose is cancelled
        public int Seq;

        public EventLog(Harness h) { _h = h; }

        public void Hook(Excel.Application app)
        {
            _ev = (Excel.AppEvents_Event)app;
            _ev.SheetChange += OnSheetChange;
            _ev.WorkbookOpen += wb => Add("WorkbookOpen", Name(wb));
            _ev.WorkbookActivate += wb => Add("WorkbookActivate", Name(wb));
            _ev.WorkbookDeactivate += wb => Add("WorkbookDeactivate", Name(wb));
            _ev.WindowActivate += (wb, wn) => Add("WindowActivate", Name(wb));
            _ev.WindowDeactivate += (wb, wn) => Add("WindowDeactivate", Name(wb));
            _ev.WorkbookBeforeClose += OnBeforeClose;
            _ev.ProtectedViewWindowOpen += p => Add("ProtectedViewWindowOpen", PvName(p));
            _ev.ProtectedViewWindowActivate += p => Add("ProtectedViewWindowActivate", PvName(p));
            _ev.ProtectedViewWindowDeactivate += p => Add("ProtectedViewWindowDeactivate", PvName(p));
            _ev.ProtectedViewWindowBeforeEdit += (Excel.ProtectedViewWindow p, ref bool cancel) => Add("ProtectedViewWindowBeforeEdit", PvName(p));
            _ev.ProtectedViewWindowBeforeClose += (Excel.ProtectedViewWindow p, Excel.XlProtectedViewCloseReason reason, ref bool cancel) => Add("ProtectedViewWindowBeforeClose", PvName(p) + " reason " + reason);
            _ev.AfterCalculate += () => Add("AfterCalculate", "");
        }

        public void Unhook()
        {
            if (_ev == null) return;
            _ev.SheetChange -= OnSheetChange;
            _ev.WorkbookBeforeClose -= OnBeforeClose;
            _ev = null;
        }

        private static string Name(Excel.Workbook wb) { try { return wb.Name; } catch (Exception ex) { return U.Err(ex); } }
        private static string PvName(Excel.ProtectedViewWindow p) { try { return p.SourceName; } catch (Exception ex) { return U.Err(ex); } }

        /// <summary>Hook for suites that want SheetChange themselves (question 11 measures its own handler).</summary>
        public Action<object, Excel.Range> SheetChangeHook;

        private void OnSheetChange(object sh, Excel.Range target)
        {
            SheetChangeHook?.Invoke(sh, target);
            if (!Enabled) return;
            string sheet = ""; try { sheet = ((Excel.Worksheet)sh).Name; } catch { }
            string addr = U.Addr(target);
            string areas = U.Try(() => target.Areas.Count);
            string cells = U.Try(() => target.CountLarge);
            Add("SheetChange", sheet + "!" + addr + " areas " + areas + " cells " + cells);
        }

        private void OnBeforeClose(Excel.Workbook wb, ref bool cancel)
        {
            string n = Name(wb);
            bool doCancel = CancelBeforeCloseOf != null && n == CancelBeforeCloseOf;
            if (doCancel) { cancel = true; CancelBeforeCloseOf = null; }
            Add("WorkbookBeforeClose", n + " saved=" + U.Try(() => wb.Saved) + (doCancel ? " -> Cancel=true" : ""));
        }

        public void Note(string s) => Add("note", s);

        private void Add(string ev, string detail)
        {
            if (!Enabled && ev != "WorkbookBeforeClose") return;
            string st = Environment.StackTrace;
            int depth = new StackTrace(false).FrameCount;
            bool ownWrite = st.Contains("SpE2.Probe.Run");
            string where = (InsideStep ? "inside" : "after") + ", " + _h.ThreadTag() +
                           (WriteTag != null ? ", during write '" + WriteTag + "'" : "") +
                           (ownWrite ? ", own write on stack (frames " + depth + " vs " + WriteDepth + " at the write)" : "");
            lock (_lines) _lines.Add(string.Format(CultureInfo.InvariantCulture, "#{0} +{1}ms {2} {3} [{4}]", ++Seq, _clock.ElapsedMilliseconds, ev, detail, where));
        }

        public List<string> Take()
        {
            lock (_lines) { var r = new List<string>(_lines); _lines.Clear(); return r; }
        }

        public string Dump() { lock (_lines) return string.Join("\n", _lines); }
    }

    /// <summary>The spike's own writes. Its name is what the event log looks for on the stack.</summary>
    internal static class Probe
    {
        public static void Write(EventLog log, Excel.Range r, object value, string tag) => Run(log, tag, () => r.Value2 = value);

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        public static void Run(EventLog log, string tag, Action a)
        {
            log.WriteTag = tag;
            log.WriteDepth = new StackTrace(false).FrameCount;
            try { a(); }
            finally { log.WriteTag = null; }
        }
    }

    /// <summary>One suite: named steps, each run inside one driver call; events inside and after are recorded per step.</summary>
    internal sealed class Suite
    {
        public readonly string Name, OutDir;
        public readonly Md Md = new Md();
        public readonly Harness H;
        public readonly List<KeyValuePair<string, Func<string>>> Steps = new List<KeyValuePair<string, Func<string>>>();
        public readonly List<Excel.Workbook> Books = new List<Excel.Workbook>();
        public readonly List<Action> Cleanup = new List<Action>();
        public string Intro = "";
        public bool StepTable = true;
        private readonly List<string[]> _rows = new List<string[]>();
        private int _current = -1;
        private readonly Stopwatch _sw = Stopwatch.StartNew();

        public Suite(Harness h, string name, string outDir) { H = h; Name = name; OutDir = outDir; }

        public void Add(string step, Func<string> run) => Steps.Add(new KeyValuePair<string, Func<string>>(step, run));

        public IEnumerable<string> StepNames() { foreach (var s in Steps) yield return s.Key; }

        public string RunStep(int i)
        {
            H.Log.Take();
            _current = i;
            H.Log.InsideStep = true;
            string r;
            var sw = Stopwatch.StartNew();
            try { r = Steps[i].Value(); }
            catch (Exception ex) { r = "ERROR " + U.Err(ex); }
            finally { H.Log.InsideStep = false; }
            var inside = H.Log.Take();
            _rows.Add(new[] { (i + 1).ToString(CultureInfo.InvariantCulture), Steps[i].Key, r, inside.Count.ToString(CultureInfo.InvariantCulture), string.Join("<br>", inside), "", "" });
            return Steps[i].Key + " -> " + r + " | inside: " + string.Join(" ; ", inside) + " (" + sw.ElapsedMilliseconds + " ms)";
        }

        public string CollectAfter()
        {
            var after = H.Log.Take();
            if (_rows.Count > 0) { var row = _rows[_rows.Count - 1]; row[5] = after.Count.ToString(CultureInfo.InvariantCulture); row[6] = string.Join("<br>", after); }
            return string.Join(" ; ", after);
        }

        public void CloseBooks()
        {
            foreach (var a in Cleanup) { try { a(); } catch { } }
            Cleanup.Clear();
            foreach (var wb in Books) { try { wb.Saved = true; wb.Close(false); } catch { } }
            Books.Clear();
        }

        public string Finish()
        {
            CloseBooks();
            H.Log.Take();
            var all = new Md();
            all.P("## " + Name);
            all.P("");
            if (Intro.Length > 0) { all.P(Intro); all.P(""); }
            if (StepTable && _rows.Count > 0)
            {
                all.Head("#", "Step", "Result", "Events inside (n)", "Events raised inside the step's call", "After (n)", "Events after it returned (300 ms, message loop free)");
                foreach (var r in _rows) all.Row(r[0], r[1], r[2], r[3], r[4], r[5], r[6]);
            }
            all.P(Md.ToString());
            all.P("");
            all.P("_Suite " + Name + ": " + _sw.ElapsedMilliseconds + " ms, in-process on Excel's main thread, Excel " + H.App.Version + " build " + H.App.Build +
                  (Environment.Is64BitProcess ? ", 64-bit" : ", 32-bit") + ", Excel " + (H.App.Visible ? "visible" : "hidden") + "._");
            var path = System.IO.Path.Combine(OutDir, Name + ".md");
            all.Save(path);
            return path;
        }
    }
}
