using System;
using System.Collections.Generic;

namespace mbi.window.core
{
    /// <summary>
    /// Fills the window's places from the page that is open (#306, part 6, task 6e2; #348 item 1). The page's main
    /// action goes in A2.2's place. Its export goes in A2.3's place, Share's until the owner's word made it the page's
    /// Export (#1191), and its alternatives stay on <see cref="ExportPlaces"/> for the split's menu; a page with none
    /// leaves A2.3 out. Its other actions go in the menu A2.5's ⋯ More opens, not in the title menu G1 (the
    /// owner, 2026-12-16, #526 issuecomment-7750097586): they stay on <see cref="MoreActions"/>, and ⋯ More is drawn
    /// only while there are some. The main button of the side pane's tab goes beside D2's title, and the tab's other
    /// buttons stay on <see cref="Tab"/> for the menu its title's ⌄ opens. The open product's status items are what E2
    /// shows after the window's own.
    /// <para>
    /// The opener changes only the places a product fills: A2.2's and A2.3's places, whether A2.5's place is drawn, and
    /// the product's own places in D2. It owns A2.2's, A2.3's and A2.5's places, which nothing else puts, hides, shows or
    /// leaves out. A2.2 and A2.3 go back to the window's own ids whenever a page opens or closes, so the id one page's
    /// action held in one of them is free for the next page's other. G1 keeps the
    /// window's own items and its row for a product's own, G1.2, which the opener does not fill.
    /// It gives no signal: the window reads the places again when it redraws, and keeps its history itself
    /// (<see cref="NavigationHistory.Visit"/>). An item of the status line that opens a tab or a page is opened with
    /// <see cref="ShowTab"/> or <see cref="Open"/>. Not thread-safe: the window uses it on its UI thread, as it uses
    /// its parts.
    /// </para>
    /// </summary>
    public sealed class PageOpener
    {
        private static readonly IReadOnlyList<StatusItem> NoItems = new List<StatusItem>().AsReadOnly();

        private static readonly IReadOnlyList<PageAction> NoActions = new List<PageAction>().AsReadOnly();
        private static readonly IReadOnlyList<ButtonSlot> NoPlaces = new List<ButtonSlot>().AsReadOnly();

        private readonly ButtonPart _a2;
        private readonly ButtonPart _d2;
        private readonly ButtonSlot _main;
        private readonly ButtonSlot _export;
        private readonly ButtonSlot _more;
        // The id and glyph each of A2.2 and A2.3 was made with, read from the button list's rows (#267): Park puts them back.
        private readonly NamedButton _mainMade;
        private readonly NamedButton _exportMade;

        /// <summary>
        /// Makes the opener of the window's parts A2 and D2. A2.3 is left out until a page with an export opens, and
        /// A2.5's ⋯ More is hidden until a page with further actions opens.
        /// </summary>
        /// <param name="a2">
        /// The window's part A2, whose row A2.2 holds the page's main action and whose row A2.5, ⋯ More, opens the menu
        /// of its other actions.
        /// </param>
        /// <param name="d2">The window's part D2, the side pane's title, which holds the tab's main button.</param>
        /// <exception cref="ArgumentNullException"><paramref name="a2"/> or <paramref name="d2"/> is null.</exception>
        /// <exception cref="ArgumentException">A part is not the one its parameter names, by its code.</exception>
        /// <exception cref="InvalidOperationException">A2.5's place was left out before the opener was made.</exception>
        public PageOpener(ButtonPart a2, ButtonPart d2)
        {
            RequirePart(a2, "A2", nameof(a2));
            RequirePart(d2, "D2", nameof(d2));
            ButtonRow mainRow = RowOf(a2, "A2.2");
            ButtonRow exportRow = RowOf(a2, "A2.3");
            _main = a2.PlaceOf(mainRow);
            _export = a2.PlaceOf(exportRow);
            _mainMade = mainRow.Buttons[0];
            _exportMade = exportRow.Buttons[0];
            _more = a2.PlaceOf(RowOf(a2, "A2.5"));
            _more.Hide();
            _export.LeaveOut();
            _a2 = a2;
            _d2 = d2;
            StatusItems = NoItems;
            MoreActions = NoActions;
            MorePlaces = NoPlaces;
            ExportPlaces = NoPlaces;
        }

        /// <summary>The content of the open page's product, or null while no page is open.</summary>
        public WindowContent Content { get; private set; }

        /// <summary>The open page, or null while no page is open.</summary>
        public WindowPage Page { get; private set; }

        /// <summary>
        /// The tab the side pane shows, whose main button D2 holds and whose other buttons the menu its title's ⌄
        /// opens lists, or null where it shows none. A tab that is not active fills D2 as well: the window draws it
        /// inactive.
        /// </summary>
        public SideTab Tab { get; private set; }

        /// <summary>
        /// The open page's actions other than its main one, in its order, which the menu A2.5's ⋯ More opens lists: an
        /// empty list while no page is open or the page has none, and ⋯ More is then hidden.
        /// </summary>
        public IReadOnlyList<PageAction> MoreActions { get; private set; }

        /// <summary>
        /// The places the menu ⋯ More opens draws and presses, one for each of <see cref="MoreActions"/> in its order:
        /// each fixed, with the action's id, glyph, label and action, so it keeps a button's rules (its state and reason,
        /// its confirm request, its run), and inactive as not decided where the action has none, as G1's items were. Made
        /// again at each open, and empty while ⋯ More is hidden.
        /// </summary>
        public IReadOnlyList<ButtonSlot> MorePlaces { get; private set; }

        /// <summary>
        /// The places the split at A2.3 lists in the menu its chevron opens, one for each of the open page's export's
        /// alternatives in its order (<see cref="WindowPage.Export"/>): each fixed, with the alternative's id, glyph, label
        /// and action, as <see cref="MorePlaces"/>' are. Made again at each open, and empty while A2.3 is left out.
        /// </summary>
        public IReadOnlyList<ButtonSlot> ExportPlaces { get; private set; }

        /// <summary>
        /// The items E2 shows after the window's own: the open product's, in its order, or an empty list while no page
        /// is open.
        /// </summary>
        public IReadOnlyList<StatusItem> StatusItems { get; private set; }

        /// <summary>
        /// Opens a page of a product: A2 takes its main action, or leaves its place out where it has none; A2.3 takes its
        /// export, or is left out where it has none; ⋯ More is
        /// drawn with its other actions in order, or hidden where it has none; the side pane shows the tab it opens with,
        /// or none; and E2 shows the product's items.
        /// The page, its tab and every id they put are checked before any place changes, so a refused open leaves the
        /// window as it was.
        /// </summary>
        /// <param name="content">The product's content, which holds the page.</param>
        /// <param name="pageId">The page's id, compared letter by letter.</param>
        /// <exception cref="ArgumentNullException"><paramref name="content"/> is null.</exception>
        /// <exception cref="ArgumentException">
        /// The content has no page with that id, or the id is null; or the page's main action, its export or its tab's main
        /// button has the id of a window's place that a product gave that id with <c>Put</c>.
        /// </exception>
        public void Open(WindowContent content, string pageId)
        {
            if (content == null)
                throw new ArgumentNullException(nameof(content));
            WindowPage page = content.Page(pageId);
            if (page == null)
            {
                throw new ArgumentException(
                    "The product has no page '" + pageId + "' to open.", nameof(pageId));
            }
            // WindowContent refuses a page whose tab it does not hold, so the tab is found here.
            SideTab tab = page.OpensWithTab == null ? null : content.Tab(page.OpensWithTab);
            if (page.MainAction != null)
                RequireFree(_a2, page.MainAction, nameof(pageId), _main, _export);
            if (page.Export != null)
                RequireFree(_a2, page.Export, nameof(pageId), _main, _export);
            RequireFree(_d2, tab, nameof(pageId));

            // ⋯ More first: Show and Hide are the one step that can refuse (a place left out from outside), so a
            // refusal leaves every other place as it was.
            if (page.OtherActions.Count > 0)
                _more.Show();
            else
                _more.Hide();
            // Both places go back to the window's ids first, so neither holds an id the other takes now.
            Park();
            if (page.MainAction != null)
                _main.Put(page.MainAction);
            if (page.Export != null)
                _export.Put(page.Export);
            MoreActions = page.OtherActions;
            MorePlaces = PlacesOf(page.OtherActions);
            ExportPlaces = page.Export == null ? NoPlaces : PlacesOf(page.Export.Alternatives);
            Content = content;
            Page = page;
            StatusItems = content.StatusItems;
            Fill(tab);
        }

        /// <summary>
        /// Shows another tab of the open product in the side pane, or none: D2 takes its main button, and its other
        /// buttons stay on <see cref="Tab"/>.
        /// </summary>
        /// <param name="tabId">The tab's id, compared letter by letter, or null to show none.</param>
        /// <exception cref="InvalidOperationException">No page is open.</exception>
        /// <exception cref="ArgumentException">
        /// The open product supplies no tab with that id, or the tab's main button has the id of a window's place that a
        /// product gave that id with <c>Put</c>; D2 is then left as it was.
        /// </exception>
        public void ShowTab(string tabId)
        {
            if (Content == null)
                throw new InvalidOperationException("A tab is shown for an open page: open one first.");
            SideTab tab = null;
            if (tabId != null)
            {
                tab = Content.Tab(tabId);
                if (tab == null)
                {
                    throw new ArgumentException(
                        "The product supplies no tab '" + tabId + "' to show.", nameof(tabId));
                }
            }
            RequireFree(_d2, tab, nameof(tabId));
            Fill(tab);
        }

        /// <summary>
        /// Closes the open page, if any: A2.2's and A2.3's places are left out, ⋯ More is hidden with no actions, D2 loses
        /// the product's own places, and E2 shows no product's items.
        /// </summary>
        public void Close()
        {
            // ⋯ More first, for the reason Open gives.
            _more.Hide();
            Park();
            MoreActions = NoActions;
            MorePlaces = NoPlaces;
            ExportPlaces = NoPlaces;
            _d2.ClearOwn();
            Content = null;
            Page = null;
            Tab = null;
            StatusItems = NoItems;
        }

        // A menu's places for a page's actions: fixed, since the menu is made again at each open, and labelled as
        // ButtonPart.AddOwn labels a product's button.
        private static IReadOnlyList<ButtonSlot> PlacesOf(IReadOnlyList<PageAction> actions)
        {
            if (actions.Count == 0)
                return NoPlaces;
            var places = new List<ButtonSlot>(actions.Count);
            foreach (PageAction action in actions)
            {
                var place = new ButtonSlot(ButtonScope.Fixed, action.Id, action.Glyph, action.Action,
                    InactiveReason.NotDecided, null);
                place.Label = action.Label;
                places.Add(place);
            }
            return places.AsReadOnly();
        }

        // A2.2 and A2.3 left out with the window's own ids, which no page's action can take (PageAction refuses them), so
        // the puts that follow never find their id held by the other place.
        private void Park()
        {
            _main.Put(_mainMade.Id, _mainMade.Glyph, (ButtonAction)null);
            _main.LeaveOut();
            _export.Put(_exportMade.Id, _exportMade.Glyph, (ButtonAction)null);
            _export.LeaveOut();
        }

        // D2 holds the tab's main button alone among the product's own: the others are on the tab, for its menu.
        private void Fill(SideTab tab)
        {
            _d2.ClearOwn();
            if (tab != null && tab.MainButton != null)
                _d2.AddOwn(tab.MainButton);
            Tab = tab;
        }

        // A tab's main button goes among D2's own: refused before any change where a window's place holds its id.
        private static void RequireFree(ButtonPart d2, SideTab tab, string name)
        {
            if (tab != null && tab.MainButton != null)
                RequireFree(d2, tab.MainButton, name);
        }

        // An action goes in a part only where no window's place of it holds its id, other than the opener's own places,
        // which go back to the window's ids before the page's actions go in. A product's own places are cleared before
        // the page's are added, so only the window's can clash; checking here, before any change, keeps a refused open
        // from leaving the window half changed (#497).
        private static void RequireFree(ButtonPart part, PageAction action, string name, params ButtonSlot[] opener)
        {
            ButtonSlot held = part.WindowPlaceHolding(action.Id);
            if (held != null && Array.IndexOf(opener, held) < 0)
            {
                throw new ArgumentException(
                    "The part '" + part.Code + "' has a window's place holding '" + action.Id
                        + "', put there by the product: a page's action takes an id of its own.", name);
            }
        }

        private static void RequirePart(ButtonPart part, string code, string name)
        {
            if (part == null)
                throw new ArgumentNullException(name);
            if (!string.Equals(part.Code, code, StringComparison.Ordinal))
            {
                throw new ArgumentException(
                    "The part given as " + code + " is '" + part.Code + "'.", name);
            }
        }

        private static ButtonRow RowOf(ButtonPart part, string code)
        {
            foreach (ButtonRow row in part.Rows)
                if (string.Equals(row.Code, code, StringComparison.Ordinal))
                    return row;
            return null;
        }
    }
}
