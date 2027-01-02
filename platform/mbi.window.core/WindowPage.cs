using System;
using System.Collections.Generic;

namespace mbi.window.core
{
    /// <summary>
    /// One page of a product, as the core holds it for the window (#306, part 6): what the sidebar's B1b lists for it,
    /// and what the open page brings to the title bar: its title, its one main action for A2, its export for A2.3 (#1191),
    /// its other actions for the menu A2.5's ⋯ More opens (#526), and the side-pane tab it opens with. A page may name the section of its
    /// element that B1b lists it under (<see cref="Section"/>). A page's actions are built once and kept while
    /// their work may run, because a run belongs to its <see cref="ButtonAction"/> object (#342 item 10). The page's
    /// state and its banners change while it is open, and the core gives no signal for it: the window reads them
    /// again when it redraws, as for <see cref="Count"/> and a status item's words (#438, task 6c). The core holds
    /// the page as data, made, changed and read on the window's UI thread.
    /// </summary>
    public sealed class WindowPage
    {
        private int? count;
        private PageState state;
        private IReadOnlyList<PageBanner> banners;

        /// <summary>Makes one page of a product.</summary>
        /// <param name="id">The page's id: the part in small letters, a dot, and the page's name.</param>
        /// <param name="title">The page's title, as B1b and the title bar show it.</param>
        /// <param name="actions">
        /// The actions the page offers, or null where it offers none. One of them may be its main action: the others
        /// go in the menu ⋯ More opens, A2.5, in this order.
        /// </param>
        /// <param name="opensWithTab">
        /// The tab of the side pane the page opens with, or null where it opens with none. Whether the product has
        /// that tab is not checked here.
        /// </param>
        /// <param name="emptyText">
        /// The product's words for the page's empty state, such as what to do first, or null to leave them to the
        /// window.
        /// </param>
        /// <param name="emptyAction">
        /// The action the page's empty state offers as its button, such as the product's action that makes its first
        /// data, or null where it offers none. It may be one of <paramref name="actions"/>, as the same object.
        /// </param>
        /// <param name="emptyChoice">
        /// The drop-down the page's empty state offers before its action, such as the product's list of what to make
        /// first, or null where it offers none (the owner's two actions of 2026-12-15, #306 issuecomment-7746678292).
        /// </param>
        /// <param name="section">
        /// The words of the heading B1b lists the page under in its element, such as Input, or null where the page
        /// is under none (<see cref="Section"/>).
        /// </param>
        /// <param name="emptyDetail">
        /// A sentence the page's empty state draws under its words, such as what the first step does, or null for
        /// none. With it, the empty state draws its words as a heading.
        /// </param>
        /// <param name="export">
        /// The page's export, which A2.3 draws as a split button, or null where the page has none and A2.3 draws nothing
        /// (<see cref="Export"/>). It has one alternative or more.
        /// </param>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="id"/> or <paramref name="title"/> is null.
        /// </exception>
        /// <exception cref="ArgumentException">
        /// <paramref name="id"/>, <paramref name="title"/>, <paramref name="opensWithTab"/>,
        /// <paramref name="emptyText"/>, <paramref name="section"/> or <paramref name="emptyDetail"/> is empty or only
        /// white space, or <paramref name="emptyDetail"/> is given without <paramref name="emptyText"/>, or
        /// <paramref name="actions"/> holds a null entry, two entries with one id, or two main actions, or
        /// <paramref name="emptyAction"/> is not one of <paramref name="actions"/> and has the id of one of them, or
        /// <paramref name="emptyChoice"/> has the id of one of <paramref name="actions"/> or of
        /// <paramref name="emptyAction"/>, or <paramref name="emptyAction"/> or an item of
        /// <paramref name="emptyChoice"/> asks first (<see cref="ButtonAction.Confirm"/>): the empty state runs
        /// them at once (W-S6 part 3, #903), or <paramref name="export"/> has no alternatives, or it or one of its alternatives
        /// has the id of one of <paramref name="actions"/>, of <paramref name="emptyAction"/> or of
        /// <paramref name="emptyChoice"/>, or it or one of its alternatives asks first, or an action other than
        /// <paramref name="export"/> has alternatives: only A2.3 draws them.
        /// </exception>
        public WindowPage(
            string id,
            string title,
            IEnumerable<PageAction> actions = null,
            string opensWithTab = null,
            string emptyText = null,
            PageAction emptyAction = null,
            PageChoice emptyChoice = null,
            string section = null,
            string emptyDetail = null,
            PageAction export = null)
        {
            CoreText.Require(id, nameof(id), "A page needs an id that is not empty.");
            CoreText.Require(title, nameof(title), "A page needs a title that is not empty.");

            var others = new List<PageAction>();
            PageAction main = null;
            bool hasTheIdOfAnother = false;
            if (actions != null)
            {
                var seen = new HashSet<string>(StringComparer.Ordinal);
                foreach (PageAction action in actions)
                {
                    if (action == null)
                        throw new ArgumentException("An action of a page is not null.", nameof(actions));
                    if (!seen.Add(action.Id))
                    {
                        throw new ArgumentException(
                            "Two of a page's actions have the id '" + action.Id + "'.", nameof(actions));
                    }
                    if (!action.IsMain)
                    {
                        others.Add(action);
                    }
                    else if (main == null)
                    {
                        main = action;
                    }
                    else
                    {
                        throw new ArgumentException(
                            "A page has one main action, in A2; its other actions go in its ⋯ More menu, A2.5 (#306, #526).",
                            nameof(actions));
                    }
                    if (emptyAction != null && !ReferenceEquals(action, emptyAction)
                        && string.Equals(action.Id, emptyAction.Id, StringComparison.Ordinal))
                    {
                        hasTheIdOfAnother = true;
                    }
                    if (emptyChoice != null && string.Equals(action.Id, emptyChoice.Id, StringComparison.Ordinal))
                    {
                        throw new ArgumentException(
                            "The empty state's choice '" + emptyChoice.Id
                                + "' has the id of one of the page's actions: give it its own.",
                            nameof(emptyChoice));
                    }
                }
            }
            if (emptyChoice != null && emptyAction != null
                && string.Equals(emptyAction.Id, emptyChoice.Id, StringComparison.Ordinal))
            {
                throw new ArgumentException(
                    "The empty state's choice '" + emptyChoice.Id
                        + "' has the id of its action: give it its own.",
                    nameof(emptyChoice));
            }
            // The empty state runs its action and its choice's items at once (W-S6 part 3, #903).
            if (emptyAction != null && emptyAction.AsksFirst)
                throw PageAction.AsksFirstIn("A page's empty state", emptyAction, nameof(emptyAction));
            if (emptyChoice != null)
            {
                foreach (PageAction item in emptyChoice.Items)
                {
                    if (item.AsksFirst)
                        throw PageAction.AsksFirstIn("A page's empty state", item, nameof(emptyChoice));
                }
            }
            if (opensWithTab != null && string.IsNullOrWhiteSpace(opensWithTab))
            {
                throw new ArgumentException(
                    "A tab is a name, or null where the page opens with none.", nameof(opensWithTab));
            }
            if (emptyText != null && string.IsNullOrWhiteSpace(emptyText))
            {
                throw new ArgumentException(
                    "A page's empty words are null, or words that are not empty.", nameof(emptyText));
            }
            if (emptyDetail != null && string.IsNullOrWhiteSpace(emptyDetail))
            {
                throw new ArgumentException(
                    "A page's empty detail is null, or words that are not empty.", nameof(emptyDetail));
            }
            if (emptyDetail != null && emptyText == null)
            {
                throw new ArgumentException(
                    "A page's empty detail goes under its empty words: give emptyText too.", nameof(emptyDetail));
            }
            if (section != null && string.IsNullOrWhiteSpace(section))
            {
                throw new ArgumentException(
                    "A page's section is null, or words that are not empty.", nameof(section));
            }
            if (hasTheIdOfAnother)
            {
                throw new ArgumentException(
                    "The empty state's action '" + emptyAction.Id
                        + "' has the id of another of the page's actions: give it its own, or the same action.",
                    nameof(emptyAction));
            }
            RequireNoAlternatives(actions, nameof(actions));
            if (emptyAction != null)
                RequireNoAlternatives(new[] { emptyAction }, nameof(emptyAction));
            if (emptyChoice != null)
                RequireNoAlternatives(emptyChoice.Items, nameof(emptyChoice));
            if (export != null)
                RequireExport(export, actions, emptyAction, emptyChoice);

            Id = id;
            Title = title;
            MainAction = main;
            OtherActions = others.AsReadOnly();
            OpensWithTab = opensWithTab;
            EmptyText = emptyText;
            EmptyAction = emptyAction;
            EmptyChoice = emptyChoice;
            EmptyDetail = emptyDetail;
            Section = section;
            Export = export;
            banners = new List<PageBanner>().AsReadOnly();
        }

        /// <summary>The page's id: the part in small letters, a dot, and the page's name.</summary>
        public string Id { get; }

        /// <summary>The page's title, as B1b and the title bar show it.</summary>
        public string Title { get; }

        /// <summary>The page's main action, the one A2 shows, or null where the page has none.</summary>
        public PageAction MainAction { get; }

        /// <summary>The page's actions other than its main one, in the order given.</summary>
        public IReadOnlyList<PageAction> OtherActions { get; }

        /// <summary>
        /// The page's export, or null where it has none: A2.3, the place Share held, draws it as a split button, its label
        /// on the main part and its alternatives in the menu its chevron opens, «Export PDF ▾ Export CAD» for RebarX's
        /// Drawing page (the owner's word, #1191; the seam agreed on #1167, 2026-12-20). A page with none draws nothing at
        /// A2.3. It is given apart from the page's actions, as the empty state's action is, because its place is its own:
        /// A2.2 takes the main action by its emphasis, and A2.5 the rest.
        /// </summary>
        public PageAction Export { get; private set; }

        /// <summary>Refreshes the split button when the page selection changes.</summary>
        public void SetExport(PageAction export)
        {
            var actions = new List<PageAction>(OtherActions);
            if (MainAction != null) actions.Add(MainAction);
            RequireExport(export ?? throw new ArgumentNullException(nameof(export)), actions, EmptyAction, EmptyChoice);
            Export = export;
        }

        /// <summary>The tab of the side pane the page opens with, or null where it opens with none.</summary>
        public string OpensWithTab { get; }

        /// <summary>
        /// The page's one selection, shared by the page, the side pane and Excel (W-S6 part 4, #900): each sends what its
        /// user selected and shows what the others sent.
        /// </summary>
        public SelectionChannel Selection { get; } = new SelectionChannel();

        /// <summary>
        /// The product's words for the page's empty state, such as what to do first, or null to leave them to the
        /// window. The empty state draws them as a heading when <see cref="EmptyDetail"/> is given.
        /// </summary>
        public string EmptyText { get; }

        /// <summary>
        /// The action the page's empty state offers as its button, such as the action that makes its first data, or
        /// null where it offers none. It may be one of the page's actions, as the same object. The empty state draws
        /// it after <see cref="EmptyChoice"/>.
        /// </summary>
        public PageAction EmptyAction { get; }

        /// <summary>
        /// The drop-down the page's empty state offers before its action, or null where it offers none. The empty
        /// state draws it first, then <see cref="EmptyAction"/>: the owner's two actions of 2026-12-15 (#310
        /// issuecomment-7746445570, relayed on #306 issuecomment-7746678292).
        /// </summary>
        public PageChoice EmptyChoice { get; }

        /// <summary>
        /// A sentence the page's empty state draws under its words, such as what the first step does, or null for
        /// none. With it, the empty state draws <see cref="EmptyText"/> as a heading.
        /// </summary>
        public string EmptyDetail { get; }

        /// <summary>
        /// The words of the heading B1b lists the page under in its element, such as Input, or null where the page
        /// is under none. The element's pages stay in the order given: B1b draws a heading before the first page of
        /// each section, and a line before a page of no section that follows a page of one. The concept the owner
        /// approved, v26 (docs/rebarx/pages/2026-12-16-piles-module-concept-v26/review-v26.html lines 187-188 and
        /// 594-597; README "v22"), lists RebarX's input pages under Input and its output pages under Output, with
        /// Settings last, under neither, after a line (#1096).
        /// </summary>
        public string Section { get; }

        /// <summary>The count a page's row shows in B1b, such as its number of issues, or null for none.</summary>
        /// <exception cref="ArgumentOutOfRangeException">A value below 0 is set.</exception>
        public int? Count
        {
            get { return count; }
            set
            {
                if (value < 0)
                {
                    throw new ArgumentOutOfRangeException(
                        nameof(value), value, "A count a page's row shows is 0 or more.");
                }
                count = value;
            }
        }

        /// <summary>
        /// What the page shows in C, the main area, besides its banners: <see cref="PageState.Content"/> at first.
        /// The page shows its banners in every state.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">
        /// A value that is not one of <see cref="PageState"/> is set; the state is then left as it was.
        /// </exception>
        public PageState State
        {
            get { return state; }
            set
            {
                if (!Enum.IsDefined(typeof(PageState), value))
                {
                    throw new ArgumentOutOfRangeException(
                        nameof(value), value, "A page shows its content, has nothing to show yet, or reads its data.");
                }
                state = value;
            }
        }

        /// <summary>
        /// The page's banners, in the order they were first shown: none at first. A list read before a banner is
        /// shown or closed keeps what it read.
        /// </summary>
        public IReadOnlyList<PageBanner> Banners
        {
            get { return banners; }
        }

        /// <summary>
        /// Shows a banner at the top of the page. A banner whose <see cref="PageBanner.Id"/> is already shown takes
        /// that banner's place, so a product updates a banner by showing it again; any other is shown last.
        /// </summary>
        /// <param name="banner">The banner to show.</param>
        /// <exception cref="ArgumentNullException"><paramref name="banner"/> is null.</exception>
        public void Show(PageBanner banner)
        {
            if (banner == null)
            {
                throw new ArgumentNullException(nameof(banner));
            }

            var shown = new List<PageBanner>(banners);
            int place = shown.FindIndex(one => string.Equals(one.Id, banner.Id, StringComparison.Ordinal));
            if (place < 0)
            {
                shown.Add(banner);
            }
            else
            {
                shown[place] = banner;
            }
            banners = shown.AsReadOnly();
        }

        // Alternatives are drawn only at A2.3, so an action given anywhere else with some is refused, not drawn without them.
        private static void RequireNoAlternatives(IEnumerable<PageAction> actions, string paramName)
        {
            if (actions == null)
                return;
            foreach (PageAction action in actions)
            {
                if (action != null && action.Alternatives.Count > 0)
                {
                    throw new ArgumentException(
                        "The action '" + action.Id + "' has alternatives, which only A2.3 draws: give it as the page's export.",
                        paramName);
                }
            }
        }

        // The export is a split: a main command and one alternative or more, each with an id no other action of the page has.
        // The split runs its commands at once: the window has no confirm (G2) yet, and ButtonSlot.Press refuses a command
        // that asks first, so such a command is refused here rather than thrown on the window's thread when pressed.
        private static void RequireExport(
            PageAction export, IEnumerable<PageAction> actions, PageAction emptyAction, PageChoice emptyChoice)
        {
            if (export.Alternatives.Count == 0)
            {
                throw new ArgumentException(
                    "A page's export is a split button: give its action one alternative or more.", nameof(export));
            }
            if (export.AsksFirst)
                throw PageAction.AsksFirstIn("A page's export", export, nameof(export));
            foreach (PageAction alternative in export.Alternatives)
            {
                if (alternative.AsksFirst)
                    throw PageAction.AsksFirstIn("A page's export", alternative, nameof(export));
            }
            var taken = new HashSet<string>(StringComparer.Ordinal);
            if (actions != null)
            {
                foreach (PageAction action in actions)
                    taken.Add(action.Id);
            }
            if (emptyAction != null)
                taken.Add(emptyAction.Id);
            if (emptyChoice != null)
                taken.Add(emptyChoice.Id);
            var ids = new List<string> { export.Id };
            foreach (PageAction alternative in export.Alternatives)
                ids.Add(alternative.Id);
            foreach (string id in ids)
            {
                if (taken.Contains(id))
                {
                    throw new ArgumentException(
                        "The export's id '" + id + "' is another of the page's actions: give it its own.", nameof(export));
                }
            }
        }

        /// <summary>Closes the banner of the page that has an id.</summary>
        /// <param name="id">
        /// The id of the banner to close, told apart by letter case, or null, which closes none.
        /// </param>
        /// <returns>True where a banner had the id and is closed; false where none has it.</returns>
        public bool Close(string id)
        {
            if (id == null)
            {
                return false;
            }

            var shown = new List<PageBanner>(banners);
            PageBanner closed = shown.Find(one => string.Equals(one.Id, id, StringComparison.Ordinal));
            if (closed == null)
            {
                return false;
            }
            shown.Remove(closed);
            banners = shown.AsReadOnly();
            closed.Closed?.Invoke();
            return true;
        }
    }
}
