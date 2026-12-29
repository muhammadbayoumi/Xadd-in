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
    /// The project as its tables give it (design 4.3.10), read by <see cref="ProjectReader"/>. T2 to T8 come with
    /// their own pieces; this one reads T1.
    /// </summary>
    public sealed class ProjectInput
    {
        internal ProjectInput(ProjectSettings settings, AlignmentStart roadStart, int layoutVersion)
        {
            Settings = Check.NotNull(settings, nameof(settings));
            RoadStart = roadStart;
            LayoutVersion = layoutVersion;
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
        /// Every issue of the read, in this order: the table locator's, then C-05 for the formulas in the cells
        /// StationX reads, then those of T1's rows, then those of its settings in the layout's order.
        /// </summary>
        public IReadOnlyList<Issue> Issues { get; }
    }
}
