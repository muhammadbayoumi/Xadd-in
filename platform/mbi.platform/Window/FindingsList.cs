using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using System.Windows.Forms.Automation;
using mbi.platform.designsystem;
using mbi.platform.hosting;
using mbi.platform.modules;
using mbi.platform.validation;
using mbi.window.core;

namespace mbi.platform.window
{
    /// <summary>
    /// The window's list of a content's findings (#1438; #870 part 5), as Supabase's Advisor panel lists a project's issues
    /// (apps/studio/components/ui/AdvisorPanel/AdvisorPanelBody.tsx@86c813ec:113-157). The list is a native
    /// <see cref="DataGridView"/> of one column, one row per finding: the profile's native-first rule (D16) makes a table a
    /// DataGridView, and a ListBox caps an item at 255 px, which a long finding passes. Windows keeps the list's keyboard,
    /// focus, scrolling and UI Automation; the window draws each row's cell, as B1b's rows are drawn through TreeView's
    /// OwnerDrawAll: the kind's sign, 16, as a status item carries a tone (circle-x, triangle-alert, info; BannerBar.IconOf);
    /// the title; the finding's detail and the line of where it is, muted; a chevron at its end where the row goes
    /// somewhere; and a line under it. A row's words wrap, since it goes to the cell rather than to a detail view (#1438
    /// stage 2, rows 5 and 6).
    /// <para>
    /// Rows go Errors first, then Warnings, then Info, each kind by its title (sortAdvisorItems,
    /// AdvisorPanel.utils.ts@86c813ec:91-101, whose step by date a finding has nothing for). Before the first run the list
    /// shows the skeleton (GenericSkeletonLoader, AdvisorPanelBody.tsx@86c813ec:65-71); with no finding, concept v26's "No
    /// issues." (v26.html:698) in the window's empty state (#1644 -7973764542, ruling 6); and while the module's checks gave nothing (<see cref="FindingSet.ChecksFailed"/>),
    /// the window's banner that stops the work, destructive as Supabase's failed state is (AdvisorPanelBody.tsx@86c813ec:73-83),
    /// with Check again, and the tables' own findings under it. A run keeps the rows until its result comes, as Supabase
    /// keeps its list while it fetches again. At each change the focused row stays on its finding while the finding stays.
    /// UI thread only.
    /// </para>
    /// </summary>
    public sealed partial class FindingsList : Panel
    {
        // Supabase's row: py-3 px-4, the sign and the words gap-3 apart, the words and the chevron gap-2, the sign and the
        // chevron 16, the title and the line under it gap-0.5 apart (AdvisorPanelBody.tsx@86c813ec:118-151), all of it
        // text-xs: the row is a Button of the default size, tiny (Button.tsx@86c813ec:192), whose text is text-xs
        // (packages/ui/src/lib/constants.ts@86c813ec:47).
        internal const int PadY = 12;
        internal const int PadX = 16;
        internal const int Gap = 12;
        internal const int ChevronGap = 8;
        internal const int Sign = 16;
        internal const int LineGap = 2;
        internal const int TextSize = 12;

        // The empty state's words keep the size they had in the window's empty states (EmptyState), text-sm.
        internal const int HeadingSize = 14;

        /// <summary>
        /// The empty state's words: concept v26's (v26.html:698), as the content follows v26 (#1289 -7970104138), in the
        /// window's shared empty state (the coordinator's ruling 6, #1644 -7973764542). They take the place of Supabase's
        /// heading, "No issues detected" (EmptyAdvisor.tsx@86c813ec:24), and keep their full stop, as the window's other empty
        /// words do (DrawingCanvas.EmptyText).
        /// </summary>
        public const string EmptyText = "No issues.";

        /// <summary>The failed banner's action, which runs the module's checks again.</summary>
        public const string CheckAgainText = "Check again";

        /// <summary>Why Check again is not pressable: the checks it started have not answered yet.</summary>
        public const string CheckingAgainText = "The checks are running again.";

        /// <summary>
        /// The note when the checks have not answered within <see cref="AnswerWaitMs"/> of the list's first showing with the
        /// tables read: what is happening, then what comes next. It names no failure and offers nothing to run again: the run
        /// goes on, and a press would only start it again from nothing (#1438 round 3). Its × closes it; the skeleton stays
        /// under it, as the list still waits (round 4).
        /// </summary>
        public const string NoAnswerText = "The checks are taking longer than 10 seconds. The list fills when they finish.";

        /// <summary>
        /// The note while the module's tables were never read, so no check has started: at the open Excel refused every read,
        /// busy or with a cell being edited, and the module reads them at the next change Excel reports. Said at once, in place
        /// of <see cref="NoAnswerText"/>, which only a run that started may say (#1438 round 4). A table that couldn't be read
        /// says so under its headers on its page (RebarXContent.Unread).
        /// </summary>
        /// It says what reads them again, as the writing guide's error words do: what went wrong, then what comes next
        /// (copywriting.mdx@86c813ec:64-73; #1438 round 5, review B optional 4).
        public const string UnreadText = "The checks start once the tables are read. They're read again at your next change, and a table that couldn't be read says so on its page.";

        /// <summary>
        /// How long the list waits for the checks' first answer before it says they are taking long: the session's own value,
        /// from the 10 seconds Nielsen gives as the limit for keeping a user's attention on a wait, past which a wait needs
        /// feedback ("Response Times: The 3 Important Limits", 1993). The list goes on waiting, and the set that comes later
        /// replaces the note (#1438 round 3).
        /// </summary>
        internal const int AnswerWaitMs = 10000;

        internal const string FailedId = "issues.checksFailed";
        internal const string CheckAgainId = "issues.checkAgain";
        internal const string NoteId = "issues.note";

        // TextBoxControl breaks a word wider than the box, as BannerBar's words do.
        private const TextFormatFlags Words = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.TextBoxControl
                                              | TextFormatFlags.Left | TextFormatFlags.Top;

        private readonly IFindingsView _findings;
        private readonly Func<Finding, string> _place;
        private readonly FindingsListOptions _options;
        private readonly IControlThemeApi _themeApi;

        // Asks whether Windows animates inside windows (IWindowFrameApi.AnimatesClientArea): the bars ask it each time they
        // are made, as a page asks for its skeleton (PageArea.Show), so they pulse where the page's do (#1438 round 5, review
        // A should 1; round 6, review A should 1).
        private readonly Func<bool> _animates;

        /// <summary>The pulse's time into its round, in ms, in place of the bars' own clock, for a test.</summary>
        internal Func<long> PulseClock;

        /// <summary>The name of the skeleton shown, for a test.</summary>
        internal string SkeletonName => (_state as SkeletonRows)?.AccessibleName;

        /// <summary>Whether the skeleton shown pulses, for a test.</summary>
        internal bool SkeletonPulses => (_state as SkeletonRows)?.Pulses == true;
        private readonly FindingsGrid _grid;
        private readonly Dictionary<string, Bitmap> _icons = new Dictionary<string, Bitmap>(StringComparer.Ordinal);
        private readonly List<Font> _fonts = new List<Font>();
        private WindowTheme _theme;
        private int _dpi;
        private Font _text;
        private Font _heading;
        private BannerBar _failed;
        private string _failedText;
        private BannerBar _note;
        private Control _state;
        private bool _checkingAgain;
        // A set came while no tab showed the list: it fills when it is shown again (#1438 round 2, cost).
        private bool _stale;
        // The wait for the checks' answer (AnswerWaitMs), and whether the list says they have not answered.
        private readonly Timer _wait = new Timer { Interval = AnswerWaitMs };
        private bool _noAnswer;
        // The tables were never read when the list last filled: no check runs until they are (FindingsListOptions.TablesRead).
        private bool _unread;
        // The × closed the note that the checks are taking long, or wait for the tables: it stays closed while the list waits
        // as it did, a remake included; a set, or the tables read, ends that (#1438 round 4).
        private bool _waitNoteClosed;
        private bool _arranging;

        /// <summary>Made by the window's view, in its theme and at its DPI (<c>WindowView.CreateFindingsList</c>).</summary>
        internal FindingsList(IFindingsView findings, Func<Finding, string> place, FindingsListOptions options, WindowTheme theme,
                              int dpi, IControlThemeApi themeApi = null, Func<bool> animates = null)
        {
            _animates = animates;
            _findings = findings ?? throw new ArgumentNullException(nameof(findings));
            _place = place;
            _options = options ?? FindingsListOptions.Default;
            _theme = theme ?? throw new ArgumentNullException(nameof(theme));
            _dpi = dpi <= 0 ? DpiScale.Default : dpi;
            _themeApi = themeApi;
            AccessibleRole = AccessibleRole.Grouping;
            AccessibleName = "Issues";
            BackColor = theme.Background;
            MakeFonts();
            // Tab reaches the banners before the rows under them, as the page does (PageArea.cs:153-155): the failed banner
            // is 0, the note 1, the rows 2, the empty state 3 (#1438 round 2).
            _grid = new FindingsGrid(this) { Name = "Issues.list", TabIndex = 2 };
            Controls.Add(_grid);
            _findings.Changed += OnChanged;
            _wait.Tick += OnNoAnswer;
            // MOCK: a capture draws the wait's end sooner than the product's 10 seconds.
            if (MockLook.AnswerWaitMs.HasValue) _wait.Interval = MockLook.AnswerWaitMs.Value;
            SafeFill();
        }

        /// <summary>
        /// Raised when the last row went while the list held the focus and no banner's button could take it: the window gives
        /// the focus to the list's tab, whatever the order Tab takes through the pane (#1438 round 3).
        /// </summary>
        internal event EventHandler FocusLeft;

        /// <summary>Whether the note says the checks are taking long (<see cref="NoAnswerText"/>).</summary>
        public bool ShowsNoAnswer => _noAnswer && _failed != null;

        /// <summary>Whether the list waits for the module's tables to be read (<see cref="UnreadText"/>), its note shown or closed.</summary>
        public bool WaitsForTables => _unread;

        /// <summary>
        /// The module read its tables at last, after reads Excel refused at the open (<see cref="FindingsListOptions.TablesRead"/>):
        /// a list that said the checks wait for them waits for the checks now, as at a first showing (#1438 round 4).
        /// </summary>
        public void TablesWereRead()
        {
            if (IsDisposed || !_unread) return;
            if (Parent == null || !Visible)
            {
                _stale = true;
                return;
            }
            SafeFill();
        }

        /// <summary>Whether the banner at the top offers Check again.</summary>
        internal bool BannerOffersCheckAgain { get; private set; }

        /// <summary>Whether a press of Check again waits for the set that answers it.</summary>
        internal bool CheckingAgain => _checkingAgain;

        /// <summary>The list's rows, for a test.</summary>
        internal FindingsGrid Grid => _grid;

        /// <summary>The last words the list itself told UI Automation, or null before any.</summary>
        internal string LastAnnouncement { get; private set; }

        /// <summary>The wait, in milliseconds: <see cref="AnswerWaitMs"/>, shorter in a test.</summary>
        internal int WaitMs
        {
            get { return _wait.Interval; }
            set { _wait.Interval = value; }
        }

        /// <summary>Raised when a row is chosen: pressed, Enter or Space on it, or its default action.</summary>
        public event EventHandler<FindingEventArgs> Chosen;

        /// <summary>The findings the rows show, in the list's order.</summary>
        public IReadOnlyList<Finding> Shown => _grid.Items.Select(i => i.Finding).ToList();

        /// <summary>Whether the banner at the top says the module's checks gave nothing.</summary>
        public bool ShowsChecksFailed => _failed != null;

        /// <summary>The failed banner's words, or null while it is not shown.</summary>
        public string ChecksFailedWords => _failed == null ? null : _failedText;

        /// <summary>Whether the list shows its skeleton, before the first run.</summary>
        public bool ShowsSkeleton => _state is SkeletonRows;

        /// <summary>Whether the list shows its empty state.</summary>
        public bool ShowsEmpty => _state is EmptyState;

        /// <summary>The note a press left (<see cref="Say"/>), or null.</summary>
        public string Note { get; private set; }

        /// <summary>Whether the row of the finding with that key goes somewhere: it has its chevron and its default action.</summary>
        public bool GoesTo(string key) => _grid.Items.Any(i => string.Equals(i.Finding.Key, key, StringComparison.Ordinal) && i.CanGoTo);

        /// <summary>Chooses the row of the finding with that key, as a press does; false where no row shows it or it goes nowhere.</summary>
        public bool Choose(string key)
        {
            FindingItem item = _grid.Items.FirstOrDefault(i => string.Equals(i.Finding.Key, key, StringComparison.Ordinal));
            if (item == null || !item.CanGoTo) return false;
            OnChosen(item);
            return true;
        }

        /// <summary>
        /// Says, at the list's top, what came of a press that could not go where its row points, such as a row deleted from its
        /// table since the last run: a warning the person closes, gone at the findings' next change. Null takes it away.
        /// </summary>
        public void Say(string words)
        {
            if (IsDisposed) return;
            Note = string.IsNullOrWhiteSpace(words) ? null : words;
            PutNote();
            Arrange();
        }

        internal void ApplyTheme(WindowTheme theme)
        {
            _theme = theme ?? throw new ArgumentNullException(nameof(theme));
            BackColor = theme.Background;
            FreeIcons();
            _grid.ApplyTheme();
            SafeFill(remake: true);
        }

        internal void ApplyDpi(int dpi)
        {
            _dpi = dpi <= 0 ? DpiScale.Default : dpi;
            FreeIcons();
            MakeFonts();
            _grid.ForgetHeights();
            SafeFill(remake: true);
        }

        /// <summary>Lays the banners, the grid and the state out again at the new size.</summary>
        protected override void OnClientSizeChanged(EventArgs e)
        {
            base.OnClientSizeChanged(e);
            Arrange();
        }

        /// <summary>Stops following the findings, and frees the fonts and icons.</summary>
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _findings.Changed -= OnChanged;
                _wait.Stop();
                _wait.Dispose();
                FreeIcons();
                foreach (Font font in _fonts) font.Dispose();
                _fonts.Clear();
            }
            base.Dispose(disposing);
        }

        // Raised on the window's dispatcher (IFindingsView.Changed), where the list may be touched.
        // A fill that throws is logged and said, never lost: the set's other handlers still run, and the next set fills again
        // (#1438 round 2). A run that changes nothing the rows show leaves them, their hover and a reader's place as they
        // are, unless it answers Check again; a list no tab shows now fills when it is shown again (round 2, cost).
        private void OnChanged(object sender, FindingsChanged change)
        {
            if (IsDisposed) return;
            if (!_checkingAgain && !_stale && !_noAnswer && Same(change)) return;
            if (Parent == null || !Visible)
            {
                _stale = true;
                return;
            }
            SafeFill();
        }

        // Every fill goes through here: the first, a set's, a shown list's, and a theme's or a DPI's remake. A fill that
        // throws leaves the list stale, so the next set fills it again even where it changes nothing the rows show, as
        // NotUpdatedText says (#1438 round 3).
        private void SafeFill(bool remake = false)
        {
            try
            {
                Fill(remake);
            }
            catch (Exception ex)
            {
                _stale = true;
                _options.Log?.Error("The findings list could not show the findings.", ex);
                Say(NotUpdatedText);
            }
        }

        /// <inheritdoc/>
        protected override void OnParentChanged(EventArgs e)
        {
            base.OnParentChanged(e);
            if (_stale && Parent != null && Visible && !IsDisposed) SafeFill();
        }

        /// <inheritdoc/>
        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (_stale && Parent != null && Visible && !IsDisposed) SafeFill();
        }

        /// <summary>
        /// Whether a run changed nothing a list shows: no finding came or went, each kept one has its kind, words and first
        /// subject still, and the set is checked, or failed, as before.
        /// </summary>
        internal static bool Same(FindingsChanged change)
        {
            if (change == null || change.Added.Count > 0 || change.Removed.Count > 0) return false;
            if ((change.Previous.InputFingerprint == null) != (change.Current.InputFingerprint == null)) return false;
            if (change.Previous.ChecksFailed != change.Current.ChecksFailed) return false;
            return change.Kept.All(k => k.Previous.Severity == k.Current.Severity
                                        && string.Equals(k.Previous.Title, k.Current.Title, StringComparison.Ordinal)
                                        && string.Equals(k.Previous.Detail, k.Current.Detail, StringComparison.Ordinal)
                                        && FirstSubject(k.Previous).Equals(FirstSubject(k.Current)));
        }

        private static EntityRef FirstSubject(Finding finding) => finding.Subjects.Count > 0 ? finding.Subjects[0] : default(EntityRef);

        /// <summary>What the list says when a set could not be shown: what went wrong, then what comes next.</summary>
        internal const string NotUpdatedText = "The list couldn't be updated. It tries again after your next change to the tables.";

        /// <summary>
        /// What the list says when a tick of its rows' measuring threw: the rows stand, updated, and only some of their heights
        /// are missing, so their words may be cut (#1438 round 5, review B optional 4).
        /// </summary>
        internal const string NotSizedText = "Some rows couldn't be sized, and their words may be cut. They're sized again after your next change to the tables.";

        /// <summary>The same, where the list holds one row (#1438 round 6, review B optional 5).</summary>
        internal const string NotSizedOneText = "The row couldn't be sized, so its words may be cut. It's sized again after your next change to the tables.";

        /// <summary>
        /// The skeleton's name while a check runs, and while the tables were never read: the status item's words without their
        /// dots (RebarXIssuesTab's CheckingText and WaitingText), so the bars never say a check runs where none does (#1438
        /// round 6, review A should 2).
        /// </summary>
        internal const string CheckingName = "Checking for issues";

        /// <inheritdoc cref="CheckingName"/>
        internal const string WaitingName = "Waiting to read the tables";

        // A tick of the rows' measuring threw: logged and said, never lost, as a fill's throw is; the next set fills again
        // (round 4). The rows were updated before it, so it says only their heights (round 5, review B optional 4).
        private void MeasureFailed(Exception ex)
        {
            if (IsDisposed) return;
            _stale = true;
            _options.Log?.Error("The findings list could not measure its rows.", ex);
            MockLook.Log((FindForm()?.Text ?? "?") + ": THE LIST'S MEASURE FAILED: " + ex.GetType().Name + ": " + ex.Message);
            Say(_grid.Items.Count == 1 ? NotSizedOneText : NotSizedText);
        }

        // Every row stands at its height again: a note that some couldn't be sized no longer holds, so it goes, whatever sized
        // them, a new width or the next set (#1438 round 6, review B optional 5).
        private void RowsSized()
        {
            if (Note == NotSizedText || Note == NotSizedOneText) Say(null);
        }

        private void Fill(bool remake = false)
        {
            var mockWatch = System.Diagnostics.Stopwatch.StartNew();
            try { MockFillBody(remake); }
            catch (Exception ex)
            {
                // MOCK: a capture whose list caught a failed fill says so in MBI_MOCK_LOG (round 4, A S2).
                MockLook.Log((FindForm()?.Text ?? "?") + ": THE LIST'S FILL FAILED: " + ex.GetType().Name + ": " + ex.Message);
                throw;
            }
            finally
            {
                MockLook.LastFillMs = mockWatch.Elapsed.TotalMilliseconds;
                MockLook.LastFillRows = _grid.Items.Count;
            }
        }

        private void MockFillBody(bool remake)
        {
            FindingSet set = _findings.Current;
            bool checkedOnce = set.InputFingerprint != null;
            // The tables were never read: no check has started, and the list says so at once (#1438 round 4).
            bool unread = !checkedOnce && _options.TablesRead != null && !_options.TablesRead();
            // The note that the checks are taking long stays through a remake while they still have not answered (round 3).
            bool slow = _noAnswer && !checkedOnce && !unread;
            if (checkedOnce || unread != _unread) _waitNoteClosed = false;
            // The bars are made again when the tables are read at last: the still bars that waited give way to bars that say a
            // check runs, and pulse where Windows animates (#1438 round 6, review A should 2).
            bool barsChange = unread != _unread;
            _unread = unread;
            _stale = false;
            _noAnswer = slow;
            List<FindingItem> items = checkedOnce
                ? Ordered(set).Select(f => MockLook.PlainTitles ? MockLook.Plain(f) : f).Select(f => new FindingItem(f, PlaceOf(f), CanGoTo(f))).ToList()
                : new List<FindingItem>();
            bool failed = checkedOnce && set.ChecksFailed && !MockLook.NoFailedLine;
            bool hadFocus = ContainsFocus;
            bool hadRows = _grid.Items.Count > 0;
            // A press of Check again is answered by the next set: the banner is made again, pressable, and said again.
            bool answered = _checkingAgain;
            _checkingAgain = false;
            SuspendLayout();
            try
            {
                _grid.Show(items);
                _grid.Visible = items.Count > 0;
                string failedText = !failed ? null : items.Count > 0 ? _options.ChecksFailedText : _options.ChecksFailedNoneText;
                // While the list waits: the note that the tables are not read, or that the checks are taking long, unless its ×
                // closed it (round 4).
                string waiting = _waitNoteClosed ? null : unread ? UnreadText : slow ? NoAnswerText : null;
                if (waiting != null) PutFailed(waiting, remake, BannerKind.Info);
                else PutFailed(failedText, remake || answered);
                // A note is about the set its press was made on.
                Note = null;
                PutNote();
                Control state = !checkedOnce ? new SkeletonRows(this, unread)
                    : items.Count == 0 && !failed ? (Control)Empty()
                    : null;
                Replace(ref _state, state, remake || barsChange);
                MockDetail();
            }
            finally
            {
                ResumeLayout(false);
            }
            Arrange();
            // The focus was on a row, or a banner's button, that went: it goes to the banner's button where there is one, else
            // to the rows where there are some (round 4), else to the list's tab, which the window gives it (FocusLeft), whatever
            // the order Tab takes through the pane (#1438 round 3). The grid, hidden, may keep it where nothing else in the
            // form takes it: that is lost too.
            bool lost = hadFocus && (!ContainsFocus || (!_grid.Visible && _grid.ContainsFocus));
            if (lost && (_failed == null || !_failed.SelectNextControl(_failed, true, true, true, false))) HandTheFocusOn();
            // The last row went: the empty state is said, as a banner is (round 3).
            if (hadRows && items.Count == 0 && _state is EmptyState && Visible) Announce(EmptyText);
            // Before the first set the list waits for the checks' answer, once, from when the tables are read; a set ends the
            // wait (round 4). Check again starts none: its button waits, unpressable, for the set that answers it (round 3).
            if (!checkedOnce && !unread && !slow && !_wait.Enabled) _wait.Start();
            else if (checkedOnce || unread) _wait.Stop();
        }

        // Tells UI Automation the words without moving the focus, as a banner does (BannerBar.Announce): Narrator reads a
        // notification from a list that has a window; the words are kept for a test either way.
        private void Announce(string text)
        {
            LastAnnouncement = text;
            if (IsHandleCreated)
                AccessibilityObject.RaiseAutomationNotification(AutomationNotificationKind.Other,
                                                                AutomationNotificationProcessing.ImportantMostRecent, text);
        }

        // The checks have not answered in time: a note says they are taking long, over the skeleton, which stays as the list
        // still waits. Nothing is offered to press, and the set that comes later replaces the note (Fill). A tick that throws
        // is logged and said, as a fill's is (#1438 round 3).
        private void OnNoAnswer(object sender, EventArgs e)
        {
            _wait.Stop();
            if (IsDisposed || _unread || _findings.Current.InputFingerprint != null) return;
            try
            {
                _noAnswer = true;
                SuspendLayout();
                try
                {
                    if (!_waitNoteClosed) PutFailed(NoAnswerText, true, BannerKind.Info);
                }
                finally
                {
                    ResumeLayout(false);
                }
                Arrange();
            }
            catch (Exception ex)
            {
                _stale = true;
                _options.Log?.Error("The findings list could not say the checks are taking long.", ex);
                Say(NotUpdatedText);
            }
        }

        // The banner at the top: the module's checks gave nothing (StopsWork, with Check again), or the list waits for the
        // tables or the checks (Info, with only its ×, which closes it: round 4). Made again when its words change, at a
        // remake, and when it answers a press of Check again; said only by a list a tab shows (round 3).
        private void PutFailed(string text, bool again, BannerKind kind = BannerKind.StopsWork)
        {
            if (text != null && _failed != null && !again && string.Equals(text, _failedText, StringComparison.Ordinal)) return;
            if (_failed != null)
            {
                Controls.Remove(_failed);
                _failed.Dispose();
                _failed = null;
            }
            _failedText = text;
            if (text == null) return;
            BannerOffersCheckAgain = _options.CheckAgain != null && kind == BannerKind.StopsWork;
            var actions = !BannerOffersCheckAgain ? null : new[]
            {
                new PageAction(CheckAgainId, CheckAgainText, null,
                               new ButtonAction(CheckAgain, () => !_checkingAgain, () => CheckingAgainText)),
            };
            _failed = new BannerBar(_theme, _theme.Page, new PageBanner(FailedId, text, kind, actions), (id, focused) => CloseWaitNote(focused), _dpi)
            {
                Name = FailedId,
                TabIndex = 0,
            };
            Controls.Add(_failed);
            if (Visible) _failed.Announce();
        }

        // Check again starts no wait: its button stays unpressable, saying the checks are running again, until the set that
        // answers it, however long the run takes; the failed set's words stay above its rows meanwhile (#1438 round 3).
        // A button that can't be pressed can't keep the focus either, and Windows would give it to whatever follows the
        // list in the window (round 4's keys walk): so before the press turns it unpressable (ActionButton.Read), the focus
        // goes to the rows the failed set still lists, else to the list's tab, as when the last row goes; and the words are
        // said, as the button can no longer say them.
        internal void CheckAgain()
        {
            if (_failed != null && _failed.ContainsFocus) HandTheFocusOn();
            _checkingAgain = true;
            _options.CheckAgain?.Invoke();
            if (Visible) Announce(CheckingAgainText);
        }

        // The × of the note that the list waits for the tables or the checks: the note goes, and stays gone until the list's
        // state changes; the skeleton stays, as the list still waits. A × that held the focus hands it on first, as Check again
        // does (#1438 round 4). The bar posts its close, so it is no longer pressing when it goes.
        private void CloseWaitNote(bool focused)
        {
            if (IsDisposed || _failed == null || BannerOffersCheckAgain) return;
            _waitNoteClosed = true;
            if (focused || _failed.ContainsFocus) HandTheFocusOn();
            SuspendLayout();
            try
            {
                PutFailed(null, false);
            }
            finally
            {
                ResumeLayout(false);
            }
            Arrange();
        }

        // Where the focus goes when what held it went, or can no longer hold it: the rows where there are some, else the list's
        // tab, which the window gives it (FocusLeft), else whatever follows the list (#1438 rounds 3 and 4).
        private void HandTheFocusOn()
        {
            if (_grid.Visible && _grid.Items.Count > 0 && _grid.Focus()) return;
            if (FocusLeft != null) FocusLeft(this, EventArgs.Empty);
            else FindForm()?.SelectNextControl(this, true, true, true, true);
        }

        private void PutNote()
        {
            if (_note != null)
            {
                Controls.Remove(_note);
                _note.Dispose();
                _note = null;
            }
            if (Note == null) return;
            _note = new BannerBar(_theme, _theme.Page, new PageBanner(NoteId, Note, BannerKind.Warning), (id, focused) =>
            {
                Say(null);
                if (focused && _grid.Visible) _grid.Focus();
            }, _dpi)
            {
                Name = NoteId,
                TabIndex = 1,
            };
            Controls.Add(_note);
            _note.Announce();
        }

        // Keeps the part that is the same kind as before, unless a remake asks for a new one.
        private void Replace(ref Control held, Control next, bool remake)
        {
            if (held != null && next != null && held.GetType() == next.GetType() && !remake)
            {
                next.Dispose();
                return;
            }
            if (held != null)
            {
                Controls.Remove(held);
                held.Dispose();
            }
            held = next;
            if (next != null) Controls.Add(next);
        }

        private EmptyState Empty() => new EmptyState(_theme, _theme.Page, EmptyText, null, null, null, _heading, _dpi) { Name = "Issues.empty", TabIndex = 3 };

        private string PlaceOf(Finding finding)
        {
            string place = _place?.Invoke(finding);
            return string.IsNullOrWhiteSpace(place) ? null : place;
        }

        private bool CanGoTo(Finding finding) => _options.CanGoTo == null || _options.CanGoTo(finding);

        // Errors, then Warnings, then Info; each kind by its title, as Supabase sorts (localeCompare: the current culture).
        private static IEnumerable<Finding> Ordered(FindingSet set) =>
            set.Findings.OrderBy(f => Rank(f.Severity)).ThenBy(f => f.Title ?? string.Empty, StringComparer.CurrentCulture);

        private static int Rank(Severity severity) =>
            severity == Severity.Error ? 0 : severity == Severity.Warning ? 1 : severity == Severity.Info ? 2 : 3;

        // The banners one under another at the list's width, then the grid, or the empty state or the skeleton, in what is
        // left.
        private void Arrange()
        {
            if (_arranging || IsDisposed) return;
            _arranging = true;
            try
            {
                int width = ClientSize.Width, y = 0;
                foreach (BannerBar banner in new[] { _failed, _note })
                {
                    if (banner == null) continue;
                    int h = banner.HeightFor(width);
                    banner.SetBounds(0, y, width, h);
                    y += h;
                }
                int rest = Math.Max(0, ClientSize.Height - y);
                _grid.SetBounds(0, y, width, rest);
                // 48: the session's own least height, so the empty state keeps its words at the shortest pane.
                _state?.SetBounds(0, y, width, Math.Max(Px(48), rest));
                _mockDetail?.SetBounds(0, 0, width, ClientSize.Height);
            }
            finally
            {
                _arranging = false;
            }
        }

        private void OnChosen(FindingItem item) => Chosen?.Invoke(this, new FindingEventArgs(item.Finding));

        private void MakeFonts()
        {
            _text = new Font(mbi.platform.drawing.SceneRenderer.LabelTypeface, Px(TextSize), FontStyle.Regular, GraphicsUnit.Pixel);
            _heading = new Font(mbi.platform.drawing.SceneRenderer.LabelTypeface, Px(HeadingSize), FontStyle.Regular, GraphicsUnit.Pixel);
            // Each font is kept until the list goes: one freed at a DPI change could still be drawn by a paint already queued.
            _fonts.Add(_text);
            _fonts.Add(_heading);
        }

        private Bitmap Icon(string name, Color colour)
        {
            string key = name + "|" + colour.ToArgb().ToString(System.Globalization.CultureInfo.InvariantCulture);
            Bitmap icon;
            if (!_icons.TryGetValue(key, out icon))
            {
                icon = LucideIcons.Draw(name, colour, _dpi);
                _icons[key] = icon;
            }
            return icon;
        }

        private void FreeIcons()
        {
            foreach (Bitmap icon in _icons.Values) icon.Dispose();
            _icons.Clear();
        }

        private int Px(int logical) => DpiScale.ToPixels(logical, _dpi);

        private static BannerKind KindOf(Severity severity) =>
            severity == Severity.Error ? BannerKind.StopsWork : severity == Severity.Warning ? BannerKind.Warning : BannerKind.Info;

        /// <summary>The kind's word, for a row's accessible name: Error, Warning or Info.</summary>
        internal static string WordOf(Severity severity) =>
            severity == Severity.Error ? "Error" : severity == Severity.Warning ? "Warning" : "Info";

        /// <summary>
        /// A row's accessible name: its kind, then its title, as the sign is seen before the words; the title alone where it
        /// already says its kind as a word, as the checks' own titles do ("Z-02 Error (type P4, role longitudinal)"), so a
        /// screen reader does not say it twice (#1438 round 1).
        /// </summary>
        internal static string NameOf(Finding finding)
        {
            string kind = WordOf(finding.Severity), title = finding.Title ?? string.Empty;
            return title.Split(' ', '(', ')', ',', ':', ';', '.').Contains(kind, StringComparer.Ordinal) ? title : kind + ": " + title;
        }

        // The height of words at a width, with the list's flags.
        private int Measure(string text, Font font, int width) =>
            string.IsNullOrEmpty(text) || width <= 0 ? 0
                : TextRenderer.MeasureText(text, font, new Size(width, int.MaxValue), Words).Height;

        // The words' column: after the sign and its gap, and before the chevron and its gap where the row has one.
        private int WordsLeft => Px(PadX) + Px(Sign) + Px(Gap);

        private int WordsWidth(int width, bool chevron) =>
            Math.Max(0, width - WordsLeft - (chevron ? Px(ChevronGap) + Px(Sign) : 0) - Px(PadX));

        // The first line's box: the sign's height or the title's first line, whichever is taller; the sign and the line are
        // both centred in it.
        private int LineBox(int titleHeight) => Math.Max(Px(Sign), Math.Min(titleHeight, _text.Height));

        // A row's height at a width: its padding, the title, each line under it, and the line under the row.
        /// <summary>
        /// A mark's colour on its row: its own, and on a hovered row its own only where it still reads on the hover fill
        /// (WCAG 2.2 1.4.3 for words, 4.5:1; 1.4.11 for the signs, 3:1). Elsewhere it takes the hovered title's colour,
        /// and the sign's shape still tells its kind (1.4.1). In a contrast theme every mark takes it, as Windows pairs
        /// Highlight with HighlightText; in a pack, where its colour falls short (Mint light's Warning sign, 2.80:1).
        /// </summary>
        private Color Ink(Color colour, bool hot, double need)
        {
            if (!hot) return colour;
            if (_theme.IsContrast) return _theme.HoverForeground;
            return PackColours.ContrastRatio(colour, _theme.Hover) >= need ? colour : _theme.HoverForeground;
        }

        private int HeightOf(FindingItem item, int width)
        {
            if (MockLook.Truncate) return MockCutHeight(item, width);
            int words = WordsWidth(width, item.CanGoTo);
            int titleHeight = Measure(item.Finding.Title, _text, words);
            int box = LineBox(titleHeight);
            int h = Math.Max(box, (box - Math.Min(titleHeight, _text.Height)) / 2 + titleHeight);
            foreach (string line in item.Lines) h += Px(LineGap) + Measure(line, _text, words);
            return Px(PadY) + h + Px(PadY) + 1;
        }

        /// <summary>
        /// The colour of a row's lines under its title, the Detail and the place: concept v26's --fg3 (.ct small,
        /// v26.html:141), which is the window's InactiveForeground, as the content takes v26 for its floor (#1438 round 8, from
        /// the UI lane's read: FR-C21, #1599 -7975100398). On a hovered row the Ink rule keeps 4.5:1: in Clay light it measures
        /// 4.16:1 on the hover fill, so a hovered row's lines take the hover foreground. In a contrast theme the lines keep
        /// WindowText: Windows keeps GrayText for disabled text.
        /// </summary>
        internal Color LinesInk(bool hot) => Ink(_theme.IsContrast ? _theme.Foreground : _theme.InactiveForeground, hot, 4.5);

        private void PaintRow(Graphics g, Rectangle bounds, FindingItem item, bool hot, bool focused, bool last)
        {
            if (MockLook.Truncate)
            {
                MockPaintCut(g, bounds, item, hot, focused);
                return;
            }
            WindowTheme theme = _theme;
            // Supabase's text button: the hover takes accent and the foreground (hover:bg-accent, hover:text-foreground), and
            // the chevron its text-foreground-lighter (AdvisorPanelBody.tsx@86c813ec:118, 152; compat.css@86c813ec:17). The
            // lines under the title take concept v26's --fg3 (LinesInk).
            using (var fill = new SolidBrush(hot ? theme.Hover : theme.Background)) g.FillRectangle(fill, bounds);
            int padY = Px(PadY), padX = Px(PadX), sign = Px(Sign);
            int left = bounds.Left + WordsLeft, words = WordsWidth(bounds.Width, item.CanGoTo);
            int titleHeight = Measure(item.Finding.Title, _text, words);
            int firstLine = Math.Min(titleHeight, _text.Height);
            int box = LineBox(titleHeight);
            int top = bounds.Top + padY;
            BannerKind kind = KindOf(item.Finding.Severity);
            g.DrawImage(Icon(BannerBar.IconOf(kind), Ink(theme.Page.Icon(kind), hot, 3.0)), bounds.Left + padX, top + (box - sign) / 2, sign, sign);
            int titleTop = top + (box - firstLine) / 2;
            TextRenderer.DrawText(g, item.Finding.Title, _text, new Rectangle(left, titleTop, words, titleHeight),
                                  hot ? theme.HoverForeground : theme.Foreground, Words);
            int y = Math.Max(top + box, titleTop + titleHeight);
            foreach (string line in item.Lines)
            {
                int h = Measure(line, _text, words);
                y += Px(LineGap);
                TextRenderer.DrawText(g, line, _text, new Rectangle(left, y, words, h), LinesInk(hot), Words);
                y += h;
            }
            if (item.CanGoTo)
                g.DrawImage(Icon("chevron-right", Ink(theme.InactiveForeground, hot, 3.0)), bounds.Right - padX - sign, bounds.Top + (bounds.Height - 1 - sign) / 2, sign, sign);
            // A line under each row but the last, as concept v26's table draws them (.ct td, v26.html:140; FR-B19).
            if (!last)
                using (var line = new SolidBrush(theme.Border)) g.FillRectangle(line, bounds.Left, bounds.Bottom - 1, bounds.Width, 1);
            // Keyboard focus: the window's 2 DIP ring in the pack's ring role (WindowRenderer.DrawFocus); on a hovered row it
            // keeps 3:1 on the hover fill as the row's marks do, and takes HighlightText over Highlight in a contrast theme
            // (#1438 round 2; the ring's forms: #1542).
            if (focused)
            {
                int ring = Math.Max(1, Px(2));
                using (var pen = new Pen(Ink(theme.Focus, hot, 3.0), ring) { Alignment = System.Drawing.Drawing2D.PenAlignment.Inset })
                    g.DrawRectangle(pen, bounds.Left, bounds.Top, bounds.Width, bounds.Height - 1);
            }
        }

        /// <summary>A finding as its row shows it: the finding, the line of where it is, and whether the row goes there.</summary>
        internal sealed class FindingItem
        {
            internal FindingItem(Finding finding, string place, bool canGoTo)
            {
                Finding = finding;
                Place = place;
                CanGoTo = canGoTo;
                // MOCK: D8 B adds the kind's phrase as a last line (MockLook.EffectLine).
                Lines = MockLook.WithEffect(finding, new[] { finding.Detail, place }.Where(t => !string.IsNullOrWhiteSpace(t)).ToArray());
            }

            internal Finding Finding { get; }

            internal string Place { get; }

            internal bool CanGoTo { get; }

            // The muted lines under the title: the finding's detail, then where it is.
            internal IReadOnlyList<string> Lines { get; }
        }

        /// <summary>
        /// The list itself: a DataGridView of one column that only shows, whose cells the list draws. Tab enters and leaves
        /// it as one stop (StandardTab); Up, Down, Page Up and Page Down move as the grid does, Home and
        /// End to the first and the last row, and Enter and Space choose the row.
        /// </summary>
        internal sealed partial class FindingsGrid : DataGridView
        {
            private readonly FindingsList _list;
            private IReadOnlyList<FindingItem> _items = new FindingItem[0];
            private int _hot = -1;
            private int _ring = -1;
            private int _measuredWidth = -1;

            internal FindingsGrid(FindingsList list)
            {
                _list = list;
                _step.Tick += OnStepTick;
                DoubleBuffered = true;
                AllowUserToAddRows = false;
                AllowUserToDeleteRows = false;
                AllowUserToResizeRows = false;
                AllowUserToResizeColumns = false;
                AllowUserToOrderColumns = false;
                ReadOnly = true;
                MultiSelect = false;
                SelectionMode = DataGridViewSelectionMode.FullRowSelect;
                EditMode = DataGridViewEditMode.EditProgrammatically;
                ColumnHeadersVisible = false;
                RowHeadersVisible = false;
                BorderStyle = BorderStyle.None;
                CellBorderStyle = DataGridViewCellBorderStyle.None;
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
                AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.None;
                // Virtual mode: the rows are the grid's shared rows, and each row's height comes from RowHeightInfoNeeded, so a
                // list of any length is made by a count, and its heights are set by one pass with no row made again. A row
                // given its own height is no longer shared (Microsoft Learn, "Best practices for scaling the Windows Forms
                // DataGridView control"; #1438 round 5, review B should 2). The cells paint from the row's item, not a value.
                VirtualMode = true;
                ScrollBars = ScrollBars.Vertical;
                StandardTab = true;
                ShowCellToolTips = false;
                ShowCellErrors = false;
                ShowRowErrors = false;
                AccessibleName = "Issues";
                Columns.Add(new DataGridViewColumn(new FindingCell())
                {
                    Name = "Issue",
                    AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
                    SortMode = DataGridViewColumnSortMode.NotSortable,
                    ReadOnly = true,
                });
                ApplyTheme();
                MockColumns();
            }

            internal IReadOnlyList<FindingItem> Items => _items;

            /// <summary>Whether a row is the last, which draws no line under it, as concept v26's table (FR-B19).</summary>
            internal bool IsLast(int row) => row == _items.Count - 1;

            /// <summary>The rows the last set painted again because it changed which row is last, for a test.</summary>
            internal int[] LastRepainted { get; private set; } = new int[0];

            // The row that was last and the row that is last now paint again, so the one gains its line and the other loses it:
            // Update paints only the rows whose findings changed.
            private void RepaintLast(int was, int now)
            {
                LastRepainted = was == now ? new int[0] : new[] { was, now }.Where(r => r >= 0 && r < Rows.Count).ToArray();
                foreach (int row in LastRepainted) InvalidateRow(row);
            }

            internal FindingsList List => _list;

            internal int HotRow => _hot;

            internal bool Cues => ShowFocusCues;

            /// <summary>
            /// Whether the row draws the focus ring: the current row whenever the list has the keyboard's focus, whether or not
            /// Windows shows focus cues yet, as the window's rule asks of every part with the focus (#149 -7800403240) and the
            /// strips and the canvas draw it; the list draws no selection that would show the row otherwise (#1438 round 3).
            /// </summary>
            internal bool RingOn(int row) => Focused && row == CurrentCellAddress.Y;

            internal FindingItem ItemAt(int row) => row >= 0 && row < _items.Count ? _items[row] : null;

            internal void ApplyTheme()
            {
                WindowTheme theme = _list._theme;
                BackgroundColor = theme.Background;
                GridColor = theme.Border;
                DefaultCellStyle.BackColor = theme.Background;
                DefaultCellStyle.ForeColor = theme.Foreground;
                DefaultCellStyle.SelectionBackColor = theme.Background;
                DefaultCellStyle.SelectionForeColor = theme.Foreground;
                AskForNativeParts();
                Invalidate();
            }

            /// <summary>
            /// Shows the items. Where the rows kept stay in their order and few rows come, go or change their height, only those
            /// are touched: the others are left as they are, as a row's words are read from the items when it paints. Otherwise
            /// the rows are made again, as a count of shared rows whose heights the grid asks for, and it lays itself out once:
            /// each row touched lays the whole grid out again (#1438 round 4, cost; round 5, review B should 2). The focused row
            /// stays on its finding while the finding stays, else on the row in its place; the first row shown stays where it can.
            /// </summary>
            internal void Show(IReadOnlyList<FindingItem> items)
            {
                IReadOnlyList<FindingItem> before = _items;
                IReadOnlyList<FindingItem> after = items ?? new FindingItem[0];
                _hot = -1;
                _ring = -1;
                // The rows on screen are measured now, FewRows at most, so a set's rows come at their heights there; the rest
                // are measured a slice at a time after, each on a tick of the grid's timer, so the window takes keys and paints
                // between them (round 5, the freeze rule; PostStep). The fill's own task stays the rows on screen and a count
                // of rows (#1438 round 5, review B should 2).
                int width = RowsWidth();
                bool known = MeasureSlice(after, width, FewRows, TopAfter(after));
                KeepPlace(() =>
                {
                    if (MockRows(after)) return;
                    // MOCK: which way the set came in, for MBI_MOCK_LOG (round 6, B should 2).
                    bool mockSettled = _settled && width == _measuredWidth;
                    if (Update(before, after, width)) MockLook.LastFillPath = "touched only its rows";
                    else
                    {
                        Remake(after, width);
                        MockLook.LastFillPath = "made the rows again" + (mockSettled ? string.Empty : ", the measuring before it unfinished");
                    }
                });
                RepaintLast(before.Count - 1, after.Count - 1);
                // A set that brings the scroll bar, or takes it away, changes the rows' width after they were measured: the rows
                // on screen are measured again at the width they have now and take those heights, so none paints at a height
                // measured for another width (round 6, review B optional 4).
                int now = RowsWidth();
                if (now > 0 && now != width)
                {
                    width = now;
                    known = MeasureSlice(_items, width, FewRows);
                    if (known)
                    {
                        ApplyHeights(width);
                        return;
                    }
                    ShowOnScreen(width);
                }
                if (known) Settle(width);
                else
                {
                    _settled = false;
                    PostStep();
                }
            }

            /// <summary>
            /// The most rows a set or a width touches one by one; more are made again in one pass, as each row touched lays the
            /// grid out again. The session's own value (#1438 round 4, cost).
            /// </summary>
            internal const int FewRows = 16;

            /// <summary>Measures a row's words at a width in place of the list's own, for a test.</summary>
            internal Func<FindingItem, int, int> HeightOf;

            /// <summary>How many rows' words were measured, for a test.</summary>
            internal int Measures { get; private set; }

            /// <summary>
            /// The longest a slice of the rows' measuring holds the window's thread: it stops once this much time has passed,
            /// having measured one row at least. Under the 50 ms from which the W3C's Long Tasks API counts a task as long
            /// (w3c.github.io/longtasks); the 30 ms is the session's own (#1438 round 5, the freeze rule). A test sets 0.
            /// </summary>
            internal int SliceBudgetMs { get; set; } = 30;

            /// <summary>The most rows one slice measured, for a test.</summary>
            internal int LongestSlice { get; private set; }

            /// <summary>
            /// The most rows a tick had measured when it gave every row its height, for a test: none, as the heights take a tick
            /// of their own (#1438 round 6).
            /// </summary>
            internal int RowsMeasuredInTheHeightsTick { get; private set; }

            // How many rows the last slice measured.
            private int _sliceMeasured;

            /// <summary>The height row <paramref name="i"/> was given, for a test.</summary>
            internal int GivenHeight(int i) => _given[i];

            /// <summary>The rows' width now, for a test.</summary>
            internal int RowsWidthNow => RowsWidth();

            /// <summary>Whether the measuring's timer runs, for a test.</summary>
            internal bool Measuring => _step.Enabled;

            /// <summary>How many first slices the grid's windows posted, for a test.</summary>
            internal int FirstSlicesPosted { get; private set; }

            // The row the grid shows first once a set's rows are in: KeepPlace keeps the first row shown on its finding while the
            // finding stays, else at its index (round 6, review B optional 4; round 7, review B optional 3).
            private int TopAfter(IReadOnlyList<FindingItem> after)
            {
                string topKey = ItemAt(FirstDisplayedScrollingRowIndex)?.Finding.Key;
                if (topKey != null)
                    for (int i = 0; i < after.Count; i++)
                        if (string.Equals(after[i].Finding.Key, topKey, StringComparison.Ordinal)) return i;
                return Math.Min(Math.Max(0, FirstDisplayedScrollingRowIndex), Math.Max(0, after.Count - 1));
            }

            // Runs a change of the rows, then puts the focused row back on its finding while the finding stays, else on the row
            // in its place, and the first row shown the same way, as TopAfter measured it: a grid whose rows are made again shows
            // from its first row (round 7, review B optional 3).
            private void KeepPlace(Action change)
            {
                string currentKey = ItemAt(CurrentCellAddress.Y)?.Finding.Key;
                int currentAt = CurrentCellAddress.Y;
                string topKey = ItemAt(FirstDisplayedScrollingRowIndex)?.Finding.Key;
                int topAt = FirstDisplayedScrollingRowIndex;
                change();
                if (_items.Count == 0) return;
                var at = new Dictionary<string, int>(_items.Count, StringComparer.Ordinal);
                for (int i = 0; i < _items.Count; i++) at[_items[i].Finding.Key] = i;
                int current;
                if (currentKey == null || !at.TryGetValue(currentKey, out current)) current = currentAt < 0 ? -1 : Math.Min(currentAt, _items.Count - 1);
                if (current >= 0 && current != CurrentCellAddress.Y) CurrentCell = Rows[current].Cells[0];
                int top;
                if (topKey == null || !at.TryGetValue(topKey, out top)) top = topAt < 0 ? -1 : Math.Min(topAt, _items.Count - 1);
                if (top >= 0 && top < Rows.Count && top != FirstDisplayedScrollingRowIndex) FirstDisplayedScrollingRowIndex = top;
            }

            // Touches only the rows that came, went or changed their height, where the rows kept are in the same order and the
            // rows touched are few: whether it did.
            private bool Update(IReadOnlyList<FindingItem> before, IReadOnlyList<FindingItem> after, int width)
            {
                if (before.Count == 0 || after.Count == 0 || Rows.Count != before.Count || width != _measuredWidth) return false;
                var afterAt = new Dictionary<string, int>(after.Count, StringComparer.Ordinal);
                for (int i = 0; i < after.Count; i++) afterAt[after[i].Finding.Key] = i;
                var beforeAt = new Dictionary<string, int>(before.Count, StringComparer.Ordinal);
                for (int i = 0; i < before.Count; i++) beforeAt[before[i].Finding.Key] = i;
                if (afterAt.Count != after.Count || beforeAt.Count != before.Count) return false;
                int touched = 0, last = -1;
                foreach (FindingItem item in before)
                {
                    int at;
                    if (!afterAt.TryGetValue(item.Finding.Key, out at)) touched++;
                    else if (at <= last) return false;   // a kept row moved
                    else last = at;
                }
                var heights = new int[after.Count];
                for (int i = 0; i < after.Count && touched <= FewRows; i++)
                {
                    int was;
                    bool kept = beforeAt.TryGetValue(after[i].Finding.Key, out was);
                    heights[i] = Known(after[i], width);
                    if (!kept || (heights[i] > 0 && _given[was] != heights[i])) touched++;
                }
                if (touched > FewRows) return false;
                _items = after;
                // The rows that went, from the last; then the rows that came, from the first: each index is then the one it ends at.
                for (int i = before.Count - 1; i >= 0; i--)
                {
                    if (afterAt.ContainsKey(before[i].Finding.Key)) continue;
                    _given.RemoveAt(i);
                    Rows.RemoveAt(i);
                }
                int changed = -1;
                for (int i = 0; i < after.Count; i++)
                {
                    if (!beforeAt.ContainsKey(after[i].Finding.Key))
                    {
                        _given.Insert(i, heights[i]);
                        Rows.Insert(i, 1);
                    }
                    else if (heights[i] > 0 && _given[i] != heights[i])
                    {
                        _given[i] = heights[i];
                        if (changed < 0) changed = i;
                    }
                }
                if (changed >= 0) UpdateRowHeightInfo(changed, true);
                return true;
            }

            // Makes the rows again: as many shared rows as items, each at its height at the rows' width where it is known; a row
            // not measured yet at the template's height, until the measuring reaches it. The grid lays itself out once.
            private void Remake(IReadOnlyList<FindingItem> after, int width)
            {
                var given = new List<int>(after.Count);
                for (int i = 0; i < after.Count; i++) given.Add(Known(after[i], width));
                _items = after;
                _given = given;
                Rows.Clear();
                if (after.Count > 0) Rows.Add(after.Count);
            }

            // The height each row stands at, by its index; 0 for the template's (virtual mode).
            private List<int> _given = new List<int>();

            // A row's height, from the heights the rows stand at, as the grid asks for it (virtual mode).
            protected override void OnRowHeightInfoNeeded(DataGridViewRowHeightInfoNeededEventArgs e)
            {
                base.OnRowHeightInfoNeeded(e);
                int given = e.RowIndex >= 0 && e.RowIndex < _given.Count ? _given[e.RowIndex] : 0;
                e.MinimumHeight = RowTemplate.MinimumHeight;
                e.Height = Math.Min(MaxRowHeight, Math.Max(RowTemplate.MinimumHeight, given > 0 ? given : RowTemplate.Height));
            }

            // The tallest a row may be: the grid's own limit (DataGridViewBand's maximum thickness).
            private const int MaxRowHeight = 65536;

            // The height a row stands at now.
            private int HeightAt(int row) =>
                Math.Max(RowTemplate.MinimumHeight, row < _given.Count && _given[row] > 0 ? _given[row] : RowTemplate.Height);

            // A row's height at a width where it was measured there, else 0: nothing is measured here.
            private int Known(FindingItem item, int width)
            {
                int h;
                return width > 0 && _heights.TryGetValue(HeightKey(item, width), out h) ? Math.Max(RowTemplate.MinimumHeight, h) : 0;
            }

            // Measures the rows whose height at this width is not known, from the first row on screen on, until the slice's time
            // is spent or it has measured most, one row at least: whether every row's height is then known (round 5).
            private bool MeasureSlice(IReadOnlyList<FindingItem> items, int width, int most = int.MaxValue, int from = -1)
            {
                // A slice that measures nothing says so, so the heights' tick comes and the timer stops: an empty list once
                // ticked on, as the last count stood (round 6, review B optional 3).
                _sliceMeasured = 0;
                if (items.Count == 0) return true;
                if (width <= 0) return false;
                long start = System.Diagnostics.Stopwatch.GetTimestamp(), budget = SliceBudgetMs * System.Diagnostics.Stopwatch.Frequency / 1000;
                int first = Math.Min(Math.Max(0, from >= 0 ? from : FirstDisplayedScrollingRowIndex), items.Count - 1), measured = 0;
                bool known = true;
                for (int n = 0; n < items.Count; n++)
                {
                    FindingItem item = items[(first + n) % items.Count];
                    string key = HeightKey(item, width);
                    if (_heights.ContainsKey(key)) continue;
                    if (measured > 0 && (measured >= most || System.Diagnostics.Stopwatch.GetTimestamp() - start >= budget))
                    {
                        known = false;
                        break;
                    }
                    _heights[key] = HeightOf != null ? HeightOf(item, width) : _list.HeightOf(item, width);
                    Measures++;
                    measured++;
                }
                LongestSlice = Math.Max(LongestSlice, measured);
                _sliceMeasured = measured;
                return known;
            }

            // Every row stands at its height at this width: the heights kept are only the rows shown, so the store never
            // outgrows the list.
            private void Settle(int width)
            {
                var kept = new Dictionary<string, int>(_items.Count, StringComparer.Ordinal);
                foreach (FindingItem item in _items)
                {
                    string key = HeightKey(item, width);
                    int h;
                    if (_heights.TryGetValue(key, out h)) kept[key] = h;
                }
                _heights = kept;
                _measuredWidth = width;
                _settled = true;
            }

            // The width the rows are measured at: the column's once the grid has its window, which the window gives it at the
            // pane's width; none before, so the rows a list is made with are measured once, there (#1438 round 4, cost).
            private int RowsWidth() => IsHandleCreated && Columns.Count > 0 ? Columns[0].Width : 0;

            // The measuring's next slice waits for this timer's tick (PostStep). Interval 1: Windows' least, 10 ms
            // (USER_TIMER_MINIMUM), on its clock's ticks.
            private readonly Timer _step = new Timer { Interval = 1 };

            // The first slice after the grid gets its window waits on the window's thread; and whether every row stands at its
            // height at the width last measured.
            private bool _firstPosted;
            private bool _settled;

            /// <summary>Whether every row stands at its height at the rows' width now, for a test.</summary>
            internal bool Settled => _settled && RowsWidth() == _measuredWidth;

            // The heights last measured, by a row's words and the width: a run that changes a few findings measures only
            // them. Each measure keeps only the rows it shows, so the store never outgrows the list (#1438 round 2, cost).
            private Dictionary<string, int> _heights = new Dictionary<string, int>(StringComparer.Ordinal);

            // The fonts changed (a DPI change): no height measured before holds.
            internal void ForgetHeights()
            {
                _heights.Clear();
                _settled = false;
            }

            // A slice of the measuring at the rows' width, on a tick of the grid's timer. Until every row's height there is
            // known, the rows on screen take theirs; once it is, every row takes its own on a tick that measures nothing
            // (ApplyHeights), so no tick holds both a slice and the heights' pass. One tick that held both took 51.2 ms at
            // 1,005 rows, over the 50 ms SliceBudgetMs stays under (#1438 round 6).
            private void Step()
            {
                if (MockLook.TableRows || MockLook.Native) return;   // MOCK: the grid sizes those looks' rows itself.
                int width = RowsWidth();
                if (width <= 0 || (_settled && width == _measuredWidth)) return;
                if (MeasureSlice(_items, width) && _sliceMeasured == 0)
                {
                    ApplyHeights(width);
                    RowsMeasuredInTheHeightsTick = Math.Max(RowsMeasuredInTheHeightsTick, _sliceMeasured);
                    return;
                }
                _settled = false;
                ShowOnScreen(width);
                PostStep();
            }

            // The rows on screen take the heights known so far, those the pane's height shows and a few at most: each set lays
            // the grid out again.
            private void ShowOnScreen(int width)
            {
                int top = Math.Max(0, FirstDisplayedScrollingRowIndex), shown = 0, changed = -1;
                for (int i = top; i < _items.Count && i < top + FewRows && shown < ClientSize.Height; i++)
                {
                    int h = Known(_items[i], width);
                    if (h > 0 && _given[i] != h)
                    {
                        _given[i] = h;
                        if (changed < 0) changed = i;
                    }
                    shown += HeightAt(i);
                }
                if (changed >= 0) UpdateRowHeightInfo(changed, true);
            }

            // Every row's height at this width is known: each row takes its own, and the grid asks for them again from the first
            // row changed, in one pass with one layout (virtual mode); no row is made again.
            private void ApplyHeights(int width)
            {
                int changed = -1;
                for (int i = 0; i < _items.Count; i++)
                {
                    int h = Known(_items[i], width);
                    if (_given[i] == h) continue;
                    _given[i] = h;
                    if (changed < 0) changed = i;
                }
                if (changed >= 0) UpdateRowHeightInfo(changed, true);
                Settle(width);
                _list.RowsSized();
            }

            private static string HeightKey(FindingItem item, int width) =>
                width.ToString(System.Globalization.CultureInfo.InvariantCulture) + "\u0001" + (item.CanGoTo ? "1" : "0") + "\u0001"
                + item.Finding.Title + "\u0001" + string.Join("\u0002", item.Lines);

            // The grid is still sizing its fill column when it says the width changed: a row's height set then throws
            // (InvalidOperationException), and setting one can change the width again, as the scroll bar comes or goes.
            // The rows are measured once that is done, on the next message, a slice at a time; several changes take one
            // measuring. A slice that throws is logged and said, as a fill's is (round 4).
            protected override void OnColumnWidthChanged(DataGridViewColumnEventArgs e)
            {
                base.OnColumnWidthChanged(e);
                PostStep();
            }

            // The next slice waits for a tick of the grid's own timer. Windows hands a timer's message on only once no sent,
            // posted, input or paint message waits (GetMessage's order), so the window takes keys and paints between the
            // slices. A slice posted with BeginInvoke from the slice before it would run in the same dispatch, as WinForms
            // runs a control's marshaled calls until none is left (Control.InvokeMarshaledCallbacks), and the slices would
            // hold the thread as one task (#1438 round 5, review A must 1). Several asks take one tick.
            private void PostStep()
            {
                if (IsHandleCreated && !IsDisposed) _step.Start();
            }

            private void OnStepTick(object sender, EventArgs e)
            {
                _step.Stop();
                RunStep();
            }

            private void RunStep()
            {
                if (IsDisposed) return;
                try
                {
                    // MOCK: each tick's rows, its time and where it started, and each measuring's whole, for MBI_MOCK_LOG
                    // (rounds 5 and 6).
                    var mockWatch = System.Diagnostics.Stopwatch.StartNew();
                    int mockWas = Measures;
                    Step();
                    MockLook.Slice(Measures - mockWas, mockWatch.Elapsed.TotalMilliseconds, RowsWidth(), _settled);
                }
                catch (Exception ex)
                {
                    _list.MeasureFailed(ex);
                }
            }

            // The grid gets its window at the pane's width: its rows are measured then, once (round 4, cost). The first slice
            // runs on the next message, before the window first paints the rows, so the rows on screen are drawn at their
            // heights from the first; the rest wait for the timer's ticks.
            protected override void OnHandleCreated(EventArgs e)
            {
                base.OnHandleCreated(e);
                AskForNativeParts();
                if (_firstPosted) return;
                _firstPosted = true;
                FirstSlicesPosted++;
                BeginInvoke((Action)(() =>
                {
                    _firstPosted = false;
                    RunStep();
                }));
            }

            // The grid's window goes: a call posted to it goes with it (WinForms completes it unrun), and the timer stops. A
            // window made again measures from its first slice (#1438 round 5, review B optional 5). While WinForms makes the
            // window again (RecreatingHandle) it keeps the posted call for the new window, so the call stays counted and the
            // first slice isn't posted twice (round 6, review B optional 4).
            protected override void OnHandleDestroyed(EventArgs e)
            {
                _step.Stop();
                if (!RecreatingHandle) _firstPosted = false;
                base.OnHandleDestroyed(e);
            }

            /// <summary>Stops the measuring's timer.</summary>
            protected override void Dispose(bool disposing)
            {
                if (disposing)
                {
                    _step.Stop();
                    _step.Dispose();
                }
                base.Dispose(disposing);
            }

            // A dark pack asks Windows for Explorer's dark scrollbar, as the table's grid does (TableEditor.AskForNativeParts).
            private void AskForNativeParts()
            {
                IControlThemeApi api = _list._themeApi;
                if (api == null || !IsHandleCreated) return;
                bool dark = _list._theme.IsDark;
                api.SetDarkParts(Handle, dark);
                foreach (Control child in Controls)
                {
                    if (child is ScrollBar) api.SetDarkParts(child.Handle, dark);
                }
            }

            protected override bool ProcessDialogKey(Keys keyData)
            {
                if (keyData == Keys.Enter)
                {
                    ChooseCurrent();
                    return true;
                }
                return base.ProcessDialogKey(keyData);
            }

            protected override bool ProcessDataGridViewKey(KeyEventArgs e)
            {
                if (e.Modifiers == Keys.None && Rows.Count > 0)
                {
                    switch (e.KeyCode)
                    {
                        case Keys.Enter:
                        case Keys.Space:
                            ChooseCurrent();
                            return true;
                        case Keys.Home:
                            CurrentCell = Rows[0].Cells[0];
                            return true;
                        case Keys.End:
                            CurrentCell = Rows[Rows.Count - 1].Cells[0];
                            return true;
                    }
                }
                return base.ProcessDataGridViewKey(e);
            }

            private void ChooseCurrent()
            {
                FindingItem item = ItemAt(CurrentCellAddress.Y);
                if (item != null && item.CanGoTo) _list.OnChosen(item);
            }

            internal void ChooseAt(int row)
            {
                FindingItem item = ItemAt(row);
                if (item != null && item.CanGoTo) _list.OnChosen(item);
            }

            protected override void OnCellMouseClick(DataGridViewCellMouseEventArgs e)
            {
                base.OnCellMouseClick(e);
                if (e.Button == MouseButtons.Left && e.RowIndex >= 0) ChooseAt(e.RowIndex);
            }

            protected override void OnCellMouseEnter(DataGridViewCellEventArgs e)
            {
                base.OnCellMouseEnter(e);
                SetHot(e.RowIndex);
            }

            protected override void OnCellMouseLeave(DataGridViewCellEventArgs e)
            {
                base.OnCellMouseLeave(e);
                SetHot(-1);
            }

            protected override void OnMouseLeave(EventArgs e)
            {
                base.OnMouseLeave(e);
                SetHot(-1);
            }

            // Only a row that goes somewhere is a button: it alone takes the hover and the hand.
            private void SetHot(int row)
            {
                if (ItemAt(row)?.CanGoTo != true) row = -1;
                if (row == _hot) return;
                int old = _hot;
                _hot = row;
                if (old >= 0 && old < Rows.Count) InvalidateRow(old);
                if (row >= 0) InvalidateRow(row);
                Cursor = row >= 0 ? Cursors.Hand : Cursors.Default;
            }

            protected override void OnCurrentCellChanged(EventArgs e)
            {
                base.OnCurrentCellChanged(e);
                Ring();
            }

            protected override void OnGotFocus(EventArgs e)
            {
                base.OnGotFocus(e);
                Ring();
            }

            protected override void OnLostFocus(EventArgs e)
            {
                base.OnLostFocus(e);
                Ring();
            }

            // Draws the ring again where it was and where it is now.
            private void Ring()
            {
                int now = Focused ? CurrentCellAddress.Y : -1;
                if (_ring >= 0 && _ring < Rows.Count) InvalidateRow(_ring);
                _ring = now;
                if (now >= 0 && now < Rows.Count) InvalidateRow(now);
            }
        }

        /// <summary>A row's cell, drawn by the list; its accessible object names the finding and goes to it.</summary>
        private sealed class FindingCell : DataGridViewTextBoxCell
        {
            protected override void Paint(Graphics graphics, Rectangle clipBounds, Rectangle cellBounds, int rowIndex,
                                          DataGridViewElementStates cellState, object value, object formattedValue, string errorText,
                                          DataGridViewCellStyle cellStyle, DataGridViewAdvancedBorderStyle advancedBorderStyle,
                                          DataGridViewPaintParts paintParts)
            {
                var grid = DataGridView as FindingsGrid;
                FindingItem item = grid?.ItemAt(rowIndex);
                if (item == null || MockLook.TableRows || MockLook.Native)
                {
                    base.Paint(graphics, clipBounds, cellBounds, rowIndex, cellState, value, formattedValue, errorText, cellStyle,
                               advancedBorderStyle, paintParts);
                    return;
                }
                grid.List.PaintRow(graphics, cellBounds, item, rowIndex == grid.HotRow, grid.RingOn(rowIndex), grid.IsLast(rowIndex));
            }

            protected override AccessibleObject CreateAccessibilityInstance() => new FindingAccessible(this);

            /// <summary>
            /// A row's accessible object: its name is the kind and the title, its description the lines under them, and its
            /// default action goes to the finding where the row goes somewhere.
            /// </summary>
            private sealed class FindingAccessible : DataGridViewCell.DataGridViewCellAccessibleObject
            {
                internal FindingAccessible(DataGridViewCell owner)
                    : base(owner)
                {
                }

                private FindingsGrid Grid => Owner?.DataGridView as FindingsGrid;

                private FindingItem Item => Grid?.ItemAt(Owner.RowIndex);

                public override string Name
                {
                    get
                    {
                        FindingItem item = Item;
                        return item == null ? base.Name : NameOf(item.Finding);
                    }
                }

                public override string Value
                {
                    get { return Item == null ? base.Value : string.Empty; }
                    set { }
                }

                public override string Description
                {
                    get
                    {
                        FindingItem item = Item;
                        return item == null ? base.Description : string.Join(" ", item.Lines);
                    }
                }

                public override string DefaultAction
                {
                    get
                    {
                        FindingItem item = Item;
                        return item == null ? base.DefaultAction : item.CanGoTo ? "Go to" : string.Empty;
                    }
                }

                public override void DoDefaultAction()
                {
                    if (Item == null)
                    {
                        base.DoDefaultAction();
                        return;
                    }
                    Grid.ChooseAt(Owner.RowIndex);
                }
            }
        }


        /// <summary>
        /// The list before the first run: Supabase's GenericSkeletonLoader, three bars of the window's skeleton. They pulse
        /// as the page's skeleton does, by its own curve and frame (PageArea.Skeleton: Supabase's animate-pulse, opacity 1,
        /// 0.5 at the half, then 1, over 2 seconds), and stand still while Windows' «Animation effects» is off: the
        /// pages' loading look, in the Advisor panel's three bars where a page shows six (#1438 round 5, review A should 1;
        /// round 7, review A optional 2).
        /// </summary>
        private sealed class SkeletonRows : Control
        {
            // GenericSkeletonLoader (packages/ui-patterns/src/ShimmeringLoader/index.tsx@86c813ec:32-38): space-y-2 and three
            // ShimmeringLoader bars of py-3, the second w-3/4 and the third w-1/2, in the Advisor panel's p-4
            // (AdvisorPanelBody.tsx@86c813ec:68).
            private const int Pad = 16;
            private const int Bar = 24;
            private const int Space = 8;
            private readonly FindingsList _list;
            private readonly Timer _timer;
            private readonly System.Diagnostics.Stopwatch _clock = new System.Diagnostics.Stopwatch();

            internal SkeletonRows(FindingsList list, bool unread)
            {
                _list = list;
                // Windows' «Animation effects» is asked as the bars are made, as a page asks for its skeleton, and the bars pulse
                // by the page skeleton's frame and shade (Skeleton.FrameMs, Skeleton.Shade). While the tables were never read no
                // check runs, so the bars stand still: a pulse means a check is under way, the session's own choice (#1438 round
                // 6, review A should 1 and should 2). WCAG 2.2.2's pause, stop or hide is met by another tab or the pane closed,
                // and by Windows' setting, asked each time the bars are made (round 7, review A optional 1).
                if (!unread && list._animates != null && list._animates())
                {
                    _timer = new Timer { Interval = Skeleton.FrameMs };
                    _timer.Tick += (s, e) => Invalidate();
                    _clock.Start();
                    _timer.Start();
                }
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                         | ControlStyles.ResizeRedraw, true);
                Name = "Issues.skeleton";
                // Nothing in it takes the focus: Tab and F6 pass it, as the page's skeleton does (PageArea's Skeleton; #1438
                // round 3).
                TabStop = false;
                SetStyle(ControlStyles.Selectable, false);
                AccessibleRole = AccessibleRole.ProgressBar;
                AccessibleName = unread ? WaitingName : CheckingName;
                // MOCK: Q6 B, Windows' own progress bar in its marquee style, where the skeleton's bars stand (round 4, A M2):
                // its height is the control's own, scaled.
                if (MockLook.Marquee)
                {
                    var marquee = new ProgressBar { Style = ProgressBarStyle.Marquee, MarqueeAnimationSpeed = 30, Name = "Issues.marquee" };
                    marquee.Height = _list.Px(marquee.Height);
                    Controls.Add(marquee);
                }
            }

            /// <inheritdoc/>
            protected override void OnLayout(LayoutEventArgs levent)
            {
                base.OnLayout(levent);
                int pad = _list.Px(Pad);
                foreach (Control marquee in Controls) marquee.Bounds = new Rectangle(pad, pad, Math.Max(0, Width - 2 * pad), marquee.Height);
            }

            /// <summary>Whether the bars pulse: the tables were read, and Windows' «Animation effects» was on as they were made.</summary>
            internal bool Pulses => _timer != null;

            protected override void OnPaint(PaintEventArgs e)
            {
                WindowTheme theme = _list._theme;
                int dpi = _list._dpi;
                e.Graphics.Clear(theme.Background);
                if (MockLook.Marquee) return;
                int pad = _list.Px(Pad), bar = _list.Px(Bar), space = _list.Px(Space);
                int full = Math.Max(0, Width - 2 * pad);
                int[] widths = { full, full * 3 / 4, full / 2 };
                Color fill = theme.Page.Skeleton;
                if (Pulses) fill = Skeleton.Shade(fill, theme.Background, _list.PulseClock?.Invoke() ?? _clock.ElapsedMilliseconds);
                for (int i = 0; i < widths.Length; i++)
                    SkeletonBlock.Fill(e.Graphics, fill, new Rectangle(pad, pad + i * (bar + space), widths[i], bar), dpi);
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing && _timer != null)
                {
                    _timer.Stop();
                    _timer.Dispose();
                }
                base.Dispose(disposing);
            }
        }
    }

    /// <summary>
    /// What a module gives its list of findings beyond the findings themselves: which rows go somewhere, the failed banner's
    /// words, and how its checks run again.
    /// </summary>
    public sealed class FindingsListOptions
    {
        /// <summary>The words that name no module, for a list made without options.</summary>
        internal static readonly FindingsListOptions Default = new FindingsListOptions(
            null,
            "The module's checks failed, so this lists only what reading the tables found.",
            "The module's checks failed. Reading the tables found nothing wrong.",
            null);

        /// <param name="canGoTo">Whether a finding's row goes somewhere when chosen; null: every row does.</param>
        /// <param name="checksFailedText">The failed banner's words while the tables' own findings are listed under it.</param>
        /// <param name="checksFailedNoneText">The failed banner's words while the tables' own checks found nothing.</param>
        /// <param name="checkAgain">Runs the module's checks again, the banner's Check again; null: the banner has no button.</param>
        /// <param name="log">Where a list that cannot show a set logs why; null: nowhere, though the list still says so.</param>
        /// <param name="tablesRead">Whether the module's tables were read, so its checks can run; null: they always are.</param>
        public FindingsListOptions(Func<Finding, bool> canGoTo, string checksFailedText, string checksFailedNoneText, Action checkAgain,
                                   IModuleLog log = null, Func<bool> tablesRead = null)
        {
            if (string.IsNullOrWhiteSpace(checksFailedText)) throw new ArgumentException("The failed banner needs its words.", nameof(checksFailedText));
            if (string.IsNullOrWhiteSpace(checksFailedNoneText)) throw new ArgumentException("The failed banner needs its words.", nameof(checksFailedNoneText));
            CanGoTo = canGoTo;
            ChecksFailedText = checksFailedText;
            ChecksFailedNoneText = checksFailedNoneText;
            CheckAgain = checkAgain;
            Log = log;
            TablesRead = tablesRead;
        }

        /// <summary>
        /// Whether the module's tables were read, so its checks can run; null: they always are. While it says they were not, the
        /// list says the checks wait for them, until <see cref="FindingsList.TablesWereRead"/> (#1438 round 4).
        /// </summary>
        public Func<bool> TablesRead { get; }

        /// <summary>Where a list that cannot show a set logs why; null: nowhere.</summary>
        public IModuleLog Log { get; }

        /// <summary>Whether a finding's row goes somewhere when chosen; null: every row does.</summary>
        public Func<Finding, bool> CanGoTo { get; }

        /// <summary>The failed banner's words while the tables' own findings are listed under it.</summary>
        public string ChecksFailedText { get; }

        /// <summary>The failed banner's words while the tables' own checks found nothing.</summary>
        public string ChecksFailedNoneText { get; }

        /// <summary>Runs the module's checks again; null: the banner has no button.</summary>
        public Action CheckAgain { get; }
    }

    /// <summary>The finding a list's row was chosen for (<see cref="FindingsList.Chosen"/>).</summary>
    public sealed class FindingEventArgs : EventArgs
    {
        internal FindingEventArgs(Finding finding)
        {
            Finding = finding;
        }

        /// <summary>The chosen row's finding.</summary>
        public Finding Finding { get; }
    }
}
