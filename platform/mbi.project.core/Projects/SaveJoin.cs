using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;
using mbi.platform.hosting;

namespace mbi.platform.projects
{
    /// <summary>What joins with another program's work told: for the banners of the window, which has the words.</summary>
    public sealed class ProjectNews
    {
        internal ProjectNews(IReadOnlyList<JoinNote> notes, IReadOnlyList<JoinArrival> arrivals)
        {
            Notes = notes;
            Arrivals = arrivals;
        }

        /// <summary>What the user is to look at, the oldest first.</summary>
        public IReadOnlyList<JoinNote> Notes { get; }

        /// <summary>What came from the other program, table by table.</summary>
        public IReadOnlyList<JoinArrival> Arrivals { get; }
    }

    /// <summary>A project as one side of a join has it: every table, and its questions as a file holds them.</summary>
    internal sealed class SaveSide
    {
        internal SaveSide(IReadOnlyList<TableContent> tables, string questions)
        {
            Tables = tables;
            Questions = questions;
        }

        /// <summary>What a file held, every table of it.</summary>
        internal static SaveSide Of(ProjectFileRead file) => new SaveSide(file.Tables, file.OpenQuestions);

        /// <summary>What a file holds by now. A table that it lacks and had is gone there, though a read gives it as it starts.</summary>
        internal static SaveSide Of(ProjectFileRead file, ProjectFileRead before) =>
            new SaveSide(file.Tables.Where(t => !file.Missing.Contains(t.TableId) || before.Missing.Contains(t.TableId)).ToList(), file.OpenQuestions);

        internal IReadOnlyList<TableContent> Tables { get; }

        internal string Questions { get; }
    }

    /// <summary>
    /// A project joined with what another program made of its file, its questions included (#1956, sections 4.1 and 4.3): by a save that
    /// finds the file changed, and by the window as it takes in what such a save brought. Pure, and on any thread.
    /// </summary>
    internal sealed class SaveJoin
    {
        private SaveJoin(Joined joined, SaveSide side, IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> names)
        {
            Joined = joined;
            Side = side;
            Names = names;
        }

        /// <summary>The joined tables, and what is to be told.</summary>
        internal Joined Joined { get; }

        /// <summary>The joined project.</summary>
        internal SaveSide Side { get; }

        /// <summary>For each table, the rows of <c>there</c> that the joined project has: the name there, and the name it has now. What a next join begins with, once <c>there</c> is what both know.</summary>
        internal IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> Names { get; }

        /// <param name="format">The product's tables.</param>
        /// <param name="hasher">What fingerprints are made with.</param>
        /// <param name="before">What both began from, every table of it.</param>
        /// <param name="here">What this window has, every table of it.</param>
        /// <param name="there">What the other program has.</param>
        /// <param name="names">For each table, the rows of <paramref name="before"/> that the window knows still: the name there, and the name here.</param>
        internal static SaveJoin Of(ProjectFormat format, IContentHasher hasher, SaveSide before, SaveSide here, SaveSide there, Func<string, IReadOnlyDictionary<string, string>> names)
        {
            Joined joined = ProjectJoin.Of(format.Tables, format.Links, before.Tables, here.Tables, there.Tables, names);
            QuestionTables Of(IReadOnlyList<TableContent> tables) => new QuestionTables(format, hasher, tables);
            QuestionTables now = Of(joined.Tables), was = Of(before.Tables), theirs = Of(there.Tables);
            bool _;
            IReadOnlyList<ProjectQuestion> questions = OpenQuestions.After(now, joined.Notes, was, theirs, QuestionText.Read(before.Questions, was, out _),
                QuestionText.Read(here.Questions, Of(here.Tables), out _), QuestionText.Read(there.Questions, theirs, out _), names);
            return new SaveJoin(joined, new SaveSide(joined.Tables, QuestionText.Of(questions, now)),
                format.Tables.ToDictionary(t => t.TableId, t => NamesOf(format, t, joined.Notes, was, theirs, now, names(t.TableId)), StringComparer.Ordinal));
        }

        /// <summary>
        /// For each table, the rows of the file that a save wrote after its joins, by their names there, and their names in tables that were joined
        /// by the same steps. A row the other program had is known by the last of them (<see cref="Names"/>), and one that only this window had by
        /// the window's own record.
        /// </summary>
        /// <param name="format">The product's tables.</param>
        /// <param name="hasher">What fingerprints are made with.</param>
        /// <param name="written">What the save wrote.</param>
        /// <param name="there">What the other program had, in the last join of it.</param>
        /// <param name="now">The tables, joined by the same steps.</param>
        /// <param name="since">For each table, the names since that save was taken: by the name then, the name now.</param>
        internal IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> NamesOfWritten(ProjectFormat format, IContentHasher hasher, SaveSide written, SaveSide there, SaveSide now,
            IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> since)
        {
            QuestionTables file = new QuestionTables(format, hasher, written.Tables), theirs = new QuestionTables(format, hasher, there.Tables), result = new QuestionTables(format, hasher, now.Tables);
            var all = new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.Ordinal);
            foreach (string table in format.Tables.Select(t => t.TableId))
            {
                HashSet<string> had = Known(theirs.KeysOf(table), false), has = Known(result.KeysOf(table), true);
                var known = new Dictionary<string, string>(TableReading.KeyComparer);
                foreach (string name in Known(file.KeysOf(table), true))
                {
                    string today;
                    if ((had.Contains(name) ? Names[table] : since[table]).TryGetValue(name, out today) && has.Contains(today) && !known.ContainsValue(today)) known.Add(name, today);
                }
                all.Add(table, known);
            }
            return all;
        }

        private static IReadOnlyDictionary<string, string> NamesOf(ProjectFormat format, TableSchema table, IReadOnlyList<JoinNote> notes, QuestionTables before, QuestionTables there, QuestionTables now, IReadOnlyDictionary<string, string> names)
        {
            HashSet<string> had = Known(before.KeysOf(table.TableId), false), has = Known(now.KeysOf(table.TableId), true);

            // Where the join took a table's renames back, its rows have their old names again, and so have the parts that go by them.
            bool isTakenBack = notes.Any(n => n.Kind == JoinNoteKind.NamesTakenBack && (n.TableId == table.TableId || format.Links.Any(l => l.TableId == table.TableId && l.TargetTableId == n.TableId && format.IsPart(l))));
            var known = new Dictionary<string, string>(TableReading.KeyComparer);
            var used = new HashSet<string>(TableReading.KeyComparer);
            foreach (string name in Known(there.KeysOf(table.TableId), true))
            {
                string today;
                if (!names.TryGetValue(name, out today))
                {
                    // It went here, and one of its name is another row.
                    if (had.Contains(name)) continue;
                    today = name;
                }
                if (isTakenBack) today = name;
                if (has.Contains(today) && used.Add(today)) known.Add(name, today);
            }
            return known;
        }

        // The names in a table's rows; those of one row alone, where a name is to tell a row.
        private static HashSet<string> Known(IReadOnlyList<string> keys, bool alone) =>
            new HashSet<string>(keys.Where(k => k.Length > 0).GroupBy(k => k, TableReading.KeyComparer).Where(g => !alone || g.Count() == 1).Select(g => g.Key), TableReading.KeyComparer);
    }
}
