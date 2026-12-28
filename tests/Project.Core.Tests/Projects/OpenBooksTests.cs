using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;
using mbi.platform.projects;
using Xunit;

namespace Platform.Tests.ProjectList
{
    /// <summary>Which workbooks a spreadsheet program has open, which file each is, and when one was saved or closed (#1956, task 13; #2618). The program is made up.</summary>
    public class OpenBooksTests
    {
        private const string TowerA = "C:\\Projects\\Tower A.xlsx", Other = "D:\\Old\\Tower A.xlsx", Ramp = "C:\\Projects\\Ramp.xlsx";

        private sealed class Book
        {
            internal string Path, Name;
            internal bool IsClosed, IsReadOnly;
        }

        private sealed class MadeUp : IBookSource<Book>
        {
            internal readonly List<Book> Open = new List<Book>();
            internal OpenBooks<Book> Books;

            /// <summary>It takes no call: it says nothing of any workbook.</summary>
            internal bool IsBusy;

            /// <summary>Why it opens nothing; and the workbook that it gives for any file, without an error.</summary>
            internal string Refusal;
            internal Book Gives;

            /// <summary>What it says after a save: that it saved, that it did not, or nothing; and what the call itself answers.</summary>
            internal bool? Says = true;
            internal WriteResult Answer = WriteResult.Written;
            internal int Saves, Opens;

            public string Name => "Excel";

            public IReadOnlyList<Book> All() => IsBusy ? null : Open.ToList();

            public bool TryPathOf(Book book, out string path, out string name)
            {
                path = IsBusy ? null : book.Path;
                name = IsBusy ? null : book.Name ?? FilePaths.FileOf(book.Path);
                return !IsBusy;
            }

            public bool IsClosed(Book book) => !IsBusy && book.IsClosed;

            Book IBookSource<Book>.Open(string path, out string reason)
            {
                Opens++;
                reason = Refusal;
                if (Refusal != null) return null;
                Book book = Gives ?? new Book { Path = path };
                if (!Open.Contains(book)) Open.Add(book);
                return book;
            }

            public bool IsReadOnly(Book book) => book.IsReadOnly;

            public WriteResult Save(Book book)
            {
                Saves++;
                if (Says != null) Books.AfterSave(book, Says.Value);
                return Answer;
            }

            public IOpenBook Of(Book book, Func<string> path) => new Window(book, path);

            internal Book Has(string path, string name = null)
            {
                var book = new Book { Path = path, Name = name };
                Open.Add(book);
                return book;
            }

            internal void Closes(Book book)
            {
                Open.Remove(book);
                book.IsClosed = true;
            }
        }

        // The workbook as a window has it. Only its file is asked for here.
        private sealed class Window : IOpenBook
        {
            private readonly Func<string> _path;

            internal Window(Book book, Func<string> path)
            {
                Book = book;
                _path = path;
            }

            internal Book Book { get; }

            public string Path => _path();
            public ITableStore Cells => throw new NotSupportedException();
            public WriteResult ReadQuestions(out string questions) => throw new NotSupportedException();
            public WriteResult WriteQuestions(string questions) => throw new NotSupportedException();
            public string WriteResults(ProjectFileResults results) => throw new NotSupportedException();
            public WriteResult Save() => throw new NotSupportedException();
            public void Show() => throw new NotSupportedException();
        }

        private readonly MadeUp _excel = new MadeUp();
        private readonly OpenBooks<Book> _books;
        private readonly List<string> _told = new List<string>();

        public OpenBooksTests()
        {
            _excel.Books = _books = new OpenBooks<Book>(_excel);
            _books.Saved += b => _told.Add("saved " + b.Path);
            _books.Closed += b => _told.Add("closed " + b.Path);
        }

        [Fact]
        public void A_file_that_is_open_there_is_one_workbook_as_long_as_it_is_open()
        {
            Book tower = _excel.Has(TowerA);
            _excel.Has(Ramp);
            IOpenBook found = _books.Find(TowerA);
            Assert.Same(tower, ((Window)found).Book);
            Assert.Same(found, _books.Find(TowerA.ToUpperInvariant()));
            Assert.Same(found, _books.Open(TowerA).Book);
            Assert.Null(_books.Find(Other));
            Assert.Equal((0, "Excel"), (_excel.Opens, _books.Name));
        }

        // A cell is edited there. What was known stands, since the file is saved there all the same.
        [Fact]
        public void A_program_that_is_busy_does_not_make_an_open_file_a_closed_one()
        {
            _excel.Has(TowerA);
            IOpenBook found = _books.Find(TowerA);
            _excel.IsBusy = true;
            Assert.Same(found, _books.Find(TowerA));
            Assert.Equal(TowerA, found.Path);
            Assert.Empty(_told);
        }

        // It was opened while nobody asked, and the program is busy by now: its signal told of it.
        [Fact]
        public void A_file_that_was_opened_there_is_known_by_its_signal()
        {
            _books.Activated(_excel.Has(TowerA));
            _excel.IsBusy = true;
            Assert.NotNull(_books.Find(TowerA));
        }

        [Fact]
        public void A_file_is_opened_there_once()
        {
            BookOpening opening = _books.Open(TowerA);
            Assert.Equal((TowerA, null, 1), (opening.Book.Path, opening.Reason, _excel.Opens));
            Assert.Same(opening.Book, _books.Open(TowerA).Book);
            Assert.Equal(1, _excel.Opens);
        }

        // Two files of one name cannot be open in Excel: known before it is asked, and where it gave the other one without an error.
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Another_file_of_its_name_is_refused(bool isKnown)
        {
            const string two = "Excel can't open two files named Tower A.xlsx. Close the other one first.";
            var other = new Book { Path = Other };
            if (isKnown) _excel.Open.Add(other);
            else _excel.Gives = other;
            BookOpening opening = _books.Open(TowerA);
            Assert.Equal((null, two), (opening.Book, opening.Reason));
            Assert.Equal(isKnown ? 0 : 1, _excel.Opens);
        }

        [Fact]
        public void What_the_program_says_for_not_opening_is_told()
        {
            _excel.Refusal = "Excel is busy.";
            Assert.Equal("Excel is busy.", _books.Open(TowerA).Reason);
        }

        // The file is open there under an address on the web that no folder here is known to hold. Nothing is taken for the project's file by its name.
        [Fact]
        public void A_workbook_whose_place_is_not_known_is_nobodys()
        {
            Book web = _excel.Has(null, "Tower A.xlsx");
            Assert.Null(_books.Find(TowerA));
            _excel.Gives = web;
            BookOpening opening = _books.Open(TowerA);
            Assert.Null(opening.Book);
            Assert.Contains("a place that is not known here", opening.Reason);
            Assert.Equal(WriteOutcome.Failed, _books.Save(web).Outcome);
            Assert.Equal(0, _excel.Saves);
        }

        // ---- Saved and closed

        [Fact]
        public void A_save_there_is_told_with_the_file_it_has_by_then()
        {
            Book tower = _excel.Has(TowerA);
            IOpenBook found = _books.Find(TowerA);
            _books.AfterSave(tower, true);
            tower.Path = Ramp;
            _books.AfterSave(tower, true);
            _books.AfterSave(tower, false);
            Assert.Equal(new[] { "saved " + TowerA, "saved " + Ramp }, _told);
            Assert.Same(found, _books.Find(Ramp));
            Assert.Null(_books.Find(TowerA));
        }

        // Excel says only that it begins to close. The user can cancel that at the question whether to save.
        [Fact]
        public void A_workbook_is_closed_once_it_is_gone()
        {
            Book tower = _excel.Has(TowerA);
            _books.Find(TowerA);
            _books.BeforeClose(tower);
            Assert.True(_books.IsClosing);
            _books.LookAtClosing();
            Assert.Empty(_told);

            _books.Activated(tower);
            Assert.False(_books.IsClosing);

            // It was the active one all the time, so nothing tells that it was brought to the front.
            _books.BeforeClose(tower);
            _books.ClosingEnded();
            Assert.False(_books.IsClosing);
            Assert.Empty(_told);
            _books.BeforeClose(tower);
            _excel.Closes(tower);
            _books.LookAtClosing();
            _books.LookAtClosing();
            Assert.Equal(new[] { "closed " + TowerA }, _told);
            Assert.False(_books.IsClosing);
            Assert.Null(_books.Find(TowerA));
        }

        // Nobody heard of the closing: the next look finds it, and the file opened again is another workbook.
        [Fact]
        public void A_closing_that_nobody_told_of_is_found()
        {
            Book tower = _excel.Has(TowerA);
            IOpenBook found = _books.Find(TowerA);
            _excel.Closes(tower);
            _excel.Has(TowerA);
            IOpenBook again = _books.Find(TowerA);
            Assert.NotSame(found, again);
            Assert.NotNull(again);
            Assert.Equal(new[] { "closed " + TowerA }, _told);
        }

        // ---- A save that the window asks for

        [Fact]
        public void A_save_is_told_before_it_ends()
        {
            Book tower = _excel.Has(TowerA);
            _books.Find(TowerA);
            Assert.Equal(WriteOutcome.Written, _books.Save(tower).Outcome);
            Assert.Equal((1, "saved " + TowerA), (_excel.Saves, _told.Single()));
        }

        // Excel would ask with its Save As window, though the window asked for the save, and wait for an answer.
        [Fact]
        public void A_read_only_file_is_not_tried()
        {
            Book tower = _excel.Has(TowerA);
            tower.IsReadOnly = true;
            Assert.Equal(WriteOutcome.ReadOnly, _books.Save(tower).Outcome);
            Assert.Equal((0, 0), (_excel.Saves, _told.Count));
        }

        // A cancelled save raises no error in Excel: only its signal says so. One that says nothing is no save either.
        [Theory]
        [InlineData(false)]
        [InlineData(null)]
        public void A_save_that_the_program_does_not_confirm_is_none(bool? says)
        {
            Book tower = _excel.Has(TowerA);
            Assert.Equal(WriteOutcome.Written, _books.Save(tower).Outcome);
            _told.Clear();
            _excel.Says = says;
            Assert.Equal(WriteOutcome.Failed, _books.Save(tower).Outcome);
            Assert.Empty(_told);
        }

        [Fact]
        public void What_the_program_answers_a_save_comes_through()
        {
            Book tower = _excel.Has(TowerA);
            _excel.Says = null;
            _excel.Answer = WriteResult.Fail(WriteOutcome.Busy, "A cell is being edited.");
            Assert.Equal(WriteOutcome.Busy, _books.Save(tower).Outcome);
            _excel.Closes(tower);
            Assert.Equal(WriteOutcome.Missing, _books.Save(tower).Outcome);
            Assert.Equal(1, _excel.Saves);
        }

        // ---- Files of a synchronised folder

        [Theory]
        [InlineData("https://d.docs.live.net/1a2b/Projects/Tower%20A.xlsx", "C:\\Users\\me\\OneDrive\\Projects\\Tower A.xlsx")]
        [InlineData("https://d.docs.live.net/1A2B/Projects/Tower A.xlsx", "C:\\Users\\me\\OneDrive\\Projects\\Tower A.xlsx")]
        [InlineData("https://d.docs.live.net/1a2b/Team/Deep/Ramp.xlsx", "D:\\Team\\Deep\\Ramp.xlsx")]
        [InlineData("https://d.docs.live.net/1a2bc/Ramp.xlsx", null)]
        [InlineData("https://elsewhere.example/Ramp.xlsx", null)]
        [InlineData("https://d.docs.live.net/1a2b/", null)]
        public void An_address_on_the_web_is_the_file_of_the_folder_that_holds_it(string address, string path)
        {
            var folders = new[] { ("https://d.docs.live.net/1a2b", "C:\\Users\\me\\OneDrive\\"), ("https://d.docs.live.net/1a2b/Team/", "D:\\Team"), ("", "E:\\Nothing"), ("https://none.example", null) };
            Assert.Equal(path, CloudAddresses.PathOf(address, folders));
        }
    }
}
