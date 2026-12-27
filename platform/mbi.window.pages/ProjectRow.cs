using System;
using System.Collections.Generic;
using mbi.window.core;

namespace mbi.window.pages
{
    /// <summary>One open project in the window's list of them (#1956, picture 18): its name, its product, its file, and what that is to it.</summary>
    public sealed class ProjectRow
    {
        /// <summary>The headers of the list's columns, in their order.</summary>
        public static readonly IReadOnlyList<string> Headers = new[] { "Project", "Product", "File", "State" };

        internal ProjectRow(string key, IReadOnlyList<string> cells, Action show, PageAction close)
        {
            Key = key;
            Cells = cells;
            Show = show;
            Close = close;
        }

        /// <summary>The project's key, by which a window knows the row again.</summary>
        public string Key { get; }

        /// <summary>What the row says, column by column. A project with no file has a blank there.</summary>
        public IReadOnlyList<string> Cells { get; }

        /// <summary>Shows the project: a press on the row, or Enter.</summary>
        public Action Show { get; }

        /// <summary>Closes the project, with its question: the row's ×, or Delete.</summary>
        public PageAction Close { get; }
    }
}
