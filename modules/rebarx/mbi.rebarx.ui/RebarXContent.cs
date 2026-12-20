using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.validation;
using mbi.platform.window;
using mbi.rebarx.core;
using mbi.window.core;

namespace mbi.rebarx.ui
{
    /// <summary>
    /// RebarX's window content, R4 step 1 of plan #310: the tree and a read view of each input table. The seven tables are
    /// read once, when the window opens (UI thread). With none of them in the workbook the window shows the concept's first
    /// open, "No RebarX element in this workbook" (v26); choosing an element and recognising a workbook come with step 2.
    /// With any of them it shows RebarX › Piles › Pile types · Cage · Piles · Pile caps · Settings (the concept's order,
    /// Pile caps after #788, Settings last as v22 has it). Cage holds the three zone tables whole, every type's zones, one
    /// under the other (the owner's choice over v26's per-type switch, which a later step adds as a filter of these tables: #310 -7881533718).
    /// The values the reading derives show in italics (step 1b, #986): each zone's From and To, and a type's blank Cover and
    /// Pile count (<see cref="PileDerivations"/>). A page's
    /// tables are made when the shell asks for its body, never at <see cref="IShellContentFactory.Create"/>, when the window
    /// has no view yet (#975). The window disposes the tables it made, so the content holds nothing to dispose.
    /// </summary>
    internal sealed class RebarXContent : IShellContent
    {
        internal const string GroupId = "rebarx";
        internal const string ElementId = "pile";
        internal const string NoElementPage = "no-element";
        internal const string PileTypesPage = "pile-types";
        internal const string CagePage = "cage";
        internal const string PilesPage = "piles";
        internal const string PileCapsPage = "pile-caps";
        internal const string SettingsPage = "settings";

        /// <summary>The first open's words, the concept's (v26).</summary>
        internal const string NoElementText = "No RebarX element in this workbook";

        /// <summary>
        /// The first open's tree, RebarX › This workbook › Start: the owner's words (#310 -7881554240), until #296 writes the
        /// window's words.
        /// </summary>
        internal const string NoElementTitle = "This workbook";

        internal const string NoElementPageTitle = "Start";

        // Each page's tables, in the order the page shows them, with the heading each has when a page holds more than one.
        private static readonly IReadOnlyDictionary<string, IReadOnlyList<(TableSchema Schema, string Caption)>> PageTables =
            new Dictionary<string, IReadOnlyList<(TableSchema, string)>>(StringComparer.Ordinal)
            {
                [PileTypesPage] = new[] { (RebarXTables.PileTypes, (string)null) },
                [CagePage] = new[]
                {
                    (RebarXTables.LongitudinalZones, "Longitudinal"),
                    (RebarXTables.SpiralZones, "Spiral"),
                    (RebarXTables.RingZones, "Rings"),
                },
                [PilesPage] = new[] { (RebarXTables.Piles, (string)null) },
                [PileCapsPage] = new[] { (RebarXTables.PileCaps, (string)null) },
                [SettingsPage] = new[] { (RebarXTables.Settings, (string)null) },
            };

        private readonly IShellContext _context;
        private readonly IReadOnlyDictionary<TableSchema, ReadResult> _reads;

        /// <summary>
        /// Reads RebarX's seven tables through <paramref name="reader"/>; a null reader (a host without one) finds none.
        /// <paramref name="context"/> makes the pages' tables, and is null only where no window is (tests).
        /// </summary>
        internal RebarXContent(IShellContext context, ITableReader reader)
        {
            _context = context;
            var reads = new Dictionary<TableSchema, ReadResult>();
            // Synchronous COM on the press's path (profile §2, #56): bounded at seven tables, each one header, one body and one
            // formula read of its ListObject (ITableReader); Excel in edit mode answers Busy at once instead of waiting (#963).
            foreach (TableSchema schema in RebarXTables.All)
            {
                ReadResult read = reader?.Read(schema) ?? ReadResult.Fail(WriteOutcome.Missing, null);
                // Why a table was not read goes to the log: the page says only that it was not (#987's gate, SHOULD-1).
                if (!read.Found && read.Outcome != WriteOutcome.Missing)
                    context?.Log?.Warning("RebarX could not read " + schema.DefaultName + " (" + read.Outcome + "): " + (read.Detail ?? "no detail"));
                reads[schema] = read;
            }
            _reads = reads;
            // Only a workbook that holds none of them is without a RebarX element: a table Excel would not give now (a cell
            // being edited, say) still opens the tree, whose page says so.
            Content = reads.Values.All(r => r.Outcome == WriteOutcome.Missing) ? NoElement() : Tree();
        }

        public WindowContent Content { get; }

        /// <summary>
        /// The page's tables, read: one fills the page; Cage's three share it, each under its heading. A table the workbook
        /// does not hold, or that could not be read, shows its headers and says so under them. Null for a page with no tables.
        /// </summary>
        public Control CreatePageBody(string pageId)
        {
            IReadOnlyList<(TableSchema Schema, string Caption)> tables;
            if (pageId == null || !PageTables.TryGetValue(pageId, out tables)) return null;
            if (tables.Count == 1) return View(tables[0].Schema, tables[0].Caption);

            // Each table as high as its rows (the owner's fix, #310 -7881554240), one under the other; the page scrolls when
            // they are higher than it.
            var stack = new TableLayoutPanel
            {
                Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 1, RowCount = tables.Count, Margin = Padding.Empty,
            };
            stack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            for (int i = 0; i < tables.Count; i++)
            {
                stack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                TableView view = View(tables[i].Schema, tables[i].Caption);
                // Sized by its own preferred height (its rows), and as wide as the page: a docked table would keep its size.
                view.Dock = DockStyle.None;
                view.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top;
                view.AutoSize = true;
                view.AutoSizeMode = AutoSizeMode.GrowAndShrink;
                view.Margin = Padding.Empty;
                stack.Controls.Add(view, 0, i);
            }
            var page = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
            page.Controls.Add(stack);
            return page;
        }

        public Control CreateTabBody(string tabId) => null;

        // RebarX's checks come with R4's later steps.
        public Task<FindingSet> ValidateAsync(WorkbookSnapshot snapshot, CancellationToken cancellation) => Task.FromResult(FindingSet.Empty);

        public void Dispose()
        {
        }

        /// <summary>
        /// Why a table shows no rows: the words under its headers when the read found no table. The window reads once, and
        /// pressing RebarX again only brings it forward, so a refused read says how to read again (re-reading comes with
        /// step 2's Recognize, #992).
        /// </summary>
        internal static string Unread(TableSchema schema, ReadResult read) =>
            read.Outcome == WriteOutcome.Missing
                ? "The table " + schema.DefaultName + " is not in this workbook."
                : "The table " + schema.DefaultName + " could not be read (" + read.Outcome + "). Close RebarX's window and open it again to read it again.";

        private TableView View(TableSchema schema, string caption)
        {
            if (_context == null) throw new InvalidOperationException("RebarX makes its tables only in a window.");
            TableView view = _context.CreateTable(schema);
            view.Dock = DockStyle.Fill;
            if (caption != null) view.Caption = caption;
            Derive(view, schema);
            ReadResult read = _reads[schema];
            if (read.Found) view.Bind(read.Snapshot);
            else view.SetEmpty(Unread(schema, read), null, null);
            return view;
        }

        /// <summary>
        /// The values a table shows in italics (#986, <see cref="PileDerivations"/>): Cage's zone tables their From and To,
        /// and Pile types a blank Cover's and Pile count's, from the Settings and Piles this window read.
        /// </summary>
        private void Derive(TableView view, TableSchema schema)
        {
            if (schema == RebarXTables.LongitudinalZones || schema == RebarXTables.SpiralZones || schema == RebarXTables.RingZones)
            {
                foreach (DerivedColumn column in PileDerivations.FromTo(schema.TableId)) view.AddDerived(column);
            }
            else if (schema == RebarXTables.PileTypes)
            {
                ReadResult settings = _reads[RebarXTables.Settings], piles = _reads[RebarXTables.Piles];
                RowSnapshot settingsRow = settings.Found ? settings.Snapshot.Rows.FirstOrDefault() : null;
                CellValue cover = settingsRow == null ? CellValue.Empty : settingsRow[RebarXTables.HeaderOf(PileTables.Settings, PileTables.Cover)];
                IReadOnlyList<Func<string, CellValue>> pileCells = PileDerivations.Cells(PileTables.Piles,
                    piles.Found ? piles.Snapshot.Rows : (IEnumerable<RowSnapshot>)new RowSnapshot[0]);
                foreach (BlankFallback fallback in PileDerivations.TypeFallbacks(cover, pileCells)) view.SetFallback(fallback);
            }
        }

        private WindowContent Tree()
        {
            var pages = new[]
            {
                Page(PileTypesPage),
                Page(CagePage, "Cage"),
                Page(PilesPage),
                Page(PileCapsPage),
                Page(SettingsPage),
            };
            return new WindowContent(new[]
            {
                new PageGroup(GroupId, "RebarX", PageGroupKind.Module, new[] { new PageElement(ElementId, "Piles", pages) }),
            });
        }

        // A page of one table counts its rows in the tree; Cage's zones and Settings' one row are not counted. A page of one
        // table is named as its sheet is, by the table's name in words ("PileTypes" reads "Pile types", RebarXTables.Words).
        private WindowPage Page(string id, string title = null)
        {
            IReadOnlyList<(TableSchema Schema, string Caption)> tables = PageTables[id];
            var page = new WindowPage(id, title ?? RebarXTables.Words(tables[0].Schema.TableId));
            if (tables.Count == 1 && id != SettingsPage)
            {
                ReadResult read = _reads[tables[0].Schema];
                if (read.Found) page.Count = read.Snapshot.Rows.Count;
            }
            return page;
        }

        private static WindowContent NoElement()
        {
            var page = new WindowPage(NoElementPage, NoElementPageTitle, emptyText: NoElementText);
            return new WindowContent(new[]
            {
                new PageGroup(GroupId, "RebarX", PageGroupKind.Module, new[] { new PageElement(ElementId, NoElementTitle, new[] { page }) }),
            });
        }
    }
}
