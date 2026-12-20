using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace mbi.rebarx.core
{
    /// <summary>
    /// The values the drawing sheet's title block prints (#755, the owner's answers on #610 step 8), and the rule that
    /// gives each sheet of a pile type its drawing number: the number typed for the type in the pile types table, or
    /// where none is typed, the prefix, the type's mark and the sheet. The project's tables give the values, and the
    /// sheet writes them. The revision and its date and description, the date of issue, the scale, the paper and the
    /// sheet's SHEET n OF m are the sheet's own, and are not kept here.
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

        /// <summary>
        /// The drawing number printed on sheet <paramref name="sheet"/> of the pile type <paramref name="type"/>. A
        /// number typed for the type is every sheet's, and the sheets are told apart by SHEET n OF m. Where none is
        /// typed, the number is made of the prefix, the type's mark and the sheet in two digits ("PRJ-RX-P1-01"), or of
        /// the mark and the sheet alone when the prefix is blank ("P1-01"). The mark is written trimmed, in the case
        /// the caller gave it.
        /// </summary>
        /// <param name="type">
        /// The pile type's mark, matched as <see cref="PileMarks"/> matches one: trimmed, ignoring case.
        /// </param>
        /// <param name="sheet">The sheet's number in its type, from 1.</param>
        /// <returns>The number as the sheet prints it.</returns>
        /// <exception cref="ArgumentException"><paramref name="type"/> is null or blank.</exception>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="sheet"/> is less than 1.</exception>
        public string DrawingNumber(string type, int sheet)
        {
            string mark = PileMarks.Normalize(type);
            if (mark == string.Empty) throw new ArgumentException("A pile type's mark is not blank.", nameof(type));
            if (sheet < 1) throw new ArgumentOutOfRangeException(nameof(sheet), sheet, "A sheet is counted from 1.");
            foreach (KeyValuePair<string, string> pair in _typedNumbers)
            {
                if (!PileMarks.Comparer.Equals(PileMarks.Normalize(pair.Key), mark)) continue;
                // The type's first row alone counts, blank or typed: a later row of the type changes nothing.
                string typed = Trim(pair.Value);
                return typed == string.Empty ? MadeNumber(mark, sheet) : typed;
            }
            return MadeNumber(mark, sheet);
        }

        /// <summary>
        /// A made number: <see cref="DrawingNumberPrefix"/>, the type's mark and the sheet in two digits, the prefix
        /// left out when it is blank.
        /// </summary>
        private string MadeNumber(string mark, int sheet)
        {
            string head = DrawingNumberPrefix == string.Empty ? mark : DrawingNumberPrefix + "-" + mark;
            return head + "-" + sheet.ToString("00", CultureInfo.InvariantCulture);
        }

        /// <summary>A value as it is kept: trimmed, and "" for null.</summary>
        private static string Trim(string value)
        {
            return value == null ? string.Empty : value.Trim();
        }
    }
}
