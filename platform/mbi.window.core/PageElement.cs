using System;
using System.Collections.Generic;

namespace mbi.window.core
{
    /// <summary>
    /// One element of a group of the window's list's B1b (#306, part 6), such as one kind of member: it holds the
    /// element's pages, in the order given, and each of them has its own id. B1b is two levels: a group, its
    /// elements, and their pages (the owner's answer of 2026-12-14, #306 issuecomment-7705789443).
    /// </summary>
    public sealed class PageElement
    {
        /// <summary>Makes one element of a group of B1b.</summary>
        /// <param name="id">The element's id.</param>
        /// <param name="title">The element's title, as B1b shows it.</param>
        /// <param name="pages">The element's pages, in the order B1b shows them. An empty list is allowed.</param>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="id"/>, <paramref name="title"/> or <paramref name="pages"/> is null.
        /// </exception>
        /// <exception cref="ArgumentException">
        /// <paramref name="id"/> or <paramref name="title"/> is empty or only white space, or <paramref name="pages"/>
        /// holds a null entry or two pages with one id.
        /// </exception>
        public PageElement(string id, string title, IEnumerable<WindowPage> pages)
        {
            CoreText.Require(id, nameof(id), "An element needs an id that is not empty.");
            CoreText.Require(title, nameof(title), "An element needs a title that is not empty.");
            if (pages == null)
                throw new ArgumentNullException(nameof(pages));

            var copy = new List<WindowPage>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (WindowPage page in pages)
            {
                if (page == null)
                    throw new ArgumentException("A page of an element is not null.", nameof(pages));
                if (!seen.Add(page.Id))
                {
                    throw new ArgumentException(
                        "Two pages of an element have the id '" + page.Id + "'.", nameof(pages));
                }
                copy.Add(page);
            }

            Id = id;
            Title = title;
            Pages = copy.AsReadOnly();
        }

        /// <summary>The element's id.</summary>
        public string Id { get; }

        /// <summary>The element's title, as B1b shows it.</summary>
        public string Title { get; }

        /// <summary>The element's pages, in the order given.</summary>
        public IReadOnlyList<WindowPage> Pages { get; }

        /// <summary>
        /// The page with that id, compared letter by letter, or null where the element has none, or where the id is
        /// null.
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
    }
}
