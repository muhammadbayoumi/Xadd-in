using System;
using mbi.platform;
using mbi.platform.validation;

namespace mbi.window.pages
{
    /// <summary>
    /// Where a window goes: a page or a side tab, and what on it. The product says where, and has shown by then what the place
    /// needs, such as the type whose zones hold the row; the window opens it and puts its cursor there.
    /// </summary>
    public sealed class PagePlace
    {
        private PagePlace(string pageOrTabId, EntityRef entity, string newRowOf, Finding finding)
        {
            if (string.IsNullOrWhiteSpace(pageOrTabId)) throw new ArgumentException("The page is missing.", nameof(pageOrTabId));
            PageOrTabId = pageOrTabId;
            Entity = entity;
            NewRowOf = newRowOf;
            Finding = finding;
        }

        /// <summary>A page or a side tab, with nothing more.</summary>
        /// <exception cref="ArgumentException"><paramref name="pageOrTabId"/> is blank.</exception>
        public static PagePlace Of(string pageOrTabId) => new PagePlace(pageOrTabId, default(EntityRef), null, null);

        /// <summary>A row, a column or a cell of a page's table, as <see cref="TableEntities"/> names it.</summary>
        /// <exception cref="ArgumentException"><paramref name="pageId"/> is blank, or <paramref name="entity"/> names nothing.</exception>
        public static PagePlace Of(string pageId, EntityRef entity)
            => new PagePlace(pageId, entity.IsEmpty ? throw new ArgumentException("The place names no row and no cell.", nameof(entity)) : entity, null, null);

        /// <summary>The first cell of a new row of a page's table, ready to be typed in.</summary>
        /// <exception cref="ArgumentException"><paramref name="pageId"/> or <paramref name="tableId"/> is blank.</exception>
        public static PagePlace NewRow(string pageId, string tableId)
            => new PagePlace(pageId, default(EntityRef), string.IsNullOrWhiteSpace(tableId) ? throw new ArgumentException("The table is missing.", nameof(tableId)) : tableId, null);

        /// <summary>One finding in the side tab that lists them.</summary>
        /// <exception cref="ArgumentException"><paramref name="tabId"/> is blank.</exception>
        /// <exception cref="ArgumentNullException"><paramref name="finding"/> is null.</exception>
        public static PagePlace Of(string tabId, Finding finding)
            => new PagePlace(tabId, default(EntityRef), null, finding ?? throw new ArgumentNullException(nameof(finding)));

        /// <summary>The page's or the tab's id in the window's content.</summary>
        public string PageOrTabId { get; }

        /// <summary>The row, the column or the cell, or empty.</summary>
        public EntityRef Entity { get; }

        /// <summary>The id of the table whose new row it is, or null.</summary>
        public string NewRowOf { get; }

        /// <summary>The finding, or null.</summary>
        public Finding Finding { get; }
    }
}
