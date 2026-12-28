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

        // Rows that hold the same but for their number, and a few with a name of their own (#2688). The window writes into some, and numbers one, puts one in or takes
        // one out with it. Excel refuses the read after it. Before the next one the user sorts the rows anyhow, puts one in or takes one out, and numbers them again;
        // changes a name or a length; fills the lengths that are blank; and puts a column of notes before them. The test knows which row is which. An edit then goes
        // to its own row, or to one that holds the very same, which nobody can tell from it, or is refused; and where the user moved nothing, and changed one row at
        // the most, it is written; but for a few in a table with formulas, where nobody knows what a formula gives since.
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void An_edit_goes_over_nothing_that_another_twin_holds(bool hasColumn)
        {
            int written = 0, refused = 0, still = 0, inVain = 0;
            for (int seed = 0; seed < 2000; seed++)
            {
                var random = new Random(seed);
                int count = random.Next(2, 6), next = 100;
                bool hasFormulas = hasColumn && random.Next(3) == 0, isTotal = random.Next(2) == 0;
                string[] headers = hasFormulas ? new[] { "No", "Name", "Length", "Formula" } : hasColumn ? new[] { "No", "Name", "Length" } : new[] { "No", "Name" };
                var rig = new Rig(headers, Enumerable.Range(1, count).Select(i => new[] { N(i), T(random.Next(4) == 0 ? "y" : random.Next(4) == 0 ? "n" + i : "x"), None, N(isTotal ? 0 : HeaderRow + i) }.Take(headers.Length).ToArray()).ToArray());
                rig.Script.Formulas = hasFormulas;
                List<RowRef> window = rig.Table.Rows.Select(r => new RowRef(r.Key, r.SheetRow)).ToList();
                var batch = new EditBatch("First");
                foreach (int row in Enumerable.Range(0, count).OrderBy(_ => random.Next()).Take(random.Next(1, count))) batch.Set("items", window[row], "Length", N(++next));
                int gone = random.Next(3) == 0 ? random.Next(count) : -1, put = random.Next(3) == 0 ? random.Next(count + 1) : -1, numbered = random.Next(4) == 0 ? random.Next(count) : -1;
                if (gone >= 0 && gone != numbered && batch.Sets.All(set => set.Row.SheetRow != window[gone].SheetRow)) batch.DeleteRow("items", window[gone]);
                if (numbered >= 0) batch.Set("items", window[numbered], "No", N(60 + numbered));
                if (put >= 0) batch.InsertRow("items", put, new Dictionary<string, CellValue> { ["No"] = N(50), ["Name"] = T("x"), ["Length"] = random.Next(2) == 0 ? N(++next) : None });
                rig.Script.ReadsRefusedAfterWrite = 1;
                Assert.Equal(EditStatus.Written, rig.Service.Submit(batch).Status);

                // As Excel gives the formula's numbers by itself: that of the row, or the lengths down to it.
                void Calculate()
                {
                    double total = 0;
                    foreach (RowSnapshot r in hasFormulas ? rig.Store.Read(Items()).Snapshot.Rows.ToList() : new List<RowSnapshot>())
                    {
                        total += r["Length"].IsBlank ? 0 : r["Length"].Number;
                        rig.Store.SetCell("items", r.SheetRow, "Formula", N(isTotal ? total : r.SheetRow));
                    }
                }
                Calculate();

                // What each row holds as the window left it, by the row that it was in the window; 50 is the one that it put in, and -1 one of the user's.
                List<(int Id, string Name, CellValue Length)> left = rig.Store.Read(Items()).Snapshot.Rows
                    .Select(r => ((int)r["No"].Number, r["Name"].Text, r["Length"])).Select(r => (r.Item1 == 50 ? 50 : r.Item1 > 50 ? r.Item1 - 60 : r.Item1 - 1, r.Item2, r.Item3)).ToList();
                List<(int Id, string Name, CellValue Length)> sheet = left.ToList();
                var filled = new HashSet<int>();
                int changed = -2;
                bool isMoved = false, isTouched = random.Next(5) > 0;
                if (isTouched)
                {
                    if (random.Next(4) > 0)
                    {
                        isMoved = true;
                        if (random.Next(3) == 0) sheet.Insert(random.Next(sheet.Count + 1), (-1, "x", random.Next(2) == 0 ? None : sheet[random.Next(sheet.Count)].Length));
                        else if (random.Next(3) == 0) sheet.RemoveAt(random.Next(sheet.Count));
                        if (random.Next(4) > 0) sheet = sheet.OrderBy(_ => random.Next()).ToList();
                        if (sheet.Count == 0) continue;
                    }

                    // To a value of its own, or to that of another row.
                    int other = random.Next(sheet.Count);
                    (int Id, string Name, CellValue Length) old = sheet[other], like = sheet[random.Next(sheet.Count)];
                    if (random.Next(3) == 0 && old.Id >= 0)
                    {
                        changed = old.Id;
                        sheet[other] = random.Next(2) == 0 ? (changed, random.Next(2) == 0 ? "z" : like.Name, old.Length) : (changed, old.Name, random.Next(2) == 0 ? N(500) : like.Length);
                    }
                    if (random.Next(2) == 0)
                        for (int i = 0; i < sheet.Count; i++)
                            if (sheet[i].Length.IsBlank && random.Next(4) > 0)
                            {
                                filled.Add(sheet[i].Id);
                                sheet[i] = (sheet[i].Id, sheet[i].Name, N(600 + i));
                            }
                    bool hasNotes = !hasColumn && random.Next(3) == 0;
                    int No((int Id, string Name, CellValue Length) row, int i) => isMoved ? i + 1 : row.Id == 50 ? 50 : row.Id == numbered ? 60 + row.Id : row.Id + 1;
                    rig.Store.Remove("items");
                    rig.Store.Add("items", "Demo_Items", HeaderRow, hasFormulas ? headers : hasNotes ? new[] { "No", "Name", "Notes", "Length" } : new[] { "No", "Name", "Length" },
                        sheet.Select((r, i) => hasFormulas ? new[] { N(No(r, i)), T(r.Name), r.Length, N(0) } : hasNotes ? new[] { N(No(r, i)), T(r.Name), T("note " + i), r.Length } : new[] { N(No(r, i)), T(r.Name), r.Length }).ToArray());
                    Calculate();
                }

                int meant = left[random.Next(left.Count)].Id;
                if (meant == 50) continue;
                (int Id, string Name, CellValue Length) own = left.Single(r => r.Id == meant);
                string Picture() => string.Join("; ", rig.Store.Read(Items()).Snapshot.Rows.Select(r => string.Join(" ", r["No"], r["Name"], r["Length"])));
                string before = Picture();
                EditTicket ticket = rig.Service.Submit(new EditBatch("Second").Set("items", window[meant], "Length", N(999)));
                string story = "Seed " + seed + ", row " + meant + ", changed " + changed + ", filled " + string.Join(",", filled) + ", numbered " + numbered + ": " +
                               string.Join("; ", left.Select(r => r.Id + " " + r.Name + " " + r.Length)) + " | " + before + " | ids " + string.Join(",", sheet.Select(r => r.Id)) + " -> " + ticket.Status;

                // A row that the window numbered is known by its place and all that it holds, not by its number, and by nothing where the window put a row in too, or where a formula gives another number since.
                if (!isMoved && (meant != numbered || !isTouched && put < 0 && !hasFormulas) && filled.Union(new[] { changed }).Count(id => id != -2) < 2)
                {
                    still++;
                    Assert.True(ticket.Status == EditStatus.Written || hasFormulas, story);
                    if (ticket.Status != EditStatus.Written) inVain++;
                }
                if (ticket.Status != EditStatus.Written)
                {
                    refused++;
                    Assert.True(ticket.Status == EditStatus.Refused && before == Picture(), story);
                    continue;
                }
                written++;
                int at = rig.Store.Read(Items()).Snapshot.Rows.ToList().FindIndex(r => r["Length"] == N(999));

                // Of the rows that hold the same by now, nobody can tell which is which: it is enough that one of them may take the edit.
                List<int> alike = sheet.Where(r => r.Name == sheet[at].Name && r.Length == sheet[at].Length).Select(r => r.Id).ToList();
                bool isIt = alike.Contains(meant) || left.Any(r => alike.Contains(r.Id) && r.Id != changed && r.Name == own.Name && r.Length == own.Length);

                // A row that is out, or that the user changed, may be nowhere as the window left it. What stands in its place, if typed or changed too, cannot be told
                // from it (#2430). A row that is as the window left it is never written over.
                bool isKept = sheet.Any(r => r.Id == meant) && meant != changed;
                bool cannotTell = alike.Any(id => id < 0 || id == changed) && (!isKept || changed >= 0 || left.Any(r => filled.Contains(r.Id) && r.Name == own.Name && r.Length == own.Length)) || !isKept && alike.Any(filled.Contains);
                Assert.True(isIt || cannotTell, story + " on " + at);
            }
            Assert.True(written > 500 && refused > 500 && still > 300 && inVain * 100 < still, written + " written, " + refused + " refused, " + still + " where nothing moved, " + inVain + " of them refused");
        }
    }
}
