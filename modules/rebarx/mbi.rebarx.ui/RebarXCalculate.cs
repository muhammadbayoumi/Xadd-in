using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.modules;
using mbi.rebarx.ui.results;

namespace mbi.rebarx.ui
{
    /// <summary>
    /// RebarX's Calculate (plan #310, part R4 step 2b; #1095): the press that builds the bar bending schedule from the seven
    /// pile tables as they were read (<see cref="RebarXTables.BbsTables"/>) and writes the sheet "RebarX BBS" through the
    /// host's <see cref="IResultSheets"/> (#638). It is an item of the window's status line, where the owner chose it ("In the status bar", #310 -7749859719):
    /// <see cref="RebarXContent"/> puts it there, asks whether it can run and presses it. All of it runs on the window's
    /// thread, as the write does (<see cref="IResultSheets.Write"/>).
    /// <para>
    /// It keeps one thing between presses, the fingerprint of the inputs whose BBS was written last (<see cref="LastWritten"/>).
    /// The item's words follow it: <see cref="WrittenText"/> while the tables read still give that fingerprint, and
    /// <see cref="InputsChangedText"/> otherwise. The stamp of a sheet written before this window opened is not read back, so
    /// at an open the item always says the inputs changed.
    /// </para>
    /// </summary>
    internal sealed class RebarXCalculate
    {
        /// <summary>
        /// What the item says while the tables read are not those whose BBS was written last: the owner's words (#526
        /// -7750097586). A middle dot (U+00B7) stands between two spaces.
        /// </summary>
        public const string InputsChangedText = "Calculate \u00B7 inputs changed";

        /// <summary>What the item says once its press wrote the sheet: the owner's words (#306 -7796198447, question 8).</summary>
        public const string WrittenText = "RebarX BBS written";

        /// <summary>
        /// The title of the dialog after a press that wrote nothing: "<paramref name="moduleName"/> couldn't write the results",
        /// shaped as <see cref="ResultSheetsCopy.CutOffTitle"/>. The owner chose one dialog for every such ending ("One dialog
        /// (Recommended)", 2026-12-20, #1095).
        /// </summary>
        public static string WriteFailedTitle(string moduleName) => moduleName + " couldn't write the results";

        /// <summary>
        /// The body of that dialog: nothing was written, and the reason is in the Log Viewer, the product's name for it
        /// (<c>DrawingCanvas.FailureLink</c>). The owner's choice of 2026-12-20 on #1095; a reason of its own for each ending
        /// waits for #296.
        /// </summary>
        public static readonly string WriteFailedBody =
            "Nothing was written to the sheet '" + RebarXBbs.SheetName + "'. The reason is in the Log Viewer.";

        private readonly IResultSheets _sheets;
        private readonly IContentHasher _hasher;
        private readonly WorkbookRef _workbook;
        private readonly Func<DateTimeOffset> _clock;
        // The count of the snapshots this instance made, so a newer one is told from an older (WorkbookSnapshot.Version).
        private long _version;

        /// <summary>
        /// Makes Calculate for one window. <paramref name="sheets"/>, <paramref name="hasher"/> and <paramref name="workbook"/>
        /// are the host's services and the press's workbook, each null where there is none: Calculate then cannot run
        /// (<see cref="CanRun"/>). <paramref name="clock"/> gives the moment of a write, from the module's layer since the core
        /// has none; it is never null.
        /// </summary>
        internal RebarXCalculate(IResultSheets sheets, IContentHasher hasher, WorkbookRef workbook, Func<DateTimeOffset> clock)
        {
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _sheets = sheets;
            _hasher = hasher;
            _workbook = workbook;
        }

        /// <summary>
        /// The fingerprint of the inputs whose BBS was written last: null until a write is written. A press that writes
        /// nothing keeps what it was (<see cref="Run"/>).
        /// </summary>
        internal string LastWritten { get; private set; }

        /// <summary>
        /// Whether a press can run: the host gives its result sheets and its hasher, the press gives a workbook, and each of
        /// the seven pile tables (<see cref="RebarXTables.BbsTables"/>) was read or is missing from the workbook. A table Excel
        /// refused (Busy, Locked, Failed) stops the press: the core would read it as one the workbook lacks, and the sheet would
        /// be written of half the inputs. The sheet's blocks' tables, which the BBS never reads, do not stop it.
        /// </summary>
        internal bool CanRun(IReadOnlyDictionary<TableSchema, ReadResult> reads) =>
            _sheets != null && _hasher != null && _workbook != null && Usable(BbsReads(reads));

        /// <summary>
        /// Whether the reads can be used as RebarX's inputs: each table was read or is missing from the workbook. A table Excel
        /// refused (Busy, Locked, Failed) stops them, since the core would read it as one the workbook lacks. Calculate asks it
        /// of the pile tables (<see cref="BbsReads"/>), the Drawing tab (<see cref="RebarXDrawingTab"/>) of every table read.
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
        /// The fingerprint of the pile tables read, which the BBS sheet is stamped with as its input fingerprint: the found
        /// tables of <see cref="BbsReads"/> as one snapshot (<see cref="WorkbookSnapshot.Fingerprint"/>), so an edit to a sheet's
        /// block table leaves it unchanged. The same reads give the same fingerprint, call after call.
        /// </summary>
        internal string FingerprintOf(IReadOnlyDictionary<TableSchema, ReadResult> reads) => Snapshot(reads).Fingerprint;

        /// <summary>
        /// Calculates and writes: the BBS of the tables read (<see cref="BbsSchedule.Of(PileInput)"/>), as the set
        /// <see cref="RebarXBbs.Of(BbsSchedule, DateTimeOffset, string)"/> builds, through <see cref="IResultSheets.Write"/>,
        /// stamped with the reads' fingerprint and with no agreement, as a first press has none. A write that was written
        /// makes <see cref="LastWritten"/> the reads' fingerprint; every other ending leaves it.
        /// </summary>
        /// <exception cref="InvalidOperationException"><see cref="CanRun"/> is false for <paramref name="reads"/>.</exception>
        /// <remarks>
        /// An exception the host throws while it plans the write, before any sheet is touched, is not caught here
        /// (<see cref="IResultSheets.Write"/>): <see cref="RebarXContent"/> logs it and tells the user.
        /// </remarks>
        internal ResultSheetsWrite Run(IReadOnlyDictionary<TableSchema, ReadResult> reads)
        {
            // The window gates the press by CanRun. The rule holds here too, whoever calls.
            if (!CanRun(reads))
            {
                throw new InvalidOperationException(
                    "RebarX's Calculate runs only when the host writes result sheets and every table was read or is missing.");
            }
            WorkbookSnapshot snapshot = Snapshot(reads);
            ResultSheetSet set = SheetsOf(snapshot, _clock(), _workbook.DisplayName);
            ResultSheetsWrite write = _sheets.Write(_workbook, set, snapshot.Fingerprint, ResultSheetAgreements.None);
            if (write.Status == ResultSheetsWriteStatus.Written) LastWritten = snapshot.Fingerprint;
            return write;
        }

        /// <summary>
        /// The bar bending schedule of the pile tables, as the sheets to write: what a press here writes to a workbook, and what an open
        /// project keeps (<c>RebarXProject.Calculate</c>).
        /// </summary>
        /// <param name="piles">The pile tables read, as one snapshot (<see cref="BbsReads"/>, <see cref="SnapshotOf"/>).</param>
        /// <param name="calculated">When, for the stamp.</param>
        /// <param name="name">The workbook's or the project's name, for the stamp.</param>
        internal static ResultSheetSet SheetsOf(WorkbookSnapshot piles, DateTimeOffset calculated, string name) =>
            RebarXBbs.Of(BbsSchedule.Of(PileInput.Read(piles)), calculated, name);

        // The pile tables that were read, as one snapshot of the workbook, numbered by this instance's count.
        private WorkbookSnapshot Snapshot(IReadOnlyDictionary<TableSchema, ReadResult> reads) =>
            SnapshotOf(BbsReads(reads), ++_version, _hasher);
    }
}
