using System;
using System.Collections.Generic;
using System.Linq;
using mbi.window.core;

namespace mbi.window.pages
{
    /// <summary>An optional starting place, separate from the list of open projects.</summary>
    public sealed class ProjectWelcome
    {
        /// <summary>The product supplies its title, new-project actions and the indexes that start menu groups.</summary>
        public ProjectWelcome(string title, PageChoice create, params int[] breaks)
        {
            if (string.IsNullOrWhiteSpace(title)) throw new ArgumentException(nameof(title));
            Title = title;
            Create = create ?? throw new ArgumentNullException(nameof(create));
            if (breaks == null || breaks.Any(i => i <= 0 || i >= create.Items.Count))
                throw new ArgumentOutOfRangeException(nameof(breaks));
            Breaks = Array.AsReadOnly(breaks.Distinct().OrderBy(i => i).ToArray());
        }

        /// <summary>The greeting.</summary>
        public string Title { get; }
        /// <summary>The different ways to start.</summary>
        public PageChoice Create { get; }
        /// <summary>Optional starting inputs. The product opens a new instance on each request.</summary>
        public ProjectSetup Setup { get; set; }
        /// <summary>Indexes of choices that follow a divider.</summary>
        public IReadOnlyList<int> Breaks { get; }
    }
}
