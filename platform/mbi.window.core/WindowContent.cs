using System;
using System.Collections.Generic;

namespace mbi.window.core
{
    /// <summary>
    /// What one product puts in the window (#306, part 6): its groups for the window's list's B1b, and the tabs it
    /// supplies to the side pane. A content is checked once, when it is made: each group and each tab has its own id,
    /// a page's id names it across the window, and a page opens only with a tab the product supplies. The core holds
    /// it as data, set and read on the window's UI thread; the shell's adapter fills it from a module's
    /// <c>IShellContent</c> (#136, issuecomment-7703763471).
    /// </summary>
    public sealed class WindowContent
    {
        /// <summary>Makes what one product puts in the window.</summary>
        /// <param name="groups">
        /// The product's groups for B1b, in the order it shows them. At most one of them is for the tools. An empty
        /// list is allowed.
        /// </param>
        /// <param name="tabs">
        /// The tabs the product supplies to the side pane, in the order it shows them, or null where it supplies
        /// none. Every page that opens with a tab finds that tab among them.
        /// </param>
        /// <exception cref="ArgumentNullException"><paramref name="groups"/> is null.</exception>
        /// <exception cref="ArgumentException">
        /// <paramref name="groups"/> holds a null entry, two groups with one id or two groups for the tools, or two
        /// pages with one id in any element of any group; <paramref name="tabs"/> holds a null entry or two tabs with
        /// one id; or a page opens with a tab that is not among <paramref name="tabs"/>.
        /// </exception>
        public WindowContent(IEnumerable<PageGroup> groups, IEnumerable<SideTab> tabs = null)
        {
            if (groups == null)
                throw new ArgumentNullException(nameof(groups));

            var groupCopy = new List<PageGroup>();
            var groupIds = new HashSet<string>(StringComparer.Ordinal);
            var pageIds = new HashSet<string>(StringComparer.Ordinal);
            bool hasTools = false;
            foreach (PageGroup group in groups)
            {
                if (group == null)
                    throw new ArgumentException("A group of a content is not null.", nameof(groups));
                if (!groupIds.Add(group.Id))
                {
                    throw new ArgumentException(
                        "Two groups have the id '" + group.Id + "'.", nameof(groups));
                }
                if (group.Kind == PageGroupKind.Tools)
                {
                    if (hasTools)
                        throw new ArgumentException("The window has one group for the tools (#306).", nameof(groups));
                    hasTools = true;
                }
                foreach (PageElement element in group.Elements)
                {
                    foreach (WindowPage page in element.Pages)
                    {
                        if (!pageIds.Add(page.Id))
                        {
                            throw new ArgumentException(
                                "Two pages of the window have the id '" + page.Id + "'.", nameof(groups));
                        }
                    }
                }
                groupCopy.Add(group);
            }

            var tabCopy = new List<SideTab>();
            var tabIds = new HashSet<string>(StringComparer.Ordinal);
            if (tabs != null)
            {
                foreach (SideTab tab in tabs)
                {
                    if (tab == null)
                        throw new ArgumentException("A tab of a content is not null.", nameof(tabs));
                    if (!tabIds.Add(tab.Id))
                    {
                        throw new ArgumentException(
                            "Two tabs have the id '" + tab.Id + "'.", nameof(tabs));
                    }
                    tabCopy.Add(tab);
                }
            }

            // A page opens only with a tab the product supplies: the pane opens on that tab.
            foreach (PageGroup group in groupCopy)
            {
                foreach (PageElement element in group.Elements)
                {
                    foreach (WindowPage page in element.Pages)
                    {
                        if (page.OpensWithTab != null && !tabIds.Contains(page.OpensWithTab))
                        {
                            throw new ArgumentException(
                                "The page '" + page.Id + "' opens with the tab '" + page.OpensWithTab
                                + "', which the product does not supply (#306).", nameof(tabs));
                        }
                    }
                }
            }

            Groups = groupCopy.AsReadOnly();
            Tabs = tabCopy.AsReadOnly();
        }

        /// <summary>The product's groups for B1b, in the order given.</summary>
        public IReadOnlyList<PageGroup> Groups { get; }

        /// <summary>The tabs the product supplies to the side pane, in the order given.</summary>
        public IReadOnlyList<SideTab> Tabs { get; }

        /// <summary>
        /// The page with that id in any element of any group, compared letter by letter, or null where the content has
        /// none, or where the id is null.
        /// </summary>
        /// <param name="id">The page's id.</param>
        public WindowPage Page(string id)
        {
            foreach (PageGroup group in Groups)
            {
                WindowPage page = group[id];
                if (page != null)
                    return page;
            }
            return null;
        }

        /// <summary>
        /// The group that holds the page with that id in one of its elements, or null where none does, or where the id
        /// is null. The group's <see cref="PageGroup.ElementOf"/> then gives the page's element.
        /// </summary>
        /// <param name="pageId">The page's id.</param>
        public PageGroup GroupOf(string pageId)
        {
            foreach (PageGroup group in Groups)
            {
                if (group[pageId] != null)
                    return group;
            }
            return null;
        }

        /// <summary>
        /// The tab with that id, compared letter by letter, or null where the product supplies none, or where the id
        /// is null.
        /// </summary>
        /// <param name="id">The tab's id.</param>
        public SideTab Tab(string id)
        {
            foreach (SideTab tab in Tabs)
            {
                if (string.Equals(tab.Id, id, StringComparison.Ordinal))
                    return tab;
            }
            return null;
        }
    }
}
