using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;
using Xunit;

namespace Platform.Tests.Editing
{
    public partial class EditServiceTests
    {
        // The window types while Excel is busy, and the user's rows are inserted, moved, deleted and given other keys by hand meanwhile. The last column
        // holds a number of the row's own, so a value that stands on another row than the one it was typed for is seen, and so is an older one that was
        // kept in place of a newer. A new row under the name of a deleted one is not among them: by its name it is that row (#2430).
        [Theory]
        [InlineData("moves")]
        [InlineData("moves, own keys")]
        [InlineData("moves, own keys, deletes, keys by hand")]
        public void A_value_typed_while_Excel_is_busy_stands_on_its_row(string what)
        {
            int waited = 0, typed = 0, older = 0, refusedAll = 0, moves = 0;
            var wrong = new List<string>();
            var kept = new List<string>();
            for (int seed = 0; seed < 200; seed++)
            {
                var random = new Random(seed);
                int next = 100, ids = 5;
                var headers = new[] { "No", "Name", "Length", "Cover" };
                var rig = new Rig(headers, Enumerable.Range(1, 4).Select(i => new[] { N(i), T("P" + i), i % 2 == 0 ? CellValue.Empty : N(10 + i), N(1000 + i) }).ToArray());
                var meant = new Dictionary<double, (double Id, string Header)>();
                var last = new Dictionary<(double Id, string Header), double>();
                var touched = new HashSet<double>();
                string story = "seed " + seed + " " + Picture(rig);
                IReadOnlyList<RowSnapshot> Sheet() => rig.Store.Read(Items()).Snapshot.Rows;
                void Reloaded()
                {
                    if (random.Next(4) == 0) { story += " (not read)"; return; }
                    rig.Service.Reload();
                }
                for (int step = 0; step < 14; step++)
                {
                    IReadOnlyList<RowSnapshot> rows = rig.Table.Rows, sheet = Sheet();
                    int kind = random.Next(12);
                    if (kind < 6 && rows.Count > 0)
                    {
                        RowSnapshot row = rows[random.Next(rows.Count)];
                        if (rows.Count(r => r.Key == row.Key) > 1) continue;
                        double id = row["Cover"].Number;
                        bool isBusy = random.Next(3) > 0;
                        if (isBusy) rig.Store.FailNext(WriteOutcome.Busy);
                        int value = next++;
                        string header = what.Contains("own keys") && random.Next(4) == 0 ? "No" : "Length";
                        EditTicket ticket = rig.Service.Submit(new EditBatch("Set").Set("items", new RowRef(row.Key, row.SheetRow), header, N(value)));
                        typed++;
                        if (ticket.Status == EditStatus.Waiting) waited++;
                        meant[value] = (id, header);
                        if (ticket.Status != EditStatus.Refused) last[(id, header)] = value;
                        story += "\nwindow row " + id + " (" + row.Key + ")." + header + "=" + value + (isBusy ? " busy" : "") + ": " + ticket.Status + " " + ticket.Refusal;
                    }
                    else if (kind < 8 && sheet.Count > 1)
                    {
                        moves++;
                        if (random.Next(2) == 0)
                        {
                            int id = 1000 + ids++, at = random.Next(sheet.Count);
                            rig.Store.InsertRows(Items(), at, new[] { (IReadOnlyDictionary<string, CellValue>)new Dictionary<string, CellValue>(TableHeaders.Comparer) { ["No"] = N(id), ["Name"] = T("h" + id), ["Cover"] = N(id) } });
                            story += "\nby hand row " + id + " in at " + at;
                        }
                        else
                        {
                            int from = sheet[random.Next(sheet.Count)].SheetRow, to = sheet[random.Next(sheet.Count)].SheetRow;
                            if (from == to) continue;
                            rig.Store.MoveRow("items", from, to);
                            story += "\nby hand row " + from + " goes to " + to;
                        }
                        Reloaded();
                    }
                    else if (kind == 8 && what.Contains("deletes") && sheet.Count > 1)
                    {
                        RowSnapshot row = sheet[random.Next(sheet.Count)];
                        double id = row["Cover"].Number;
                        touched.Add(id);
                        rig.Store.DeleteRows(Items(), new[] { new RowRef(row.Key, row.SheetRow) });
                        story += "\nby hand row " + id + " (" + row.Key + ") out";
                        Reloaded();
                    }
                    else if (kind == 9 && what.Contains("keys by hand") && sheet.Count > 0)
                    {
                        RowSnapshot row = sheet[random.Next(sheet.Count)];
                        double id = row["Cover"].Number;
                        touched.Add(id);
                        int key = next++;
                        rig.Store.SetCell("items", row.SheetRow, "No", N(key));
                        story += "\nby hand row " + id + " is " + key;
                        Reloaded();
                    }
                    else
                    {
                        rig.Service.RetryPending();
                        story += "\nretry";
                    }
                }
                rig.Service.Reload();
                for (int i = 0; i < 9 && rig.Service.Pending.Count > 0; i++) rig.Service.RetryPending();
                refusedAll += rig.Ended.Count(e => e.Status == EditStatus.Refused);
                story += "\n" + Picture(rig) + "\nended " + string.Join(", ", rig.Ended.Select(e => e.Status + " " + e.Refusal + " " + string.Join("/", e.Batch.Sets.Select(s => s.Value + ":" + e.OutcomeOf(s))) + " " + e.Detail));
                foreach (RowSnapshot row in Sheet())
                    foreach (string header in new[] { "No", "Length" })
                    {
                        if (row[header].Kind != CellKind.Number || !meant.TryGetValue(row[header].Number, out (double Id, string Header) to)) continue;
                        if (to.Id != row["Cover"].Number || to.Header != header) wrong.Add(row[header] + " was typed for row " + to.Id + " and stands on " + row["Cover"] + "\n" + story);
                    }
                foreach (KeyValuePair<(double Id, string Header), double> one in last.Where(l => !touched.Contains(l.Key.Id)))
                {
                    RowSnapshot row = Sheet().SingleOrDefault(r => r["Cover"].Number == one.Key.Id);
                    if (row == null || (row[one.Key.Header].Kind == CellKind.Number && row[one.Key.Header].Number == one.Value)) continue;
                    older++;
                    kept.Add("row " + one.Key.Id + "." + one.Key.Header + " holds " + row[one.Key.Header] + " and not " + one.Value + ", typed last\n" + story);
                }
            }
            string counts = what + ": " + typed + " typed, " + waited + " waited, " + moves + " moves by hand, " + refusedAll + " refused; " + wrong.Count + " on another row, " + older + " older ones kept";
            Assert.True(waited > 300 && moves > 200, counts);
            Assert.True(wrong.Count == 0 && older == 0, counts + "\n" + wrong.OrderBy(w => w.Length).FirstOrDefault() + "\n-----\n" + kept.OrderBy(w => w.Length).FirstOrDefault());
        }
    }
}
