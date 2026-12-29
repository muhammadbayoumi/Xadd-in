using System;
using System.Collections.Generic;
using mbi.platform.editing;

namespace mbi.platform.projects
{
    /// <summary>
    /// The spreadsheet program that a host runs in, such as Excel for its add-in (#1956, sections 4.1 and 5). A window has it open a project's file, and
    /// reads and writes the cells of its open workbook. Every member is used, and every event raised, on the window's thread. What goes wrong is an
    /// answer, never an exception.
    /// </summary>
    public interface ISpreadsheet
    {
        /// <summary>Its name, for a sentence: "Excel".</summary>
        string Name { get; }

        /// <summary>The icon that stands for it in a window, by its name there, or null: then its name is written out.</summary>
        string Glyph { get; }

        /// <summary>
        /// The open workbook of a file, or null where it is not open. One workbook is one object as long as it is open. It is known while the program is
        /// busy too: a file that is open there is saved there, and a null lets the window write the file itself.
        /// </summary>
        IOpenBook Find(string path);

        /// <summary>The open workbooks, in the order they were first seen; one that was never saved has no path.</summary>
        /// <param name="isWhole">No while the program does not tell of all of them, or where one is: such a one is left out.</param>
        IReadOnlyList<IOpenBook> All(out bool isWhole);

        /// <summary>The workbook in front there, such as the one a button was pressed in; null where there is none, or while the program does not tell which, or where it is.</summary>
        IOpenBook Front();

        /// <summary>Opens a file there, or gives its workbook that is open already.</summary>
        BookOpening Open(string path);

        /// <summary>
        /// A workbook was saved, whoever asked for it, and its file is whole. Where that gave it another file, it has that path by now. Not raised for a save
        /// that failed.
        /// </summary>
        event Action<IOpenBook> Saved;

        /// <summary>A workbook was closed. The signal of a save before that came first.</summary>
        event Action<IOpenBook> Closed;
    }

    /// <summary>How opening a file in the spreadsheet program ended.</summary>
    public sealed class BookOpening
    {
        private BookOpening(IOpenBook book, string reason)
        {
            Book = book;
            Reason = reason;
        }

        /// <summary>The workbook is open.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="book"/> is null.</exception>
        public static BookOpening Of(IOpenBook book) => new BookOpening(book ?? throw new ArgumentNullException(nameof(book)), null);

        /// <summary>It could not be opened.</summary>
        /// <param name="reason">Why, in words for the user: "Excel can't open two files named Tower A.xlsx. Close the other one first."</param>
        /// <exception cref="ArgumentNullException"><paramref name="reason"/> is null.</exception>
        public static BookOpening Refused(string reason) => new BookOpening(null, reason ?? throw new ArgumentNullException(nameof(reason)));

        /// <summary>The workbook, or null.</summary>
        public IOpenBook Book { get; }

        /// <summary>Why there is none, in words for the user; or null.</summary>
        public string Reason { get; }
    }

    /// <summary>An open workbook of the spreadsheet program. Once it is closed, its calls answer <see cref="WriteOutcome.Missing"/>.</summary>
    public interface IOpenBook
    {
        /// <summary>Its file, with its whole path, or null while it was never saved.</summary>
        string Path { get; }

        /// <summary>The names of its tables, whoever they belong to; null while the program is busy. No cell is read for them.</summary>
        IReadOnlyCollection<string> TableNames { get; }

        /// <summary>Its tables.</summary>
        ITableStore Cells { get; }

        /// <summary>Reads the project's open questions that it holds (<see cref="ProjectFileContent.OpenQuestions"/>).</summary>
        /// <param name="questions">The questions, or null where it holds none. It says nothing where they could not be read.</param>
        WriteResult ReadQuestions(out string questions);

        /// <summary>Puts other questions in it, or none where they are null.</summary>
        WriteResult WriteQuestions(string questions);

        /// <summary>Puts the result sheets in it, in place of those that it has.</summary>
        /// <param name="results">The sheets, their stamp, and what is agreed to for them (<see cref="ProjectFileResults.Agreed"/>).</param>
        /// <returns>Why they are not in it, in words for the user; null where they are.</returns>
        string WriteResults(ProjectFileResults results);

        /// <summary>
        /// Whether <see cref="Save"/> would be tried by now. Where it would not, as with a read-only file, the answer is the one that it would give. Nothing in
        /// the workbook changes. The file can become read-only after this, so the save asks again.
        /// </summary>
        WriteResult CanSave();

        /// <summary>
        /// Saves it to its file, with everything that was changed in it. <see cref="ISpreadsheet.Saved"/> is raised before this ends. Where the
        /// program tells nothing, the answer is <see cref="WriteResult.WrittenUnseen"/>, and the file says what was saved.
        /// </summary>
        WriteResult Save();

        /// <summary>Brings its window to the front, showing the visible sheet that holds the requested table if available.</summary>
        /// <param name="tableName">The workbook table name, or null to keep the current sheet.</param>
        void Show(string tableName);
    }
}
