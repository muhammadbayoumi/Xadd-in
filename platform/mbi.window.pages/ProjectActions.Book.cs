using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using mbi.platform.editing;
using mbi.platform.projects;
using mbi.window.core;

namespace mbi.window.pages
{
    // The project and its workbook in the spreadsheet program (#1956, sections 4.1 and 4.3). Data moves at three moments only: Open in Excel, the window
    // coming back in front, and Save. While the workbook is open it is saved through that program: it holds the file, and what else the user has in it stays.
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

        /// <summary>
        /// Opens the project's file in the spreadsheet program, with what is unsaved here in its cells, and minimizes the window: "Open in Excel". A project
        /// with no file asks for its name and place first, and is saved. Null where the host has no such program.
        /// </summary>
        public PageAction OpenThere { get; }

        private PageAction MakeOpenThere() => _program == null ? null
            : new PageAction("project.open-there", "Open in " + _program.Name, null, new ButtonAction(Work(GoThere), () => WhyBusy() == null, WhyBusy));

        // Its open workbook, or null. One that was closed, or has another file by now, is let go: a project keeps what it holds.
        private IOpenBook Book()
        {
            IOpenBook book = _program == null || Project.Path == null ? null : _program.Find(Project.Path);
            if (book == _book) return book;
            if (_book != null) Project.BookClosed();
            _isTold = false;
            return _book = book;
        }

        private string FileName => Project.Path.Substring(Project.Path.LastIndexOf('\\') + 1);

        private void GoThere(Action<bool> ended)
        {
            // Its first save: the file holds its rows then.
            if (Project.Path == null) Begin(false, null, false, _ => { if (_isGone || Project.Path == null) ended(false); else HandOver(ended); });
            else HandOver(ended);
        }

        private void HandOver(Action<bool> ended)
        {
            // Another one can have begun as the first save ended.
            if (WhyBusy() != null)
            {
                ended(false);
                return;
            }
            _waiting = new List<Action<bool>> { ended };
            _notices.Begin();
            Step(() => EndTyping(isEnded => Step(() =>
            {
                if (!isEnded)
                {
                    End(false);
                    return;
                }
                BookOpening opened = _program.Open(Project.Path);
                IOpenBook book = opened.Book == null ? null : Book();

                // A file of a newer version opens as it is.
                string not = book == null ? opened.Reason ?? _program.Name + " did not open " + FileName + "." : Project.ReadOnlyReason != null ? null : Given(book);
                Say(NotThereId, not);
                if (not == null)
                {
                    // The user goes on with it, and it stands in the workbook too: there is no way back to the file any more.
                    _isBack = false;
                    book.Show();
                    _window.Minimize();
                }
                End(not == null);
            })));
        }

        // Why the project did not go into the workbook, or null. A table that is gone there was told of as it was missed first, and the rest is in: the user
        // sees to it there.
        private string Given(IOpenBook book)
        {
            BookAnswer answer = Project.GiveTo(book);
            string not = Not(answer);
            if (not == null || (answer.Outcome == WriteOutcome.Missing && answer.TableId != null)) return null;
            return not + (answer.Outcome == WriteOutcome.Busy || answer.Outcome == WriteOutcome.Locked ? " Then press " : " Press ") + OpenThere.Label + " again.";
        }

        // Does something once no save runs, nor one that began as that ended.
        private void WhenFree(Action job) => WhenQuiet(_ =>
        {
            if (_isGone) return;
            if (_waiting != null) WhenFree(job);
            else job();
        });

        /// <summary>
        /// The window came back in front: what its open workbook holds by now comes into the project, saved there or not. While a save runs, after that.
        /// </summary>
        internal void ComeBack()
        {
            if (_program == null || _isGone) return;
            WhenFree(() =>
            {
                Look();
                Read();
                _changed();
            });
        }

        // Whether the workbook could be read; or there is none.
        private bool Look()
        {
            IOpenBook book = Book();
            if (book == null || Project.ReadOnlyReason != null)
            {
                Say(NotThereId, null);
                return book != null;
            }
            string not = Not(Project.LookAt(book));
            Say(NotThereId, not == null ? null : not + " Until then this shows what it held before.", new PageAction("project.read-there", "Read again", null, new ButtonAction(ComeBack, () => WhyBusy() == null, WhyBusy)));
            return not == null;
        }

        // Tells what came, and gives why it stopped, or null.
        private string Not(BookAnswer answer)
        {
            _notices.Came(answer.News);
            return answer.Outcome == WriteOutcome.Written ? null : _notices.WhyNot(answer, FileName);
        }

        private void Say(string id, string text, PageAction action = null, BannerKind kind = BannerKind.Warning)
        {
            PageBanner shown = _banners.FirstOrDefault(b => b.Id == id);
            if (shown != null && shown.Text == text) return;
            _banners.Remove(shown);
            if (text != null) _banners.Add(new PageBanner(id, text, kind, action == null ? null : new[] { action }));
        }

        // Saves through the open workbook, in the middle of a save (Begin).
        private void SaveThere(IOpenBook book)
        {
            string noResults, not;
            _isSavingThere = true;
            try
            {
                not = Not(Project.SaveIn(book, out noResults));
            }
            finally
            {
                _isSavingThere = false;
            }
            _banners.RemoveAll(b => b.Id == NotSavedId || b.Id == SavedButId);
            Say(NotThereId, null);
            if (not == null) ReadBack(noResults, true, true);
            else NotSaved(Title + " was not saved. " + not, null, false, true);
        }

        // The program saved the file: what it holds now is what the project is compared with. In the middle of a save, or as one.
        // isRead: whether the workbook was read since. isOurs: whether the window had it saved.
        private void ReadBack(string noResults, bool isRead, bool isOurs)
        {
            Task<ProjectFileOpened> file = _projects.LookAsync(Project);
            _write = file;
            file.ContinueWith(_ => _window.Post(() => Step(() =>
            {
                string not = file.IsFaulted ? file.Exception.GetBaseException().Message : file.Result.Problem == FileProblem.None ? null : file.Result.Reason;
                if (not != null) Say(SavedButId, _program.Name + " saved " + FileName + ", but it could not be read after that, so " + Title + " counts as unsaved. " + not);
                else
                {
                    _notices.Came(Project.BookSaved(file.Result.Version, isRead));
                    if (noResults != null) Say(SavedButId, Title + " was saved without its results. " + noResults);
                    _isBack = false;
                    if (isOurs && !_isTold) Say(SavedThereId, _program.Name + " saved " + FileName + " with everything changed in it.", null, BannerKind.Info);
                    _isTold |= isOurs;
                }
                End(not == null && noResults == null && !_notices.HasCome);
            })), CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
        }

        /// <summary>The spreadsheet program saved a workbook: the user pressed Save there, or gave it another file.</summary>
        internal void SavedThere(IOpenBook book)
        {
            if (_isSavingThere || _isGone) return;
            WhenFree(() =>
            {
                bool wasOurs = book == _book, isOurs = Book() == book;
                if (isOurs && Project.ReadOnlyReason == null)
                {
                    // As a save of ours: none begins until its file was read.
                    _waiting = new List<Action<bool>>();
                    _notices.Begin();
                    Step(() => ReadBack(null, Look(), false));
                }
                else if (wasOurs && !isOurs && book.Path != null)
                    Say(SavedThereId, _program.Name + " saved the workbook as " + book.Path.Substring(book.Path.LastIndexOf('\\') + 1) + ", so it is not " + Title + "'s any more. Open that file here to go on with it.", null, BannerKind.Info);
                Read();
                _changed();
            });
        }

        /// <summary>The spreadsheet program closed a workbook, saved or not.</summary>
        internal void ClosedThere(IOpenBook book)
        {
            if (book == _book && book != null) WhenFree(() =>
            {
                if (book != _book) return;
                _book = null;
                Project.BookClosed();
                Say(NotThereId, null);
                _changed();
            });
        }
    }
}
