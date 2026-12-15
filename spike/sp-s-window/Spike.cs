// SP-S window spike (#303 -7751214607, #131). Never merges.
// A COM add-in (IDTExtensibility2) that runs inside EXCEL.EXE and records, to a log file, what Windows and
// WinForms do with a modeless Form owned by an Excel window: ownership, lifecycle, focus and DPI contexts.
// run-spike.ps1 registers it under HKCU with LoadBehavior 0, starts a separate Excel, connects it through
// COMAddIns, calls Run(scenario) and reads the log.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Excel = Microsoft.Office.Interop.Excel;

namespace SpSWindowSpike
{
    [ComImport, Guid("B65AD801-ABAF-11D0-BB8B-00A0C90F2744"), TypeLibType((short)0x1040)]
    // "ref Array" must be marshalled as SAFEARRAY(VARIANT) explicitly: the default for System.Array is the _Array
    // interface, and Excel crashed in clr.dll (0xc0000005, 80131506) on Connect until this was spelled out.
    public interface IDTExtensibility2
    {
        [DispId(1)] void OnConnection([In, MarshalAs(UnmanagedType.IDispatch)] object Application, [In] int ConnectMode,
            [In, MarshalAs(UnmanagedType.IDispatch)] object AddInInst, [In, MarshalAs(UnmanagedType.SafeArray, SafeArraySubType = VarEnum.VT_VARIANT)] ref Array custom);
        [DispId(2)] void OnDisconnection([In] int RemoveMode, [In, MarshalAs(UnmanagedType.SafeArray, SafeArraySubType = VarEnum.VT_VARIANT)] ref Array custom);
        [DispId(3)] void OnAddInsUpdate([In, MarshalAs(UnmanagedType.SafeArray, SafeArraySubType = VarEnum.VT_VARIANT)] ref Array custom);
        [DispId(4)] void OnStartupComplete([In, MarshalAs(UnmanagedType.SafeArray, SafeArraySubType = VarEnum.VT_VARIANT)] ref Array custom);
        [DispId(5)] void OnBeginShutdown([In, MarshalAs(UnmanagedType.SafeArray, SafeArraySubType = VarEnum.VT_VARIANT)] ref Array custom);
    }

    static class N
    {
        [DllImport("kernel32.dll")] public static extern uint GetCurrentThreadId();
        [DllImport("user32.dll")] public static extern IntPtr GetThreadDpiAwarenessContext();
        [DllImport("user32.dll")] public static extern IntPtr SetThreadDpiAwarenessContext(IntPtr c);
        [DllImport("user32.dll")] public static extern IntPtr GetWindowDpiAwarenessContext(IntPtr h);
        [DllImport("user32.dll")] public static extern bool AreDpiAwarenessContextsEqual(IntPtr a, IntPtr b);
        [DllImport("user32.dll")] public static extern int GetAwarenessFromDpiAwarenessContext(IntPtr c);
        [DllImport("user32.dll")] public static extern uint GetDpiForWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern uint GetDpiForSystem();
        [DllImport("user32.dll")] public static extern IntPtr GetDpiAwarenessContextForProcess(IntPtr hProcess);
        [DllImport("user32.dll")] public static extern int GetDpiFromDpiAwarenessContext(IntPtr c);
        [DllImport("shcore.dll")] public static extern int GetProcessDpiAwareness(IntPtr h, out int v);
        [DllImport("shcore.dll")] public static extern int GetDpiForMonitor(IntPtr hmon, int type, out uint x, out uint y);
        [DllImport("user32.dll")] public static extern IntPtr MonitorFromWindow(IntPtr h, uint flags);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern IntPtr GetActiveWindow();
        [DllImport("user32.dll")] public static extern IntPtr GetFocus();
        [DllImport("user32.dll")] public static extern IntPtr GetWindow(IntPtr h, uint cmd);
        [DllImport("user32.dll")] public static extern IntPtr GetTopWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsWindowEnabled(IntPtr h);
        [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindowEx(IntPtr p, IntPtr after, string cls, string title);
        [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, uint msg, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] public static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr clip, MonEnum cb, IntPtr data);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern bool GetMonitorInfo(IntPtr hmon, ref MONITORINFOEX mi);
        public delegate bool MonEnum(IntPtr hmon, IntPtr hdc, ref RECT r, IntPtr data);
        [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; public override string ToString() => $"{L},{T},{R},{B}"; }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct MONITORINFOEX { public int cbSize; public RECT rcMonitor; public RECT rcWork; public uint dwFlags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string szDevice; }
        public const uint GW_HWNDNEXT = 2, GW_HWNDPREV = 3, GW_OWNER = 4;
        public const uint WM_CLOSE = 0x10, WM_DESTROY = 0x2, WM_NCDESTROY = 0x82, WM_DPICHANGED = 0x02E0,
            WM_SHOWWINDOW = 0x18, WM_ACTIVATE = 0x6, WM_DPICHANGED_AFTERPARENT = 0x2E3;
    }

    static class Dpi
    {
        public static readonly IntPtr Unaware = new IntPtr(-1), System_ = new IntPtr(-2), PerMonitor = new IntPtr(-3),
            PerMonitorV2 = new IntPtr(-4), UnawareGdiScaled = new IntPtr(-5);

        public static string Name(IntPtr c)
        {
            if (c == IntPtr.Zero) return "NULL";
            try
            {
                if (N.AreDpiAwarenessContextsEqual(c, Unaware)) return "UNAWARE";
                if (N.AreDpiAwarenessContextsEqual(c, System_)) return "SYSTEM_AWARE";
                if (N.AreDpiAwarenessContextsEqual(c, PerMonitor)) return "PER_MONITOR_AWARE";
                if (N.AreDpiAwarenessContextsEqual(c, PerMonitorV2)) return "PER_MONITOR_AWARE_V2";
                if (N.AreDpiAwarenessContextsEqual(c, UnawareGdiScaled)) return "UNAWARE_GDISCALED";
                return "other(awareness=" + N.GetAwarenessFromDpiAwarenessContext(c) + ")";
            }
            catch (Exception e) { return "err:" + e.GetType().Name; }
        }

        public static string Thread() => Name(N.GetThreadDpiAwarenessContext()) + "/a" + N.GetAwarenessFromDpiAwarenessContext(N.GetThreadDpiAwarenessContext());
        public static string Window(IntPtr h) => h == IntPtr.Zero || !N.IsWindow(h) ? "nowindow" : Name(N.GetWindowDpiAwarenessContext(h)) + "/dpi" + N.GetDpiForWindow(h);
        public static string Process()
        {
            string s;
            // NULL measures the calling thread's view; the real handle measures the process (both are logged).
            var hp = System.Diagnostics.Process.GetCurrentProcess().Handle;
            try { var c = N.GetDpiAwarenessContextForProcess(hp); s = Name(c) + "/a" + N.GetAwarenessFromDpiAwarenessContext(c); }
            catch (Exception e) { s = "err:" + e.GetType().Name; }
            try { N.GetProcessDpiAwareness(hp, out int v); s += " shcore(h)=" + v; } catch { }
            try { N.GetProcessDpiAwareness(IntPtr.Zero, out int v0); s += " shcore(NULL)=" + v0; } catch { }
            return s;
        }
    }

    sealed class Owner : IWin32Window { public Owner(IntPtr h) { Handle = h; } public IntPtr Handle { get; } }

    static class Log
    {
        static readonly object Gate = new object();
        static int _seq;
        public static string PathName = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(System.IO.Path.GetDirectoryName(new Uri(typeof(Log).Assembly.CodeBase).LocalPath)), "out", "spike.log");
        public static string Scenario = "-";
        public static uint MainTid;

        public static void W(string evt, string detail = "")
        {
            string line;
            lock (Gate)
            {
                _seq++;
                line = $"{_seq:D4} t={Environment.TickCount & 0x7fffffff} tid={N.GetCurrentThreadId()}{(N.GetCurrentThreadId() == MainTid ? "(main)" : "(OTHER," + System.Threading.Thread.CurrentThread.GetApartmentState() + ")")} [{Scenario}] {evt} thr={Dpi.Thread()} {detail}";
            }
            try { if (PathName != null) File.AppendAllText(PathName, line + Environment.NewLine, Encoding.UTF8); } catch { }
            Debug.WriteLine(line);
        }
    }

    static class Win
    {
        public static string Hex(IntPtr h) => "0x" + h.ToInt64().ToString("X");
        public static string Cls(IntPtr h) { var sb = new StringBuilder(256); N.GetClassName(h, sb, 256); return sb.ToString(); }
        public static int Z(IntPtr target)
        {
            int i = 0;
            for (var h = N.GetTopWindow(IntPtr.Zero); h != IntPtr.Zero; h = N.GetWindow(h, N.GW_HWNDNEXT), i++)
                if (h == target) return i;
            return -1;
        }
        // Walks GW_HWNDPREV from `lower` and reports whether `upper` is found above it.
        public static bool Above(IntPtr upper, IntPtr lower)
        {
            for (var h = N.GetWindow(lower, N.GW_HWNDPREV); h != IntPtr.Zero; h = N.GetWindow(h, N.GW_HWNDPREV))
                if (h == upper) return true;
            return false;
        }
        public static string Fg()
        {
            var f = N.GetForegroundWindow();
            N.GetWindowThreadProcessId(f, out uint pid);
            return $"fg={Hex(f)}({Cls(f)},pid{pid}{(pid == (uint)Process.GetCurrentProcess().Id ? ",excel" : ",OTHER")})";
        }
        public static string State(string name, IntPtr h)
        {
            if (h == IntPtr.Zero) return $"{name}=null";
            if (!N.IsWindow(h)) return $"{name}={Hex(h)}:DESTROYED";
            return $"{name}={Hex(h)}:{Cls(h)} vis={N.IsWindowVisible(h)} icon={N.IsIconic(h)} en={N.IsWindowEnabled(h)} z={Z(h)} owner={Hex(N.GetWindow(h, N.GW_OWNER))} ctx={Dpi.Window(h)}";
        }
    }

    public class SpikeForm : Form
    {
        public readonly string Tag2;
        public bool ActivateOwnerOnClose;
        public IntPtr OwnerHwnd;
        public SpikeForm(string tag)
        {
            Tag2 = tag;
            Text = "SP-S spike " + tag;
            Width = 420; Height = 260;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            Left = 200; Top = 200;
            Controls.Add(new TextBox { Left = 20, Top = 20, Width = 300, Text = "spike " + tag });
        }
        void L(string e, string d = "") => Log.W("form[" + Tag2 + "]." + e, d);
        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); L("HandleCreated", Win.State("self", Handle) + " DeviceDpi=" + DeviceDpi); }
        protected override void OnHandleDestroyed(EventArgs e) { L("OnHandleDestroyed", "IsDisposed=" + IsDisposed + " Disposing=" + Disposing + " RecreatingHandle=" + RecreatingHandle); base.OnHandleDestroyed(e); }
        protected override void OnFormClosing(FormClosingEventArgs e) { L("FormClosing", "reason=" + e.CloseReason); base.OnFormClosing(e); }
        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            L("FormClosed", "reason=" + e.CloseReason);
            base.OnFormClosed(e);
            if (ActivateOwnerOnClose && OwnerHwnd != IntPtr.Zero) L("ActivateOwner", "SetForegroundWindow=" + N.SetForegroundWindow(OwnerHwnd));
        }
        protected override void OnActivated(EventArgs e) { L("Activated"); base.OnActivated(e); }
        protected override void OnDeactivate(EventArgs e) { L("Deactivate", Win.Fg()); base.OnDeactivate(e); }
        protected override void OnDpiChanged(DpiChangedEventArgs e) { L("OnDpiChanged(WinForms)", e.DeviceDpiOld + "->" + e.DeviceDpiNew); base.OnDpiChanged(e); }
        protected override void Dispose(bool disposing) { L("Dispose", "disposing=" + disposing); base.Dispose(disposing); }
        protected override void WndProc(ref Message m)
        {
            switch ((uint)m.Msg)
            {
                case N.WM_DPICHANGED: L("WM_DPICHANGED", "wParam=" + m.WParam.ToInt64().ToString("X") + " handlerCtx=" + Dpi.Thread()); break;
                case N.WM_CLOSE: L("WM_CLOSE"); break;
                case N.WM_DESTROY: L("WM_DESTROY"); break;
                case N.WM_NCDESTROY: L("WM_NCDESTROY"); break;
                case N.WM_SHOWWINDOW: L("WM_SHOWWINDOW", "show=" + m.WParam + " status=" + m.LParam); break;
            }
            base.WndProc(ref m);
        }
    }

    [ComVisible(true), Guid("6B1C2D33-7A51-4C7E-9E0B-5F1A2B3C4D51"), ProgId("SpSWindowSpike.Connect"), ClassInterface(ClassInterfaceType.AutoDispatch)]
    public class Connect : IDTExtensibility2
    {
        Excel.Application _app;
        Control _marshal;
        readonly List<string> _early = new List<string>();
        Func<Excel.Workbook, bool> _beforeClose; // returns Cancel
        readonly List<SpikeForm> _forms = new List<SpikeForm>();
        System.Windows.Forms.Timer _timer;
        readonly Queue<KeyValuePair<int, Action>> _steps = new Queue<KeyValuePair<int, Action>>();

        public void OnConnection(object Application, int ConnectMode, object AddInInst, ref Array custom)
        {
            Log.MainTid = N.GetCurrentThreadId();
            Log.W("OnConnection.enter", "proc=" + Dpi.Process() + " mode=" + ConnectMode);
            _early.Add("OnConnection thr=" + Dpi.Thread() + " proc=" + Dpi.Process() + " mode=" + ConnectMode);
            _app = (Excel.Application)Application;
            try { AddInInst.GetType().InvokeMember("Object", System.Reflection.BindingFlags.SetProperty, null, AddInInst, new object[] { this }); }
            catch (Exception e) { _early.Add("set Object failed " + e.Message); }
            Init();
            Log.W("OnConnection.exit");
        }

        bool _inited;
        void Init()
        {
            if (_inited) return;
            _inited = true;
            _marshal = new Control();
            _marshal.CreateControl();
            _early.Add("marshal control ctx=" + Dpi.Window(_marshal.Handle) + " syncctx=" + (SynchronizationContext.Current?.GetType().Name ?? "null"));
            var ev = (Excel.AppEvents_Event)_app;
            ev.WorkbookBeforeClose += OnWorkbookBeforeClose;
            ev.WindowActivate += (wb, w) => Log.W("xl.WindowActivate", "wb=" + Safe(() => wb.Name) + " hwnd=" + Safe(() => Win.Hex(new IntPtr(w.Hwnd))));
            ev.WindowDeactivate += (wb, w) => Log.W("xl.WindowDeactivate", "wb=" + Safe(() => wb.Name));
            ev.WorkbookDeactivate += wb => Log.W("xl.WorkbookDeactivate", "wb=" + Safe(() => wb.Name));
            Log.W("Init done");
        }

        static string Safe(Func<string> f) { try { return f(); } catch (Exception e) { return "err:" + e.GetType().Name; } }

        void OnWorkbookBeforeClose(Excel.Workbook wb, ref bool Cancel)
        {
            var forms = new StringBuilder();
            foreach (var f in _forms) forms.Append($" form[{f.Tag2}] alive={N.IsWindow(f.IsHandleCreated ? f.Handle : IntPtr.Zero)} vis={(f.IsHandleCreated && N.IsWindowVisible(f.Handle))} disposed={f.IsDisposed};");
            Log.W("xl.WorkbookBeforeClose", "wb=" + Safe(() => wb.Name) + " saved=" + Safe(() => wb.Saved.ToString()) + forms);
            if (_beforeClose != null)
            {
                try { Cancel = _beforeClose(wb); } catch (Exception e) { Log.W("beforeClose hook threw", e.GetType().Name + ": " + e.Message); }
                Log.W("xl.WorkbookBeforeClose.exit", "Cancel=" + Cancel);
            }
        }

        public void OnDisconnection(int RemoveMode, ref Array custom)
        {
            var forms = new StringBuilder();
            foreach (var f in _forms) forms.Append($" form[{f.Tag2}] handleCreated={f.IsHandleCreated} disposed={f.IsDisposed};");
            Log.W("OnDisconnection", "mode=" + RemoveMode + forms);
        }
        public void OnAddInsUpdate(ref Array custom) { }
        public void OnStartupComplete(ref Array custom) { _early.Add("OnStartupComplete thr=" + Dpi.Thread()); }
        public void OnBeginShutdown(ref Array custom)
        {
            var forms = new StringBuilder();
            foreach (var f in _forms) forms.Append($" form[{f.Tag2}] handleCreated={f.IsHandleCreated} disposed={f.IsDisposed};");
            Log.W("OnBeginShutdown", forms.ToString());
        }

        // ---- entry points called by the driver (incoming cross-process COM calls on Excel's thread) ----
        public string Ping() => "pong pid=" + Process.GetCurrentProcess().Id + " thr=" + Dpi.Thread();

        public string Run(string scenario, string logPath)
        {
            Log.PathName = logPath;
            Log.Scenario = scenario;
            Log.W("Run.entry(incoming COM call)", "pid=" + Process.GetCurrentProcess().Id + " proc=" + Dpi.Process());
            // The driver's call may not arrive on Excel's main thread; every scenario runs there, started by a post.
            _marshal.BeginInvoke((Action)(() => Start(scenario)));
            return "posted " + scenario;
        }

        void Start(string scenario)
        {
            Log.W("Start (posted to main thread)", "proc=" + Dpi.Process());
            _steps.Clear();
            switch (scenario)
            {
                case "env": Env(); break;
                case "q1-active": Q1(false); break;
                case "q1-apphwnd": Q1(true); break;
                case "q1-newwindow": Q1NewWindow(); break;
                case "s3-userclose": S3UserClose(false); break;
                case "s3-cancel": S3UserClose(true); break;
                case "s3-focus": S3Focus(); break;
                case "s2-pmv2": S2Pmv2(); break;
                case "quit": Quit(false); break;
                case "quit-wmclose": Quit(true); break;
                default: Log.W("unknown scenario"); return;
            }
            Step(300, () => Log.W("scenario-done"));
            StartSteps();
        }

        void Step(int delayMs, Action a) => _steps.Enqueue(new KeyValuePair<int, Action>(delayMs, a));

        void StartSteps()
        {
            if (_timer == null) { _timer = new System.Windows.Forms.Timer(); _timer.Tick += Tick; }
            Next();
        }
        void Next()
        {
            if (_steps.Count == 0) return;
            _timer.Interval = Math.Max(1, _steps.Peek().Key);
            _timer.Start();
        }
        void Tick(object s, EventArgs e)
        {
            _timer.Stop();
            var a = _steps.Dequeue().Value;
            try { a(); } catch (Exception ex) { Log.W("STEP THREW", ex.GetType().Name + ": " + ex.Message.Replace("\r", " ").Replace("\n", " ")); }
            Next();
        }

        Excel.Workbook NewBook(string label)
        {
            var wb = _app.Workbooks.Add();
            ((Excel.Worksheet)wb.Worksheets[1]).Range["A1"].Value2 = label;
            wb.Saved = true;
            return wb;
        }
        static IntPtr H(Excel.Window w) => new IntPtr(w.Hwnd);
        // What the window's close box sends. (WM_CLOSE posted to an XLMAIN quits all of Excel: measured, RECORD.md.)
        static void UserClose(IntPtr h) { Log.W("posting WM_SYSCOMMAND SC_CLOSE (close box)", Win.Hex(h)); N.PostMessage(h, 0x0112, new IntPtr(0xF060), IntPtr.Zero); }

        SpikeForm ShowForm(string tag, IntPtr owner)
        {
            var f = new SpikeForm(tag) { OwnerHwnd = owner };
            _forms.Add(f);
            f.Show(new Owner(owner));
            Log.W("shown " + tag, Win.State("form", f.Handle) + " | " + Win.State("owner", owner));
            return f;
        }

        void Snap(string what, SpikeForm f, params KeyValuePair<string, IntPtr>[] others)
        {
            var sb = new StringBuilder();
            IntPtr fh = f != null && f.IsHandleCreated ? f.Handle : IntPtr.Zero;
            sb.Append(f == null ? "" : $"form[{f.Tag2}] disposed={f.IsDisposed} handleCreated={f.IsHandleCreated} " + Win.State("formWin", fh));
            foreach (var o in others)
            {
                sb.Append(" | ").Append(Win.State(o.Key, o.Value));
                if (fh != IntPtr.Zero && N.IsWindow(fh) && N.IsWindow(o.Value)) sb.Append($" formAbove{o.Key}={Win.Above(fh, o.Value)}");
            }
            sb.Append(" | ").Append(Win.Fg()).Append(" active=").Append(Win.Hex(N.GetActiveWindow()));
            Log.W("snap:" + what, sb.ToString());
        }
        static KeyValuePair<string, IntPtr> P(string n, IntPtr h) => new KeyValuePair<string, IntPtr>(n, h);

        // ---------------- scenarios ----------------
        void Env()
        {
            foreach (var s in _early) Log.W("early", s);
            Log.W("env", "os=" + Environment.OSVersion + " clr=" + Environment.Version + " is64=" + Environment.Is64BitProcess
                + " excel=" + Safe(() => _app.Version + "." + _app.Build) + " systemDpi=" + N.GetDpiForSystem()
                + " WinFormsConfigDpiAwareness=" + Safe(() => System.Configuration.ConfigurationManager.AppSettings["DpiAwareness"] ?? "unset")
                + " appdomainConfig=" + AppDomain.CurrentDomain.SetupInformation.ConfigurationFile);
            var mons = new List<string>();
            N.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr hm, IntPtr dc, ref N.RECT r, IntPtr d) =>
            {
                var mi = new N.MONITORINFOEX { cbSize = Marshal.SizeOf(typeof(N.MONITORINFOEX)) };
                N.GetMonitorInfo(hm, ref mi);
                N.GetDpiForMonitor(hm, 0, out uint x, out uint y);
                mons.Add($"{mi.szDevice} rect={mi.rcMonitor} effDpi={x}");
                return true;
            }, IntPtr.Zero);
            Log.W("monitors", "count=" + mons.Count + " " + string.Join(" ; ", mons));
            var wb = NewBook("env");
            var appH = new IntPtr(_app.Hwnd);
            var winH = H(_app.ActiveWindow);
            Log.W("excel windows", "Application.Hwnd=" + Win.Hex(appH) + " ActiveWindow.Hwnd=" + Win.Hex(winH) + " equal=" + (appH == winH));
            Log.W("excel window ctx", Win.State("XLMAIN(app)", appH) + " | " + Win.State("ActiveWindow", winH));
            var desk = N.FindWindowEx(winH, IntPtr.Zero, "XLDESK", null);
            var e7 = desk == IntPtr.Zero ? IntPtr.Zero : N.FindWindowEx(desk, IntPtr.Zero, "EXCEL7", null);
            Log.W("excel child ctx", Win.State("XLDESK", desk) + " | " + Win.State("EXCEL7", e7));
            var addins = new StringBuilder();
            dynamic xl = _app; foreach (dynamic ca in xl.COMAddIns) { try { addins.Append((string)ca.ProgId + "=" + (bool)ca.Connect + "; "); } catch { } }
            Log.W("comaddins", addins.ToString());
            _marshal.BeginInvoke((Action)(() => Log.W("entry:Control.BeginInvoke callback")));
            Step(50, () => Log.W("entry:WinForms Timer tick"));
            Step(50, () =>
            {
                Log.W("entry:before await", "syncctx=" + (SynchronizationContext.Current?.GetType().Name ?? "null"));
                AwaitProbe();
            });
            Step(200, () =>
            {
                // Excel event handler context: trigger WindowActivate by activating another workbook.
                var wb2 = NewBook("env2"); wb2.Activate(); wb.Activate();
            });
            Step(200, () =>
            {
                // A form created straight from a Timer tick, no context block: the "option A" window.
                var f = ShowForm("env-noblock", H(_app.ActiveWindow));
                Log.W("noblock form", Win.State("form", f.Handle) + " DeviceDpi=" + f.DeviceDpi);
                f.Close();
            });
        }

        async void AwaitProbe()
        {
            await Task.Delay(30);
            Log.W("entry:await continuation", "managedThread=" + Thread.CurrentThread.ManagedThreadId + " syncctx=" + (SynchronizationContext.Current?.GetType().Name ?? "null"));
        }

        void Q1(bool useAppHwnd)
        {
            Excel.Workbook keeper = null, wb1 = null, wb2 = null;
            SpikeForm f = null;
            IntPtr owner = IntPtr.Zero, w1 = IntPtr.Zero, w2 = IntPtr.Zero;
            string tag = useAppHwnd ? "apphwnd" : "active";
            Step(10, () =>
            {
                keeper = NewBook("keeper-" + tag);
                wb1 = NewBook("wb1-" + tag);
                wb1.Activate();
                w1 = H(wb1.Windows[1]);
                var appH = new IntPtr(_app.Hwnd);
                var actH = H(_app.ActiveWindow);
                Log.W("owners", "Application.Hwnd=" + Win.Hex(appH) + " ActiveWindow.Hwnd=" + Win.Hex(actH) + " wb1.Windows[1].Hwnd=" + Win.Hex(w1) + " keeper=" + Win.Hex(H(keeper.Windows[1])));
                owner = useAppHwnd ? appH : actH;
                f = ShowForm(tag, owner);
            });
            Step(500, () => Snap("after show", f, P("owner", owner), P("wb1", w1)));
            Step(10, () => Log.W("SetForegroundWindow(wb1)", "ok=" + N.SetForegroundWindow(w1)));
            Step(500, () => Snap("wb1 activated (owner raised)", f, P("owner", owner), P("wb1", w1)));
            Step(10, () => { wb1.Windows[1].WindowState = Excel.XlWindowState.xlMinimized; });
            Step(700, () => Snap("wb1 minimised", f, P("owner", owner), P("wb1", w1)));
            Step(10, () => { wb1.Windows[1].WindowState = Excel.XlWindowState.xlNormal; wb1.Activate(); });
            Step(700, () => Snap("wb1 restored", f, P("owner", owner), P("wb1", w1)));
            Step(10, () => { wb2 = NewBook("wb2-" + tag); wb2.Activate(); w2 = H(wb2.Windows[1]); Log.W("Application.Hwnd now", Win.Hex(new IntPtr(_app.Hwnd))); });
            Step(700, () => Snap("switched to wb2", f, P("owner", owner), P("wb1", w1), P("wb2", w2)));
            Step(10, () => { wb1.Activate(); });
            Step(700, () => Snap("back to wb1", f, P("owner", owner), P("wb1", w1), P("wb2", w2)));
            // Close the workbook the user sees as the form's (wb1), as a user would: WM_CLOSE to its window.
            Step(10, () => { Log.W("wb1.Close(false) from a timer tick (object-model close, as Ctrl+W)"); wb1.Close(false); Log.W("wb1.Close returned", "form alive=" + (f.IsHandleCreated && N.IsWindow(f.Handle))); });
            Step(1200, () => Snap("after wb1 closed", f, P("owner", owner), P("wb2", w2), P("keeper", H(keeper.Windows[1]))));
            Step(10, () =>
            {
                if (f.IsDisposed || !f.IsHandleCreated) return;
                // Still alive (the apphwnd case may own another window): close the workbook whose window owns it.
                Log.W("form still alive; closing the window that owns it", Win.State("owner", owner));
                foreach (Excel.Workbook b in _app.Workbooks)
                    if (H(b.Windows[1]) == owner) { Log.W("owner belongs to", b.Name); b.Close(false); }
            });
            Step(1200, () => Snap("end", f, P("owner", owner)));
            Step(10, () => { foreach (Excel.Workbook b in _app.Workbooks) if (b.Name != keeper.Name) { b.Saved = true; b.Close(false); } if (!f.IsDisposed) f.Close(); });
        }

        void Q1NewWindow()
        {
            Excel.Workbook keeper = null, wb = null;
            SpikeForm f = null;
            IntPtr w1 = IntPtr.Zero, w2 = IntPtr.Zero;
            Step(10, () =>
            {
                keeper = NewBook("keeper-nw");
                wb = NewBook("wb-nw"); wb.Activate();
                w1 = H(wb.Windows[1]);
                var nw = wb.NewWindow();
                w2 = H(nw);
                Log.W("windows", "w1=" + Win.Hex(w1) + " w2=" + Win.Hex(w2) + " count=" + wb.Windows.Count + " Application.Hwnd=" + Win.Hex(new IntPtr(_app.Hwnd)));
                wb.Windows[1].Activate();
                f = ShowForm("newwindow", w1);
            });
            Step(500, () => Snap("shown, owner=w1", f, P("w1", w1), P("w2", w2)));
            Step(10, () => { Log.W("closing w1 (Window.Close)"); foreach (Excel.Window w in wb.Windows) if (H(w) == w1) w.Close(); });
            Step(1000, () => Snap("after w1 closed", f, P("w1", w1), P("w2", w2)));
            Step(10, () => Log.W("workbook still open", "windows=" + Safe(() => wb.Windows.Count.ToString())));
            Step(10, () => { wb.Saved = true; wb.Close(false); if (!f.IsDisposed) f.Close(); });
        }

        void S3UserClose(bool cancel)
        {
            Excel.Workbook keeper = null, wb = null;
            SpikeForm f = null;
            IntPtr w = IntPtr.Zero;
            string tag = cancel ? "cancel" : "userclose";
            bool cancelOnce = cancel;
            Step(10, () =>
            {
                keeper = NewBook("keeper-" + tag);
                wb = NewBook("wb-" + tag); wb.Activate();
                w = H(wb.Windows[1]);
                f = ShowForm(tag, w);
                _beforeClose = b =>
                {
                    if (b.Name != wb.Name) return false;
                    Log.W("hook: form at BeforeClose", Win.State("form", f.IsHandleCreated ? f.Handle : IntPtr.Zero) + " disposed=" + f.IsDisposed);
                    var sh = (Excel.Worksheet)b.Worksheets[1];
                    try
                    {
                        sh.Range["B2"].Value2 = "written in BeforeClose";
                        Log.W("hook: write B2", "readback=" + Safe(() => (string)sh.Range["B2"].Value2) + " Saved after write=" + b.Saved);
                    }
                    catch (Exception e) { Log.W("hook: write B2 REFUSED", e.GetType().Name + " 0x" + Marshal.GetHRForException(e).ToString("X") + " " + e.Message); }
                    b.Saved = true; // keeps Excel's save prompt away so the spike runs unattended
                    if (cancelOnce) { cancelOnce = false; return true; }
                    return false;
                };
            });
            Step(500, () => Snap("shown", f, P("wb", w)));
            Step(10, () => UserClose(w));
            Step(1200, () =>
            {
                bool open = false;
                foreach (Excel.Workbook b in _app.Workbooks) if (b.Name == wb.Name) open = true;
                Snap("after close attempt, workbookOpen=" + open, f, P("wb", w));
            });
            if (cancel)
            {
                Step(10, () => { Log.W("now closing from code: wb.Close(false) with Cancel once more"); cancelOnce = true; try { wb.Close(false); Log.W("wb.Close returned"); } catch (Exception e) { Log.W("wb.Close threw", e.GetType().Name + " " + e.Message); } });
                Step(800, () =>
                {
                    bool open = false;
                    foreach (Excel.Workbook b in _app.Workbooks) if (b.Name == wb.Name) open = true;
                    Snap("after code close with Cancel, workbookOpen=" + open, f, P("wb", w));
                });
                Step(10, () => { _beforeClose = null; wb.Saved = true; wb.Close(false); });
                Step(800, () => Snap("after final close", f, P("wb", w)));
            }
            Step(10, () => { _beforeClose = null; });
        }

        void S3Focus()
        {
            Excel.Workbook keeper = null, wb = null;
            SpikeForm f = null, g = null;
            IntPtr w = IntPtr.Zero;
            Step(10, () =>
            {
                keeper = NewBook("keeper-focus");
                wb = NewBook("wb-focus"); wb.Activate();
                w = H(wb.Windows[1]);
                Log.W("start", Win.Fg() + " SetForegroundWindow(wb)=" + N.SetForegroundWindow(w));
            });
            Step(400, () => { Snap("before show", null, P("wb", w)); f = ShowForm("focus-a", w); f.Activate(); });
            Step(500, () => Snap("form a shown+activated", f, P("wb", w)));
            Step(10, () => { Log.W("closing form a (no explicit owner activation)"); f.Close(); });
            Step(600, () => Snap("after form a closed", null, P("wb", w)));
            Step(10, () => { g = ShowForm("focus-b", w); g.ActivateOwnerOnClose = true; g.Activate(); });
            Step(500, () => Snap("form b shown+activated", g, P("wb", w)));
            Step(10, () => { Log.W("closing form b (SetForegroundWindow(owner) in OnFormClosed)"); g.Close(); });
            Step(600, () => Snap("after form b closed", null, P("wb", w)));
            // Variant c: form hidden by its owner's workbook closing while the form is active.
            Step(10, () => { var h = ShowForm("focus-c", w); h.Activate(); });
            Step(500, () => Snap("form c active", _forms[_forms.Count - 1], P("wb", w)));
            Step(10, () => { Log.W("closing wb (close box) while form c active"); UserClose(w); });
            Step(1000, () => Snap("after wb closed under form c", null, P("keeper", H(keeper.Windows[1]))));
        }

        void S2Pmv2()
        {
            Excel.Workbook wb = null;
            SpikeForm f = null, sys = null;
            IntPtr w = IntPtr.Zero;
            Step(10, () =>
            {
                wb = NewBook("wb-dpi"); wb.Activate();
                w = H(wb.Windows[1]);
                Log.W("before block", "proc=" + Dpi.Process() + " " + Win.State("owner", w));
                var old = N.SetThreadDpiAwarenessContext(Dpi.PerMonitorV2);
                Log.W("inside block", "old=" + Dpi.Name(old) + " now=" + Dpi.Thread() + " proc=" + Dpi.Process());
                try { f = ShowForm("pmv2", w); }
                finally { var back = N.SetThreadDpiAwarenessContext(old); Log.W("block restored", "returned=" + Dpi.Name(back) + " now=" + Dpi.Thread()); }
                Log.W("after block", "proc=" + Dpi.Process() + " " + Win.State("form", f.Handle) + " DeviceDpi=" + f.DeviceDpi + " GetDpiForWindow=" + N.GetDpiForWindow(f.Handle));
                sys = ShowForm("system", w);
                sys.Left = 700;
            });
            Step(400, () => { Log.W("posted to pmv2 form"); f.BeginInvoke((Action)(() => Log.W("pmv2 form BeginInvoke callback (shell dispatcher route)"))); });
            Step(300, () => Snap("pmv2 shown", f, P("owner", w)));
            Step(10, () => { Log.W("activate pmv2 form"); f.Activate(); });
            Step(500, () => Snap("pmv2 activated", f, P("owner", w)));
            Step(10, () => Log.W("SetForegroundWindow(owner)", "ok=" + N.SetForegroundWindow(w)));
            Step(500, () => Snap("owner activated (form must stay above)", f, P("owner", w)));
            Step(10, () =>
            {
                // Move to each other monitor programmatically; WM_DPICHANGED is logged by the form's WndProc.
                var screens = Screen.AllScreens;
                Log.W("screens", "count=" + screens.Length);
                foreach (var s in screens)
                {
                    if (s.Bounds.Contains(f.Bounds.Location)) continue;
                    Log.W("moving pmv2 + system forms to " + s.DeviceName, s.Bounds.ToString());
                    N.SetWindowPos(f.Handle, IntPtr.Zero, s.Bounds.Left + 100, s.Bounds.Top + 100, 0, 0, 0x0001 | 0x0004 | 0x0010);
                    N.SetWindowPos(sys.Handle, IntPtr.Zero, s.Bounds.Left + 600, s.Bounds.Top + 100, 0, 0, 0x0001 | 0x0004 | 0x0010);
                    break;
                }
            });
            Step(800, () =>
            {
                N.GetWindowRect(f.Handle, out var r);
                N.GetWindowRect(sys.Handle, out var r2);
                Log.W("after move", Win.State("pmv2", f.Handle) + " rect=" + r + " | " + Win.State("system", sys.Handle) + " rect=" + r2 + " proc=" + Dpi.Process());
            });
            Step(10, () => { f.Close(); sys.Close(); wb.Saved = true; wb.Close(false); Log.W("after close", "proc=" + Dpi.Process()); });
        }

        void Quit(bool viaWmClose)
        {
            IntPtr w = IntPtr.Zero;
            Step(10, () =>
            {
                var keeper = NewBook("keeper-quit");
                var wb = NewBook("wb-quit"); wb.Activate();
                w = H(wb.Windows[1]);
                ShowForm(viaWmClose ? "quit-wmclose" : "quit", w);
                foreach (Excel.Workbook b in _app.Workbooks) b.Saved = true;
            });
            if (viaWmClose) Step(500, () => { Log.W("posting WM_CLOSE to the workbook's XLMAIN"); N.PostMessage(w, N.WM_CLOSE, IntPtr.Zero, IntPtr.Zero); });
            else Step(500, () => { Log.W("calling Application.Quit()"); _app.Quit(); Log.W("Application.Quit returned"); });
            Step(1500, () => Log.W("1.5 s after the quit request", "workbooks=" + Safe(() => _app.Workbooks.Count.ToString())));
        }
    }
}
