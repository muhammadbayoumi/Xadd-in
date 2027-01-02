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
            internal bool IsClosed;

            /// <summary>Whether it is open there as read-only, and whether its file is marked so by now; null where that is not known.</summary>
            internal bool? IsReadOnly = false, IsMarked = false;

            /// <summary>The program does not say its name just now, though it lists it.</summary>
            internal bool IsMute;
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

            /// <summary>What happens there during a save, and while it is asked whether a workbook is closed.</summary>
            internal Action Saving = () => { }, Asked = () => { };

            public string Name => "Excel";
            public string Glyph => "excel";

            public IReadOnlyList<Book> All() => IsBusy ? null : Open.ToList();

            /// <summary>The one in front.</summary>
            internal Book InFront;

            public Book Active() => IsBusy ? null : InFront;

            public bool TryPathOf(Book book, out string path, out string name)
            {
                bool says = !IsBusy && !book.IsMute;
                path = says ? book.Path : null;
                name = says ? book.Name ?? FilePaths.FileOf(book.Path) : null;
                return says;
            }

            public bool IsClosed(Book book)
            {
                Asked();
                return !IsBusy && book.IsClosed;
            }

            Book IBookSource<Book>.Open(string path, out string reason)
            {
                Opens++;
                reason = IsBusy ? "Excel is busy." : Refusal;
                if (reason != null) return null;

                // As Excel does: a file that is open is the workbook that it is.
                Book book = Gives ?? Open.FirstOrDefault(b => b.Path == path) ?? new Book { Path = path };
                if (!Open.Contains(book)) Open.Add(book);
                return book;
            }

            public bool? IsReadOnly(Book book) => IsBusy ? null : book.IsReadOnly;

            public bool? IsFileReadOnly(string path) => Open.Single(b => b.Path == path).IsMarked;

            public WriteResult Save(Book book)
            {
                if (IsBusy) return WriteResult.Fail(WriteOutcome.Busy, "Excel is busy.");
                Saves++;
                Saving();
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
            public IReadOnlyCollection<string> TableNames => throw new NotSupportedException();
            public ITableStore Cells => throw new NotSupportedException();
            public WriteResult ReadQuestions(out string questions) => throw new NotSupportedException();
            public WriteResult WriteQuestions(string questions) => throw new NotSupportedException();
            public string WriteResults(ProjectFileResults results) => throw new NotSupportedException();
            public WriteResult CanSave() => throw new NotSupportedException();
            public WriteResult Save() => throw new NotSupportedException();
            public void Show(string tableName) => throw new NotSupportedException();
        }

        private readonly MadeUp _excel = new MadeUp();
        private readonly OpenBooks<Book> _books;
        private readonly List<string> _told = new List<string>();
        private readonly List<IOpenBook> _toldOf = new List<IOpenBook>();

        public OpenBooksTests()
        {
            _excel.Books = _books = new OpenBooks<Book>(_excel);
            _books.Saved += b => { _told.Add("saved " + b.Path); _toldOf.Add(b); };
            _books.Closed += b => { _told.Add("closed " + b.Path); _toldOf.Add(b); };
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

        [Fact]
        public void All_are_those_open_there_whether_saved_yet_or_not()
        {
            _excel.Has(TowerA);
            _excel.Has(null, "Book1");
            Book ramp = _excel.Has(Ramp);
            IReadOnlyList<IOpenBook> all = _books.All(out bool isWhole);
            Assert.True(isWhole);
            Assert.Equal(new[] { TowerA, null, Ramp }, all.Select(b => b.Path));
            Assert.Same(_books.Find(Ramp), all[2]);
            _excel.Closes(ramp);
            Assert.Equal(new[] { TowerA, null }, _books.All(out isWhole).Select(b => b.Path));
            Assert.True(isWhole);
            Assert.Equal(new[] { "closed " + Ramp }, _told);
        }

        // A list with some left out says so, or the user would read that there are no others. One that is known, and does not say its place just now,
        // can have been saved under another name: what it was called before is no answer.
        [Fact]
        public void A_list_that_is_not_whole_says_so()
        {
            _excel.IsBusy = true;
            Assert.Empty(_books.All(out bool isWhole));
            Assert.False(isWhole);
            _excel.IsBusy = false;
            Book tower = _excel.Has(TowerA), ramp = _excel.Has(Ramp);
            Assert.Equal(2, _books.All(out isWhole).Count);
            _excel.IsBusy = true;
            Assert.Equal(2, _books.All(out isWhole).Count);
            Assert.False(isWhole);
            _excel.IsBusy = false;

            tower.IsMute = true;
            Assert.Equal(new[] { Ramp }, _books.All(out isWhole).Select(b => b.Path));
            Assert.False(isWhole);
            _excel.InFront = tower;
            Assert.Null(_books.Front());
            tower.IsMute = false;
            Assert.Equal(TowerA, _books.Front().Path);
            Assert.Equal(2, _books.All(out isWhole).Count);
            Assert.True(isWhole);
        }

        [Fact]
        public void The_one_in_front_is_the_workbook_that_the_window_has()
        {
            Assert.Null(_books.Front());
            Book tower = _excel.Has(TowerA);
            _excel.InFront = tower;
            Assert.Same(_books.Find(TowerA), _books.Front());
            _excel.IsBusy = true;
            Assert.Null(_books.Front());
            _excel.IsBusy = false;
            _excel.InFront = _excel.Has(null, "Book1");
            Assert.Null(_books.Front().Path);
        }

        // It lists the workbook, and does not say its file just now. That is no workbook without a file.
        [Fact]
        public void A_workbook_that_does_not_say_its_file_keeps_the_one_it_had()
        {
            Book tower = _excel.Has(TowerA);
            IOpenBook found = _books.Find(TowerA);
            tower.IsMute = true;
            Assert.Same(found, _books.Find(TowerA));
            Assert.Contains("two files named", _books.Open(Other).Reason);
            Assert.Equal(0, _excel.Opens);

            // One that says that it has none any more has none.
            tower.IsMute = false;
            tower.Path = null;
            tower.Name = "Tower A.xlsx";
            Assert.Null(_books.Find(TowerA));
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
            var other = new Book { Path = "D:\\Old\\TOWER A.xlsx" };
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

        // The user closes it and answers that it is to be saved. Both are told of the workbook that the window has, and in that order.
        [Fact]
        public void A_save_before_a_closing_is_told_first_and_both_of_the_same_workbook()
        {
            Book tower = _excel.Has(TowerA);
            IOpenBook found = _books.Find(TowerA);
            _books.BeforeClose(tower);
            _books.AfterSave(tower, true);
            _excel.Closes(tower);
            _books.LookAtClosing();
            Assert.Equal(new[] { "saved " + TowerA, "closed " + TowerA }, _told);
            Assert.All(_toldOf, told => Assert.Same(found, told));
        }

        // Excel tells of a workbook that comes to the front while it is asked about another one.
        [Fact]
        public void A_signal_in_the_middle_of_a_look_harms_nothing()
        {
            Book tower = _excel.Has(TowerA), ramp = _excel.Has(Ramp);
            _books.Find(TowerA);
            _excel.Closes(tower);
            var late = new Book { Path = Other };
            bool isIn = false;
            _excel.Asked = () =>
            {
                if (isIn) return;
                isIn = true;
                _excel.Open.Add(late);
                _books.Activated(late);
            };
            Assert.Null(_books.Find(TowerA));
            Assert.Equal(new[] { "closed " + TowerA }, _told);
            Assert.NotNull(_books.Find(Other));
            Assert.NotNull(_books.Find(Ramp));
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

        // Excel would ask with its Save As window, and wait for an answer. It is so too where the file was marked after Excel had opened it, and nothing is tried
        // where one of the two is not known.
        [Theory]
        [InlineData(true, false, WriteOutcome.ReadOnly)]
        [InlineData(false, true, WriteOutcome.ReadOnly)]
        [InlineData(true, true, WriteOutcome.ReadOnly)]
        [InlineData(true, null, WriteOutcome.ReadOnly)]
        [InlineData(null, true, WriteOutcome.ReadOnly)]
        [InlineData(null, null, WriteOutcome.Busy)]
        [InlineData(null, false, WriteOutcome.Busy)]
        [InlineData(false, null, WriteOutcome.Failed)]
        public void A_file_that_cannot_be_saved_to_is_not_tried(bool? isReadOnly, bool? isMarked, WriteOutcome outcome)
        {
            Book tower = _excel.Has(TowerA);
            tower.IsReadOnly = isReadOnly;
            tower.IsMarked = isMarked;
            Assert.Equal(outcome, _books.CanSave(tower).Outcome);
            Assert.Equal(outcome, _books.Save(tower).Outcome);
            Assert.Equal((0, 0), (_excel.Saves, _told.Count));

            // Each is asked anew. It could be saved a moment ago, and the save sees that it cannot by now: Excel is not asked to.
            tower.IsReadOnly = tower.IsMarked = false;
            Assert.Equal(WriteOutcome.Written, _books.CanSave(tower).Outcome);
            tower.IsReadOnly = isReadOnly;
            tower.IsMarked = isMarked;
            Assert.Equal((outcome, 0), (_books.Save(tower).Outcome, _excel.Saves));
        }

        // A cancelled save raises no error in Excel: only its signal says so.
        [Fact]
        public void A_save_that_was_cancelled_there_is_none()
        {
            Book tower = _excel.Has(TowerA);
            Assert.Equal(WriteOutcome.Written, _books.Save(tower).Outcome);
            _told.Clear();
            _excel.Says = false;
            Assert.Equal(WriteOutcome.Failed, _books.Save(tower).Outcome);
            Assert.Empty(_told);

            // Another add-in keeps Excel's events back. Nobody knows, and the file says what was saved: that is no refusal, and nobody is told that it was saved.
            _excel.Says = null;
            Assert.Same(WriteResult.WrittenUnseen, _books.Save(tower));
            Assert.Empty(_told);
        }

        // While it is saved another workbook is, or is not, as by a macro. What Excel says of that one is nothing of this one, of which it says nothing here.
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void A_save_of_another_workbook_says_nothing_of_this_one(bool isOtherSaved)
        {
            Book tower = _excel.Has(TowerA), ramp = _excel.Has(Ramp);
            _excel.Says = null;
            _excel.Saving = () => _books.AfterSave(ramp, isOtherSaved);
            Assert.Same(WriteResult.WrittenUnseen, _books.Save(tower));
            Assert.Equal(isOtherSaved ? new[] { "saved " + Ramp } : new string[0], _told);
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
