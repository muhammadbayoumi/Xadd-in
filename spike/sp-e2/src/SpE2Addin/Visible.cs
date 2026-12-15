using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Excel = Microsoft.Office.Interop.Excel;

namespace SpE2
{
    /// <summary>
    /// The visible run's helpers (owner's go-ahead only). The driver sets up and selects through these calls, sends real keyboard
    /// and mouse input to Excel's own window, then reads the events and the table's state here.
    /// </summary>
    public partial class Harness
    {
        private readonly List<Excel.Workbook> _vBooks = new List<Excel.Workbook>();
        private Excel.Worksheet _vws;
        private Excel.ListObject _vlo;
        private Excel.Workbook _v15;
        private Excel.WorkbookEvents_Event _v15ev;
        private int _v15Events;
        private string _armResult = "";
        private Bg.Result _vbg;
        private readonly Timer _vtimer = new Timer();

        /// <summary>A new workbook: S1 with tblA (10 rows, list validation on Kind), F2:F3 and H2:K2 as paste sources.</summary>
        public string VSetup(string which) => OnMain(() =>
        {
            var wb = App.Workbooks.Add(); _vBooks.Add(wb);
            _vws = Suites.First(wb, "S1"); _vlo = Suites.Keyed(_vws, "tblA", 10);
            _vlo.ListColumns["Kind"].DataBodyRange.Validation.Add(Excel.XlDVType.xlValidateList, Excel.XlDVAlertStyle.xlValidAlertStop, Excel.XlFormatConditionOperator.xlBetween, "A,B,C", Type.Missing);
            _vws.Range["F2:F3"].Value2 = new object[,] { { "p1" }, { "p2" } };
            _vws.Range["H2:K2"].Value2 = new object[,] { { "K50", 50.0, "B", "pasted" } };
            if (which == "q15")
            {
                _v15 = wb; _v15Events = 0;
                _v15ev = (Excel.WorkbookEvents_Event)wb;
                _v15ev.SheetChange += OnV15Change;
            }
            ((Excel._Worksheet)_vws).Activate();
            _vws.Range["A1"].Select();
            Log.Take();
            return Suites.State(_vlo);
        });

        private void OnV15Change(object sh, Excel.Range t) { _v15Events++; Log.Note("workbook-level SheetChange on the held reference " + U.Addr(t)); }

        public string VSelect(string address) => OnMain(() => { ((Excel._Worksheet)_vws).Activate(); _vws.Range[address].Select(); Log.Take(); return "selected " + address; });

        public string VBelow() => OnMain(() => "A" + (_vlo.Range.Row + _vlo.Range.Rows.Count));

        public string VTake() => OnMain(() => string.Join(" ; ", Log.Take()));

        public string VState() => OnMain(() =>
        {
            int last = _vlo.Range.Row + _vlo.Range.Rows.Count - 1;
            Func<int, string> val = r => U.Try(() => { var v = _vws.Range["C" + r].Validation; return v.Type + " '" + v.Formula1 + "'"; });
            return Suites.State(_vlo) + "; validation on C" + last + " " + val(last) + ", on C" + (last + 1) + " " + val(last + 1) + "; ShowAutoFilter " + U.Try(() => _vlo.ShowAutoFilter) +
                   "; A2=" + U.Scalar(_vws.Range["A2"].Value2) + " B2=" + U.Scalar(_vws.Range["B2"].Value2);
        });

        public string VValue(string address) => OnMain(() => U.Scalar(_vws.Range[address].Value2));

        private void TryWrite(string from)
        {
            var sw = Stopwatch.StartNew();
            string r;
            try { _vws.Range["B2"].Value2 = 555.0; r = "accepted"; }
            catch (COMException ex) { r = "COMException 0x" + ex.ErrorCode.ToString("X8", CultureInfo.InvariantCulture) + " " + ex.Message; }
            catch (Exception ex) { r = U.Err(ex); }
            _armResult = from + " write B2: " + r + " after " + sw.ElapsedMilliseconds + " ms; Ready " + U.Try(() => App.Ready) + "; Interactive " + U.Try(() => App.Interactive);
        }

        /// <summary>Arms a write to B2: window (the modeless window's button), timer (WinForms timer, 1.5 s), bg / bg-noretry (background STA thread through a proxy).</summary>
        public string VArm(string kind) => OnMain(() =>
        {
            _armResult = ""; _vbg = null;
            switch (kind)
            {
                case "window": WindowAction = () => TryWrite("modeless window button"); return "armed window";
                case "timer":
                    _vtimer.Stop(); _vtimer.Interval = 1500;
                    _vtimer.Tick -= VTimerTick; _vtimer.Tick += VTimerTick;
                    _vtimer.Start(); return "timer in 1.5 s";
                case "bg": _vbg = Bg.Start("background STA write B2 (retry up to 10 s)", _vws.Range["B2"], 500, true, 10000, p => { ((dynamic)p).Value2 = 556.0; return "written"; }); return "bg started";
                case "bg-noretry": _vbg = Bg.Start("background STA write B2 (no retry)", _vws.Range["B2"], 500, false, 0, p => { ((dynamic)p).Value2 = 557.0; return "written"; }); return "bg started";
                default: return "unknown " + kind;
            }
        });

        private void VTimerTick(object s, EventArgs e) { _vtimer.Stop(); TryWrite("WinForms timer tick"); }

        public string VResult() => OnMain(() => _armResult + (_vbg != null ? " | " + _vbg : ""));

        public string V15Check() => OnMain(() =>
        {
            string r = "held reference: Name " + U.Try(() => _v15.Name) + ", Saved " + U.Try(() => _v15.Saved) + ", Workbooks.Count " + App.Workbooks.Count;
            int before = _v15Events;
            string w = U.Try(() => { ((Excel.Worksheet)_v15.Worksheets[1]).Range["A20"].Value2 = 1.0; return "written"; });
            return r + "; write through it: " + w + "; workbook-level events " + before + " -> " + _v15Events;
        });

        public string VClose() => OnMain(() =>
        {
            _vtimer.Stop();
            try { if (_v15ev != null) _v15ev.SheetChange -= OnV15Change; } catch { }
            _v15ev = null; _v15 = null;
            foreach (var wb in _vBooks) { try { wb.Saved = true; wb.Close(false); } catch { } }
            _vBooks.Clear();
            return "closed";
        });
    }
}
