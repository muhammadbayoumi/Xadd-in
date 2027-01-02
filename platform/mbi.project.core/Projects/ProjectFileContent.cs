using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;
using mbi.platform.hosting;

namespace mbi.platform.projects
{
    /// <summary>What a project's file is to hold (#1956, section 4.2 of its design).</summary>
    public sealed class ProjectFileContent
    {
        /// <summary>Puts a file's content together.</summary>
        /// <param name="tables">The project's tables, one for each of its format's, in any order.</param>
        /// <param name="results">The result sheets, or null for none.</param>
        /// <param name="openQuestions">The questions still open about a renamed type, or null when none is.</param>
        /// <param name="projectData">Optional product data.</param>
        /// <param name="date1904">Whether the dates in the tables count from 1904, as the file they came from did.</param>
        /// <exception cref="ArgumentException">A table is null, or two have one id.</exception>
        public ProjectFileContent(IReadOnlyList<TableContent> tables, ProjectFileResults results = null, string openQuestions = null, bool date1904 = false, string projectData = null)
        {
            if (tables == null || tables.Any(t => t == null)) throw new ArgumentException("A table is missing.", nameof(tables));
            if (tables.Select(t => t.TableId).Distinct(StringComparer.Ordinal).Count() != tables.Count) throw new ArgumentException("Two tables have one id.", nameof(tables));
            Tables = tables.ToList().AsReadOnly();
            Results = results;
            OpenQuestions = openQuestions;
            ProjectData = projectData;
            Date1904 = date1904;
        }

        /// <summary>The project's tables.</summary>
        public IReadOnlyList<TableContent> Tables { get; }

        /// <summary>The result sheets, or null for none.</summary>
        public ProjectFileResults Results { get; }

        /// <summary>The questions still open about a renamed type, or null when none is.</summary>
        public string OpenQuestions { get; }

        /// <summary>Optional product data carried with the tables.</summary>
        public string ProjectData { get; }

        /// <summary>Whether the dates in the tables count from 1904.</summary>
        public bool Date1904 { get; }
    }

    /// <summary>
    /// The sheets a calculation gives, as output: never read back as input. A project that could not be calculated gives the same sheet
    /// with the reason in its lines and no row in its tables.
    /// </summary>
    public sealed class ProjectFileResults
    {
        /// <summary>Puts the result sheets together.</summary>
        /// <param name="sheets">The sheets and their stamp.</param>
        /// <param name="inputFingerprint">The fingerprint of the tables they were calculated from, as the stamp takes it.</param>
        /// <param name="hasher">What the stamp's own fingerprint of the results is made with, so that an open workbook tells a sheet nobody changed.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        /// <exception cref="ArgumentException"><paramref name="inputFingerprint"/> is no fingerprint.</exception>
        public ProjectFileResults(ResultSheetSet sheets, string inputFingerprint, IContentHasher hasher)
        {
            Sheets = sheets ?? throw new ArgumentNullException(nameof(sheets));
            if (!ResultSheetWrite.IsFingerprint(inputFingerprint)) throw new ArgumentException("The fingerprint of the inputs is 64 lowercase hexadecimal digits.", nameof(inputFingerprint));
            InputFingerprint = inputFingerprint;
            Hasher = hasher ?? throw new ArgumentNullException(nameof(hasher));
        }

        /// <summary>
        /// What is agreed to where the sheets go into an open workbook of the project: everything that can be. The file is the project's own, and what the user
        /// added to its sheets is not looked for (the owner on #1956, 2026-12-26).
        /// </summary>
        public const ResultSheetAgreements Agreed = ResultSheetAgreements.RewriteUnreadableStamp | ResultSheetAgreements.RecreateChangedTables | ResultSheetAgreements.RewriteWithoutTables;

        /// <summary>The sheets and their stamp.</summary>
        public ResultSheetSet Sheets { get; }

        /// <summary>The fingerprint of the tables they were calculated from.</summary>
        public string InputFingerprint { get; }

        internal IContentHasher Hasher { get; }
    }
}
