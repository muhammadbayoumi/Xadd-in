using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.drawing;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.modules;
using mbi.rebarx.ui.results;

namespace mbi.rebarx.ui
{
    /// <summary>
    /// The tables as RebarX's inputs: whether what was read can be used, and what a calculation and a drawing are made of. No workbook is named
    /// here: a press that writes to one is <c>RebarXCalculate</c>'s.
    /// </summary>
    internal static class RebarXInputs
    {
        /// <summary>
        /// Whether the reads can be used as RebarX's inputs: each table was read or is missing from the workbook. A table Excel
        /// refused (Busy, Locked, Failed) stops them, since the core would read it as one the workbook lacks. Calculate asks it
        /// of the pile tables (<see cref="BbsReads"/>), the Drawing tab (<c>RebarXDrawingTab</c>) of every table read.
        /// </summary>
        internal static bool Usable(IReadOnlyDictionary<TableSchema, ReadResult> reads) =>
            reads.Values.All(read => read.Found || read.Outcome == WriteOutcome.Missing);

        /// <summary>
        /// The tables that were read, as one snapshot of the workbook: a table not found, whether missing or refused, is left
        /// out. Calculate's input and the Drawing tab's are this one snapshot.
        /// </summary>
        internal static WorkbookSnapshot SnapshotOf(IReadOnlyDictionary<TableSchema, ReadResult> reads, long version, IContentHasher hasher) =>
            new WorkbookSnapshot(reads.Values.Where(read => read.Found).Select(read => read.Snapshot), version, hasher);

        /// <summary>
        /// The reads of the seven pile tables alone (<see cref="RebarXTables.BbsTables"/>), the BBS's inputs: a table
        /// <paramref name="reads"/> lacks stays out.
        /// </summary>
        internal static IReadOnlyDictionary<TableSchema, ReadResult> BbsReads(IReadOnlyDictionary<TableSchema, ReadResult> reads) =>
            RebarXTables.BbsTables.Where(reads.ContainsKey).ToDictionary(schema => schema, schema => reads[schema]);

        /// <summary>
        /// The bar bending schedule of the pile tables, as the sheets to write: what a press here writes to a workbook, and what an open
        /// project keeps (<c>RebarXProject.Calculate</c>).
        /// </summary>
        /// <param name="size">The project drawing paper for schedule references.</param>
        /// <param name="piles">The pile tables read, as one snapshot (<see cref="BbsReads"/>, <see cref="SnapshotOf"/>).</param>
        /// <param name="calculated">When, for the stamp.</param>
        /// <param name="name">The workbook's or the project's name, for the stamp.</param>
        /// <param name="reads">All tables, including the form's title and revision.</param>
        /// <param name="hasher">The host's snapshot hasher.</param>
        /// <param name="current">The project's shared read of these tables, when available.</param>
        internal static ResultSheetSet SheetsOf(SheetSize size, WorkbookSnapshot piles, DateTimeOffset calculated, string name,
            IReadOnlyDictionary<TableSchema, ReadResult> reads, IContentHasher hasher, RebarXRead current = null)
        {
            var bbs = BbsSchedule.Of(PileInput.Read(piles));
            if (Refused(reads).Any()) return RebarXBbs.Of(bbs, calculated, name);
            var read = current ?? RebarXRead.Of(reads, hasher);
            return RebarXBbs.Of(bbs, calculated, name, Forms(size, read, read.Schedule.Types));
        }

        internal static PrintedSheet[] Forms(SheetSize size, RebarXRead read, IEnumerable<mbi.rebarx.core.PileTypeSchedule> types)
        {
            var title = RebarXSheets.TitleOf(read.Input);
            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            return types.Where(type => type.Bars.Count > 0).Select(type =>
                BarScheduleSheet.Of(BarScheduleSheet.NameOf(type.Mark, used), BarScheduleForm.Of(type,
                    read.Schedule.Preferences, title, read.Input.Revisions, read.Numbers(size)[type.Mark]?.Schedule, read.Input.Issues))).ToArray();
        }

        internal static IEnumerable<string> Refused(IReadOnlyDictionary<TableSchema, ReadResult> reads) =>
            new[] { RebarXTables.Parties, RebarXTables.Revisions }
                .Where(t => reads.TryGetValue(t, out var read) && !read.Found && read.Outcome != WriteOutcome.Missing)
                .Select(t => t == RebarXTables.Parties ? "Parties" : "Revisions");
    }
}
