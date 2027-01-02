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

        // The questions of before a join, for an Undo or a Redo of what was done then. Those that waited as the join came have passed: they are asked
        // among these, or have ended by it.
        private readonly OpenQuestions _earlier;
        private readonly HashSet<ProjectQuestion> _passed = new HashSet<ProjectQuestion>();
        private readonly WindowNames _names;
        private readonly ProjectFormat _format;

        // The names that several rows had as the questions were asked, or have by now, and what the last row of each is called now. Only a file
        // brings that: the window gives no row the name of another.
        private readonly Dictionary<(string TableId, string Name), string> _shared;
        private WorkbookSnapshot _now;

        /// <param name="format">The product's tables.</param>
        /// <param name="asked">The questions.</param>
        /// <param name="then">The tables with the names the questions have.</param>
        /// <param name="earlier">The questions of before a join that these came of, or null.</param>
        /// <param name="came">The joins, one after the other, or null.</param>
        internal OpenQuestions(ProjectFormat format, IReadOnlyList<ProjectQuestion> asked, WorkbookSnapshot then, OpenQuestions earlier = null, IReadOnlyList<Joined> came = null)
        {
            _format = format;
            _asked = asked;
            _names = new WindowNames(then);
            _now = then;
            _shared = Names().Where(n => Count(n.TableId, n.Name) > 1).ToDictionary(n => n, n => n.Name);
            if (earlier == null || (earlier._asked.Count == 0 && earlier._earlier == null)) return;
            _earlier = earlier;
            earlier.Pass();

            // Their rows went through the join too: some are gone, and some have their old names again.
            earlier.Follow(new ModelChange(ChangeOrigin.Manual, then.Tables.Keys.ToList(), came.SelectMany((join, at) => join.Rows.Keys.SelectMany(table => join.By(table, r => r.Here).Values
                .Intersect(join.By(table, r => r.Now).Values).Where(r => !TableReading.KeyComparer.Equals(r.Here, r.Now)).Select(r => new KeyChange(table, r.Here, r.Now, 0, at, true)))).ToList()), then);
        }

        private void Pass()
        {
            _passed.UnionWith(Own().Select(q => q.Asked));
            _earlier?.Pass();
        }

        /// <summary>Takes in a change of the tables.</summary>
        internal void Follow(ModelChange change, WorkbookSnapshot now)
        {
            _earlier?.Follow(change, now);
            Dictionary<(string TableId, string Name), string> were = Names().Where(n => _names.All(n.TableId).ContainsKey(n.Name)).ToDictionary(n => n, n => _names.All(n.TableId)[n.Name]);
            if (_asked.Count > 0) _names.Follow(change, now);
            _now = now;
            foreach (KeyValuePair<(string TableId, string Name), string> was in were)
                if (!_names.All(was.Key.TableId).ContainsKey(was.Key.Name) && Count(was.Key.TableId, was.Value) > 1) _shared[was.Key] = was.Value;
            foreach (KeyChange rename in change.Rekeyed.Where(r => r.IsWritten))
                foreach ((string TableId, string Name) shared in _shared.Keys.ToList())
                    if (shared.TableId == rename.TableId && TableReading.KeyComparer.Equals(_shared[shared], rename.OldKey) && Count(rename.TableId, rename.OldKey) == 0) _shared[shared] = rename.NewKey;
        }

        // Of the rows the questions name.
        private IEnumerable<(string TableId, string Name)> Names() => _asked.SelectMany(q => q.News.Concat(new[] { q.Key }).Select(name => (q.TableId, name))).Distinct();

        private int Count(string tableId, string key)
        {
            TableSnapshot table;
            return _now.Tables.TryGetValue(tableId, out table) ? table.Rows.Count(r => TableReading.KeyComparer.Equals(r.Key, key)) : 0;
        }

        /// <summary>Marks a question as answered, or as open again, also one that was asked before a join, and with it what is asked of the same row since.</summary>
        internal void Answer(ProjectQuestion question, bool isAnswered) => Answer(question.Asked, question.TableId, isAnswered);

        // The key its row has now, or null where the question is none of these.
        private string Answer(ProjectQuestion asked, string tableId, bool isAnswered)
        {
            string key = _asked.Contains(asked) ? asked.Key : null, before = _earlier?.Answer(asked, tableId, isAnswered);
            bool _;
            if (key == null && before != null) asked = _asked.FirstOrDefault(q => q.TableId == tableId && TableReading.KeyComparer.Equals(Today(tableId, q.Key, out _), before));
            if (key == null && (before == null || asked == null)) return before;
            if (isAnswered) _answered.Add(asked);
            else _answered.Remove(asked);
            return Today(tableId, asked.Key, out _);
        }

        /// <summary>Those that wait, with today's names, in the order they were asked.</summary>
        internal IReadOnlyList<ProjectQuestion> Waiting()
        {
            List<ProjectQuestion> waiting = Own();

            // One that an Undo has brought back from before a join is asked by its names alone: what became of its row in the file since, nobody
            // can say here.
            if (_earlier != null) waiting.AddRange(_earlier.Waiting().Where(q => !waiting.Any(w => QuestionText.IsOf(w, q.TableId, q.Key))).Select(q => q.Named(q.Key, q.News, null)));
            return waiting;
        }

        private List<ProjectQuestion> Own()
        {
            var waiting = new List<ProjectQuestion>();
            foreach (ProjectQuestion question in _asked.Where(q => !_answered.Contains(q) && !_passed.Contains(q)))
            {
                bool isClear, isOne;
                string key = Today(question.TableId, question.Key, out isClear);
                if (key == null) continue;
                var news = new List<string>();
                foreach (string name in question.News)
                {
                    string now = Today(question.TableId, name, out isOne);
                    if (now != null) news.Add(now);
                    isClear &= isOne || now == null;
                }
                waiting.Add(question.Named(key, news, !isClear ? null : ProjectQuestion.WithNames(_format, question.TableId, question.Row, (tableId, name) =>
                {
                    string now;
                    return _names.All(tableId).TryGetValue(name, out now) ? now : null;
                })));
            }
            return waiting;
        }

        // What a row is called now, by its name as the questions were asked; null where it is gone. Where two rows shared a name, the record knows
        // neither, nor which of them is left. The question waits all the same, and nobody can say which row it means.
        private string Today(string tableId, string name, out bool isClear)
        {
            string now;
            isClear = _names.All(tableId).TryGetValue(name, out now);
            return isClear || (_shared.TryGetValue((tableId, name), out now) && Count(tableId, now) > 0) ? now : null;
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
            bool IsGone(string tableId, string name) => there.Of(tableId) != null && there.RowsOf(tableId, name).Count == 0;

            // The rows that came there since. Where a new row of a question went there, one of these can stand in its place.
            List<string> Came(string tableId) => Left(tableId, there.KeysOf(tableId).Where(k => k.Length > 0).Except(before.KeysOf(tableId), TableReading.KeyComparer));

            var after = new List<ProjectQuestion>();
            void Add(ProjectQuestion question, string key, IEnumerable<string> news, bool hasLost, Func<string, string, string> nameOf, bool isWhole)
            {
                if (joined.RowsOf(question.TableId, key).Count == 0 || after.Any(q => QuestionText.IsOf(q, question.TableId, key))) return;
                List<string> left = Left(question.TableId, hasLost ? news.Concat(Came(question.TableId)) : news);
                left.RemoveAll(n => TableReading.KeyComparer.Equals(n, key));
                after.Add(new ProjectQuestion(question.TableId, key, left, isWhole ? ProjectQuestion.WithNames(joined.Format, question.TableId, question.Row, nameOf) : null, question.Parts));
            }
            // Whether the row was changed there, for a question the file does not have, such as one whose answer was undone after a save.
            bool IsChanged(ProjectQuestion mine)
            {
                string then = names(mine.TableId).Where(k => TableReading.KeyComparer.Equals(k.Value, mine.Key)).Select(k => k.Key).FirstOrDefault();
                return then != null && !IsGone(mine.TableId, then) && there.Of(mine.TableId) != null && there.Fingerprint(mine.TableId, then) != before.Fingerprint(mine.TableId, then);
            }
            foreach (ProjectQuestion mine in here)
            {
                ProjectQuestion was = asked.FirstOrDefault(a =>
                {
                    // A name that several rows shared is in no record.
                    string now;
                    return a.TableId == mine.TableId && TableReading.KeyComparer.Equals(names(a.TableId).TryGetValue(a.Key, out now) ? now : before.RowsOf(a.TableId, a.Key).Count > 1 ? a.Key : null, mine.Key);
                }), same = was == null ? null : theirs.FirstOrDefault(t => QuestionText.IsOf(t, was.TableId, was.Key));

                // Its row is there and it is not: another window answered it.
                if (was != null && same == null && there.RowsOf(was.TableId, was.Key).Count > 0) continue;

                // A new row leaves the question where it is gone there, and one that another window named joins it. One deleted here has left it.
                IReadOnlyDictionary<string, string> known = names(mine.TableId);
                List<string> lost = mine.News.Where(n => known.Any(k => TableReading.KeyComparer.Equals(k.Value, n) && IsGone(mine.TableId, k.Key))).ToList();
                IEnumerable<string> news = mine.News.Except(lost, TableReading.KeyComparer).Select(n => FromHere(mine.TableId, n));
                if (same != null) news = news.Concat(same.News.Where(n => !IsGone(mine.TableId, n)).Select(n => FromThere(mine.TableId, n)));
                Add(mine, FromHere(mine.TableId, mine.Key), news, lost.Count > 0, FromHere, same == null ? !IsChanged(mine) : same.Row != null);
            }

            // One that another window asked. One that was there before has been answered here, or its row deleted.
            foreach (ProjectQuestion theirQuestion in theirs.Where(t => !asked.Any(a => QuestionText.IsOf(a, t.TableId, t.Key))))
                Add(theirQuestion, FromThere(theirQuestion.TableId, theirQuestion.Key), theirQuestion.News.Where(n => !IsGone(theirQuestion.TableId, n)).Select(n => FromThere(theirQuestion.TableId, n)),
                    theirQuestion.News.Any(n => IsGone(theirQuestion.TableId, n)), FromThere, true);

            foreach (JoinNote note in notes.Where(n => n.Kind == JoinNoteKind.KeptGoneThere && joined.SchemaOf(n.TableId).KeyHeaders.Count == 1 && !string.IsNullOrEmpty(n.Key)))
            {
                int at = after.FindIndex(q => QuestionText.IsOf(q, note.TableId, note.Key));
                ProjectQuestion old = at < 0 ? null : after[at];
                IReadOnlyList<string> news = Left(note.TableId, old == null ? note.Rows : old.News.Concat(note.Rows));

                // Asked before, and one of the rows it named then is still there: that row came of the version of then. Where all are new, they
                // came of the one both had last. What nobody could say before, nobody can say now.
                bool isOld = old != null && (old.Row == null || old.News.Except(note.Rows, TableReading.KeyComparer).Any());
                var question = new ProjectQuestion(note.TableId, note.Key, news, isOld ? old.Row : ProjectQuestion.WithNames(joined.Format, note.TableId, before.CellsOf(note.TableId, note.Key), FromThere),
                    isOld ? old.Parts : before.PartsOf(note.TableId, note.Key));
                if (old == null) after.Add(question);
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
        /// <param name="notes">The cells and parts both sides changed, and parts missing under the new name that need checking.</param>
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
            IEnumerable<KeyLink> links = now.Format.Links.Where(l => l.TargetTableId == id);
            var theirParts = links.Where(now.Format.IsPart).ToDictionary(l => l, l => now.RowsNaming(l, name));
            bool hasParts = theirParts.Values.Any(p => p.Count > 0);
            foreach (KeyLink link in links)
            {
                TableContent of = now.Of(link.TableId);
                IReadOnlyList<int> rows = now.RowsNaming(link, old);
                bool stay = true;
                if (theirParts.TryGetValue(link, out IReadOnlyList<int> theirRows))
                {
                    string then;
                    if (!question.Parts.TryGetValue(link.TableId, out then)) then = none[link.TableId];
                    bool changed = parts[link.TableId] != then && parts[link.TableId] != others[link.TableId];
                    stay = theirRows.Count == 0 || (changed && others[link.TableId] == then);

                    // With parts under the new name elsewhere, this table may have been missed there or cleared on purpose. And where the kept row
                    // has none left, the new one's go, whether that was meant or the kept row's were deleted as the second ones.
                    if (theirRows.Count == 0 ? hasParts && rows.Count > 0 && then != none[link.TableId] : stay && rows.Count == 0)
                        notes.Add(new JoinNote(JoinNoteKind.PartsTaken, link.TableId, name));
                    if (stay) foreach (int row in theirRows) batch.DeleteRow(link.TableId, Ref(of, row));
                    else
                    {
                        foreach (int row in rows) batch.DeleteRow(link.TableId, Ref(of, row));
                        if (changed) notes.Add(new JoinNote(JoinNoteKind.PartsTaken, link.TableId, name, Dropped(now, link, rows, theirRows)));
                        else if (Missing(now, link, rows, theirRows.ToList())) notes.Add(new JoinNote(JoinNoteKind.PartsTaken, link.TableId, name));
                    }
                }
                if (stay) foreach (int row in rows) batch.Set(link.TableId, Ref(of, row), link.Header, table.Rows[to][KeyAt(table, schema)]);
            }
            return batch.DeleteRow(id, Ref(table, from));
        }

        private static int KeyAt(TableContent table, TableSchema schema) => QuestionTables.ColumnOf(table, schema.KeyHeaders[0]);

        private static int[] NumberColumns(TableSchema schema, TableContent table, KeyLink link) =>
            schema.KeyHeaders.Where(h => !TableHeaders.Comparer.Equals(TableHeaders.Normalize(h), TableHeaders.Normalize(link.Header)))
                .Select(h => QuestionTables.ColumnOf(table, h)).Where(c => c >= 0).ToArray();

        // Each new part can account for only one kept part, even when two have the same number.
        private static bool Missing(QuestionTables now, KeyLink link, IReadOnlyList<int> rows, List<int> unmatched)
        {
            TableContent table = now.Of(link.TableId);
            int[] number = NumberColumns(now.SchemaOf(link.TableId), table, link);
            bool Same(CellValue a, CellValue b) => ProjectJoin.Alike(a, b) || TableReading.KeyComparer.Equals(a.ToString().Trim(), b.ToString().Trim());
            foreach (int row in rows)
            {
                int at = unmatched.FindIndex(other => number.All(c => Same(table.Rows[row][c], table.Rows[other][c])));
                if (at < 0) return true;
                unmatched.RemoveAt(at);
            }
            return false;
        }

        // What the dropped parts held that the part of their number does not, such as a length.
        private static IReadOnlyList<JoinCell> Dropped(QuestionTables now, KeyLink link, IReadOnlyList<int> rows, IReadOnlyList<int> others)
        {
            TableContent table = now.Of(link.TableId);
            TableSchema schema = now.SchemaOf(link.TableId);
            int[] number = NumberColumns(schema, table, link);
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
