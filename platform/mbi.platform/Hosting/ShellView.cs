using System;
using System.Windows.Forms;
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
    /// What the window shows of a module's content that part 6's data does not hold: the product's name and glyph and the
    /// workbook's name, for the Form's text (Alt+Tab, screen readers) and wherever W-S6 draws them.
    /// </summary>
    public sealed class ShellViewInfo
    {
        /// <summary>Makes the window's names for one module's window.</summary>
        /// <exception cref="ArgumentException">
        /// <paramref name="productName"/> or <paramref name="workbookName"/> is null, empty or only white space, or
        /// <paramref name="glyph"/> is empty or only white space.
        /// </exception>
        public ShellViewInfo(string productName, string glyph, string workbookName)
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
        }

        /// <summary>The product's display name, from the host's catalogue.</summary>
        public string ProductName { get; }

        /// <summary>The product's glyph, from its content factory, or null for none.</summary>
        public string Glyph { get; }

        /// <summary>The workbook's display name, as it was when the window opened (#595).</summary>
        public string WorkbookName { get; }
    }
}
