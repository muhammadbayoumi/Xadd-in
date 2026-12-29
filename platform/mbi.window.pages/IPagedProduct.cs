using System;
using mbi.platform.editing;
using mbi.platform.modules;
using mbi.window.core;

namespace mbi.window.pages
{
    /// <summary>A product a window can show: its project half, and the pages made from an open project (#1956, section 5).</summary>
    public interface IPagedProduct
    {
        /// <summary>The product, with no window.</summary>
        IProduct Product { get; }

        /// <summary>
        /// The pages of an open project. A window makes them once for each project it shows, and disposes them with it. They
        /// follow the project from then on.
        /// </summary>
        /// <param name="project">
        /// The project's tables, findings and results, with every signal on the window's thread: the window gives its own findings
        /// (<c>WindowFindings</c>) in place of the project's.
        /// </param>
        /// <param name="open">What the product made of it (<see cref="IProduct.Open"/>).</param>
        IProductPages CreatePages(IProject project, IProductProject open);
    }

    /// <summary>
    /// A project's pages as data, for any window. Every member is called, and every event raised, on the window's own thread: the
    /// window hands the project's signals over to it (<c>WindowFindings</c> does so for the findings).
    /// </summary>
    public interface IProductPages : IDisposable
    {
        /// <summary>
        /// The pages, side tabs, buttons, banners and status items. What the user selects goes to the product through them: the
        /// window tells the page's own channel (<see cref="WindowPage.Selection"/>) the row and the column its cursor is on, and
        /// null where it is on none or on a row not written yet. The product listens there, and raises <see cref="BodyChanged"/>
        /// for each tab that follows. After <see cref="ContentChanged"/> the window tells the new page's channel again.
        /// </summary>
        WindowContent Content { get; }

        /// <summary>The frame is showing this project's page, before reading either body. Its cursor may be unchanged.</summary>
        void Opened(string pageId);

        /// <summary>
        /// <see cref="Content"/> is another one, such as when a page comes or goes: the window draws its frame and navigation again.
        /// It asks for the shown page's body once the change has ended, not inside this event: until <see cref="BodyChanged"/>
        /// follows, the body may still be the one before the change.
        /// </summary>
        event Action ContentChanged;

        /// <summary>
        /// What <see cref="Content"/> says changed, and it is the same one: a status item's words, a page's count, state or banners,
        /// whether a button is on. The window reads those again, and leaves the pages as they are.
        /// </summary>
        event Action StatusChanged;

        /// <summary>
        /// A button of the product's, or a calculation that ended, sends the user somewhere: the window opens the place, as after a
        /// press on a finding.
        /// </summary>
        event Action<PagePlace> Going;

        /// <summary>
        /// What a page or a side tab holds now, by its id in <see cref="Content"/>. A window asks when it shows the page, and
        /// again after <see cref="BodyChanged"/>.
        /// </summary>
        /// <exception cref="ArgumentException">No page and no tab has the id.</exception>
        PageData Body(string pageOrTabId);

        /// <summary>
        /// The body of the page or tab with this id is another one, such as a drawing after an edit. A typed cell raises it for the
        /// pages it changes, and <see cref="StatusChanged"/> for the rest, and <see cref="ContentChanged"/> only where a page comes or
        /// goes. It is raised only for a page or tab that <see cref="Content"/> holds. The rows of a table are not a body's: the
        /// window follows those in the project. A new <see cref="TablesBody"/> keeps the tables it shares with the old one, by the id
        /// of their <see cref="TablePart.Schema"/>: the window gives such a table its new words, lists and marks, and leaves the cell
        /// being typed as it is.
        /// </summary>
        event Action<string> BodyChanged;

        /// <summary>
        /// Prepares the page to show this row and returns its place, or null if no page shows the table.
        /// The row is the project's, its last snapshot if removed, or null when none is known.
        /// </summary>
        PagePlace PlaceOf(string tableId, RowSnapshot row);

        /// <summary>
        /// The row the user is typing now, whose blanks are not faults yet; null, once its edit is left or finished. The cursor may
        /// stay on the row after that: what is selected is the page's own channel's (<see cref="Content"/>). The product runs its
        /// checks again as this changes (<see cref="IProject.Check"/>), so a blank left behind is found.
        /// </summary>
        void Typing(TypedRow row);
    }

    /// <summary>The row being typed: its table, and its row in the sheet, 0 for a row not written yet.</summary>
    public sealed class TypedRow
    {
        /// <summary>Names a row being typed.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="tableId"/> is null.</exception>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="sheetRow"/> is below 0.</exception>
        public TypedRow(string tableId, int sheetRow)
        {
            TableId = tableId ?? throw new ArgumentNullException(nameof(tableId));
            if (sheetRow < 0) throw new ArgumentOutOfRangeException(nameof(sheetRow), sheetRow, "A row's number is 0 or more.");
            SheetRow = sheetRow;
        }

        /// <summary>The table's id.</summary>
        public string TableId { get; }

        /// <summary>The row in the sheet, or 0.</summary>
        public int SheetRow { get; }
    }
}
