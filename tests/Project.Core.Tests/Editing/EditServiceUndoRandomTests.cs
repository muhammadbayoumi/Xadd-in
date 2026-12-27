using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;
using Xunit;

namespace Platform.Tests.Editing
{
    public partial class EditServiceTests
    {
        // Edits, deletes, new rows, undos and redos at random, with Excel busy at random, and values typed by hand in a row right before the window
        // deletes it. Then everything is undone, and the sheet is as it was at the start.
        [Theory]
        [InlineData(6)]
        [InlineData(12)]
        [InlineData(30)]
        public void Undoing_everything_gives_back_what_was_there(int steps)
        {
            int waited = 0, undone = 0, byHand = 0, over = 0, late = 0;
            var faults = new List<string>();
            for (int seed = 0; seed < 200; seed++)
            {
                var random = new Random(seed);
                int next = 100;
                var headers = new[] { "No", "Name", "Length", "Cover" };
                var rig = new Rig(headers, Enumerable.Range(1, 4).Select(i => new[] { N(i), T("P" + i), N(10 + i), N(50 + i) }).ToArray());
                var cover = Enumerable.Range(1, 4).ToDictionary(i => i, i => 50.0 + i);
                string story = "seed " + seed + " " + Picture(rig);
                bool isWaiting = false;
                void Went(string what, EditTicket ticket)
                {
                    isWaiting = rig.Service.Pending.Count > 0;
                    if (ticket.Status == EditStatus.Waiting) waited++;
                    story += "\n" + what + ": " + ticket.Status + " " + ticket.Refusal;
                }
                for (int step = 0; step < steps; step++)
                {
                    IReadOnlyList<RowSnapshot> rows = rig.Table.Rows;
                    RowSnapshot row = rows.Count == 0 ? null : rows[random.Next(rows.Count)];
                    bool isBusy = random.Next(3) == 0;
                    int what = random.Next(10);
                    if (what < 5 && row != null)
                    {
                        if (isBusy) rig.Store.FailNext(WriteOutcome.Busy);
                        var batch = new EditBatch("Set");
                        string did = "";
                        foreach (RowSnapshot one in rows.OrderBy(_ => random.Next()).Take(random.Next(1, 3)))
                        {
                            string header = random.Next(3) == 0 ? "Name" : "Length";
                            int value = next++;
                            batch.Set("items", new RowRef(one.Key, one.SheetRow), header, header == "Name" ? T("n" + value) : N(value));
                            did += " " + one.Key + "." + header + "=" + value;
                        }
                        if (isWaiting) over++;
                        Went("set" + did + (isBusy ? " busy" : ""), rig.Service.Submit(batch));
                    }
                    else if (what == 5 && row != null && !isWaiting)
                    {
                        int no = (int)row["No"].Number;
                        if (cover.ContainsKey(no) && random.Next(2) == 0)
                        {
                            cover[no] = next++;
                            rig.Store.SetCell("items", row.SheetRow, "Cover", N(cover[no]));
                            story += "\nby hand " + no + ".Cover=" + cover[no];
                            byHand++;
                        }
                        if (isBusy) rig.Store.FailNext(WriteOutcome.Busy);
                        Went("delete " + row.Key + (isBusy ? " busy" : ""), rig.Service.Submit(new EditBatch("Delete").DeleteRow("items", new RowRef(row.Key, row.SheetRow))));
                    }
                    else if (what == 6 && !isWaiting)
                    {
                        if (isBusy) rig.Store.FailNext(WriteOutcome.Busy);
                        int no = next++;
                        Went("insert " + no + (isBusy ? " busy" : ""), rig.Service.Submit(new EditBatch("Insert").InsertRow("items", random.Next(rows.Count + 1),
                            new Dictionary<string, CellValue> { ["No"] = N(no), ["Name"] = T("i" + no), ["Length"] = N(next++) })));
                    }
                    else if (what < 9)
                    {
                        if (random.Next(3) > 0 && rig.Service.CanUndo)
                        {
                            if (isBusy) rig.Store.FailNext(WriteOutcome.Busy);
                            Went("undo" + (isBusy ? " busy" : ""), rig.Service.Undo());
                        }
                        else if (rig.Service.CanRedo)
                        {
                            // Not while Excel is busy: a cell of a waiting redo that is typed over loses its first value (#2417).
                            Went("redo", rig.Service.Redo());
                        }
                    }
                    else
                    {
                        rig.Service.RetryPending();
                        isWaiting = rig.Service.Pending.Count > 0;
                        story += "\nretry";
                    }
                }
                for (int i = 0; i < 9 && rig.Service.Pending.Count > 0; i++) rig.Service.RetryPending();
                story += "\n" + Picture(rig) + "\nended " + string.Join(", ", rig.Ended.Select(e => e.Batch.Description + " " + e.Status));
                string fault = rig.Service.Pending.Count > 0 ? "still waits" : null;
                while (fault == null && rig.Service.CanUndo)
                {
                    EditTicket ticket = rig.Service.Undo();
                    undone++;
                    story += "\nundo at the end: " + ticket.Status + " " + ticket.Refusal + " " + Picture(rig);
                    if (ticket.Status == EditStatus.Waiting)
                    {
                        late++;
                        story += " waits for " + ticket.WaitingFor + " " + ticket.Detail;
                        rig.Ended.Clear();
                        for (int i = 0; i < 9 && rig.Service.Pending.Count > 0; i++) rig.Service.RetryPending();
                        ticket = rig.Ended.Last();
                        story += "\nthen: " + ticket.Status + " " + ticket.Refusal + " " + Picture(rig);
                    }
                    if (ticket.Status != EditStatus.Written) fault = "an undo is refused";
                }
                string start = "4 rows: " + string.Join("; ", Enumerable.Range(1, 4).Select(i => (HeaderRow + i) + "=" + string.Join("|", new[] { N(i), T("P" + i), N(10 + i), N(cover[i]) }.Select(v => v.Kind + ":" + v))));
                if (fault == null && Picture(rig) != start) fault = "not as at the start, which is " + start;
                if (fault != null) faults.Add(fault + "\n" + story);
            }
            Assert.True(faults.Count == 0, faults.Count + " faults; " + waited + " waited, " + over + " typed behind, " + undone + " undone, " + byHand + " by hand, " + late + " waited at the end. The shortest:\n" + faults.OrderBy(f => f.Length).FirstOrDefault());
            Assert.True(waited > 100 && over > 50 && undone > 100 && byHand > 10, waited + " waited, " + over + " typed behind, " + undone + " undone, " + byHand + " by hand");
        }
    }
}
