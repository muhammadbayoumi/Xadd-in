using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace mbi.platform.projects
{
    /// <summary>One project file that a user worked on, with the product it belongs to and when it was used.</summary>
    public sealed class RecentProject
    {
        /// <summary>Creates a recent project row.</summary>
        /// <param name="product">The product, as <see cref="ProjectFormat.Product"/> holds it.</param>
        /// <param name="path">The project file's whole path.</param>
        /// <param name="usedAt">When the project file was used.</param>
        /// <exception cref="ArgumentException"><paramref name="product"/> or <paramref name="path"/> is null, empty or white space.</exception>
        public RecentProject(string product, string path, DateTimeOffset usedAt)
        {
            if (string.IsNullOrWhiteSpace(product)) throw new ArgumentException("A product is needed.", nameof(product));
            if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("A path is needed.", nameof(path));
            Product = product;
            Path = path;
            UsedAt = usedAt;
        }

        /// <summary>The product, as <see cref="ProjectFormat.Product"/> holds it.</summary>
        public string Product { get; }

        /// <summary>The project file's whole path.</summary>
        public string Path { get; }

        /// <summary>When the project file was used.</summary>
        public DateTimeOffset UsedAt { get; }
    }

    /// <summary>The rules for a user's list of recently used project files, with no disk.</summary>
    public static class RecentProjects
    {
        /// <summary>How many closed recent projects the window shows by default.</summary>
        public const int Shown = 5;

        /// <summary>How many recent projects are kept for each product.</summary>
        public const int Kept = 50;

        /// <summary>
        /// Removes every row whose path is the same as <paramref name="used"/> by <see cref="FilePaths.AreSame"/>, whatever its product,
        /// adds <paramref name="used"/>, orders newest first (keeping equal times in order with <paramref name="used"/> first), and drops
        /// any product's oldest rows beyond <see cref="Kept"/>.
        /// </summary>
        /// <param name="all">The list as it stands; never changed.</param>
        /// <param name="used">The row to put in the list.</param>
        /// <returns>The updated list.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="all"/> or <paramref name="used"/> is null.</exception>
        public static IReadOnlyList<RecentProject> With(IReadOnlyList<RecentProject> all, RecentProject used)
        {
            if (all == null) throw new ArgumentNullException(nameof(all));
            if (used == null) throw new ArgumentNullException(nameof(used));

            IEnumerable<RecentProject> ordered = new[] { used }
                .Concat(all.Where(r => !FilePaths.AreSame(r.Path, used.Path)))
                .OrderByDescending(r => r.UsedAt);

            var kept = new List<RecentProject>();
            var counts = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (RecentProject row in ordered)
            {
                int count;
                counts.TryGetValue(row.Product, out count);
                if (count >= Kept) continue;
                counts[row.Product] = count + 1;
                kept.Add(row);
            }

            return kept.AsReadOnly();
        }

        /// <summary>Returns the list without the row whose path matches <paramref name="path"/> by <see cref="FilePaths.AreSame"/>.</summary>
        /// <param name="all">The list as it stands; never changed.</param>
        /// <param name="path">The path to leave out.</param>
        /// <returns>The list without that path, or an equal list when it was not there.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="all"/> or <paramref name="path"/> is null.</exception>
        public static IReadOnlyList<RecentProject> Without(IReadOnlyList<RecentProject> all, string path)
        {
            if (all == null) throw new ArgumentNullException(nameof(all));
            if (path == null) throw new ArgumentNullException(nameof(path));

            return all.Where(r => !FilePaths.AreSame(r.Path, path)).ToList().AsReadOnly();
        }

        /// <summary>
        /// Returns the rows of <paramref name="product"/> (compared with <see cref="StringComparison.Ordinal"/>) whose path is not among
        /// <paramref name="open"/> (by <see cref="FilePaths.AreSame"/>; a null entry is skipped), newest first, at most <paramref name="most"/>.
        /// </summary>
        /// <param name="all">The list as it stands; never changed.</param>
        /// <param name="product">The product to pick.</param>
        /// <param name="open">The paths of currently open projects; nulls are skipped.</param>
        /// <param name="most">The maximum number of rows to return.</param>
        /// <returns>The matching rows, newest first.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="all"/>, <paramref name="product"/> or <paramref name="open"/> is null.</exception>
        public static IReadOnlyList<RecentProject> Of(IReadOnlyList<RecentProject> all, string product, IEnumerable<string> open, int most)
        {
            if (all == null) throw new ArgumentNullException(nameof(all));
            if (product == null) throw new ArgumentNullException(nameof(product));
            if (open == null) throw new ArgumentNullException(nameof(open));

            List<string> openPaths = open.Where(p => p != null).ToList();
            return all
                .Where(r => string.Equals(r.Product, product, StringComparison.Ordinal)
                            && !openPaths.Any(p => FilePaths.AreSame(r.Path, p)))
                .OrderByDescending(r => r.UsedAt)
                .Take(most)
                .ToList()
                .AsReadOnly();
        }
    }

    /// <summary>Keeps a user's list of recent projects on disk.</summary>
    public interface IRecentFile
    {
        /// <summary>Reads the saved list, or returns null when the disk did not let it through. Never throws for that.</summary>
        Task<IReadOnlyList<RecentProject>> ReadAsync();

        /// <summary>
        /// Applies <paramref name="change"/> to the saved list and writes the result, returning the new list, or null when the disk did not
        /// let it through (with nothing changed on disk). Never throws for that.
        /// </summary>
        /// <param name="change">Turns the current list into the next one. What it throws goes to the caller, and the list stays.</param>
        /// <exception cref="InvalidOperationException"><paramref name="change"/> gave null. The list stays.</exception>
        Task<IReadOnlyList<RecentProject>> ChangeAsync(Func<IReadOnlyList<RecentProject>, IReadOnlyList<RecentProject>> change);
    }
}
