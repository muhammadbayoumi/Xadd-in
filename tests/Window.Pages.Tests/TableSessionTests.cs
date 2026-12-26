using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.window;
using mbi.window.pages;
using Platform.Tests.Editing;
using Xunit;

namespace Window.Pages.Tests
{
    /// <summary>
    /// One open table of a window (#2101), over the edit service and a project in memory. A pile's table: Pile is the key, Length
    /// shows one decimal, Cover shows 75 while it is blank, and Double is worked out from Length.
    /// </summary>
    public class TableSessionTests
    {
        private const string Pile = "Pile", Length = "Length", Cover = "Cover", Double = "Double", Caps = "caps", Piles = "piles";

        private static readonly TableSchema Schema = new TableSchema(Piles, "Piles", new[] { Pile }, new[]
        {
            new ColumnSpec(Pile, ColumnType.Text, true),
            new ColumnSpec(Length, ColumnType.Number, false, numberFormat: "0.0"),
            new ColumnSpec(Cover, ColumnType.Number, false),
        }, new TableSheetLayout("Piles"));

        private static readonly TableSchema CapsSchema = new TableSchema(Caps, "Caps", new[] { "Cap" }, new[]
        {
            new ColumnSpec("Cap", ColumnType.Text, true),
            new ColumnSpec("Depth", ColumnType.Number, false),
        }, new TableSheetLayout("Caps"));

        private static readonly NumberFormatInfo English = new NumberFormatInfo { NumberDecimalSeparator = ".", NumberGroupSeparator = "," };

        private static CellValue N(double number) => CellValue.FromNumber(number);
        private static CellValue T(string text) => CellValue.FromText(text);

        private sealed class NoHash : IContentHasher
        {
            public string Sha256Hex(string text) => text.Length.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>A project that can be written and, while it is asked so, not read: Excel is busy again right after a write.</summary>
        private sealed class ShyStore : ITableStore
        {
            private readonly ITableStore _inner;
            public bool Unread;
            public string UnreadTable;
            public Action AfterWrite = () => { };

            public ShyStore(ITableStore inner) => _inner = inner;

            public ReadResult Read(TableSchema schema) => Unread || schema.TableId == UnreadTable ? ReadResult.Fail(WriteOutcome.Busy, "Not now.") : _inner.Read(schema);
            public WriteResult Write(TableSchema schema, IReadOnlyList<CellWrite> writes)
            {
                WriteResult result = _inner.Write(schema, writes);
                AfterWrite();
                return result;
            }

            public WriteResult InsertRows(TableSchema schema, int position, IReadOnlyList<IReadOnlyDictionary<string, CellValue>> rows) => _inner.InsertRows(schema, position, rows);
            public WriteResult DeleteRows(TableSchema schema, IReadOnlyList<RowRef> rows) => _inner.DeleteRows(schema, rows);
        }

        /// <summary>A window with one open table, and all it was told, in order.</summary>
        private sealed class Desk
        {
            public readonly GateStore Store = new GateStore(new InMemoryTableStore(new NoHash()));
            public readonly ShyStore Shy;
            public readonly EditService Edits;
            public readonly EditNumbers Numbers = new EditNumbers();
            public readonly TableSession Session;
            public readonly List<TableAnswer> Told = new List<TableAnswer>();

            public Desk(Func<TablePart, TablePart> more = null, params CellValue[][] rows)
            {
                if (rows.Length == 0) rows = new[] { new[] { T("P1"), N(11), CellValue.Empty }, new[] { T("P2"), N(12), CellValue.Empty } };
                Store.Inner.Add(Piles, "Piles", 1, new[] { Pile, Length, Cover }, rows);
                Store.Inner.Add(Caps, "Caps", 1, new[] { "Cap", "Depth" }, new[] { new[] { T("C1"), N(3) } });
                Shy = new ShyStore(Store);
                Edits = new EditService(new[] { Schema, CapsSchema }, Shy, new NoHash());
                Edits.Reload();
                TablePart part = new TablePart(Schema)
                    .WithDerived(new[] { new DerivedColumn(Double, Length, Doubled, "0.##", description: "Twice the length.", numeric: true) })
                    .WithFallbacks(new[] { new BlankFallback(Cover, row => N(75), "The usual cover.") });
                Session = new TableSession(Edits, more == null ? part : more(part), Numbers, English);
                Session.Answered += (sender, answer) => Told.Add(answer);
            }

            private static IReadOnlyList<CellValue> Doubled(IReadOnlyList<TableEditorRow> rows) =>
                rows.Select(row => row[Length].Kind == CellKind.Number ? N(row[Length].Number * 2) : CellValue.Empty).ToList();

            public int Writes => Store.Inner.Calls;

            /// <summary>Types, and gives what the window was told meanwhile.</summary>
            public string[] Type(int number, int row, string header, string text) => During(() => Session.Type(number, row, header, text));

            public string[] During(Action what)
            {
                int before = Told.Count;
                what();
                return Told.Skip(before).Select(Said).ToArray();
            }

            public string Cell(int row, string header) => Said(Session.CellsOf(row).Single(cell => cell.Header == header));

            public CellValue Held(string header, int row = 0) => Edits.Current.Tables[Piles].Rows[row][header];
        }

        private static string Said(ShownCell cell) =>
            cell.Row + "." + cell.Header + "=" + cell.Text + (cell.Opens == cell.Text ? "" : "<" + cell.Opens + ">") +
            (cell.State == CellState.Written ? "" : " " + cell.State) + (cell.Reason == null ? "" : " [" + cell.Reason + "] beside " + cell.Held);

        // "4 Waiting: 1.Length=12.0<12> Waiting; 1.Double=24", with the rows' ids where they changed.
        private static string Said(TableAnswer answer) =>
            (answer.Number.HasValue ? answer.Number + " " + answer.Became : "read") + (answer.Reason == null ? "" : " [" + answer.Reason + "]") + ": " +
            string.Join("; ", answer.Cells.Select(Said)) + (answer.Order == null ? "" : " rows " + string.Join(",", answer.Order));

        private const string NotNumber = "'Length' needs a number, not the text '12,5'.";
        private const string Gone = "This row was deleted, so the value was not saved.", Worked = "This column is worked out, so nothing can be typed in it.";

        [Fact]
        public void A_table_opens_with_its_rows_columns_and_cells()
        {
            var desk = new Desk();

            Assert.Equal(new[] { 1, 2 }, desk.Session.Rows);
            Assert.Equal(new[] { Pile, Length, Double, Cover }, desk.Session.Headers);
            Assert.Equal(new[] { "1.Pile=P1", "1.Length=11.0<11>", "1.Double=22", "1.Cover=75<>" }, desk.Session.CellsOf(1).Select(Said));
            Assert.Same(Schema, desk.Session.Part.Schema);
            Assert.Empty(desk.Told);
            Assert.Empty(desk.Session.CellsOf(3));
        }

        [Fact]
        public void A_typed_value_is_one_step_and_the_answer_has_what_follows_from_it()
        {
            var desk = new Desk();

            Assert.Equal(new[] { "1 Written: 1.Length=20.3<20.26>; 1.Double=40.52" }, desk.Type(1, 1, Length, "20.26"));
            Assert.Equal((1, "Edit Length", N(20.26)), (desk.Writes, desk.Edits.UndoDescription, desk.Held(Length)));

            // The same again: answered with that one cell, and nothing is written.
            Assert.Equal(new[] { "2 Written: 1.Length=20.3<20.26>" }, desk.Type(2, 1, Length, "20.26"));
            Assert.Equal((1, 2), (desk.Writes, desk.Numbers.Highest));
            // Typed in another form it is the same number, and the page hears how it reads.
            Assert.Equal(new[] { "3 Written: 1.Length=20.3<20.26>" }, desk.Type(3, 1, " length ", "20.260"));
            Assert.Equal(1, desk.Writes);
        }

        [Fact]
        public void A_refused_text_stays_until_another_one_is_typed()
        {
            var desk = new Desk();
            string refused = "1.Length=12,5 Refused [" + NotNumber + "] beside 11";

            Assert.Equal(new[] { "1 Refused [" + NotNumber + "]: " + refused }, desk.Type(1, 1, Length, "12,5"));
            Assert.Equal("1.Double=22", desk.Cell(1, Double));
            // Sent again it is tried again, and refused again: opening the cell and leaving it does not clear the mark.
            Assert.Equal(new[] { "2 Refused [" + NotNumber + "]: " + refused }, desk.Type(2, 1, Length, "12,5"));
            Assert.Equal(0, desk.Writes);

            // Excel's user types 99 there: the text stays, and what stands beside it is new.
            desk.Store.Inner.SetCell(Piles, 2, Length, N(99));
            Assert.Equal(new[] { "read: 1.Length=12,5 Refused [" + NotNumber + "] beside 99; 1.Double=198" }, desk.During(desk.Edits.Reload));

            // The project's own value typed back: no write, and the refusal goes.
            Assert.Equal(new[] { "3 Written: 1.Length=99.0<99>" }, desk.Type(3, 1, Length, "99"));
            Assert.Equal(0, desk.Writes);
        }

        [Fact]
        public void A_key_can_be_refused_changed_and_not_emptied()
        {
            var desk = new Desk();

            string twice = Assert.Single(desk.Type(1, 1, Pile, "P2"));
            Assert.StartsWith("1 Refused [", twice);
            Assert.EndsWith("] beside P1", twice);
            Assert.Contains(": 1.Pile=P2 Refused [", twice);

            Assert.Equal(new[] { "2 Written: 1.Pile=P9" }, desk.Type(2, 1, Pile, "P9"));
            Assert.Equal(new[] { 1, 2 }, desk.Session.Rows);

            Assert.Equal(new[] { "3 Refused ['Pile' is empty, so the row has no key.]: 1.Pile= Refused ['Pile' is empty, so the row has no key.] beside P9" }, desk.Type(3, 1, Pile, ""));
            // The row that was renamed is still the row that is written to.
            Assert.Equal(new[] { "4 Written: 1.Length=5.0<5>; 1.Double=10" }, desk.Type(4, 1, Length, "5"));
            Assert.Equal((T("P9"), N(5)), (desk.Held(Pile), desk.Held(Length)));
        }

        [Fact]
        public void A_page_s_own_words_say_why()
        {
            var desk = new Desk(part => part.WithRefusalWords((ticket, table) => "There is another " + ticket.Batch.Sets.Single().Value + "."));

            Assert.Equal(new[] { "1 Refused [There is another P2.]: 1.Pile=P2 Refused [There is another P2.] beside P1" }, desk.Type(1, 1, Pile, "P2"));
        }

        [Fact]
        public void An_edit_that_waits_is_answered_twice()
        {
            var desk = new Desk();
            desk.Store.Inner.FailNext(WriteOutcome.Busy, 3);

            Assert.Equal(new[] { "4 Waiting: 1.Length=12.0<12> Waiting; 1.Double=24" }, desk.Type(4, 1, Length, "12"));
            Assert.Equal(new[] { "5 Refused ['Length' needs a number, not the text 'x'.]: 2.Length=x Refused ['Length' needs a number, not the text 'x'.] beside 12" }, desk.Type(5, 2, Length, "x"));
            Assert.Equal(5, desk.Session.HighestEdit);

            // As after a restart: the whole table is read, and the late answer still comes.
            Assert.Equal("1.Length=12.0<12> Waiting", desk.Cell(1, Length));
            while (desk.Edits.Pending.Count > 0 && desk.Told.Count < 3) desk.Edits.RetryPending();
            Assert.Equal("4 Written: 1.Length=12.0<12>", Said(desk.Told.Last()));
            Assert.Equal(N(12), desk.Held(Length));
            Assert.Equal(3, desk.Told.Count);
            Assert.Equal(new[] { "6 Written: 2.Length=13.0<13>; 2.Double=26" }, desk.Type(6, 2, Length, "13"));
        }

        [Fact]
        public void A_cell_belongs_to_its_newest_edit()
        {
            var desk = new Desk();
            desk.Store.Inner.FailNext(WriteOutcome.Busy);
            desk.Type(4, 1, Length, "12");
            const string words = "'Length' needs a number, not the text 'abc'.";

            // The value beside a refused text is the one the cell goes back to: here the one that waits.
            Assert.Equal(new[] { "5 Refused [" + words + "]: 1.Length=abc Refused [" + words + "] beside 12" }, desk.Type(5, 1, Length, "abc"));
            Assert.Equal("1.Double=24", desk.Cell(1, Double));

            // The older edit ends late: it is answered, and the cell stays the newer one's.
            Assert.Equal(new[] { "4 Written: 1.Length=abc Refused [" + words + "] beside 12" }, desk.During(() => desk.Edits.RetryPending()));
            Assert.Equal(N(12), desk.Held(Length));

            // The value that was written, typed back: the refusal goes with no write.
            int writes = desk.Writes;
            Assert.Equal(new[] { "6 Written: 1.Length=12.0<12>" }, desk.Type(6, 1, Length, "12"));
            Assert.Equal(writes, desk.Writes);
        }

        [Fact]
        public void An_older_edit_refused_late_leaves_the_newer_text()
        {
            var desk = new Desk();
            desk.Store.Inner.FailNext(WriteOutcome.Busy);
            desk.Type(4, 1, Length, "20");
            desk.Type(5, 1, Length, "abc");
            desk.Store.Inner.SetCell(Piles, 2, Length, N(99));

            string last = desk.During(() => desk.Edits.RetryPending()).Last();

            Assert.StartsWith("4 Refused [", last);
            Assert.Contains(": 1.Length=abc Refused ['Length' needs a number, not the text 'abc'.] beside 99", last);
        }

        [Fact]
        public void A_value_that_was_taken_over_was_never_the_project_s()
        {
            var desk = new Desk();
            desk.Store.Inner.FailNext(WriteOutcome.Busy, 2);
            desk.Type(1, 2, Length, "5");
            desk.Type(2, 1, Length, "12");
            // The first of the queue is written now, and the table cannot be read back after it.
            desk.Shy.AfterWrite = () => desk.Shy.Unread = true;

            string[] told = desk.Type(3, 1, Length, "13");

            Assert.Contains(told, t => t.StartsWith("2 Written"));
            Assert.StartsWith("3 Waiting", told.Last());

            Assert.Equal("2.Length=5.0<5>", desk.Cell(2, Length));

            desk.Shy.Unread = false;
            desk.Store.ThrowNext = true;
            string last = desk.During(() => Assert.Throws<InvalidOperationException>(() => desk.Edits.RetryPending())).Last();
            Assert.Contains("1.Length=13 Refused [The change could not be saved.] beside 11", last);
        }

        [Fact]
        public void An_edit_taken_over_by_a_newer_one_ends_before_it()
        {
            var desk = new Desk();
            desk.Store.Inner.FailNext(WriteOutcome.Busy);
            desk.Type(4, 1, Length, "12");

            string[] told = desk.Type(5, 1, Length, "13");

            Assert.Equal(new[] { "4 Written: 1.Length=13.0<13> Waiting; 1.Double=26", "5 Written: 1.Length=13.0<13>" }, told);
            Assert.Equal(N(13), desk.Held(Length));
        }

        [Fact]
        public void The_value_that_waits_typed_again_waits_with_it()
        {
            var desk = new Desk();
            desk.Store.Inner.FailNext(WriteOutcome.Busy);
            desk.Type(1, 1, Length, "12");

            Assert.Equal(new[] { "2 Waiting: 1.Length=12.0<12> Waiting" }, desk.Type(2, 1, Length, "12"));
            Assert.Equal(new[] { "1 Written: 1.Length=12.0<12>", "2 Written: 1.Length=12.0<12>" }, desk.During(() => desk.Edits.RetryPending()));
        }

        [Fact]
        public void A_wait_that_ends_refused_gives_the_project_s_value_back()
        {
            var desk = new Desk();
            desk.Store.Inner.FailNext(WriteOutcome.Busy);
            desk.Type(1, 1, Length, "20");
            desk.Store.Inner.SetCell(Piles, 2, Length, N(99));

            string[] told = desk.During(() => desk.Edits.RetryPending());

            // One last answer, and in it what follows from the project's value.
            string last = Assert.Single(told, t => !t.StartsWith("read"));
            Assert.StartsWith("1 Refused [", last);
            Assert.Contains("1.Length=20 Refused [", last);
            Assert.EndsWith("] beside 99; 1.Double=198", last);
        }

        [Fact]
        public void A_store_that_changed_behind_the_window_refuses_once_and_then_takes_it()
        {
            var desk = new Desk();
            desk.Store.Inner.SetCell(Piles, 2, Length, N(99));

            string answer = Assert.Single(desk.Type(1, 1, Length, "20"));
            Assert.StartsWith("1 Refused [", answer);
            Assert.Contains("1.Length=20 Refused [", answer);
            Assert.Contains("] beside 99", answer);
            Assert.Contains("1.Double=198", answer);

            Assert.Equal(new[] { "2 Written: 1.Length=20.0<20>; 1.Double=40" }, desk.Type(2, 1, Length, "20"));
            Assert.Equal(N(20), desk.Held(Length));
        }

        [Fact]
        public void A_row_that_is_gone_takes_no_value_and_its_id_is_not_used_again()
        {
            var desk = new Desk();
            var delete = new EditBatch("Delete row");
            delete.DeleteRow(Piles, new RowRef("P1", 2));

            Assert.Equal(new[] { "read:  rows 2" }, desk.During(() => desk.Edits.Submit(delete)));
            Assert.Equal(new[] { "1 Refused [" + Gone + "]: " }, desk.Type(1, 1, Length, "5"));
            Assert.Empty(desk.Session.CellsOf(1));

            var insert = new EditBatch("Add row");
            insert.InsertRow(Piles, 1, new Dictionary<string, CellValue> { [Pile] = T("P3"), [Length] = N(7) });
            // A row that comes brings all its cells.
            Assert.Equal(new[] { "read: 3.Pile=P3; 3.Length=7.0<7>; 3.Double=14; 3.Cover=75<> rows 2,3" }, desk.During(() => desk.Edits.Submit(insert)));
        }

        [Fact]
        public void An_edit_that_waits_ends_also_when_its_row_is_gone()
        {
            var desk = new Desk();
            desk.Store.Inner.FailNext(WriteOutcome.Busy);
            desk.Type(1, 1, Length, "12");
            desk.Store.Inner.Remove(Piles);

            string[] told = desk.During(() => { desk.Edits.Reload(); desk.Edits.RetryPending(); });

            Assert.Equal("read:  rows ", told[0]);
            Assert.StartsWith("1 Refused [", told.Last());
            Assert.EndsWith("]: ", told.Last());
            Assert.Empty(desk.Session.Rows);
        }

        [Fact]
        public void A_store_that_throws_is_answered_and_the_exception_goes_on()
        {
            var desk = new Desk();
            desk.Store.ThrowNext = true;

            string[] told = desk.During(() => Assert.Throws<InvalidOperationException>(() => desk.Session.Type(1, 1, Length, "20")));

            Assert.Equal(new[] { "1 Refused [The change could not be saved.]: 1.Length=20 Refused [The change could not be saved.] beside 11" }, told);
            Assert.Equal("1.Double=22", desk.Cell(1, Double));
            Assert.Equal(new[] { "2 Written: 1.Length=20.0<20>; 1.Double=40" }, desk.Type(2, 1, Length, "20"));
        }

        [Fact]
        public void A_store_that_throws_over_a_wait_leaves_the_project_s_value()
        {
            var desk = new Desk();
            desk.Store.Inner.FailNext(WriteOutcome.Busy);
            desk.Type(1, 1, Length, "12");
            desk.Store.ThrowNext = true;

            string[] told = desk.During(() => Assert.Throws<InvalidOperationException>(() => desk.Session.Type(2, 1, Length, "13")));

            // The older one was taken over, so nothing of it is left to write.
            Assert.Equal(2, told.Length);
            Assert.StartsWith("1 Written: ", told[0]);
            Assert.Equal("2 Refused [The change could not be saved.]: 1.Length=13 Refused [The change could not be saved.] beside 11; 1.Double=22", told[1]);
            Assert.Equal(N(11), desk.Held(Length));
        }

        [Fact]
        public void A_value_that_was_written_and_not_read_back_stays()
        {
            var desk = new Desk();
            desk.Shy.Unread = true;

            Assert.Equal(new[] { "1 Written: 1.Length=20.0<20>; 1.Double=40" }, desk.Type(1, 1, Length, "20"));

            desk.Shy.Unread = false;
            Assert.Empty(desk.During(desk.Edits.Reload));
            Assert.Equal(("1.Length=20.0<20>", N(20)), (desk.Cell(1, Length), desk.Held(Length)));
        }

        [Theory]
        [InlineData(11, "1.Length=11.0<11>")]
        [InlineData(21, "1.Length=21.0<21>; 1.Double=42")]
        public void What_was_read_after_a_write_wins(double kept, string shown)
        {
            // 11 is what the cell held before: that says nothing of whether a read came.
            var desk = new Desk();
            desk.Shy.AfterWrite = () => desk.Store.Inner.SetCell(Piles, 2, Length, N(kept));

            Assert.Equal(new[] { "1 Written: " + shown }, desk.Type(1, 1, Length, "20"));
        }

        [Fact]
        public void A_value_written_and_not_read_back_stays_when_another_table_is_read()
        {
            var desk = new Desk();
            desk.Shy.Unread = true;
            desk.Type(1, 1, Length, "20");

            var caps = new EditBatch("Edit Depth");
            caps.Set(Caps, new RowRef("C1", 2), "Depth", N(8));
            desk.Shy.Unread = false;
            desk.Shy.UnreadTable = Piles;

            Assert.Empty(desk.During(() => desk.Edits.Submit(caps)));
            Assert.Equal(("1.Length=20.0<20>", "1.Double=40"), (desk.Cell(1, Length), desk.Cell(1, Double)));
        }

        [Fact]
        public void A_rename_told_after_another_change_keeps_its_row()
        {
            var desk = new Desk();
            desk.Type(1, 1, Length, "abc");
            // Excel's user changed both tables. The next step finds that, and then writes the name: the service tells the first
            // before the second, and holds the tables as they are after both.
            desk.Store.Inner.SetCell(Caps, 2, "Depth", N(8));
            desk.Store.Inner.SetCell(Piles, 3, Length, N(5));
            desk.Edits.MarkChanged(ChangeOrigin.Manual, Caps);
            desk.Edits.MarkChanged(ChangeOrigin.Manual, Piles);

            string told = Assert.Single(desk.Type(2, 1, Pile, "P9"));

            Assert.StartsWith("2 Written: 1.Pile=P9", told);
            Assert.Equal(new[] { 1, 2 }, desk.Session.Rows);
            Assert.StartsWith("1.Length=abc Refused [", desk.Cell(1, Length));
        }

        [Fact]
        public void A_rename_that_waited_finds_its_row_though_two_share_the_name_and_moved()
        {
            var desk = new Desk(null, new[] { T("P1"), N(11), CellValue.Empty }, new[] { T("P1"), N(12), CellValue.Empty });
            desk.Store.Inner.FailNext(WriteOutcome.Busy);
            desk.Type(1, 1, Pile, "P9");
            desk.Store.Inner.MoveRow(Piles, 2, 3);

            desk.Edits.RetryPending();

            Assert.Equal(("2,1", "1.Pile=P9", "1.Length=11.0<11>", "2.Pile=P1", "2.Length=12.0<12>"),
                         (string.Join(",", desk.Session.Rows), desk.Cell(1, Pile), desk.Cell(1, Length), desk.Cell(2, Pile), desk.Cell(2, Length)));
        }

        private static CellValue[] Line(string pile, double length) => new[] { pile == null ? CellValue.Empty : T(pile), N(length), CellValue.Empty };

        private static string Table(Desk desk) => string.Join(" ", desk.Session.Rows.Select(row => row + ":" + string.Join("/", desk.Session.CellsOf(row).Where(c => c.Header != Double).Select(c => c.Text + (c.State == CellState.Refused ? "!" : "")))));

        [Theory]
        [InlineData(null)]
        [InlineData("P1")]
        public void A_value_typed_does_not_move_a_row_that_has_no_name_of_its_own(string name)
        {
            // Rows with no name, or one name for all, are told apart by what they hold, and typing changes just that.
            var alike = new Desk(null, Line(name, 11), Line(name, 12), Line(name, 13));
            alike.Type(1, 1, Cover, "5o");
            alike.Type(2, 2, Length, "11");
            Assert.Equal("1:" + name + "/11.0/5o! 2:" + name + "/11.0/75 3:" + name + "/13.0/75", Table(alike));

            var swapped = new Desk(null, Line(name, 11), Line(name, 12));
            swapped.Store.Inner.FailNext(WriteOutcome.Busy, 2);
            swapped.Type(1, 1, Length, "12");
            swapped.Type(2, 2, Length, "11");
            swapped.Edits.RetryPending();
            Assert.Equal("1:" + name + "/12.0/75 2:" + name + "/11.0/75", Table(swapped));
            // The next value goes to the row it was typed in.
            swapped.Type(3, 1, Cover, "40");
            Assert.Equal((N(12), N(40)), (swapped.Held(Length), swapped.Held(Cover)));
        }

        [Fact]
        public void A_row_with_no_name_is_followed_while_its_value_waits()
        {
            var desk = new Desk(null, Line(null, 11), Line(null, 12));
            desk.Store.Inner.FailNext(WriteOutcome.Busy);
            desk.Type(1, 1, Length, "50");
            desk.Store.Inner.MoveRow(Piles, 2, 3);

            desk.Edits.Reload();
            Assert.Equal("2:/12.0/75 1:/50.0/75", Table(desk));

            desk.Edits.RetryPending();
            Assert.Equal((N(12), N(50)), (desk.Held(Length), desk.Held(Length, 1)));
        }

        [Fact]
        public void A_row_with_no_name_takes_one_and_stays()
        {
            var desk = new Desk(null, Line(null, 11), Line(null, 12));
            desk.Type(1, 2, Length, "abc");

            desk.Type(2, 2, Pile, "P7");

            Assert.Equal("1:/11.0/75 2:P7/abc!/75", Table(desk));
            // It is known by its name from then on.
            Assert.Equal(new[] { "3 Written: 2.Length=60.0<60>; 2.Double=120" }, desk.Type(3, 2, Length, "60"));
        }

        [Fact]
        public void A_row_with_no_name_is_written_where_it_went()
        {
            var desk = new Desk(null, Line(null, 11), Line(null, 12));
            var above = new EditBatch("Add row");
            above.InsertRow(Piles, 0, new Dictionary<string, CellValue> { [Pile] = T("P0"), [Length] = N(7) });
            desk.Edits.Submit(above);

            Assert.Equal(new[] { "1 Written: 2.Length=60.0<60>; 2.Double=120" }, desk.Type(1, 2, Length, "60"));

            Assert.Equal("3:P0/7.0/75 1:/11.0/75 2:/60.0/75", Table(desk));
            Assert.Equal(N(60), desk.Held(Length, 2));
        }

        [Fact]
        public void A_refused_text_does_not_go_to_another_row_that_has_no_name()
        {
            var desk = new Desk(null, Line(null, 11), Line(null, 12));
            desk.Type(1, 1, Length, "abc");
            // By hand the row changed, and another one came above it: nothing says which one it was.
            desk.Store.Inner.SetCell(Piles, 2, Length, N(30));
            var above = new EditBatch("Add row");
            above.InsertRow(Piles, 0, new Dictionary<string, CellValue> { [Pile] = T("P0"), [Length] = N(7) });
            desk.Edits.Submit(above);

            Assert.DoesNotContain("12.0/75!", Table(desk));
            Assert.DoesNotContain("abc!", string.Join(" ", desk.Session.CellsOf(2).Select(c => c.Text + (c.State == CellState.Refused ? "!" : ""))));
            Assert.Equal("P0", desk.Session.CellsOf(desk.Session.Rows[0]).First().Text);
            Assert.All(desk.Session.CellsOf(desk.Session.Rows[0]), cell => Assert.Equal(CellState.Written, cell.State));
        }

        // The user changes the sheet by hand: these are its rows now.
        private static void ByHand(Desk desk, params CellValue[][] rows)
        {
            desk.Store.Inner.Remove(Piles);
            desk.Store.Inner.Add(Piles, "Piles", 1, new[] { Pile, Length, Cover }, rows);
            desk.Edits.MarkChanged(ChangeOrigin.Manual, Piles);
            desk.Edits.ReadChanged();
        }

        [Fact]
        public void A_row_with_no_name_that_was_changed_by_hand_stays_in_its_place()
        {
            var desk = new Desk(null, Line(null, 11), Line(null, 12));
            desk.Type(1, 1, Cover, "5o");

            ByHand(desk, Line(null, 30), Line(null, 12));

            Assert.Equal("1:/30.0/5o! 2:/12.0/75", Table(desk));
        }

        [Fact]
        public void Its_place_says_nothing_once_a_row_came_above_it()
        {
            var desk = new Desk(null, Line(null, 11), Line(null, 12));
            desk.Type(1, 1, Cover, "5o");

            ByHand(desk, Line(null, 7), Line(null, 30), Line(null, 12));

            // Neither of the two is known to be the row the text was typed in.
            Assert.Equal("3:/7.0/75 4:/30.0/75 2:/12.0/75", Table(desk));
        }

        [Fact]
        public void A_name_changed_in_another_window_goes_to_the_row_it_was_written_in()
        {
            var desk = new Desk(null, Line("P1", 11), Line("P1", 12), Line("P1", 13));
            desk.Type(1, 2, Cover, "5o");
            var rename = new EditBatch("Edit Pile");
            rename.Set(Piles, new RowRef("P1", 3), Pile, T("P9"));

            desk.Edits.Submit(rename);

            Assert.Equal("1:P1/11.0/75 2:P9/12.0/5o! 3:P1/13.0/75", Table(desk));
        }

        [Fact]
        public void A_name_changed_in_another_table_is_not_this_one_s()
        {
            var desk = new Desk(null, Line("C1", 11));
            var rename = new EditBatch("Edit Cap");
            rename.Set(Caps, new RowRef("C1", 2), "Cap", T("C9"));
            desk.Edits.Submit(rename);

            Assert.Equal(new[] { "1 Written: 1.Length=60.0<60>; 1.Double=120" }, desk.Type(1, 1, Length, "60"));
        }

        [Fact]
        public void One_of_three_that_share_a_name_is_renamed()
        {
            var desk = new Desk(null, Line("P1", 11), Line("P1", 12), Line("P1", 13));

            Assert.Equal(new[] { "1 Written: 2.Pile=P9" }, desk.Type(1, 2, Pile, "P9"));

            Assert.Equal("1:P1/11.0/75 2:P9/12.0/75 3:P1/13.0/75", Table(desk));
        }

        [Fact]
        public void The_waiting_value_typed_back_owns_the_cell()
        {
            var desk = new Desk();
            desk.Store.Inner.FailNext(WriteOutcome.Busy, 2);
            desk.Type(1, 1, Length, "12");
            desk.Type(2, 1, Length, "abc");
            Assert.Equal(new[] { "3 Waiting: 1.Length=12.0<12> Waiting" }, desk.Type(3, 1, Length, "12"));
            desk.Store.Inner.SetCell(Piles, 2, Length, N(99));

            while (desk.Edits.Pending.Count > 0) desk.Edits.RetryPending();

            Assert.StartsWith("1.Length=12 Refused [", desk.Cell(1, Length));
        }

        [Fact]
        public void A_value_is_shown_as_written_though_a_hand_change_came_first_and_no_read_after()
        {
            var desk = new Desk();
            desk.Store.Inner.SetCell(Piles, 3, Length, N(99));
            desk.Edits.MarkChanged(ChangeOrigin.Manual, Piles);
            desk.Shy.AfterWrite = () => desk.Shy.Unread = true;

            string told = Assert.Single(desk.Type(1, 1, Length, "20"));

            Assert.StartsWith("1 Written: 1.Length=20.0<20>", told);
            Assert.Equal("1.Length=20.0<20>", desk.Cell(1, Length));
        }

        [Fact]
        public void A_closed_table_is_not_answered()
        {
            var desk = new Desk();
            desk.Store.Inner.FailNext(WriteOutcome.Busy);
            desk.Type(1, 1, Length, "12");

            desk.Session.Dispose();

            Assert.Empty(desk.During(() => desk.Edits.RetryPending()));
            // It is written all the same.
            Assert.Equal(N(12), desk.Held(Length));
        }

        [Fact]
        public void The_newest_spelling_is_the_one_that_is_kept()
        {
            var desk = new Desk();
            desk.Store.Inner.FailNext(WriteOutcome.Busy);
            desk.Type(1, 1, Length, "12");
            desk.Type(2, 1, Length, "12.00");
            desk.Store.Inner.SetCell(Piles, 2, Length, N(99));

            desk.Edits.RetryPending();

            Assert.StartsWith("1.Length=12.00 Refused [", desk.Cell(1, Length));
        }

        [Fact]
        public void An_old_refusal_goes_the_moment_another_text_is_typed()
        {
            var desk = new Desk();
            desk.Store.Inner.FailNext(WriteOutcome.Busy);
            desk.Type(4, 1, Length, "12");
            desk.Type(5, 1, Length, "abc");

            // The older edit ends inside the newest one's step: its answer has the cell as the newest one left it.
            Assert.Equal(new[] { "4 Written: 1.Length=13.0<13> Waiting; 1.Double=26", "6 Written: 1.Length=13.0<13>" }, desk.Type(6, 1, Length, "13"));
        }

        [Fact]
        public void A_store_that_throws_on_an_edit_that_waits_says_the_same_words()
        {
            var desk = new Desk();
            desk.Store.Inner.FailNext(WriteOutcome.Busy);
            desk.Type(1, 1, Length, "20");
            desk.Store.ThrowNext = true;

            string[] told = desk.During(() => Assert.Throws<InvalidOperationException>(() => desk.Edits.RetryPending()));

            Assert.Equal(new[] { "1 Refused [The change could not be saved.]: 1.Length=20 Refused [The change could not be saved.] beside 11; 1.Double=22" }, told);
        }

        [Fact]
        public void A_cell_says_its_side_and_where_its_value_comes_from()
        {
            var desk = new Desk();
            desk.Type(1, 2, Length, "3,1");
            string Of(int row, string header) { ShownCell cell = desk.Session.CellsOf(row).Single(c => c.Header == header); return cell.Side + " " + cell.Kind + " " + (cell.Says ?? "-"); }

            Assert.Equal(new[] { "Left Typed -", "Right Typed -", "Right Derived Twice the length.", "Right Inherited The usual cover.", "Left Typed -" },
                         new[] { Of(1, Pile), Of(1, Length), Of(1, Double), Of(1, Cover), Of(2, Length) });
        }

        [Fact]
        public void A_number_kept_as_text_becomes_a_number_by_typing_it()
        {
            var desk = new Desk(null, new[] { T("P1"), T("16"), CellValue.Empty });
            Assert.Equal("1.Length=16", desk.Cell(1, Length));

            Assert.Equal(new[] { "1 Written: 1.Length=16.0<16>; 1.Double=32" }, desk.Type(1, 1, Length, "16"));
            Assert.Equal((1, N(16)), (desk.Writes, desk.Held(Length)));
        }

        [Theory]
        [InlineData(512340.2)]
        [InlineData(0.1)]
        [InlineData(1e-12)]
        [InlineData(1.0 / 3)]
        public void A_cell_opened_and_left_writes_nothing(double number)
        {
            var desk = new Desk(null, new[] { T("P1"), N(number), CellValue.Empty });

            foreach (string header in new[] { Pile, Length, Cover })
                Assert.StartsWith("" + (desk.Numbers.Highest + 1) + " Written: ", Assert.Single(desk.Type(desk.Numbers.Highest + 1, 1, header, desk.Session.CellsOf(1).Single(c => c.Header == header).Opens)));

            Assert.Equal((0, N(number)), (desk.Writes, desk.Held(Length)));
        }

        [Fact]
        public void A_blank_takes_a_value_and_goes_back_to_its_fallback()
        {
            var desk = new Desk();
            Assert.Equal(new[] { "1 Written: 1.Cover=60" }, desk.Type(1, 1, Cover, "60"));
            Assert.Equal(new[] { "2 Written: 1.Cover=75<>" }, desk.Type(2, 1, Cover, " "));
            Assert.True(desk.Held(Cover).IsBlank);
        }

        [Fact]
        public void What_is_worked_out_takes_no_text()
        {
            var desk = new Desk(part => part.WithNewRow(read => null, Cover));
            Assert.Equal(new[] { "1 Refused [" + Worked + "]: 1.Double=22" }, desk.Type(1, 1, Double, "5"));
            Assert.Equal(new[] { "2 Refused [" + Worked + "]: 1.Cover=75" }, desk.Type(2, 1, Cover, "5"));
            Assert.Equal(0, desk.Writes);
            Assert.Throws<ArgumentException>(() => desk.Session.Type(3, 1, "Colour", "5"));
        }

        [Fact]
        public void An_old_number_writes_nothing()
        {
            var desk = new Desk();
            desk.Type(3, 1, Length, "20");

            Assert.Empty(desk.During(() => Assert.Throws<ArgumentOutOfRangeException>(() => desk.Session.Type(3, 1, Length, "30"))));

            Assert.Equal((1, N(20)), (desk.Writes, desk.Held(Length)));
        }

        [Fact]
        public void Two_tables_of_a_window_share_the_numbers_and_not_the_answers()
        {
            var desk = new Desk();
            var caps = new TableSession(desk.Edits, new TablePart(CapsSchema), desk.Numbers, English);
            var told = new List<string>();
            caps.Answered += (sender, answer) => told.Add(Said(answer));
            desk.Store.Inner.FailNext(WriteOutcome.Busy);

            desk.Type(7, 1, Length, "12");

            // A page that starts anew on either table counts on from the window's highest.
            Assert.Equal((7, 7), (desk.Session.HighestEdit, caps.HighestEdit));
            Assert.Throws<ArgumentOutOfRangeException>(() => caps.Type(7, 1, "Depth", "4"));
            Assert.Empty(told);
            // The one that waits ends in its own table, though the other's edit woke it.
            Assert.Equal(new[] { "7 Written: 1.Length=12.0<12>" }, desk.During(() => caps.Type(8, 1, "Depth", "4")));
            Assert.Equal(new[] { "8 Written: 1.Depth=4" }, told);
        }

        [Fact]
        public void What_another_table_changes_is_told_where_it_shows()
        {
            // A cover that a pile without one takes from the first cap.
            EditService edits = null;
            var desk = new Desk(part => part.WithFallbacks(new[] { new BlankFallback(Cover, row => edits == null ? CellValue.Empty : edits.Current.Tables[Caps].Rows[0]["Depth"], "The cap's.") }), new[] { T("P1"), N(11), CellValue.Empty });
            edits = desk.Edits;
            desk.During(desk.Edits.Reload);
            var batch = new EditBatch("Edit Depth");
            batch.Set(Caps, new RowRef("C1", 2), "Depth", N(8));

            Assert.Equal(new[] { "read: 1.Cover=8<>" }, desk.During(() => desk.Edits.Submit(batch)));
        }

        [Fact]
        public void A_read_with_nothing_new_says_nothing_and_a_closed_table_no_more()
        {
            var desk = new Desk();
            Assert.Empty(desk.During(desk.Edits.Reload));

            desk.Store.Inner.MoveRow(Piles, 2, 3);
            Assert.Equal(new[] { "read:  rows 2,1" }, desk.During(desk.Edits.Reload));

            desk.Session.Dispose();
            desk.Store.Inner.SetCell(Piles, 2, Length, N(1));
            Assert.Empty(desk.During(desk.Edits.Reload));
        }

        [Fact]
        public void A_window_reads_the_table_while_it_is_told()
        {
            var desk = new Desk();
            var read = new List<string>();
            desk.Session.Answered += (sender, answer) => read.Add(string.Join(",", desk.Session.Rows) + " " + desk.Numbers.Highest + " " + desk.Cell(1, Length));

            desk.Type(1, 1, Length, "20");
            desk.Store.Inner.SetCell(Piles, 2, Length, N(3));
            desk.Edits.Reload();

            Assert.Equal(new[] { "1,2 1 1.Length=20.0<20>", "1,2 1 1.Length=3.0<3>" }, read);
        }
    }
}
