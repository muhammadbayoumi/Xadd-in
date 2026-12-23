using System;
using System.Windows.Forms;
using mbi.platform.drawing;
using mbi.platform.editing;
using mbi.platform.validation;
using mbi.platform.window;
using mbi.window.core;

namespace mbi.platform.hosting
{
    /// <summary>
    /// The window's parts A to G over one module's content (H2, #589): what the window session builds in
    /// <c>mbi.platform/Window/</c> (W-S6, #306), and the shell hosts. The host makes one view per window, inside the window's
    /// DPI context, puts <see cref="Root"/> in the window and <see cref="Frame"/> on it, then calls <see cref="Show"/> once,
    /// before the window is shown. The view picks the first page itself (through <c>PageOpener</c> once A2 is built,
    /// #880), asks the content for each page's and tab's body on first open, owns the bodies, and disposes them when it is disposed, which the host does before it
    /// disposes the content. UI thread only (agreed with the window session, 2026-12-16).
    /// </summary>
    public interface IShellView : IDisposable
    {
        /// <summary>The parts A to G, which the window fills with it (<see cref="ShellWindow.SetContent"/>). Not null.</summary>
        Control Root { get; }

        /// <summary>The drawn frame the window asks first for its caption messages, or null for Windows' own caption.</summary>
        IWindowFrame Frame { get; }

        /// <summary>
        /// Shows the module's content: <paramref name="content"/> is what the parts draw, <paramref name="bodies"/> makes each
        /// page's and tab's body, and <paramref name="info"/> is what the window shows that the core does not hold.
        /// </summary>
        void Show(WindowContent content, IShellContent bodies, ShellViewInfo info);

        /// <summary>
        /// Reads the content again and redraws with <paramref name="info"/> (the core gives no change signal), inside the
        /// window's DPI context. The workbook's name in it is still the one from the open (#595).
        /// </summary>
        void Redraw(ShellViewInfo info);

        /// <summary>
        /// Makes a module's table in the window's colours and at its DPI, and draws it again whenever they change, until it
        /// is disposed (<see cref="IShellContext.CreateTable"/>; R4, #310). The caller puts it in a body, which the view owns.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="schema"/> is null.</exception>
        /// <exception cref="ObjectDisposedException">The view is disposed.</exception>
        TableView CreateTable(TableSchema schema);

        /// <summary>
        /// Makes a module's drawing canvas in the window's drawing palette and at its DPI, and draws it again whenever
        /// they change, until it is disposed (<see cref="IShellContext.CreateCanvas"/>; T6a, #1167). The caller puts it
        /// in a body, which the view owns.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="caption"/> is null.</exception>
        /// <exception cref="ObjectDisposedException">The view is disposed.</exception>
        DrawingCanvas CreateCanvas(string caption);

        /// <summary>
        /// Makes a module's choice row in the window's colours and at its DPI, and draws it again whenever they change, until
        /// it is disposed (<see cref="IShellContext.CreateChoiceRow"/>; #1299 part c). The caller puts it in a body, which the
        /// view owns.
        /// </summary>
        /// <exception cref="ArgumentException"><paramref name="label"/> is null, empty or white space.</exception>
        /// <exception cref="ObjectDisposedException">The view is disposed.</exception>
        ChoiceRow CreateChoiceRow(string label);

        /// <summary>
        /// Opens the side pane on a tab of the content (<see cref="IShellTabs.ShowTab"/>, #1287). A tab the content does not
        /// hold, or one that is inactive, opens nothing.
        /// </summary>
        void OpenTab(string tabId);

        /// <summary>
        /// Opens a page of the content in C as the content asks (<see cref="IShellPages.ShowPage"/>, #1438), as a press of its row
        /// in B1b does, and shows it: an expanded side pane gives the page its place back first. A page the content does not
        /// hold opens nothing.
        /// </summary>
        void ShowPage(string pageId);

        /// <summary>
        /// Makes a list of findings in the window's colours and at its DPI, and draws it again whenever they change, until it
        /// is disposed (<see cref="IShellFindings.CreateFindingsList"/>, #1438). The caller puts it in a body, which the view
        /// owns.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="findings"/> is null.</exception>
        /// <exception cref="ObjectDisposedException">The view is disposed.</exception>
        FindingsList CreateFindingsList(IFindingsView findings, Func<Finding, string> place, FindingsListOptions options);

        /// <summary>
        /// Makes a link in the window's colours, and draws it again whenever they change, until it is disposed
        /// (<see cref="IShellLinks.CreateLink"/>, #1439). The caller puts it in a body, which the view owns.
        /// </summary>
        /// <exception cref="ArgumentException"><paramref name="text"/> is null, empty or white space.</exception>
        /// <exception cref="ObjectDisposedException">The view is disposed.</exception>
        LinkLine CreateLink(string text);
    }

    /// <summary>
    /// The one order a view goes on its window, which ShellHost and the gallery both follow so the gallery pictures the
    /// window the add-in builds (#738): the frame on the window, the parts in it, then the content shown.
    /// </summary>
    public static class ShellViews
    {
        /// <summary>
        /// Puts <paramref name="view"/>'s frame on <paramref name="window"/>, fills the window with its root, and shows
        /// <paramref name="content"/>. Call it inside the window's DPI context, once the window's handle exists.
        /// </summary>
        /// <exception cref="ArgumentNullException">Any argument is null.</exception>
        public static void Mount(ShellWindow window, IShellView view, WindowContent content, IShellContent bodies, ShellViewInfo info)
        {
            if (window == null) throw new ArgumentNullException(nameof(window));
            if (view == null) throw new ArgumentNullException(nameof(view));
            if (content == null) throw new ArgumentNullException(nameof(content));
            if (bodies == null) throw new ArgumentNullException(nameof(bodies));
            if (info == null) throw new ArgumentNullException(nameof(info));
            window.Frame = view.Frame;
            window.SetContent(view.Root);
            view.Show(content, bodies, info);
        }
    }

    /// <summary>
    /// Who is signed in, as the window's account button (B2, W-S6 part 2c, #807) shows them: the name and the plan the
    /// host's licence holds. The host gives none where nobody is signed in, and the button then shows the product's mark
    /// and name (the window study's B2 row, oxygen#7 buttons.md).
    /// </summary>
    public sealed class ShellAccount
    {
        /// <summary>Makes an account.</summary>
        /// <param name="name">The signed-in user's name.</param>
        /// <param name="plan">The plan, as the host words it, or null where it has none to show.</param>
        /// <exception cref="ArgumentException">
        /// <paramref name="name"/> is null, empty or only white space, or <paramref name="plan"/> is empty or only white space.
        /// </exception>
        public ShellAccount(string name, string plan)
        {
            if (string.IsNullOrWhiteSpace(name))
                throw new ArgumentException("An account has a name.", nameof(name));
            if (plan != null && string.IsNullOrWhiteSpace(plan))
                throw new ArgumentException("A plan is words, or null for none.", nameof(plan));
            Name = name.Trim();
            Plan = plan?.Trim();
        }

        /// <summary>The signed-in user's name, trimmed.</summary>
        public string Name { get; }

        /// <summary>The plan, trimmed, or null.</summary>
        public string Plan { get; }
    }

    /// <summary>
    /// What the window shows of a module's content that part 6's data does not hold: the product's name and glyph and the
    /// workbook's name, for the Form's text (Alt+Tab, screen readers) and wherever W-S6 draws them, and the account the
    /// sidebar's account button shows (B2).
    /// </summary>
    public sealed class ShellViewInfo
    {
        /// <summary>Makes the window's names for one module's window.</summary>
        /// <param name="productName">The product's display name.</param>
        /// <param name="glyph">The product's glyph, or null for none.</param>
        /// <param name="workbookName">The workbook's display name.</param>
        /// <param name="account">Who is signed in, or null where nobody is.</param>
        /// <exception cref="ArgumentException">
        /// <paramref name="productName"/> or <paramref name="workbookName"/> is null, empty or only white space, or
        /// <paramref name="glyph"/> is empty or only white space.
        /// </exception>
        public ShellViewInfo(string productName, string glyph, string workbookName, ShellAccount account = null)
        {
            if (string.IsNullOrWhiteSpace(productName))
                throw new ArgumentException("A product has a name.", nameof(productName));
            if (glyph != null && string.IsNullOrWhiteSpace(glyph))
                throw new ArgumentException("A glyph is a glyph, or null for none.", nameof(glyph));
            if (string.IsNullOrWhiteSpace(workbookName))
                throw new ArgumentException("A workbook has a name.", nameof(workbookName));
            ProductName = productName;
            Glyph = glyph;
            WorkbookName = workbookName;
            Account = account;
        }

        /// <summary>The product's display name, from the host's catalogue.</summary>
        public string ProductName { get; }

        /// <summary>The product's glyph, from its content factory, or null for none.</summary>
        public string Glyph { get; }

        /// <summary>The workbook's display name, as it was when the window opened (#595).</summary>
        public string WorkbookName { get; }

        /// <summary>Who is signed in, as the host read it at the open or the redraw, or null where nobody is.</summary>
        public ShellAccount Account { get; }
    }
}
