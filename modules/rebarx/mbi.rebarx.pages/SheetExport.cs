using System;
using mbi.rebarx.ui;

namespace mbi.rebarx.pages
{
    /// <summary>
    /// What a page may ask of the export of a pile type's sheets (#1969 phase 3, task 3.2c): whether it can act on the type a page
    /// shows, why it cannot, and to run. A window owns the export and answers: today's window and the web window ask where to save
    /// through the host's dialogs, write the files and show what went wrong, each in its own way. A page offers the export through
    /// this and never sees a file, a dialog or the CAD, so both windows write the same files.
    /// </summary>
    internal interface ISheetExport
    {
        /// <summary>
        /// Whether the export would write the type of <paramref name="mark"/>: all of its sheets together, sheet 2, the schedule
        /// and any sections and lists sheets. False where <paramref name="sheets"/> is null, as then no read is usable and the
        /// button is off with the window's own words (<see cref="WhyNot"/> gives none).
        /// </summary>
        /// <param name="sheets">What one read of the tables gives, the read the page shows; null where no read is usable.</param>
        /// <param name="mark">The pile type's mark; null where none is drawn.</param>
        bool Can(RebarXSheets sheets, string mark);

        /// <summary>
        /// Why the export is off for the type of <paramref name="mark"/>: that no pile type is drawn, or the reason of the first of
        /// its sheets that does not compose, as it writes them together or not at all. Null where <paramref name="sheets"/> is
        /// null, so it does not answer <see cref="Can"/>.
        /// </summary>
        /// <param name="sheets">What one read of the tables gives, the read the page shows; null where no read is usable.</param>
        /// <param name="mark">The pile type's mark; null where none is drawn.</param>
        string WhyNot(RebarXSheets sheets, string mark);

        /// <summary>
        /// Asks where to save, then writes the type's sheets there: the sheet 2 as a PDF, or as a DWG with a DXF beside it, with
        /// the type's other sheets each in its own file beside it, and the project's warnings page where there is anything to warn
        /// of. All of the files are written or none, and an earlier file is never lost. It reads no control and no window, and
        /// runs on the window's thread that asks (the owner's word on #1327).
        /// </summary>
        /// <param name="cad">True for a DWG with a DXF beside it; false for a PDF.</param>
        /// <param name="sheets">What one read of the tables gives, the read the page shows: its sheets are written and its warnings told.</param>
        /// <param name="mark">The pile type's mark.</param>
        /// <param name="projectName">
        /// The project's name where Settings gives none: the name of what the window opened, a workbook's without its ending. It is
        /// written as it is given, since a dot in it, as in "Pier 1.1", ends no name. Null for none.
        /// </param>
        /// <param name="alive">
        /// Asked after the dialog and before the first file: where it says no, nothing is written, as where the window is gone
        /// by then. Null is not asked.
        /// </param>
        /// <returns>
        /// The words of what was saved, for the window to show as it will, such as «Saved Bridge - P1 - Sheet 2.pdf and Bridge -
        /// Warnings.pdf (1 warning).»; null where nothing was written: a type with no sheet, a cancel, or a write that failed,
        /// whose error the export has shown itself.
        /// </returns>
        string Run(bool cad, RebarXSheets sheets, string mark, string projectName, Func<bool> alive);

        /// <summary>
        /// Runs <paramref name="action"/> once, <paramref name="milliseconds"/> from now, on the window's thread that asks: for
        /// what a window shows for a while after an export. What it returns stops it, and so the action where it has not run.
        /// </summary>
        /// <param name="milliseconds">How long before the action runs.</param>
        /// <param name="action">What runs once.</param>
        IDisposable After(int milliseconds, Action action);

        /// <summary>Exports the read, all types for a null mark. Cancel when the project or window closes.</summary>
        System.Threading.Tasks.Task<string> Folder(RebarXSheets sheets, string mark, string projectName, bool apart,
            Action<string> progress, System.Threading.CancellationToken stop);
    }

    /// <summary>
    /// The export's two buttons, «Export PDF ▾ Export CAD (DWG + DXF)» (#1191's core API; #1315): the split a page that opens
    /// with the Drawing tab gives as its export. A window builds the split of them, off where <see cref="ISheetExport.Can"/> says
    /// with <see cref="ISheetExport.WhyNot"/> as its reason, and asks the export in their press.
    /// </summary>
    internal static class SheetExport
    {
        internal const string PdfAction = "rebarx.export-pdf";
        internal const string PdfText = "Export PDF";
        internal const string CadAction = "rebarx.export-cad";
        internal const string CadText = "Export CAD (DWG + DXF)";
    }
}
