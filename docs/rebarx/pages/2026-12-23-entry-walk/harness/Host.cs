using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using mbi.gallery;
using mbi.platform;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.modules;
using mbi.platform.validation;
using mbi.platform.window;
using mbi.rebarx.ui;
using mbi.window.core;
using mbiXaddin.PlatformBridge;
using Oxygen.Tokens;

namespace mbi.entrywalk
{
    /// <summary>RebarX in the shipped ShellWindow, with the services the add-in gives it, over tables in memory.</summary>
    internal sealed class Host : IDisposable
    {
        public static readonly WorkbookRef Book = new WorkbookRef("wb-1", "Case.xlsx");
        public readonly InMemoryTableStore Tables = new InMemoryTableStore(TableEditorSamples.Hasher.Instance);
        public Form Owner;
        public ShellWindow Window;
        public WindowView View;
        public RebarXContent Content;
        public Context Ctx;
        public Driver D;
        public readonly List<string> Messages = new List<string>();
        private Action<string> _changed;

        public Host(int width = 1100, int height = 640)
        {
            Owner = new Form { ShowInTaskbar = false, Text = "stand-in for Excel" };
            using (DpiContext.Enter(DpiAwareness.PerMonitorV2, NativeDpiApi.Instance))
            {
                Window = new ShellWindow(NativeShellWindowApi.Instance, Owner.Handle, WindowSizes.MinimumWidth, WindowSizes.MinimumHeight);
                IntPtr unused = Window.Handle;
                View = new WindowView(Window, WindowTheme.From(PackRegistry.ClayLight), NativeWindowFrameApi.Instance, NativeControlThemeApi.Instance);
                Ctx = new Context(this);
                bool notice = true;
                Content = new RebarXContent(Ctx, Tables, new Sheets(this), TableEditorSamples.Hasher.Instance, Book, null, new Creation(this), new Store(this),
                                            () => { bool n = notice; notice = false; return n; });
                ShellViews.Mount(Window, View, Content.Content, Content, new ShellViewInfo("RebarX", null, "Case.xlsx", null));
                int dpi = Window.DeviceDpi;
                Window.ClientSize = new System.Drawing.Size(width * dpi / 96, height * dpi / 96);
                Owner.Show();
                Window.ShowOwned();
            }
            Window.Deactivate += (s, e) => Console.WriteLine("  .. window deactivated: " + string.Join(" < ", new System.Diagnostics.StackTrace().GetFrames().Select(f => f.GetMethod().DeclaringType?.Name + "." + f.GetMethod().Name).Where(n => !n.StartsWith("Native") && !n.Contains("WndProc") && !n.Contains("OnMessage")).Skip(1).Take(40)));
            D = new Driver(Window);
            D.Settle(400);
        }

        public void Dispose() { View.Dispose(); Content.Dispose(); Window.Dispose(); Owner.Dispose(); }

        public IEnumerable<Control> All(Control root = null)
        {
            foreach (Control c in (root ?? Window).Controls) { yield return c; foreach (Control k in All(c)) yield return k; }
        }
        public Control Named(string text, bool only = true) => All().First(c => c.Visible && c.Text == text);
        public DataGridView Grid(string tableId) =>
            All().OfType<TableEditor>().First(e => e.Schema.TableId == tableId && Shown(e));
        public bool Shown(Control c) { return c.Visible && c.FindForm() == Window; }
        public TableView ViewOf(string tableId) => All().OfType<TableView>().First(v => All(v).OfType<TableEditor>().Any(e => e.Schema.TableId == tableId) && Shown(v));

        /// <summary>A click on the page's row in the sidebar's tree, as the user makes it.</summary>
        public void Go(string pageId)
        {
            TreeView tree = All().OfType<TreeView>().First();
            TreeNode n = tree.Nodes.Find(pageId, true).Single();
            D.ClickAt(tree, new System.Drawing.Point(n.Bounds.X + n.Bounds.Width / 2, n.Bounds.Y + n.Bounds.Height / 2));
            // Windows raises NodeMouseClick by the real pointer (GetMessagePos), which a posted click does not move: the click
            // takes the focus and selects the row, and Enter then opens it (PageTree). Counted as the one click a user makes.
            int o = D.OtherKeys, en = D.Enters;
            for (int i = 0; i < 30 && tree.SelectedNode != n; i++)
            {
                bool down = tree.SelectedNode == null;
                for (TreeNode k = tree.SelectedNode; k != null; k = k.NextVisibleNode) if (k == n) down = true;
                D.Press(down ? Keys.Down : Keys.Up);
            }
            D.Press(Keys.Enter); D.OtherKeys = o; D.Enters = en;
            if (tree.SelectedNode != n) D.Say("  !! page row not reached");
            D.Settle(300);
        }

        public string Dump(string tableId)
        {
            TableSnapshot s = Tables.Read(RebarXTables.Find(tableId)).Snapshot;
            if (s == null) return tableId + ": missing";
            return tableId + " in the store: " + (s.Rows.Count == 0 ? "no rows" : string.Join(" ; ", s.Rows.Select(r => string.Join("|", RebarXTables.Find(tableId).Columns.Select(c => r[c.Header].ToString())))));
        }

        public IEnumerable<string> Marks()
        {
            foreach (DataGridView g in All().OfType<DataGridView>().Where(Shown))
                foreach (DataGridViewRow r in g.Rows)
                {
                    if (r.ErrorText.Length > 0) yield return "row mark " + (r.Index + 1) + ": " + r.ErrorText.Replace("\r\n", " / ");
                    foreach (DataGridViewCell c in r.Cells) if (c.ErrorText.Length > 0) yield return "cell mark " + (r.Index + 1) + "/" + g.Columns[c.ColumnIndex].Name + ": " + c.ErrorText.Replace("\r\n", " / ");
                }
        }

        /// <summary>Words on screen outside the grids: labels, buttons, banners, status items.</summary>
        public string Words() => string.Join(" | ", All().Where(c => Shown(c) && !(c is DataGridView) && !(c.Parent is DataGridView) && !string.IsNullOrWhiteSpace(c.Text) && c.Controls.Count == 0).Select(c => c.GetType().Name + ":" + c.Text.Replace("\r\n", " / ")).Distinct());

        internal void Echo(string tableId)
        {
            if (_changed == null) return;
            var t = new Timer { Interval = 150 };
            t.Tick += (s, e) => { t.Dispose(); _changed?.Invoke(tableId); };
            t.Start();
        }

        internal sealed class Context : IShellContext, IShellTabs, IShellValidation, IDialogs, IModuleLog
        {
            private readonly Host _h;
            private readonly IValidationScheduler _s;
            public Context(Host h) { _h = h; _s = new ValidationScheduler(e => h.Messages.Add("SCHEDULER " + e)); }
            public IWorkbookInfo Workbook => Book;
            public IShellDispatcher Dispatcher => _h.Window;
            public IDialogs Dialogs => this;
            public IModuleLog Log => this;
            public IValidationScheduler Scheduler => _s;
            public void Redraw() { if (_h.Window.Visible) using (DpiContext.Enter(DpiAwareness.PerMonitorV2, NativeDpiApi.Instance)) _h.View.Redraw(new ShellViewInfo("RebarX", null, "Case.xlsx", null)); }
            public void ShowTab(string tabId) { using (DpiContext.Enter(DpiAwareness.PerMonitorV2, NativeDpiApi.Instance)) _h.View.OpenTab(tabId); }
            public TableView CreateTable(TableSchema schema) => _h.View.CreateTable(schema);
            public mbi.platform.drawing.DrawingCanvas CreateCanvas(string caption) => _h.View.CreateCanvas(caption);
            private void Dialog(string kind, string t, string m) { _h.Messages.Add("DIALOG " + kind + ": " + t + " / " + m); _h.D?.Say("  DIALOG " + kind + ": " + t + " / " + m); }
            public void Inform(string t, string m) => Dialog("inform", t, m);
            public void Warn(string t, string m) => Dialog("warn", t, m);
            void IDialogs.Error(string t, string m) => Dialog("error", t, m);
            public void Success(string t, string m) => Dialog("success", t, m);
            public bool Confirm(string t, string m, string l) { Dialog("confirm", t, m); return true; }
            public bool Confirm(string t, string m, string l, ButtonEmphasis e) { Dialog("confirm", t, m); return true; }
            public string SaveFile(string t, string f, string x) { Dialog("save", t, f); return null; }
            public void Info(string m) { }
            public void Warning(string m) { _h.D?.Say("  LOG warning: " + m); }
            void IModuleLog.Error(string m, Exception e) { _h.D?.Say("  LOG error: " + m + " " + e); }
        }

        private sealed class Creation : IWorkbookTableCreation
        {
            private readonly Host _h;
            public Creation(Host h) { _h = h; }
            public TableCreationResult Create(WorkbookRef w, IReadOnlyList<TableSchema> schemas, IReadOnlyDictionary<string, IReadOnlyList<IReadOnlyDictionary<string, CellValue>>> rows)
            {
                foreach (TableSchema s in schemas)
                {
                    IReadOnlyList<IReadOnlyDictionary<string, CellValue>> start;
                    var body = rows != null && rows.TryGetValue(s.TableId, out start)
                        ? start.Select(r => (IReadOnlyList<CellValue>)s.Columns.Select(c => r.ContainsKey(c.Header) ? r[c.Header] : CellValue.Empty).ToArray()) : new CellValue[0][];
                    _h.Tables.Add(s.TableId, s.DefaultName, TableSheetLayout.HeaderRow, s.Columns.Select(c => c.Header).ToArray(), body);
                }
                return TableCreationResult.Created(schemas.Select(s => s.DefaultName), rows == null ? null : schemas.Where(s => rows.ContainsKey(s.TableId)).Select(s => s.DefaultName), null, null, null);
            }
        }

        private sealed class Store : IWorkbookTableStore, ITableStore
        {
            private readonly Host _h;
            public Store(Host h) { _h = h; }
            public ITableStore StoreFor(WorkbookRef w) => this;
            public IDisposable WatchChanges(WorkbookRef w, IReadOnlyList<TableSchema> s, Action<string> changed) { _h._changed = changed; return new Off(_h); }
            private sealed class Off : IDisposable { private readonly Host _h; public Off(Host h) { _h = h; } public void Dispose() => _h._changed = null; }
            public ReadResult Read(TableSchema s) => _h.Tables.Read(s);
            private WriteResult After(TableSchema s, WriteResult r) { _h.Echo(s.TableId); return r; }
            public WriteResult Write(TableSchema s, IReadOnlyList<CellWrite> w) => After(s, _h.Tables.Write(s, w));
            public WriteResult InsertRows(TableSchema s, int p, IReadOnlyList<IReadOnlyDictionary<string, CellValue>> r) => After(s, _h.Tables.InsertRows(s, p, r));
            public WriteResult DeleteRows(TableSchema s, IReadOnlyList<RowRef> r) => After(s, _h.Tables.DeleteRows(s, r));
        }

        private sealed class Sheets : IResultSheets
        {
            private readonly Host _h;
            public Sheets(Host h) { _h = h; }
            public ResultSheetsWrite Write(WorkbookRef w, ResultSheetSet set, string f, ResultSheetAgreements a)
            {
                foreach (ResultTable t in set.Sheets.SelectMany(s => s.Blocks).Select(b => b.Table).Where(t => t != null))
                    _h.D.Say("  SHEET table " + t.Name + ": " + string.Join(" ; ", t.Rows.Select(r => string.Join("|", r.Select(c => c.ToString())))));
                return ResultSheetsWrite.Written(new WrittenResultSheet[0]);
            }
        }
    }
}
