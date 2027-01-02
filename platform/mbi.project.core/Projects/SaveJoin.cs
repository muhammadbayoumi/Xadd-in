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

        /// <summary>What came with one join, and what came with the next. Null where neither brought anything.</summary>
        internal static ProjectNews Of(ProjectNews first, ProjectNews next) =>
            first == null ? next : next == null ? first : new ProjectNews(first.Notes.Concat(next.Notes).ToList(), first.Arrivals.Concat(next.Arrivals).ToList());
    }

    /// <summary>A project as one side of a join has it: every table, and its questions as a file holds them.</summary>
    internal sealed class SaveSide
    {
        internal SaveSide(IReadOnlyList<TableContent> tables, string questions, string data = null)
        {
            Tables = tables;
            Questions = questions;
            Data = data;
        }

        /// <summary>What a file held, every table of it.</summary>
        internal static SaveSide Of(ProjectFileRead file) => new SaveSide(file.Tables, file.OpenQuestions, file.ProjectData);

        /// <summary>What a file holds by now. A table that it lacks and had is gone there, though a read gives it as it starts.</summary>
        internal static SaveSide Of(ProjectFileRead file, ProjectFileRead before) =>
            new SaveSide(file.Tables.Where(t => !file.Missing.Contains(t.TableId) || before.Missing.Contains(t.TableId)).ToList(), file.OpenQuestions, file.ProjectData);

        internal IReadOnlyList<TableContent> Tables { get; }

        internal string Questions { get; }

        internal string Data { get; }
    }

    /// <summary>
    /// A project joined with what another program made of its file, its questions included (#1956, sections 4.1 and 4.3): by a save that
    /// finds the file changed, and by the window as it takes in what such a save brought. Pure, and on any thread.
    /// </summary>
    internal sealed class SaveJoin
    {
        private SaveJoin(Joined joined, SaveSide side)
        {
            Joined = joined;
            Side = side;
        }

        /// <summary>The joined tables, and what is to be told.</summary>
        internal Joined Joined { get; }

        /// <summary>The joined project.</summary>
        internal SaveSide Side { get; }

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
            // One indivisible value, with the same precedence as a cell changed on both sides.
            bool changed = !ProjectDocument.Same(there.Data, before.Data);
            string data = changed ? there.Data : here.Data;
            if (changed && !ProjectDocument.Same(here.Data, before.Data) && !ProjectDocument.Same(here.Data, there.Data))
                joined = new Joined(joined.Tables, joined.Rows, joined.Notes.Concat(new[]
                {
                    new JoinNote(JoinNoteKind.DataTaken, null, null),
                }).ToList(), joined.Arrivals);
            return new SaveJoin(joined, new SaveSide(joined.Tables, QuestionText.Of(questions, now), data));
        }

        /// <summary>This join, with the name each row had here before the one that went first: that one can have given it its old name again.</summary>
        internal SaveJoin After(SaveJoin first)
        {
            if (first == null) return this;
            var rows = new Dictionary<string, IReadOnlyList<JoinedRow>>(StringComparer.Ordinal);
            foreach (string table in Joined.Rows.Keys)
            {
                IReadOnlyDictionary<string, JoinedRow> then = first.Joined.By(table, r => r.Now);
                JoinedRow was;
                rows.Add(table, Joined.Rows[table].Select(r => new JoinedRow(r.Here != null && then.TryGetValue(r.Here, out was) ? was.Here : null, r.There, r.Now)).ToList());
            }
            return new SaveJoin(new Joined(Joined.Tables, rows, Joined.Notes, Joined.Arrivals), Side);
        }

        /// <summary>
        /// The names in a file that a save wrote after a join, and their names in tables that were joined with the same version of the other
        /// program since. A row that program had is the one of its name there in both joins, and one that only this window had is known by the
        /// window's own record. A name in the file says nothing by itself: the save can have given it to another row.
        /// </summary>
        /// <param name="written">The join that was written.</param>
        /// <param name="since">For each table, the names since that save was taken: by the name then, the name now.</param>
        /// <returns>For each table, the rows that are in both, by their names in the file. One of a name that several rows have is not among them.</returns>
        internal IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> NamesSince(Joined written, IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> since)
        {
            var all = new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.Ordinal);
            foreach (string table in written.Rows.Keys)
            {
                IReadOnlyDictionary<string, JoinedRow> byHere = Joined.By(table, r => r.Here), byThere = Joined.By(table, r => r.There), alone = Joined.By(table, r => r.Now), theirs = written.By(table, r => r.There);
                var known = new Dictionary<string, string>(TableReading.KeyComparer);

                // Two rows of the file can be one by now: one of this window took the name of a new one that came. It is that one then.
                var used = new HashSet<JoinedRow>();
                foreach (KeyValuePair<string, JoinedRow> row in written.By(table, r => r.Now).OrderBy(r => r.Value.There == null))
                {
                    string here = null;
                    JoinedRow today = null;
                    if (row.Value.There != null && theirs.ContainsKey(row.Value.There)) byThere.TryGetValue(row.Value.There, out today);
                    if (today == null && row.Value.Here != null && since[table].TryGetValue(row.Value.Here, out here)) byHere.TryGetValue(here, out today);
                    if (today != null && alone.ContainsKey(today.Now) && used.Add(today)) known.Add(row.Key, today.Now);
                }
                all.Add(table, known);
            }
            return all;
        }
    }
}
