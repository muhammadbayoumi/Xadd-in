using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using mbi.platform.editing;
using mbi.platform.projects;
using mbi.window.core;

namespace mbi.window.pages
{
    // The project and its workbook in the spreadsheet program (#1956, sections 4.1 and 4.3). Data moves at three moments only: Open in Excel, the window
    // coming back in front, and a save, here or there. While the workbook is open it is saved through that program: it holds the file, and what else the
    // user has in it stays.
    public sealed partial class ProjectActions
    {
        /// <summary>The id of the banner that says why the spreadsheet program did not take the project, or could not be read.</summary>
        public const string NotThereId = "project.not-there";

        /// <summary>The id of the banner that says what the spreadsheet program saved, and where.</summary>
        public const string SavedThereId = "project.saved-there";

        // Null where the host has none.
        private readonly ISpreadsheet _program;

        // The workbook that was read last. The project knows what it held then (OpenProject.HasBook).
        private IOpenBook _book;

        // Whether the user was told that the program saves everything in it.
        private bool _isTold;

        // The project is written into its workbook just now, and saves it: the program's own signal of that is no news.
        private bool _isSavingThere;

        // Whether it did not take the last save, though the cells can hold everything by now: the file has not.
        private bool _isRefusedThere;

        // The banner that says so, or null.
        private PageBanner _refusal;

        /// <summary>
        /// Opens the project's file in the spreadsheet program, with what is unsaved here in its cells, and minimizes the window: "Open in Excel". A project
        /// with no file asks for its name and place first, and is saved. Null where the host has no such program.
        /// </summary>
        public PageAction OpenThere { get; }

        private PageAction MakeOpenThere() => _program == null ? null
            : new PageAction("project.open-there", "Open in " + _program.Name, _program.Glyph, new ButtonAction(Work(GoThere), () => WhyBusy() == null, WhyBusy));

        // Its open workbook, or null. One that was closed, or has another file by now, is let go.
        private IOpenBook Book()
        {
            IOpenBook book = _program == null || Project.Path == null ? null : _program.Find(Project.Path);
            if (book == _book) return book;
            LetGo();
            if (book != null) NotElsewhere();
            return _book = book;
        }

        // The workbook is none of the project's any more, saved or not. The project keeps what it holds.
        private void LetGo()
        {
            if (_book != null) Project.BookClosed();
            _book = null;
            _isTold = false;

            // What it refused, and what was to be done there about that, is over.
            _banners.Remove(_refusal);
            _refusal = null;
            _isRefusedThere = false;
            Say(NotThereId, null);
        }

        private string FileName => FileOf(Project.Path);

        private static string FileOf(string path) => path.Substring(path.LastIndexOf('\\') + 1);

        // Its first save, where it has no file yet: the file holds its rows then.
        private void GoThere(Action<bool> ended)
        {
            // Remember the page at the press, before a first save or finishing an edit can move the cursor.
            string tableName = _window.CurrentTableName(Project);
            if (Project.Path == null) Begin(false, null, false, _ => { if (_isGone || Project.Path == null) ended(false); else HandOver(tableName, ended); });
            else HandOver(tableName, ended);
        }

        private void HandOver(string tableName, Action<bool> ended) => Do(job =>
        {
            _notices.Begin();
            Typed(job, () => GiveAndShow(job, tableName));
        }, ended);

        private void GiveAndShow(Job job, string tableName)
        {
            BookOpening opened = _program.Open(Project.Path);
            IOpenBook book = opened.Book == null ? null : Book();

            // A file of a newer version opens as it is.
            string not = book == null ? opened.Reason ?? _program.Name + " did not open " + FileName + "." : Project.ReadOnlyReason != null ? null : Given(book);
            Say(NotThereId, not);
            if (not == null)
            {
                // The user goes on with it, and it stands in the workbook too: there is no way back to the file any more.
                _isBack = false;
                book.Show(tableName);
                _window.Minimize();
            }
            End(job, not == null);
        }

        // Why the project did not go into the workbook, or null. A table that is gone there was told of as it was missed first, and the rest is in: the user
        // sees to it there.
        private string Given(IOpenBook book)
        {
            BookAnswer answer = null;
            string not = Not(() => answer = Project.GiveTo(book));
            if (not == null || answer.IsRestThere) return null;

            // What to do is said already.
            if (answer.Outcome == WriteOutcome.ReadOnly || answer.IsFileUnseen) return not;
            return not + (answer.Outcome == WriteOutcome.Busy || answer.Outcome == WriteOutcome.Locked || answer.Outcome == WriteOutcome.NoColumn || answer.Outcome == WriteOutcome.RowsHidden ? " Then press " : " Press ") + OpenThere.Label + " again.";
        }

        /// <summary>
        /// The window came back in front: what its open workbook holds by now comes into the project, saved there or not. While something else runs, after
        /// that.
        /// </summary>
        internal void ComeBack()
        {
            if (_program == null || _isGone) return;
            Do(LookThere, _ => { }, false);
        }

        private void LookThere(Job job)
        {
            if (Book() == null || Project.ReadOnlyReason != null)
            {
                End(job, true);
                return;
            }
            _window.EndTyping(Project, typing => Step(job, () =>
            {
                if (GivesWay(job, LookThere)) return;
                Look(typing);
                End(job, true);
            }));
        }

        // Takes in what the workbook of the project's file holds by now, once the typing is finished: it would be typed into other rows than it was. Whether
        // that was so; not where the workbook was closed meanwhile, or is another file's.
        private bool Look(string typing)
        {
            IOpenBook book = _book == null ? Book() : _program.Find(Project.Path);
            if (book == null || book != _book) return false;
            string not = typing == null ? Not(() => Project.LookAt(book)) : null;
            if (typing != null) SayTyping(typing, true);
            else Say(NotThereId, not == null ? null : not + " Until then this shows what it held before.", ReadAgain());
            return typing == null && not == null;
        }

        private PageAction ReadAgain() => new PageAction("project.read-there", "Read again", null, new ButtonAction(ComeBack, () => WhyBusy() == null, WhyBusy));

        // Nothing comes in under a row that cannot be finished. isOpen: whether it can be read from the workbook after that.
        private void SayTyping(string typing, bool isOpen)
        {
            if (isOpen) Say(NotThereId, typing + " Then press Read again, for what changed in " + _program.Name + ".", ReadAgain());
            else Say(SavedButId, typing + " What " + _program.Name + " saved comes in with the next save after that.");
        }

        // Tells what came, and gives why it stopped, or null.
        private string Not(Func<BookAnswer> does)
        {
            BookAnswer answer = null;
            _notices.Join(() => (answer = does()).News);
            return answer.Outcome == WriteOutcome.Written ? null : _notices.WhyNot(answer, FileName);
        }

        private void Say(string id, string text, PageAction action = null, BannerKind kind = BannerKind.Warning)
        {
            PageBanner shown = _banners.FirstOrDefault(b => b.Id == id);
            if (shown != null && shown.Text == text) return;
            _banners.Remove(shown);
            if (text != null) _banners.Add(new PageBanner(id, text, kind, action == null ? null : new[] { action }));
        }

        // Saves through the open workbook, in the middle of a save.
        private void SaveThere(Job job, IOpenBook book)
        {
            string noResults = null, not;
            _isSavingThere = true;
            try
            {
                not = Not(() => Project.SaveIn(book, out noResults));
            }
            finally
            {
                _isSavingThere = false;
            }
            _banners.RemoveAll(b => b.Id == NotSavedId || b.Id == SavedButId);
            Say(NotThereId, null);
            _isRefusedThere = not != null;
            if (not == null) ReadBack(job, noResults, true, true);
            else NotSaved(job, Title + " was not saved. " + not, null, false, true, isThere: true);
        }

        // The program saved the file: what it holds now is what the project is compared with. isRead: whether the workbook was read since that save, or else
        // the file says what it held. isOurs: whether the window had it saved.
        private void ReadBack(Job job, string noResults, bool isRead, bool isOurs)
        {
            Task<ProjectFileOpened> file = _projects.LookAsync(Project);
            _write = file;
            file.ContinueWith(_ => _window.Post(() => Step(job, () =>
            {
                string not = file.IsFaulted ? file.Exception.GetBaseException().Message : file.Result.Problem == FileProblem.None ? null : file.Result.Reason;
                if (not != null) NotTaken(job, not, Project.FileIsOther(), isOurs);
                else if (isRead) Take(job, file.Result.Version, noResults, true, isOurs);
                else
                {
                    // It comes into the tables, as from the workbook.
                    _window.EndTyping(Project, typing => Step(job, () =>
                    {
                        if (typing == null)
                        {
                            Take(job, file.Result.Version, noResults, false, isOurs);
                            return;
                        }
                        SayTyping(typing, _program.Find(Project.Path) != null);
                        After(job, Project.FileIsOther(), () => End(job, false));
                    }));
                }
            })), CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
        }

        private void Take(Job job, FileVersion file, string noResults, bool isRead, bool isOurs)
        {
            if (isOurs && Project.IsNotSaved(file))
            {
                _isRefusedThere = true;
                NotSaved(job, Title + " was not saved. " + _program.Name + " did not say that it saved " + FileName + ", and the file holds something else than the workbook.", null, false, true, isThere: true);
                return;
            }
            BookTaken taken = null;
            _notices.Join(() => (taken = Project.BookSaved(file, isRead)).News);
            if (!taken.IsTaken)
            {
                NotTaken(job, file.Content.Unread.Count > 0 ? "A cell in it has no value that can be read, such as a formula that was never worked out." : "Its dates count from another year now.", taken.Copied, isOurs);
                return;
            }

            // What a refusal had left open is settled by the file.
            Say(NotThereId, null);
            Say(SavedButId, null);
            _isBack = false;
            _isRefusedThere = false;
            _isSettling = true;
            After(job, taken.Copied, () =>
            {
                if (noResults != null) Say(SavedButId, Title + " was saved without its results. " + noResults);
                if (isOurs && !_isTold) Say(SavedThereId, _program.Name + " saved " + FileName + " with everything changed in it.", null, BannerKind.Info);
                _isTold |= isOurs;
                End(job, noResults == null && !_notices.HasCome);
            });
        }

        // Without a word of the program's, a file that cannot be read says nothing of the save either.
        private void NotTaken(Job job, string why, Task copied, bool isOurs)
        {
            Say(SavedButId, _program.Name + (isOurs && Project.IsSaveUnseen ? " did not say that it saved " + FileName + ", and the file" : " saved " + FileName + ", but it") + " could not be read after that, so " + Title + " counts as unsaved. " + why);
            After(job, copied, () => End(job, false));
        }

        // "Saved" is told once the copy of unsaved work goes by it.
        private void After(Job job, Task task, Action step) =>
            task.ContinueWith(_ => _window.Post(() => Step(job, step)), CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);

        // The banner says that the workbook has another file. That is over once the project has one again.
        private bool _isElsewhere;

        private void NotElsewhere()
        {
            if (_isElsewhere) Say(SavedThereId, null);
            _isElsewhere = false;
        }

        /// <summary>The spreadsheet program saved a workbook: the user pressed Save there, or gave it another file.</summary>
        internal void SavedThere(IOpenBook book)
        {
            if (_isSavingThere || _isGone) return;

            // As it is now: by the time its turn comes, the workbook can be closed, or have another file.
            string path = Project.Path, saved = book.Path;
            bool isOurs = path != null && FilePaths.AreSame(saved, path);
            if (!isOurs && (_book == null || book != _book)) return;
            Hear(job =>
            {
                if (!FilePaths.AreSame(path, Project.Path) || Project.ReadOnlyReason != null) End(job, true);
                else if (!isOurs)
                {
                    if (_book == book) LetGo();
                    string not = ", so it is not " + Title + "'s any more. ";
                    Say(SavedThereId, _program.Name + (saved != null ? " saved the workbook as " + FileOf(saved) + not + "Open that file here to go on with it."
                        : " saved the workbook in a place that is not known here" + not + "What you change there does not come into " + Title + "."), null, BannerKind.Info);
                    _isElsewhere = true;
                    End(job, true);
                }
                else
                {
                    _notices.Begin();

                    // It was given another file, and has this one again.
                    NotElsewhere();

                    // Another workbook of the file can be open by now, and the one that was saved is what the project knows of.
                    if (_book == null) Book();
                    if (_program.Find(path) != book) ReadBack(job, null, false, false);
                    else _window.EndTyping(Project, typing => Step(job, () => ReadBack(job, null, Look(typing), false)));
                }
            });
        }

        /// <summary>The spreadsheet program closed a workbook, saved or not.</summary>
        internal void ClosedThere(IOpenBook book)
        {
            if (book == null || book != _book || _isGone) return;
            Hear(job =>
            {
                if (_book == book) LetGo();
                End(job, true);
            });
        }
    }
}
