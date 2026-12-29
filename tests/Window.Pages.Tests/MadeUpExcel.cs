using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;
using mbi.platform.projects;
using Platform.Tests.ProjectList;

namespace Window.Pages.Tests
{
    /// <summary>A spreadsheet program with its open workbooks, over the made-up files of a <see cref="Rig"/>. Its user does what a test says.</summary>
    internal sealed class MadeUpExcel : ISpreadsheet
    {
        private readonly ProjectFormat _format;
        private readonly MadeUpFiles _files;
        private readonly List<Book> _books = new List<Book>();

        internal MadeUpExcel(ProjectFormat format, MadeUpFiles files)
        {
            _format = format;
            _files = files;
        }

        /// <summary>Why it opens nothing, or null.</summary>
        internal string Refusal;

        public string Name => "Excel";
        public string Glyph => "excel";

        public event Action<IOpenBook> Saved, Closed;

        internal int Listeners => (Saved?.GetInvocationList().Length ?? 0) + (Closed?.GetInvocationList().Length ?? 0);

        // All of it is the window's own thread's.
        private readonly int _thread = Environment.CurrentManagedThreadId;

        private void OnThread() => Xunit.Assert.Equal(_thread, Environment.CurrentManagedThreadId);

        public IOpenBook Find(string path)
        {
            OnThread();
            return _books.FirstOrDefault(b => FilePaths.AreSame(b.Path, path));
        }

        /// <summary>Whether it tells of some of its workbooks only.</summary>
        internal bool TellsNotAll;

        public IReadOnlyList<IOpenBook> All(out bool isWhole)
        {
            OnThread();
            isWhole = !TellsNotAll;
            return _books.ToList();
        }

        /// <summary>The workbook in front there.</summary>
        internal Book InFront;

        public IOpenBook Front() => InFront;

        public BookOpening Open(string path) => Refusal != null ? BookOpening.Refused(Refusal) : BookOpening.Of(Find(path) ?? Opens(path));

        /// <summary>A file is opened there, by the user or for the window.</summary>
        internal Book Opens(string path = Rig.TowerA)
        {
            var book = new Book(this, path, _files.Files[path]);
            _books.Add(book);
            return book;
        }

        /// <summary>A workbook that was never saved.</summary>
        internal Book Makes()
        {
            var book = new Book(this, null, _files.Files[Rig.TowerA]);
            _books.Add(book);
            return book;
        }

        internal Book Only => _books.Single();

        internal sealed class Book : IOpenBook
        {
            private readonly MadeUpExcel _program;
            private readonly bool _date1904;

            internal Book(MadeUpExcel program, string path, ProjectFileRead file)
            {
                _program = program;
                Path = path;
                Questions = file.OpenQuestions;
                _date1904 = file.Date1904;
                Sheets = new ExcelLike(program._format, file.Tables.Where(t => !file.Missing.Contains(t.TableId)));
            }

            internal ExcelLike Sheets { get; }

            /// <summary>The questions it holds.</summary>
            internal string Questions;

            /// <summary>How often it was brought to the front and saved, and how often its cells were asked for.</summary>
            internal int Shown, Saves, Asked;

            /// <summary>The result sheets it was given, and those that its file has.</summary>
            internal ProjectFileResults Results, SavedResults;

            /// <summary>Why it takes no result sheets, or null.</summary>
            internal string NoResults;

            /// <summary>What it answers a save, a read of its questions, and a write of them; Written to do it.</summary>
            internal WriteResult SaveAnswer = WriteResult.Written, ReadAnswer = WriteResult.Written, QuestionsAnswer = WriteResult.Written;

            /// <summary>The questions it had go though the new ones are refused.</summary>
            internal bool LosesQuestions;

            /// <summary>It says nothing of a save; and it does not take place either.</summary>
            internal bool IsSilent, SavesNothing;

            /// <summary>What happens there as it was saved, before anybody hears of it.</summary>
            internal Action Saving = () => { };

            // A closed one answers nothing any more.
            private bool _isClosed;
            private static readonly WriteResult Closed = WriteResult.Fail(WriteOutcome.Missing, "The workbook is closed.");

            public string Path { get; private set; }

            /// <summary>The names of tables that no product here has, in place of its own.</summary>
            internal string[] OtherTables;

            /// <summary>Whether it answers no question for the names, as while a cell is typed in.</summary>
            internal bool NamesNothing;

            public IReadOnlyCollection<string> TableNames => NamesNothing || _isClosed ? null : OtherTables ?? _program._format.Tables.Where(t => Sheets.Read(t).Found).Select(t => t.DefaultName).ToArray();

            public ITableStore Cells
            {
                get
                {
                    _program.OnThread();
                    Asked++;
                    return _isClosed ? new ExcelLike(_program._format, new TableContent[0]) : (ITableStore)Sheets;
                }
            }

            public WriteResult ReadQuestions(out string questions)
            {
                WriteResult answer = _isClosed ? Closed : ReadAnswer;
                questions = answer.Outcome == WriteOutcome.Written ? Questions : null;
                return answer;
            }

            /// <summary>How often its questions and its result sheets were to be written, whatever came of it.</summary>
            internal int QuestionWrites, ResultWrites;

            /// <summary>Every call so far that would write something into it.</summary>
            internal (int, int, int) Writes => (Sheets.Calls.Count, QuestionWrites, ResultWrites);

            public WriteResult WriteQuestions(string questions)
            {
                QuestionWrites++;
                WriteResult answer = _isClosed ? Closed : QuestionsAnswer;
                if (answer.Outcome == WriteOutcome.Written) Questions = questions;
                else if (LosesQuestions) Questions = null;
                return answer;
            }

            public string WriteResults(ProjectFileResults results)
            {
                ResultWrites++;
                if (_isClosed) return Closed.Detail;
                if (NoResults == null) Results = results;
                return NoResults;
            }

            /// <summary>Its file becomes read-only only as the save is on its way: nobody could see that before.</summary>
            internal bool TurnsReadOnly;

            /// <summary>What it answers where it cannot tell whether it can be saved; null where it can.</summary>
            internal WriteResult CannotTell;

            public WriteResult CanSave() => _isClosed ? Closed : CannotTell ?? (SaveAnswer.Outcome == WriteOutcome.ReadOnly && !TurnsReadOnly ? SaveAnswer : WriteResult.Written);

            public WriteResult Save()
            {
                if (_isClosed) return Closed;
                if (SaveAnswer.Outcome != WriteOutcome.Written) return SaveAnswer;
                Saves++;
                if (SavesNothing) return IsSilent ? WriteResult.WrittenUnseen : WriteResult.Fail(WriteOutcome.Failed, "Cancelled.");
                SavedResults = Results;

                // It saves what it holds, whether anybody can read it just now or not. A table that is gone is missing in the file.
                string busy = Sheets.BusyTable;
                Sheets.BusyTable = null;
                List<TableContent> tables = _program._format.Tables.Select(t => Sheets.Read(t)).Where(r => r.Found).Select(r => OpenProject.ContentOf(r.Snapshot)).ToList();
                Sheets.BusyTable = busy;
                List<TableSchema> missing = _program._format.Tables.Where(t => tables.All(h => h.TableId != t.TableId)).ToList();
                if (Path != null) _program._files.Files[Path] = ProjectFileRead.Of(_program._format.Tables.Select(t => tables.FirstOrDefault(h => h.TableId == t.TableId) ?? _program._format.Starting(t)).ToList(), missing.Select(t => t.TableId).ToList(),
                    new UnreadCell[0], null, Questions, _date1904);
                Saving();
                if (IsSilent) return WriteResult.WrittenUnseen;
                _program.Saved?.Invoke(this);
                return WriteResult.Written;
            }

            /// <summary>The user gives it another file.</summary>
            internal void SavesAs(string path)
            {
                Path = path;
                Save();
            }

            /// <summary>The user closes it, saved or not.</summary>
            internal void Closes()
            {
                _isClosed = true;
                _program._books.Remove(this);
                _program.Closed?.Invoke(this);
            }

            internal string ShownTable { get; private set; }

            public void Show(string tableName)
            {
                if (_isClosed) throw new InvalidOperationException("The workbook is closed.");
                ShownTable = tableName;
                Shown++;
            }
        }
    }
}
