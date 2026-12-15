using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;
using Excel = Microsoft.Office.Interop.Excel;

namespace SpE2
{
    /// <summary>SP-E2 (#130) questions. Every suite works only in workbooks it creates; dummy tables tblA, tblB, tblT*.</summary>
    internal static partial class Suites
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public static Suite Create(Harness h, string name, string outDir)
        {
            Directory.CreateDirectory(outDir);
            Directory.CreateDirectory(Path.Combine(outDir, "work"));
            var s = new Suite(h, name, outDir);
            bool alerts = h.App.DisplayAlerts;
            h.App.DisplayAlerts = false;   // the suites overwrite their own files in out\work
            s.Cleanup.Add(() => h.App.DisplayAlerts = alerts);
            switch (name)
            {
                case "q4": Q4(s); break;
                case "q1": Q1(s); break;
                case "q3": Q3(s); break;
                case "q6": Q6(s); break;
                case "q7": Q7(s); break;
                case "q9": Q9(s); break;
                case "q10": Q10(s); break;
                case "q11": Q11(s, false); break;
                case "q11quick": Q11(s, true); break;
                case "q12": Q12(s); break;
                case "q15": Q15(s); break;
                case "q16": Q16(s); break;
                case "x3": X3(s); break;
                case "x6": X6(s); break;
                default: throw new ArgumentException("unknown suite " + name);
            }
            return s;
        }

        /// <summary>Work started later from a timer tick on the main thread (the driver's own probes of question 7).</summary>
        public static Action Deferred(Harness h, string what)
        {
            switch (what)
            {
                case "longcalc": return () => { var sw = Stopwatch.StartNew(); h.App.CalculateFull(); h.Log.Note("deferred CalculateFull took " + sw.ElapsedMilliseconds + " ms"); };
                case "sleep3000": return () => { Thread.Sleep(3000); h.Log.Note("deferred sleep done"); };
                default: return null;
            }
        }

        // ================================================================ helpers

        internal static Excel.Workbook NewBook(Suite s)
        {
            var wb = s.H.App.Workbooks.Add();
            s.Books.Add(wb);
            return wb;
        }

        internal static Excel.Worksheet First(Excel.Workbook wb, string name)
        {
            var ws = (Excel.Worksheet)wb.Worksheets[1];
            ws.Name = name;
            return ws;
        }

        /// <summary>A dummy keyed table: Key (text), Qty (number), Kind (choice A/B/C), Note (text).</summary>
        internal static Excel.ListObject Keyed(Excel.Worksheet ws, string name, int rows, int r0 = 1, int c0 = 1)
        {
            U.Cells(ws, r0, c0, r0, c0 + 3).Value2 = new object[,] { { "Key", "Qty", "Kind", "Note" } };
            U.Cells(ws, r0 + 1, c0, r0 + rows, c0 + 3).Value2 = U.Grid(rows, 4, (r, c) =>
                c == 0 ? (object)("K" + (r + 1).ToString("00", Inv)) : c == 1 ? (object)((r + 1) * 10.0) : c == 2 ? (object)new[] { "A", "B", "C" }[r % 3] : "n" + (r + 1));
            return U.Table(ws, U.Cells(ws, r0, c0, r0 + rows, c0 + 3), name);
        }

        internal static string State(Excel.ListObject lo) => U.Try(() => lo.Name + " " + U.Addr(lo.Range) + " rows " + lo.ListRows.Count);

        internal static string UndoOn(Excel.Application app) => U.Try(() => app.CommandBars.GetEnabledMso("Undo"));

        internal static string Mso(Excel.Application app, string id)
        {
            string en = U.Try(() => app.CommandBars.GetEnabledMso(id));
            try { app.CommandBars.ExecuteMso(id); return "ExecuteMso(" + id + ") ran (enabled before: " + en + ")"; }
            catch (Exception ex) { return "ExecuteMso(" + id + ") " + U.Err(ex) + " (enabled before: " + en + ")"; }
        }

        /// <summary>Undo while Excel allows it (at most max), with a state read after each.</summary>
        internal static string UndoAll(Excel.Application app, int max, Func<string> observe)
        {
            var sb = new StringBuilder();
            int n = 0;
            for (; n < max; n++)
            {
                if (UndoOn(app) != "True") break;
                try { app.CommandBars.ExecuteMso("Undo"); } catch (Exception ex) { sb.Append(" undo refused: " + U.Err(ex)); break; }
                sb.Append(" | after undo " + (n + 1) + ": " + observe());
            }
            return n + " undos" + sb;
        }

        // ================================================================ question 4

        private static void Q4(Suite s)
        {
            var h = s.H; var app = h.App;
            Excel.Workbook wb = null; Excel.Worksheet ws = null; Excel.ListObject lo = null;
            Bg.Result bg = null;
            s.Intro = "Question 4. Application-level SheetChange handler (the add-in's own, in-process). Each event line says whether it was " +
                      "raised **inside** the step's call or **after** it returned (with Excel's message loop free for 300 ms), on which thread, " +
                      "and whether the spike's own write (`Probe.Run`, which sets a flag around the assignment) was on the managed stack when " +
                      "Excel raised it, with the stack depth there and at the write.";
            s.Add("setup: new workbook, sheet S1, table tblA A1:D6", () =>
            {
                wb = NewBook(s); ws = First(wb, "S1"); lo = Keyed(ws, "tblA", 5);
                return State(lo) + "; EnableEvents=" + app.EnableEvents;
            });
            s.Add("Value2 write of one cell: B2 = 42", () => { Probe.Write(h.Log, ws.Range["B2"], 42.0, "B2=42"); return "written"; });
            s.Add("the same value again: B2 = 42", () => { Probe.Write(h.Log, ws.Range["B2"], 42.0, "B2=42 again"); return "written"; });
            s.Add("block write B2:C4 (object[3,2])", () => { Probe.Write(h.Log, ws.Range["B2:C4"], U.Grid(3, 2, (r, c) => c == 0 ? (object)(100.0 + r) : "Z"), "B2:C4"); return "written"; });
            s.Add("block write of the whole body A2:D6", () => { Probe.Write(h.Log, lo.DataBodyRange, U.Grid(5, 4, (r, c) => c == 1 ? (object)(r * 1.5) : "v" + r + c), "A2:D6"); return "written"; });
            s.Add("Value2 write to a two-area range B2,B4 = 7", () => { Probe.Write(h.Log, ws.Range["B2,B4"], 7.0, "B2,B4"); return "B2=" + U.Scalar(ws.Range["B2"].Value2) + " B4=" + U.Scalar(ws.Range["B4"].Value2); });
            s.Add("Formula write B5 = '=1+1'", () => { Probe.Run(h.Log, "B5 formula", () => ws.Range["B5"].Formula = "=1+1"); return "written"; });
            s.Add("ClearContents B3", () => { Probe.Run(h.Log, "B3 clear", () => ws.Range["B3"].ClearContents()); return "cleared"; });
            s.Add("EnableEvents=false; write B3 = 99; EnableEvents=true (one call)", () =>
            {
                app.EnableEvents = false;
                try { Probe.Write(h.Log, ws.Range["B3"], 99.0, "B3=99 events off"); }
                finally { app.EnableEvents = true; }
                return "EnableEvents now " + app.EnableEvents;
            });
            s.Add("EnableEvents=false; write B3 = 98 (left off when the call returns)", () =>
            {
                app.EnableEvents = false;
                Probe.Write(h.Log, ws.Range["B3"], 98.0, "B3=98 events off");
                return "EnableEvents now " + app.EnableEvents;
            });
            s.Add("EnableEvents=true (the next call; is a held-back event raised now?)", () => { app.EnableEvents = true; return "EnableEvents now " + app.EnableEvents; });
            s.Add("EnableEvents=false; block write A2:D6; EnableEvents=true", () =>
            {
                app.EnableEvents = false;
                try { Probe.Write(h.Log, lo.DataBodyRange, U.Grid(5, 4, (r, c) => c == 1 ? (object)(r * 2.5) : "w" + r + c), "body events off"); }
                finally { app.EnableEvents = true; }
                return "EnableEvents now " + app.EnableEvents;
            });
            s.Add("a background STA thread in Excel's process writes B4 = 77 through a COM proxy (main thread idle)", () =>
            {
                bg = Bg.Start("background write B4=77", ws.Range["B4"], 50, true, 10000, p => { ((dynamic)p).Value2 = 77.0; return "written"; });
                return "started";
            });
            s.Add("the background write's outcome", () => { Thread.Sleep(0); return bg?.ToString() ?? "none"; });
        }

        // ================================================================ question 1 (COM-driven half)

        private static void Q1(Suite s)
        {
            var h = s.H; var app = h.App;
            Excel.Workbook wb = null; Excel.Worksheet ws = null, ws2 = null; Excel.ListObject lo = null;
            Func<string> st = () => State(lo);
            s.Intro = "Question 1, the half a hidden instance can drive: each change made through the object model (or through the ribbon's own " +
                      "command with `CommandBars.ExecuteMso`), one after another on table tblA (10 rows: Key, Qty, Kind, Note) on sheet S1. " +
                      "The Application-level SheetChange handler logs `Sh.Name`, `Target.Address`, `Target.Areas.Count` and the cell count. " +
                      "**The UI-driven versions (typing, Ctrl+Enter, Delete, paste, drag, the dialogs, the table menu, the resize handle) are the visible run's.**";
            s.Add("setup: S1 with tblA A1:D11, S2 empty, F2:F3 = p1, p2 (outside the table)", () =>
            {
                wb = NewBook(s); ws = First(wb, "S1"); lo = Keyed(ws, "tblA", 10);
                ws2 = U.AddSheet(wb, "S2");
                ws.Range["F2:F3"].Value2 = new object[,] { { "p1" }, { "p2" } };
                ((Excel._Worksheet)ws).Activate();
                return st();
            });
            s.Add("ListRows.Add() at the end", () => { lo.ListRows.Add(); return st(); });
            s.Add("ListRows.Add(3), inside", () => { lo.ListRows.Add(3); return st(); });
            s.Add("ListRows(2).Delete", () => { lo.ListRows[2].Delete(); return st(); });
            s.Add("ListObject.Sort: Qty descending, Apply", () =>
            {
                dynamic so = lo.Sort; so.SortFields.Clear(); so.SortFields.Add(lo.ListColumns["Qty"].DataBodyRange, 0, 2); so.Header = 1; so.Apply();
                return st() + "; B2=" + U.Scalar(ws.Range["B2"].Value2);
            });
            s.Add("Range.Sort on DataBodyRange: Key ascending", () =>
            {
                ((dynamic)lo.DataBodyRange).Sort(Key1: lo.ListColumns["Key"].DataBodyRange, Order1: 1, Header: 2);
                return st() + "; A2=" + U.Scalar(ws.Range["A2"].Value2);
            });
            s.Add("AutoFilter on: Range.AutoFilter(2, \">50\")", () => { ((dynamic)lo.Range).AutoFilter(2, ">50"); return st() + "; FilterMode " + U.Try(() => lo.AutoFilter.FilterMode); });
            s.Add("AutoFilter.ShowAllData", () => { lo.AutoFilter.ShowAllData(); return st() + "; FilterMode " + U.Try(() => lo.AutoFilter.FilterMode); });
            s.Add("ShowAutoFilter = false (arrows off)", () => { lo.ShowAutoFilter = false; return st(); });
            s.Add("ShowAutoFilter = true", () => { lo.ShowAutoFilter = true; return st(); });
            s.Add("ListObject.Resize one row larger", () => { var r = lo.Range; lo.Resize(r.get_Resize(r.Rows.Count + 1, r.Columns.Count)); return st(); });
            s.Add("ListObject.Resize one row smaller", () => { var r = lo.Range; lo.Resize(r.get_Resize(r.Rows.Count - 1, r.Columns.Count)); return st(); });
            s.Add("header rename via Value2: D1 = \"Note2\"", () => { ws.Range["D1"].Value2 = "Note2"; return st() + "; column 4 named " + lo.ListColumns[4].Name; });
            s.Add("ListObject.Name = \"tblA2\"", () => { lo.Name = "tblA2"; return st(); });
            s.Add("ListObject.Name = \"tblA\" (back)", () => { lo.Name = "tblA"; return st(); });
            s.Add("Worksheet.Name = \"S1x\"", () => { ws.Name = "S1x"; return "sheet " + ws.Name; });
            s.Add("Worksheet.Move after S2", () => { ((dynamic)ws).Move(After: ws2); return "S1x index " + ws.Index; });
            s.Add("Range.Replace in the Key column: K0 -> Q0 (part)", () =>
            {
                var keys = lo.ListColumns[1].DataBodyRange; string where = U.Addr(keys); keys.Replace("K0", "Q0", Excel.XlLookAt.xlPart);
                return "A2=" + U.Scalar(ws.Range["A2"].Value2);
            });
            s.Add("Range.FillDown B2:B5", () => { ws.Range["B2:B5"].FillDown(); return "B5=" + U.Scalar(ws.Range["B5"].Value2); });
            s.Add("Range.ClearContents C3:C4", () => { ws.Range["C3:C4"].ClearContents(); return st(); });
            s.Add("Range.Cut Destination: B2:B3 to F10 (out of the table)", () => { ws.Range["B2:B3"].Cut(ws.Range["F10"]); return "F10=" + U.Scalar(ws.Range["F10"].Value2); });
            s.Add("Range.Cut Destination: F10:F11 back to B2", () => { ws.Range["F10:F11"].Cut(ws.Range["B2"]); return "B2=" + U.Scalar(ws.Range["B2"].Value2); });
            s.Add("Range.Copy Destination: B4:B5 to B6", () => { ws.Range["B4:B5"].Copy(ws.Range["B6"]); return "B6=" + U.Scalar(ws.Range["B6"].Value2); });
            s.Add("F2:F3 .Copy, then D2 .PasteSpecial values", () =>
            {
                ws.Range["F2:F3"].Copy();
                ((dynamic)ws.Range["D2"]).PasteSpecial(Paste: -4163);
                ((dynamic)app).CutCopyMode = false;
                return "D2=" + U.Scalar(ws.Range["D2"].Value2);
            });
            s.Add("sheet row insert: Rows(5).Insert", () => { ((dynamic)ws.Rows[5]).Insert(); return st(); });
            s.Add("sheet row delete: Rows(5).Delete", () => { ((dynamic)ws.Rows[5]).Delete(); return st(); });
            s.Add("Range(A3:D3).Delete xlShiftUp (one table row's cells)", () => { ((dynamic)ws.Range["A3:D3"]).Delete(Shift: -4162); return st(); });
            s.Add("ListColumns.Add (a fifth column)", () => { lo.ListColumns.Add(); return st(); });
            s.Add("ListColumns(5).Delete", () => { lo.ListColumns[5].Delete(); return st(); });
            s.Add("Value2 write in the row just below the table (A, then B)", () =>
            {
                int below = lo.Range.Row + lo.Range.Rows.Count;
                ws.Range["A" + below].Value2 = "K99";
                ws.Range["B" + below].Value2 = 990.0;
                return "wrote A" + below + ":B" + below + "; " + st();
            });
            s.Add("ExecuteMso SortAscendingExcel (B3 selected)", () => { ((Excel._Worksheet)ws).Activate(); ws.Range["B3"].Select(); return Mso(app, "SortAscendingExcel") + "; " + st(); });
            s.Add("ExecuteMso Undo (the sort)", () => Mso(app, "Undo") + "; A2=" + U.Scalar(ws.Range["A2"].Value2));
            s.Add("ExecuteMso SortDescendingExcel (B3 selected)", () => { ws.Range["B3"].Select(); return Mso(app, "SortDescendingExcel"); });
            s.Add("ListRows.Add, then ExecuteMso Undo", () => { lo.ListRows.Add(); string a = st(); return a + " -> " + Mso(app, "Undo") + "; " + st(); });
            s.Add("ExecuteMso ClearContents (C5 selected)", () => { ws.Range["C5"].Select(); return Mso(app, "ClearContents"); });
            s.Add("ExecuteMso Undo (the clear)", () => Mso(app, "Undo") + "; C5=" + U.Scalar(ws.Range["C5"].Value2));
            s.Add("ExecuteMso FillDown (B6:B8 selected)", () => { ws.Range["B6:B8"].Select(); return Mso(app, "FillDown"); });
            s.Add("ExecuteMso ClearContents on a two-area selection (C2,C4)", () => { ws.Range["C2,C4"].Select(); return Mso(app, "ClearContents"); });
            s.Add("ExecuteMso TableRowsInsertAboveExcel (B4 selected)", () => { ws.Range["B4"].Select(); return Mso(app, "TableRowsInsertAboveExcel") + "; " + st(); });
            s.Add("ExecuteMso TableRowsDeleteExcel (B4 selected)", () => { ws.Range["B4"].Select(); return Mso(app, "TableRowsDeleteExcel") + "; " + st(); });
            s.Add("ExecuteMso SheetRowsInsert (B4 selected)", () => { ws.Range["B4"].Select(); return Mso(app, "SheetRowsInsert") + "; " + st(); });
            s.Add("ExecuteMso SheetRowsDelete (B4 selected)", () => { ws.Range["B4"].Select(); return Mso(app, "SheetRowsDelete") + "; " + st(); });
            s.Add("ExecuteMso Filter (B2 selected)", () => { ws.Range["B2"].Select(); return Mso(app, "Filter") + "; ShowAutoFilter " + U.Try(() => lo.ShowAutoFilter); });
            s.Add("ExecuteMso Filter again", () => Mso(app, "Filter") + "; ShowAutoFilter " + U.Try(() => lo.ShowAutoFilter));
        }

        // ================================================================ question 3: Application.OnUndo

        private static void Q3(Suite s)
        {
            var h = s.H; var app = h.App;
            Excel.Workbook wb = null; Excel.Worksheet ws = null;
            bool vbaTrusted = false;
            Func<string> obs = () => "B2 bold " + U.Try(() => ws.Range["B2"].Font.Bold) + ", B3=" + U.Scalar(ws.Range["B3"].Value2) + ", H1=" + U.Scalar(ws.Range["H1"].Value2) + ", H2=" + U.Scalar(ws.Range["H2"].Value2);
            s.Intro = "Question 3: can the add-in put an entry in Excel's Undo list with `Application.OnUndo(text, procedure)`? " +
                      "\"Undo enabled\" is `GetEnabledMso(\"Undo\")`; undo is `ExecuteMso(\"Undo\")`. Trust Center settings are read, never changed.";
            s.Add("setup and facts: AutomationSecurity, VBProject access, AccessVBOM", () =>
            {
                wb = NewBook(s); ws = First(wb, "Q3"); Keyed(ws, "tblA", 5);
                ((Excel._Worksheet)ws).Activate();
                string vbp;
                try { dynamic p = ((dynamic)wb).VBProject; vbp = "VBProject readable, components " + p.VBComponents.Count; vbaTrusted = true; }
                catch (Exception ex) { vbp = "VBProject refused: " + U.Err(ex); }
                string reg = U.Try(() => Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Office\16.0\Excel\Security", "AccessVBOM", "(absent)"));
                string vbaw = U.Try(() => Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Office\16.0\Excel\Security", "VBAWarnings", "(absent)"));
                string xl4 = U.Try(() => Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Office\16.0\Excel\Security", "XL4MacroWarningFollowVBA", "(absent)"));
                return "AutomationSecurity " + U.Try(() => app.AutomationSecurity) + "; " + vbp + "; AccessVBOM " + reg + "; VBAWarnings " + vbaw + "; XL4MacroWarningFollowVBA " + xl4;
            });
            s.Add("three ribbon edits on B2 (ExecuteMso Bold, Italic, Underline)", () =>
            {
                ws.Range["B2"].Select();
                return Mso(app, "Bold") + "; " + Mso(app, "Italic") + "; " + Mso(app, "Underline") + "; Undo enabled " + UndoOn(app);
            });
            s.Add("OnUndo(\"SP-E2 edit\", \"SpE2NoSuchMacro\"), no VBA, after the ribbon edits", () =>
            {
                string r; try { app.OnUndo("SP-E2 edit", "SpE2NoSuchMacro"); r = "OnUndo returned"; } catch (Exception ex) { r = "OnUndo " + U.Err(ex); }
                return r + "; Undo enabled " + UndoOn(app);
            });
            s.Add("Value2 write B3 = 5, then OnUndo(\"SP-E2 edit\", \"SpE2NoSuchMacro\")", () =>
            {
                ws.Range["B3"].Value2 = 5.0;
                string u0 = UndoOn(app);
                string r; try { app.OnUndo("SP-E2 edit", "SpE2NoSuchMacro"); r = "OnUndo returned"; } catch (Exception ex) { r = "OnUndo " + U.Err(ex); }
                return "Undo enabled after the write " + u0 + "; " + r + "; Undo enabled now " + UndoOn(app) + "; " + UndoAll(app, 3, obs);
            });
            s.Add("an Excel 4 macro sheet with a command macro SpE2UndoXlm (=FORMULA(\"undone\", Q3!$H$1)), no VBProject needed", () =>
            {
                dynamic m = ((dynamic)wb.Sheets).Add(Type: 3);   // xlExcel4MacroSheet
                m.Name = "M1";
                m.Range("A1").Formula = "=FORMULA(\"undone\",Q3!$H$1)";
                m.Range("A2").Formula = "=RETURN()";
                wb.Names.Add("SpE2UndoXlm", "=M1!$A$1", true, 2);
                ((Excel._Worksheet)ws).Activate();
                string run; try { app.Run("SpE2UndoXlm"); run = "Application.Run ran"; } catch (Exception ex) { run = "Application.Run " + U.Err(ex); }
                string after = obs();
                ws.Range["H1"].Value2 = null;
                return run + "; then " + after + "; Undo enabled after Run " + UndoOn(app);
            });
            s.Add("ribbon edit (Bold on B2), Value2 write B3 = 6, then OnUndo(\"SP-E2 edit\", \"SpE2UndoXlm\")", () =>
            {
                ws.Range["B2"].Select(); Mso(app, "Bold");
                ws.Range["B3"].Value2 = 6.0;
                string r; try { app.OnUndo("SP-E2 edit", "SpE2UndoXlm"); r = "OnUndo returned"; } catch (Exception ex) { r = "OnUndo " + U.Err(ex); }
                return r + "; Undo enabled " + UndoOn(app) + "; " + UndoAll(app, 3, obs);
            });
            s.Add("ribbon edit (Italic on B2), then OnUndo(\"SP-E2 edit\", \"SpE2UndoXlm\") with no write between", () =>
            {
                ws.Range["B2"].Select(); Mso(app, "Italic");
                string r; try { app.OnUndo("SP-E2 edit", "SpE2UndoXlm"); r = "OnUndo returned"; } catch (Exception ex) { r = "OnUndo " + U.Err(ex); }
                return r + "; Undo enabled " + UndoOn(app) + "; " + UndoAll(app, 3, obs);
            });
            s.Add("VBA stub path (only if VBProject access is already trusted)", () =>
            {
                if (!vbaTrusted) return "not run: VBProject access is not trusted on this machine (Trust Center not changed)";
                dynamic comp = ((dynamic)wb).VBProject.VBComponents.Add(1);
                comp.CodeModule.AddFromString(
                    "Sub SpE2Undo()\r\n  Worksheets(\"Q3\").Range(\"H2\").Value = \"vba undone\"\r\nEnd Sub\r\n" +
                    "Sub SpE2Stub()\r\n  Application.OnUndo \"SP-E2 edit (VBA)\", \"SpE2Undo\"\r\nEnd Sub\r\n");
                var sb = new StringBuilder();
                ws.Range["B3"].Value2 = 7.0;
                try { app.OnUndo("SP-E2 edit", "SpE2Undo"); sb.Append("add-in OnUndo returned; "); } catch (Exception ex) { sb.Append("add-in OnUndo " + U.Err(ex) + "; "); }
                sb.Append("Undo enabled " + UndoOn(app) + "; " + UndoAll(app, 3, obs) + " || ");
                ws.Range["H2"].Value2 = null;
                ws.Range["B3"].Value2 = 8.0;
                try { app.Run("SpE2Stub"); sb.Append("Application.Run SpE2Stub ran; "); } catch (Exception ex) { sb.Append("Application.Run " + U.Err(ex) + "; "); }
                sb.Append("Undo enabled " + UndoOn(app) + "; " + UndoAll(app, 3, obs));
                return sb.ToString();
            });
        }

        // ================================================================ question 6: Protected View

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern SafeFileHandle CreateFileW(string name, uint access, uint share, IntPtr sa, uint disposition, uint flags, IntPtr template);

        private static void WriteZone(string path, int zone)
        {
            using (var hnd = CreateFileW(path + ":Zone.Identifier", 0x40000000, 0, IntPtr.Zero, 2, 0, IntPtr.Zero))
            {
                if (hnd.IsInvalid) throw new IOException("CreateFile ADS failed " + Marshal.GetLastWin32Error());
                using (var fs = new FileStream(hnd, FileAccess.Write))
                {
                    var b = Encoding.ASCII.GetBytes("[ZoneTransfer]\r\nZoneId=" + zone + "\r\n");
                    fs.Write(b, 0, b.Length);
                }
            }
        }

        private static string ReadZone(string path)
        {
            using (var hnd = CreateFileW(path + ":Zone.Identifier", 0x80000000, 1, IntPtr.Zero, 3, 0, IntPtr.Zero))
            {
                if (hnd.IsInvalid) return "no Zone.Identifier (" + Marshal.GetLastWin32Error() + ")";
                using (var fs = new FileStream(hnd, FileAccess.Read)) using (var sr = new StreamReader(fs)) return sr.ReadToEnd().Replace("\r\n", " ").Trim();
            }
        }

        private static void Q6(Suite s)
        {
            var h = s.H; var app = h.App;
            string path = Path.Combine(s.OutDir, "work", "q6-pv.xlsx");
            Excel.ProtectedViewWindow pvw = null;
            Excel.Workbook edited = null;
            Func<string> active = () =>
                "ActiveWorkbook " + U.Try(() => app.ActiveWorkbook == null ? "null" : app.ActiveWorkbook.Name) +
                "; ActiveProtectedViewWindow " + U.Try(() => app.ActiveProtectedViewWindow == null ? "null" : app.ActiveProtectedViewWindow.Caption) +
                "; ActiveWindow " + U.Try(() => app.ActiveWindow == null ? "null" : app.ActiveWindow.Caption) +
                "; ActiveSheet " + U.Try(() => app.ActiveSheet == null ? "null" : ((dynamic)app.ActiveSheet).Name) +
                "; Workbooks.Count " + app.Workbooks.Count + "; ProtectedViewWindows.Count " + app.ProtectedViewWindows.Count;
            s.Intro = "Question 6: Protected View in a hidden instance. A test workbook (tblA, a sheet custom property) is saved, its copy " +
                      "marked as from the Internet (Zone.Identifier, ZoneId=3), then opened with `ProtectedViewWindows.Open` (AddToMru false).";
            s.Add("setup: q6-pv.xlsx with tblA, saved, closed, marked ZoneId=3", () =>
            {
                var wb = app.Workbooks.Add();
                var ws = First(wb, "S1"); var lo = Keyed(ws, "tblA", 5); lo.Comment = "spe2:tblA";
                ws.CustomProperties.Add("spe2Id", "A");
                if (File.Exists(path)) File.Delete(path);
                wb.SaveAs(path, 51);
                wb.Close(false);
                WriteZone(path, 3);
                return "zone stream: " + ReadZone(path) + "; " + active();
            });
            s.Add("ProtectedViewWindows.Open(path)", () =>
            {
                pvw = app.ProtectedViewWindows.Open(path, Type.Missing, false, Type.Missing);
                s.Cleanup.Insert(0, () => { try { pvw?.Close(); } catch { } });
                return "opened: caption " + U.Try(() => pvw.Caption) + "; " + active();
            });
            s.Add("read through ProtectedViewWindow.Workbook", () =>
            {
                var wb = pvw.Workbook;
                var ws = (Excel.Worksheet)wb.Worksheets[1];
                var sb = new StringBuilder("Workbook " + wb.Name + "; ReadOnly " + U.Try(() => wb.ReadOnly) + "; tables: ");
                foreach (Excel.ListObject l in ws.ListObjects) sb.Append(l.Name + " " + U.Addr(l.Range) + " comment '" + U.Try(() => l.Comment) + "' body " + U.Describe(l.DataBodyRange.Value2, 4) + "; ");
                sb.Append("CustomProperties: ");
                foreach (Excel.CustomProperty cp in ws.CustomProperties) sb.Append(cp.Name + "=" + cp.Value + " ");
                return sb.ToString();
            });
            s.Add("what is active while the Protected View window is the only window", () => active());
            s.Add("ProtectedViewWindow.Activate()", () => { pvw.Activate(); return active(); });
            s.Add("try a Value2 write through ProtectedViewWindow.Workbook", () =>
            {
                try { ((Excel.Worksheet)pvw.Workbook.Worksheets[1]).Range["B2"].Value2 = 1.0; return "write accepted"; }
                catch (Exception ex) { return "write " + U.Err(ex); }
            });
            s.Add("ProtectedViewWindow.Edit() (the code path of Enable Editing)", () =>
            {
                edited = pvw.Edit(Type.Missing, Type.Missing);
                s.Books.Add(edited);
                pvw = null;
                return "returned " + U.Try(() => edited.Name) + "; " + active();
            });
            s.Add("read the edited workbook's table", () => U.Describe(((Excel.Worksheet)edited.Worksheets[1]).ListObjects[1].DataBodyRange.Value2, 4));
            s.Add("close the edited workbook", () => { edited.Saved = true; edited.Close(false); s.Books.Remove(edited); edited = null; return active(); });
            s.Add("Workbooks.Open of the same marked file from code (AddToMru false)", () =>
            {
                var wb = app.Workbooks.Open(path, Type.Missing, Type.Missing, Type.Missing, Type.Missing, Type.Missing, Type.Missing, Type.Missing, Type.Missing, Type.Missing, Type.Missing, Type.Missing, false);
                s.Books.Add(wb);
                return "opened " + wb.Name + "; " + active();
            });
            s.Add("close it", () => { foreach (var b in s.Books.ToArray()) { b.Saved = true; b.Close(false); s.Books.Remove(b); } return active(); });
            s.Add("ProtectedViewWindows.Open again, then ProtectedViewWindow.Close()", () =>
            {
                var p = app.ProtectedViewWindows.Open(path, Type.Missing, false, Type.Missing);
                string a = active();
                p.Close();
                return "opened (" + a + "), then closed; " + active();
            });
            s.Add("delete the test file", () => { File.Delete(path); return "deleted"; });
        }

        // ================================================================ question 7 + SP-S9 (hidden part)

        internal static Excel.Workbook Q7Book;

        /// <summary>Lets Excel's message loop run (so a waiting call from the background thread is served) until it is done, at most 15 s.</summary>
        private static Bg.Result Wait(Bg.Result r)
        {
            var sw = Stopwatch.StartNew();
            while (!r.Done && sw.ElapsedMilliseconds < 15000) { System.Windows.Forms.Application.DoEvents(); Thread.Sleep(20); }
            return r;
        }

        private static void Q7(Suite s)
        {
            var h = s.H; var app = h.App;
            Excel.Worksheet calc = null, ws = null;
            Bg.Result bg = null;
            long calcMs = 0;
            s.Intro = "Question 7 and SP-S9, hidden part. \"Busy\" is made two ways without a keyboard: Excel's main thread asleep inside an add-in " +
                      "call (it pumps no messages), and Excel's main thread inside `Application.CalculateFull` on volatile formulas (Excel looks at " +
                      "its message queue while calculating). The write comes from a background STA thread in Excel's own process through a real COM " +
                      "proxy, whose own `IOleMessageFilter` logs every `RetryRejectedCall` (reject type 2 = SERVERCALL_RETRYLATER, 1 = REJECTED); " +
                      "\"retry\" means the filter answers 100 ms (retry) up to 10 s, \"no retry\" means it answers -1 (cancel). The driver adds the " +
                      "same from outside the process below. Edit mode (F2) needs a visible window: the visible run's.";
            s.Add("setup: sheet T with tblA, sheet Calc with volatile formulas (grown until CalculateFull takes about 2 s or more)", () =>
            {
                var wb = NewBook(s); Q7Book = wb;
                ws = First(wb, "T"); Keyed(ws, "tblA", 5);
                var calc0 = app.Calculation;
                s.Cleanup.Add(() => app.Calculation = calc0);
                app.Calculation = Excel.XlCalculation.xlCalculationManual;   // a write must not recalculate the volatile sheet
                calc = U.AddSheet(wb, "Calc");
                int n = 500;
                for (int i = 0; i < 8; i++)
                {
                    calc.Range["A1:A" + n].Formula = "=SUMPRODUCT(SIN(ROW($1:$4000)+RAND()))";
                    var sw = Stopwatch.StartNew(); app.CalculateFull(); calcMs = sw.ElapsedMilliseconds;
                    if (calcMs >= 2000 || n >= 64000) break;
                    n = (int)Math.Min(64000, n * Math.Max(2.0, 2200.0 / Math.Max(1, calcMs)));
                }
                ((Excel._Worksheet)ws).Activate();
                return "formulas " + n + ", CalculateFull " + calcMs + " ms; MultiThreadedCalculation " + U.Try(() => app.MultiThreadedCalculation.Enabled) + " threads " + U.Try(() => app.MultiThreadedCalculation.ThreadCount);
            });
            s.Add("Application.Ready while idle (read on the main thread)", () => "Ready " + U.Try(() => app.Ready) + "; Interactive " + app.Interactive + "; CalculationState " + U.Try(() => app.CalculationState));
            s.Add("control: background write T!B2 = 1, main thread idle (retry)", () => { bg = Bg.Start("bg write, idle", ws.Range["B2"], 50, true, 10000, p => { ((dynamic)p).Value2 = 1.0; return "written"; }); return "started"; });
            s.Add("outcome", () => Wait(bg).ToString());
            s.Add("background write T!B2 = 2 while the main thread sleeps 2,500 ms inside this call (retry)", () =>
            {
                bg = Bg.Start("bg write, main asleep", ws.Range["B2"], 200, true, 10000, p => { ((dynamic)p).Value2 = 2.0; return "written"; });
                long t0 = Bg.Clock.ElapsedMilliseconds; Thread.Sleep(2500);
                return "main slept +" + t0 + " to +" + Bg.Clock.ElapsedMilliseconds + " ms";
            });
            s.Add("outcome", () => Wait(bg).ToString());
            s.Add("background write T!B2 = 3 while the main thread runs CalculateFull (retry)", () =>
            {
                bg = Bg.Start("bg write, main calculating", ws.Range["B2"], 300, true, 10000, p => { ((dynamic)p).Value2 = 3.0; return "written"; });
                long t0 = Bg.Clock.ElapsedMilliseconds; app.CalculateFull();
                return "CalculateFull ran +" + t0 + " to +" + Bg.Clock.ElapsedMilliseconds + " ms";
            });
            s.Add("outcome", () => Wait(bg).ToString() + "; B2 now " + U.Scalar(ws.Range["B2"].Value2));
            s.Add("background write T!B2 = 4 while the main thread runs CalculateFull (no retry)", () =>
            {
                bg = Bg.Start("bg write, main calculating, no retry", ws.Range["B2"], 300, false, 0, p => { ((dynamic)p).Value2 = 4.0; return "written"; });
                long t0 = Bg.Clock.ElapsedMilliseconds; app.CalculateFull();
                return "CalculateFull ran +" + t0 + " to +" + Bg.Clock.ElapsedMilliseconds + " ms";
            });
            s.Add("outcome", () => Wait(bg).ToString() + "; B2 now " + U.Scalar(ws.Range["B2"].Value2));
            s.Add("background read of Application.Ready while the main thread runs CalculateFull (retry)", () =>
            {
                bg = Bg.Start("bg read Ready, main calculating", app, 300, true, 10000, p => "Ready=" + Convert.ToString(((dynamic)p).Ready, Inv));
                long t0 = Bg.Clock.ElapsedMilliseconds; app.CalculateFull();
                return "CalculateFull ran +" + t0 + " to +" + Bg.Clock.ElapsedMilliseconds + " ms";
            });
            s.Add("outcome", () => Wait(bg).ToString());
            s.Add("background read of Application.Ready while the main thread runs CalculateFull (no retry)", () =>
            {
                bg = Bg.Start("bg read Ready, main calculating, no retry", app, 300, false, 0, p => "Ready=" + Convert.ToString(((dynamic)p).Ready, Inv));
                long t0 = Bg.Clock.ElapsedMilliseconds; app.CalculateFull();
                return "CalculateFull ran +" + t0 + " to +" + Bg.Clock.ElapsedMilliseconds + " ms";
            });
            s.Add("outcome", () => Wait(bg).ToString());
            for (int rep = 1; rep <= 3; rep++)
                foreach (bool retry in new[] { true, false })
                {
                    bool rt = retry; int rp = rep;
                    s.Add("CalculateFull started from a WinForms timer tick (as a user's recalculation runs from Excel's message loop); background write T!B2 600 ms later (" + (rt ? "retry" : "no retry") + "), try " + rp, () =>
                    {
                        h.Later("longcalc", 50);
                        bg = Bg.Start("bg write during a timer-started CalculateFull" + (rt ? "" : ", no retry"), ws.Range["B2"], 600, rt, 10000, p => { ((dynamic)p).Value2 = 10.0 + rp; return "written"; });
                        return "scheduled";
                    });
                    s.Add("outcome", () => Wait(bg).ToString() + "; B2 now " + U.Scalar(ws.Range["B2"].Value2));
                }
            s.Add("CalculateFull from a timer tick; background read of Application.Ready 600 ms later", () =>
            {
                h.Later("longcalc", 50);
                bg = Bg.Start("bg read Ready during a timer-started CalculateFull", app, 600, true, 10000, p => "Ready=" + Convert.ToString(((dynamic)p).Ready, Inv));
                return "scheduled";
            });
            s.Add("outcome", () => Wait(bg).ToString());
            s.Add("Application.Ready read on the main thread from inside a SheetChange handler", () =>
            {
                string seen = "";
                h.Log.SheetChangeHook = (sh, t) => { seen = "Ready inside SheetChange " + U.Try(() => app.Ready); };
                try { ws.Range["B3"].Value2 = 9.0; } finally { h.Log.SheetChangeHook = null; }
                return seen;
            });
        }
    }
}
