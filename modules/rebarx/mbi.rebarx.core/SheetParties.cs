using System;
using System.Globalization;

namespace mbi.rebarx.core
{
    /// <summary>
    /// The role of a party the drawing sheet prints a block for: the owner's six party blocks, numbered in his default
    /// order, bottom to top (#1106 -7891703007; #1264). The owner's list has no client block.
    /// </summary>
    public enum PartyRole
    {
        /// <summary>The contractor, the lowest block.</summary>
        Contractor = 0,

        /// <summary>The contractor's designer.</summary>
        ContractorDesigner = 1,

        /// <summary>The owner's consultant.</summary>
        OwnerConsultant = 2,

        /// <summary>The owner's designer.</summary>
        OwnerDesigner = 3,

        /// <summary>The project management office.</summary>
        Pmo = 4,

        /// <summary>The owner, the highest block.</summary>
        Owner = 5,
    }

    /// <summary>
    /// One row of the parties table (<see cref="PileTables.Parties"/>), for its block on the drawing sheet (#1106 T5a). Its
    /// logo is no cell: the sheet reads it from a Logos folder beside the workbook, one image per role (#1106, 2026-12-21).
    /// </summary>
    public sealed class Party
    {
        /// <summary>A party. A null text is read as "".</summary>
        /// <param name="row">The row's 0-based place in its table's read.</param>
        /// <param name="role">The party's role.</param>
        /// <param name="name">Its name in English.</param>
        /// <param name="arabicName">Its name in Arabic; "" when blank.</param>
        /// <param name="address">Its address; "" when blank.</param>
        public Party(int row, PartyRole role, string name, string arabicName, string address)
        {
            Row = row;
            Role = role;
            Name = name ?? string.Empty;
            ArabicName = arabicName ?? string.Empty;
            Address = address ?? string.Empty;
        }

        /// <summary>The row's 0-based place in its table's read.</summary>
        public int Row { get; }

        /// <summary>The party's role, which places its block.</summary>
        public PartyRole Role { get; }

        /// <summary>Its name in English.</summary>
        public string Name { get; }

        /// <summary>Its name in Arabic; "" when blank.</summary>
        public string ArabicName { get; }

        /// <summary>Its address; "" when blank.</summary>
        public string Address { get; }
    }

    /// <summary>One row of the revisions table (<see cref="PileTables.Revisions"/>), for the sheet's revisions block (#1106 T5a).</summary>
    public sealed class Revision
    {
        /// <summary>A revision. A null text is read as "".</summary>
        /// <param name="row">The row's 0-based place in its table's read.</param>
        /// <param name="rev">Its number or letter.</param>
        /// <param name="date">Its date as the sheet prints it; "" when blank.</param>
        /// <param name="description">What it changed.</param>
        /// <param name="by">Who drew it; "" when blank.</param>
        /// <param name="checkedBy">Who checked it; "" when blank.</param>
        /// <param name="approvedBy">Who approved it; "" when blank.</param>
        public Revision(int row, string rev, string date, string description, string by, string checkedBy, string approvedBy)
        {
            Row = row;
            Rev = rev ?? string.Empty;
            Date = date ?? string.Empty;
            Description = description ?? string.Empty;
            By = by ?? string.Empty;
            Checked = checkedBy ?? string.Empty;
            Approved = approvedBy ?? string.Empty;
        }

        /// <summary>The row's 0-based place in its table's read.</summary>
        public int Row { get; }

        /// <summary>Its number or letter, such as 0, 1 or A.</summary>
        public string Rev { get; }

        /// <summary>Its date as the sheet prints it, such as 2025-12-09, or text as typed; "" when blank.</summary>
        public string Date { get; }

        /// <summary>What it changed.</summary>
        public string Description { get; }

        /// <summary>Who drew it; "" when blank.</summary>
        public string By { get; }

        /// <summary>Who checked it; "" when blank.</summary>
        public string Checked { get; }

        /// <summary>Who approved it; "" when blank.</summary>
        public string Approved { get; }

        /// <summary>
        /// The sheet's order of two revs, the oldest first: two revs that are both non-negative whole numbers compare as
        /// numbers, so "2" comes before "10"; any other two compare ordinally, ignoring case. Two numbers of one value
        /// written differently, such as "1" and "01", compare as text, ordinally. A run of digits too long for a 64-bit
        /// number compares as text. The rule is not transitive ("10" &lt; "1a" &lt; "2" &lt; "10"), so a caller sorts rows
        /// that start in a fixed order, never the table's.
        /// </summary>
        public static int CompareRevs(string a, string b)
        {
            a = a ?? string.Empty;
            b = b ?? string.Empty;
            long x, y;
            if (WholeNumber(a, out x) && WholeNumber(b, out y))
            {
                int byNumber = x.CompareTo(y);
                return byNumber != 0 ? byNumber : string.CompareOrdinal(a, b);
            }
            return StringComparer.OrdinalIgnoreCase.Compare(a, b);
        }

        // Digits alone, no sign, no space: a non-negative whole number that fits a long.
        private static bool WholeNumber(string text, out long value)
        {
            value = 0;
            if (text.Length == 0) return false;
            foreach (char c in text)
            {
                if (c < '0' || c > '9') return false;
            }
            return long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value);
        }
    }

    /// <summary>One row of the references table (<see cref="PileTables.References"/>), for the sheet's references block (#1106 T5a).</summary>
    public sealed class Reference
    {
        /// <summary>A reference. A null text is read as "".</summary>
        /// <param name="row">The row's 0-based place in its table's read.</param>
        /// <param name="type">Its kind, such as GENERAL ARRANGEMENT.</param>
        /// <param name="document">Its document number.</param>
        public Reference(int row, string type, string document)
        {
            Row = row;
            Type = type ?? string.Empty;
            Document = document ?? string.Empty;
        }

        /// <summary>The row's 0-based place in its table's read.</summary>
        public int Row { get; }

        /// <summary>Its kind, such as GENERAL ARRANGEMENT.</summary>
        public string Type { get; }

        /// <summary>Its document number; the sheet lists the references in its order, ordinal, ignoring case.</summary>
        public string Document { get; }
    }
}
