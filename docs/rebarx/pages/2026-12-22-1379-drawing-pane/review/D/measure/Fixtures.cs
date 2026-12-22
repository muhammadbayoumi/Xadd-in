using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;
using mbi.platform.hosting;

namespace RebarX.UI.Tests
{
    // Copied from tests/RebarX.UI.Tests/Fixtures.cs at d1e40ee0 (TextHasher and Sheet only), for this measurement.
    internal sealed class TextHasher : IContentHasher
    {
        public static readonly TextHasher Instance = new TextHasher();

        public string Sha256Hex(string text) => text;
    }

    internal static class Sheet
    {
        public const int HeaderRow = 4;

        public static TableSnapshot Read(TableSchema schema, params object[][] rows)
            => ReadAs(schema, schema.DefaultName, schema.Columns.Select(c => (object)c.Header).ToArray(), rows);

        private static TableSnapshot ReadAs(TableSchema schema, string excelName, object[] headers, object[][] rows)
        {
            object[][] full = rows.Select(r => r.Select(AsValue2).Concat(Enumerable.Repeat<object>(null, Math.Max(0, headers.Length - r.Length))).ToArray())
                                  .ToArray();
            var raw = new RawTable(excelName, HeaderRow, headers.Length, Block(new[] { headers }), full.Length,
                                   full.Length == 0 ? null : Block(full), full.Length == 0 ? null : (object)false);
            return TableReading.Read(schema, raw, TextHasher.Instance);
        }

        public static object[] Row(params object[] cells) => cells;

        private static object AsValue2(object cell)
        {
            const int ErrorMask = unchecked((int)0xFFFF0000);
            const int ErrorBase = unchecked((int)0x800A0000);
            return cell is int whole && (whole & ErrorMask) != ErrorBase ? (double)whole : cell;
        }

        private static object[,] Block(IReadOnlyList<object[]> rows)
        {
            var block = (object[,])Array.CreateInstance(typeof(object), new[] { rows.Count, rows[0].Length }, new[] { 1, 1 });
            for (int r = 0; r < rows.Count; r++)
            {
                for (int c = 0; c < rows[r].Length; c++)
                    block[r + 1, c + 1] = rows[r][c];
            }
            return block;
        }
    }
}
