using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Automation;

namespace SpE2Driver
{
    /// <summary>
    /// SP-E2 (#130). Starts its OWN Excel instance (never attaches to one already running), connects the spike
    /// add-in there, runs the questions step by step, closes only the workbooks the spike created, and quits that instance.
    ///   SpE2Driver.exe hidden  <outDir> [all|q4,q1,q3,q6,q7,q9,q10,q11,q12,q15,q16,x3,x6]
    ///   SpE2Driver.exe visible <outDir> [all|q1,q7,q15]   (keyboard and mouse: only with the owner's go-ahead)
    /// </summary>
    internal static class Program
    {
        private const string ProgId = "mbiSpikeE2.Connect";
        private static StreamWriter _log;
        private static string _out;
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        internal static int ExcelPid;

        private static readonly string[] HiddenAll = { "q4", "q1", "q3", "q6", "q7", "q9", "q10", "q11", "q12", "q15", "q16", "x3", "x6" };

        [STAThread]
        private static int Main(string[] args)
        {
            string mode = args.Length > 0 ? args[0] : "hidden";
            _out = args.Length > 1 ? Path.GetFullPath(args[1]) : Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "out");
            string what = args.Length > 2 ? args[2] : "all";
            Directory.CreateDirectory(_out);
            _log = new StreamWriter(Path.Combine(_out, "driver-" + mode + "-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", Inv) + ".log"), false, new UTF8Encoding(false)) { AutoFlush = true };
            try { Native.SetProcessDpiAwarenessContext(new IntPtr(-4)); } catch { }
            MessageFilter.Register();
            dynamic xl = null, ca = null, h = null;
            int rc = 0;
            try
            {
                Log("mode " + mode + ", what " + what + ", out " + _out);
                foreach (var p in Process.GetProcessesByName("EXCEL")) Log("an Excel process was already running: pid " + p.Id + " (not ours, left alone)");
                xl = Activator.CreateInstance(Type.GetTypeFromProgID("Excel.Application"));
                Native.GetWindowThreadProcessId(new IntPtr((long)xl.Hwnd), out uint upid);
                ExcelPid = (int)upid;
                Log("started our own Excel, pid " + ExcelPid + ", visible " + xl.Visible);
                Thread.Sleep(15000);   // the add-ins that load at start-up finish booting
                ca = xl.COMAddIns.Item(ProgId);
                ca.Connect = true;
                h = ca.Object;
                string info = h.Info();
                File.WriteAllText(Path.Combine(_out, "excel-info-" + mode + ".txt"), info);
                Log(info);
                if (mode == "hidden") rc = Hidden(xl, h, what);
                else if (mode == "visible") rc = Visible(xl, h, what);
                else Log("unknown mode " + mode);
            }
            catch (Exception ex) { Log("FATAL " + ex); rc = 2; }
            finally
            {
                try { if (h != null) h.VClose(); } catch { }
                try { if (ca != null) ca.Connect = false; } catch (Exception ex) { Log("disconnect: " + ex.Message); }
                Release((object)h); Release((object)ca);
                h = null; ca = null;
                try { Quit((object)xl, ExcelPid); } catch (Exception ex) { Log("quit: " + ex.Message); }
                MessageFilter.Revoke();
                _log.Dispose();
            }
            return rc;
        }

        // ================================================================ hidden

        private static int Hidden(dynamic xl, dynamic h, string what)
        {
            var parts = what == "all" ? HiddenAll : what.Split(',');
            foreach (var s in parts) RunSteps(xl, h, s);
            return 0;
        }

        private static void RunSteps(dynamic xl, dynamic h, string suite)
        {
            var sw = Stopwatch.StartNew();
            string names = h.Begin(suite, _out);
            if (names.StartsWith("ERROR", StringComparison.Ordinal)) { Log("suite " + suite + " could not start: " + names); return; }
            var steps = names.Split('\n');
            Log("suite " + suite + ": " + steps.Length + " steps");
            for (int i = 0; i < steps.Length; i++)
            {
                string r = h.Step(i);
                Log("  [" + (i + 1) + "] " + r);
                Thread.Sleep(300);
                string a = h.After();
                if (a.Length > 0) Log("      after: " + a);
            }
            if (suite == "q7") Q7Outside(xl, h);
            Log("suite " + suite + " -> " + h.Finish() + " (" + sw.ElapsedMilliseconds + " ms)");
        }

        /// <summary>Question 7 from outside Excel's process: a write and a Ready read while Excel's main thread is busy.</summary>
        private static void Q7Outside(dynamic xl, dynamic h)
        {
            var md = new StringBuilder();
            md.AppendLine().AppendLine("### From outside Excel's process (the driver, its own IMessageFilter)").AppendLine();
            md.AppendLine("The driver schedules `CalculateFull` (or a 3 s sleep) on Excel's main thread through a WinForms timer, waits 600 ms, then calls Excel.").AppendLine();
            md.AppendLine("| Main thread busy with | Call | Filter | Outcome | Took ms | RetryRejectedCall calls |");
            md.AppendLine("|---|---|---|---|---|---|");
            dynamic cell = xl.ActiveWorkbook.Worksheets["T"].Range["B4"];
            foreach (var busy in new[] { "longcalc", "longcalc", "longcalc", "sleep3000" })
                foreach (var call in new[] { "Range.Value2 = 5", "Application.Ready" })
                    foreach (var retry in new[] { true, false })
                    {
                        MessageFilter.Reset(retry);
                        h.Later(busy, 50);
                        Thread.Sleep(600);
                        var sw = Stopwatch.StartNew();
                        string outcome;
                        try
                        {
                            if (call.StartsWith("Range", StringComparison.Ordinal)) { cell.Value2 = 5.0; outcome = "accepted"; }
                            else outcome = "accepted, Ready=" + Convert.ToString(xl.Ready, Inv);
                        }
                        catch (COMException ex) { outcome = "COMException 0x" + ex.ErrorCode.ToString("X8", Inv) + " " + ex.Message; }
                        catch (Exception ex) { outcome = ex.GetType().Name + " " + ex.Message; }
                        long ms = sw.ElapsedMilliseconds;
                        var calls = MessageFilter.Take();
                        string line = "| " + (busy == "longcalc" ? "CalculateFull" : "Thread.Sleep(3000) in a timer tick") + " | " + call + " | " + (retry ? "retry 100 ms up to 120 s" : "no retry (-1)") + " | " + outcome + " | " + ms + " | " +
                                      (calls.Count == 0 ? "none" : calls.Count + ": " + string.Join(", ", calls.Take(2)) + (calls.Count > 2 ? ", ..., " + calls.Last() : "")) + " |";
                        md.AppendLine(line);
                        Log("q7 outside: " + line);
                        Thread.Sleep(5000);   // let the busy period end
                    }
            MessageFilter.Reset(true);
            Release((object)cell);
            h.Note(md.ToString());
        }

        // ================================================================ visible (owner's go-ahead only)

        private sealed class AbortException : Exception { public AbortException(string m) : base(m) { } }

        private static readonly List<string> VRows = new List<string>();

        private static int Visible(dynamic xl, dynamic h, string what)
        {
            xl.Visible = true;
            xl.WindowState = -4143;   // xlNormal
            var xlHwnd = new IntPtr((long)xl.Hwnd);
            PlaceExcel(xlHwnd);
            var parts = what == "all" ? new[] { "q1", "q7", "q15" } : what.Split(',');
            int rc = 0;
            try
            {
                if (parts.Contains("q1")) VisibleQ1(xl, h, xlHwnd);
                if (parts.Contains("q1b")) VisibleQ1b(xl, h, xlHwnd);
                if (parts.Contains("q7")) VisibleQ7(xl, h, xlHwnd);
                if (parts.Contains("q15")) VisibleQ15(xl, h, xlHwnd);
            }
            catch (AbortException ex) { Log("ABORT: " + ex.Message); rc = 3; }
            finally
            {
                var sb = new StringBuilder("## Visible run\n\nReal keyboard and mouse input into the spike's own visible Excel window; input is sent only while a window of Excel's process is in front.\n\n");
                sb.AppendLine("| Question | Action | Events | State after |").AppendLine("|---|---|---|---|");
                foreach (var r in VRows) sb.AppendLine(r);
                File.WriteAllText(Path.Combine(_out, "visible.md"), sb.ToString(), new UTF8Encoding(false));
            }
            return rc;
        }

        private static void Row(string q, string action, string events, string state)
        {
            string esc(string s) => (s ?? "").Replace("|", "/").Replace("\n", " ");
            VRows.Add("| " + q + " | " + esc(action) + " | " + esc(events) + " | " + esc(state) + " |");
            Log(q + " | " + action + " | " + events + " | " + state);
        }

        private static (int x1, int y1, int x2, int y2) Rect(object hObj, string addr)
        {
            dynamic h = hObj;
            var p = ((string)h.CellRect(addr)).Split(',').Select(s => int.Parse(s, Inv)).ToArray();
            return (p[0], p[1], p[2], p[3]);
        }

        /// <summary>One UI action: select through the object model, send the input, wait, read events and state.</summary>
        private static void Act(object hObj, IntPtr xlHwnd, string q, string label, string select, Action input, int waitMs = 700)
        {
            dynamic h = hObj;
            if (select != null) Retry(() => (string)h.VSelect(select));
            Thread.Sleep(250);
            if (!Foreground(xlHwnd)) throw new AbortException("Excel not in front before: " + label);
            Retry(() => (string)h.VTake());
            input();
            Thread.Sleep(waitMs);
            string left = CloseDialogs(xlHwnd);
            Row(q, label + left, Retry(() => (string)h.VTake()), Retry(() => (string)h.VState()));
        }

        /// <summary>Calls into the harness are refused (0x800AC472) while Excel shows a modal dialog or is busy: retry for up to 5 s.</summary>
        private static string Retry(Func<string> f)
        {
            var sw = Stopwatch.StartNew();
            while (true)
            {
                try { return f(); }
                catch (COMException ex) when (ex.ErrorCode == unchecked((int)0x800AC472) && sw.ElapsedMilliseconds < 5000) { Log("harness call refused 0x800AC472, retrying"); Thread.Sleep(300); }
            }
        }

        /// <summary>If a window of the spike's Excel other than its main window is in front (a dialog left open), press Escape, at most 3 times.</summary>
        private static string CloseDialogs(IntPtr xlHwnd)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < 3; i++)
            {
                var fg = Native.GetForegroundWindow();
                Native.GetWindowThreadProcessId(fg, out uint pid);
                if (fg == xlHwnd || pid != ExcelPid) break;
                sb.Append(" [a window of class " + Native.ClassOf(fg) + " was left open: Escape]");
                Input.Key(Native.VK_ESCAPE, xlHwnd);
                Thread.Sleep(500);
            }
            return sb.ToString();
        }

        private static void VisibleQ1(dynamic xl, dynamic h, IntPtr x)
        {
            Log("Q1 visible: " + h.VSetup("q1"));
            Thread.Sleep(800);
            if (!Foreground(x)) throw new AbortException("Excel could not be brought to the front");
            Act((object)h, x, "Q1", "type 123 + Enter in B2", "B2", () => { Input.Text("123", x); Input.Key(Native.VK_RETURN, x); });
            Act((object)h, x, "Q1", "select B3:B5, type 7, Ctrl+Enter", "B3:B5", () => { Input.Text("7", x); Input.Chord(Native.VK_CONTROL, Native.VK_RETURN, x); });
            Act((object)h, x, "Q1", "Delete on a multi-area selection C2,C4,D6", "C2,C4,D6", () => Input.Key(Native.VK_DELETE, x));
            Act((object)h, x, "Q1/SP-X3", "type K77 + Tab + 77 + Enter in the row just below the table", (string)h.VBelow(), () => { Input.Text("K77", x); Input.Key(Native.VK_TAB, x); Input.Text("77", x); Input.Key(Native.VK_RETURN, x); });
            Act((object)h, x, "Q1/SP-X3", "Ctrl+C on H2:K2, select the cell below the table, Ctrl+V (paste that extends)", "H2:K2", () =>
            {
                Input.Chord(Native.VK_CONTROL, 0x43, x); Thread.Sleep(300);
                h.VSelect((string)h.VBelow()); Thread.Sleep(250);
                Input.Chord(Native.VK_CONTROL, 0x56, x); Thread.Sleep(300); Input.Key(Native.VK_ESCAPE, x);
            });
            Act((object)h, x, "Q1", "Ctrl+X on B3, select F14, Ctrl+V (cut and paste)", "B3", () =>
            {
                Input.Chord(Native.VK_CONTROL, 0x58, x); Thread.Sleep(300);
                h.VSelect("F14"); Thread.Sleep(250);
                Input.Chord(Native.VK_CONTROL, 0x56, x);
            });
            Act((object)h, x, "Q1", "drag B4 by its bottom border to G16 (mouse)", "B4", () =>
            {
                var r = Rect((object)h, "B4"); var d = Rect((object)h, "G16");
                Input.Drag((r.x1 + r.x2) / 2, r.y2 - 1, (d.x1 + d.x2) / 2, (d.y1 + d.y2) / 2, x);
            });
            Act((object)h, x, "Q1", "Find and Replace: Ctrl+H, K0 -> Q0, Replace All (Alt+A), Enter, Escape", "A1", () =>
            {
                Input.Chord(Native.VK_CONTROL, 0x48, x); Thread.Sleep(1500); Log("after Ctrl+H the window in front is " + Native.ClassOf(Native.GetForegroundWindow()));
                Input.Text("K0", x); Input.Key(Native.VK_TAB, x); Input.Text("Q0", x);
                Input.Chord(Native.VK_MENU, 0x41, x); Thread.Sleep(1500); Log("after Alt+A the window in front is " + Native.ClassOf(Native.GetForegroundWindow()));
                Input.Key(Native.VK_RETURN, x); Thread.Sleep(400); Input.Key(Native.VK_ESCAPE, x);
            }, 1000);
            Act((object)h, x, "Q1", "validation drop-down on C3: Alt+Down, Down, Down, Enter", "C3", () =>
            {
                Input.Chord(Native.VK_MENU, Native.VK_DOWN, x); Thread.Sleep(500);
                Input.Key(Native.VK_DOWN, x); Input.Key(Native.VK_DOWN, x); Input.Key(Native.VK_RETURN, x);
            });
            Act((object)h, x, "Q1", "table row insert: Shift+Space (table row), Ctrl+Shift+= ", "B4", () =>
            {
                Input.Chord(Native.VK_SHIFT, Native.VK_SPACE, x); Thread.Sleep(200);
                Input.Chord2(Native.VK_CONTROL, Native.VK_SHIFT, Native.VK_OEM_PLUS, x);
            });
            Act((object)h, x, "Q1", "table row delete: Shift+Space (table row), Ctrl+-", "B4", () =>
            {
                Input.Chord(Native.VK_SHIFT, Native.VK_SPACE, x); Thread.Sleep(200);
                Input.Chord(Native.VK_CONTROL, Native.VK_OEM_MINUS, x);
            });
            Act((object)h, x, "Q1", "sheet row delete from the row header: right-click row 6's header, D", null, () =>
            {
                var r = Rect((object)h, "A6");
                Input.RightClick(r.x1 - 12, (r.y1 + r.y2) / 2, x); Thread.Sleep(600); Input.Text("d", x);
            });
            Act((object)h, x, "Q1", "sheet row insert from the row header: right-click row 6's header, I", null, () =>
            {
                var r = Rect((object)h, "A6");
                Input.RightClick(r.x1 - 12, (r.y1 + r.y2) / 2, x); Thread.Sleep(600); Input.Text("i", x);
            });
            Act((object)h, x, "Q1", "header sort: B1, Alt+Down (filter menu), S (smallest to largest)", "B1", () =>
            {
                Input.Chord(Native.VK_MENU, Native.VK_DOWN, x); Thread.Sleep(600); Input.Text("s", x);
            });
            Act((object)h, x, "Q1", "Data > Sort: key tips Alt, A, S, S, then Enter (the dialog's defaults)", "B2", () =>
            {
                Input.Key(Native.VK_MENU, x); Thread.Sleep(300); Input.Text("a", x); Thread.Sleep(300); Input.Text("ss", x); Thread.Sleep(1500); Log("after Alt A S S the window in front is " + Native.ClassOf(Native.GetForegroundWindow())); Input.Key(Native.VK_RETURN, x); Thread.Sleep(800);
            }, 1000);
            Act((object)h, x, "Q1", "filter off: Ctrl+Shift+L", "B2", () => Input.Chord2(Native.VK_CONTROL, Native.VK_SHIFT, 0x4C, x));
            Act((object)h, x, "Q1", "filter on: Ctrl+Shift+L", "B2", () => Input.Chord2(Native.VK_CONTROL, Native.VK_SHIFT, 0x4C, x));
            Act((object)h, x, "Q1", "filter Qty through the header menu: B1, Alt+Down, then E (Equals...)? no: Escape (menu opened and closed)", "B1", () =>
            {
                Input.Chord(Native.VK_MENU, Native.VK_DOWN, x); Thread.Sleep(600); Input.Key(Native.VK_ESCAPE, x);
            });
            Act((object)h, x, "Q1", "resize handle: drag the table's bottom-right corner down two rows (mouse)", null, () =>
            {
                string last = ((string)h.VBelow()).Replace("A", "");
                int lastRow = int.Parse(last, Inv) - 1;
                var r = Rect((object)h, "D" + lastRow); var d = Rect((object)h, "D" + (lastRow + 2));
                Input.Drag(r.x2 - 2, r.y2 - 2, d.x2 - 2, d.y2 - 2, x);
            });
            Act((object)h, x, "Q1", "header rename by typing: D1, Note2 + Enter", "D1", () => { Input.Text("Note2", x); Input.Key(Native.VK_RETURN, x); });
            Act((object)h, x, "Q1", "Ctrl+Z (undo the rename)", null, () => Input.Chord(Native.VK_CONTROL, 0x5A, x));
            h.VClose();
        }

        /// <summary>Presses a dialog button of the spike's Excel through UI Automation (Invoke), found by its name in the window in front.</summary>
        private static string InvokeButton(IntPtr xlHwnd, string name)
        {
            var fg = Native.GetForegroundWindow();
            Native.GetWindowThreadProcessId(fg, out uint pid);
            if (pid != ExcelPid) throw new AbortException("the window in front is not the spike's Excel");
            var el = AutomationElement.FromHandle(fg).FindFirst(TreeScope.Descendants, new AndCondition(
                new PropertyCondition(AutomationElement.NameProperty, name), new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button)));
            if (el == null) return "button '" + name + "' not found in " + Native.ClassOf(fg);
            ((InvokePattern)el.GetCurrentPattern(InvokePattern.Pattern)).Invoke();
            return "invoked '" + name + "' in " + Native.ClassOf(fg);
        }

        private static void VisibleQ1b(dynamic xl, dynamic h, IntPtr x)
        {
            Log("Q1b visible: " + h.VSetup("q1"));
            Thread.Sleep(800);
            if (!Foreground(x)) throw new AbortException("Excel could not be brought to the front");
            string note = "";
            Act((object)h, x, "Q1", "Find and Replace: Ctrl+H, type K0, Tab, type Q0, Replace All pressed through UI Automation, then Escape for the dialogs", "A1", () =>
            {
                Input.Chord(Native.VK_CONTROL, 0x48, x); Thread.Sleep(1500);
                Input.Text("K0", x); Input.Key(Native.VK_TAB, x); Input.Text("Q0", x); Thread.Sleep(300);
                note = InvokeButton(x, "Replace All"); Log("find/replace: " + note); Thread.Sleep(1500);
            }, 500);
            Act((object)h, x, "Q1", "filter off: Ctrl+Shift+L (no dialog open before)", "B2", () => Input.Chord2(Native.VK_CONTROL, Native.VK_SHIFT, 0x4C, x));
            Act((object)h, x, "Q1", "filter on: Ctrl+Shift+L", "B2", () => Input.Chord2(Native.VK_CONTROL, Native.VK_SHIFT, 0x4C, x));
            Act((object)h, x, "Q1", "filter through the header menu: B1, Alt+Down, then Escape (control: menu only)", "B1", () => { Input.Chord(Native.VK_MENU, Native.VK_DOWN, x); Thread.Sleep(600); Input.Key(Native.VK_ESCAPE, x); });
            Act((object)h, x, "Q1", "resize handle: drag the table's bottom-right corner down two rows (mouse)", null, () =>
            {
                int lastRow = int.Parse(((string)h.VBelow()).Replace("A", ""), Inv) - 1;
                var r = Rect((object)h, "D" + lastRow); var d = Rect((object)h, "D" + (lastRow + 2));
                Input.Drag(r.x2 - 2, r.y2 - 2, d.x2 - 2, d.y2 - 2, x);
            });
            Act((object)h, x, "Q1", "Data > Sort: key tips Alt, A, S, S, then OK pressed through UI Automation", "B2", () =>
            {
                Input.Key(Native.VK_MENU, x); Thread.Sleep(300); Input.Text("a", x); Thread.Sleep(300); Input.Text("ss", x); Thread.Sleep(1500);
                note = InvokeButton(x, "OK"); Log("sort: " + note); Thread.Sleep(800);
            }, 500);
            h.VClose();
        }

        private static void VisibleQ7(dynamic xl, dynamic h, IntPtr x)
        {
            Log("Q7 visible: " + h.VSetup("q7"));
            string btn = h.ShowWindowNearExcel();
            var buttonHwnd = new IntPtr(long.Parse(btn, Inv));
            Thread.Sleep(500);
            dynamic cell = xl.ActiveSheet.Range["B4"];   // fetched before edit mode
            foreach (var kind in new[] { "timer", "window", "bg", "bg-noretry", "outside-retry", "outside-noretry" })
            {
                h.VSelect("B3");
                Thread.Sleep(300);
                if (!Foreground(x)) throw new AbortException("Excel not in front before F2 (" + kind + ")");
                Input.Key(Native.VK_F2, x); Input.Text("9", x);   // B3 now in edit mode
                Thread.Sleep(300);
                string res;
                if (kind == "timer" || kind == "bg" || kind == "bg-noretry") { h.VArm(kind); Thread.Sleep(kind == "timer" ? 3500 : 6000); res = h.VResult(); }
                else if (kind == "window")
                {
                    h.VArm("window");
                    Native.GetWindowRect(buttonHwnd, out var br);
                    int bx = (br.Left + br.Right) / 2, by = (br.Top + br.Bottom) / 2;
                    if (Native.WindowFromPoint(new Native.POINT { X = bx, Y = by }) != buttonHwnd) throw new AbortException("the window's button is covered");
                    Input.Click(bx, by); Thread.Sleep(3500); res = h.VResult();
                    Foreground(x);
                }
                else
                {
                    MessageFilter.Reset(kind == "outside-retry");
                    var sw = Stopwatch.StartNew();
                    try { cell.Value2 = 558.0; res = "outside write accepted"; }
                    catch (COMException ex) { res = "outside write COMException 0x" + ex.ErrorCode.ToString("X8", Inv); }
                    res += " after " + sw.ElapsedMilliseconds + " ms; filter: " + string.Join(", ", MessageFilter.Take());
                    MessageFilter.Reset(true);
                }
                if (Foreground(x)) Input.Key(Native.VK_ESCAPE, x);   // leave edit mode without committing
                Thread.Sleep(400);
                Row("Q7/SP-S9", "B3 in edit mode (F2, typed 9), write B2 from: " + kind, (string)h.VTake(), res + "; B2 now " + (string)h.VValue("B2"));
            }
            Release((object)cell);
            h.HideWindow();
            h.VClose();
        }

        private static void VisibleQ15(dynamic xl, dynamic h, IntPtr x)
        {
            Log("Q15 visible: " + h.VSetup("q15"));
            h.VSelect("A20");
            Input.Text("dirty", x); Input.Key(Native.VK_RETURN, x);
            Thread.Sleep(400);
            h.VTake();
            if (!Foreground(x)) throw new AbortException("Excel not in front before Ctrl+W");
            var t0 = DateTime.Now;
            Input.Chord(Native.VK_CONTROL, 0x57, x);   // close the workbook window: the save prompt
            IntPtr dlg = IntPtr.Zero;
            for (int i = 0; i < 50 && dlg == IntPtr.Zero; i++)
            {
                Thread.Sleep(100);
                var fg = Native.GetForegroundWindow();
                Native.GetWindowThreadProcessId(fg, out uint pid);
                if (fg != x && pid == ExcelPid) dlg = fg;
            }
            string seen = dlg == IntPtr.Zero ? "no prompt window seen in 5 s" : "prompt window in front after " + (DateTime.Now - t0).TotalMilliseconds.ToString("0", Inv) + " ms, class " + Native.ClassOf(dlg);
            string ev = h.VTake();   // the handler ran before the prompt? (timestamps)
            if (dlg != IntPtr.Zero) { Input.Key(Native.VK_ESCAPE, x); Thread.Sleep(800); }   // Cancel at the save prompt
            Row("Q15", "Ctrl+W on a dirty workbook, then Escape (Cancel) at the save prompt", ev + " || " + seen, (string)h.V15Check());
            h.VClose();
        }

        // ================================================================ shared

        internal static bool Foreground(IntPtr xlHwnd)
        {
            if (Native.GetForegroundWindow() == xlHwnd) return true;
            var fg = Native.GetForegroundWindow();
            uint fgThread = fg == IntPtr.Zero ? 0 : Native.GetWindowThreadProcessId(fg, out _);
            uint me = Native.GetCurrentThreadId();
            bool attached = fgThread != 0 && fgThread != me && Native.AttachThreadInput(me, fgThread, true);
            try { Native.BringWindowToTop(xlHwnd); Native.SetForegroundWindow(xlHwnd); }
            finally { if (attached) Native.AttachThreadInput(me, fgThread, false); }
            Thread.Sleep(300);
            bool ok = Native.GetForegroundWindow() == xlHwnd;
            if (!ok) Log("could not bring Excel to the front");
            return ok;
        }

        private static void PlaceExcel(IntPtr xlHwnd)
        {
            var wa = new Native.RECT();
            Native.SystemParametersInfo(0x0030, 0, ref wa, 0);
            int ww = wa.Right - wa.Left, wh = wa.Bottom - wa.Top;
            int w = Math.Min(1280, ww - 80), hh = Math.Min(820, wh - 80);
            Native.SetWindowPos(xlHwnd, IntPtr.Zero, wa.Left + 40, wa.Top + 40, w, hh, 0x0004 | 0x0010);
        }

        private static void Quit(object xlObj, int pid)
        {
            if (xlObj == null) return;
            dynamic xl = xlObj;
            try
            {
                var names = new List<string>();
                foreach (dynamic wb in xl.Workbooks) names.Add((string)wb.FullName);
                if (names.Count == 0) { xl.Quit(); Log("Quit sent"); }
                else { Log("NOT quitting: workbooks still open in our instance: " + string.Join(", ", names)); xl.Visible = true; }
            }
            catch (Exception ex) { Log("quit: " + ex.Message); }
            xl = null;
            Release(xlObj);
            GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect(); GC.WaitForPendingFinalizers();
            if (pid <= 0) return;
            var sw = Stopwatch.StartNew();
            try
            {
                var p = Process.GetProcessById(pid);
                Log(p.WaitForExit(30000) ? "Q15: our Excel exited " + sw.ElapsedMilliseconds + " ms after Quit, every reference released" : "Q15: our Excel (pid " + pid + ") is still running 30 s after Quit");
            }
            catch (ArgumentException) { Log("Q15: our Excel exited (already gone when checked)"); }
        }

        private static void Release(object o) { try { if (o != null && Marshal.IsComObject(o)) Marshal.FinalReleaseComObject(o); } catch { } }

        internal static void Log(string s)
        {
            string line = DateTime.Now.ToString("HH:mm:ss.fff", Inv) + " " + s;
            Console.WriteLine(line);
            _log?.WriteLine(line);
        }
    }

    internal static class Input
    {
        private static void Send(params Native.INPUT[] inputs)
        {
            uint sent = Native.SendInput((uint)inputs.Length, inputs, Marshal.SizeOf(typeof(Native.INPUT)));
            if (sent != inputs.Length) throw new InvalidOperationException("SendInput sent " + sent + " of " + inputs.Length);
        }

        private static Native.INPUT K(ushort vk, ushort scan, uint flags) =>
            new Native.INPUT { type = 1, U = new Native.InputUnion { ki = new Native.KEYBDINPUT { wVk = vk, wScan = scan, dwFlags = flags } } };

        /// <summary>Input goes only to a window of the spike's own Excel process (its main window or one of its dialogs).</summary>
        private static void Guard(IntPtr xlHwnd)
        {
            var fg = Native.GetForegroundWindow();
            Native.GetWindowThreadProcessId(fg, out uint pid);
            if (fg != xlHwnd && pid != Program.ExcelPid) throw new InvalidOperationException("a window of another process is in front: no input sent");
        }

        public static void Text(string s, IntPtr x)
        {
            foreach (char ch in s) { Guard(x); Send(K(0, ch, Native.KEYEVENTF_UNICODE), K(0, ch, Native.KEYEVENTF_UNICODE | Native.KEYEVENTF_KEYUP)); Thread.Sleep(40); }
        }

        public static void Key(ushort vk, IntPtr x) { Guard(x); Send(K(vk, 0, 0), K(vk, 0, Native.KEYEVENTF_KEYUP)); Thread.Sleep(40); }

        public static void Chord(ushort mod, ushort vk, IntPtr x)
        {
            Guard(x); Send(K(mod, 0, 0), K(vk, 0, 0), K(vk, 0, Native.KEYEVENTF_KEYUP), K(mod, 0, Native.KEYEVENTF_KEYUP)); Thread.Sleep(40);
        }

        public static void Chord2(ushort m1, ushort m2, ushort vk, IntPtr x)
        {
            Guard(x); Send(K(m1, 0, 0), K(m2, 0, 0), K(vk, 0, 0), K(vk, 0, Native.KEYEVENTF_KEYUP), K(m2, 0, Native.KEYEVENTF_KEYUP), K(m1, 0, Native.KEYEVENTF_KEYUP)); Thread.Sleep(40);
        }

        private static Native.INPUT M(int x, int y, uint f)
        {
            int vx = Native.GetSystemMetrics(76), vy = Native.GetSystemMetrics(77), vw = Native.GetSystemMetrics(78), vh = Native.GetSystemMetrics(79);
            int nx = (int)Math.Round((x - vx) * 65535.0 / (vw - 1)), ny = (int)Math.Round((y - vy) * 65535.0 / (vh - 1));
            return new Native.INPUT { type = 0, U = new Native.InputUnion { mi = new Native.MOUSEINPUT { dx = nx, dy = ny, dwFlags = f | Native.MOUSEEVENTF_ABSOLUTE | Native.MOUSEEVENTF_VIRTUALDESK } } };
        }

        /// <summary>The point must lie in a window of the spike's own Excel process.</summary>
        private static void PointGuard(int x, int y)
        {
            var w = Native.WindowFromPoint(new Native.POINT { X = x, Y = y });
            Native.GetWindowThreadProcessId(w, out uint pid);
            if (pid != Program.ExcelPid) throw new InvalidOperationException("the point " + x + "," + y + " is not on the spike's Excel");
        }

        public static void Click(int x, int y)
        {
            PointGuard(x, y);
            Native.GetCursorPos(out var old);
            Send(M(x, y, Native.MOUSEEVENTF_MOVE)); Thread.Sleep(120);
            Send(M(x, y, Native.MOUSEEVENTF_LEFTDOWN), M(x, y, Native.MOUSEEVENTF_LEFTUP)); Thread.Sleep(120);
            Native.SetCursorPos(old.X, old.Y);
        }

        public static void RightClick(int x, int y, IntPtr xl)
        {
            Guard(xl); PointGuard(x, y);
            Send(M(x, y, Native.MOUSEEVENTF_MOVE)); Thread.Sleep(120);
            Send(M(x, y, Native.MOUSEEVENTF_RIGHTDOWN), M(x, y, Native.MOUSEEVENTF_RIGHTUP)); Thread.Sleep(120);
        }

        public static void Drag(int x1, int y1, int x2, int y2, IntPtr xl)
        {
            Guard(xl); PointGuard(x1, y1); PointGuard(x2, y2);
            Native.GetCursorPos(out var old);
            Send(M(x1, y1, Native.MOUSEEVENTF_MOVE)); Thread.Sleep(250);
            Send(M(x1, y1, Native.MOUSEEVENTF_LEFTDOWN)); Thread.Sleep(250);
            for (int i = 1; i <= 10; i++) { Send(M(x1 + (x2 - x1) * i / 10, y1 + (y2 - y1) * i / 10, Native.MOUSEEVENTF_MOVE)); Thread.Sleep(40); }
            Thread.Sleep(200);
            Send(M(x2, y2, Native.MOUSEEVENTF_LEFTUP)); Thread.Sleep(200);
            Native.SetCursorPos(old.X, old.Y);
        }
    }

    internal static class Native
    {
        public const ushort VK_DOWN = 0x28, VK_CONTROL = 0x11, VK_MENU = 0x12, VK_SHIFT = 0x10, VK_RETURN = 0x0D, VK_TAB = 0x09, VK_ESCAPE = 0x1B,
                            VK_DELETE = 0x2E, VK_SPACE = 0x20, VK_F2 = 0x71, VK_OEM_PLUS = 0xBB, VK_OEM_MINUS = 0xBD;
        public const uint KEYEVENTF_KEYUP = 0x0002, KEYEVENTF_UNICODE = 0x0004;
        public const uint MOUSEEVENTF_MOVE = 0x0001, MOUSEEVENTF_LEFTDOWN = 0x0002, MOUSEEVENTF_LEFTUP = 0x0004, MOUSEEVENTF_RIGHTDOWN = 0x0008, MOUSEEVENTF_RIGHTUP = 0x0010,
                          MOUSEEVENTF_ABSOLUTE = 0x8000, MOUSEEVENTF_VIRTUALDESK = 0x4000;

        [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
        [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
        [StructLayout(LayoutKind.Sequential)] public struct KEYBDINPUT { public ushort wVk; public ushort wScan; public uint dwFlags; public uint time; public IntPtr dwExtraInfo; }
        [StructLayout(LayoutKind.Sequential)] public struct MOUSEINPUT { public int dx; public int dy; public uint mouseData; public uint dwFlags; public uint time; public IntPtr dwExtraInfo; }
        [StructLayout(LayoutKind.Explicit)] public struct InputUnion { [FieldOffset(0)] public MOUSEINPUT mi; [FieldOffset(0)] public KEYBDINPUT ki; }
        [StructLayout(LayoutKind.Sequential)] public struct INPUT { public uint type; public InputUnion U; }

        [DllImport("user32.dll", SetLastError = true)] public static extern uint SendInput(uint n, INPUT[] inputs, int size);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] public static extern IntPtr WindowFromPoint(POINT p);
        [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT p);
        [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
        [DllImport("user32.dll")] public static extern int GetSystemMetrics(int i);
        [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr ctx);
        [DllImport("user32.dll")] public static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool attach);
        [DllImport("user32.dll")] public static extern bool BringWindowToTop(IntPtr h);
        [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll")] public static extern bool SystemParametersInfo(uint action, uint param, ref RECT r, uint winIni);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr h, StringBuilder sb, int n);
        [DllImport("kernel32.dll")] public static extern uint GetCurrentThreadId();
        public static string ClassOf(IntPtr h) { var sb = new StringBuilder(256); GetClassName(h, sb, 256); return sb.ToString(); }
    }

    [ComImport, Guid("00000016-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IOleMessageFilter
    {
        [PreserveSig] int HandleInComingCall(int dwCallType, IntPtr hTaskCaller, int dwTickCount, IntPtr lpInterfaceInfo);
        [PreserveSig] int RetryRejectedCall(IntPtr hTaskCallee, int dwTickCount, int dwRejectType);
        [PreserveSig] int MessagePending(IntPtr hTaskCallee, int dwTickCount, int dwPendingType);
    }

    /// <summary>The driver's filter: retries calls Excel refuses as busy (or not, for the no-retry trials), and logs every refusal.</summary>
    internal sealed class MessageFilter : IOleMessageFilter
    {
        [DllImport("ole32.dll")] private static extern int CoRegisterMessageFilter(IOleMessageFilter newFilter, out IOleMessageFilter oldFilter);
        private static bool _retry = true;
        private static readonly List<string> _calls = new List<string>();
        public static void Register() { CoRegisterMessageFilter(new MessageFilter(), out _); }
        public static void Revoke() { CoRegisterMessageFilter(null, out _); }
        public static void Reset(bool retry) { lock (_calls) { _calls.Clear(); _retry = retry; } }
        public static List<string> Take() { lock (_calls) { var r = new List<string>(_calls); _calls.Clear(); return r; } }
        public int HandleInComingCall(int dwCallType, IntPtr hTaskCaller, int dwTickCount, IntPtr lpInterfaceInfo) => 0;
        public int RetryRejectedCall(IntPtr hTaskCallee, int dwTickCount, int dwRejectType)
        {
            int ret = _retry && dwRejectType == 2 && dwTickCount < 120000 ? 100 : -1;
            lock (_calls) _calls.Add("tick " + dwTickCount + " type " + dwRejectType + " -> " + ret);
            return ret;
        }
        public int MessagePending(IntPtr hTaskCallee, int dwTickCount, int dwPendingType) => 2;
    }
}
