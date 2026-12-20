using System;
using System.Collections.Generic;

namespace mbi.window.core
{
    /// <summary>
    /// One group of the window's list's B1b (#306, part 6): a module, with the pages of each of its elements, or the
    /// tools. B1b is two levels: a group, its elements, and their pages (the owner's answer of 2026-12-14, #306
    /// issuecomment-7705789443). It keeps its elements as data, in the order given, and each element of it has its own
    /// id, as each page of the group has.
    /// </summary>
    public sealed class PageGroup
    {
        /// <summary>Makes one group of B1b.</summary>
        /// <param name="id">The group's id.</param>
        /// <param name="title">The group's title, as B1b shows it.</param>
        /// <param name="kind">The group's kind.</param>
        /// <param name="elements">The group's elements, in the order B1b shows them. An empty list is allowed.</param>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="id"/>, <paramref name="title"/> or <paramref name="elements"/> is null.
        /// </exception>
        /// <exception cref="ArgumentException">
        /// <paramref name="id"/> or <paramref name="title"/> is empty or only white space, or <paramref name="elements"/>
        /// holds a null entry, two elements with one id, or two pages with one id in two of its elements.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        /// <paramref name="kind"/> is not one of <see cref="PageGroupKind"/>.
        /// </exception>
        public PageGroup(string id, string title, PageGroupKind kind, IEnumerable<PageElement> elements)
            : this(id, title, kind, elements, null)
        {
        }

        /// <summary>Makes one group of B1b, with the icon its row shows.</summary>
        /// <param name="id">The group's id.</param>
        /// <param name="title">The group's title, as B1b shows it.</param>
        /// <param name="kind">The group's kind.</param>
        /// <param name="elements">The group's elements, in the order B1b shows them. An empty list is allowed.</param>
        /// <param name="glyph">
        /// The name of the window's icon that B1b shows in the row's icon column, as the top block's places name theirs
        /// (#1027), or null for none.
        /// </param>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="id"/>, <paramref name="title"/> or <paramref name="elements"/> is null.
        /// </exception>
        /// <exception cref="ArgumentException">
        /// <paramref name="id"/> or <paramref name="title"/> is empty or only white space, <paramref name="glyph"/> is
        /// empty or only white space, or <paramref name="elements"/> holds a null entry, two elements with one id, or two
        /// pages with one id in two of its elements.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        /// <paramref name="kind"/> is not one of <see cref="PageGroupKind"/>.
        /// </exception>
        public PageGroup(string id, string title, PageGroupKind kind, IEnumerable<PageElement> elements, string glyph)
        {
            if (glyph != null && glyph.Trim().Length == 0)
                throw new ArgumentException("A group's icon is named, or null for none.", nameof(glyph));
            CoreText.Require(id, nameof(id), "A group needs an id that is not empty.");
            CoreText.Require(title, nameof(title), "A group needs a title that is not empty.");
            if (kind != PageGroupKind.Module && kind != PageGroupKind.Tools)
                throw new ArgumentOutOfRangeException(nameof(kind), kind, "A group is a module's or the tools'.");
            if (elements == null)
                throw new ArgumentNullException(nameof(elements));

            var copy = new List<PageElement>();
            var elementIds = new HashSet<string>(StringComparer.Ordinal);
            var pageIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (PageElement element in elements)
            {
                if (element == null)
                    throw new ArgumentException("An element of a group is not null.", nameof(elements));
                if (!elementIds.Add(element.Id))
                {
                    throw new ArgumentException(
                        "Two elements of a group have the id '" + element.Id + "'.", nameof(elements));
                }
                foreach (WindowPage page in element.Pages)
                {
                    if (!pageIds.Add(page.Id))
                    {
                        throw new ArgumentException(
                            "Two pages of a group have the id '" + page.Id + "'.", nameof(elements));
                    }
                }
                copy.Add(element);
            }

            Id = id;
            Title = title;
            Kind = kind;
            Elements = copy.AsReadOnly();
            Glyph = glyph;
        }

        /// <summary>The name of the icon B1b shows in the group's row, or null for none.</summary>
        public string Glyph { get; }

        /// <summary>The group's id.</summary>
        public string Id { get; }

        /// <summary>The group's title, as B1b shows it.</summary>
        public string Title { get; }

        /// <summary>The group's kind.</summary>
        public PageGroupKind Kind { get; }

        /// <summary>The group's elements, in the order given.</summary>
        public IReadOnlyList<PageElement> Elements { get; }

        /// <summary>
        /// The page with that id in any of the group's elements, compared letter by letter, or null where the group has
        /// none, or where the id is null.
        /// </summary>
        /// <param name="id">The page's id.</param>
        public WindowPage this[string id]
        {
            get
            {
                foreach (PageElement element in Elements)
                {
                    WindowPage page = element[id];
                    if (page != null)
                        return page;
                }
                return null;
            }
        }

        /// <summary>
        /// The element of the group that holds the page with that id, compared letter by letter, or null where none
        /// of its elements holds it, or where the id is null.
        /// </summary>
        /// <param name="pageId">The page's id.</param>
        public PageElement ElementOf(string pageId)
        {
            foreach (PageElement element in Elements)
            {
                if (element[pageId] != null)
                    return element;
            }
            return null;
        }
    }
}
