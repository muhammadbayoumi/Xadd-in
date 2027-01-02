using System;
using System.Linq;
using mbi.platform.editing;
using mbi.platform.modules;
using mbi.platform.projects;
using mbi.rebarx.core;
using mbi.rebarx.project;
using mbi.rebarx.ui;
using mbi.rebarx.ui.results;
using mbi.window.core;
using mbi.window.pages;

namespace mbi.rebarx.pages
{
    internal sealed class SchedulePage : ProductPage, IDisposable
    {
        private const string Old = "rebarx.schedule.old";
        private const string Failed = "rebarx.schedule.failed";
        private readonly RebarXProject _work;
        private readonly IModuleLog _log;
        private readonly Action<PagePlace> _go;
        private readonly Action _status;
        private readonly PageAction _button;
        private WindowPage _page;
        private ProjectFileResults _shown;
        private bool _disposed;

        internal SchedulePage(RebarXProject work, IModuleLog log, Action<PagePlace> go, Action status)
        {
            _work = work;
            _log = log;
            _go = go;
            _status = status;
            _shown = work.Results;
            ButtonAction Press(bool fromStatus) => new ButtonAction(() => Calculate(fromStatus),
                () => !_disposed && (HasSchedule || HasType),
                () => RebarXWords.Of(PileTables.Types).Empty);
            _button = new PageAction(RebarXWords.CalculateAction, RebarXWords.Calculate, null, Press(false));
            Item = new StatusItem(RebarXWords.CalculateAction, RebarXWords.InputsChanged, action: Press(true));
        }

        internal override string Id => RebarXPages.SchedulePage;
        internal override bool Offered => true;
        internal StatusItem Item { get; }
        private ResultSheet Sheet => _work.Results?.Sheets.Sheets.Single();
        private bool HasSchedule => Sheet?.Tables.Any(t => t.Name == BbsMasses.ByTypeName && t.Rows.Count > 0) == true;

        // A row with no Type is none yet, as Cage has it: nothing would come of a press, and "No pile types yet." is the reason.
        private bool HasType => PileInput.Marks(_work.ReadOf(RebarXTables.PileTypes).Snapshot, PileTables.Type).Count > 0;

        internal override PageData Body()
        {
            _shown = _work.Results;
            // A save that joined another program's change put its results in with no word (#2801): the page's words are of what it shows.
            Update(_page);
            if (!HasSchedule) return new StartBody(RebarXWords.NoSchedule, RebarXWords.ScheduleDetail, new[] { _button });
            // The Copy button stands over the schedule's own table, where the page shows it. With no bar written, there is none.
            var shown = Sheet.Blocks.Where(b => b.Table == null || b.Table.Rows.Count > 0).ToArray();
            return new ResultsBody(shown, shown.Any(b => b.Table?.Name == BbsSchedule.TableName) ? BbsSchedule.TableName : null);
        }

        internal override bool Follows(ModelChange change) => _shown != _work.Results;

        internal void Update(WindowPage page, bool calculated = false)
        {
            _page = page;
            page.Count = Sheet?.Tables.Single(t => t.Name == BbsSchedule.TableName).Rows.Count;
            bool shown = HasSchedule;
            bool current = shown && _work.IsUpToDate;
            Item.Text = current ? RebarXWords.Calculated : RebarXWords.InputsChanged;
            if (shown && !current)
                page.Show(new PageBanner(Old, RebarXWords.OldSchedule, BannerKind.Warning, new[] { _button }, stays: true));
            else page.Close(Old);
            if (calculated) page.Close(Failed);
        }

        private void Calculate(bool fromStatus)
        {
            string reason;
            try { reason = _work.Calculate(); }
            catch (Exception ex)
            {
                _log?.Error(OpenProject.NotWorkedOut, ex);
                reason = OpenProject.NotWorkedOut;
            }
            if (_disposed) return;
            if (reason != null)
            {
                _page.Show(new PageBanner(Failed, reason, BannerKind.Warning));
                _status();
                if (!_disposed) _go(PagePlace.Of(Id));
            }
            else if (fromStatus) _go(PagePlace.Of(RebarXTabs.DrawingId));
        }

        /// <inheritdoc/>
        public void Dispose() => _disposed = true;
    }
}
