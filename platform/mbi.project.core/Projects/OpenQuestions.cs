using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;

namespace mbi.platform.projects
{
    /// <summary>
    /// The questions of a project that wait for an answer (#1956, section 4.1). They are asked with the names their rows had at one moment,
    /// and follow the window's own renames from there: a question whose row is deleted has ended, and an Undo that brings the row back brings
    /// the question back. Used on the project's own thread.
    /// </summary>
    internal sealed class OpenQuestions
    {
        private readonly IReadOnlyList<ProjectQuestion> _asked;
        private readonly HashSet<ProjectQuestion> _answered = new HashSet<ProjectQuestion>();
        private readonly WindowNames _names;
        private WorkbookSnapshot _now;

        /// <param name="asked">The questions.</param>
        /// <param name="then">The tables with the names the questions have.</param>
        internal OpenQuestions(IReadOnlyList<ProjectQuestion> asked, WorkbookSnapshot then)
        {
            _asked = asked;
            _names = new WindowNames(then);
            _now = then;
        }

        /// <summary>Takes in a change of the tables.</summary>
        internal void Follow(ModelChange change, WorkbookSnapshot now)
        {
            if (_asked.Count > 0) _names.Follow(change, now);
            _now = now;
        }

        /// <summary>Marks a question as answered, or as open again.</summary>
        internal void Answer(ProjectQuestion question, bool isAnswered)
        {
            if (isAnswered) _answered.Add(question.Asked);
            else _answered.Remove(question.Asked);
        }

        /// <summary>Those that wait, with today's names, in the order they were asked.</summary>
        internal IReadOnlyList<ProjectQuestion> Waiting()
        {
            var waiting = new List<ProjectQuestion>();
            foreach (ProjectQuestion question in _asked.Where(q => !_answered.Contains(q)))
            {
                IReadOnlyDictionary<string, string> names = _names.All(question.TableId);
                TableSnapshot table;
                _now.Tables.TryGetValue(question.TableId, out table);
                bool isClear = true;

                // While two rows share a name, the record knows neither. The question waits, and nobody can say yet which row it means.
                string Today(string name)
                {
                    string now;
                    if (names.TryGetValue(name, out now)) return now;
                    if (table == null || table.Rows.Count(r => TableReading.KeyComparer.Equals(r.Key, name)) < 2) return null;
                    isClear = false;
                    return name;
                }
                string key = Today(question.Key);
                if (key == null) continue;
                List<string> news = question.News.Select(Today).Where(n => n != null).ToList();
                waiting.Add(question.Named(key, news, isClear));
            }
            return waiting;
        }

        /// <summary>
        /// The questions after a join: those of this window and those the file has by then, each about a row that is still there, and a new one
        /// for each row that is gone there and was changed here.
        /// </summary>
        /// <param name="joined">The joined tables.</param>
        /// <param name="notes">What the join told.</param>
        /// <param name="before">The version both began from.</param>
        /// <param name="there">What the other program has.</param>
        /// <param name="asked">The questions of <paramref name="before"/>.</param>
        /// <param name="here">Those that wait in this window, with today's names.</param>
        /// <param name="theirs">Those the file has now, as <see cref="QuestionText.Read"/> gave them.</param>
        /// <param name="names">For each table, the name here of each row of <paramref name="before"/> this window knows, by its name there.</param>
        internal static IReadOnlyList<ProjectQuestion> After(QuestionTables joined, IReadOnlyList<JoinNote> notes, QuestionTables before, QuestionTables there,
            IReadOnlyList<ProjectQuestion> asked, IReadOnlyList<ProjectQuestion> here, IReadOnlyList<ProjectQuestion> theirs, Func<string, IReadOnlyDictionary<string, string>> names)
        {
            // The name a row of this window has in the result: its own, or the old one where the join took the renames back.
            string FromHere(string tableId, string name)
            {
                JoinCell cell = notes.Where(n => n.Kind == JoinNoteKind.NamesTakenBack && n.TableId == tableId).SelectMany(n => n.Cells).FirstOrDefault(c => TableReading.KeyComparer.Equals(c.Key, name));
                if (cell == null) return name;
                TableSchema schema = joined.SchemaOf(tableId);
                return TableReading.KeyOf(schema, new Dictionary<string, CellValue>(TableHeaders.Comparer) { [schema.KeyHeaders[0]] = cell.There });
            }
            string FromThere(string tableId, string name)
            {
                string now;
                return names(tableId).TryGetValue(name, out now) ? FromHere(tableId, now) : name;
            }
            List<string> Left(string tableId, IEnumerable<string> of) => of.Where(n => joined.RowsOf(tableId, n).Count > 0).Distinct(TableReading.KeyComparer).ToList();

            // The rows that came there since. Where a new row of a question went, one of these can stand in its place.
            List<string> Came(string tableId) => Left(tableId, there.KeysOf(tableId).Where(k => k.Length > 0).Except(before.KeysOf(tableId), TableReading.KeyComparer));

            var after = new List<ProjectQuestion>();
            void Add(ProjectQuestion question, string key, IEnumerable<string> of, bool isWhole)
            {
                List<string> were = of.Distinct(TableReading.KeyComparer).ToList(), news = Left(question.TableId, were);
                if (news.Count < were.Count) news = news.Union(Came(question.TableId), TableReading.KeyComparer).ToList();
                news.RemoveAll(n => TableReading.KeyComparer.Equals(n, key));
                if (joined.RowsOf(question.TableId, key).Count > 0 && !after.Any(q => QuestionText.IsOf(q, question.TableId, key))) after.Add(new ProjectQuestion(question.TableId, key, news, isWhole ? question.Row : null, question.Parts));
            }
            foreach (ProjectQuestion mine in here)
            {
                ProjectQuestion was = asked.FirstOrDefault(a =>
                {
                    string now;
                    return a.TableId == mine.TableId && names(a.TableId).TryGetValue(a.Key, out now) && TableReading.KeyComparer.Equals(now, mine.Key);
                }), same = was == null ? null : theirs.FirstOrDefault(t => QuestionText.IsOf(t, was.TableId, was.Key));

                // Its row is there and it is not: another window answered it.
                if (was != null && same == null && there.RowsOf(was.TableId, was.Key).Count > 0) continue;
                Add(mine, FromHere(mine.TableId, mine.Key), mine.News.Select(n => FromHere(mine.TableId, n)).Concat(same == null ? new string[0] : same.News.Select(n => FromThere(mine.TableId, n))), same == null || same.Row != null);
            }

            // One that another window asked. One that was there before has been answered here, or its row deleted.
            foreach (ProjectQuestion theirQuestion in theirs.Where(t => !asked.Any(a => QuestionText.IsOf(a, t.TableId, t.Key))))
                Add(theirQuestion, FromThere(theirQuestion.TableId, theirQuestion.Key), theirQuestion.News.Select(n => FromThere(theirQuestion.TableId, n)), true);

            foreach (JoinNote note in notes.Where(n => n.Kind == JoinNoteKind.KeptGoneThere && joined.SchemaOf(n.TableId).KeyHeaders.Count == 1 && !string.IsNullOrEmpty(n.Key)))
            {
                int at = after.FindIndex(q => QuestionText.IsOf(q, note.TableId, note.Key));
                IReadOnlyList<string> news = Left(note.TableId, note.Rows.Concat(at < 0 ? new string[0] : after[at].News));

                // From the version both had, also where it was asked before: what this window changed since then is what the file lacks.
                var question = new ProjectQuestion(note.TableId, note.Key, news, before.CellsOf(note.TableId, note.Key), before.PartsOf(note.TableId, note.Key));
                if (at < 0) after.Add(question);
                else after[at] = question;
            }
            return after;
        }

        /// <summary>
        /// The one step that makes a kept row and the new one a single row, under the new name: what this window changed in the kept one goes
        /// into the new one, what names it names the new one, and it goes.
        /// </summary>
        /// <param name="now">The tables now.</param>
        /// <param name="question">A question whose <see cref="ProjectQuestion.CanRename"/> holds, with today's names.</param>
        /// <param name="notes">What the user is told: the cells and parts that both sides changed, of which the other program's stand.</param>
        internal static EditBatch Renamed(QuestionTables now, ProjectQuestion question, ICollection<JoinNote> notes)
        {
            string id = question.TableId, old = question.Key, name = question.News[0];
            TableContent table = now.Of(id);
            TableSchema schema = now.SchemaOf(id);
            int from = now.RowsOf(id, old).Single(), to = now.RowsOf(id, name).Single();
            var batch = new EditBatch(old + " is now " + name);
            RowRef Ref(TableContent of, int row) => new RowRef(now.KeyOf(of, row), of.HeaderRow + 1 + row);

            var both = new List<JoinCell>();
            for (int c = 0; c < table.Headers.Count; c++)
            {
                string header = TableHeaders.Normalize(table.Headers[c]);
                CellValue mine = table.Rows[from][c], theirs = table.Rows[to][c], was;
                if (QuestionTables.IsKey(schema, header) || ProjectJoin.Alike(mine, theirs)) continue;
                question.Row.TryGetValue(header, out was);

                // Only the first of two columns of one name can be told from the other, and only a column of the product can be written.
                bool isFirst = header.Length > 0 && QuestionTables.ColumnOf(table, header) == c;
                if (isFirst ? ProjectJoin.Alike(mine, was) : mine.IsBlank) continue;
                if (isFirst && ProjectJoin.Alike(theirs, was) && schema.FindColumn(header) != null) batch.Set(id, Ref(table, to), header, mine);
                else both.Add(new JoinCell(id, old, table.Headers[c], mine, theirs, true, true, from, c));
            }
            if (both.Count > 0) notes.Add(new JoinNote(JoinNoteKind.CellsTaken, id, name, both));

            IReadOnlyDictionary<string, string> parts = now.PartsOf(id, old), others = now.PartsOf(id, name), none = now.PartsOf(id, "\0");
            foreach (KeyLink link in now.Format.Links.Where(l => l.TargetTableId == id))
            {
                TableContent of = now.Of(link.TableId);
                IReadOnlyList<int> rows = now.RowsNaming(link, old);
                bool stay = true;
                if (now.Format.IsPart(link))
                {
                    string then;
                    if (!question.Parts.TryGetValue(link.TableId, out then)) then = none[link.TableId];
                    bool changed = parts[link.TableId] != then && parts[link.TableId] != others[link.TableId];
                    IReadOnlyList<int> theirRows = now.RowsNaming(link, name);
                    stay = changed && others[link.TableId] == then;
                    if (stay) foreach (int row in theirRows) batch.DeleteRow(link.TableId, Ref(of, row));
                    else
                    {
                        foreach (int row in rows) batch.DeleteRow(link.TableId, Ref(of, row));
                        if (changed) notes.Add(new JoinNote(JoinNoteKind.PartsTaken, link.TableId, name, Dropped(now, link, rows, theirRows)));
                    }
                }
                if (stay) foreach (int row in rows) batch.Set(link.TableId, Ref(of, row), link.Header, table.Rows[to][KeyAt(table, schema)]);
            }
            return batch.DeleteRow(id, Ref(table, from));
        }

        private static int KeyAt(TableContent table, TableSchema schema) => QuestionTables.ColumnOf(table, schema.KeyHeaders[0]);

        // What the dropped parts held that the part of their number does not, such as a length.
        private static IReadOnlyList<JoinCell> Dropped(QuestionTables now, KeyLink link, IReadOnlyList<int> rows, IReadOnlyList<int> others)
        {
            TableContent table = now.Of(link.TableId);
            TableSchema schema = now.SchemaOf(link.TableId);
            int[] number = schema.KeyHeaders.Where(h => !TableHeaders.Comparer.Equals(TableHeaders.Normalize(h), TableHeaders.Normalize(link.Header))).Select(h => QuestionTables.ColumnOf(table, h)).Where(c => c >= 0).ToArray();
            var cells = new List<JoinCell>();
            foreach (int row in rows)
            {
                List<int> same = others.Where(o => number.All(c => ProjectJoin.Alike(table.Rows[o][c], table.Rows[row][c]))).ToList();
                for (int c = 0; c < table.Headers.Count; c++)
                {
                    CellValue mine = table.Rows[row][c], theirs = same.Count == 1 ? table.Rows[same[0]][c] : CellValue.Empty;
                    if (!mine.IsBlank && !QuestionTables.IsKey(schema, TableHeaders.Normalize(table.Headers[c])) && !ProjectJoin.Alike(mine, theirs)) cells.Add(new JoinCell(link.TableId, now.KeyOf(table, row), table.Headers[c], mine, theirs, true, true, row, c));
                }
            }
            return cells;
        }
    }
}
