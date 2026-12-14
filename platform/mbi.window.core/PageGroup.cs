using System;
using System.Collections.Generic;

namespace mbi.window.core
{
    /// <summary>
    /// One group of the window's list's B1b (#306, part 6): a module's pages, or the tools. It keeps its pages as data,
    /// in the order given, and each of them has its own id.
    /// </summary>
    public sealed class PageGroup
    {
        /// <summary>Makes one group of B1b.</summary>
        /// <param name="id">The group's id.</param>
        /// <param name="title">The group's title, as B1b shows it.</param>
        /// <param name="kind">The group's kind.</param>
        /// <param name="pages">The group's pages, in the order B1b shows them. An empty list is allowed.</param>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="id"/>, <paramref name="title"/> or <paramref name="pages"/> is null.
        /// </exception>
        /// <exception cref="ArgumentException">
        /// <paramref name="id"/> or <paramref name="title"/> is empty or only white space, or <paramref name="pages"/>
        /// holds a null entry or two pages with one id.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        /// <paramref name="kind"/> is not one of <see cref="PageGroupKind"/>.
        /// </exception>
        public PageGroup(string id, string title, PageGroupKind kind, IEnumerable<WindowPage> pages)
        {
            RequireText(id, nameof(id), "A group needs an id that is not empty.");
            RequireText(title, nameof(title), "A group needs a title that is not empty.");
            if (kind != PageGroupKind.Module && kind != PageGroupKind.Tools)
                throw new ArgumentOutOfRangeException(nameof(kind), kind, "A group is a module's or the tools'.");
            if (pages == null)
                throw new ArgumentNullException(nameof(pages));

            var copy = new List<WindowPage>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (WindowPage page in pages)
            {
                if (page == null)
                    throw new ArgumentException("A page of a group is not null.", nameof(pages));
                if (!seen.Add(page.Id))
                {
                    throw new ArgumentException(
                        "Two pages of a group have the id '" + page.Id + "'.", nameof(pages));
                }
                copy.Add(page);
            }

            Id = id;
            Title = title;
            Kind = kind;
            Pages = copy.AsReadOnly();
        }

        /// <summary>The group's id.</summary>
        public string Id { get; }

        /// <summary>The group's title, as B1b shows it.</summary>
        public string Title { get; }

        /// <summary>The group's kind.</summary>
        public PageGroupKind Kind { get; }

        /// <summary>The group's pages, in the order given.</summary>
        public IReadOnlyList<WindowPage> Pages { get; }

        /// <summary>
        /// The page with that id, compared letter by letter, or null where the group has none, or where the id is null.
        /// </summary>
        /// <param name="id">The page's id.</param>
        public WindowPage this[string id]
        {
            get
            {
                foreach (WindowPage page in Pages)
                {
                    if (string.Equals(page.Id, id, StringComparison.Ordinal))
                        return page;
                }
                return null;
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
