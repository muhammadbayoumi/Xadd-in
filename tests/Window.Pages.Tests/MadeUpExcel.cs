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

        public event Action<IOpenBook> Saved, Closed;

        internal int Listeners => (Saved?.GetInvocationList().Length ?? 0) + (Closed?.GetInvocationList().Length ?? 0);

        public IOpenBook Find(string path) => _books.FirstOrDefault(b => FilePaths.AreSame(b.Path, path));

        public BookOpening Open(string path) => Refusal != null ? BookOpening.Refused(Refusal) : BookOpening.Of(Find(path) ?? Opens(path));

        /// <summary>A file is opened there, by the user or for the window.</summary>
        internal Book Opens(string path = Rig.TowerA)
        {
            var book = new Book(this, path, _files.Files[path]);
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
                Sheets = new ExcelLike(program._format, file.Tables);
            }

            internal ExcelLike Sheets { get; }

            /// <summary>How often it was brought to the front, saved, and given result sheets.</summary>
            internal int Shown, Saves, Results;

            /// <summary>Why it takes no result sheets, or null.</summary>
            internal string NoResults;

            /// <summary>What it answers a save; Written to do it.</summary>
            internal WriteResult SaveAnswer = WriteResult.Written;

            /// <summary>What happens there as it was saved, before anybody hears of it.</summary>
            internal Action Saving = () => { };

            public string Path { get; private set; }

            public ITableStore Cells => Sheets;

            public string Questions { get; private set; }

            public WriteResult WriteQuestions(string questions)
            {
                Questions = questions;
                return WriteResult.Written;
            }

            public string WriteResults(ProjectFileResults results)
            {
                Results++;
                return NoResults;
            }

            public WriteResult Save()
            {
                if (SaveAnswer.Outcome != WriteOutcome.Written) return SaveAnswer;
                Saves++;
                List<TableContent> tables = _program._format.Tables.Select(t => Sheets.Read(t)).Where(r => r.Found).Select(r => OpenProject.ContentOf(r.Snapshot)).ToList();
                _program._files.Files[Path] = ProjectFileRead.Of(tables, new string[0], new UnreadCell[0], null, Questions, _date1904);
                Saving();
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
                _program._books.Remove(this);
                _program.Closed?.Invoke(this);
            }

            public void Show() => Shown++;
        }
    }
}
