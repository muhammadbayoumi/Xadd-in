using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;
using Xunit;

namespace Platform.Tests.Editing
{
    /// <summary>SH-2 t4 (#550): EditBatch and EditService.Submit over the in-memory store (design 3.6.4, 3.6.5).</summary>
    public class EditServiceTests
    {
        private const int HeaderRow = 3;

        private static readonly string[] Headers = { "No", "Name", "Length" };

        private static TableSchema Items() => new TableSchema("items", "Demo_Items", new[] { "No" }, new[]
        {
            new ColumnSpec("No", ColumnType.Integer, required: true),
            new ColumnSpec("Name", ColumnType.Text, required: true),
            new ColumnSpec("Length", ColumnType.Number, required: false),
        }, new TableSheetLayout("Items"));

        private static TableSchema Parts() => new TableSchema("parts", "Demo_Parts", new[] { "Part" }, new[]
        {
            new ColumnSpec("Part", ColumnType.Text, required: true),
        }, new TableSheetLayout("Parts"));

        private static CellValue N(double value) => CellValue.FromNumber(value);

        private static CellValue T(string value) => CellValue.FromText(value);

        private static CellValue[] Row(double no, string name, double length) => new[] { N(no), T(name), N(length) };

        private sealed class Rig
        {
            public readonly InMemoryTableStore Store = new InMemoryTableStore(TextHasher.Instance);
            public readonly EditService Service;
            public readonly List<ModelChange> Changes = new List<ModelChange>();
            public readonly List<EditTicket> Ended = new List<EditTicket>();

            public Rig(params CellValue[][] rows)
            {
                Store.Add("items", "Demo_Items", HeaderRow, Headers, rows);
                Store.Add("parts", "Demo_Parts", 1, new[] { "Part" }, new[] { new[] { T("P1") } });
                Service = new EditService(new[] { Items(), Parts() }, Store, TextHasher.Instance);
                Service.Reload();
                Service.ModelChanged += (s, e) => Changes.Add(e);
                Service.PendingEnded += (s, e) => Ended.Add(e);
            }

            public TableSnapshot Table => Service.Current.Tables["items"];

            public RowRef At(int sheetRow)
            {
                RowSnapshot row = Table.Rows.Single(r => r.SheetRow == sheetRow);
                return new RowRef(row.Key, row.SheetRow);
            }

            public CellValue Cell(int sheetRow, string header) => Store.Read(Items()).Snapshot.Rows.Single(r => r.SheetRow == sheetRow)[header];
        }

        private static Rig Three() => new Rig(Row(1, "a", 10), Row(2, "b", 20), Row(3, "c", 30));

        [Fact]
        public void A_set_is_written_at_once_and_shown()
        {
            Rig rig = Three();
            long before = rig.Service.Current.Version;

            EditTicket ticket = rig.Service.Submit(new EditBatch("Length").Set("items", rig.At(5), "length", N(25)));

            Assert.Equal(EditStatus.Written, ticket.Status);
            Assert.Equal(N(25), rig.Cell(5, "Length"));
            Assert.Equal(N(25), rig.Table.Rows.Single(r => r.SheetRow == 5)["Length"]);
            Assert.True(rig.Service.Current.Version > before);
            ModelChange change = Assert.Single(rig.Changes);
            Assert.Equal(ChangeOrigin.Window, change.Origin);
            Assert.Equal(new[] { "items" }, change.Tables);
            Assert.Empty(change.Rekeyed);
        }

        [Fact]
        public void A_read_only_workbook_refuses_every_batch_and_writes_nothing()
        {
            Rig rig = Three();
            rig.Service.ReadOnly = true;

            EditTicket ticket = rig.Service.Submit(new EditBatch("x").Set("items", rig.At(4), "Length", N(1)));

            Assert.Equal(EditStatus.Refused, ticket.Status);
            Assert.Equal(EditRefusal.ReadOnly, ticket.Refusal);
            Assert.Equal(0, rig.Store.Calls);
            Assert.Empty(rig.Service.Pending);
        }

        [Fact]
        public void A_value_that_breaks_its_rule_is_refused_with_the_read_paths_problem()
        {
            Rig rig = Three();

            EditTicket ticket = rig.Service.Submit(new EditBatch("x").Set("items", rig.At(4), "Length", T("long")));

            Assert.Equal(EditRefusal.InvalidValue, ticket.Refusal);
            TableProblem problem = Assert.Single(ticket.Problems);
            Assert.Equal(TableRuleIds.WrongType, problem.RuleId);
            Assert.Equal(4, problem.SheetRow);
            Assert.Equal(0, rig.Store.Calls);
        }

        [Fact]
        public void Blanking_a_key_or_a_required_value_is_refused()
        {
            Rig rig = Three();

            Assert.Equal(EditRefusal.InvalidValue, rig.Service.Submit(new EditBatch("x").Set("items", rig.At(4), "No", CellValue.Empty)).Refusal);
            Assert.Equal(EditRefusal.InvalidValue, rig.Service.Submit(new EditBatch("x").Set("items", rig.At(4), "Name", T(" "))).Refusal);
            Assert.Equal(0, rig.Store.Calls);
        }

        [Fact]
        public void An_inserted_row_may_start_blank_but_not_wrong()
        {
            Rig rig = Three();

            EditTicket blank = rig.Service.Submit(new EditBatch("New").InsertRow("items", 3, new Dictionary<string, CellValue>()));
            EditTicket wrong = rig.Service.Submit(new EditBatch("New").InsertRow("items", 0,
                new Dictionary<string, CellValue> { { "No", T("seven") } }));

            Assert.Equal(EditStatus.Written, blank.Status);
            Assert.Equal(4, rig.Table.BodyRowCount);
            Assert.Equal(EditRefusal.InvalidValue, wrong.Refusal);
        }

        [Fact]
        public void One_batch_may_renumber_keys_and_names_every_rekey()
        {
            Rig rig = Three();

            // Insert a new 2 before the old 2, which becomes 3, and 3 becomes 4 (#137 lane call 1).
            EditTicket ticket = rig.Service.Submit(new EditBatch("Insert zone")
                .Set("items", rig.At(5), "No", N(3))
                .Set("items", rig.At(6), "No", N(4))
                .InsertRow("items", 1, new Dictionary<string, CellValue> { { "No", N(2) }, { "Name", T("new") } }));

            Assert.Equal(EditStatus.Written, ticket.Status);
            Assert.Equal(new[] { "1", "2", "3", "4" }, rig.Table.Rows.Select(r => r.Key));
            Assert.Equal("new", rig.Table.Rows[1]["Name"].Text);
            ModelChange change = Assert.Single(rig.Changes);
            Assert.Equal(new[] { ("2", "3", 6), ("3", "4", 7) },
                         change.Rekeyed.Select(k => (k.OldKey, k.NewKey, k.SheetRow)).OrderBy(k => k.Item1));
        }

        [Fact]
        public void A_key_another_row_would_hold_after_the_batch_is_refused()
        {
            Rig rig = Three();

            EditTicket set = rig.Service.Submit(new EditBatch("x").Set("items", rig.At(4), "No", N(2)));
            EditTicket insert = rig.Service.Submit(new EditBatch("x").InsertRow("items", 0,
                new Dictionary<string, CellValue> { { "No", N(3) } }));
            EditTicket freed = rig.Service.Submit(new EditBatch("x").DeleteRow("items", rig.At(5)).Set("items", rig.At(4), "No", N(2)));

            Assert.Equal(EditRefusal.DuplicateKey, set.Refusal);
            Assert.Equal(TableRuleIds.DuplicateKey, Assert.Single(set.Problems).RuleId);
            Assert.Equal(EditRefusal.DuplicateKey, insert.Refusal);
            Assert.Equal(EditStatus.Written, freed.Status);
            Assert.Equal(new[] { "2", "3" }, rig.Table.Rows.Select(r => r.Key));
        }

        [Fact]
        public void Rows_sharing_a_key_are_told_apart_by_sheet_row()
        {
            Rig rig = new Rig(Row(1, "a", 10), Row(1, "b", 20), Row(2, "c", 30));

            EditTicket ticket = rig.Service.Submit(new EditBatch("Fix").Set("items", new RowRef("1", 5), "No", N(9)));

            Assert.Equal(EditStatus.Written, ticket.Status);
            Assert.Equal(N(1), rig.Cell(4, "No"));
            Assert.Equal(N(9), rig.Cell(5, "No"));
        }

        [Fact]
        public void A_busy_Excel_makes_the_batch_wait_until_retried()
        {
            Rig rig = Three();
            rig.Store.FailNext(WriteOutcome.Busy);

            EditTicket ticket = rig.Service.Submit(new EditBatch("x").Set("items", rig.At(4), "Length", N(11)));

            Assert.Equal(EditStatus.Waiting, ticket.Status);
            Assert.Equal(WaitReason.Busy, ticket.WaitingFor);
            PendingEdit pending = Assert.Single(rig.Service.Pending);
            Assert.Equal(N(11), Assert.Single(pending.Sets).Value);
            Assert.Equal(N(10), rig.Cell(4, "Length"));
            Assert.Empty(rig.Changes);

            Assert.Equal(0, rig.Service.RetryPending());

            Assert.Equal(N(11), rig.Cell(4, "Length"));
            Assert.Equal(EditStatus.Written, Assert.Single(rig.Ended).Status);
            Assert.Empty(rig.Service.Pending);
        }

        [Fact]
        public void A_locked_cell_waits_as_locked()
        {
            Rig rig = Three();
            rig.Store.FailNext(WriteOutcome.Locked);

            EditTicket ticket = rig.Service.Submit(new EditBatch("x").Set("items", rig.At(4), "Length", N(11)));

            Assert.Equal(WaitReason.Locked, ticket.WaitingFor);
            Assert.Equal(WaitReason.Locked, Assert.Single(rig.Service.Pending).WaitingFor);
        }

        [Fact]
        public void A_later_batch_waits_behind_an_earlier_one_and_both_keep_their_order()
        {
            Rig rig = Three();
            rig.Store.FailNext(WriteOutcome.Busy, 2);

            EditTicket first = rig.Service.Submit(new EditBatch("1").Set("items", rig.At(4), "Length", N(11)));
            EditTicket second = rig.Service.Submit(new EditBatch("2").Set("items", rig.At(5), "Length", N(22)));

            Assert.Equal(WaitReason.Busy, first.WaitingFor);
            Assert.Equal(WaitReason.Queued, second.WaitingFor);
            Assert.Equal(new[] { WaitReason.Busy, WaitReason.Queued }, rig.Service.Pending.Select(p => p.WaitingFor));

            Assert.Equal(0, rig.Service.RetryPending());
            Assert.Equal(new[] { "1", "2" }, rig.Ended.Select(t => t.Batch.Description));
            Assert.Equal(N(22), rig.Cell(5, "Length"));
        }

        [Fact]
        public void The_next_submit_tries_the_waiting_batch_first()
        {
            Rig rig = Three();
            rig.Store.FailNext(WriteOutcome.Busy);
            rig.Service.Submit(new EditBatch("1").Set("items", rig.At(4), "Length", N(11)));

            EditTicket second = rig.Service.Submit(new EditBatch("2").Set("items", rig.At(5), "Length", N(22)));

            Assert.Equal(EditStatus.Written, second.Status);
            Assert.Equal("1", Assert.Single(rig.Ended).Batch.Description);
            Assert.Equal(N(11), rig.Cell(4, "Length"));
        }

        [Fact]
        public void A_newer_set_of_a_waiting_cell_replaces_it()
        {
            Rig rig = Three();
            rig.Store.FailNext(WriteOutcome.Busy, 2);
            rig.Service.Submit(new EditBatch("1").Set("items", rig.At(4), "Length", N(11)));

            EditTicket second = rig.Service.Submit(new EditBatch("2").Set("items", rig.At(4), "Length", N(12)));

            Assert.Equal(WaitReason.Busy, second.WaitingFor);
            Assert.Equal("2", Assert.Single(rig.Service.Pending).Batch.Description);
            rig.Service.RetryPending();
            Assert.Equal(N(12), rig.Cell(4, "Length"));
        }

        [Fact]
        public void A_waiting_batch_follows_a_key_an_earlier_batch_changed()
        {
            Rig rig = Three();
            rig.Store.FailNext(WriteOutcome.Busy, 2);
            RowRef two = rig.At(5);
            rig.Service.Submit(new EditBatch("Renumber").Set("items", rig.At(6), "No", N(4)).Set("items", two, "No", N(3)));

            rig.Service.Submit(new EditBatch("Length").Set("items", two, "Length", N(99)));
            Assert.Equal(0, rig.Service.RetryPending());

            Assert.Equal(N(3), rig.Cell(5, "No"));
            Assert.Equal(N(99), rig.Cell(5, "Length"));
            Assert.All(rig.Ended, t => Assert.Equal(EditStatus.Written, t.Status));
        }

        [Fact]
        public void A_cell_changed_by_hand_is_never_overwritten()
        {
            Rig rig = Three();
            RowRef row = rig.At(4);
            rig.Store.SetCell("items", 4, "Length", N(15));

            EditTicket ticket = rig.Service.Submit(new EditBatch("x").Set("items", row, "Length", N(11)));

            Assert.Equal(EditRefusal.Conflict, ticket.Refusal);
            Assert.False(ticket.PartlyWritten);
            Assert.Equal(N(15), rig.Cell(4, "Length"));
            Assert.Equal(N(15), rig.Table.Rows.Single(r => r.SheetRow == 4)["Length"]);
            Assert.Equal(ChangeOrigin.Reload, Assert.Single(rig.Changes).Origin);
        }

        [Fact]
        public void A_sorted_row_is_found_by_its_key_and_written_once_read_again()
        {
            Rig rig = Three();
            RowRef one = rig.At(4);
            rig.Store.MoveRow("items", 4, 6);

            EditTicket ticket = rig.Service.Submit(new EditBatch("x").Set("items", one, "Length", N(11)));

            Assert.Equal(EditStatus.Written, ticket.Status);
            Assert.Equal(N(11), rig.Cell(6, "Length"));
            Assert.Equal(N(20), rig.Cell(4, "Length"));
        }

        [Fact]
        public void A_table_gone_or_a_failure_refuses_the_batch()
        {
            Rig rig = Three();
            rig.Store.FailNext(WriteOutcome.Failed);
            EditTicket failed = rig.Service.Submit(new EditBatch("x").Set("items", rig.At(4), "Length", N(11)));
            rig.Store.Remove("items");
            EditTicket missing = rig.Service.Submit(new EditBatch("x").Set("items", rig.At(4), "Length", N(11)));

            Assert.Equal(EditRefusal.Failed, failed.Refusal);
            Assert.Equal(EditRefusal.Missing, missing.Refusal);
            Assert.False(rig.Service.Current.Tables.ContainsKey("items"));
            Assert.Empty(rig.Service.Pending);
        }

        [Fact]
        public void A_batch_refused_after_one_table_was_written_says_so()
        {
            Rig rig = Three();
            RowRef part = new RowRef("P1", 2);
            rig.Store.Remove("parts");

            EditTicket ticket = rig.Service.Submit(new EditBatch("x").Set("items", rig.At(4), "Length", N(11)).Set("parts", part, "Part", T("P2")));

            Assert.Equal(EditRefusal.Missing, ticket.Refusal);
            Assert.True(ticket.PartlyWritten);
            Assert.Equal(N(11), rig.Cell(4, "Length"));
        }

        [Fact]
        public void Inserts_count_positions_before_the_batchs_deletes()
        {
            Rig rig = Three();

            EditTicket ticket = rig.Service.Submit(new EditBatch("x")
                .DeleteRow("items", rig.At(4))
                .InsertRow("items", 2, new Dictionary<string, CellValue> { { "No", N(7) } })
                .InsertRow("items", 3, new Dictionary<string, CellValue> { { "No", N(8) } })
                .InsertRow("items", 0, new Dictionary<string, CellValue> { { "No", N(6) } }));

            Assert.Equal(EditStatus.Written, ticket.Status);
            Assert.Equal(new[] { "6", "2", "7", "3", "8" }, rig.Table.Rows.Select(r => r.Key));
        }

        [Fact]
        public void A_position_past_the_body_is_a_conflict()
        {
            Rig rig = Three();

            EditTicket ticket = rig.Service.Submit(new EditBatch("x").InsertRow("items", 4, new Dictionary<string, CellValue>()));

            Assert.Equal(EditRefusal.Conflict, ticket.Refusal);
            Assert.Equal(0, rig.Store.Calls);
        }

        [Fact]
        public void A_handler_may_submit_again()
        {
            Rig rig = Three();
            EditTicket inner = null;
            bool entered = false;
            rig.Service.ModelChanged += (s, e) =>
            {
                if (entered) return;
                entered = true;
                inner = rig.Service.Submit(new EditBatch("inner").Set("items", rig.At(5), "Length", N(21)));
            };

            rig.Service.Submit(new EditBatch("outer").Set("items", rig.At(4), "Length", N(11)));

            Assert.Equal(EditStatus.Written, inner.Status);
            Assert.Equal(N(21), rig.Cell(5, "Length"));
        }

        [Fact]
        public void Unknown_names_are_the_modules_mistake()
        {
            Rig rig = Three();

            Assert.Throws<ArgumentException>(() => rig.Service.Submit(new EditBatch("x").Set("nope", rig.At(4), "Length", N(1))));
            Assert.Throws<ArgumentException>(() => rig.Service.Submit(new EditBatch("x").Set("items", rig.At(4), "Width", N(1))));
            Assert.Throws<ArgumentException>(() => rig.Service.Submit(new EditBatch("x").InsertRow("items", 0,
                new Dictionary<string, CellValue> { { "Width", N(1) } })));
        }

        [Fact]
        public void Discarded_and_read_only_waiting_batches_end()
        {
            Rig rig = Three();
            rig.Store.FailNext(WriteOutcome.Busy, 3);
            rig.Service.Submit(new EditBatch("1").Set("items", rig.At(4), "Length", N(11)));
            rig.Service.DiscardPending();
            Assert.Empty(rig.Service.Pending);

            rig.Service.Submit(new EditBatch("2").Set("items", rig.At(4), "Length", N(12)));
            rig.Service.ReadOnly = true;
            Assert.Equal(0, rig.Service.RetryPending());
            Assert.Equal(EditRefusal.ReadOnly, Assert.Single(rig.Ended).Refusal);
            Assert.Equal(N(10), rig.Cell(4, "Length"));
        }

        [Fact]
        public void A_batch_merges_two_sets_of_one_cell_and_refuses_a_set_on_a_deleted_row()
        {
            var row = new RowRef("1", 4);
            EditBatch batch = new EditBatch("x").Set("items", row, "Length", N(1)).Set("items", row, " length ", N(2));

            Assert.Equal(N(2), Assert.Single(batch.Sets).Value);
            Assert.Throws<InvalidOperationException>(() => batch.DeleteRow("items", row));
            Assert.Throws<InvalidOperationException>(() => new EditBatch("y").DeleteRow("items", row).Set("items", row, "Length", N(1)));
        }

        [Theory]
        [InlineData(unchecked((int)0x800A03EC), false, WriteOutcome.Busy)]
        [InlineData(unchecked((int)0x800A03EC), true, WriteOutcome.Locked)]
        [InlineData(unchecked((int)0x800AC472), false, WriteOutcome.Busy)]
        [InlineData(unchecked((int)0x800AC472), true, WriteOutcome.Busy)]
        [InlineData(unchecked((int)0x80010001), false, WriteOutcome.Busy)]
        [InlineData(unchecked((int)0x8001010A), false, WriteOutcome.Busy)]
        [InlineData(unchecked((int)0x80004005), false, WriteOutcome.Failed)]
        public void Excels_refusals_map_to_outcomes(int hresult, bool lockedCell, WriteOutcome expected)
        {
            Assert.Equal(expected, ExcelRefusals.OutcomeOf(hresult, lockedCell));
        }
    }
}
