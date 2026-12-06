using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using Office = Microsoft.Office.Core;
using Excel = Microsoft.Office.Interop.Excel;

namespace SpE1
{
    /// <summary>
    /// The automation object the driver calls through COMAddIn.Object. Every method runs on Excel's main
    /// thread (an incoming call is dispatched by Excel's message loop). Question 2's operations run
    /// in-process from one of four places: the ribbon button, the modeless window's button, a WinForms
    /// timer tick, or the SheetChange handler and its debounced timer (design 3.6.6).
    /// </summary>
    [ComVisible(true)]
    [ClassInterface(ClassInterfaceType.AutoDispatch)]
    public class Harness
    {
        private readonly Connect _c;
        private Excel.Application App => _c.App;

        private readonly Control _ui;
        private SpikeWindow _window;
        private readonly Timer _later = new Timer();
        private readonly Timer _debounce = new Timer();

        private Excel.Workbook _book;
        private Excel.Worksheet _sheet;
        private Excel.ListObject _table;
        private bool _hooked;

        private string _op = "noop";
        private string _ctx = "none";
        private int _trial;
        private readonly List<string> _events = new List<string>();

        public const string TableName = "tblQ2";

        private readonly uint _mainThread;
        [DllImport("kernel32.dll")] private static extern uint GetCurrentThreadId();

        public Harness(Connect c)
        {
            _c = c;
            _mainThread = GetCurrentThreadId();   // OnConnection runs on Excel's main thread
            _ui = new Control();
            _ui.CreateControl();
            IntPtr forceHandle = _ui.Handle;   // the marshaling window exists on the main thread from here on
            _later.Tick += (s, e) => { _later.Stop(); RunArmed("timer"); };
            _debounce.Interval = 150;
            _debounce.Tick += (s, e) => { _debounce.Stop(); RunArmed("sheetchange-debounce"); };
        }

        /// <summary>
        /// Calls from the driver arrive on an RPC thread in the MTA, not on Excel's main thread. Everything the
        /// harness does for the driver is sent to the main thread here, where StationX's own code runs.
        /// </summary>
        private T OnMain<T>(Func<T> f) => _ui.InvokeRequired ? (T)_ui.Invoke(f) : f();

        /// <summary>Which thread runs the current code: Excel's main thread, or another one (and its apartment).</summary>
        private string ThreadTag()
        {
            uint t = GetCurrentThreadId();
            return t == _mainThread ? "main thread" : "thread " + t + " (" + System.Threading.Thread.CurrentThread.GetApartmentState() + "), not main " + _mainThread;
        }

        /// <summary>Where a call from the driver arrives.</summary>
        public string Where() => ThreadTag();

        // ---------------------------------------------------------------- facts about this Excel

        public string Info() => OnMain(InfoImpl);

        private string InfoImpl()
        {
            var sb = new StringBuilder();
            sb.AppendLine("excel.version=" + App.Version);
            sb.AppendLine("excel.build=" + App.Build);
            sb.AppendLine("excel.calculationVersion=" + App.CalculationVersion);
            sb.AppendLine("excel.operatingSystem=" + App.OperatingSystem);
            sb.AppendLine("process.is64bit=" + Environment.Is64BitProcess + " intptr=" + IntPtr.Size);
            sb.AppendLine("process.id=" + System.Diagnostics.Process.GetCurrentProcess().Id);
            sb.AppendLine("clr=" + Environment.Version + " framework=" + System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription);
            sb.AppendLine("thread.culture=" + CultureInfo.CurrentCulture.Name + " ui=" + CultureInfo.CurrentUICulture.Name);
            sb.AppendLine("excel.decimalSeparator=" + App.DecimalSeparator + " useSystemSeparators=" + App.UseSystemSeparators);
            sb.AppendLine("excel.visible=" + App.Visible + " userControl=" + App.UserControl + " interactive=" + App.Interactive);
            sb.AppendLine("excel.moveAfterReturn=" + App.MoveAfterReturn + " direction=" + App.MoveAfterReturnDirection);
            var addins = new List<string>();
            foreach (Office.COMAddIn a in App.COMAddIns) { if (a.Connect) addins.Add(a.ProgId); }
            sb.AppendLine("comAddins.connected=" + string.Join(",", addins));
            return sb.ToString();
        }

        // ---------------------------------------------------------------- question 2: the trial sheet

        /// <summary>A new workbook with sheet Q2 and table tblQ2 (A1:C6). The edits go to B2:B4, inside the table.</summary>
        public string PrepareQ2() => OnMain(PrepareQ2Impl);

        private string PrepareQ2Impl()
        {
            _book = App.Workbooks.Add();
            _sheet = (Excel.Worksheet)_book.Worksheets[1];
            _sheet.Name = "Q2";
            var hdr = new object[,] { { "Key", "Val", "Txt" } };
            _sheet.Range["A1:C1"].Value2 = hdr;
            _sheet.Range["A2:C6"].Value2 = U.Grid(5, 3, (r, c) => c == 0 ? (object)("K" + (r + 1)) : c == 1 ? (object)((r + 1) * 10.0) : "t" + (r + 1));
            _table = U.Table(_sheet, _sheet.Range["A1:C6"], TableName);
            _sheet.Range["E1"].Value2 = "SP-E1 question 2: edits go to B2:B4";
            ((Excel.Range)_sheet.Columns["E"]).ColumnWidth = 40;
            return _book.Name;
        }

        /// <summary>Resets the sheet (object-model writes, all BEFORE the trial's manual edits) and arms one operation.</summary>
        public string Setup(string op, string ctx, int trial) => OnMain(() => SetupImpl(op, ctx, trial));

        private string SetupImpl(string op, string ctx, int trial)
        {
            _settingUp = true;
            try
            {
                _op = op; _ctx = ctx; _trial = trial;
                _events.Clear();
                _later.Stop(); _debounce.Stop();
                try { App.StatusBar = false; } catch { }
                while (_table.ListRows.Count > 5) _table.ListRows[_table.ListRows.Count].Delete();
                foreach (Excel.Name nm in _book.Names) { if (nm.Name == "SPE1_Hidden") { nm.Delete(); break; } }
                _sheet.Range["B2:B4"].Value2 = new object[,] { { 10.0 }, { 20.0 }, { 30.0 } };
                _sheet.Range["B2:B4"].Font.Bold = false;
                _sheet.Range["B2:B4"].Font.Italic = false;
                _sheet.Range["B2:B4"].Font.Underline = Excel.XlUnderlineStyle.xlUnderlineStyleNone;
                _sheet.Range["C6"].Value2 = "t5";
                ((Excel._Worksheet)_sheet).Activate();
                bool wantHook = ctx == "E" || ctx == "E-hidden";
                if (wantHook && !_hooked) { _book.SheetChange += OnSheetChange; _hooked = true; }
                if (!wantHook && _hooked) { _book.SheetChange -= OnSheetChange; _hooked = false; }
                _sheet.Range[ctx == "E-hidden" ? "B2:B4" : "B2"].Select();
                _window?.SetStatus("armed " + op + " / " + ctx);
                return "armed " + op + " ctx " + ctx + " trial " + trial;
            }
            finally
            {
                _debounce.Stop();
                _settingUp = false;
            }
        }

        private bool _settingUp;

        /// <summary>Runs the operation on Excel's main thread, inside the driver's call (sent to the main thread when the call arrives elsewhere).</summary>
        public string RunNow() => _ui.InvokeRequired ? (string)_ui.Invoke(new Func<string>(() => RunArmed("direct, sent to main"))) : RunArmed("direct");

        /// <summary>Runs the operation on whatever thread the driver's call arrived on.</summary>
        public string RunIncoming() => RunArmed("incoming call");

        /// <summary>Starts a WinForms timer ON EXCEL'S MAIN THREAD; its tick runs the operation from Excel's message loop.</summary>
        public string RunLater(int delayMs)
        {
            Action start = () => { _later.Stop(); _later.Interval = Math.Max(1, delayMs); _later.Start(); };
            if (_ui.InvokeRequired) _ui.BeginInvoke(start); else start();
            return "scheduled";
        }

        /// <summary>Runs the armed operation once, from the named place, and records what it did.</summary>
        public string RunArmed(string from)
        {
            string result;
            var t0 = DateTime.Now;
            try { result = Ops.Run(App, _book, _sheet, _table, _op, _trial); }
            catch (Exception ex) { result = "ERROR " + U.Err(ex); }
            var line = string.Format(CultureInfo.InvariantCulture, "{0:HH:mm:ss.fff} op {1} from {2} on {3}: {4}", t0, _op, from, ThreadTag(), result);
            _events.Add(line);
            _window?.SetStatus(_op + " ran from " + from);
            return line;
        }

        private void OnSheetChange(object sh, Excel.Range target)
        {
            if (_settingUp || (_ctx != "E" && _ctx != "E-hidden")) return;
            string addr = U.Addr(target);
            if (_op == "e-noop") { _events.Add(string.Format(CultureInfo.InvariantCulture, "{0:HH:mm:ss.fff} SheetChange {1} (handler does nothing)", DateTime.Now, addr)); return; }
            // Design 3.6.6 step 1: a minimal handler tests the changed range against the table, marks it dirty
            // and arms a debounce; step 2 re-reads the table about 150 ms later.
            Excel.Range hit = null;
            try { hit = App.Intersect(target, _table.Range); } catch (Exception ex) { _events.Add("intersect error " + U.Err(ex)); }
            _events.Add(string.Format(CultureInfo.InvariantCulture, "{0:HH:mm:ss.fff} SheetChange {1} intersect {2}", DateTime.Now, addr, hit == null ? "none" : U.Addr(hit)));
            if (hit != null) { _debounce.Stop(); _debounce.Start(); }
        }

        /// <summary>After the undo presses: what B2:B4 hold now, and their fonts.</summary>
        public string Observe() => OnMain(ObserveImpl);

        private string ObserveImpl()
        {
            var v = (object[,])_sheet.Range["B2:B4"].Value2;
            var f = _sheet.Range["B2"].Font;
            bool name = false;
            foreach (Excel.Name nm in _book.Names) { if (nm.Name == "SPE1_Hidden") name = true; }
            return string.Format(CultureInfo.InvariantCulture, "B2={0};B3={1};B4={2};bold={3};italic={4};underline={5};rows={6};C6={7};name={8}",
                U.Scalar(v[1, 1]), U.Scalar(v[2, 1]), U.Scalar(v[3, 1]), f.Bold, f.Italic, f.Underline,
                _table.ListRows.Count, U.Scalar(_sheet.Range["C6"].Value2), name);
        }

        public string Events() => OnMain(() => string.Join("\n", _events));

        public string Teardown() => OnMain(TeardownImpl);

        private string TeardownImpl()
        {
            _later.Stop(); _debounce.Stop();
            try { App.StatusBar = false; } catch { }
            return "ok";
        }

        public string ProbeUndo() => OnMain(() => U.Try(() => App.CommandBars.GetEnabledMso("Undo")));

        public string ProbeMso(string idMso) => OnMain(() => U.Try(() => App.CommandBars.GetEnabledMso(idMso)));

        // ---------------------------------------------------------------- the window and the ribbon

        public string ShowWindow(int x, int y) => OnMain(() => ShowWindowImpl(x, y));

        private string ShowWindowImpl(int x, int y)
        {
            if (_window == null || _window.IsDisposed) _window = new SpikeWindow(() => RunArmed("window"));
            _window.Location = new Point(x, y);
            if (!_window.Visible) _window.Show(new Win32Owner(new IntPtr(App.Hwnd)));
            return WindowRect();
        }

        public string WindowRect() => OnMain(WindowRectImpl);

        private string WindowRectImpl()
        {
            if (_window == null || !_window.Visible) return "none";
            var b = _window.RunButton;
            var p = b.PointToScreen(new Point(b.Width / 2, b.Height / 2));
            return string.Format(CultureInfo.InvariantCulture, "button={0},{1};hwnd={2};buttonHwnd={3}", p.X, p.Y, _window.Handle.ToInt64(), b.Handle.ToInt64());
        }

        public string HideWindow() => OnMain(() => { try { _window?.Hide(); } catch { } return "ok"; });

        [StructLayout(LayoutKind.Sequential)] private struct RECT { public int Left, Top, Right, Bottom; }
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr h, out RECT r);

        /// <summary>Shows the window inside Excel's frame, right of the edit cells, in Excel's own coordinates. Returns the button's HWND.</summary>
        public string ShowWindowNearExcel() => OnMain(ShowWindowNearExcelImpl);

        private string ShowWindowNearExcelImpl()
        {
            GetWindowRect(new IntPtr(App.Hwnd), out var r);
            ShowWindow(r.Right - 330, r.Top + (r.Bottom - r.Top) / 2);
            return _window.RunButton.Handle.ToInt64().ToString(CultureInfo.InvariantCulture);
        }

        public string ActivateTab() => OnMain(ActivateTabImpl);

        private string ActivateTabImpl()
        {
            if (_c.Ribbon == null) return "no ribbon";
            _c.Ribbon.ActivateTab("spe1Tab");
            return "ok";
        }

        [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr h);

        /// <summary>Gives Excel's main window the focus back after the modeless window took it (as a user's click would).</summary>
        public string ActivateExcel() => OnMain(() => SetForegroundWindow(new IntPtr(App.Hwnd)).ToString());

        // ---------------------------------------------------------------- the other questions

        public string RunSuite(string name, string outDir) => OnMain(() => RunSuiteImpl(name, outDir));

        private string RunSuiteImpl(string name, string outDir)
        {
            try { return Suites.Run(App, name, outDir, ThreadTag()); }
            catch (Exception ex) { return "ERROR " + U.Err(ex) + "\n" + ex.StackTrace; }
        }

        public string CloseQ2() => OnMain(CloseQ2Impl);

        private string CloseQ2Impl()
        {
            try
            {
                if (_hooked && _book != null) { _book.SheetChange -= OnSheetChange; _hooked = false; }
                if (_book != null) { _book.Saved = true; _book.Close(false); }
            }
            catch (Exception ex) { return U.Err(ex); }
            _table = null; _sheet = null; _book = null;
            return "ok";
        }

        public void Shutdown()
        {
            _later.Stop(); _debounce.Stop();
            try { if (_hooked && _book != null) _book.SheetChange -= OnSheetChange; } catch { }
            _hooked = false;
            try { _window?.Close(); } catch { }
            _window = null;
        }
    }

    /// <summary>Question 2's operations, each the one object-model call the issue names.</summary>
    internal static class Ops
    {
        public static readonly string[] All =
        {
            "noop", "read-table", "write-cell", "listrows-add", "intersect", "address", "select", "statusbar",
            "screenupdating", "enableevents", "hidden-name", "custom-xml", "doc-property", "sheet-customproperty",
            "table-comment", "calculate"
        };

        public static string Run(Excel.Application app, Excel.Workbook wb, Excel.Worksheet ws, Excel.ListObject lo, string op, int n)
        {
            switch (op)
            {
                case "noop":
                case "e-noop":
                    return "nothing";
                case "read-table":
                {
                    // Locate the table by name the way the design's ITableStore.Locate would, then one Value2 read
                    // of the header row and one of the body (facts-excel.md 1.5).
                    Excel.ListObject found = null;
                    foreach (Excel.Worksheet s in wb.Worksheets)
                        foreach (Excel.ListObject l in s.ListObjects)
                            if (l.Name == Harness.TableName) found = l;
                    object h = found.HeaderRowRange.Value2;
                    object b = found.DataBodyRange.Value2;
                    return "read " + U.Describe(b, 3);
                }
                case "write-cell":
                    ws.Range["C6"].Value2 = "w" + n;
                    return "wrote C6";
                case "listrows-add":
                    lo.ListRows.Add();
                    return "rows " + lo.ListRows.Count;
                case "intersect":
                {
                    var r = app.Intersect(ws.Range["B2:B4"], lo.Range);
                    return "intersect " + (r == null ? "none" : U.Addr(r));
                }
                case "address":
                    return "address " + lo.Range.get_Address(true, true, Excel.XlReferenceStyle.xlA1, false, Type.Missing);
                case "select":
                    ws.Range["E10"].Select();
                    return "selected E10";
                case "statusbar":
                    app.StatusBar = "SP-E1 status " + n;
                    return "status set";
                case "screenupdating":
                    app.ScreenUpdating = false;
                    app.ScreenUpdating = true;
                    return "toggled";
                case "enableevents":
                    app.EnableEvents = false;
                    app.EnableEvents = true;
                    return "toggled";
                case "hidden-name":
                    wb.Names.Add("SPE1_Hidden", "=\"v" + n + "\"", false);
                    return "name written";
                case "custom-xml":
                    wb.CustomXMLParts.Add("<spe1 xmlns=\"urn:mbi:spe1\"><n>" + n + "</n></spe1>", Type.Missing);
                    return "part added";
                case "doc-property":
                {
                    dynamic props = wb.CustomDocumentProperties;
                    bool set = false;
                    foreach (dynamic p in props) { if ((string)p.Name == "SPE1") { p.Value = "v" + n; set = true; } }
                    if (!set) props.Add("SPE1", false, 4 /* msoPropertyTypeString */, "v" + n);
                    return set ? "property updated" : "property added";
                }
                case "sheet-customproperty":
                {
                    bool set = false;
                    foreach (Excel.CustomProperty cp in ws.CustomProperties) { if (cp.Name == "SPE1") { cp.Value = "v" + n; set = true; } }
                    if (!set) ws.CustomProperties.Add("SPE1", "v" + n);
                    return set ? "custom property updated" : "custom property added";
                }
                case "table-comment":
                    lo.Comment = "SP-E1 comment " + n;
                    return "comment set";
                case "calculate":
                    lo.Range.Calculate();
                    return "calculated";
                default:
                    return "unknown op " + op;
            }
        }
    }
}
