using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace mbi.rebarx.core
{
    /// <summary>
    /// The title block values and the rule for numbering the project's sheets. A number typed for a pile type
    /// replaces the project prefix. The sheet number and newest revision mark follow it.
    /// </summary>
    public sealed class TitleBlock
    {
        /// <summary>The status a new project starts with (#1106 Q2, #755).</summary>
        public const string DefaultStatus = "FOR APPROVAL";

        /// <summary>The typed numbers, a pair per row of the pile types table, in the rows' order.</summary>
        private readonly KeyValuePair<string, string>[] _typedNumbers;

        /// <summary>
        /// Creates the title block's values. Each string is kept trimmed, and a null as "": nothing else changes, so
        /// the case is kept and a blank stays blank.
        /// </summary>
        /// <param name="legalOwner">The legal owner the sheet names, ISO 7200's LEGAL OWNER.</param>
        /// <param name="project">The project's name.</param>
        /// <param name="client">The client the project is for.</param>
        /// <param name="drawnBy">Who drew the sheet.</param>
        /// <param name="checkedBy">Who checked it.</param>
        /// <param name="approvedBy">Who approved it.</param>
        /// <param name="status">
        /// The status the sheet prints, <see cref="DefaultStatus"/> for a new project; a blank is kept blank.
        /// </param>
        /// <param name="drawingNumberPrefix">
        /// The prefix of a made drawing number (<see cref="DrawingNumber"/>); blank leaves it out.
        /// </param>
        /// <param name="typedNumbers">
        /// One pair per row of the pile types table, in the rows' order: the key is the row's type mark, and the
        /// value the drawing number typed in that row. The pairs are copied, so a change to the caller's list changes
        /// nothing; null is the same as none.
        /// </param>
        public TitleBlock(string legalOwner, string project, string client, string drawnBy, string checkedBy,
                          string approvedBy, string status, string drawingNumberPrefix,
                          IEnumerable<KeyValuePair<string, string>> typedNumbers)
        {
            LegalOwner = Trim(legalOwner);
            Project = Trim(project);
            Client = Trim(client);
            DrawnBy = Trim(drawnBy);
            CheckedBy = Trim(checkedBy);
            ApprovedBy = Trim(approvedBy);
            Status = Trim(status);
            DrawingNumberPrefix = Trim(drawingNumberPrefix);
            _typedNumbers = (typedNumbers ?? Enumerable.Empty<KeyValuePair<string, string>>()).ToArray();
        }

        /// <summary>The legal owner the sheet names, ISO 7200's LEGAL OWNER; "" when blank.</summary>
        public string LegalOwner { get; }

        /// <summary>The project's name; "" when blank.</summary>
        public string Project { get; }

        /// <summary>The client the project is for; "" when blank.</summary>
        public string Client { get; }

        /// <summary>Who drew the sheet; "" when blank.</summary>
        public string DrawnBy { get; }

        /// <summary>Who checked the sheet; "" when blank.</summary>
        public string CheckedBy { get; }

        /// <summary>Who approved the sheet; "" when blank.</summary>
        public string ApprovedBy { get; }

        /// <summary>
        /// The status the sheet prints, <see cref="DefaultStatus"/> for a new project; "" when left blank, and it
        /// stays blank.
        /// </summary>
        public string Status { get; }

        /// <summary>
        /// The prefix of a made drawing number (<see cref="DrawingNumber"/>); "" when blank, which leaves it out.
        /// </summary>
        public string DrawingNumberPrefix { get; }

        private string RevisionMark { get; set; } = "";

        /// <summary>Use the newest revision for these sheets, leaving the shared title unchanged.</summary>
        public TitleBlock WithRevision(string revision)
        {
            string mark = Trim(revision);
            if (mark == RevisionMark) return this;
            var copy = (TitleBlock)MemberwiseClone();
            copy.RevisionMark = mark;
            return copy;
        }

        /// <summary>The fixed part, project sheet number and revision, omitting blank parts.</summary>
        public string DrawingNumber(string type, int sheet)
        {
            string number = ScheduleNumber(type, sheet);
            return RevisionMark.Length == 0 ? number : number + "-" + RevisionMark;
        }

        /// <summary>The A4 reference before its page and revision. An undrawn type has no sheet: its mark stands there.</summary>
        public string ScheduleNumber(string type, int? sheet)
        {
            string mark = PileMarks.Normalize(type);
            if (mark == string.Empty) throw new ArgumentException("A pile type's mark is not blank.", nameof(type));
            if (sheet < 1) throw new ArgumentOutOfRangeException(nameof(sheet), sheet, "A sheet is counted from 1.");
            string prefix = DrawingNumberPrefix;
            foreach (KeyValuePair<string, string> pair in _typedNumbers)
            {
                if (!PileMarks.Comparer.Equals(PileMarks.Normalize(pair.Key), mark)) continue;
                // The first matching row counts even when its number is blank.
                string typed = Trim(pair.Value);
                if (typed.Length != 0) prefix = typed;
                break;
            }
            if (!sheet.HasValue) return (prefix.Length == 0 ? "" : prefix + "-") + mark;
            return (prefix.Length == 0 ? "" : prefix + "-") + sheet.Value.ToString("00", CultureInfo.InvariantCulture);
        }

        /// <summary>A value as it is kept: trimmed, and "" for null.</summary>
        private static string Trim(string value)
        {
            return value == null ? string.Empty : value.Trim();
        }
    }
}
