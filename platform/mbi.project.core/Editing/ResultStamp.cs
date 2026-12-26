using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace mbi.platform.editing
{
    /// <summary>
    /// The stamp a result sheet opens with (design 4.6; facts-excel.md 6.5), as RebarX's BBS page draws it: the module's
    /// title in A1, the platform's six rows, the module's own rows, each with its label in column A and its value in
    /// column C, then a note. Every value is text, so no date format, regional order or number format changes it.
    /// </summary>
    public sealed class ResultStamp
    {
        /// <summary>
        /// The labels of rows 2 to 7 (draft words). The reader goes by position, never by label, so a label can change
        /// without making an older stamp unreadable.
        /// </summary>
        public static readonly IReadOnlyList<string> PlatformLabels =
            Array.AsReadOnly(new[] { "Calculated", "Input fingerprint", "Output fingerprint", "Versions", "Workbook", "Results end" });

        // The time as ISO 8601 text with its UTC offset, to the second: 2026-12-03T14:05:12+03:00 (design 4.6, row 3).
        internal const string TimeFormat = "yyyy-MM-dd'T'HH:mm:sszzz";

        // The rows every stamp has, before the module's own: the title, the platform's six and the note.
        internal const int OwnRows = 8;

        // The Versions row: "module 0.1.0; calculation 1", then the module's further versions (design 4.6, row 6).
        internal const string ModulePrefix = "module ";
        internal const string CalculationPrefix = "calculation ";
        internal const string VersionSeparator = "; ";

        // The Versions row's text, as Cells writes it.
        private readonly string versions;

        /// <summary>
        /// Creates a stamp. The fingerprints are not part of it: the input fingerprint is the one the write checks against
        /// the tables (design 3.6.9), and the output fingerprint is known only once the values are read back.
        /// </summary>
        /// <param name="title">The module's title for its results, such as "RebarX results", in A1. A sheet is the module's
        /// only when its A1 holds exactly this text (design 4.6, row 1: the sheet's identity marker), so the title stays
        /// as it is once the module has written a sheet.</param>
        /// <param name="calculated">When the results were calculated, kept to the second; from the module's UI layer, since
        /// the core has no clock.</param>
        /// <param name="moduleVersion">The module's version, without a semicolon.</param>
        /// <param name="calculationVersion">The module's calculation version, raised when the same inputs may give other results.</param>
        /// <param name="workbookName">The workbook's name when written.</param>
        /// <param name="note">The line under the stamp, such as "Written by RebarX and rewritten whole at each press. Edits here are lost."</param>
        /// <param name="otherVersions">The module's further versions, written after the calculation version, such as
        /// "table layout 1" (design 4.6, row 6): each without a semicolon.</param>
        /// <param name="moduleRows">The module's own rows, label and value, written after the platform's six.</param>
        public ResultStamp(string title, DateTimeOffset calculated, string moduleVersion, int calculationVersion,
                           string workbookName, string note, IReadOnlyList<string> otherVersions = null,
                           IReadOnlyList<KeyValuePair<string, string>> moduleRows = null)
        {
            if (!IsVersion(moduleVersion))
                throw new ArgumentException("A module version is required, without a semicolon.", nameof(moduleVersion));
            if (calculationVersion < 0) throw new ArgumentOutOfRangeException(nameof(calculationVersion));
            string[] others = (otherVersions ?? Array.Empty<string>()).ToArray();
            if (!others.All(IsVersion))
                throw new ArgumentException("Each further version is required, without a semicolon.", nameof(otherVersions));

            // The row must fit one cell, first with the two versions every stamp has, then with the module's further ones.
            versions = CellText.Checked(ModulePrefix + moduleVersion + VersionSeparator + CalculationPrefix
                                        + calculationVersion.ToString(CultureInfo.InvariantCulture), nameof(moduleVersion));
            versions = CellText.Checked(string.Join(VersionSeparator, new[] { versions }.Concat(others)), nameof(otherVersions));

            KeyValuePair<string, string>[] rows = (moduleRows ?? Array.Empty<KeyValuePair<string, string>>()).ToArray();
            foreach (KeyValuePair<string, string> row in rows)
            {
                Required(row.Key, nameof(moduleRows));
                if (row.Value == null) throw new ArgumentException("A module row needs its value.", nameof(moduleRows));
                CellText.Checked(row.Value, nameof(moduleRows));
            }

            Title = Required(title, nameof(title));
            Calculated = calculated.AddTicks(-(calculated.Ticks % TimeSpan.TicksPerSecond));
            ModuleVersion = moduleVersion;
            CalculationVersion = calculationVersion;
            OtherVersions = Array.AsReadOnly(others);
            WorkbookName = Required(workbookName, nameof(workbookName));
            Note = Required(note, nameof(note));
            ModuleRows = Array.AsReadOnly(rows);
        }

        /// <summary>The module's title for its results, in A1.</summary>
        public string Title { get; }

        /// <summary>When the results were calculated, to the second.</summary>
        public DateTimeOffset Calculated { get; }

        /// <summary>The module's version.</summary>
        public string ModuleVersion { get; }

        /// <summary>The module's calculation version.</summary>
        public int CalculationVersion { get; }

        /// <summary>The module's further versions, after the calculation version.</summary>
        public IReadOnlyList<string> OtherVersions { get; }

        /// <summary>The workbook's name when written.</summary>
        public string WorkbookName { get; }

        /// <summary>The line under the stamp.</summary>
        public string Note { get; }

        /// <summary>The module's own rows, after the platform's six.</summary>
        public IReadOnlyList<KeyValuePair<string, string>> ModuleRows { get; }

        /// <summary>The rows the stamp fills from row 1: the title, the platform's six, the module's own and the note.</summary>
        public int RowCount => OwnRows + ModuleRows.Count;

        /// <summary>
        /// The stamp's cells, <see cref="RowCount"/> rows by three columns (A, B and C), with the fingerprints in rows 3 and 4
        /// and the results' last row in row 7: <c>null</c> where a cell stays empty. Every value is text, and is written as
        /// text, into cells formatted "@" first: a fingerprint of digits alone, or a workbook named "2026", would otherwise
        /// become a number.
        /// </summary>
        /// <param name="inputFingerprint">The workbook fingerprint of the tables the results come from, as the write checked
        /// it against what the tables hold (design 3.6.9): 64 lowercase hexadecimal digits.</param>
        /// <param name="outputFingerprint">The fingerprint of the sheet's table values as read back: 64 lowercase
        /// hexadecimal digits.</param>
        /// <param name="resultsLastRow">Where the results end: the <see cref="ResultSheetLayout.LastRow"/> of the sheet's
        /// layout in <see cref="ResultSheetPlan.Layout"/>, which the host passes. The next write reads it back
        /// (<see cref="ResultStampRead.ResultsLastRow"/>), so it knows where this one ended.</param>
        public string[,] Cells(string inputFingerprint, string outputFingerprint, int resultsLastRow)
        {
            if (!IsSha256Hex(inputFingerprint))
                throw new ArgumentException("The input fingerprint is 64 lowercase hexadecimal digits.", nameof(inputFingerprint));
            if (!IsSha256Hex(outputFingerprint))
                throw new ArgumentException("The output fingerprint is 64 lowercase hexadecimal digits.", nameof(outputFingerprint));
            if (resultsLastRow <= RowCount || resultsLastRow > RawTable.LastSheetRow)
                throw new ArgumentOutOfRangeException(nameof(resultsLastRow), "The results end under the stamp, on a row the sheet has.");

            string[] values =
            {
                Calculated.ToString(TimeFormat, CultureInfo.InvariantCulture), inputFingerprint, outputFingerprint, versions, WorkbookName,
                resultsLastRow.ToString(CultureInfo.InvariantCulture),
            };

            var cells = new string[RowCount, 3];
            cells[0, 0] = Title;
            for (int i = 0; i < values.Length; i++)
            {
                cells[1 + i, 0] = PlatformLabels[i];
                cells[1 + i, 2] = values[i];
            }
            for (int i = 0; i < ModuleRows.Count; i++)
            {
                cells[1 + PlatformLabels.Count + i, 0] = ModuleRows[i].Key;
                cells[1 + PlatformLabels.Count + i, 2] = ModuleRows[i].Value;
            }
            cells[RowCount - 1, 0] = Note;
            return cells;
        }

        // Whether the text can be one part of the Versions row: not blank, and without the semicolon that parts it.
        internal static bool IsVersion(string text)
        {
            return !string.IsNullOrWhiteSpace(text) && text.IndexOf(';') < 0;
        }

        // Whether the text is a SHA-256 as the host's hasher gives it: 64 lowercase hexadecimal digits.
        internal static bool IsSha256Hex(string text)
        {
            return text != null && text.Length == 64 && text.All(ch => (ch >= '0' && ch <= '9') || (ch >= 'a' && ch <= 'f'));
        }

        // A text the stamp needs: not blank, and short enough for a cell.
        private static string Required(string text, string paramName)
        {
            if (string.IsNullOrWhiteSpace(text)) throw new ArgumentException("The stamp needs this text.", paramName);
            return CellText.Checked(text, paramName);
        }
    }

    /// <summary>What a result sheet's stamp says, read back from the sheet (design 3.6.9, Inspect; 4.6, R-01 and R-02).</summary>
    public sealed class ResultStampRead
    {
        /// <summary>The rows the reader needs: A1 to C7.</summary>
        public const int Rows = 7;

        /// <summary>The columns the reader needs: A to C.</summary>
        public const int Columns = 3;

        private ResultStampRead(DateTimeOffset calculated, string inputFingerprint, string outputFingerprint, string moduleVersion,
                                int calculationVersion, IReadOnlyList<string> otherVersions, string workbookName, int resultsLastRow)
        {
            Calculated = calculated;
            InputFingerprint = inputFingerprint;
            OutputFingerprint = outputFingerprint;
            ModuleVersion = moduleVersion;
            CalculationVersion = calculationVersion;
            OtherVersions = otherVersions;
            WorkbookName = workbookName;
            ResultsLastRow = resultsLastRow;
        }

        /// <summary>When the results were calculated.</summary>
        public DateTimeOffset Calculated { get; }

        /// <summary>The input fingerprint the results were written from (R-01).</summary>
        public string InputFingerprint { get; }

        /// <summary>The output fingerprint of the values as written (R-02).</summary>
        public string OutputFingerprint { get; }

        /// <summary>The module's version when written.</summary>
        public string ModuleVersion { get; }

        /// <summary>The calculation version when written (R-01).</summary>
        public int CalculationVersion { get; }

        /// <summary>The module's further versions when written, such as "table layout 1".</summary>
        public IReadOnlyList<string> OtherVersions { get; }

        /// <summary>The workbook's name when written.</summary>
        public string WorkbookName { get; }

        /// <summary>
        /// The results' last row as written (row 7): the layout's when the sheet was written. It says where the module's
        /// last write ended, so a table of the module's below it was moved there since.
        /// </summary>
        public int ResultsLastRow { get; }

        /// <summary>
        /// Reads a stamp from the <c>Value2</c> of A1:C7, as Excel gives it (design 3.6.9, Inspect). <c>null</c> when the sheet
        /// carries no readable stamp of the module's: A1 is not exactly the title, so the sheet is another's (R-05); or A1 is
        /// the title but a value in C2:C7 is not exactly as the stamp writes it, so the module's stamp cannot be read (R-04).
        /// A1 is read exactly, as the sheet's identity marker (design 4.6, row 1); the labels in A2:A7 are not read. A sheet
        /// written before row 7 existed does not read: it is rewritten in place, with no results row, once the user agrees.
        /// </summary>
        /// <param name="stampValue2">The <c>Value2</c> of A1:C7.</param>
        /// <param name="title">The module's title for its results.</param>
        /// <param name="owned">Whether A1 holds exactly the title, so the sheet is the module's, its stamp read or not.</param>
        public static ResultStampRead TryRead(object stampValue2, string title, out bool owned)
        {
            owned = false;
            if (string.IsNullOrWhiteSpace(title)) throw new ArgumentException("The module's title is required.", nameof(title));
            object[,] cells = ExcelValues.ToGrid(stampValue2, Rows, Columns, nameof(stampValue2));

            if (!(cells[0, 0] is string a1) || !string.Equals(a1, title, StringComparison.Ordinal)) return null;
            owned = true;
            if (!(cells[1, 2] is string time)
                || !DateTimeOffset.TryParseExact(time, ResultStamp.TimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.None,
                                                 out DateTimeOffset calculated)
                || calculated.ToString(ResultStamp.TimeFormat, CultureInfo.InvariantCulture) != time)
                return null;
            if (!(cells[2, 2] is string input) || !ResultStamp.IsSha256Hex(input)) return null;
            if (!(cells[3, 2] is string output) || !ResultStamp.IsSha256Hex(output)) return null;
            if (!(cells[4, 2] is string versions)
                || !TryReadVersions(versions, out string moduleVersion, out int calculationVersion, out IReadOnlyList<string> otherVersions))
                return null;
            if (!(cells[5, 2] is string workbook) || string.IsNullOrWhiteSpace(workbook)) return null;
            if (!(cells[6, 2] is string resultsEnd) || !TryReadResultsLastRow(resultsEnd, out int resultsLastRow)) return null;

            return new ResultStampRead(calculated, input, output, moduleVersion, calculationVersion, otherVersions, workbook, resultsLastRow);
        }

        // The results' last row, as Cells writes it: digits alone, without a leading zero, and from the first row under the
        // shortest stamp to a sheet's last row.
        private static bool TryReadResultsLastRow(string text, out int resultsLastRow)
        {
            resultsLastRow = 0;
            if (text.Length == 0 || text[0] == '0' || !text.All(ch => ch >= '0' && ch <= '9')) return false;
            return int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out resultsLastRow)
                && resultsLastRow >= ResultStamp.OwnRows && resultsLastRow <= RawTable.LastSheetRow;
        }

        // "module 0.1.0; calculation 1", then the module's further versions, each as the stamp writes it.
        private static bool TryReadVersions(string text, out string moduleVersion, out int calculationVersion,
                                            out IReadOnlyList<string> otherVersions)
        {
            moduleVersion = null;
            calculationVersion = 0;
            otherVersions = null;
            string[] parts = text.Split(new[] { ResultStamp.VersionSeparator }, StringSplitOptions.None);
            if (parts.Length < 2
                || !parts[0].StartsWith(ResultStamp.ModulePrefix, StringComparison.Ordinal)
                || !parts[1].StartsWith(ResultStamp.CalculationPrefix, StringComparison.Ordinal))
                return false;

            string module = parts[0].Substring(ResultStamp.ModulePrefix.Length);
            if (!ResultStamp.IsVersion(module)) return false;
            string calculation = parts[1].Substring(ResultStamp.CalculationPrefix.Length);
            if (!int.TryParse(calculation, NumberStyles.None, CultureInfo.InvariantCulture, out calculationVersion)
                || calculationVersion.ToString(CultureInfo.InvariantCulture) != calculation)
                return false;
            string[] others = parts.Skip(2).ToArray();
            if (!others.All(ResultStamp.IsVersion)) return false;

            moduleVersion = module;
            otherVersions = Array.AsReadOnly(others);
            return true;
        }
    }
}
