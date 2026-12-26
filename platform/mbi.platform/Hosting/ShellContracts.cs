using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using mbi.platform.drawing;
using mbi.platform.editing;
using mbi.platform.modules;
using mbi.platform.validation;
using mbi.platform.window;
using mbi.window.core;

namespace mbi.platform.hosting
{
    /// <summary>
    /// What a module receives as its shell: a per-module facade (design 3.5.1, STATIONX-DESIGN.md:1170-1175). It is not an
    /// <see cref="IShellHost"/>, so no cast reaches <c>CloseAll</c> or <c>Shutdown</c>, and it checks that the factory's
    /// <see cref="IShellContentFactory.ContentId"/> equals its module id.
    /// </summary>
    public interface IShell
    {
        /// <summary>
        /// Opens the module's window for <paramref name="workbook"/>, or activates the one already open (design 3.2.2).
        /// A null <paramref name="workbook"/> is the press's "no workbook" (none open, or Protected View in front): the
        /// anchor source refuses it. UI thread only.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="factory"/> is null.</exception>
        /// <exception cref="ArgumentException">The factory's <see cref="IShellContentFactory.ContentId"/> is not this module's id.</exception>
        /// <exception cref="AnchorRefusedException">
        /// The workbook cannot own a window, or there is none (null); its <c>Refusal</c> says why.
        /// </exception>
        /// <exception cref="InvalidOperationException">
        /// The host is shut down, or the factory created no content. An exception from the factory itself passes through,
        /// with nothing left open.
        /// </exception>
        void OpenOrActivate(IShellContentFactory factory, WorkbookRef workbook);
    }

    /// <summary>The host's side of the shell (design 3.5.1, :1177-1183). Host only: never given to a module.</summary>
    public interface IShellHost
    {
        /// <summary>
        /// The facade a module is given as its shell. <paramref name="productName"/> is the name the window shows for it: the
        /// host's catalogue name, the one its failure dialog already shows (#594 gate), so one source names a module.
        /// </summary>
        /// <exception cref="ArgumentException"><paramref name="moduleId"/> or <paramref name="productName"/> is null or empty.</exception>
        IShell ForModule(string moduleId, string productName);

        /// <summary>Closes every window of a module that is switched off: try waiting edits, ask, then dispose the content.</summary>
        void CloseAll(string moduleId, string reason);

        /// <summary>
        /// The first step of Excel's shutdown (design 3.2.6). It closes and disposes every window itself, since the add-in
        /// shuts down before Excel destroys them (SP-S spike, #303 issuecomment-7751789702). No prompts; never throws.
        /// </summary>
        void Shutdown();

        /// <summary>
        /// The host says who is signed in may have changed (B2, #807): its licence moved. On the UI thread the shell reads
        /// <see cref="IHostServices.Account"/> once and, where it differs from what the open windows show, redraws them, so the
        /// account button never keeps a plan the ribbon has left. Called off the UI thread, it posts itself there. Never throws.
        /// </summary>
        void AccountChanged();
    }

    /// <summary>What a module gives the shell to build its content (design 3.5.1, :1185-1189).</summary>
    public interface IShellContentFactory
    {
        /// <summary>The module id the content belongs to.</summary>
        string ContentId { get; }

        /// <summary>
        /// The product's glyph, which the window shows beside its name, or null for none (H2, #589; the name comes from the
        /// host's catalogue through <see cref="IShellHost.ForModule"/>).
        /// </summary>
        string Glyph { get; }

        /// <summary>Creates the content, on the UI thread, inside the window's DPI context.</summary>
        IShellContent Create(IShellContext context);
    }

    /// <summary>
    /// A module's content in a window, disposed when the window goes, after the window's view (H2, #589). It hands the window
    /// part 6's data as it is (#306: one model, no second set of descriptors) and makes the body of each page and side-pane
    /// tab when the view first opens it. SH-2 to SH-4 add their members additively.
    /// </summary>
    public interface IShellContent : IDisposable
    {
        /// <summary>
        /// What the window's parts draw: the product's groups and pages, its side-pane tabs and its status items. Read
        /// once when the window opens and again on each <see cref="IShellContext.Redraw"/>. Not null.
        /// </summary>
        WindowContent Content { get; }

        /// <summary>
        /// The body of the page with that id, made once, when the view first shows the page in its content state, on the
        /// UI thread inside the window's DPI context. Null where the page has no body. Empty and loading states use their own controls.
        /// The view owns the body and disposes it before the content.
        /// </summary>
        Control CreatePageBody(string pageId);

        /// <summary>
        /// The body of the side-pane tab with that id, made and owned as a page's body is; or null where the tab has none.
        /// </summary>
        Control CreateTabBody(string tabId);

        /// <summary>
        /// Stage 2: the module's checks over the whole snapshot (design-shell.md 7.5; SH-3 s4). <see cref="Validator"/> calls
        /// it off the UI thread, on a snapshot that holds no COM object, so it is pure: no COM, no UI. Its findings, passed
        /// count and words are the module's; the set the views read carries the snapshot's fingerprint, whatever this set
        /// says. It should stop when <paramref name="cancellation"/> is cancelled, as a newer change does; a result that comes
        /// back anyway is dropped. A module with no checks of its own returns <see cref="FindingSet.Empty"/>. A failure is
        /// logged, and the tables' own findings are still shown.
        /// </summary>
        Task<FindingSet> ValidateAsync(WorkbookSnapshot snapshot, CancellationToken cancellation);
    }

    /// <summary>
    /// The window's own dispatcher: <c>BeginInvoke</c> on the shell form, so a post runs inside the form's window
    /// procedure, in the window's DPI context (design 3.3 rule 2). Every entry from Excel runs System aware (SP-S spike),
    /// so every control update goes through it.
    /// </summary>
    public interface IShellDispatcher : IUiDispatcher
    {
    }

    /// <summary>
    /// What the content is given when it is created. SH-2 to SH-4 add their members to it, additively (#303 lane calls).
    /// </summary>
    public interface IShellContext
    {
        /// <summary>
        /// The workbook the window belongs to, as design 3.5.2 gives it (:1216): its display name only, never the session
        /// or a COM object (CR-M1).
        /// </summary>
        IWorkbookInfo Workbook { get; }

        /// <summary>The window's dispatcher.</summary>
        IShellDispatcher Dispatcher { get; }

        /// <summary>The host's dialogs, owned by this window.</summary>
        IDialogs Dialogs { get; }

        /// <summary>The module's log.</summary>
        IModuleLog Log { get; }

        /// <summary>
        /// Asks the window to read the content again and redraw (H2, #589): part 6 gives no change signal (#438). The
        /// workbook's name is still the one from the open; a rename reaching the window is #595. UI thread; the host runs the
        /// view's redraw inside the window's DPI context. Does nothing before the window is shown, after it is gone, or where
        /// no view draws it.
        /// </summary>
        void Redraw();

        /// <summary>
        /// Makes a table for one of the module's tables, drawn as the window draws: in its colours, at its DPI, and again
        /// when either changes, with the shell's centred empty state under its headers while it holds no row (#915; R4,
        /// #310: one table for every module, so none themes its own). Put it in a page's or a tab's body, which the window
        /// owns and disposes. UI thread, from <see cref="IShellContent.CreatePageBody"/> or <see cref="IShellContent.CreateTabBody"/>
        /// on: the window's view is made after the content, so there is none while <see cref="IShellContentFactory.Create"/> runs.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="schema"/> is null.</exception>
        /// <exception cref="InvalidOperationException">The window has no view yet, or draws none (a host made without one).</exception>
        /// <exception cref="ObjectDisposedException">The window is gone.</exception>
        TableView CreateTable(TableSchema schema);

        /// <summary>
        /// Makes a drawing canvas for the module, drawn as the window draws: in the palette of the window's pack, or the
        /// contrast palette, at its DPI, and again when either changes (T6a, #1167; #149's canvas, so none themes its
        /// own). The canvas's <c>AccessibleName</c> is <paramref name="caption"/>. Put it in a page's or a tab's body,
        /// which the window owns and disposes. UI thread, from <see cref="IShellContent.CreatePageBody"/> or
        /// <see cref="IShellContent.CreateTabBody"/> on: the window's view is made after the content, so there is none
        /// while <see cref="IShellContentFactory.Create"/> runs.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="caption"/> is null.</exception>
        /// <exception cref="InvalidOperationException">The window has no view yet, or draws none (a host made without one).</exception>
        /// <exception cref="ObjectDisposedException">The window is gone.</exception>
        DrawingCanvas CreateCanvas(string caption);

        /// <summary>
        /// Makes a row that chooses one of a few choices, labelled <paramref name="label"/>, drawn as the window draws: in its
        /// colours, at its DPI, and again when either changes (#1299 part c, Cage's pile type). Dock it in a page's or a tab's
        /// body, which the window owns and disposes. UI thread, from <see cref="IShellContent.CreatePageBody"/> or
        /// <see cref="IShellContent.CreateTabBody"/> on, as <see cref="CreateTable"/>.
        /// </summary>
        /// <exception cref="ArgumentException"><paramref name="label"/> is null, empty or white space.</exception>
        /// <exception cref="InvalidOperationException">The window has no view yet, or draws none (a host made without one).</exception>
        /// <exception cref="ObjectDisposedException">The window is gone.</exception>
        ChoiceRow CreateChoiceRow(string label);
    }

    /// <summary>
    /// The window's side-pane tabs, as a content may ask for one (#1287): the shell's own context gives it beside
    /// <see cref="IShellContext"/>, which stays as it is so that the contexts tests and the gallery make need nothing more.
    /// A content asks through <see cref="ShellContextTabs.ShowTab"/>.
    /// </summary>
    public interface IShellTabs
    {
        /// <summary>
        /// Opens the side pane on the content's tab of that id, as a press of its button does. A tab the content does not
        /// hold, or one that is inactive, opens nothing. UI thread; does nothing before the window is shown or after it is gone.
        /// </summary>
        void ShowTab(string tabId);
    }

    /// <summary>The tab a content asks the window to show (#1287).</summary>
    public static class ShellContextTabs
    {
        /// <summary>
        /// Asks the window to open its side pane on <paramref name="tabId"/> (<see cref="IShellTabs.ShowTab"/>); a context
        /// that has no tabs to show, or none at all, does nothing.
        /// </summary>
        public static void ShowTab(this IShellContext context, string tabId) => (context as IShellTabs)?.ShowTab(tabId);
    }

    /// <summary>
    /// The window's pages, as a content may open one (#1438): the shell's own context gives it beside
    /// <see cref="IShellContext"/>, as <see cref="IShellTabs"/> is, so that the contexts tests and the gallery make need
    /// nothing more. A content asks through <see cref="ShellContextPages.ShowPage"/>.
    /// </summary>
    public interface IShellPages
    {
        /// <summary>
        /// Opens the content's page of that id in C, as a press of its row in B1b does. A page the content does not hold opens
        /// nothing. UI thread; does nothing before the window is shown or after it is gone.
        /// </summary>
        void ShowPage(string pageId);
    }

    /// <summary>The page a content asks the window to open (#1438).</summary>
    public static class ShellContextPages
    {
        /// <summary>
        /// Asks the window to open <paramref name="pageId"/> (<see cref="IShellPages.ShowPage"/>); a context that has no pages
        /// to open, or none at all, does nothing.
        /// </summary>
        public static void ShowPage(this IShellContext context, string pageId) => (context as IShellPages)?.ShowPage(pageId);
    }

    /// <summary>
    /// The window's list of findings, as a content may ask for one for a body (#1438): the shell's own context gives it beside
    /// <see cref="IShellContext"/>, as <see cref="IShellTabs"/> is. The list is the view's, as a table is
    /// (<see cref="IShellContext.CreateTable"/>): in its theme and at its DPI, kept so at each change of either.
    /// </summary>
    public interface IShellFindings
    {
        /// <summary>
        /// A list of <paramref name="findings"/>, following them at each change; <paramref name="place"/> gives each row's
        /// line of where the finding is, or null for none; <paramref name="options"/> say which rows go somewhere, the words
        /// of the banner while the module's checks gave nothing, and how they run again, or null for the words that name no
        /// module. UI thread, from a page's or a tab's body.
        /// </summary>
        FindingsList CreateFindingsList(IFindingsView findings, Func<Finding, string> place, FindingsListOptions options);
    }

    /// <summary>The list of findings a content's context makes (#1438).</summary>
    public static class ShellContextFindings
    {
        /// <summary>
        /// The window's list of <paramref name="findings"/> (<see cref="IShellFindings.CreateFindingsList"/>), or null where the
        /// context makes none.
        /// </summary>
        public static FindingsList CreateFindingsList(this IShellContext context, IFindingsView findings, Func<Finding, string> place,
                                                      FindingsListOptions options = null)
            => (context as IShellFindings)?.CreateFindingsList(findings, place, options);
    }

    /// <summary>
    /// The window's link, as a content may ask for one for a body (#1439): the shell's own context gives it beside
    /// <see cref="IShellContext"/>, as <see cref="IShellTabs"/> is. The link is the view's, as a table is
    /// (<see cref="IShellContext.CreateTable"/>): in its theme, kept so at each change of it.
    /// </summary>
    public interface IShellLinks
    {
        /// <summary>
        /// A line of words that is a link; what follows it is the caller's (<see cref="System.Windows.Forms.LinkLabel.LinkClicked"/>).
        /// UI thread, from a page's or a tab's body.
        /// </summary>
        LinkLine CreateLink(string text);
    }

    /// <summary>The link a content's context makes (#1439).</summary>
    public static class ShellContextLinks
    {
        /// <summary>The window's link of those words (<see cref="IShellLinks.CreateLink"/>), or null where the context makes none.</summary>
        public static LinkLine CreateLink(this IShellContext context, string text) => (context as IShellLinks)?.CreateLink(text);
    }

    /// <summary>
    /// What a host's <see cref="IHostServices"/> may also implement, so that its contents' validation has a timer and a
    /// background thread (#870). Implemented by the host, never the platform (guard G13: no thread pool or threading timer
    /// under platform/). Its <see cref="IValidationScheduler.After"/> runs on the UI thread; its
    /// <see cref="IValidationScheduler.Background{T}"/> never runs the work inline.
    /// </summary>
    public interface IHostValidation
    {
        /// <summary>The host's scheduler, the same one for every window.</summary>
        IValidationScheduler Scheduler { get; }
    }

    /// <summary>
    /// The validation scheduler a content may ask for (#870): the shell's own context gives it beside
    /// <see cref="IShellContext"/>, as <see cref="IShellTabs"/> is beside it, so that the contexts tests and the gallery make
    /// need nothing more. A content asks through <see cref="ShellContextValidation.ValidationScheduler"/>.
    /// </summary>
    public interface IShellValidation
    {
        /// <summary>The host's scheduler (<see cref="IHostValidation"/>), or null where the host gives none.</summary>
        IValidationScheduler Scheduler { get; }
    }

    /// <summary>The validation scheduler a content's context gives (#870), and the debounce it is used with.</summary>
    public static class ShellContextValidation
    {
        /// <summary>
        /// The debounce between a change of the tables and the run of their checks. The owner kept 300 ms on 2026-12-21
        /// (#870 -7918982260, Q3): two of the store's 150 ms change bursts; design-shell 7.5 says only "a short debounce".
        /// </summary>
        public static readonly TimeSpan Debounce = TimeSpan.FromMilliseconds(300);

        /// <summary>
        /// The host's validation scheduler (<see cref="IShellValidation.Scheduler"/>), or null where the context gives none,
        /// or there is no context.
        /// </summary>
        public static IValidationScheduler ValidationScheduler(this IShellContext context) => (context as IShellValidation)?.Scheduler;
    }

    /// <summary>
    /// What the windows remember (design 3.10), on this machine only, in two files named <c>window.json</c>. One is each
    /// module's own, beside its <c>settings.json</c>: the place of that module's window, per monitor layout. The other is
    /// under no module: the web window's place, its settings (W-S6 part 5b, #961) and its kept parts, whatever product is
    /// open in it (#1969, 2.11). Nothing here throws for the disk's sake. Another program can hold the file for a moment, so
    /// a member can wait up to 200 ms.
    /// </summary>
    public interface IShellSettingsStore
    {
        /// <summary>The placement saved for this module under this layout, or null when nothing usable is stored.</summary>
        WindowPlacementRecord ReadPlacement(string moduleId, string layoutKey);

        /// <summary>Saves the placement under its own layout key, replacing what that layout had.</summary>
        void WritePlacement(string moduleId, WindowPlacementRecord record);

        /// <summary>
        /// The web window's place under this layout. Where it has none yet, the one saved for <paramref name="oldModuleId"/>,
        /// so the user keeps the place they set (#1189, D3); null when neither is usable.
        /// </summary>
        WindowPlacementRecord ReadWindowPlacement(string layoutKey, string oldModuleId);

        /// <summary>Saves the web window's place under its own layout key, and leaves every module's as it is.</summary>
        void WriteWindowPlacement(WindowPlacementRecord record);

        /// <summary>The web window's settings (W-S6 part 5b, #961), or null when nothing usable is stored.</summary>
        WindowSettings ReadWindowSettings();

        /// <summary>
        /// Changes the web window's settings: <paramref name="change"/> is given what is stored now, or
        /// <see cref="WindowSettings.Install"/>, and its answer is saved, so another window's newer values are kept. It is not
        /// called when the file cannot be read or stays in use, and then nothing is saved. So a window applies the same change
        /// to its own copy and draws from that: a choice holds while it is open, even when it could not be saved.
        /// </summary>
        void ChangeWindowSettings(Func<WindowSettings, WindowSettings> change);

        /// <summary>The widths the user dragged and the side pane's side, or null when nothing usable is stored.</summary>
        KeptParts ReadParts();

        /// <summary>
        /// Changes the dragged widths and the side pane's side, as <see cref="ChangeWindowSettings"/> changes the settings.
        /// Called once when a drag ends, not on every move.
        /// </summary>
        void ChangeParts(Func<KeptParts, KeptParts> change);
    }

    /// <summary>
    /// Everything the shell needs from the host, given once when the shell host is created (design 3.5.1, :1191-1199).
    /// <c>ITokenProvider Tokens</c> (3.8) is left out until a phase-1 tool needs it.
    /// </summary>
    public interface IHostServices
    {
        /// <summary>A log for one source.</summary>
        IModuleLog CreateLog(string sourceName);

        /// <summary>SHA-256 through the host's <c>HashUtility</c> (Conventions Rule 2).</summary>
        IContentHasher Hasher { get; }

        /// <summary>Resolves a workbook to the window that owns the shell, or refuses it.</summary>
        IAnchorSource Anchors { get; }

        /// <summary>The window's remembered placement.</summary>
        IShellSettingsStore Settings { get; }

        /// <summary>The host's dialog family, owned by <paramref name="owner"/>.</summary>
        IDialogs DialogsFor(IntPtr owner);

        /// <summary>
        /// Who is signed in now, from the host's licence, or null where nobody is: the window's account button (B2, #807)
        /// shows it. The shell reads it on the UI thread at each open and redraw, and at each <see cref="IShellHost.AccountChanged"/>;
        /// a read that throws is logged and taken as nobody.
        /// </summary>
        ShellAccount Account { get; }
    }
}
