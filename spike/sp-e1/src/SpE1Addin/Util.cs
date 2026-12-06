using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Excel = Microsoft.Office.Interop.Excel;

namespace SpE1
{
    /// <summary>Markdown collector for one suite's record.</summary>
    internal sealed class Md
    {
        private readonly StringBuilder _sb = new StringBuilder();
        public void H(string s) { _sb.AppendLine().AppendLine(s).AppendLine(); }
        public void P(string s) { _sb.AppendLine(s); }
        public void Row(params object[] cells)
        {
            _sb.Append('|');
            foreach (var c in cells) _sb.Append(' ').Append(Esc(c)).Append(" |");
            _sb.AppendLine();
        }
        public void Head(params string[] cells)
        {
            Row(cells);
            _sb.Append('|');
            foreach (var _ in cells) _sb.Append("---|");
            _sb.AppendLine();
        }
        private static string Esc(object c) => (c == null ? "" : Convert.ToString(c, CultureInfo.InvariantCulture)).Replace("|", "\\|").Replace("\r", " ").Replace("\n", " ");
        public override string ToString() => _sb.ToString();
        public void Save(string path) => File.WriteAllText(path, _sb.ToString(), new UTF8Encoding(false));
    }

    internal static class U
    {
        public static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public static string Hex(double d) => "0x" + BitConverter.DoubleToInt64Bits(d).ToString("X16", Inv);
        public static string G17(double d) => d.ToString("G17", Inv);

        /// <summary>What a Value2 read gave: CLR type, shape, bounds, element types.</summary>
        public static string Describe(object v, int maxElems = 6)
        {
            if (v == null) return "null";
            if (v is Array a)
            {
                var sb = new StringBuilder();
                sb.Append(a.GetType().Name).Append(" rank ").Append(a.Rank).Append(' ');
                for (int d = 0; d < a.Rank; d++)
                    sb.Append('[').Append(a.GetLowerBound(d)).Append("..").Append(a.GetUpperBound(d)).Append(']');
                sb.Append(" elements: ");
                int n = 0;
                foreach (var e in a)
                {
                    if (n++ >= maxElems) { sb.Append(" ..."); break; }
                    sb.Append(n > 1 ? ", " : "").Append(Scalar(e));
                }
                return sb.ToString();
            }
            return Scalar(v);
        }

        public static string Scalar(object e)
        {
            if (e == null) return "null";
            switch (e)
            {
                case double d: return "Double " + G17(d);
                case int i: return "Int32 " + i.ToString(Inv) + " (0x" + i.ToString("X8", Inv) + ", code " + (i - unchecked((int)0x800A0000)).ToString(Inv) + ")";
                case string s: return "String \"" + (s.Length > 40 ? s.Substring(0, 40) + "...(len " + s.Length + ")" : s) + "\"";
                case bool b: return "Boolean " + b;
                case DateTime dt: return "DateTime " + dt.ToString("o", Inv);
                case decimal m: return "Decimal " + m.ToString(Inv);
                default: return e.GetType().Name + " " + Convert.ToString(e, Inv);
            }
        }

        public static string Addr(Excel.Range r) => r == null ? "null" : r.get_Address(false, false, Excel.XlReferenceStyle.xlA1, false, Type.Missing);

        public static string Try(Func<object> f)
        {
            try { var v = f(); return v == null ? "null" : Convert.ToString(v, Inv); }
            catch (COMException ex) { return "COMException 0x" + ex.ErrorCode.ToString("X8", Inv) + " " + ex.Message; }
            catch (Exception ex) { return ex.GetType().Name + " " + ex.Message; }
        }

        public static string Err(Exception ex)
        {
            var c = ex as COMException;
            return c != null ? "COMException 0x" + c.ErrorCode.ToString("X8", Inv) + ": " + c.Message : ex.GetType().Name + ": " + ex.Message;
        }

        public static void Release(object o)
        {
            try { if (o != null && Marshal.IsComObject(o)) Marshal.ReleaseComObject(o); } catch { }
        }

        public static Excel.Worksheet AddSheet(Excel.Workbook wb, string name)
        {
            var sheets = wb.Worksheets;
            var last = sheets[sheets.Count];
            var ws = (Excel.Worksheet)sheets.Add(Type.Missing, last, Type.Missing, Type.Missing);
            ws.Name = name;
            return ws;
        }

        public static Excel.Range Cells(Excel.Worksheet ws, int r1, int c1, int r2, int c2)
            => ws.Range[ws.Cells[r1, c1], ws.Cells[r2, c2]];

        public static Excel.ListObject Table(Excel.Worksheet ws, Excel.Range r, string name)
        {
            var lo = ws.ListObjects.Add(Excel.XlListObjectSourceType.xlSrcRange, r, Type.Missing, Excel.XlYesNoGuess.xlYes, Type.Missing);
            lo.Name = name;
            return lo;
        }

        public static object[,] Grid(int rows, int cols, Func<int, int, object> f)
        {
            var g = new object[rows, cols];
            for (int r = 0; r < rows; r++) for (int c = 0; c < cols; c++) g[r, c] = f(r, c);
            return g;
        }

        public static double Median(List<double> xs)
        {
            var s = new List<double>(xs); s.Sort();
            if (s.Count == 0) return double.NaN;
            return s.Count % 2 == 1 ? s[s.Count / 2] : (s[s.Count / 2 - 1] + s[s.Count / 2]) / 2.0;
        }
    }
}
