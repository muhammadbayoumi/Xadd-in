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

        /// <summary>Document type printed when none is supplied.</summary>
        public const string DefaultDocumentType = "REINFORCEMENT SHOP DRAWING";

        /// <summary>Words before the type mark when no drawing title is supplied.</summary>
        public const string DefaultDrawingTitle = "PILE TYPE";

        /// <summary>Scale printed when none is supplied.</summary>
        public const string DefaultScale = "AS SHOWN";

        private readonly string _drawingTitle;

        /// <summary>The typed numbers, a pair per row of the pile types table, in the rows' order.</summary>
        private readonly KeyValuePair<string, string>[] _typedNumbers;

        /// <summary>
        /// Creates the title block's values, trimming whitespace and preserving case. Blank document type,
        /// drawing title and scale use the printing defaults.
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
        /// The fixed part without its trailing separator (<see cref="DrawingNumber"/>). Blank leaves it out.
        /// </param>
        /// <param name="typedNumbers">
        /// One pair per row of the pile types table, in the rows' order: the key is the row's type mark, and the
        /// value the drawing number typed in that row. The pairs are copied, so a change to the caller's list changes
        /// nothing; null is the same as none.
        /// </param>
        /// <param name="documentType">The kind of document printed on each sheet.</param>
        /// <param name="drawingTitle">The words before the type mark.</param>
        /// <param name="scale">The printed scale, independent of the views' scales.</param>
        public TitleBlock(string legalOwner, string project, string client, string drawnBy, string checkedBy,
                          string approvedBy, string status, string drawingNumberPrefix,
                          IEnumerable<KeyValuePair<string, string>> typedNumbers,
                          string documentType = null, string drawingTitle = null, string scale = null)
        {
            LegalOwner = Trim(legalOwner);
            Project = Trim(project);
            Client = Trim(client);
            DrawnBy = Trim(drawnBy);
            CheckedBy = Trim(checkedBy);
            ApprovedBy = Trim(approvedBy);
            Status = Trim(status);
            DrawingNumberPrefix = Trim(drawingNumberPrefix).TrimEnd('-', ' ');
            DocumentType = string.IsNullOrWhiteSpace(documentType) ? DefaultDocumentType : documentType.Trim();
            UsesDefaultTitle = string.IsNullOrWhiteSpace(drawingTitle);
            _drawingTitle = UsesDefaultTitle ? DefaultDrawingTitle : drawingTitle.Trim();
            Scale = string.IsNullOrWhiteSpace(scale) ? DefaultScale : scale.Trim();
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

        /// <summary>Whether the sheet uses only the standard title words.</summary>
        public bool UsesDefaultTitle { get; }

        /// <summary>The document type printed on every sheet.</summary>
        public string DocumentType { get; }

        /// <summary>The scale printed on every sheet.</summary>
        public string Scale { get; }

        /// <summary>The full project title followed by the pile type mark.</summary>
        public string DrawingTitle(string mark) => _drawingTitle + " " + mark;

        /// <summary>Measure the title once up to the box width, then reserve space for each complete mark.</summary>
        public Func<string, (string Text, bool Shortened)> FitTitles(Func<string, double> width, double room)
        {
            if (UsesDefaultTitle || width == null) return mark => (DrawingTitle(mark), false);
            var advances = new List<double> { 0 };
            for (int i = 0; i < _drawingTitle.Length; i++)
            {
                int length = char.IsSurrogatePair(_drawingTitle, i) ? 2 : 1;
                double next = advances[advances.Count - 1] + width(_drawingTitle.Substring(i, length));
                if (next > room) break;
                if (length == 2) { advances.Add(next); i++; }
                advances.Add(next);
            }
            double dots = width("…");
            return mark =>
            {
                double left = room - width(" " + mark);
                if (advances.Count > _drawingTitle.Length && advances[_drawingTitle.Length] <= left)
                    return (DrawingTitle(mark), false);
                if (left < dots) return (mark, true);
                int end = advances.BinarySearch(left - dots);
                if (end < 0) end = ~end - 1;
                if (end > 0 && char.IsHighSurrogate(_drawingTitle[end - 1])) end--;
                return (_drawingTitle.Substring(0, end).TrimEnd() + "… " + mark, true);
            };
        }

        /// <summary>The legal owner's name as printed in the title block.</summary>
        public string PrintedOwner(Func<string, bool> fits)
        {
            string words = LegalOwner;
            if (fits == null || fits(words)) return words;
            int low = 0, high = words.Length;
            while (high - low > 1)
            {
                int mid = (low + high) / 2;
                if (fits(words.Substring(0, mid) + "…")) low = mid;
                else high = mid;
            }
            if (low > 0 && char.IsHighSurrogate(words[low - 1])) low--;
            return words.Substring(0, low) + "…";
        }

        /// <summary>The fixed part, project sheet number and the sheet's newest revision, omitting blank parts.</summary>
        public string DrawingNumber(string type, int sheet, string revision = null)
        {
            string number = ScheduleNumber(type, sheet), mark = Trim(revision);
            return mark.Length == 0 ? number : number + "-" + mark;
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
