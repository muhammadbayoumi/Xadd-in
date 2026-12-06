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

namespace SpE1Driver
{
    /// <summary>
    /// SP-E1 (#128). Starts its OWN Excel instance (never attaches to one already running), connects the spike
    /// add-in there, runs the questions, closes only the workbooks the spike created, and quits that instance.
    ///   SpE1Driver.exe hidden  <outDir> [all|q8,x5,q14,x2,q11,q2]
    ///   SpE1Driver.exe visible <outDir> [all|q2|q11]   (keyboard and mouse: only with the owner's go-ahead)
    /// </summary>
    internal static class Program
    {
        private const string ProgId = "mbiSpikeE1.Connect";
        private static StreamWriter _log;
        private static string _out;
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        internal static readonly string[] Ops =
        {
            "noop", "read-table", "write-cell", "listrows-add", "intersect", "address", "select", "statusbar",
            "screenupdating", "enableevents", "hidden-name", "custom-xml", "doc-property", "sheet-customproperty",
            "table-comment", "calculate"
        };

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
            int pid = 0, rc = 0;
            try
            {
                Log("mode " + mode + ", what " + what + ", out " + _out);
                foreach (var p in Process.GetProcessesByName("EXCEL")) Log("an Excel process was already running: pid " + p.Id + " (not ours, left alone)");
                xl = Activator.CreateInstance(Type.GetTypeFromProgID("Excel.Application"));
                Native.GetWindowThreadProcessId(new IntPtr((long)xl.Hwnd), out uint upid);
                pid = (int)upid;
                Log("started our own Excel, pid " + pid + ", visible " + xl.Visible);
                Thread.Sleep(15000);   // the add-ins that load at start-up (Xadd-in among them) finish booting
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
                try { if (h != null) h.CloseQ2(); } catch { }
                try { if (ca != null) ca.Connect = false; } catch (Exception ex) { Log("disconnect: " + ex.Message); }
                Release((object)h); Release((object)ca);
                h = null; ca = null;
                try { Quit((object)xl, pid); } catch (Exception ex) { Log("quit: " + ex.Message); }
                MessageFilter.Revoke();
                _log.Dispose();
            }
            return rc;
        }

        // ================================================================ hidden

        private static int Hidden(dynamic xl, dynamic h, string what)
        {
            var parts = what == "all" ? new[] { "q8", "x5", "q14", "x2", "q11", "q2" } : what.Split(',');
            foreach (var s in parts.Where(s => s != "q2"))
            {
                var sw = Stopwatch.StartNew();
                string r = h.RunSuite(s, _out);
                Log("suite " + s + " -> " + r + " (" + sw.ElapsedMilliseconds + " ms)");
            }
            if (parts.Contains("q2")) Q2Hidden(xl, h);
            return 0;
        }

        private static void Q2Hidden(dynamic xl, dynamic h)
        {
            Log("Q2 hidden: " + h.PrepareQ2());
            foreach (var id in new[] { "Bold", "Italic", "Underline", "FillDown", "ClearContents", "Undo" }) Log("idMso " + id + " enabled: " + h.ProbeMso(id));
            Log("calls from the driver arrive on: " + h.Where());
            var rows = new List<string[]>();
            int n = 0;
            for (int rep = 0; rep < 2; rep++) rows.Add(TrialHidden(xl, h, "none", "noop", ++n));
            foreach (var ctx in new[] { "T", "D" })
                foreach (var op in Ops)
                    for (int rep = 0; rep < 2; rep++) rows.Add(TrialHidden(xl, h, ctx, op, ++n));
            foreach (var op in Ops) rows.Add(TrialHidden(xl, h, "X", op, ++n));
            foreach (var op in new[] { "e-noop", "noop", "read-table", "address", "write-cell" })
                for (int rep = 0; rep < 2; rep++) rows.Add(TrialHiddenE(xl, h, op, ++n));
            for (int rep = 0; rep < 2; rep++) rows.Add(TrialHidden(xl, h, "none", "noop", ++n));
            WriteTrials("q2-hidden", rows,
                "Hidden Excel, no keyboard. Three edits on B2 through `CommandBars.ExecuteMso` (Bold, Italic, Underline: the ribbon's own " +
                "commands, so each is an undoable user command), then the operation, then `ExecuteMso(\"Undo\")` repeated while Undo is " +
                "enabled (at most 6), reading the sheet after each. Contexts: none = no operation (control, first and last); T = in-process " +
                "from a WinForms timer tick on Excel's main thread, the place a modeless window's handler or a debounced job runs; " +
                "D = in-process on Excel's main thread inside the driver's call; X = on the thread the driver's cross-process call arrives on " +
                "(not the main thread: a cross-apartment call, like an outside automation client); E = edits that change values " +
                "(FillDown, Bold, ClearContents on B2:B4, 400 ms apart), each value change raising SheetChange, whose handler runs " +
                "Application.Intersect against the table and arms a 150 ms debounce that runs the operation on the main thread (design 3.6.6). " +
                "\"Undo enabled\" is `GetEnabledMso(\"Undo\")` read after the operation; \"Undos\" is how many undos Excel then allowed.");
            h.CloseQ2();
        }

        private static string Verdict(string probe, int undos, int editsUndone, bool ownUndone)
        {
            if (probe == "False" && undos == 0) return "clears the undo list";
            if (undos == 3 && editsUndone == 3 && !ownUndone) return "leaves it alone";
            if (undos == 4 && editsUndone == 3 && ownUndone) return "adds its own undo entry";
            if (undos == 4 && editsUndone == 3) return "adds an undo entry (its effect not seen)";
            return "other: see the states";
        }

        /// <summary>Undo while Excel allows it (at most max times), reading the sheet after each; returns the states.</summary>
        private static List<string> UndoAll(object cbObj, object hObj, int max, Action undo)
        {
            dynamic cb = cbObj, h = hObj;
            var states = new List<string>();
            for (int i = 0; i < max; i++)
            {
                if (Try(() => cb.GetEnabledMso("Undo")) != "True") break;
                undo();
                Thread.Sleep(120);
                states.Add((string)h.Observe());
            }
            return states;
        }

        private static string[] TrialHidden(dynamic xl, dynamic h, string ctx, string op, int n)
        {
            h.Setup(op, ctx, n);
            dynamic cb = xl.CommandBars;
            var notes = new StringBuilder();
            foreach (var id in new[] { "Bold", "Italic", "Underline" })
                try { cb.ExecuteMso(id); } catch (Exception ex) { notes.Append(id + " refused: " + ex.Message + "; "); }
            if (ctx == "T") { h.RunLater(50); Thread.Sleep(500); }
            else if (ctx == "D") { h.RunNow(); }
            else if (ctx == "X") { h.RunIncoming(); }
            string probe = Try(() => cb.GetEnabledMso("Undo"));
            string afterOp = h.Observe();
            List<string> states = UndoAll((object)cb, (object)h, 6, () => { try { cb.ExecuteMso("Undo"); } catch (Exception ex) { notes.Append("undo refused: " + ex.Message + "; "); } });
            string fin = states.Count > 0 ? states[states.Count - 1] : afterOp;
            string ev = h.Events();
            h.Teardown();
            Release(cb);
            int edits = (fin.Contains("bold=False") ? 1 : 0) + (fin.Contains("italic=False") ? 1 : 0) + (fin.Contains("underline=-4142") ? 1 : 0);
            bool own = Field(afterOp, "rows") != Field(fin, "rows") || Field(afterOp, "C6") != Field(fin, "C6") || Field(afterOp, "name") != Field(fin, "name");
            string verdict = ctx == "T" && !ev.Contains("op ") ? "INVALID: the operation did not run" : Verdict(probe, states.Count, edits, own);
            var row = new[] { n.ToString(Inv), "hidden", ctx, op, probe, states.Count.ToString(Inv), edits + "/3", own ? "yes" : "no", verdict,
                              afterOp + " => " + fin, (ev.Replace("\n", " | ") + " " + notes).Trim() };
            Log(string.Join(" ; ", row));
            Json(row, states);
            return row;
        }

        private static string[] TrialHiddenE(dynamic xl, dynamic h, string op, int n)
        {
            h.Setup(op, "E-hidden", n);
            dynamic cb = xl.CommandBars;
            var notes = new StringBuilder();
            foreach (var id in new[] { "FillDown", "Bold", "ClearContents" })
            {
                try { cb.ExecuteMso(id); } catch (Exception ex) { notes.Append(id + " refused: " + ex.Message + "; "); }
                Thread.Sleep(400);
            }
            string probe = Try(() => cb.GetEnabledMso("Undo"));
            string afterOp = h.Observe();
            List<string> states = UndoAll((object)cb, (object)h, 6, () => { try { cb.ExecuteMso("Undo"); } catch (Exception ex) { notes.Append("undo refused: " + ex.Message + "; "); } });
            string fin = states.Count > 0 ? states[states.Count - 1] : afterOp;
            string ev = h.Events();
            h.Teardown();
            Release(cb);
            // Fully undone: B2:B4 = 10, 20, 30 and not bold. Two undone: 10, 10, 10, not bold. One: 10, 10, 10, bold. None: empty, bold.
            bool orig = fin.StartsWith("B2=Double 10;B3=Double 20;B4=Double 30;", StringComparison.Ordinal);
            bool filled = fin.StartsWith("B2=Double 10;B3=Double 10;B4=Double 10;", StringComparison.Ordinal);
            bool bold = fin.Contains("bold=True");
            int edits = orig && !bold ? 3 : filled && !bold ? 2 : filled && bold ? 1 : 0;
            bool own = Field(afterOp, "C6") != Field(fin, "C6");
            var row = new[] { n.ToString(Inv), "hidden", "E", op, probe, states.Count.ToString(Inv), edits + "/3", own ? "yes" : "no",
                              Verdict(probe, states.Count, edits, own), afterOp + " => " + fin, (ev.Replace("\n", " | ") + " " + notes).Trim() };
            Log(string.Join(" ; ", row));
            Json(row, states);
            return row;
        }

        private static string Field(string state, string name)
        {
            foreach (var part in state.Split(';'))
                if (part.StartsWith(name + "=", StringComparison.Ordinal)) return part.Substring(name.Length + 1);
            return "";
        }

        private static void Json(string[] row, List<string> states)
        {
            string Esc(string s) => "\"" + (s ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n") + "\"";
            var keys = new[] { "trial", "excel", "context", "operation", "undoEnabledAfterOp", "undos", "editsUndone", "ownChangeUndone", "verdict", "states", "events" };
            var sb = new StringBuilder("{");
            for (int i = 0; i < row.Length && i < keys.Length; i++) sb.Append(i == 0 ? "" : ",").Append(Esc(keys[i])).Append(':').Append(Esc(row[i]));
            sb.Append(",\"afterEachUndo\":[").Append(string.Join(",", states.Select(Esc))).Append("]}");
            File.AppendAllText(Path.Combine(_out, "q2-trials.jsonl"), sb + "\n", new UTF8Encoding(false));
        }

        // ================================================================ visible (owner's go-ahead only)

        private static int Visible(dynamic xl, dynamic h, string what)
        {
            xl.Visible = true;
            xl.WindowState = -4143;   // xlNormal
            var xlHwnd = new IntPtr((long)xl.Hwnd);
            PlaceExcel(xlHwnd);
            Log("Q2 visible: " + h.PrepareQ2());
            Thread.Sleep(1500);
            if (!Foreground(xlHwnd)) { Log("ABORT: Excel could not be brought to the foreground"); return 3; }
            Log("ribbon tab: " + h.ActivateTab());
            Thread.Sleep(1200);
            var ribbon = FindByName(xlHwnd, "Run armed operation");
            Log("ribbon button: " + (ribbon == null ? "NOT FOUND (ribbon trials are skipped)" : ribbon.Current.BoundingRectangle.ToString()));
            var buttonHwnd = new IntPtr(long.Parse((string)h.ShowWindowNearExcel(), Inv));
            Thread.Sleep(300);
            PlaceSpikeWindow(xlHwnd, buttonHwnd);
            Thread.Sleep(300);
            Native.GetWindowRect(buttonHwnd, out var br);
            Log("window button: " + br.Left + "," + br.Top + "," + br.Right + "," + br.Bottom);
            if (!Foreground(xlHwnd)) { Log("ABORT: lost the foreground after showing the window"); return 3; }

            var parts = what == "all" ? new[] { "q2", "q11" } : what.Split(',');
            int rc = 0;
            if (parts.Contains("q2"))
            {
                var rows = new List<string[]>();
                int n = 0;
                try
                {
                    for (int rep = 0; rep < 2; rep++) rows.Add(TrialVisible(xl, h, xlHwnd, "none", "noop", ++n, ribbon, buttonHwnd));
                    foreach (var ctx in new[] { "R", "W" })
                        foreach (var op in Ops) rows.Add(TrialVisible(xl, h, xlHwnd, ctx, op, ++n, ribbon, buttonHwnd));
                    foreach (var op in new[] { "e-noop", "noop", "read-table", "address" }) rows.Add(TrialVisible(xl, h, xlHwnd, "E", op, ++n, ribbon, buttonHwnd));
                    foreach (var ctx in new[] { "R", "W" })
                        foreach (var op in new[] { "noop", "read-table", "address", "intersect", "select", "statusbar", "write-cell" })
                            rows.Add(TrialVisible(xl, h, xlHwnd, ctx, op, ++n, ribbon, buttonHwnd));
                    foreach (var op in new[] { "e-noop", "read-table" }) rows.Add(TrialVisible(xl, h, xlHwnd, "E", op, ++n, ribbon, buttonHwnd));
                    for (int rep = 0; rep < 2; rep++) rows.Add(TrialVisible(xl, h, xlHwnd, "none", "noop", ++n, ribbon, buttonHwnd));
                }
                catch (AbortException ex) { Log("ABORT: " + ex.Message); rc = 3; }
                WriteTrials("q2-visible", rows,
                    "Visible Excel, real input. Three manual edits typed into B2, B3, B4 (inside table tblQ2) with the keyboard (\"11\", \"22\", \"33\", " +
                    "each committed with the Down arrow), then the operation, then Ctrl+Z pressed while Undo is enabled (at most 5), reading the " +
                    "sheet after each press. Contexts: none = no operation (control, first and last); R = the spike's ribbon button, clicked " +
                    "with the mouse; W = the spike's modeless window's button, clicked with the mouse, then Excel's window activated again (as the " +
                    "user's next click would); E = the operation run by the SheetChange handler's 150 ms debounce after each typed edit (the " +
                    "handler itself runs Application.Intersect; e-noop = handler subscribed, does nothing). \"Undo enabled\" is " +
                    "`GetEnabledMso(\"Undo\")` read after the operation; \"Undos\" is how many Ctrl+Z presses Excel then allowed.");
            }
            h.HideWindow();
            if (rc == 0 && parts.Contains("q11"))
            {
                string r = h.RunSuite("q11visible", _out);
                Log("suite q11visible -> " + r);
            }
            return rc;
        }

        private sealed class AbortException : Exception { public AbortException(string m) : base(m) { } }

        private static string[] TrialVisible(dynamic xl, dynamic h, IntPtr xlHwnd, string ctx, string op, int n, AutomationElement ribbon, IntPtr buttonHwnd)
        {
            if (ctx == "R" && ribbon == null)
                return new[] { n.ToString(Inv), "visible", ctx, op, "", "", "", "", "not run", "", "skipped: the ribbon button was not found" };
            h.Setup(op, ctx, n);
            Thread.Sleep(300);
            if (!Foreground(xlHwnd)) throw new AbortException("foreground lost before the edits (trial " + n + ")");
            foreach (var v in new[] { "11", "22", "33" })
            {
                Input.Text(v, xlHwnd);
                Input.Key(Native.VK_DOWN, xlHwnd);
                Thread.Sleep(350);
            }
            string how = "";
            if (ctx == "R") { how = ClickRibbon(ribbon, xlHwnd); Thread.Sleep(700); }
            else if (ctx == "W")
            {
                how = ClickWindowButton(buttonHwnd);
                Thread.Sleep(700);
                h.ActivateExcel();
                Thread.Sleep(300);
            }
            else Thread.Sleep(500);
            dynamic cb = xl.CommandBars;
            string probe = Try(() => cb.GetEnabledMso("Undo"));
            string afterOp = h.Observe();
            bool typed = afterOp.StartsWith("B2=Double 11;B3=Double 22;B4=Double 33;", StringComparison.Ordinal);
            List<string> states = UndoAll((object)cb, (object)h, 5, () =>
            {
                if (!Foreground(xlHwnd)) throw new AbortException("foreground lost before Ctrl+Z (trial " + n + ")");
                Input.Chord(Native.VK_CONTROL, 0x5A, xlHwnd);
                Thread.Sleep(200);
            });
            Release(cb);
            string fin = states.Count > 0 ? states[states.Count - 1] : afterOp;
            string ev = h.Events();
            h.Teardown();
            int edits = (fin.Contains("B4=Double 30;") ? 1 : 0) + (fin.Contains("B3=Double 20;") ? 1 : 0) + (fin.Contains("B2=Double 10;") ? 1 : 0);
            bool own = Field(afterOp, "rows") != Field(fin, "rows") || Field(afterOp, "C6") != Field(fin, "C6") || Field(afterOp, "name") != Field(fin, "name");
            string verdict = !typed ? "INVALID: the typed values were not in B2:B4" : (ctx == "R" || ctx == "W") && !ev.Contains("op ") ? "INVALID: the operation did not run" : Verdict(probe, states.Count, edits, own);
            var row = new[] { n.ToString(Inv), "visible", ctx, op, probe, states.Count.ToString(Inv), edits + "/3", own ? "yes" : "no", verdict,
                              afterOp + " => " + fin, (how + " " + ev.Replace("\n", " | ")).Trim() };
            Log(string.Join(" ; ", row));
            Json(row, states);
            return row;
        }

        private static string ClickRibbon(AutomationElement el, IntPtr xlHwnd)
        {
            if (el == null) throw new AbortException("ribbon button not found");
            var r = el.Current.BoundingRectangle;
            int x = (int)(r.Left + r.Width / 2), y = (int)(r.Top + r.Height / 2);
            var at = Native.GetAncestor(Native.WindowFromPoint(new Native.POINT { X = x, Y = y }), 2);
            if (at == xlHwnd && Foreground(xlHwnd)) { Input.Click(x, y); return "ribbon clicked at " + x + "," + y; }
            ((InvokePattern)el.GetCurrentPattern(InvokePattern.Pattern)).Invoke();
            return "ribbon invoked through UI Automation (point check failed)";
        }

        private static string ClickWindowButton(IntPtr buttonHwnd)
        {
            Native.GetWindowRect(buttonHwnd, out var r);
            int x = (r.Left + r.Right) / 2, y = (r.Top + r.Bottom) / 2;
            if (Native.WindowFromPoint(new Native.POINT { X = x, Y = y }) != buttonHwnd) throw new AbortException("the window's button is covered at " + x + "," + y);
            Input.Click(x, y);
            return "window button clicked at " + x + "," + y;
        }

        private static AutomationElement FindByName(IntPtr hwnd, string name)
        {
            try
            {
                var root = AutomationElement.FromHandle(hwnd);
                return root.FindFirst(TreeScope.Descendants, new PropertyCondition(AutomationElement.NameProperty, name));
            }
            catch (Exception ex) { Log("UIA: " + ex.Message); return null; }
        }

        /// <summary>
        /// True when Excel's main window is in front, trying once to bring it there. Input is sent only when this holds.
        /// No key is pressed to get there (a lone Alt would open the ribbon's key tips in Excel); the input queues are
        /// attached to the window in front for the moment of the switch instead.
        /// </summary>
        internal static bool Foreground(IntPtr xlHwnd)
        {
            if (Native.GetForegroundWindow() == xlHwnd) return true;
            var fg = Native.GetForegroundWindow();
            uint fgThread = fg == IntPtr.Zero ? 0 : Native.GetWindowThreadProcessId(fg, out _);
            uint me = Native.GetCurrentThreadId();
            bool attached = fgThread != 0 && fgThread != me && Native.AttachThreadInput(me, fgThread, true);
            try
            {
                Native.BringWindowToTop(xlHwnd);
                Native.SetForegroundWindow(xlHwnd);
            }
            finally { if (attached) Native.AttachThreadInput(me, fgThread, false); }
            Thread.Sleep(300);
            bool ok = Native.GetForegroundWindow() == xlHwnd;
            if (!ok) Log("could not bring Excel to the front (the window in front belongs to thread " + fgThread + ")");
            return ok;
        }

        /// <summary>Places Excel's window inside the primary work area (physical pixels), not maximized, so the rest of the screen stays usable.</summary>
        private static void PlaceExcel(IntPtr xlHwnd)
        {
            var wa = new Native.RECT();
            Native.SystemParametersInfo(0x0030, 0, ref wa, 0);   // SPI_GETWORKAREA
            int ww = wa.Right - wa.Left, wh = wa.Bottom - wa.Top;
            int w = Math.Min(1280, ww - 80), hh = Math.Min(820, wh - 80);
            Native.SetWindowPos(xlHwnd, IntPtr.Zero, wa.Left + 40, wa.Top + 40, w, hh, 0x0004 | 0x0010);   // SWP_NOZORDER | SWP_NOACTIVATE
            Log("work area " + wa.Left + "," + wa.Top + "," + wa.Right + "," + wa.Bottom + "; Excel placed at " + (wa.Left + 40) + "," + (wa.Top + 40) + " size " + w + "x" + hh);
        }

        /// <summary>Moves the spike's modeless window over the right half of Excel's grid, away from B2:B4 and the ribbon.</summary>
        private static void PlaceSpikeWindow(IntPtr xlHwnd, IntPtr buttonHwnd)
        {
            var root = Native.GetAncestor(buttonHwnd, 2);
            Native.GetWindowRect(xlHwnd, out var xr);
            Native.GetWindowRect(root, out var sr);
            int w = sr.Right - sr.Left, hh = sr.Bottom - sr.Top;
            int x = xr.Right - w - 60, y = xr.Top + (xr.Bottom - xr.Top) / 2;
            Native.SetWindowPos(root, IntPtr.Zero, x, y, 0, 0, 0x0001 | 0x0004 | 0x0010);   // SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE
        }

        // ================================================================ shared

        private static void WriteTrials(string name, List<string[]> rows, string method)
        {
            var sb = new StringBuilder();
            sb.AppendLine("## " + name).AppendLine().AppendLine(method).AppendLine();
            sb.AppendLine("| # | Excel | Context | Operation | Undo enabled after the operation | Undos | Edits undone | Operation's own change undone | Verdict | State after the operation => after the last undo | Events |");
            sb.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|");
            foreach (var r in rows) sb.AppendLine("| " + string.Join(" | ", r.Select(c => (c ?? "").Replace("|", "/"))) + " |");
            File.WriteAllText(Path.Combine(_out, name + ".md"), sb.ToString(), new UTF8Encoding(false));
            Log("wrote " + name + ".md (" + rows.Count + " trials)");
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
                else
                {
                    Log("NOT quitting: workbooks still open in our instance: " + string.Join(", ", names));
                    xl.Visible = true;
                }
            }
            catch (Exception ex) { Log("quit: " + ex.Message); }
            xl = null;
            Release(xlObj);
            GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect(); GC.WaitForPendingFinalizers();
            if (pid <= 0) return;
            try
            {
                var p = Process.GetProcessById(pid);
                Log(p.WaitForExit(30000) ? "our Excel exited" : "our Excel (pid " + pid + ") is still running 30 s after Quit");
            }
            catch (ArgumentException) { Log("our Excel exited"); }
        }

        private static void Release(object o) { try { if (o != null && Marshal.IsComObject(o)) Marshal.FinalReleaseComObject(o); } catch { } }

        private static string Try(Func<object> f)
        {
            try { return Convert.ToString(f(), Inv); }
            catch (Exception ex) { return "error " + ex.Message; }
        }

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

        private static void Guard(IntPtr xlHwnd)
        {
            if (Native.GetForegroundWindow() != xlHwnd) throw new InvalidOperationException("Excel is not in front: no input sent");
        }

        public static void Text(string s, IntPtr xlHwnd)
        {
            foreach (char ch in s)
            {
                Guard(xlHwnd);
                Send(K(0, ch, Native.KEYEVENTF_UNICODE), K(0, ch, Native.KEYEVENTF_UNICODE | Native.KEYEVENTF_KEYUP));
                Thread.Sleep(40);
            }
        }

        public static void Key(ushort vk, IntPtr xlHwnd)
        {
            Guard(xlHwnd);
            Send(K(vk, 0, 0), K(vk, 0, Native.KEYEVENTF_KEYUP));
            Thread.Sleep(40);
        }

        public static void Chord(ushort mod, ushort vk, IntPtr xlHwnd)
        {
            Guard(xlHwnd);
            Send(K(mod, 0, 0), K(vk, 0, 0), K(vk, 0, Native.KEYEVENTF_KEYUP), K(mod, 0, Native.KEYEVENTF_KEYUP));
            Thread.Sleep(40);
        }

        public static void Click(int x, int y)
        {
            Native.GetCursorPos(out var old);
            int vx = Native.GetSystemMetrics(76), vy = Native.GetSystemMetrics(77), vw = Native.GetSystemMetrics(78), vh = Native.GetSystemMetrics(79);
            int nx = (int)Math.Round((x - vx) * 65535.0 / (vw - 1)), ny = (int)Math.Round((y - vy) * 65535.0 / (vh - 1));
            uint abs = Native.MOUSEEVENTF_ABSOLUTE | Native.MOUSEEVENTF_VIRTUALDESK;
            Native.INPUT M(uint f) => new Native.INPUT { type = 0, U = new Native.InputUnion { mi = new Native.MOUSEINPUT { dx = nx, dy = ny, dwFlags = f | abs } } };
            Send(M(Native.MOUSEEVENTF_MOVE));
            Thread.Sleep(120);
            Send(M(Native.MOUSEEVENTF_LEFTDOWN), M(Native.MOUSEEVENTF_LEFTUP));
            Thread.Sleep(120);
            Native.SetCursorPos(old.X, old.Y);
        }
    }

    internal static class Native
    {
        public const ushort VK_DOWN = 0x28, VK_CONTROL = 0x11, VK_MENU = 0x12;
        public const uint KEYEVENTF_KEYUP = 0x0002, KEYEVENTF_UNICODE = 0x0004;
        public const uint MOUSEEVENTF_MOVE = 0x0001, MOUSEEVENTF_LEFTDOWN = 0x0002, MOUSEEVENTF_LEFTUP = 0x0004, MOUSEEVENTF_ABSOLUTE = 0x8000, MOUSEEVENTF_VIRTUALDESK = 0x4000;

        [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
        [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
        [StructLayout(LayoutKind.Sequential)] public struct KEYBDINPUT { public ushort wVk; public ushort wScan; public uint dwFlags; public uint time; public IntPtr dwExtraInfo; }
        [StructLayout(LayoutKind.Sequential)] public struct MOUSEINPUT { public int dx; public int dy; public uint mouseData; public uint dwFlags; public uint time; public IntPtr dwExtraInfo; }
        [StructLayout(LayoutKind.Explicit)] public struct InputUnion { [FieldOffset(0)] public MOUSEINPUT mi; [FieldOffset(0)] public KEYBDINPUT ki; }
        [StructLayout(LayoutKind.Sequential)] public struct INPUT { public uint type; public InputUnion U; }

        [DllImport("user32.dll", SetLastError = true)] public static extern uint SendInput(uint n, INPUT[] inputs, int size);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
        [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] public static extern IntPtr WindowFromPoint(POINT p);
        [DllImport("user32.dll")] public static extern IntPtr GetAncestor(IntPtr h, uint flags);
        [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT p);
        [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
        [DllImport("user32.dll")] public static extern int GetSystemMetrics(int i);
        [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr ctx);
        [DllImport("user32.dll")] public static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool attach);
        [DllImport("user32.dll")] public static extern bool BringWindowToTop(IntPtr h);
        [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll")] public static extern bool SystemParametersInfo(uint action, uint param, ref RECT r, uint winIni);
        [DllImport("kernel32.dll")] public static extern uint GetCurrentThreadId();
    }

    /// <summary>Retries calls Excel refuses while busy (RPC_E_CALL_REJECTED, RPC_E_SERVERCALL_RETRYLATER), for up to 120 s.</summary>
    [ComImport, Guid("00000016-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IOleMessageFilter
    {
        [PreserveSig] int HandleInComingCall(int dwCallType, IntPtr hTaskCaller, int dwTickCount, IntPtr lpInterfaceInfo);
        [PreserveSig] int RetryRejectedCall(IntPtr hTaskCallee, int dwTickCount, int dwRejectType);
        [PreserveSig] int MessagePending(IntPtr hTaskCallee, int dwTickCount, int dwPendingType);
    }

    internal sealed class MessageFilter : IOleMessageFilter
    {
        [DllImport("ole32.dll")] private static extern int CoRegisterMessageFilter(IOleMessageFilter newFilter, out IOleMessageFilter oldFilter);
        public static void Register() { CoRegisterMessageFilter(new MessageFilter(), out _); }
        public static void Revoke() { CoRegisterMessageFilter(null, out _); }
        public int HandleInComingCall(int dwCallType, IntPtr hTaskCaller, int dwTickCount, IntPtr lpInterfaceInfo) => 0;
        public int RetryRejectedCall(IntPtr hTaskCallee, int dwTickCount, int dwRejectType) => dwRejectType == 2 && dwTickCount < 120000 ? 100 : -1;
        public int MessagePending(IntPtr hTaskCallee, int dwTickCount, int dwPendingType) => 2;
    }
}
