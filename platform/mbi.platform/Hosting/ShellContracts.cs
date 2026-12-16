using System;
using mbi.platform.editing;
using mbi.platform.modules;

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
        /// UI thread only.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="factory"/> or <paramref name="workbook"/> is null.</exception>
        /// <exception cref="ArgumentException">The factory's <see cref="IShellContentFactory.ContentId"/> is not this module's id.</exception>
        /// <exception cref="AnchorRefusedException">The workbook cannot own a window; its <c>Refusal</c> says why.</exception>
        /// <exception cref="InvalidOperationException">
        /// The host is shut down, or the factory created no content. An exception from the factory itself passes through,
        /// with nothing left open.
        /// </exception>
        void OpenOrActivate(IShellContentFactory factory, WorkbookRef workbook);
    }

    /// <summary>The host's side of the shell (design 3.5.1, :1177-1183). Host only: never given to a module.</summary>
    public interface IShellHost
    {
        /// <summary>The facade a module is given as its shell.</summary>
        IShell ForModule(string moduleId);

        /// <summary>Closes every window of a module that is switched off: try waiting edits, ask, then dispose the content.</summary>
        void CloseAll(string moduleId, string reason);

        /// <summary>
        /// The first step of Excel's shutdown (design 3.2.6). It closes and disposes every window itself, since the add-in
        /// shuts down before Excel destroys them (SP-S spike, #303 issuecomment-7751789702). No prompts; never throws.
        /// </summary>
        void Shutdown();
    }

    /// <summary>What a module gives the shell to build its content (design 3.5.1, :1185-1189).</summary>
    public interface IShellContentFactory
    {
        /// <summary>The module id the content belongs to.</summary>
        string ContentId { get; }

        /// <summary>Creates the content, on the UI thread, inside the window's DPI context.</summary>
        IShellContent Create(IShellContext context);
    }

    /// <summary>
    /// A module's content in a window, disposed when the window goes. H2 maps a module's content onto the window's parts
    /// A to G and adds the members it needs then (#303).
    /// </summary>
    public interface IShellContent : IDisposable
    {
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
    }

    /// <summary>
    /// Where the window's size and position are remembered (design 3.10): <c>window.json</c> beside the module's
    /// <c>settings.json</c>, per module and per monitor layout.
    /// </summary>
    public interface IShellSettingsStore
    {
        /// <summary>The placement saved for this module under this layout, or null when nothing usable is stored.</summary>
        WindowPlacementRecord ReadPlacement(string moduleId, string layoutKey);

        /// <summary>Saves the placement under its own layout key, replacing what that layout had.</summary>
        void WritePlacement(string moduleId, WindowPlacementRecord record);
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
    }
}
