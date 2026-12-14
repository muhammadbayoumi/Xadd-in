using System;
using System.Collections.Generic;

namespace mbi.window.core
{
    /// <summary>
    /// One page of a product, as the core holds it for the window (#306, part 6): what the sidebar's B1b lists for it,
    /// and what the open page brings to the title bar: its title, its one main action for A2, its other actions for
    /// the title menu G1, and the side-pane tab it opens with. A page's actions are built once and kept while their
    /// work may run, because a run belongs to its <see cref="ButtonAction"/> object (#342 item 10). The core holds
    /// the page as data, set and read on the window's UI thread.
    /// </summary>
    public sealed class WindowPage
    {
        private int? count;

        /// <summary>Makes one page of a product.</summary>
        /// <param name="id">The page's id: the part in small letters, a dot, and the page's name.</param>
        /// <param name="title">The page's title, as B1b and the title bar show it.</param>
        /// <param name="actions">
        /// The actions the page offers, or null where it offers none. One of them may be its main action: the others
        /// go in the title menu, G1, in this order.
        /// </param>
        /// <param name="opensWithTab">
        /// The tab of the side pane the page opens with, or null where it opens with none. Whether the product has
        /// that tab is not checked here.
        /// </param>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="id"/> or <paramref name="title"/> is null.
        /// </exception>
        /// <exception cref="ArgumentException">
        /// <paramref name="id"/>, <paramref name="title"/> or <paramref name="opensWithTab"/> is empty or only white
        /// space, or <paramref name="actions"/> holds a null entry, two entries with one id, or two main actions.
        /// </exception>
        public WindowPage(string id, string title, IEnumerable<PageAction> actions = null, string opensWithTab = null)
        {
            RequireText(id, nameof(id), "A page needs an id that is not empty.");
            RequireText(title, nameof(title), "A page needs a title that is not empty.");

            var others = new List<PageAction>();
            PageAction main = null;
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
                            "A page has one main action, in A2; its other actions go in its title menu, G1 (#306).",
                            nameof(actions));
                    }
                }
            }
            if (opensWithTab != null && string.IsNullOrWhiteSpace(opensWithTab))
            {
                throw new ArgumentException(
                    "A tab is a name, or null where the page opens with none.", nameof(opensWithTab));
            }

            Id = id;
            Title = title;
            MainAction = main;
            OtherActions = others.AsReadOnly();
            OpensWithTab = opensWithTab;
        }

        /// <summary>The page's id: the part in small letters, a dot, and the page's name.</summary>
        public string Id { get; }

        /// <summary>The page's title, as B1b and the title bar show it.</summary>
        public string Title { get; }

        /// <summary>The page's main action, the one A2 shows, or null where the page has none.</summary>
        public PageAction MainAction { get; }

        /// <summary>The page's actions other than its main one, in the order given.</summary>
        public IReadOnlyList<PageAction> OtherActions { get; }

        /// <summary>The tab of the side pane the page opens with, or null where it opens with none.</summary>
        public string OpensWithTab { get; }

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

        // A text is given: null is missing, and one that is blank is not a name.
        private static void RequireText(string text, string name, string blank)
        {
            if (text == null)
                throw new ArgumentNullException(name);
            if (string.IsNullOrWhiteSpace(text))
                throw new ArgumentException(blank, name);
        }
    }
}
