using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using mbi.platform.editing;
using mbi.platform.hosting;

namespace mbi.platform.projects
{
    /// <summary>
    /// A row that another program took out of the project's file, or gave another name, while this window had changed it: it was kept, and
    /// only the user knows which of the two it was (#1956, section 4.1). It is asked until it is answered. The words are the window's.
    /// </summary>
    public sealed class ProjectQuestion
    {
        private static readonly IReadOnlyDictionary<string, string> NoParts = new Dictionary<string, string>();

        internal ProjectQuestion(string tableId, string key, IReadOnlyList<string> news, IReadOnlyDictionary<string, CellValue> row, IReadOnlyDictionary<string, string> parts)
        {
            TableId = tableId;
            Key = key;
            News = news;
            Row = row;
            Parts = row == null ? NoParts : parts;
            Asked = this;
        }

        private ProjectQuestion(ProjectQuestion asked, string key, IReadOnlyList<string> news, IReadOnlyDictionary<string, CellValue> row)
            : this(asked.TableId, key, news, row, asked.Parts)
        {
            Asked = asked;
        }

        /// <summary>The table of the row.</summary>
        public string TableId { get; }

        /// <summary>The row that was kept, by its key.</summary>
        public string Key { get; }

        /// <summary>The rows that are new since then, by their keys: one of them may be this row under a new name.</summary>
        public IReadOnlyList<string> News { get; }

        /// <summary>
        /// Whether the user can say that the one new row is this one, renamed. Not where there are several, nor once the row was changed
        /// anywhere but in this window: it can be another row by then.
        /// </summary>
        public bool CanRename => Row != null && News.Count == 1;

        /// <summary>
        /// The cells of the row that held something in the version of the file this window began with, by header: what it holds now that is not
        /// in these was changed here. Null once nobody can say that any more.
        /// </summary>
        internal IReadOnlyDictionary<string, CellValue> Row { get; }

        /// <summary>What the row's parts were then, such as a type's zones: a fingerprint for each of their tables.</summary>
        internal IReadOnlyDictionary<string, string> Parts { get; }

        /// <summary>The question as it was asked, whatever its rows are called by now.</summary>
        internal ProjectQuestion Asked { get; }

        /// <summary>The same question with the names of today.</summary>
        /// <param name="key">The row's.</param>
        /// <param name="news">Those of the new rows that are still there.</param>
        /// <param name="row"><see cref="Row"/> with the names of today, or null while a name is not one row's.</param>
        internal ProjectQuestion Named(string key, IReadOnlyList<string> news, IReadOnlyDictionary<string, CellValue> row) => new ProjectQuestion(this, key, news, row);

        /// <summary><see cref="Row"/> where the rows it names have other names by now, so that a new name is no change of its cells.</summary>
        /// <param name="format">The product's tables.</param>
        /// <param name="tableId">The table of the row.</param>
        /// <param name="row">Its cells, or null.</param>
        /// <param name="nameOf">The name now of a row of a table, by its name then; null where that is not known.</param>
        internal static IReadOnlyDictionary<string, CellValue> WithNames(ProjectFormat format, string tableId, IReadOnlyDictionary<string, CellValue> row, Func<string, string, string> nameOf)
        {
            Dictionary<string, CellValue> cells = row?.ToDictionary(c => c.Key, c => c.Value, TableHeaders.Comparer);
            foreach (KeyLink link in format.Links.Where(l => l.TableId == tableId))
            {
                CellValue cell;
                if (cells == null || !cells.TryGetValue(TableHeaders.Normalize(link.Header), out cell)) continue;
                TableSchema target = format.Tables.First(t => t.TableId == link.TargetTableId);
                string then = TableReading.KeyOf(target, new Dictionary<string, CellValue>(TableHeaders.Comparer) { [target.KeyHeaders[0]] = cell }), now = then.Length == 0 ? null : nameOf(link.TargetTableId, then);
                if (now != null && !TableReading.KeyComparer.Equals(now, then)) cells[TableHeaders.Normalize(link.Header)] = CellValue.FromText(now);
            }
            return cells;
        }
    }

    /// <summary>A project's tables, as its questions ask of them.</summary>
    internal sealed class QuestionTables
    {
        private readonly IContentHasher _hasher;
        private readonly Dictionary<string, TableContent> _tables;

        internal QuestionTables(ProjectFormat format, IContentHasher hasher, IEnumerable<TableContent> tables)
        {
            Format = format;
            _hasher = hasher;
            _tables = tables.ToDictionary(t => t.TableId, StringComparer.Ordinal);
        }

        internal ProjectFormat Format { get; }

        internal TableSchema SchemaOf(string tableId) => Format.Tables.FirstOrDefault(t => t.TableId == tableId);

        /// <summary>A table, or null where a file lacks it.</summary>
        internal TableContent Of(string tableId)
        {
            TableContent table;
            return _tables.TryGetValue(tableId, out table) ? table : null;
        }

        /// <summary>The key of a row, as every read of the table gives it.</summary>
        internal string KeyOf(TableContent table, int row)
        {
            TableSchema schema = SchemaOf(table.TableId);
            var key = new Dictionary<string, CellValue>(TableHeaders.Comparer);
            for (int c = 0; c < table.Headers.Count; c++)
            {
                string header = TableHeaders.Normalize(table.Headers[c]);
                if (!key.ContainsKey(header) && IsKey(schema, header)) key.Add(header, table.Rows[row][c]);
            }
            return TableReading.KeyOf(schema, key);
        }

        internal static bool IsKey(TableSchema schema, string header) => schema.KeyHeaders.Contains(header, TableHeaders.Comparer);

        /// <summary>The keys of a table's rows, in their order.</summary>
        internal IReadOnlyList<string> KeysOf(string tableId)
        {
            TableContent table = Of(tableId);
            return table == null ? new string[0] : Enumerable.Range(0, table.Rows.Count).Select(r => KeyOf(table, r)).ToArray();
        }

        /// <summary>The rows that have a key, by their place in the table.</summary>
        internal IReadOnlyList<int> RowsOf(string tableId, string key)
        {
            IReadOnlyList<string> keys = KeysOf(tableId);
            return Enumerable.Range(0, keys.Count).Where(r => TableReading.KeyComparer.Equals(keys[r], key)).ToList();
        }

        /// <summary>The rows whose link names a row of its target table.</summary>
        internal IReadOnlyList<int> RowsNaming(KeyLink link, string key)
        {
            TableContent table = Of(link.TableId);
            int at = table == null ? -1 : ColumnOf(table, link.Header);
            if (at < 0) return new int[0];
            TableSchema target = SchemaOf(link.TargetTableId);
            return Enumerable.Range(0, table.Rows.Count).Where(r => TableReading.KeyComparer.Equals(key,
                TableReading.KeyOf(target, new Dictionary<string, CellValue>(TableHeaders.Comparer) { [target.KeyHeaders[0]] = table.Rows[r][at] }))).ToList();
        }

        /// <summary>The first column under a header, or -1.</summary>
        internal static int ColumnOf(TableContent table, string header) =>
            Enumerable.Range(0, table.Headers.Count).Where(c => TableHeaders.Comparer.Equals(TableHeaders.Normalize(table.Headers[c]), TableHeaders.Normalize(header))).DefaultIfEmpty(-1).First();

        /// <summary>What the one row of a key holds beside its key, by header; null where no row or several have it.</summary>
        internal IReadOnlyDictionary<string, CellValue> CellsOf(string tableId, string key)
        {
            IReadOnlyList<int> rows = RowsOf(tableId, key);
            return rows.Count == 1 ? CellsOf(Of(tableId), rows[0], null) : null;
        }

        private IReadOnlyDictionary<string, CellValue> CellsOf(TableContent table, int row, string leftOut)
        {
            TableSchema schema = SchemaOf(table.TableId);
            var cells = new Dictionary<string, CellValue>(TableHeaders.Comparer);
            for (int c = 0; c < table.Headers.Count; c++)
            {
                string header = TableHeaders.Normalize(table.Headers[c]);
                if (header.Length == 0 || cells.ContainsKey(header) || table.Rows[row][c].IsBlank) continue;
                if (leftOut == null ? !IsKey(schema, header) : !TableHeaders.Comparer.Equals(header, TableHeaders.Normalize(leftOut))) cells.Add(header, table.Rows[row][c]);
            }
            return cells;
        }

        /// <summary>A fingerprint of a row's parts in each table that has some, such as a type's zones: their order, their numbers and their values.</summary>
        internal IReadOnlyDictionary<string, string> PartsOf(string tableId, string key) =>
            Format.Links.Where(l => l.TargetTableId == tableId && Format.IsPart(l)).ToDictionary(l => l.TableId, l => Hash(RowsNaming(l, key).Select(r => CellsOf(Of(l.TableId), r, l.Header))), StringComparer.Ordinal);

        /// <summary>A fingerprint of a row and its parts, by which a later read tells whether anything but this window changed them. Null where no row or several have the key.</summary>
        internal string Fingerprint(string tableId, string key)
        {
            IReadOnlyDictionary<string, CellValue> cells = CellsOf(tableId, key);
            return cells == null ? null : Hash(new[] { cells }, PartsOf(tableId, key).OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => p.Value));
        }

        // The columns' order is no change, and a number may be read back one bit off. The text is never empty, which the hash gives no value for.
        private string Hash(IEnumerable<IReadOnlyDictionary<string, CellValue>> rows, IEnumerable<string> more = null)
        {
            var text = new StringBuilder("rows");
            foreach (IReadOnlyDictionary<string, CellValue> row in rows)
            {
                foreach (KeyValuePair<string, CellValue> cell in row.OrderBy(c => TableReading.FoldKey(c.Key), StringComparer.Ordinal))
                    text.Append(TableReading.FoldKey(cell.Key)).Append('\u001F').Append(cell.Value.Kind).Append(' ').Append(cell.Value.Kind == CellKind.Number ? cell.Value.Number.ToString("G15", CultureInfo.InvariantCulture) : cell.Value.ToString()).Append('\u001F');
                text.Append('\u001E');
            }
            foreach (string part in more ?? new string[0]) text.Append(part).Append('\u001E');
            return _hasher.Sha256Hex(text.ToString()).Substring(0, 32);
        }
    }

    /// <summary>
    /// The questions as the project's file holds them: a line for each, its fields apart by a bar. A field is written so that no bar, line
    /// or sign that a file cannot hold stands in it.
    /// </summary>
    internal static class QuestionText
    {
        // Excel was measured to keep 8,200 characters whole. Beyond this many, a question is written with its names alone.
        internal const int Most = 8000;

        private const string Mark = "1";

        // In place of the number of new rows: the same ones as the line before. Many piles renamed at once are all new for each question.
        private const string Same = "=";

        /// <summary>The questions' text, or null for none.</summary>
        internal static string Of(IReadOnlyList<ProjectQuestion> questions, QuestionTables tables)
        {
            bool HasSame(int i) => i > 0 && questions[i].TableId == questions[i - 1].TableId && questions[i].News.SequenceEqual(questions[i - 1].News, StringComparer.Ordinal);
            List<string> lines = questions.Select((q, i) => Line(q, tables, false, HasSame(i))).ToList();
            int length = lines.Sum(l => l.Length + 1);
            for (int i = 0; i < lines.Count; i++)
            {
                string whole = Line(questions[i], tables, true, HasSame(i));
                if (length - lines[i].Length + whole.Length > Most) continue;
                length += whole.Length - lines[i].Length;
                lines[i] = whole;
            }
            return lines.Count == 0 ? null : string.Join("\n", lines);
        }

        private static string Line(ProjectQuestion question, QuestionTables tables, bool isWhole, bool hasSame)
        {
            var fields = new List<string> { Mark, question.TableId, question.Key, hasSame ? Same : Number(question.News.Count) };
            if (!hasSame) fields.AddRange(question.News);
            string left = isWhole && question.Row != null ? tables.Fingerprint(question.TableId, question.Key) : null;
            if (left != null)
            {
                fields.Add(left);
                fields.Add(Number(question.Parts.Count));
                foreach (KeyValuePair<string, string> part in question.Parts.OrderBy(p => p.Key, StringComparer.Ordinal)) fields.AddRange(new[] { part.Key, part.Value });
                foreach (KeyValuePair<string, CellValue> cell in question.Row.OrderBy(c => TableReading.FoldKey(c.Key), StringComparer.Ordinal)) fields.AddRange(new[] { cell.Key, Write(cell.Value) });
            }
            return string.Concat(fields.Select(f => Escape(f) + "|"));
        }

        /// <summary>
        /// The questions a file holds, against what is in it now. One about a row that is not there any more has ended. Where the row or its
        /// parts are not as the window left them, the question keeps its names alone. A new row that is not there any more is left in it:
        /// <see cref="OpenQuestions"/> asks with those that are.
        /// </summary>
        /// <param name="text">The text, or null for none.</param>
        /// <param name="tables">The file's tables.</param>
        /// <param name="isWhole">Whether every line of it was one this version can read.</param>
        internal static IReadOnlyList<ProjectQuestion> Read(string text, QuestionTables tables, out bool isWhole)
        {
            isWhole = true;
            var questions = new List<ProjectQuestion>();
            IReadOnlyList<string> last = null;
            foreach (string line in (text ?? string.Empty).Split(new[] { '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries))
            {
                ProjectQuestion question = Parse(line, tables, last);
                last = question?.News;
                if (question == null) isWhole = false;
                else if (tables.RowsOf(question.TableId, question.Key).Count > 0 && !questions.Any(q => IsOf(q, question.TableId, question.Key))) questions.Add(question);
            }
            return questions;
        }

        internal static bool IsOf(ProjectQuestion question, string tableId, string key) => question.TableId == tableId && TableReading.KeyComparer.Equals(question.Key, key);

        // Null for a line that is none of this version's.
        private static ProjectQuestion Parse(string line, QuestionTables tables, IReadOnlyList<string> last)
        {
            string[] fields = line.Split('|').Select(Unescape).ToArray();
            int at = 0, count;
            string Next() => at < fields.Length - 1 ? fields[at++] : null;
            if (fields.Contains(null) || Next() != Mark) return null;
            string tableId = Next(), key = Next(), many = Next();
            if (string.IsNullOrEmpty(key) || tables.SchemaOf(tableId) == null) return null;
            IReadOnlyList<string> news = last;
            if (many != Same)
            {
                if (!IsNumber(many, out count) || count > fields.Length) return null;
                news = Enumerable.Range(0, count).Select(_ => Next()).ToList();
            }
            if (news == null || news.Contains(null)) return null;
            string left = Next();
            if (left == null) return new ProjectQuestion(tableId, key, news, null, null);

            if (!IsNumber(Next(), out count) || count > fields.Length) return null;
            var parts = new Dictionary<string, string>(StringComparer.Ordinal);
            for (int i = 0; i < count; i++)
            {
                string table = Next(), hash = Next();
                if (hash == null || parts.ContainsKey(table)) return null;
                parts.Add(table, hash);
            }
            var row = new Dictionary<string, CellValue>(TableHeaders.Comparer);
            for (string header = Next(); header != null; header = Next())
            {
                CellValue value;
                if (row.ContainsKey(header) || !Parse(Next(), out value)) return null;
                row.Add(header, value);
            }
            return new ProjectQuestion(tableId, key, news, tables.Fingerprint(tableId, key) == left ? row : null, parts);
        }

        private static string Number(int number) => number.ToString(CultureInfo.InvariantCulture);

        private static bool IsNumber(string text, out int number) => int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out number);

        private static string Write(CellValue value)
        {
            switch (value.Kind)
            {
                case CellKind.Number: return "n" + value.Number.ToString("G17", CultureInfo.InvariantCulture);
                case CellKind.Boolean: return value.Boolean ? "b1" : "b0";
                case CellKind.Error: return "e" + Number(value.ErrorCode);
                default: return "t" + value.Text;
            }
        }

        private static bool Parse(string text, out CellValue value)
        {
            value = CellValue.Empty;
            if (string.IsNullOrEmpty(text)) return false;
            string rest = text.Substring(1);
            double number;
            int code;
            switch (text[0])
            {
                case 'n':
                    if (!double.TryParse(rest, NumberStyles.Float, CultureInfo.InvariantCulture, out number) || double.IsNaN(number) || double.IsInfinity(number)) return false;
                    value = CellValue.FromNumber(number);
                    return true;
                case 'b':
                    value = CellValue.FromBoolean(rest == "1");
                    return rest == "1" || rest == "0";
                case 'e':
                    if (!IsNumber(rest, out code) || code == 0) return false;
                    value = CellValue.FromError(code);
                    return true;
                default:
                    value = CellValue.FromText(rest);
                    return text[0] == 't';
            }
        }

        private static string Escape(string field)
        {
            var text = new StringBuilder();
            foreach (char sign in field)
            {
                if (sign == '|' || sign == '\\' || sign < ' ' || char.IsSurrogate(sign) || sign >= '\uFFFE') text.Append('\\').Append(((int)sign).ToString("X4", CultureInfo.InvariantCulture));
                else text.Append(sign);
            }
            return text.ToString();
        }

        // Null where it was not written by Escape.
        private static string Unescape(string field)
        {
            var text = new StringBuilder();
            for (int i = 0; i < field.Length; i++)
            {
                if (field[i] != '\\')
                {
                    text.Append(field[i]);
                    continue;
                }
                int sign;
                if (i + 4 >= field.Length || !int.TryParse(field.Substring(i + 1, 4), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out sign)) return null;
                text.Append((char)sign);
                i += 4;
            }
            return text.ToString();
        }
    }
}
