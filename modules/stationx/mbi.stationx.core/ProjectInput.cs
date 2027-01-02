using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace mbi.stationx.core
{
    /// <summary>
    /// The project's settings as T1 gives them (design 4.2.3): its name, its coordinate system, the matching tolerance
    /// and the alignment's name. A text setting with no value is null.
    /// </summary>
    public sealed class ProjectSettings
    {
        internal ProjectSettings(string projectName, string coordinateSystem, double matchingTolerance,
                                 string alignmentName)
        {
            ProjectName = projectName;
            CoordinateSystem = coordinateSystem;
            MatchingTolerance = matchingTolerance;
            AlignmentName = alignmentName;
        }

        /// <summary>The project's name; null when T1 gives none.</summary>
        public string ProjectName { get; }

        /// <summary>
        /// The coordinate system of the project's coordinates, as free text; null when T1 gives none.
        /// </summary>
        public string CoordinateSystem { get; }

        /// <summary>
        /// The matching tolerance in metres, greater than 0 and at most 1. When T1 gives none that can be used, it is
        /// the layout's default and the issues carry G-01.
        /// </summary>
        public double MatchingTolerance { get; }

        /// <summary>The alignment's name; null when T1 gives none.</summary>
        public string AlignmentName { get; }
    }

    /// <summary>
    /// The project as its tables give it (design 4.3.10), read by <see cref="ProjectReader"/>. T1 gives the
    /// project's settings and the alignment's start, and T2 the alignment's elements. T3 to T8 come with their own
    /// pieces.
    /// </summary>
    public sealed class ProjectInput
    {
        internal ProjectInput(ProjectSettings settings, AlignmentStart roadStart, int layoutVersion,
                              IReadOnlyList<HorizontalElement> elements)
        {
            Settings = Check.NotNull(settings, nameof(settings));
            RoadStart = roadStart;
            LayoutVersion = layoutVersion;
            Elements = new ReadOnlyCollection<HorizontalElement>(Check.NotNull(elements, nameof(elements)).ToList());
        }

        /// <summary>The project's settings.</summary>
        public ProjectSettings Settings { get; }

        /// <summary>
        /// Where the road axis starts; null when it is not complete, because a value of its four settings is missing,
        /// is not a number, or the setting is on two rows or more.
        /// </summary>
        public AlignmentStart RoadStart { get; }

        /// <summary>
        /// The workbook's table layout version as T1 gives it; 0 when T1 gives none that can be read. What is wrong
        /// with a version this build cannot use is the layout gate's to say (T-05 to T-07).
        /// </summary>
        public int LayoutVersion { get; }

        /// <summary>
        /// The alignment's horizontal elements as T2 gives them (design 4.2.6), in the core's math frame and in
        /// ascending No.: one for each row that has no Error of its own and whose No. is neither blank nor shared, so
        /// a row with only a Warning still gives its element. Empty when T2 gives none that can be read: when the
        /// table is missing, lacks a column every row must give, or has no such row. Whether the elements fit
        /// together is <see cref="HorizontalAlignment.Build"/>'s to say. Never null, and a copy.
        /// </summary>
        public IReadOnlyList<HorizontalElement> Elements { get; }
    }

    /// <summary>What one read of the workbook gave: the project, and every issue found on the way.</summary>
    public sealed class ReadOutcome
    {
        internal ReadOutcome(ProjectInput input, IEnumerable<Issue> issues)
        {
            if (input == null) throw new ArgumentNullException(nameof(input));
            if (issues == null) throw new ArgumentNullException(nameof(issues));
            Input = input;
            Issues = new ReadOnlyCollection<Issue>(issues.ToList());
        }

        /// <summary>The project as its tables give it; never null, whatever is wrong with them.</summary>
        public ProjectInput Input { get; }

        /// <summary>
        /// Every issue of the read, in this order: all of T1's, then all of T2's. T1's are the table locator's, then
        /// C-05 for the formulas in the cells StationX reads, when their values may be stale, then those of its rows,
        /// then those of its settings in the layout's order. T2's are the locator's, then C-05 likewise, then those of
        /// its rows in the sheet's order, then H-05 for the No. cells that are blank or shared, then H-06 when there is
        /// no element row.
        /// </summary>
        public IReadOnlyList<Issue> Issues { get; }
    }
}
