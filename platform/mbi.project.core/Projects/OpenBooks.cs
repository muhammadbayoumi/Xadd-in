using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;

namespace mbi.platform.projects
{
    /// <summary>
    /// What <see cref="OpenBooks{TBook}"/> asks of the spreadsheet program a host runs in. A workbook is the same object as long as it is open. Every member
    /// is called on the window's thread, and what the program refuses is an answer, never an exception.
    /// </summary>
    /// <typeparam name="TBook">The program's own workbook.</typeparam>
    public interface IBookSource<TBook> where TBook : class
    {
        /// <summary>The program's name, for a sentence: "Excel".</summary>
        string Name { get; }

        /// <summary>Its icon, as <see cref="ISpreadsheet.Glyph"/>.</summary>
        string Glyph { get; }

        /// <summary>The open workbooks; null while the program takes no call, as while a cell is edited.</summary>
        IReadOnlyList<TBook> All();

        /// <summary>The workbook in front; null where there is none, or while the program takes no call.</summary>
        TBook Active();

        /// <summary>A workbook's file as this computer has it. False while the program does not say.</summary>
        /// <param name="book">The workbook.</param>
        /// <param name="path">Its whole path; null where it was never saved, or where its place on this computer is not known.</param>
        /// <param name="name">Its name as the program shows it, with the ending where it has a file.</param>
        bool TryPathOf(TBook book, out string path, out string name);

        /// <summary>Whether a workbook was closed. False where the program does not say.</summary>
        bool IsClosed(TBook book);

        /// <summary>Opens a file; null with the reason, in words for the user, where it cannot.</summary>
        TBook Open(string path, out string reason);

        /// <summary>Whether a workbook is open there as read-only; null where the program does not say.</summary>
        bool? IsReadOnly(TBook book);

        /// <summary>Whether a file is marked read-only by now, whatever the program knew as it opened it; null where that cannot be seen.</summary>
        bool? IsFileReadOnly(string path);

        /// <summary>Has the program save a workbook. What came of it is what <see cref="OpenBooks{TBook}.AfterSave"/> is told before this ends.</summary>
        WriteResult Save(TBook book);

        /// <summary>The workbook as a window works with it.</summary>
        /// <param name="book">The workbook.</param>
        /// <param name="path">Gives its file, as <see cref="IOpenBook.Path"/>.</param>
        IOpenBook Of(TBook book, Func<string> path);
    }

    /// <summary>
    /// The open workbooks of a spreadsheet program (#1956, tasks 13 and 14): which file each one is, and when one was saved or closed. The host tells it what
    /// the program signals. It remembers what it knew, since a program that is busy says nothing, and a file that it has open is saved there all the same.
    /// </summary>
    /// <typeparam name="TBook">The program's own workbook.</typeparam>
    public sealed class OpenBooks<TBook> : ISpreadsheet where TBook : class
    {
        private readonly IBookSource<TBook> _source;
        private readonly List<Entry> _all = new List<Entry>();

        private sealed class Entry
        {
            internal TBook Book;
            internal IOpenBook Open;
            internal string Path, Name;

            // Whether the program told where it is the last time it was asked. Else its path is the one from before: it can have another file by now.
            internal bool IsPlaced;

            // The program began to close it. Whether it did is seen after that: the user can cancel it.
            internal bool IsClosing;

            // What the program said of the last save; null while it said nothing.
            internal bool? IsSaved;
        }

        /// <summary>Knows none yet.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="source"/> is null.</exception>
        public OpenBooks(IBookSource<TBook> source)
        {
            _source = source ?? throw new ArgumentNullException(nameof(source));
        }

        /// <inheritdoc/>
        public string Name => _source.Name;

        /// <inheritdoc/>
        public string Glyph => _source.Glyph;

        /// <inheritdoc/>
        public event Action<IOpenBook> Saved;

        /// <inheritdoc/>
        public event Action<IOpenBook> Closed;

        /// <inheritdoc/>
        public IOpenBook Find(string path)
        {
            if (path == null) throw new ArgumentNullException(nameof(path));
            Look();
            List<Entry> gone = Gone();
            IOpenBook book = _all.FirstOrDefault(e => e.Path != null && FilePaths.AreSame(e.Path, path))?.Open;
            Tell(gone);
            return book;
        }

        /// <inheritdoc/>
        public IReadOnlyList<IOpenBook> All(out bool isWhole)
        {
            bool isTold = Look();
            List<Entry> gone = Gone();
            isWhole = isTold && _all.All(e => e.IsPlaced);
            List<IOpenBook> all = _all.Where(e => e.IsPlaced).Select(e => e.Open).ToList();
            Tell(gone);
            return all;
        }

        /// <inheritdoc/>
        public IOpenBook Front()
        {
            TBook book = _source.Active();
            Entry entry = book == null ? null : Known(book);
            return entry != null && entry.IsPlaced ? entry.Open : null;
        }

        /// <inheritdoc/>
        public BookOpening Open(string path)
        {
            IOpenBook there = Find(path);
            if (there != null) return BookOpening.Of(there);
            string file = FilePaths.FileOf(path), two = Name + " can't open two files named " + file + ". Close the other one first.";
            bool HasItsName(Entry one) => string.Equals(one.Name, file, StringComparison.OrdinalIgnoreCase);
            if (_all.Any(e => e.Path != null && HasItsName(e))) return BookOpening.Refused(two);
            string reason;
            TBook book = _source.Open(path, out reason);
            if (book == null) return BookOpening.Refused(reason ?? Name + " could not open " + file + ".");

            // Excel raises no error where it gives another workbook of that name (measured 2026-12-28).
            Entry entry = Known(book);
            if (entry.Path != null && FilePaths.AreSame(entry.Path, path)) return BookOpening.Of(entry.Open);
            return BookOpening.Refused(entry.Path != null && HasItsName(entry) ? two : Name + " has " + file + " open from a place that is not known here. Open it from its folder.");
        }

        // Asks the program which are open. One that is busy says nothing, and what was known stands: no then.
        private bool Look()
        {
            IEnumerable<TBook> all = _source.All();
            foreach (TBook book in all ?? new TBook[0]) Known(book);
            return all != null;
        }

        private Entry Known(TBook book)
        {
            Entry entry = _all.FirstOrDefault(e => ReferenceEquals(e.Book, book));
            if (entry == null)
            {
                entry = new Entry { Book = book };
                Entry its = entry;
                entry.Open = _source.Of(book, () => its.Path);
                _all.Add(entry);
            }
            string path, name;
            entry.IsPlaced = _source.TryPathOf(book, out path, out name);
            if (!entry.IsPlaced) return entry;
            entry.Path = path;
            entry.Name = name;
            return entry;
        }

        /// <summary>The program opened a workbook, or brought one to the front. A close of it that had begun was cancelled then.</summary>
        public void Activated(TBook book)
        {
            if (book == null) throw new ArgumentNullException(nameof(book));
            Known(book).IsClosing = false;
            LookAtClosing();
        }

        /// <summary>The program ended a save of a workbook, whoever asked for it.</summary>
        /// <param name="book">The workbook.</param>
        /// <param name="isSaved">Whether it says that it saved it.</param>
        public void AfterSave(TBook book, bool isSaved)
        {
            if (book == null) throw new ArgumentNullException(nameof(book));
            Entry entry = Known(book);
            entry.IsSaved = isSaved;
            if (isSaved) Saved?.Invoke(entry.Open);
        }

        /// <summary>The program begins to close a workbook. The user can still cancel that, so the host calls <see cref="LookAtClosing"/> while <see cref="IsClosing"/>.</summary>
        public void BeforeClose(TBook book)
        {
            if (book == null) throw new ArgumentNullException(nameof(book));
            Known(book).IsClosing = true;
        }

        /// <summary>
        /// The program takes calls again and shows no question: a workbook that began to close and is there still was not closed. Asked after
        /// <see cref="LookAtClosing"/>.
        /// </summary>
        public void ClosingEnded()
        {
            foreach (Entry entry in _all) entry.IsClosing = false;
        }

        /// <summary>Whether a close has begun of which it is not known how it ended.</summary>
        public bool IsClosing => _all.Any(e => e.IsClosing);

        /// <summary>Sees which of the known workbooks were closed, and tells of each once.</summary>
        public void LookAtClosing() => Tell(Gone());

        private List<Entry> Gone()
        {
            // The program can signal something while it is asked: what is looked at is a copy, and each is told of by the one who took it out.
            return _all.ToList().Where(e => _source.IsClosed(e.Book)).ToList().Where(_all.Remove).ToList();
        }

        private void Tell(IEnumerable<Entry> gone)
        {
            foreach (Entry entry in gone) Closed?.Invoke(entry.Open);
        }

        /// <summary>
        /// Whether a workbook can be saved to its file by now. One that cannot, or of which that is not known, is not tried: the program would ask with its own
        /// Save As window, and wait (#2618).
        /// </summary>
        public WriteResult CanSave(TBook book)
        {
            if (book == null) throw new ArgumentNullException(nameof(book));
            if (_source.IsClosed(book)) return WriteResult.Fail(WriteOutcome.Missing, "The workbook is closed.");
            string path = Known(book).Path;
            if (path == null) return WriteResult.Fail(WriteOutcome.Failed, "The workbook has no file whose place is known here.");
            bool? isReadOnly = _source.IsReadOnly(book), isMarked = _source.IsFileReadOnly(path);
            if (isReadOnly == true || isMarked == true) return WriteResult.Fail(WriteOutcome.ReadOnly, "The workbook's file is read-only.");
            if (isReadOnly == null) return WriteResult.Fail(WriteOutcome.Busy, "The program does not say whether the workbook is read-only.");
            return isMarked == null ? WriteResult.Fail(WriteOutcome.Failed, "It cannot be seen whether the workbook's file is read-only.") : WriteResult.Written;
        }

        /// <summary>
        /// Saves a workbook to its file, if it can be (<see cref="CanSave"/>). A save that was cancelled raises no error in Excel, so its signal counts. Where no signal came, as where another add-in keeps Excel's
        /// events back, nobody knows how it ended: the file is read after this in any case, and what it holds is what was saved.
        /// </summary>
        public WriteResult Save(TBook book)
        {
            WriteResult can = CanSave(book);
            if (can.Outcome != WriteOutcome.Written) return can;
            Entry entry = Known(book);
            entry.IsSaved = null;
            WriteResult result = _source.Save(book);
            if (result.Outcome != WriteOutcome.Written || entry.IsSaved == true) return result;
            return entry.IsSaved == null ? WriteResult.WrittenUnseen : WriteResult.Fail(WriteOutcome.Failed, "The save was cancelled, or failed, there.");
        }
    }

    /// <summary>
    /// Where a file of a synchronised folder is on this computer. A spreadsheet program can name such a file by its address on the web: Excel does so with a
    /// file in OneDrive's folder.
    /// </summary>
    public static class CloudAddresses
    {
        /// <summary>The path of an address, or null where no folder of this computer holds it: never a guess.</summary>
        /// <param name="address">The file's address, such as "https://d.docs.live.net/1a2b/Projects/Tower%20A.xlsx".</param>
        /// <param name="folders">The addresses that are synchronised, each with its folder here.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public static string PathOf(string address, IEnumerable<(string Address, string Folder)> folders)
        {
            if (address == null) throw new ArgumentNullException(nameof(address));
            if (folders == null) throw new ArgumentNullException(nameof(folders));
            string whole = Uri.UnescapeDataString(address);

            // The longest one: a library inside another has its own folder.
            foreach ((string Address, string Folder) one in folders.Where(f => !string.IsNullOrEmpty(f.Address) && !string.IsNullOrEmpty(f.Folder)).OrderByDescending(f => f.Address.Length))
            {
                string from = Uri.UnescapeDataString(one.Address).TrimEnd('/') + "/";
                if (whole.Length > from.Length && whole.StartsWith(from, StringComparison.OrdinalIgnoreCase)) return one.Folder.TrimEnd('\\', '/') + "\\" + whole.Substring(from.Length).Replace('/', '\\');
            }
            return null;
        }
    }
}
