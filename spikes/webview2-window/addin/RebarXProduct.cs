using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Excel = Microsoft.Office.Interop.Excel;

namespace MbiWebWindowTest
{
    /// <summary>One RebarX project: its rows, its file, and the workbook it is open in, if any.</summary>
    internal sealed class Project
    {
        internal string Id = Guid.NewGuid().ToString("N").Substring(0, 8), Name, Path;
        internal List<string[]> Rows = new List<string[]>();
        /// <summary>The rows when the window and the workbook, or the file, last agreed. Tells which side changed since.</summary>
        internal List<string[]> Agreed = new List<string[]>();
        internal Excel.Workbook Book;
        internal bool WasOpen;
        internal bool WindowChanged => !Same(Rows, Agreed);

        internal static bool Same(List<string[]> a, List<string[]> b) => a.Count == b.Count && a.Zip(b, (x, y) => x.SequenceEqual(y)).All(x => x);
        internal static List<string[]> Copy(List<string[]> rows) => rows.Select(r => (string[])r.Clone()).ToList();
    }

    /// <summary>The owner's flow: the button minimizes Excel and shows the window; Open in Excel does the reverse.</summary>
    internal sealed class RebarXProduct : IProduct
    {
        private readonly Excel.Application _excel;
        private readonly List<Project> _projects = new List<Project>();
        private Project _active;
        private ShellForm _window;
        private List<IntPtr> _minimized = new List<IntPtr>();
        private Dictionary<string, object> _pending;
        private string _mode = "ready";
        private object _last;
        private int _untitled;
        private long _pressed;

        internal RebarXProduct(Excel.Application excel)
        {
            _excel = excel;
            ((Excel.AppEvents_Event)excel).WorkbookBeforeClose += BeforeClose;
        }

        public string Id => "rebarx";
        public string Title => "RebarX";

        // ---- the add-in's button: Excel to the window
        internal void Pressed()
        {
            _pressed = TestLog.Now;
            FindProjects();
            foreach (Project p in _projects) if (!ReadBack(p)) return;
            Excel.Workbook front = _excel.ActiveWorkbook;
            Project shown = front == null ? null : _projects.FirstOrDefault(p => p.Book != null && IsSame(p.Book, front));
            if (shown != null) _active = shown;
            if (_projects.Count == 0) New();
            bool first = _window == null;
            if (first) _window = new ShellForm(this);
            _window.Show();
            if (_window.WindowState == FormWindowState.Minimized) _window.WindowState = FormWindowState.Normal;
            // The window comes to the front first, while Excel still may hand the front over. Then Excel is minimized behind it.
            _window.TakeKeyboard();
            MinimizeExcel();
            SendProjects();
            Publish("shown");
        }

        private void New()
        {
            _active = new Project { Name = "Project " + ++_untitled };
            _projects.Add(_active);
        }

        private void FindProjects()
        {
            foreach (Excel.Workbook book in _excel.Workbooks)
            {
                if (Table(book) == null || _projects.Any(p => p.Book != null && IsSame(p.Book, book))) continue;
                string path = book.Path.Length == 0 ? null : book.FullName;
                Project known = path == null ? null : _projects.FirstOrDefault(p => p.Book == null && string.Equals(p.Path, path, StringComparison.OrdinalIgnoreCase));
                if (known == null) { known = new Project { Path = path }; _projects.Add(known); known.Rows = ReadTable(book); known.Agreed = Project.Copy(known.Rows); }
                known.Book = book; known.WasOpen = true; known.Name = book.Name;
                if (_active == null) _active = known;
            }
        }

        /// <summary>Takes what was typed in Excel. Asks only when both sides changed. False when the user cancels.</summary>
        private bool ReadBack(Project p)
        {
            CheckOpen(p);
            List<string[]> there = p.Book != null ? ReadTable(p.Book) : p.WasOpen && p.Path != null && File.Exists(p.Path) ? Xlsx.Read(p.Path) : null;
            if (there == null || Project.Same(there, p.Agreed)) return true;
            if (p.WindowChanged && !Project.Same(there, p.Rows))
            {
                DialogResult keep = MessageBox.Show(p.Name + " changed both in Excel and in RebarX.\n\nYes: keep what is in Excel.\nNo: keep what is in RebarX.", Title, MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
                TestLog.Write("both-changed", new { p.Name, keep = keep.ToString() });
                if (keep == DialogResult.Cancel) return false;
                if (keep == DialogResult.No) { p.Agreed = there; return true; }
            }
            p.Rows = there; p.Agreed = Project.Copy(there);
            return true;
        }

        private void CheckOpen(Project p)
        {
            if (p.Book == null) return;
            foreach (Excel.Workbook book in _excel.Workbooks) if (IsSame(book, p.Book)) return;
            p.Book = null;
            TestLog.Write("workbook-closed", p.Name);
        }

        private static bool IsSame(object a, object b)
        {
            IntPtr x = Marshal.GetIUnknownForObject(a), y = Marshal.GetIUnknownForObject(b);
            Marshal.Release(x); Marshal.Release(y);
            return x == y;
        }

        // ---- the window's messages
        public void Message(ShellForm window, Dictionary<string, object> m)
        {
            switch ((string)m["t"])
            {
                case "ready": SendProjects(); break;
                case "usable":
                    TestLog.Write("usable", new { ms = _pressed == 0 ? -1 : TestLog.Now - _pressed, rows = m["rows"] });
                    _pressed = 0;
                    if (Form.ActiveForm == window) window.TakeKeyboard();
                    break;
                case "rows":
                    Project p = Find(m);
                    if (p != null) p.Rows = ((System.Collections.ArrayList)m["rows"]).Cast<System.Collections.ArrayList>().Select(r => r.Cast<string>().ToArray()).ToList();
                    break;
                case "state":
                    _last = m; _mode = (string)m["mode"];
                    _pending = _mode == "ready" ? null : m;
                    break;
                case "command": Command((string)m["name"], Find(m)); break;
            }
            Publish((string)m["t"]);
        }

        private Project Find(Dictionary<string, object> m) => _projects.FirstOrDefault(p => p.Id == (string)m["project"]);

        private void Command(string name, Project p)
        {
            TestLog.Write("command", new { name, project = p?.Name });
            if (p == null) return;
            switch (name)
            {
                case "select": _active = p; break;
                case "new": New(); SendProjects(); break;
                case "save": if (Save(p)) SendLabels(); break;
                case "excel": OpenInExcel(p); break;
            }
        }

        private void SendProjects()
        {
            if (_window == null || !_window.PageReady) return;
            _window.Send(new { t = "projects", stamp = TestLog.Now, active = _active.Id, pending = _pending, projects = _projects.Select(p => new { id = p.Id, name = p.Name, path = p.Path, open = p.Book != null, closed = p.WasOpen && p.Book == null, rows = p.Rows }) });
        }

        private void SendLabels() => _window?.Send(new { t = "labels", projects = _projects.Select(p => new { id = p.Id, name = p.Name, path = p.Path, open = p.Book != null, closed = p.WasOpen && p.Book == null }) });

        /// <summary>Into the open workbook when there is one; otherwise RebarX writes the file itself, without Excel.</summary>
        private bool Save(Project p)
        {
            CheckOpen(p);
            if (p.Book != null) { WriteTable(p); if (p.Book.Path.Length > 0) { p.Book.Save(); return true; } return false; }
            if (p.Path == null)
            {
                using (var ask = new SaveFileDialog { Filter = "Excel workbook (*.xlsx)|*.xlsx", FileName = p.Name + ".xlsx", Title = "Save " + p.Name })
                {
                    if (ask.ShowDialog(_window) != DialogResult.OK) return false;
                    p.Path = ask.FileName; p.Name = Path.GetFileName(p.Path);
                }
            }
            Xlsx.Write(p.Path, p.Rows);
            p.Agreed = Project.Copy(p.Rows);
            return true;
        }

        // ---- the window's button: the window to Excel
        private void OpenInExcel(Project p)
        {
            CheckOpen(p);
            if (p.Book == null)
            {
                if (!Save(p)) return;
                p.Book = _excel.Workbooks.Open(p.Path);
                p.WasOpen = true;
            }
            else WriteTable(p);
            RestoreExcel();
            p.Book.Activate();
            Table(p.Book).Range.Worksheet.Activate();
            var front = (IntPtr)_excel.ActiveWindow.Hwnd;
            Native.SetForegroundWindow(front);
            _window.Hide();
            // Hiding a window makes Windows choose the next one, so Excel is named again.
            Native.SetForegroundWindow(front);
            Publish("excel");
        }

        private static Excel.ListObject Table(Excel.Workbook book)
        {
            foreach (object sheet in book.Worksheets)
                foreach (Excel.ListObject table in ((Excel.Worksheet)sheet).ListObjects)
                    if (table.Name == Xlsx.Table) return table;
            return null;
        }

        private static List<string[]> ReadTable(Excel.Workbook book)
        {
            Excel.ListObject table = Table(book);
            if (table?.DataBodyRange == null) return new List<string[]>();
            var cells = (object[,])table.DataBodyRange.Value2;
            return Xlsx.Trim(Enumerable.Range(1, cells.GetLength(0)).Select(r => Enumerable.Range(1, Xlsx.Columns.Length).Select(c => Xlsx.Text(cells[r, c])).ToArray()).ToList());
        }

        private static void WriteTable(Project p)
        {
            if (!p.WindowChanged) return;
            Excel.ListObject table = Table(p.Book);
            int rows = Math.Max(1, p.Rows.Count), had = table.ListRows.Count;
            Excel.Range head = table.HeaderRowRange;
            if (had > rows) table.DataBodyRange.Offset[rows, 0].Resize[had - rows].ClearContents();
            if (had != rows) table.Resize(head.Resize[rows + 1]);
            Excel.Range body = head.Offset[1, 0].Resize[rows];
            var cells = new object[rows, Xlsx.Columns.Length];
            for (int r = 0; r < p.Rows.Count; r++)
                for (int c = 0; c < Xlsx.Columns.Length; c++)
                {
                    string v = p.Rows[r][c];
                    cells[r, c] = v.Length == 0 ? null : Xlsx.Numbers[c] && Xlsx.Number(v, out double d) ? (object)d : v;
                }
            for (int c = 0; c < Xlsx.Columns.Length; c++) if (!Xlsx.Numbers[c]) ((Excel.Range)body.Columns[c + 1]).NumberFormat = "@";
            body.Value2 = cells;
            p.Agreed = Project.Copy(p.Rows);
        }

        // ---- Excel's windows. Minimized, never hidden, so a crash cannot leave an Excel that nobody can see.
        private void MinimizeExcel()
        {
            foreach (Excel.Window w in _excel.Windows)
            {
                var handle = (IntPtr)w.Hwnd;
                if (!w.Visible || Native.IsIconic(handle)) continue;
                Native.ShowWindow(handle, Native.ShowMinNoActive);
                if (!_minimized.Contains(handle)) _minimized.Add(handle);
            }
        }

        private void RestoreExcel()
        {
            var shown = _minimized; _minimized = new List<IntPtr>();
            foreach (IntPtr w in shown) if (Native.IsWindow(w) && Native.IsIconic(w)) Native.ShowWindow(w, Native.Restore);
        }

        // ---- endings
        public bool Closing(ShellForm window)
        {
            foreach (Project p in _projects.Where(x => x.WindowChanged).ToList())
            {
                DialogResult save = MessageBox.Show(window, "Save the changes to " + p.Name + "?", Title, MessageBoxButtons.YesNoCancel, MessageBoxIcon.Warning);
                TestLog.Write("asked-on-close", new { p.Name, save = save.ToString() });
                if (save == DialogResult.Cancel || save == DialogResult.Yes && !Save(p)) return false;
            }
            return true;
        }

        public void Closed()
        {
            _window = null; _projects.Clear(); _active = null; _pending = null;
            RestoreExcel();
            try { if (_excel.ActiveWindow != null) Native.SetForegroundWindow((IntPtr)_excel.ActiveWindow.Hwnd); } catch (COMException) { }
            Publish("closed");
        }

        public void PageStopped(string kind)
        {
            RestoreExcel();
            _window?.Activate();
            Publish("page-stopped");
        }

        private void BeforeClose(Excel.Workbook book, ref bool cancel)
        {
            Project p = _projects.FirstOrDefault(x => x.Book != null && IsSame(x.Book, book));
            TestLog.Write("before-close", new { book = book.Name, project = p?.Name, changed = p?.WindowChanged });
            if (p == null) return;
            if (p.WindowChanged)
            {
                DialogResult put = MessageBox.Show("RebarX has changes to " + p.Name + " that are not in the workbook yet.\n\nPut them in the workbook before it closes?", Title, MessageBoxButtons.YesNoCancel, MessageBoxIcon.Warning);
                TestLog.Write("asked-on-workbook-close", put.ToString());
                if (put == DialogResult.Cancel) { cancel = true; return; }
                if (put == DialogResult.Yes) WriteTable(p);
            }
            // Excel may still ask to save and be told Cancel, so look again after it has decided.
            var later = new Timer { Interval = 300, Enabled = true };
            later.Tick += (s, e) =>
            {
                try { CheckOpen(p); } catch (COMException) { return; }
                later.Dispose();
                if (_window == null) return;
                SendLabels(); Publish("workbook-closed");
            };
        }

        internal void ExcelIsQuitting()
        {
            foreach (Project p in _projects.Where(x => x.WindowChanged && x.Rows.Count > 0).ToList())
            {
                p.Book = null;
                DialogResult save = MessageBox.Show("Excel is closing. Save the RebarX changes to " + p.Name + "?", Title, MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                TestLog.Write("asked-on-quit", new { p.Name, save = save.ToString() });
                if (save == DialogResult.Yes) Save(p);
                p.Agreed = Project.Copy(p.Rows);
            }
            _window?.Dispose();
            _window = null;
        }

        // ---- what the driver reads
        private void Publish(string why)
        {
            Rectangle page = _window == null || _window.IsDisposed ? Rectangle.Empty : _window.RectangleToScreen(_window.ClientRectangle);
            TestLog.State(new
            {
                why, window = _window == null ? 0 : _window.Handle.ToInt64(), visible = _window?.Visible ?? false, x = page.X, y = page.Y, width = page.Width, height = page.Height,
                focused = _window?.PageFocused ?? false, rects = _window?.Rects, grid = _last, active = _active?.Id,
                projects = _projects.Select(p => new { id = p.Id, name = p.Name, path = p.Path, open = p.Book != null, closed = p.WasOpen && p.Book == null, changed = p.WindowChanged, rows = p.Rows }),
            });
        }
    }
}
