using System;
using System.Collections.Generic;
using System.Linq;

namespace mbi.platform.editing
{
    /// <summary>
    /// The window's undo steps (design 3.6.7). A step is what one fully written batch did, kept in the coordinates of the
    /// tables as it wrote them; its inverse is an ordinary batch, written through the same path, and the inverse's own
    /// step is what redoes it. Steps are undone last first, so every later step is undone before an earlier one, and the
    /// coordinates hold.
    /// </summary>
    public sealed partial class EditService
    {
        /// <summary>Who a batch is for: the user's edit, or an undo or redo of a step.</summary>
        private enum StepKind
        {
            Edit,
            Undo,
            Redo,
        }

        /// <summary>
        /// Tells the steps which names in a table can be another row's by now, as a join with another program's work leaves them (#2415). A step
        /// finds its rows by name, so one that has such a name is refused from here on, as over any other change: it could write in that other row.
        /// </summary>
        /// <param name="tableId">The table.</param>
        /// <param name="names">Those names.</param>
        /// <param name="isSame">Whether the table holds what it held, its rows in their places.</param>
        internal void NamesAnother(string tableId, ICollection<string> names, bool isSame)
        {
            foreach (List<Step> steps in new[] { _undo, _redo })
            {
                // The last step goes first, and can give its row a name that other rows have too: in the steps before it, that name tells no row any more.
                var repeated = new HashSet<string>(TableReading.KeyComparer);
                foreach (TableStep part in Enumerable.Reverse(steps).SelectMany(s => s.Tables).Where(t => t.TableId == tableId))
                {
                    if (part.Sets.Select(s => s.Row.Row.Key).Concat(part.Inserted.SelectMany(g => g.Keys)).Any(n => names.Contains(n) || repeated.Contains(n))) part.IsOfAnother = true;
                    if (!isSame) repeated.UnionWith(part.SharedKeys);
                }
            }
        }

        /// <summary>One gesture to undo or redo: what its batch wrote in each table.</summary>
        private sealed class Step
        {
            public Step(string description, List<TableStep> tables, Action<bool> mark = null)
            {
                Description = description;
                Tables = tables;
                Mark = mark;
            }

            /// <summary>For a step that changed no cell: what does it (true) and what takes it back (false). Null for every other.</summary>
            public Action<bool> Mark { get; }

            /// <summary>The gesture, as its batch named it.</summary>
            public string Description { get; }

            public List<TableStep> Tables { get; }

            public string PrimaryTable { get; set; }

            /// <summary>
            /// The batch that takes the step back, addressed as the tables stand after it: each set cell back to its value
            /// before, each inserted row deleted, and each deleted row inserted again where it was, with every value it had.
            /// </summary>
            public EditBatch Inverse()
            {
                var batch = new EditBatch(Description) { PrimaryTable = PrimaryTable };
                foreach (TableStep table in Tables)
                {
                    foreach (StepSet set in table.Sets) batch.Set(table.TableId, set.Row.Row, set.Header, set.Before);
                    foreach ((RowRef row, StepGroup _, int __) in table.InsertedRows()) batch.DeleteRow(table.TableId, row);

                    // A deleted row k (by its position p in the table before the deletes) went before the row now at p - k
                    // once the deletes ran; that row sits below every inserted group at or above it, so the row goes back
                    // before it, and the batch's own deletes above give back p - k exactly.
                    List<StepRow> deleted = table.Deleted.OrderBy(d => d.Position).ToList();
                    for (int k = 0; k < deleted.Count; k++)
                    {
                        int successor = deleted[k].Position - k;
                        int position = successor + table.Inserted.Where(g => g.Position <= successor).Sum(g => g.Keys.Count);
                        batch.InsertRow(table.TableId, position, deleted[k].Values);
                    }
                }
                return batch;
            }
        }

        /// <summary>What one batch wrote in one table.</summary>
        private sealed class TableStep
        {
            public TableStep(string tableId, int headerRow)
            {
                TableId = tableId;
                HeaderRow = headerRow;
            }

            public string TableId { get; }

            public int HeaderRow { get; }

            /// <summary>The cells set, each on its row as the rest of the batch moved it.</summary>
            public List<StepSet> Sets { get; } = new List<StepSet>();

            /// <summary>The rows deleted, at their body positions in the table before the deletes, with every value.</summary>
            public List<StepRow> Deleted { get; } = new List<StepRow>();

            /// <summary>Whether the table had formulas when its rows were deleted, so they come back as values only.</summary>
            public bool HadFormulas { get; set; }

            /// <summary>The rows inserted, by group, at the group's body position in the table after the deletes.</summary>
            public List<StepGroup> Inserted { get; } = new List<StepGroup>();

            /// <summary>Whether a name it has for a row can be another row's by now (<see cref="NamesAnother"/>).</summary>
            public bool IsOfAnother { get; set; }

            /// <summary>The body's row count once the batch was written.</summary>
            public int BodyCount { get; set; }

            public bool IsEmpty => Sets.Count == 0 && Deleted.Count == 0 && Inserted.Count == 0;

            /// <summary>
            /// Each inserted row where it sits after the batch: groups ran lowest first, so a group sits below every row of
            /// the groups above it.
            /// </summary>
            public IEnumerable<(RowRef Row, StepGroup Group, int Index)> InsertedRows()
            {
                int above = 0;
                foreach (StepGroup group in Inserted.OrderBy(g => g.Position))
                {
                    for (int i = 0; i < group.Keys.Count; i++)
                        yield return (new RowRef(group.Keys[i], HeaderRow + 1 + group.Position + above + i), group, i);
                    above += group.Keys.Count;
                }
            }

            /// <summary>
            /// Keys the table held on another row too when the step re-keyed or deleted a row that had them: an undo may bring
            /// such a key back repeated, as the table held it.
            /// </summary>
            public HashSet<string> SharedKeys { get; } = new HashSet<string>(TableReading.KeyComparer);
        }

        /// <summary>One cell a step set.</summary>
        private sealed class StepSet
        {
            public StepSet(PlannedRow row, string header, CellValue before, CellValue after)
            {
                Row = row;
                Header = header;
                Before = before;
                After = after;
            }

            /// <summary>The row, followed through the batch's own deletes and inserts.</summary>
            public PlannedRow Row { get; }

            public string Header { get; }
            public CellValue Before { get; }
            public CellValue After { get; }
        }

        /// <summary>One row a step deleted.</summary>
        private sealed class StepRow
        {
            public StepRow(int position, IReadOnlyDictionary<string, CellValue> values)
            {
                Position = position;
                Values = values;
            }

            public int Position { get; }
            public IReadOnlyDictionary<string, CellValue> Values { get; }
        }

        /// <summary>Rows a step inserted together at one body position.</summary>
        private sealed class StepGroup
        {
            public StepGroup(int position, List<string> keys, List<IReadOnlyDictionary<string, CellValue>> values)
            {
                Position = position;
                Keys = keys;
                Values = values;
            }

            public int Position { get; }

            /// <summary>Each row's key as the store wrote it, in order.</summary>
            public List<string> Keys { get; }

            public List<IReadOnlyDictionary<string, CellValue>> Values { get; }
        }
    }
}
