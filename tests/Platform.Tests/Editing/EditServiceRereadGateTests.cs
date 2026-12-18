using System;
using System.Linq;
using mbi.platform.editing;
using Xunit;

namespace Platform.Tests.Editing
{
    /// <summary>SH-2 t6: #805 gate, architecture SHOULD-1 to SHOULD-3 (the reviewer's demonstrations).</summary>
    public partial class EditServiceTests
    {
        [Fact]
        public void A_hand_edit_read_before_an_edit_on_its_table_is_named_manual()
        {
            Rig rig = Three();
            rig.Store.SetCell("items", 6, "Length", N(99));
            rig.Service.MarkChanged(ChangeOrigin.Manual, "items");

            EditTicket ticket = rig.Service.Submit(new EditBatch("Length").Set("items", rig.At(5), "Length", N(25)));

            Assert.Equal(EditStatus.Written, ticket.Status);
            Assert.Equal(new[] { ChangeOrigin.Manual, ChangeOrigin.Window }, rig.Changes.Select(c => c.Origin));
        }

        [Fact]
        public void A_remote_change_in_another_table_read_before_an_edit_is_named_remote()
        {
            Rig rig = Three();
            rig.Store.SetCell("parts", 2, "Part", T("P9"));
            rig.Service.MarkChanged(ChangeOrigin.Remote, "parts");

            rig.Service.Submit(new EditBatch("Length").Set("items", rig.At(5), "Length", N(25)));

            ModelChange remote = rig.Changes.First();
            Assert.Equal(ChangeOrigin.Remote, remote.Origin);
            Assert.Equal(new[] { "parts" }, remote.Tables);
            Assert.Equal(new[] { "items" }, rig.Changes.Last().Tables);
        }

        [Fact]
        public void A_hand_edit_read_before_an_undo_is_named_manual()
        {
            Rig rig = Three();
            rig.Service.Submit(new EditBatch("Length").Set("items", rig.At(5), "Length", N(25)));
            rig.Store.SetCell("items", 6, "Length", N(99));
            rig.Service.MarkChanged(ChangeOrigin.Manual, "items");
            rig.Changes.Clear();

            Assert.Equal(EditStatus.Written, rig.Service.Undo().Status);

            Assert.Equal(new[] { ChangeOrigin.Manual, ChangeOrigin.Window }, rig.Changes.Select(c => c.Origin));
        }

        [Fact]
        public void A_remote_mark_whose_read_is_refused_once_keeps_its_origin()
        {
            Rig rig = Three();
            rig.Store.SetCell("parts", 2, "Part", T("P9"));
            rig.Service.MarkChanged(ChangeOrigin.Remote, "parts");
            rig.Script.ReadsRefused = 1;

            rig.Service.RetryPending();
            rig.Service.RetryPending();

            ModelChange change = Assert.Single(rig.Changes);
            Assert.Equal(ChangeOrigin.Remote, change.Origin);
        }

        [Fact]
        public void A_manual_mark_whose_read_is_refused_keeps_its_origin_through_the_next_edit()
        {
            Rig rig = Three();
            rig.Store.SetCell("items", 6, "Length", N(99));
            rig.Service.MarkChanged(ChangeOrigin.Manual, "items");
            rig.Script.ReadsRefused = 1;
            rig.Service.ReadChanged();

            rig.Service.Submit(new EditBatch("Length").Set("items", rig.At(5), "Length", N(25)));

            Assert.Equal(new[] { ChangeOrigin.Manual, ChangeOrigin.Window }, rig.Changes.Select(c => c.Origin));
        }

        [Fact]
        public void A_fault_close_asks_before_it_tries_anything()
        {
            Rig rig = Waiting(1);
            int calls = rig.Store.Calls;
            rig.Script.ThrowNext = true;

            CloseCheck check = rig.Service.BeforeClose(ClosePath.Fault);

            Assert.False(check.CanClose);
            Assert.Equal(new[] { CloseChoice.RetryNow, CloseChoice.Discard }, check.Choices);
            Assert.Single(rig.Service.Pending);
            Assert.Equal(calls, rig.Store.Calls);
        }
            // #805 gate, tests SHOULD-2 to SHOULD-5: the reviewer's guards G1, G3, G4 and G5.

        [Fact]
        public void Marking_every_table_keeps_the_first_signals_origin()
        {
            Rig rig = Three();
            rig.Store.SetCell("items", 5, "Length", N(99));
            rig.Service.MarkChanged(ChangeOrigin.Manual, "items");
            rig.Service.MarkChanged(ChangeOrigin.Remote);
            rig.Service.ReadChanged();
            ModelChange change = Assert.Single(rig.Changes);
            Assert.Equal(ChangeOrigin.Manual, change.Origin);
            Assert.Equal(new[] { "items" }, change.Tables);
        }

        [Fact]
        public void An_undo_that_brings_rows_back_into_any_table_with_formulas_has_the_notice()
        {
            Rig rig = Three();
            rig.Script.FormulasIn = "parts";
            rig.Service.Reload();
            Assert.False(rig.Table.HasFormulas);
            Assert.True(rig.Service.Current.Tables["parts"].HasFormulas);
            EditTicket delete = rig.Service.Submit(new EditBatch("Delete").DeleteRow("items", rig.At(5))
                                                                         .DeleteRow("parts", new RowRef("P1", 2)));
            Assert.Equal(EditStatus.Written, delete.Status);
            EditTicket ticket = rig.Service.Undo();
            Assert.Equal(EditStatus.Written, ticket.Status);
            Assert.Equal(EditNotice.RowsBackWithoutFormulas, ticket.Notice);
        }

        [Fact]
        public void The_close_check_counts_every_waiting_batch()
        {
            Rig rig = Waiting(3);
            rig.Service.Submit(new EditBatch("Name").Set("items", rig.At(6), "Name", T("z")));
            CloseCheck asked = rig.Service.BeforeClose(ClosePath.Window);
            Assert.False(asked.CanClose);
            Assert.Equal(2, asked.Waiting);
            CloseCheck staying = rig.Service.Answer(ClosePath.Window, CloseChoice.KeepOpen);
            Assert.Equal(2, staying.Waiting);
        }

        [Fact]
        public void A_trailing_blank_row_filled_by_hand_is_a_change()
        {
            CellValue[] blank = { CellValue.Empty, CellValue.Empty, CellValue.Empty };
            Rig rig = new Rig(Row(1, "a", 10), Row(2, "b", 20), blank);
            Assert.Equal(2, rig.Table.Rows.Count);
            rig.Store.SetCell("items", 6, "No", N(3));
            rig.Store.SetCell("items", 6, "Name", T("c"));
            rig.Service.MarkChanged(ChangeOrigin.Manual, "items");
            rig.Service.ReadChanged();
            ModelChange change = Assert.Single(rig.Changes);
            Assert.Equal(new[] { "items" }, change.Tables);
            Assert.Equal(3, rig.Table.Rows.Count);
        }
            // #805 gate round 2, architecture MUST-1: no handler runs in the middle of a call (the reviewer's demonstrations).

        [Fact]
        public void An_edit_a_handler_submits_on_an_undos_marked_read_stays_undoable()
        {
            Rig rig = Three();
            rig.Service.Submit(new EditBatch("A").Set("items", rig.At(4), "Length", N(11)));
            rig.Store.SetCell("parts", 2, "Part", T("P9"));
            rig.Service.MarkChanged(ChangeOrigin.Remote, "parts");
            bool entered = false;
            rig.Service.ModelChanged += (s, e) =>
            {
                if (entered) return;
                entered = true;
                rig.Service.Submit(new EditBatch("B").Set("items", rig.At(6), "Length", N(33)));
            };

            EditTicket undo = rig.Service.Undo();

            Assert.Equal(EditStatus.Written, undo.Status);
            Assert.Equal(N(10), rig.Cell(4, "Length"));
            Assert.Equal(N(33), rig.Cell(6, "Length"));
            Assert.Equal("B", rig.Service.UndoDescription);
        }

        [Fact]
        public void An_undo_never_cancels_a_newer_edit_a_handler_left_waiting()
        {
            Rig rig = Three();
            rig.Service.Submit(new EditBatch("A").Set("items", rig.At(4), "Length", N(11)));
            rig.Store.SetCell("parts", 2, "Part", T("P9"));
            rig.Service.MarkChanged(ChangeOrigin.Remote, "parts");
            bool entered = false;
            EditTicket inner = null;
            rig.Service.ModelChanged += (s, e) =>
            {
                if (entered || e.Origin != ChangeOrigin.Remote) return;
                entered = true;
                rig.Store.FailNext(WriteOutcome.Busy);
                inner = rig.Service.Submit(new EditBatch("B").Set("items", rig.At(4), "Length", N(12)));
            };

            rig.Service.Undo();

            Assert.Equal(EditStatus.Waiting, inner.Status);
            Assert.Single(rig.Service.Pending);
            Assert.Equal(0, rig.Service.RetryPending());
            Assert.Equal(N(12), rig.Cell(4, "Length"));
        }

        [Fact]
        public void The_marked_reads_change_is_raised_before_the_windows_once_the_call_is_done()
        {
            Rig rig = Three();
            rig.Store.SetCell("parts", 2, "Part", T("P9"));
            rig.Service.MarkChanged(ChangeOrigin.Remote, "parts");
            var seen = new System.Collections.Generic.List<CellValue>();
            rig.Service.ModelChanged += (s, e) => seen.Add(rig.Store.Read(Items()).Snapshot.Rows.Single(r => r.SheetRow == 5)["Length"]);

            rig.Service.Submit(new EditBatch("Length").Set("items", rig.At(5), "Length", N(25)));

            Assert.Equal(new[] { N(25), N(25) }, seen);
        }
    }
}
