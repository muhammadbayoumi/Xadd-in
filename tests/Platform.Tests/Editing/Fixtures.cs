using System;
using System.Globalization;
using System.Linq;
using System.Threading;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbiXaddin.Core;

namespace Platform.Tests.Editing
{
    /// <summary>The host's hasher, as the host will build it: HashUtility behind IContentHasher (design 3.6.6).</summary>
    internal sealed class Sha256Hasher : IContentHasher
    {
        public static readonly Sha256Hasher Instance = new Sha256Hasher();

        public string Sha256Hex(string text) => HashUtility.Sha256Hex(text);
    }

    /// <summary>A hasher that answers with the text it was given, so a failing comparison shows what was hashed.</summary>
    internal sealed class TextHasher : IContentHasher
    {
        public static readonly TextHasher Instance = new TextHasher();

        public string Sha256Hex(string text) => text;
    }

    /// <summary>Tables shaped as Excel gives them (SP-E1 Q8, #128).</summary>
    internal static class Sheet
    {
        /// <summary>The Int32 Excel gives for an error: 0x800A0000 plus its code.</summary>
        public static int Error(int code) => unchecked((int)0x800A0000) + code;

        /// <summary>Several cells: a 1-based object[,].</summary>
        public static object[,] Block(params object[][] rows)
        {
            var block = (object[,])Array.CreateInstance(typeof(object), new[] { rows.Length, rows[0].Length }, new[] { 1, 1 });
            for (int r = 0; r < rows.Length; r++)
            {
                for (int c = 0; c < rows[r].Length; c++)
                    block[r + 1, c + 1] = rows[r][c];
            }
            return block;
        }

        /// <summary>The raw table of an Excel table whose header row is row 1.</summary>
        public static RawTable Table(object[] headers, params object[][] rows) => TableAt(1, headers, rows);

        /// <summary>
        /// The raw table of an Excel table whose header row is <paramref name="headerRow"/>. A row shorter than the
        /// headers is filled with empty cells, as the rest of an Excel row is.
        /// </summary>
        public static RawTable TableAt(int headerRow, object[] headers, params object[][] rows)
        {
            rows = rows.Select(row => row.Concat(Enumerable.Repeat<object>(null, Math.Max(0, headers.Length - row.Length))).ToArray())
                       .ToArray();
            object header = headers.Length == 1 ? headers[0] : Block(headers);
            object body = rows.Length == 0 ? null : rows.Length == 1 && headers.Length == 1 ? rows[0][0] : Block(rows);
            return new RawTable("Piles", headerRow, headers.Length, header, rows.Length, body, rows.Length == 0 ? null : (object)false);
        }

        public static object[] Row(params object[] cells) => cells;
    }

    /// <summary>The schema most tests read against: a pile table keyed by its mark.</summary>
    internal static class Piles
    {
        public static readonly object[] Headers = { "Mark", "Length", "Count", "Active", "Support" };

        public static TableSchema Schema(Func<CellValue, ValueProblem> lengthCheck = null, params string[] keys)
        {
            return new TableSchema("piles", "RebarX_Piles", keys.Length == 0 ? new[] { "Mark" } : keys, new[]
            {
                new ColumnSpec("Mark", ColumnType.Text, required: true),
                new ColumnSpec("Length", ColumnType.Number, required: true, unit: "m", numberFormat: "0.000", check: lengthCheck),
                new ColumnSpec("Count", ColumnType.Integer, required: false, numberFormat: "0"),
                new ColumnSpec("Active", ColumnType.Boolean, required: false),
                new ColumnSpec("Support", ColumnType.Choice, required: false, choices: new[] { "Abutment", "Pier" }),
            }, new TableSheetLayout("Piles", "Piles", "One row per pile."));
        }

        public static TableSnapshot Read(params object[][] rows) => Read(Schema(), Headers, rows);

        public static TableSnapshot Read(TableSchema schema, object[] headers, params object[][] rows)
        {
            return TableReading.Read(schema, Sheet.Table(headers, rows), TextHasher.Instance);
        }
    }

    /// <summary>Runs code under another culture, so a test can show the culture changes nothing.</summary>
    internal static class Under
    {
        public static T Culture<T>(string name, Func<T> body)
        {
            CultureInfo before = Thread.CurrentThread.CurrentCulture;
            Thread.CurrentThread.CurrentCulture = new CultureInfo(name);
            try
            {
                return body();
            }
            finally
            {
                Thread.CurrentThread.CurrentCulture = before;
            }
        }
    }
}
