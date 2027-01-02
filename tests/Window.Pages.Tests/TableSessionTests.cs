using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.modules;
using mbi.platform;
using mbi.platform.validation;
using mbi.platform.window;
using mbi.window.pages;
using Platform.Tests.Editing;
using mbi.samples;
using Xunit;

namespace Window.Pages.Tests
{
    /// <summary>
    /// One open table of a window (#2101), over the edit service and a project in memory. A pile's table: Pile is the key, Length
    /// shows one decimal, Cover shows 75 while it is blank, and Double is worked out from Length.
    /// </summary>
    public partial class TableSessionTests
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
            public Action AfterMove = () => { };

            public ShyStore(ITableStore inner) => _inner = inner;

            public Func<TableSchema, ReadResult> FormulaRead;
            public ReadResult Read(TableSchema schema) => Unread || schema.TableId == UnreadTable ? ReadResult.Fail(WriteOutcome.Busy, "Not now.") : FormulaRead?.Invoke(schema) ?? _inner.Read(schema);
            public WriteResult Write(TableSchema schema, IReadOnlyList<CellWrite> writes)
            {
                WriteResult result = _inner.Write(schema, writes);
                AfterWrite();
                return result;
            }

            public WriteResult InsertRows(TableSchema schema, int position, IReadOnlyList<IReadOnlyDictionary<string, CellValue>> rows)
            {
                WriteResult result = _inner.InsertRows(schema, position, rows);
                AfterMove();
                return result;
            }
            public WriteResult DeleteRows(TableSchema schema, IReadOnlyList<RowRef> rows)
            {
                WriteResult result = _inner.DeleteRows(schema, rows);
                AfterMove();
                return result;
            }
        }

        /// <summary>The project's findings, as a test sets them.</summary>
        private sealed class Findings : IFindingsView
        {
            public FindingSet Current { get; private set; } = FindingSet.Empty;
            public event EventHandler<FindingsChanged> Changed;

            public void Say(params Finding[] findings)
            {
                Current = new FindingSet(findings, 0, null);
                Changed?.Invoke(this, null);
            }
        }

        private static Finding Wrong(string words, params EntityRef[] at) => new Finding("test", Severity.Error, words, null, null, at, null, null);

        /// <summary>A window with one open table, and all it was told, in order.</summary>
        private sealed class Desk
        {
            public readonly GateStore Store = new GateStore(new InMemoryTableStore(new NoHash()));
            public readonly Queue<Action> Later = new Queue<Action>();
            public readonly ShyStore Shy;
            public readonly EditService Edits;
            public readonly EditNumbers Numbers = new EditNumbers();
            public readonly TableSession Session;
            public readonly Findings Found = new Findings();
            public readonly TablePart Part;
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
                Part = more == null ? part : more(part);
                Session = new TableSession(Edits, Part, Numbers, English, Found, Later.Enqueue, () => "Locked");
                Session.Answered += (sender, answer) => Told.Add(answer);
            }

            private static IReadOnlyList<CellValue> Doubled(IReadOnlyList<TableEditorRow> rows) =>
                rows.Select(row => row[Length].Kind == CellKind.Number ? N(row[Length].Number * 2) : CellValue.Empty).ToList();

            public int Writes => Store.Inner.Calls;

            public string[] Clear(int number, params (int, string)[] cells) => During(() => Session.Clear(number, cells));

            /// <summary>The whole table, as a page that starts anew gets it.</summary>
            public string Open => Session.Open == null ? "none" : Session.Open.Row + "." + Session.Open.Header + "=" + Session.Open.Text;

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

        private static TableAnswer Paste(Desk desk, int row, string header, string text, int number = 1)
        {
            desk.Session.Paste(number, new[] { row }, new[] { header }, new CopiedText(text, null, false, false));
            return desk.Told.Last();
        }

        [Fact]
        public void Paste_writes_changes_and_inserts_as_one_step()
        {
            var d = TakingRows();
            var answer = Paste(d, 2, Pile, "P2\t20\nP3\t30\nP4\t40");
            Assert.Equal((2, "Paste"), (d.Writes, d.Edits.UndoDescription));
            Assert.Equal(new[] { 1, 2, 3, 4 }, answer.Order);
            Assert.Equal(10, answer.Cells.Count);
            Assert.Equal(new[] { N(20), N(30), N(40) }, Enumerable.Range(1, 3).Select(i => d.Held(Length, i)));
        }

        [Fact]
        public void Paste_over_the_new_row_line_keeps_its_id_and_appends_the_rest()
        {
            var d = TakingRows();
            d.Session.Paste(1, new[] { 2, -1 }, new[] { Pile }, new CopiedText("A\nB\nC", null, false, false));
            Assert.Equal(new[] { 1, 2, -1, 3 }, d.Session.Rows);
            Assert.Equal(new[] { T("A"), T("B"), T("C") }, Enumerable.Range(1, 3).Select(i => d.Held(Pile, i)));
        }

        [Fact]
        public void Paste_over_the_new_row_line_leaves_an_open_draft_to_finish()
        {
            var d = TakingRows();
            d.Session.Draft(-1, Pile, "P");
            d.Session.Paste(1, new[] { 2, -1 }, new[] { Pile }, new CopiedText("A\nB", null, false, false));
            Assert.Equal(CellState.Refused, d.Told.Last().Became);
            Assert.Equal(d.Session.WhyNotFinished, d.Told.Last().Reason);
            Assert.Equal("-1.Pile=P", d.Open);
            Assert.Equal(0, d.Writes);
        }

        [Theory]
        [InlineData(true, "The page changed before the paste arrived, so nothing was pasted. Paste it again.")]
        [InlineData(false, "The page changed before the fill arrived, so nothing was filled. Fill it again.")]
        public void A_saved_row_outside_the_choice_refuses_the_block_as_late(bool paste, string reason)
        {
            var d = TakingRows();
            d.Session.Take(d.Part.Showing(row => row[Pile] == T("P2"), "P2"));
            if (paste) Paste(d, 1, Length, "5");
            else d.Session.Fill(1, new[] { 1 }, new[] { Length });
            Assert.Equal(CellState.Refused, d.Told.Last().Became);
            Assert.Equal(reason, d.Told.Last().Reason);
            Assert.Equal(0, d.Writes);
        }

        [Fact]
        public void A_session_that_ended_tells_nothing_of_a_refused_paste()
        {
            Desk d = TakingRows();
            Assert.Equal(CellState.Refused, Paste(d, 1, Length, "x").Became);
            int told = d.Told.Count;
            d.Session.Dispose();
            d.Session.ForgetRefusedBlock();
            Assert.Equal(told, d.Told.Count);
        }

        [Fact]
        public void Paste_respects_selection_order_and_leaves_a_gap_for_a_deleted_row()
        {
            var d = TakingRows();
            d.Type(1, -1, Pile, "P3");
            d.Session.Paste(2, new[] { 1, -1 }, new[] { Cover, Length }, new CopiedText("7", null, false, false));
            Assert.Equal((N(7), N(12), N(7)), (d.Held(Length), d.Held(Length, 1), d.Held(Cover, 2)));
            d.Session.Delete(3, new[] { 2 });
            d.Session.Paste(4, new[] { 1, 2, -1 }, new[] { Length }, new CopiedText("10\n20\n30", null, false, false));
            Assert.Equal((N(10), N(30)), (d.Held(Length), d.Held(Length, 1)));
            Assert.Equal(new[] { 1, -1 }, d.Session.Rows);
            d.Session.Delete(5, new[] { -1 });
            Assert.Equal(Gone, Paste(d, -1, Pile, "P4", 6).Reason);
        }

        [Theory]
        [InlineData(1, Length, "5\t6", Double)]
        [InlineData(2, Pile, "P3\t30\nP4\tx", Pile)]
        [InlineData(1, Pile, "P2", Pile)]
        [InlineData(2, Pile, "P5\nP5", Pile)]
        public void Paste_refused_whole_keeps_the_old_value_and_names_the_cell(int row, string header, string text, string at)
        {
            var d = TakingRows();
            var answer = Paste(d, row, header, text);
            Assert.Equal(CellState.Refused, answer.Became);
            Assert.Equal(new[] { 1, 2 }, d.Session.Rows);
            var cell = d.Session.CellsOf(row).Single(c => c.Header == at);
            Assert.Equal(answer.Reason, cell.Reason);
            Assert.Null(cell.Held);
            if (text.Contains("x")) Assert.StartsWith("Line 2 of what you copied:", answer.Reason);
            Assert.Equal((T("P1"), T("P2"), N(11)), (d.Held(Pile), d.Held(Pile, 1), d.Held(Length)));
        }

        [Fact]
        public void Paste_cannot_extend_a_fixed_table()
        {
            var d = new Desk(null, Line("A", 11));
            Assert.Equal("You copied more rows than there are from here to the last one. Copy fewer, or start further up.",
                Paste(d, 1, Length, "5\n6").Reason);
            Assert.Equal(0, d.Writes);
            Assert.Single(d.Session.Rows);
        }

        [Fact]
        public void Paste_uses_the_first_nonblank_line_and_does_not_retire_a_refused_id()
        {
            var d = TakingRows();
            Assert.Equal(CellState.Refused, Paste(d, -1, Pile, "P1").Became);
            Assert.DoesNotContain(-1, d.Session.Rows);
            Paste(d, -1, Pile, "\nP3", 2);
            Assert.Equal(new[] { 1, 2, -1 }, d.Session.Rows);
            Assert.Equal(T("P3"), d.Held(Pile, 2));
        }

        [Fact]
        public void Paste_removes_only_refusals_in_fields_it_reaches()
        {
            var d = TakingRows();
            d.Type(1, 1, Length, "x");
            Paste(d, 1, Length, "11", 2);
            Assert.Equal("1.Length=11.0<11>", d.Cell(1, Length));
            Assert.Equal(0, d.Writes);
            d.Type(3, 1, Length, "x");
            d.Session.Paste(4, new[] { 1 }, new[] { Pile, Length }, new CopiedText("P5\nP6\t6", null, false, false));
            Assert.Contains("x", d.Cell(1, Length));
            Assert.Equal(T("P5"), d.Held(Pile));
            Assert.Equal(N(6), d.Held(Length, 1));
        }

        [Theory]
        [InlineData(1, false)]
        [InlineData(2, false)]
        [InlineData(1, true)]
        public void Fill_uses_the_selected_source_or_the_row_above(int row, bool both)
        {
            var d = TakingRows();
            d.Session.Fill(1, both ? new[] { 1, 2 } : new[] { row }, new[] { Length });
            if (!both && row == 1) Assert.Equal(0, d.Writes);
            else Assert.Equal(("Fill down", N(11)), (d.Edits.UndoDescription, d.Held(Length, 1)));
        }

        [Fact]
        public void Paste_warns_on_a_failed_second_read_until_an_edit()
        {
            var d = TakingRows();
            var words = new TableEditorWords();
            d.Session.Paste(1, new[] { 1 }, new[] { Length }, new CopiedText(null, null, false, true));
            Assert.Equal(words.ClipboardBusy, d.Told.Last().Reason);
            d.Session.Paste(2, new[] { 1 }, new[] { Length }, new CopiedText("12.12", null, true, false));
            Assert.Equal(N(12.12), d.Held(Length));
            Assert.Contains(words.PasteAsShown, d.Cell(1, Length));
            d.Type(3, 1, Length, "13");
            Assert.Null(d.Session.CellsOf(1).Single(c => c.Header == Length).Mark);
        }

        [Fact]
        public void Paste_with_a_heading_row_warns_and_undoes_as_one_step()
        {
            var d = TakingRows();
            var words = new TableEditorWords();
            Paste(d, 2, Pile, "Pile\tLength\nP2\t20\nP3\t30\nP4\t40");
            Assert.Equal(new[] { T("P1"), T("P2"), T("P3"), T("P4") }, Enumerable.Range(0, 4).Select(i => d.Held(Pile, i)));
            Assert.Contains(words.PasteWithoutHeadings, d.Cell(2, Pile));
            d.Edits.Undo();
            Assert.Equal(new[] { T("P1"), T("P2") }, d.Edits.Current.Tables[Piles].Rows.Select(r => r[Pile]));
            Assert.Equal(N(12), d.Held(Length, 1));
        }

        [Fact]
        public void Paste_without_headings_warning_goes_at_the_next_edit_in_that_cell()
        {
            var d = TakingRows();
            var words = new TableEditorWords();
            Paste(d, 1, Length, "Length\n13");
            Assert.Contains(words.PasteWithoutHeadings, d.Cell(1, Length));
            d.Type(2, 1, Length, "14");
            Assert.Null(d.Session.CellsOf(1).Single(c => c.Header == Length).Mark);
        }

        [Fact]
        public void A_lone_heading_is_refused_without_saying_it_was_left_out()
        {
            var d = TakingRows();
            var words = new TableEditorWords();
            var answer = Paste(d, 1, Length, "Length");
            Assert.Equal(CellState.Refused, answer.Became);
            Assert.Equal(0, d.Writes);
            Assert.Contains("Length", answer.Reason);
            Assert.Contains("number", answer.Reason);
            Assert.DoesNotContain(words.PasteWithoutHeadings, answer.Reason);
        }

        [Fact]
        public void Paste_keeps_what_was_written_and_the_unsaved_row_after_a_conflict()
        {
            var d = TakingRows();
            d.Store.FailInserts = WriteOutcome.Busy;
            Assert.Equal(CellState.Waiting, Paste(d, 2, Length, "5\n6").Became);
            d.Store.FailInserts = WriteOutcome.Conflict;
            d.Edits.RetryPending();
            Assert.EndsWith(new TableEditorWords().PartlyWritten, d.Told.Last().Reason);
            Assert.Equal((N(5), RowState.New), (d.Held(Length, 1), d.Session.States[3].State));
            Assert.Contains("6.0", d.Cell(3, Length));
        }

        [Fact]
        public void Paste_answers_once_after_both_steps()
        {
            var d = TakingRows();
            int id = d.Session.Add();
            d.Store.FailInserts = WriteOutcome.Busy;
            d.Type(1, id, Pile, "P3");
            Paste(d, 2, Length, "5\n6", 2);
            d.Store.FailInserts = null;
            d.Edits.RetryPending();
            Assert.Equal(CellState.Waiting, Assert.Single(d.Told, a => a.Number == 2).Became);
            d.Later.Dequeue()();
            Assert.Equal(new[] { CellState.Waiting, CellState.Written }, d.Told.Where(a => a.Number == 2).Select(a => a.Became.Value));
            Assert.Equal((N(5), N(6)), (d.Held(Length, 1), d.Held(Length, 2)));
        }

        [Fact]
        public void Paste_fills_each_fitting_in_order()
        {
            using var project = DuctX.Sample(new Never());
            using var pages = ((IPagedProduct)new DuctX()).CreatePages(project, project.Open);
            var part = ((TablesBody)pages.Body(DuctX.FittingsPage)).Tables[0];
            using var session = new TableSession(project.Edits, part, new EditNumbers(), English);
            session.Paste(1, new[] { -1 }, new[] { "Kind" }, new CopiedText("Bend\nBend", null, false, false));
            Assert.Equal(new[] { N(3), N(4) }, project.Edits.Current.Tables["fittings"].Rows.Skip(2).Select(r => r["No."]));
            session.Paste(2, new[] { 1 }, new[] { "No." }, new CopiedText("9", null, false, false));
            Assert.NotNull(session.CellsOf(1).Single(c => c.Header == "No.").Reason);
        }

        [Fact]
        public void Copied_columns_follow_the_sheet_and_reserve_extra_fields_but_skip_derived_columns()
        {
            Assert.Equal(new[] { Pile, Length, Cover }, TakingRows().Session.CopiedColumns);
            var store = new InMemoryTableStore(new NoHash());
            store.Add(Piles, "Piles", 1, new[] { Pile, "Other", Cover, Length }, new[] { new[] { T("A"), N(0), N(1), N(2) } });
            var edits = new EditService(new[] { Schema }, store, new NoHash());
            edits.Reload();
            using var session = new TableSession(edits, new TablePart(Schema).WithWords(new TablePartWords("Add", "New", "Empty")), new EditNumbers(), English);
            Assert.Equal(new[] { Pile, "", Cover, Length }, session.CopiedColumns);
            var columns = session.CopiedColumns;
            session.Paste(1, new[] { 1 }, columns, new CopiedText("A\t0\t1\t2\r\n", null, false, false));
            Assert.Null(session.CellsOf(1)[0].Reason);
            Assert.Equal(0, store.Calls);
            session.Paste(2, new[] { 1 }, columns, new CopiedText("B\tignored\t3\t4\r\nC\tignored\t5\t6\r\n", null, false, false));
            var rows = edits.Current.Tables[Piles].Rows;
            Assert.Equal(2, rows.Count);
            Assert.Equal((T("B"), N(0), N(3), N(4)), (rows[0][Pile], rows[0]["Other"], rows[0][Cover], rows[0][Length]));
            Assert.Equal((T("C"), CellValue.Empty, N(5), N(6)), (rows[1][Pile], rows[1]["Other"], rows[1][Cover], rows[1][Length]));
        }

        [Fact]
        public void A_partial_paste_retains_both_ids_and_only_marks_the_unsaved_insert()
        {
            var d = TakingRows();
            d.Session.Take(d.Part.WithNewRow(read => new NewRowFill(new Dictionary<string, CellValue>(),
                read.Placed.Count == 0 ? read.Table.BodyRowCount : 0)));
            d.Store.InsertsBeforeFail = 1;
            Assert.Equal(CellState.Waiting, Paste(d, -1, Pile, "C-05\t30\nC-06\t31").Became);
            Assert.Equal((RowState.Written, RowState.Adding), (d.Session.States[-1].State, d.Session.States[3].State));
            d.Store.FailInserts = WriteOutcome.Conflict;
            d.Edits.RetryPending();
            Assert.Null(d.Session.CellsOf(-1)[0].Reason);
            Assert.NotNull(d.Session.States[3].Reason);
            Assert.Equal(RowState.New, d.Session.States[3].State);
            d.Store.FailInserts = null;
            d.Type(2, -1, Length, "9");
            d.Type(3, 3, Length, "9");
            // The retry is the first insert of a fresh step, so it goes at the end.
            Assert.Equal(new[] { 1, 2, -1, 3 }, d.Session.Rows);
            Assert.Equal((N(9), N(9)), (d.Held(Length, 2), d.Held(Length, 3)));
            Assert.Equal(T("C-06"), d.Held(Pile, 3));
        }

        [Fact]
        public void A_partial_paste_does_not_mark_a_written_set_as_refused()
        {
            var d = TakingRows();
            d.Store.FailInserts = WriteOutcome.Conflict;
            Paste(d, 2, Length, "5\n6");
            Assert.Equal("2.Length=5.0<5>", d.Cell(2, Length));
            Assert.Equal(RowState.New, d.Session.States[3].State);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void A_refused_paste_restores_only_the_refused_text_it_still_owns(bool newer)
        {
            var d = TakingRows();
            d.Type(1, 1, Length, "x");
            d.Store.WritesBeforeFail = 0;
            Paste(d, 1, Pile, "A\t11", 2);
            if (newer) d.Type(3, 1, Length, "y");
            d.Store.WritesBeforeFail = 0;
            d.Store.FailWith = WriteOutcome.Conflict;
            d.Edits.RetryPending();
            Assert.StartsWith(newer ? "1.Length=y" : "1.Length=x", d.Cell(1, Length));
        }

        [Fact]
        public void A_paste_into_a_deleting_row_is_refused_before_any_set()
        {
            var d = TakingRows();
            d.Store.Inner.FailNext(WriteOutcome.Busy);
            d.Session.Delete(1, new[] { 2 });
            Assert.Equal(new TableEditorWords().DeletingRowLocked, Paste(d, 1, Length, "5\n6", 2).Reason);
            Assert.Equal(N(11), d.Held(Length));
        }

        [Fact]
        public void Typing_the_waiting_pasted_value_again_gets_a_last_answer_too()
        {
            var d = TakingRows();
            d.Store.WritesBeforeFail = 0;
            Paste(d, 1, Length, "5");
            d.Type(2, 1, Length, "5");
            d.Edits.RetryPending();
            Assert.Equal(new[] { CellState.Waiting, CellState.Written }, d.Told.Where(a => a.Number == 2).Select(a => a.Became.Value));
        }

        [Fact]
        public void Pasting_only_blanks_is_a_paste_and_a_picture_is_no_step()
        {
            var d = TakingRows();
            Paste(d, 1, Length, "\r\n");
            Assert.Equal(("Paste", CellValue.Empty), (d.Edits.UndoDescription, d.Held(Length)));
            Assert.Equal(CellState.Written, Paste(d, 1, Length, null, 2).Became);
            Assert.Equal(1, d.Writes);
        }

        [Fact]
        public void A_second_step_refused_after_the_first_was_saved_marks_only_the_waiting_cell()
        {
            var d = TakingRows();
            d.Store.FailInserts = WriteOutcome.Busy;
            d.Type(1, -1, Pile, "P3");
            Paste(d, 2, Length, "5\n6", 2);
            d.Store.FailInserts = null;
            d.Edits.RetryPending();
            d.Store.WritesBeforeFail = 0;
            d.Store.FailWith = WriteOutcome.Conflict;
            d.Later.Dequeue()();
            Assert.Equal(CellState.Refused, d.Told.Last().Became);
            Assert.EndsWith(new TableEditorWords().PartlyWritten, d.Told.Last().Reason);
            Assert.Equal("2.Length=5.0<5>", d.Cell(2, Length));
            Assert.Contains("Refused", d.Cell(-1, Length));
        }

        [Fact]
        public void A_row_with_no_name_keeps_its_id_when_a_paste_fills_it_and_adds_more()
        {
            var d = TakingRows();
            Paste(d, 1, Cover, "9\n7\n9");
            Paste(d, 3, Length, "7\n8", 2);
            Assert.Equal(new[] { 1, 2, 3, 4 }, d.Session.Rows);
            Assert.StartsWith("3.Length=7.0<7>", d.Cell(3, Length));
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void The_same_value_pasted_over_one_that_waits_takes_it_over(bool inNewRow)
        {
            var d = TakingRows();
            d.Store.Inner.FailNext(WriteOutcome.Busy);
            if (inNewRow)
            {
                d.Type(1, -1, Pile, "P3");
                Paste(d, -1, Length, "9", 2);
            }
            else d.Type(1, 2, Length, "9");
            if (!inNewRow) d.Store.Inner.FailNext(WriteOutcome.Conflict);
            Paste(d, inNewRow ? -1 : 2, Length, "9", 3);
            d.Edits.RetryPending();
            while (d.Later.Count > 0) d.Later.Dequeue()();
            if (inNewRow) Assert.Equal(N(9), d.Held(Length, 2));
            else Assert.StartsWith("2.Length=9 Refused", d.Cell(2, Length));
        }

        [Fact]
        public void A_pasted_value_that_never_went_comes_back_when_the_one_over_it_is_refused()
        {
            var d = TakingRows();
            d.Store.Inner.FailNext(WriteOutcome.Busy, 2);
            Paste(d, 2, Pile, "P4");
            Paste(d, 2, Pile, "P5", 2);
            d.Store.Inner.FailNext(WriteOutcome.Conflict);
            d.Edits.RetryPending();
            Assert.StartsWith("2.Pile=P4 Refused", d.Cell(2, Pile));
        }

        [Fact]
        public void The_sign_of_a_refused_paste_on_a_worked_out_column_goes_with_the_next_change()
        {
            var d = TakingRows();
            Paste(d, 1, Double, "5");
            Assert.NotNull(d.Session.CellsOf(1).Single(c => c.Header == Double).Reason);
            d.Type(2, 2, Length, "13");
            Assert.Null(d.Session.CellsOf(1).Single(c => c.Header == Double).Reason);
            Assert.False(d.Session.HoldsTyped);
        }

        [Fact]
        public void A_refused_text_keeps_its_own_reason_under_a_refused_paste()
        {
            var d = TakingRows();
            d.Type(1, 1, Length, "x");
            Assert.Contains("'y'", Paste(d, 1, Length, "y", 2).Reason);
            Assert.Contains("'x'", d.Session.CellsOf(1).Single(c => c.Header == Length).Reason);
        }

        [Fact]
        public void A_delete_queued_behind_an_insert_blocks_the_whole_paste()
        {
            var d = TakingRows();
            d.Store.FailInserts = WriteOutcome.Busy;
            d.Type(1, -1, Pile, "P3");
            d.Session.Delete(2, new[] { -1 });
            Assert.Equal(new TableEditorWords().DeletingRowLocked, Paste(d, 2, Length, "5\n6", 3).Reason);
            Assert.Equal(N(12), d.Held(Length, 1));
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void A_refused_immediate_copy_leaves_its_reason_and_no_row(bool busyFirst)
        {
            var desk = TakingRows();
            desk.Session.Take(desk.Part.WithAddCopyingLast(writeCopy: true)
                .WithNewRow(read => new NewRowFill(new Dictionary<string, CellValue> { [Pile] = T("P3") },
                    read.Table.BodyRowCount), Pile));
            desk.Store.FailInserts = busyFirst ? WriteOutcome.Busy : WriteOutcome.Conflict;
            desk.Session.Add(1, -1);
            if (busyFirst)
            {
                Assert.Equal(CellState.Waiting, desk.Told.Last().Became);
                desk.Store.FailInserts = WriteOutcome.Conflict;
                desk.Edits.RetryPending();
            }
            Assert.Equal(CellState.Refused, desk.Told.Last().Became);
            Assert.False(string.IsNullOrEmpty(desk.Told.Last().Reason));
            Assert.Equal(new[] { 1, 2 }, desk.Session.Rows);
        }

        private static Desk TakingRows() => new Desk(part => part.WithWords(new TablePartWords("Add", "New", "Empty")).WithAddCopyingLast());

        [Fact]
        public void Rows_beside_go_where_they_say_and_leave_in_one_undo()
        {
            var desk = new Desk(part => part.WithWords(new TablePartWords("Add", "New", "Empty")).WithAddCopyingLast()
                .WithRowsBeside(copy => new[]
                {
                    new RowBeside(Caps, 0, new Dictionary<string, CellValue> { ["Cap"] = T("C0") }),
                    new RowBeside(Caps, 1, new Dictionary<string, CellValue> { ["Cap"] = T("C2") }),
                }));
            desk.Type(1, desk.Session.Add(), Pile, "P3");
            Assert.Equal(new[] { T("C0"), T("C1"), T("C2") }, desk.Edits.Current.Tables[Caps].Rows.Select(r => r["Cap"]));
            desk.Edits.Undo();
            Assert.Equal(T("C1"), Assert.Single(desk.Edits.Current.Tables[Caps].Rows)["Cap"]);
            Assert.Equal(2, desk.Edits.Current.Tables[Piles].Rows.Count);
        }

        [Fact]
        public void A_refused_name_brings_no_rows_beside_and_tells_nothing_written()
        {
            int calls = 0, written = 0;
            var desk = new Desk(part => part.WithWords(new TablePartWords("Add", "New", "Empty")).WithAddCopyingLast()
                .WithRowsBeside(copy =>
                {
                    calls++;
                    copy.Written += () => written++;
                    return new[] { new RowBeside(Caps, 1, new Dictionary<string, CellValue> { ["Cap"] = T("C2") }) };
                }));
            int id = desk.Session.Add();
            desk.Type(1, id, Pile, "P1");
            Assert.Equal((1, 0), (calls, written));
            Assert.Single(desk.Edits.Current.Tables[Caps].Rows);
            desk.Type(2, id, Pile, "P3");
            Assert.Equal((2, 1), (calls, written));
            Assert.Equal(2, desk.Edits.Current.Tables[Caps].Rows.Count);
        }

        [Fact]
        public void The_rule_for_rows_beside_stays_on_the_next_copy_of_the_part()
        {
            Func<RowCopied, IReadOnlyList<RowBeside>> rule = copy => null;
            Assert.Same(rule, new TablePart(Schema).WithRowsBeside(rule).WithFaultsInFindings().RowsBeside);
        }

        [Fact]
        public void A_blank_beside_a_refused_text_is_answered_and_the_table_is_still_read()
        {
            var desk = TakingRows();
            desk.Type(1, -1, Length, "x");
            Assert.StartsWith("2 Written", Assert.Single(desk.Type(2, -1, Pile, " ")));
            Assert.Equal(0, desk.Writes);
            desk.Store.Inner.SetCell(Piles, 2, Length, N(40));
            desk.Edits.Reload();
            Assert.Contains("40", desk.Cell(1, Length));
            desk.Type(3, -1, Pile, "P3");
            Assert.Equal(T("P3"), desk.Held(Pile, 2));
        }

        [Fact]
        public void Of_two_rows_alike_with_no_name_the_one_that_is_not_deleted_keeps_its_id()
        {
            var desk = TakingRows();
            desk.Type(1, -1, Length, "30");
            desk.Type(2, -2, Length, "30");
            desk.Session.Delete(3, new[] { 1, -2 });
            Assert.Equal(new[] { 2, -1 }, desk.Session.Rows);
        }

        [Fact]
        public void A_waiting_delete_that_ends_inside_a_newer_one_and_the_newer_are_both_answered()
        {
            var desk = TakingRows();
            desk.Store.Inner.FailNext(WriteOutcome.Busy);
            desk.Session.Delete(1, new[] { 2 });
            desk.Session.Delete(2, new[] { 1 });
            Assert.Empty(desk.Session.Rows);
            Assert.Equal(new[] { (1, CellState.Written), (2, CellState.Written) }, desk.Told.Where(a => a.Number != null && a.Became != CellState.Waiting).Select(a => (a.Number.Value, a.Became.Value)));
        }

        [Fact]
        public void A_row_with_no_name_keeps_its_id_when_its_waiting_value_is_written_with_a_new_row()
        {
            var desk = TakingRows();
            desk.Type(1, -1, Length, "30");
            desk.Store.Inner.FailNext(WriteOutcome.Busy);
            desk.Type(2, -1, Length, "9");
            desk.Type(3, -2, Pile, "P3");
            Assert.Equal(new[] { 1, 2, -1, -2 }, desk.Session.Rows);
            Assert.Contains("9.0", desk.Cell(-1, Length));
        }

        [Fact]
        public void A_name_typed_again_after_a_clear_stays_when_the_insert_is_refused()
        {
            var desk = TakingRows();
            desk.Store.Inner.FailNext(WriteOutcome.Busy, 2);
            desk.Type(1, -1, Pile, "P4");
            desk.Clear(2, (-1, Pile));
            desk.Type(3, -1, Pile, "P4");
            desk.Store.Inner.FailNext(WriteOutcome.Conflict);
            desk.Edits.RetryPending();
            desk.Type(4, -1, Cover, "9");
            while (desk.Later.Count > 0) desk.Later.Dequeue()();
            desk.Edits.RetryPending();
            while (desk.Later.Count > 0) desk.Later.Dequeue()();
            Assert.Equal((T("P4"), N(9)), (desk.Held(Pile, 2), desk.Held(Cover, 2)));
        }

        [Fact]
        public void The_first_value_inserts_and_the_second_changes_the_same_row()
        {
            var desk = TakingRows();
            desk.Type(1, -1, Pile, "P3");
            desk.Type(2, -1, Length, "30");
            Assert.Equal(new[] { 1, 2, -1 }, desk.Session.Rows);
            Assert.Equal((2, "Edit Length", N(30)), (desk.Writes, desk.Edits.UndoDescription, desk.Held(Length, 2)));
        }

        [Fact]
        public void A_refused_number_is_no_value_of_the_insert()
        {
            var desk = TakingRows();
            desk.Type(1, -1, Length, "x");
            Assert.Equal(0, desk.Writes);
            desk.Type(2, -1, Pile, "P3");
            Assert.True(desk.Held(Length, 2).IsBlank);
            Assert.Contains("x Refused", desk.Cell(-1, Length));
            desk.Type(3, -1, Length, "30");
            Assert.Equal(N(30), desk.Held(Length, 2));
        }

        [Fact]
        public void A_cleared_line_can_start_again_and_a_blank_line_never_started()
        {
            var desk = TakingRows();
            desk.Type(1, -2, Length, "x");
            desk.Type(2, -2, Length, "");
            Assert.Equal("3 Written: ", Assert.Single(desk.Type(3, -1, Pile, " ")));
            Assert.Equal(new[] { 1, 2 }, desk.Session.Rows);
            Assert.Equal(0, desk.Writes);
            desk.Type(4, -2, Pile, "P4");
            desk.Type(5, -1, Length, "30");
            Assert.Equal(new[] { 1, 2, -2, -1 }, desk.Session.Rows);
            Assert.True(desk.Held(Pile, 3).IsBlank);
        }

        [Fact]
        public void A_new_row_draft_survives_read_only_and_closes_on_typing()
        {
            var desk = TakingRows();
            desk.Session.Draft(-1, Pile, "P");
            Assert.Equal("-1.Pile=P", desk.Open);
            Assert.Equal(2, desk.Session.Rows.Count);
            desk.Edits.ReadOnly = true;
            Assert.Equal("none", desk.Open);
            desk.Edits.ReadOnly = false;
            Assert.Equal("-1.Pile=P", desk.Open);
            desk.Type(1, -1, Pile, "P3");
            Assert.Equal("none", desk.Open);
        }

        [Fact]
        public void Undo_loses_the_id_even_after_redo()
        {
            var desk = TakingRows();
            desk.Type(1, -1, Pile, "P3");
            desk.Edits.Undo();
            desk.Edits.Redo();
            Assert.Equal(new[] { 1, 2, 3 }, desk.Session.Rows);
            Assert.Contains("deleted", Assert.Single(desk.Type(2, -1, Length, "9")));
        }

        [Fact]
        public void A_thrown_insert_keeps_the_name_and_can_be_sent_again()
        {
            var desk = TakingRows();
            desk.Store.ThrowNext = true;
            Assert.Throws<InvalidOperationException>(() => desk.Type(1, -1, Pile, "P3"));
            Assert.Contains("P3", desk.Cell(-1, Pile));
            Assert.Equal(CellState.Refused, desk.Told.Last().Became);
            desk.Type(2, -1, Pile, "P3");
            Assert.Equal(T("P3"), desk.Held(Pile, 2));
        }

        [Fact]
        public void Add_copies_the_last_value_and_only_typing_writes()
        {
            var desk = TakingRows();
            Assert.Equal(3, desk.Session.Add());
            Assert.Equal(4, desk.Session.Add());
            Assert.True(desk.Session.HoldsTyped);
            Assert.False(desk.Session.IsTyping);
            Assert.Null(desk.Session.WhyNotFinished);
            Assert.Null(desk.Told.Last().Number);
            Assert.Equal(RowState.New, desk.Told.Last().States[4].State);
            Assert.Equal("4.Length=12.0<12>", desk.Cell(4, Length));
            Assert.Equal("4.Pile=", desk.Cell(4, Pile));
            desk.Clear(1, (4, Length));
            // The user asked for the row and can stand in it: it goes when it is deleted.
            Assert.Equal(new[] { 1, 2, 3, 4 }, desk.Session.Rows);
            Assert.Equal(0, desk.Writes);
            desk.Type(2, 3, Pile, "P3");
            Assert.Equal((1, T("P3"), N(12)), (desk.Writes, desk.Held(Pile, 2), desk.Held(Length, 2)));
        }

        [Theory]
        [InlineData(" ")]
        [InlineData("P3")]
        [InlineData("P1")]
        public void Delete_retires_the_line_even_if_it_never_reached_the_project(string name)
        {
            var desk = TakingRows();
            desk.Type(1, -1, Pile, name);
            desk.Session.Delete(2, new[] { -1 });
            int calls = desk.Writes;
            Assert.Contains("deleted", Assert.Single(desk.Type(3, -1, Length, "9")));
            Assert.Equal(calls, desk.Writes);
            Assert.Equal(new[] { 1, 2 }, desk.Session.Rows);
        }

        [Fact]
        public void Rows_beside_wait_for_the_first_name_even_when_the_insert_is_busy()
        {
            int calls = 0, written = 0;
            var desk = new Desk(part => part.WithWords(new TablePartWords("Add", "New", "Empty")).WithAddCopyingLast()
                .WithRowsBeside(copy =>
                {
                    calls++;
                    copy.Written += () => written++;
                    Assert.Equal(T("P2"), copy.Source[Pile]);
                    Assert.Equal(T("P3"), copy.Values[Pile]);
                    return new[] { new RowBeside(Caps, 1, new Dictionary<string, CellValue> { ["Cap"] = T("C2") }) };
                }));
            int id = desk.Session.Add();
            desk.Store.InsertsBeforeFail = 0;
            desk.Type(1, id, Length, "9");
            desk.Type(2, id, Pile, "P3");
            desk.Edits.RetryPending();
            Assert.Equal(0, calls);
            desk.Store.InsertsBeforeFail = 0;
            desk.Later.Dequeue()();
            Assert.Equal((1, 0), (calls, written));
            desk.Edits.RetryPending();
            Assert.Equal((1, 1), (calls, written));
            Assert.Equal(2, desk.Edits.Current.Tables[Caps].Rows.Count);
            desk.Type(3, id, Pile, "P4");
            desk.Type(4, -1, Pile, "P5");
            Paste(desk, -2, Pile, "P6\nP7", 5);
            Assert.Equal(1, calls);
        }

        [Fact]
        public void A_busy_insert_keeps_only_the_newest_length_for_the_later_turn()
        {
            var desk = TakingRows();
            desk.Store.InsertsBeforeFail = 0;
            desk.Type(1, -1, Pile, "P3");
            desk.Type(2, -1, Length, "9");
            desk.Type(3, -1, Length, "8");
            Assert.Equal(RowState.Adding, desk.Session.States[-1].State);
            Assert.Contains("Waiting", desk.Cell(-1, Length));
            Assert.Equal(new int?[] { 1, 2, 3 }, desk.Told.Where(a => a.Became == CellState.Waiting).Select(a => a.Number));
            desk.Edits.RetryPending();
            Assert.True(desk.Held(Length, 2).IsBlank);
            desk.Later.Dequeue()();
            Assert.Equal(new int?[] { 2, 1, 3 }, desk.Told.Where(a => a.Became == CellState.Written).Select(a => a.Number));
            Assert.Equal(("Edit", N(8)), (desk.Edits.UndoDescription, desk.Held(Length, 2)));
            desk.Edits.Undo();
            Assert.True(desk.Held(Length, 2).IsBlank);
        }

        [Fact]
        public void A_busy_nameless_insert_has_no_second_id_even_for_one_answer()
        {
            var desk = TakingRows();
            desk.Store.InsertsBeforeFail = 0;
            desk.Type(1, -1, Length, "9");
            desk.Edits.RetryPending();
            Assert.Equal(new[] { 1, 2, -1 }, desk.Session.Rows);
            Assert.Equal(1, desk.Writes);
            Assert.Single(desk.Told, a => a.Order != null);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void Deleting_during_insert_ends_every_edit_and_sends_no_length(bool conflict)
        {
            var desk = TakingRows();
            desk.Store.InsertsBeforeFail = 0;
            desk.Type(1, -1, Pile, "P3");
            desk.Type(2, -1, Length, "9");
            desk.Session.Delete(3, new[] { -1 });
            Assert.Contains("being deleted", Assert.Single(desk.Type(4, -1, Length, "7")));
            if (conflict) desk.Store.FailInserts = WriteOutcome.Conflict;
            desk.Edits.RetryPending();
            while (desk.Later.Count > 0) desk.Later.Dequeue()();
            Assert.Equal(new[] { 1, 2 }, desk.Session.Rows);
            Assert.Equal(conflict ? 0 : 2, desk.Writes);
            Assert.Equal(new int?[] { 1, 2, 3, 4 }, desk.Told.Where(a => a.Number != null && a.Became != CellState.Waiting).Select(a => a.Number).OrderBy(n => n));
        }

        [Fact]
        public void A_conflict_keeps_the_whole_row_without_claiming_somebody_elses_name()
        {
            var desk = TakingRows();
            desk.Store.InsertsBeforeFail = 0;
            desk.Type(1, -1, Pile, "P3");
            desk.Type(2, -1, Length, "9");
            desk.Store.FailInserts = WriteOutcome.Conflict;
            desk.Edits.RetryPending();
            Assert.NotNull(desk.Session.States[-1].Reason);
            Assert.Equal("-1.Pile=P3", desk.Cell(-1, Pile));
            Assert.Equal(new int?[] { 1, 2 }, desk.Told.Where(a => a.Became != CellState.Waiting && a.Number != null).Select(a => a.Number));
            desk.Store.FailInserts = null;
            desk.Type(3, -1, Cover, "4");
            Assert.Equal((T("P3"), N(9), N(4)), (desk.Held(Pile, 2), desk.Held(Length, 2), desk.Held(Cover, 2)));
            desk.Store.FailInserts = WriteOutcome.Conflict;
            desk.Type(4, -2, Pile, "P4");
            desk.Store.Inner.InsertRows(Schema, 3, new[] { new Dictionary<string, CellValue> { [Pile] = T("P4") } });
            desk.Edits.Reload();
            Assert.Equal(new[] { 1, 2, -1, 3, -2 }, desk.Session.Rows);
            Assert.Equal(RowState.New, desk.Session.States[-2].State);
        }

        [Fact]
        public void A_newer_name_survives_the_old_names_refusal()
        {
            var desk = TakingRows();
            // The service checks keys before calling the store. P1 becomes a duplicate during the wait.
            desk.Store.Inner.SetCell(Piles, 2, Pile, T("P0"));
            desk.Edits.Reload();
            desk.Store.InsertsBeforeFail = 0;
            desk.Type(1, -1, Pile, "P1");
            Assert.Equal(CellState.Waiting, desk.Told.Last().Became);
            desk.Type(2, -1, Pile, "P3");
            desk.Store.Inner.SetCell(Piles, 2, Pile, T("P1"));
            desk.Edits.RetryPending();
            Assert.Equal("-1.Pile=P3", desk.Cell(-1, Pile));
            Assert.Equal(RowState.New, desk.Session.States[-1].State);
            desk.Type(3, -1, Length, "9");
            Assert.Equal((T("P3"), N(9)), (desk.Held(Pile, 2), desk.Held(Length, 2)));
        }

        [Fact]
        public void Deleting_refuses_a_whole_clear_and_a_second_delete()
        {
            var desk = TakingRows();
            desk.Store.Inner.FailNext(WriteOutcome.Busy);
            desk.Session.Delete(1, new[] { 1 });
            Assert.Equal(RowState.Deleting, desk.Session.States[1].State);
            desk.Session.Delete(2, new[] { 1 });
            Assert.Equal("This row is already being deleted.", desk.Told.Last().Reason);
            Assert.False(desk.Session.IsTyping);
            Assert.Null(desk.Session.WhyNotFinished);
            desk.Clear(3, (2, Length), (1, Length));
            Assert.Equal("This row is being deleted, so it takes no changes.", desk.Told.Last().Reason);
            desk.Edits.RetryPending();
            Assert.Equal(new[] { 2 }, desk.Session.Rows);
            Assert.Equal(N(12), desk.Held(Length));
        }

        [Fact]
        public void Read_only_blocks_every_change_and_the_next_answer_reopens_the_line()
        {
            var desk = TakingRows();
            desk.Edits.ReadOnly = true;
            desk.Type(1, 1, Length, "5");
            desk.Clear(2, (1, Length));
            desk.Session.Delete(3, new[] { 1 });
            Assert.Equal(0, desk.Session.Add());
            Assert.Equal("Locked", desk.Session.AddReason);
            Assert.All(desk.Told, answer => Assert.Equal("Locked", answer.Reason));
            Assert.Equal("1.Length=11.0<11>", desk.Cell(1, Length));
            desk.Edits.ReadOnly = false;
            desk.Session.FollowReadOnly();
            Assert.Null(desk.Told.Last().Number);
            Assert.True(desk.Told.Last().AddChanged);
            Assert.Null(desk.Session.AddReason);
            Assert.Equal(0, desk.Writes);
        }

        [Theory]
        [InlineData("Length", "9")]
        [InlineData("Pile", "C-09")]
        public void The_first_insert_is_already_the_projects_when_the_second_waits(string header, string text)
        {
            var desk = TakingRows();
            desk.Session.Take(desk.Part.WithNewRow(read => new NewRowFill(new Dictionary<string, CellValue>(), read.Placed.Count == 0 ? read.Table.BodyRowCount : 0)));
            desk.Store.InsertsBeforeFail = 1;
            desk.Session.InsertRows(1, new[] { (-1, Pile, T("C-05")), (-2, Pile, T("C-06")) });
            Assert.Equal(RowState.Written, desk.Session.States[-1].State);
            Assert.Equal(RowState.Adding, desk.Session.States[-2].State);
            desk.Type(2, -1, header, text);
            desk.Edits.RetryPending();
            Assert.Equal(new[] { -2, 1, 2, -1 }, desk.Session.Rows);
            Assert.Equal(header == Pile ? T(text) : N(9), desk.Held(header, 3));
            Assert.Equal(T("C-06"), desk.Held(Pile));
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void A_fitting_belongs_to_the_duct_where_it_began(bool draft)
        {
            using var project = DuctX.Sample(new Never());
            using var pages = ((IPagedProduct)new DuctX()).CreatePages(project, project.Open);
            TablesBody Body() => (TablesBody)pages.Body(DuctX.FittingsPage);
            var first = Body();
            using var session = new TableSession(project.Edits, first.Tables[0], new EditNumbers(), English);
            if (draft) session.Draft(-1, "Kind", "T");
            else session.Type(1, -1, "Kind", "Elbow");
            first.Choice.Choose("D-02");
            session.Take(Body().Tables[0]);
            session.Type(2, -1, "Kind", "Tee");
            var rows = project.Edits.Current.Tables["fittings"].Rows;
            Assert.Equal((T("D-01"), N(3), T("Tee")), (rows[2]["Duct"], rows[2]["No."], rows[2]["Kind"]));
            session.Take(first.Tables[0]);
            session.Delete(3, new[] { 1 });
            Assert.Equal(new[] { N(1), N(2) }, project.Edits.Current.Tables["fittings"].Rows.Select(r => r["No."]));
            session.Type(4, -2, "Kind", "Elbow");
            session.Type(5, -2, "Kind", "");
            Assert.DoesNotContain(-2, session.Rows);
        }

        [Theory]
        [InlineData("typed")]
        [InlineData("draft")]
        [InlineData("add")]
        [InlineData("paste")]
        public void A_new_row_goes_to_the_duct_it_was_begun_in_before_an_undo_was_seen(string how)
        {
            using var project = DuctX.Sample(new Never());
            using var pages = ((IPagedProduct)new DuctX()).CreatePages(project, project.Open);
            TablesBody Body() => (TablesBody)pages.Body(DuctX.FittingsPage);
            CellValue[] Typed(TableSession session, int edit, int row)
            {
                session.Type(edit, row, "Kind", "Tee");
                RowSnapshot made = project.Edits.Current.Tables["fittings"].Rows.Last();
                return new[] { made["Duct"], made["Kind"] };
            }
            var first = Body();
            using var session = new TableSession(project.Edits, first.Tables[0], new EditNumbers(), English);
            first.Choice.Choose("D-02");
            session.Take(Body().Tables[0], other: true);
            // The page still shows D-01, and its new-row line has the id that it gave it there.
            if (how == "paste")
            {
                session.Paste(1, new[] { -1 }, new[] { "Kind" }, new CopiedText("Tee\nDamper", null, false, false));
                Assert.Equal(new[] { (T("D-01"), N(3)), (T("D-01"), N(4)) }, project.Edits.Current.Tables["fittings"].Rows.Skip(2).Select(r => (r["Duct"], r["No."])));
                return;
            }
            if (how == "draft") session.Draft(-1, "Kind", "T");
            if (how == "add") session.Add(1, -1);
            Assert.Equal(new[] { T("D-01"), T("Tee") }, Typed(session, 2, -1));
            // Once it shows D-02, it goes on below the lowest id that it was told.
            Assert.Equal(new[] { T("D-02"), T("Tee") }, Typed(session, 3, session.LowestRow - 1));
        }

        [Fact]
        public void Movement_alone_tells_only_the_sheet_row()
        {
            var desk = TakingRows();
            int moved = 0;
            desk.Session.Moved += (_, _) => moved++;
            desk.Store.Inner.Remove(Piles);
            desk.Store.Inner.Add(Piles, "Piles", 8, new[] { Pile, Length, Cover }, new[] { new[] { T("P1"), N(11), CellValue.Empty }, new[] { T("P2"), N(12), CellValue.Empty } });
            desk.Edits.Reload();
            Assert.Equal((1, 9), (moved, desk.Session.SheetRowOf(1)));
            Assert.Empty(desk.Told);
        }

        [Fact]
        public void An_insert_at_five_hundred_rows()
        {
            var desk = new Desk(part => part.WithWords(new TablePartWords("Add", "New", "Empty")),
                Enumerable.Range(1, 500).Select(i => new[] { T("P" + i), N(i), CellValue.Empty }).ToArray());
            var time = System.Diagnostics.Stopwatch.StartNew();
            desk.Session.Type(1, -1, Pile, "P501");
            time.Stop();
            Console.WriteLine("Type at 500 rows took " + time.Elapsed.TotalMilliseconds + " ms");
            Assert.Equal(501, desk.Session.Rows.Count);
        }

        [Fact]
        public void A_duplicate_name_is_refused_in_its_cell_and_can_be_corrected()
        {
            var desk = TakingRows();
            desk.Type(1, -1, Pile, "P1");
            Assert.Contains("P1 Refused", desk.Cell(-1, Pile));
            desk.Type(2, -1, Pile, "P3");
            Assert.Equal((1, T("P3")), (desk.Writes, desk.Held(Pile, 2)));
        }

        [Fact]
        public void A_refused_delete_leaves_words_until_the_next_change()
        {
            var desk = TakingRows();
            desk.Store.Inner.FailNext(WriteOutcome.Conflict);
            desk.Session.Delete(1, new[] { 1, 2 });
            Assert.NotNull(desk.Session.States[1].Reason);
            Assert.NotNull(desk.Session.States[2].Reason);
            desk.Type(2, 1, Length, "20");
            Assert.Null(desk.Session.States[1].Reason);
            desk.Session.Delete(3, new[] { 1, 1, 2, 100 });
            Assert.Empty(desk.Session.Rows);
            Assert.Equal("Delete rows", desk.Edits.UndoDescription);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void A_draft_belongs_to_the_choice_it_began_under(bool add)
        {
            var desk = TakingRows();
            TablePart For(string type) => desk.Part.Showing(row => row[Pile] == T(type), type);
            desk.Session.Take(For("P1"));
            int row = add ? desk.Session.Add() : -1;
            desk.Session.Draft(row, Length, "11.");
            Assert.NotNull(desk.Session.Open);
            desk.Session.Take(For("P2"));
            Assert.Null(desk.Session.Open);
            Assert.Equal(new[] { 2 }, desk.Session.Rows);
            desk.Session.Take(For("P1"));
            Assert.Equal("11.", desk.Session.Open.Text);
            if (add)
            {
                Assert.Contains(row, desk.Session.Rows);
                Assert.Contains("11", desk.Cell(row, Length));
            }
            Assert.Equal(0, desk.Writes);
        }

        [Fact]
        public void The_lowest_id_is_shared_and_a_filter_only_hides_saved_rows()
        {
            var desk = TakingRows();
            desk.Session.Take(desk.Part.Showing(r => r[Pile] == T("P1")));
            desk.Session.Draft(2, Length, "x");
            Assert.Null(desk.Session.Open);
            desk.Store.InsertsBeforeFail = 0;
            desk.Type(1, -2, Pile, "P3");
            Assert.Equal(new[] { 1, -2 }, desk.Session.Rows);
            desk.Edits.RetryPending();
            Assert.Equal(new[] { 1 }, desk.Session.Rows);
            Assert.Equal(-2, desk.Numbers.LowestRow);
            desk.Numbers.ReceiveRow(-7);
            desk.Session.Draft(-3, Pile, "P");
            Assert.Equal(-7, desk.Numbers.LowestRow);
        }

        [Fact]
        public void Clearing_an_insert_that_waits_never_sets_a_cell_of_row_zero()
        {
            var desk = TakingRows();
            desk.Store.InsertsBeforeFail = 0;
            desk.Type(1, -1, Pile, "P3");
            desk.Type(2, -1, Length, "8");
            desk.Clear(3, (-1, Length));
            desk.Edits.RetryPending();
            while (desk.Later.Count > 0) desk.Later.Dequeue()();
            Assert.True(desk.Held(Length, 2).IsBlank);
            Assert.Equal(N(11), desk.Held(Length));
            Assert.Equal(3, desk.Told.Count(a => a.Became == CellState.Written));
        }

        [Fact]
        public void Delete_between_the_insert_and_later_turn_is_sent_only_once()
        {
            var desk = TakingRows();
            desk.Store.InsertsBeforeFail = 0;
            desk.Type(1, -1, Pile, "P3");
            desk.Type(2, -1, Length, "9");
            desk.Edits.RetryPending();
            desk.Store.Inner.FailNext(WriteOutcome.Busy);
            desk.Session.Delete(3, new[] { -1 });
            desk.Later.Dequeue()();
            Assert.Single(desk.Edits.Pending);
            desk.Edits.RetryPending();
            Assert.Single(desk.Told, a => a.Number == 3 && a.Became == CellState.Written);
            Assert.Single(desk.Told, a => a.Number == 2 && a.Became == CellState.Written);
        }

        [Fact]
        public void A_name_typed_while_a_nameless_insert_waits_reaches_that_same_row()
        {
            var desk = TakingRows();
            desk.Store.InsertsBeforeFail = 0;
            desk.Type(1, -1, Length, "9");
            desk.Type(2, -1, Pile, "P3");
            desk.Edits.RetryPending();
            Assert.Equal(new[] { 1, 2, -1 }, desk.Session.Rows);
            desk.Later.Dequeue()();
            Assert.Equal((T("P3"), N(9)), (desk.Held(Pile, 2), desk.Held(Length, 2)));
            Assert.Equal(new[] { 1, 2, -1 }, desk.Session.Rows);
        }

        [Fact]
        public void A_refused_mixed_clear_keeps_the_unsaved_copy()
        {
            var desk = TakingRows();
            int added = desk.Session.Add();
            desk.Store.Inner.FailNext(WriteOutcome.Conflict);
            desk.Clear(1, (added, Length), (1, Length));
            Assert.Equal(CellState.Refused, desk.Told.Last().Became);
            Assert.Equal("3.Length=12.0<12>", desk.Cell(added, Length));
        }

        [Fact]
        public void A_new_value_before_the_posted_turn_replaces_the_waiting_one()
        {
            var desk = TakingRows();
            desk.Store.InsertsBeforeFail = 0;
            desk.Type(1, -1, Pile, "P3");
            desk.Type(2, -1, Length, "9");
            desk.Edits.RetryPending();
            desk.Type(3, -1, Length, "8");
            desk.Later.Dequeue()();
            Assert.Equal((2, N(8)), (desk.Writes, desk.Held(Length, 2)));
            Assert.Equal(new int?[] { 1, 2, 3 }, desk.Told.Where(a => a.Became == CellState.Written).Select(a => a.Number));
        }

        [Fact]
        public void A_table_without_add_and_a_table_without_a_key_explain_their_limits()
        {
            var desk = new Desk();
            Assert.Equal(0, desk.Session.Add());
            desk.Type(1, -1, Pile, "P3");
            Assert.Equal(CellState.Refused, desk.Told.Last().Became);
            Assert.Equal(0, desk.Writes);
            using var project = DuctX.Sample(new Never());
            using var session = new TableSession(project.Edits, new TablePart(DuctX.Settings), new EditNumbers(), English);
            Assert.Equal(new TableEditorWords().OneRowRule, session.DeleteReason(1));
            project.Edits.ReadOnly = true;
            Assert.Equal("The project is read-only, so the window only shows it.", session.DeleteReason(1));
        }

        [Fact]
        public void A_batch_cannot_reuse_an_id_or_start_part_way()
        {
            var desk = TakingRows();
            desk.Session.Delete(1, new[] { -1 });
            Assert.Throws<ArgumentException>(() => desk.Session.InsertRows(2, new[] { (-2, Pile, T("P3")), (-1, Pile, T("P4")) }));
            Assert.Equal(new[] { 1, 2 }, desk.Session.Rows);
            Assert.Equal(0, desk.Writes);
        }

        [Fact]
        public void A_delete_queued_after_an_insert_still_needs_its_session()
        {
            var desk = TakingRows();
            desk.Store.InsertsBeforeFail = 0;
            desk.Type(1, -1, Pile, "P3");
            desk.Session.Delete(2, new[] { -1 });
            desk.Edits.RetryPending();
            Assert.True(desk.Session.HoldsTyped);
            desk.Later.Dequeue()();
            Assert.False(desk.Session.HoldsTyped);
        }

        private static string Said(ShownCell cell) =>
            cell.Row + "." + cell.Header + "=" + cell.Text + (cell.Opens == cell.Text ? "" : "<" + cell.Opens + ">") +
            (cell.State == CellState.Written ? "" : " " + cell.State) + (cell.Reason == null ? "" : " [" + cell.Reason + "]" + (cell.Held == null ? "" : " beside " + cell.Held)) + (cell.Mark == null ? "" : " !" + cell.Mark.Text);

        // "4 Waiting: 1.Length=12.0<12> Waiting; 1.Double=24", with the rows' ids where they changed.
        private static string Said(TableAnswer answer) =>
            (answer.Number.HasValue ? answer.Number + " " + answer.Became : "read") + (answer.Reason == null ? "" : " [" + answer.Reason + "]") + ": " +
            string.Join("; ", answer.Cells.Select(Said)) + (answer.Order == null ? "" : " rows " + string.Join(",", answer.Order)) +
            string.Concat(answer.RowMarks.Select(mark => " row " + mark.Key + " !" + mark.Value?.Text)) + string.Concat(answer.HeaderMarks.Select(mark => " column " + mark.Key + " !" + mark.Value?.Text)) +
            (answer.Problems == null ? "" : " table: " + string.Join("; ", answer.Problems.Select(problem => problem.Key + " " + problem.Message)));

        [Fact]
        public void Taking_back_a_refusal_closes_only_its_cell_without_a_step()
        {
            var desk = new Desk();
            desk.Type(1, 1, Length, "12,5");
            desk.Session.Draft(1, Length, "x");
            Assert.Equal("2 Written: 1.Length=11.0<11>", Assert.Single(desk.During(() => desk.Session.TakeBack(2, 1, Length))));
            Assert.Null(desk.Session.Open);
            desk.Session.Draft(2, Length, "keep");
            Assert.Equal("3 Written: 1.Length=11.0<11>", Assert.Single(desk.During(() => desk.Session.TakeBack(3, 1, Length))));
            Assert.Equal("2.Length=keep", desk.Open);
            Assert.Equal(0, desk.Writes);
            Assert.Null(desk.Edits.UndoDescription);
            Assert.Equal(3, desk.Session.HighestEdit);
        }

        [Fact]
        public void Taking_back_a_refusal_leaves_the_older_value_waiting()
        {
            var desk = new Desk();
            desk.Store.WritesBeforeFail = 0;
            desk.Type(1, 1, Length, "20");
            desk.Type(2, 1, Length, "x");
            Assert.Equal("3 Written: 1.Length=20.0<20> Waiting", Assert.Single(desk.During(() => desk.Session.TakeBack(3, 1, Length))));
            Assert.Single(desk.Edits.Pending);
            Assert.Equal("1 Written: 1.Length=20.0<20>", Assert.Single(desk.During(() => desk.Edits.RetryPending())));
            Assert.Equal(N(20), desk.Held(Length));
        }

        [Fact]
        public void Taking_back_on_a_deleted_row_is_refused()
        {
            var desk = new Desk();
            desk.Store.Inner.DeleteRows(Schema, new[] { new RowRef("P1", 2) });
            desk.Edits.Reload();
            Assert.Equal("1 Refused [" + Gone + "]: ", Assert.Single(desk.During(() => desk.Session.TakeBack(1, 1, Length))));
        }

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

        [Theory]
        [InlineData(Length, "20", "2:/20.0/75 1:/50!/75")]
        // A row that holds nothing any more is no row of the table.
        [InlineData(Cover, "", "1:/11.0/50!")]
        public void A_row_with_no_name_stays_when_its_edit_is_refused_as_another_is_written(string header, string text, string table)
        {
            var desk = new Desk(null, Line(null, 11), Line(null, 12));
            desk.Store.Inner.FailNext(WriteOutcome.Busy);
            desk.Type(1, 1, header, "50");
            desk.Store.Inner.MoveRow(Piles, 3, 2);
            desk.Store.Inner.FailNext(WriteOutcome.Conflict);

            string[] told = desk.Type(2, 2, Length, text);

            // The refusal names its own cell, and the text stays in it (#2308).
            Assert.Contains(told, answer => answer.StartsWith("1 Refused [") && answer.Contains("1." + header + "=50 Refused [Refused as asked (Conflict).]"));
            Assert.Contains(told, answer => answer.StartsWith("2 Written: "));
            Assert.Equal(table, Table(desk));
        }

        [Fact]
        public void A_row_with_no_name_stays_when_its_edit_is_refused_as_an_older_one_is_written()
        {
            var desk = new Desk(null, Line(null, 11), Line(null, 12));
            desk.Store.Inner.FailNext(WriteOutcome.Busy);
            desk.Type(1, 1, Length, "50");
            desk.Store.Inner.MoveRow(Piles, 3, 2);
            desk.Store.WritesBeforeFail = 1;
            desk.Store.FailWith = WriteOutcome.Conflict;

            string[] told = desk.Type(2, 2, Cover, "40");

            Assert.Contains(told, answer => answer.StartsWith("1 Written: 1.Length="));
            Assert.Contains(told, answer => answer.StartsWith("2 Refused [") && answer.Contains("2.Cover=40 Refused [Write refused as asked (Conflict).]"));
            Assert.Equal("2:/12.0/40! 1:/50.0/75", Table(desk));
        }

        [Fact]
        public void A_row_with_no_name_stays_when_its_write_is_not_read_back()
        {
            var desk = new Desk(null, Line(null, 11), Line(null, 12));
            desk.Store.Inner.FailNext(WriteOutcome.Busy);
            desk.Type(1, 1, Length, "50");
            desk.Store.Inner.MoveRow(Piles, 3, 2);
            desk.Shy.AfterWrite = () => desk.Shy.Unread = true;

            // The table shown is the moved one, as it was before the write.
            string[] told = desk.During(() => desk.Edits.RetryPending());

            Assert.Contains(told, answer => answer.StartsWith("1 Written: 1.Length="));
            Assert.Equal("2:/12.0/75 1:/50.0/75", Table(desk));

            desk.Shy.AfterWrite = () => { };
            desk.Shy.Unread = false;
            desk.Edits.Reload();
            Assert.Equal("2:/12.0/75 1:/50.0/75", Table(desk));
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

            // The two that still share it are marked, and this one no more.
            Assert.StartsWith("1 Written: 2.Pile=P9 row 1 !Error: ", Assert.Single(desk.Type(1, 2, Pile, "P9")));
            Assert.Equal(new[] { 1, 3 }, desk.Session.RowMarks.Keys.OrderBy(row => row));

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
            Assert.Equal("1.Length=16 !Error: 'Length' needs a number, not the text '16'.", desk.Cell(1, Length));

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

        // ---- Clear ----

        [Theory]
        [InlineData(1)]
        [InlineData(2)]
        public void Empty_saved_row_keeps_only_the_cursor_end_of_a_clear(int cursor)
        {
            var desk = new Desk(null, new[] { CellValue.Empty, N(11), N(60) },
                new[] { CellValue.Empty, N(12), N(70) }, Line("P3", 13));
            desk.Session.SelectRow(cursor);
            desk.Clear(1, (1, Length), (1, Cover), (2, Length), (2, Cover));
            Assert.Equal(new[] { cursor, 3 }, desk.Session.Rows);
            Assert.Single(desk.Edits.Current.Tables[Piles].Rows);
            desk.Session.SelectRow(3);
            Assert.Equal(new[] { 3 }, desk.Session.Rows);
            Assert.Equal(1, desk.Writes);
            desk.Edits.Undo();
            Assert.Equal(3, desk.Session.Rows.Count);
            Assert.Equal((N(11), N(70)), (desk.Held(Length), desk.Held(Cover, 1)));
        }

        [Theory]
        [InlineData("Note")]
        [InlineData(Length)]
        public void Empty_saved_row_with_a_value_the_window_does_not_show_stays(string hidden)
        {
            var store = new InMemoryTableStore(new NoHash());
            store.Add(Piles, "Piles", 1, new[] { Pile, Length, Cover, hidden }, new[]
            {
                new[] { T("P1"), N(11), CellValue.Empty, CellValue.Empty },
                new[] { CellValue.Empty, N(12), CellValue.Empty, N(99) }
            });
            var edits = new EditService(new[] { Schema }, store, new NoHash());
            edits.Reload();
            using var session = new TableSession(edits, new TablePart(Schema), new EditNumbers(), English);
            session.SelectRow(2);
            session.Clear(1, new[] { (2, Length) });
            var rows = edits.Current.Tables[Piles].Rows;
            Assert.Equal((CellValue.Empty, N(99)), (rows[1].At(1), rows[1].At(3)));
            session.SelectRow(1);
            Assert.Equal(new[] { 1, 2 }, session.Rows);
            edits.Undo();
            Assert.Equal((N(12), N(99)), (edits.Current.Tables[Piles].Rows[1].At(1), edits.Current.Tables[Piles].Rows[1].At(3)));
        }

        [Fact]
        public void Empty_saved_row_waits_for_what_was_typed_beside_it()
        {
            var desk = new Desk(null, Line("P1", 11), Line(null, 12));
            desk.Session.SelectRow(2);
            desk.Store.Inner.FailNext(WriteOutcome.Busy, 2);
            desk.Type(1, 2, Cover, "7");
            Assert.Equal(CellState.Waiting, desk.Told.Last().Became);
            desk.Clear(2, (2, Length));
            for (int i = 0; i < 4; i++) desk.Edits.RetryPending();
            Assert.Equal((CellValue.Empty, N(7)), (desk.Held(Length, 1), desk.Held(Cover, 1)));
            Assert.Equal(new[] { 1, 2 }, desk.Session.Rows);
        }

        [Fact]
        public void A_named_row_cleared_whole_is_refused_and_stays()
        {
            var desk = new Desk(null, Line("P1", 11), Line("P2", 12));
            desk.Session.SelectRow(2);
            desk.Clear(1, (2, Pile), (2, Length));
            Assert.Equal(CellState.Refused, desk.Told.Single(t => t.Number == 1).Became);
            Assert.Equal((T("P2"), N(12)), (desk.Held(Pile, 1), desk.Held(Length, 1)));
        }

        [Fact]
        public void Empty_saved_row_does_not_take_a_row_that_comes_to_its_place()
        {
            var desk = new Desk(null, Line("P1", 11), Line(null, 12));
            desk.Session.SelectRow(2);
            desk.Clear(1, (2, Length));
            desk.Store.Inner.InsertRows(Schema, 1, new[] { new Dictionary<string, CellValue> { [Length] = N(99) } });
            desk.Edits.Reload();
            Assert.Equal("2.Length=", desk.Cell(2, Length));
            Assert.Equal(3, desk.Session.Rows.Count);
            desk.Type(2, 2, Length, "14");
            Assert.Equal(new[] { 11.0, 14, 99 }, desk.Edits.Current.Tables[Piles].Rows.Select(r => r[Length].Number).OrderBy(n => n));
        }

        [Fact]
        public void Empty_saved_row_in_a_mixed_clear_is_one_undo_step()
        {
            var desk = new Desk(null, Line(null, 11), Line("P2", 12));
            desk.Session.SelectRow(1);
            desk.Clear(1, (1, Length), (2, Length));
            Assert.Equal(new[] { 1, 2 }, desk.Session.Rows);
            Assert.Equal("2.Length=", desk.Cell(2, Length));
            Assert.Equal(1, desk.Edits.Current.Tables[Piles].BodyRowCount);
            desk.Edits.Undo();
            Assert.Equal(new[] { 1, 2 }, desk.Session.Rows);
            Assert.Equal((N(11), N(12)), (desk.Held(Length), desk.Held(Length, 1)));
        }

        [Fact]
        public void Empty_saved_row_refused_by_the_store_keeps_its_value()
        {
            var desk = new Desk(null, Line(null, 11));
            desk.Session.SelectRow(1);
            desk.Store.Inner.FailNext(WriteOutcome.Conflict);
            desk.Clear(1, (1, Length));
            desk.Session.SelectRow(0);
            Assert.Equal(CellState.Refused, desk.Told.Single(t => t.Number == 1).Became);
            Assert.Equal(RowState.Written, desk.Session.States[1].State);
            Assert.Equal(N(11), desk.Held(Length));
        }

        [Fact]
        public void Empty_saved_row_stays_between_its_neighbours_through_a_read_and_retyping()
        {
            var desk = new Desk(null, Line("P1", 11), Line(null, 12), Line("P3", 13));
            desk.Session.SelectRow(2);
            desk.Type(1, 2, Length, "");
            desk.Edits.Reload();
            Assert.Equal(new[] { 1, 2, 3 }, desk.Session.Rows);
            Assert.Equal("2.Length=", desk.Cell(2, Length));
            desk.Type(2, 2, Length, "14");
            Assert.Equal(new[] { 1, 2, 3 }, desk.Session.Rows);
            Assert.Equal((N(14), N(13)), (desk.Held(Length, 1), desk.Held(Length, 2)));
        }

        [Fact]
        public void Empty_saved_row_does_not_renumber_or_extend_later_zones()
        {
            // Cage without a chosen type: the number is editable and an incomplete key has no name.
            var schema = new TableSchema("zones", "Zones", new[] { "Type", "No." }, new[]
            {
                new ColumnSpec("Type", ColumnType.Text, true),
                new ColumnSpec("No.", ColumnType.Number, true),
                new ColumnSpec(Length, ColumnType.Number, false)
            }, new TableSheetLayout("Zones"));
            var store = new InMemoryTableStore(new NoHash());
            store.Add("zones", "Zones", 1, new[] { "Type", "No.", Length }, new[]
            {
                new[] { T("A"), N(1), N(10) },
                new[] { CellValue.Empty, N(2), N(20) },
                new[] { T("A"), N(3), N(30) },
                new[] { T("A"), N(4), N(40) }
            });
            var edits = new EditService(new[] { schema }, store, new NoHash());
            edits.Reload();
            IReadOnlyList<CellValue> Spans(IReadOnlyList<TableEditorRow> rows)
            {
                double end = 0;
                return rows.Select(r =>
                {
                    if (r["Type"] != T("A") || r[Length].IsBlank) return CellValue.Empty;
                    double start = end;
                    end += r[Length].Number;
                    return T($"{start}–{end}");
                }).ToArray();
            }
            var part = new TablePart(schema).WithDerived(new[] { new DerivedColumn("From–to", Length, Spans) });
            using var session = new TableSession(edits, part, new EditNumbers(), English);
            string Cell(int id, string header) => session.CellsOf(id).Single(c => c.Header == header).Text;
            void LaterZones()
            {
                Assert.Equal(("3", "10–40"), (Cell(3, "No."), Cell(3, "From–to")));
                Assert.Equal(("4", "40–80"), (Cell(4, "No."), Cell(4, "From–to")));
            }
            LaterZones();
            session.SelectRow(2);
            session.Clear(1, new[] { (2, Length), (2, "No.") });
            Assert.Equal(new[] { 1, 2, 3, 4 }, session.Rows);
            LaterZones();
            session.SelectRow(3);
            Assert.Equal(new[] { 1, 3, 4 }, session.Rows);
            LaterZones();
        }

        [Fact]
        public void Selected_cells_are_emptied_in_one_step()
        {
            var desk = new Desk();

            Assert.Equal(new[] { "1 Written: 1.Length=; 2.Length=; 1.Double=; 2.Double=" }, desk.Clear(1, (1, Length), (2, Length), (2, Cover), (1, Double), (9, Length)));
            Assert.Equal((1, "Clear"), (desk.Writes, desk.Edits.UndoDescription));
            Assert.True(desk.Held(Length).IsBlank && desk.Held(Length, 1).IsBlank);

            // One alone is named as a typed one is.
            desk.Type(2, 2, Cover, "60");
            desk.Clear(3, (2, Cover), (2, "cover "));
            Assert.Equal("Edit Cover", desk.Edits.UndoDescription);
            // None left to empty: answered, and nothing is written.
            int writes = desk.Writes;
            Assert.Equal(new[] { "4 Written: " }, desk.Clear(4, (2, Cover), (1, Double), (9, Length)));
            Assert.Equal((writes, 4), (desk.Writes, desk.Numbers.Highest));
            Assert.Throws<ArgumentOutOfRangeException>(() => desk.Session.Clear(4, new[] { (1, Length) }));
            Assert.Throws<ArgumentException>(() => desk.Session.Clear(5, new[] { (1, "Width") }));
            Assert.Equal(4, desk.Numbers.Highest);
        }

        [Fact]
        public void A_refused_clear_leaves_every_cell_and_says_why_on_the_one_that_refused_it()
        {
            var desk = new Desk();
            desk.Type(1, 1, Cover, "60");
            desk.Type(2, 1, Length, "x");
            int writes = desk.Writes;

            Assert.Equal(new[] { "3 Refused ['Pile' is empty, so the row has no key.]: 1.Pile=P1 Refused ['Pile' is empty, so the row has no key.]; 1.Length=x Refused ['Length' needs a number, not the text 'x'.] beside 11; 1.Cover=60" },
                         desk.Clear(3, (1, Pile), (1, Length), (1, Cover)));
            Assert.Equal((writes, N(11), "1.Double=22"), (desk.Writes, desk.Held(Length), desk.Cell(1, Double)));

            // The reason goes with the next edit of the cell.
            Assert.Equal(new[] { "4 Written: 1.Pile=P1" }, desk.Type(4, 1, Pile, "P1"));
        }

        [Fact]
        public void A_refused_text_goes_with_a_clear_and_the_value_under_it_too()
        {
            var desk = new Desk();
            desk.Type(1, 1, Cover, "x");
            Assert.Equal(new[] { "2 Written: 1.Cover=75<>" }, desk.Clear(2, (1, Cover)));
            Assert.Equal(0, desk.Writes);

            desk.Type(3, 1, Length, "x");
            Assert.Equal(new[] { "4 Written: 1.Length=; 1.Double=" }, desk.Clear(4, (1, Length)));
            Assert.True(desk.Held(Length).IsBlank);
        }

        [Fact]
        public void A_clear_that_waits_ends_for_all_its_cells_and_a_newer_text_keeps_its_own()
        {
            var desk = new Desk();
            desk.Store.Inner.FailNext(WriteOutcome.Busy, 2);
            Assert.Equal(new[] { "1 Waiting: 1.Length= Waiting; 2.Length= Waiting; 1.Double=; 2.Double=" }, desk.Clear(1, (1, Length), (2, Length)));
            // Blank already, and not written: this one takes the cell over.
            Assert.Equal(new[] { "2 Waiting: 1.Length= Waiting" }, desk.Clear(2, (1, Length)));
            desk.Type(3, 2, Length, "20");

            desk.Edits.RetryPending();
            Assert.Equal(new[] { 1, 2, 3 }, desk.Told.Where(answer => answer.Became == CellState.Written).Select(answer => answer.Number.Value));
            Assert.True(desk.Held(Length).IsBlank);
            Assert.Equal((N(20), "2.Length=20.0<20>"), (desk.Held(Length, 1), desk.Cell(2, Length)));
        }

        [Fact]
        public void A_clear_refused_late_gives_every_value_back()
        {
            var desk = new Desk();
            desk.Type(1, 2, Length, "x");
            desk.Store.Inner.FailNext(WriteOutcome.Busy);
            desk.Clear(2, (1, Length), (2, Length));
            Assert.Equal("2.Length= Waiting", desk.Cell(2, Length));
            desk.Store.Inner.FailNext(WriteOutcome.Conflict);
            desk.Edits.RetryPending();

            Assert.Equal(CellState.Refused, desk.Told.Last(answer => answer.Number == 2).Became);
            Assert.StartsWith("1.Length=11.0<11> Refused [", desk.Cell(1, Length));
            Assert.StartsWith("2.Length=x Refused [", desk.Cell(2, Length));
            Assert.Equal((N(11), N(12)), (desk.Held(Length), desk.Held(Length, 1)));
        }

        [Fact]
        public void A_store_that_throws_on_a_clear_leaves_every_value()
        {
            var desk = new Desk();
            desk.Store.ThrowNext = true;
            Assert.ThrowsAny<Exception>(() => desk.Session.Clear(1, new[] { (1, Length), (2, Length) }));
            Assert.Equal("1 Refused [The change could not be saved.]: 1.Length=11.0<11> Refused [The change could not be saved.]; 2.Length=12.0<12> Refused [The change could not be saved.]", Said(Assert.Single(desk.Told)));
        }

        [Fact]
        public void A_clear_refused_late_takes_nothing_from_a_newer_text()
        {
            var desk = new Desk();
            desk.Type(1, 2, Length, "x");
            desk.Store.Inner.FailNext(WriteOutcome.Busy, 2);
            desk.Clear(2, (1, Length), (2, Length));
            desk.Type(3, 2, Length, "50");
            desk.Store.Inner.FailNext(WriteOutcome.Conflict);
            desk.Edits.RetryPending();

            Assert.StartsWith("1.Length=11.0<11> Refused [", desk.Cell(1, Length));
            Assert.Equal(("2.Length=50.0<50>", N(50)), (desk.Cell(2, Length), desk.Held(Length, 1)));
            Assert.Equal(CellState.Written, desk.Told.Last(answer => answer.Number == 3).Became);
        }

        [Fact]
        public void A_clear_refused_at_once_leaves_the_cell_to_the_edit_that_waits()
        {
            var desk = new Desk();
            desk.Store.Inner.FailNext(WriteOutcome.Busy);
            desk.Type(1, 1, Length, "20");
            desk.Clear(2, (1, Length), (1, Pile));
            Assert.Equal(("1.Length=20.0<20> Waiting", CellState.Refused), (desk.Cell(1, Length), desk.Told.Last().Became));

            desk.Store.Inner.FailNext(WriteOutcome.Conflict);
            desk.Edits.RetryPending();
            Assert.StartsWith("1.Length=20 Refused [", desk.Cell(1, Length));
            Assert.Equal((1, CellState.Refused), (desk.Told.Last().Number.Value, desk.Told.Last().Became.Value));
        }

        [Fact]
        public void A_clear_over_two_that_wait_is_refused_whole()
        {
            var desk = new Desk();
            desk.Store.Inner.FailNext(WriteOutcome.Busy, 3);
            desk.Clear(1, (1, Length));
            desk.Clear(2, (2, Length));
            desk.Clear(3, (1, Length), (2, Length));
            desk.Store.Inner.FailNext(WriteOutcome.Conflict);
            desk.Edits.RetryPending();

            Assert.Equal(CellState.Refused, desk.Told.Last(answer => answer.Number == 3).Became);
            Assert.All(new[] { 1, 2, 3 }, number => Assert.NotEqual(CellState.Waiting, desk.Told.Last(answer => answer.Number == number).Became));
            Assert.Equal((N(11), N(12)), (desk.Held(Length), desk.Held(Length, 1)));
            Assert.StartsWith("1.Length=11.0<11> Refused [", desk.Cell(1, Length));
            Assert.StartsWith("2.Length=12.0<12> Refused [", desk.Cell(2, Length));
        }

        [Fact]
        public void A_second_clear_refused_late_gives_back_the_text_that_was_refused_before_it()
        {
            var desk = new Desk();
            desk.Store.Inner.FailNext(WriteOutcome.Busy, 2);
            desk.Clear(1, (1, Length));
            desk.Type(2, 1, Length, "x");
            desk.Clear(3, (1, Length));
            Assert.Equal("1.Length= Waiting", desk.Cell(1, Length));
            desk.Store.Inner.FailNext(WriteOutcome.Conflict);
            desk.Edits.RetryPending();
            Assert.Equal("1.Length=x Refused ['Length' needs a number, not the text 'x'.] beside 11", desk.Cell(1, Length));
        }

        [Fact]
        public void A_text_that_waited_is_given_back_when_the_clear_that_took_its_place_is_refused()
        {
            var desk = new Desk();
            desk.Store.Inner.FailNext(WriteOutcome.Busy, 2);
            desk.Type(1, 1, Length, "20");
            desk.Clear(2, (1, Length));
            desk.Store.Inner.FailNext(WriteOutcome.Conflict);
            desk.Edits.RetryPending();
            Assert.StartsWith("1.Length=20 Refused [", desk.Cell(1, Length));
            Assert.EndsWith("beside 11", desk.Cell(1, Length));
        }

        [Theory]
        [InlineData("20", "1.Length=20 Refused [")]
        [InlineData("x", "1.Length=x Refused ['Length' needs a number")]
        public void Two_clears_over_one_text_give_it_back_when_the_last_is_refused(string text, string shown)
        {
            var desk = new Desk();
            if (text == "20") desk.Store.Inner.FailNext(WriteOutcome.Busy, 3);
            desk.Type(1, 1, Length, text);
            if (text == "x") desk.Store.Inner.FailNext(WriteOutcome.Busy, 2);
            desk.Clear(2, (1, Length));
            desk.Clear(3, (1, Length));
            Refuse(desk);
            Assert.StartsWith(shown, desk.Cell(1, Length));
        }

        [Fact]
        public void A_newer_clear_keeps_a_cell_blank_when_an_older_one_is_refused()
        {
            var desk = new Desk();
            desk.Type(1, 1, Cover, "x");
            desk.Store.Inner.FailNext(WriteOutcome.Busy);
            desk.Clear(2, (1, Cover), (2, Length));
            desk.Clear(3, (1, Cover));
            Refuse(desk);
            Assert.Equal(("1.Cover=75<>", CellState.Refused), (desk.Cell(1, Cover), desk.Told.Last(answer => answer.Number == 2).Became));
        }

        [Fact]
        public void A_newer_clear_that_is_refused_too_leaves_the_text_to_the_older_one()
        {
            var desk = new Desk();
            desk.Type(1, 1, Cover, "x");
            desk.Store.Inner.FailNext(WriteOutcome.Busy);
            desk.Clear(2, (1, Cover), (2, Length));
            desk.Clear(3, (1, Cover), (1, Pile));
            Assert.Equal("1.Cover=75<>", desk.Cell(1, Cover));
            Refuse(desk);
            Assert.StartsWith("1.Cover=x Refused ['Cover' needs a number", desk.Cell(1, Cover));
        }

        [Fact]
        public void The_cell_that_refused_a_clear_is_found_though_its_row_moved()
        {
            var desk = new Desk();
            desk.Store.Inner.MoveRow(Piles, 2, 3);
            desk.Edits.MarkChanged(ChangeOrigin.Manual, Piles);
            desk.Clear(1, (1, Pile), (1, Length));
            Assert.Equal(("1.Pile=P1 Refused ['Pile' is empty, so the row has no key.]", "1.Length=11.0<11>"), (desk.Cell(1, Pile), desk.Cell(1, Length)));
        }

        // What waits is written now, and Excel has changed under it.
        private static void Refuse(Desk desk)
        {
            desk.Store.Inner.FailNext(WriteOutcome.Conflict);
            desk.Edits.RetryPending();
            Assert.Empty(desk.Edits.Pending);
        }

        [Fact]
        public void A_text_that_waited_among_others_is_the_one_that_comes_back()
        {
            var desk = new Desk();
            desk.Store.Inner.FailNext(WriteOutcome.Busy, 3);
            desk.Clear(1, (1, Length), (2, Length));
            desk.Type(2, 1, Length, "20");
            desk.Clear(3, (1, Length));
            desk.Store.WritesBeforeFail = 1;
            desk.Store.FailWith = WriteOutcome.Conflict;
            desk.Edits.RetryPending();
            Assert.StartsWith("1.Length=20 Refused [", desk.Cell(1, Length));

            // A refused text is newer than the one that waited under it.
            desk = new Desk();
            desk.Store.Inner.FailNext(WriteOutcome.Busy, 2);
            desk.Type(1, 1, Length, "20");
            desk.Type(2, 1, Length, "x");
            desk.Clear(3, (1, Length));
            Refuse(desk);
            Assert.StartsWith("1.Length=x Refused [", desk.Cell(1, Length));
        }

        [Fact]
        public void A_clear_refused_twice_says_the_second_reason_and_keeps_the_list_s_mark()
        {
            var desk = new Desk(part => part.WithLists(new PickList(Cover, new[] { "50" }, text => text + " is no cover.")), new[] { T("P1"), N(11), N(55) });
            desk.Store.Inner.FailNext(WriteOutcome.Conflict);
            desk.Clear(1, (1, Cover));
            desk.Store.ThrowNext = true;
            Assert.ThrowsAny<Exception>(() => desk.Session.Clear(2, new[] { (1, Cover) }));
            Assert.Equal("1.Cover=55 Refused [The change could not be saved.] !Warning: 55 is no cover.", desk.Cell(1, Cover));
        }

        [Fact]
        public void A_value_that_was_never_written_is_not_the_project_s_while_a_write_waits_to_be_read_back()
        {
            var desk = new Desk();
            desk.Shy.Unread = true;
            desk.Type(1, 1, Length, "20");
            desk.Type(2, 1, Length, "30");
            Assert.EndsWith("beside 20", desk.Cell(1, Length));
        }

        [Fact]
        public void A_column_the_page_fills_is_not_cleared()
        {
            var desk = new Desk(part => part.WithNewRow(read => null, Cover), new[] { T("P1"), N(11), N(60) });
            Assert.Equal(new[] { "1 Written: " }, desk.Clear(1, (1, Cover)));
            Assert.Equal((0, N(60)), (desk.Writes, desk.Held(Cover)));
        }

        [Fact]
        public void A_text_taken_back_leaves_the_cell_to_the_value_that_waits()
        {
            var desk = new Desk();
            desk.Store.Inner.FailNext(WriteOutcome.Busy);
            desk.Type(1, 1, Length, "20");
            desk.Type(2, 1, Length, "x");
            Assert.Equal(new[] { "3 Written: 1.Length=20.0<20> Waiting" }, desk.During(() => desk.Session.TakeBack(3, 1, Length)));
            Refuse(desk);
            Assert.StartsWith("1.Length=20 Refused [", desk.Cell(1, Length));

            // With none that waits it is the newest itself: an older clear that is refused late puts no text back.
            desk = new Desk();
            desk.Type(1, 1, Cover, "x");
            desk.Store.Inner.FailNext(WriteOutcome.Busy);
            desk.Clear(2, (1, Cover), (2, Length));
            desk.Session.TakeBack(3, 1, Cover);
            Refuse(desk);
            Assert.Equal("1.Cover=75<>", desk.Cell(1, Cover));
        }

        [Fact]
        public void Clearing_the_users_only_value_does_not_send_the_copies()
        {
            var desk = TakingRows();
            desk.Session.Add(1, -1);
            desk.Type(2, -1, Pile, "P1");
            int writes = desk.Writes;
            desk.Clear(3, (-1, Pile));
            Assert.Equal(writes, desk.Writes);
            Assert.False(desk.Session.IsTyping);
            Assert.Null(desk.Session.WhyNotFinished);
        }

        [Fact]
        public void A_clear_does_not_send_a_row_past_its_refused_name()
        {
            var desk = TakingRows();
            desk.Session.Add(1, -1);
            desk.Store.Inner.FailNext(WriteOutcome.Conflict);
            desk.Type(2, -1, Length, "32");
            desk.Store.Inner.FailNext(WriteOutcome.Conflict);
            desk.Type(3, -1, Cover, "80");
            desk.Type(4, -1, Pile, "P1");
            int writes = desk.Writes;
            desk.Clear(5, (-1, Cover));
            Assert.Equal(writes, desk.Writes);
            Assert.StartsWith("The key 'P1'", desk.Session.WhyNotFinished);
        }

        [Fact]
        public void A_refused_clear_of_a_new_row_gives_its_cells_back_and_answers_once()
        {
            var desk = TakingRows();
            desk.Session.Add(1, -1);
            desk.Store.Inner.FailNext(WriteOutcome.Conflict);
            desk.Type(2, -1, Pile, "P9");
            desk.Store.Inner.FailNext(WriteOutcome.Conflict);
            desk.Clear(3, (-1, Length));
            Assert.Equal(CellState.Refused, Assert.Single(desk.Told, t => t.Number == 3).Became);
            Assert.StartsWith("-1.Length=12", desk.Cell(-1, Length));
            Assert.NotNull(desk.Session.WhyNotFinished);
            desk.Clear(4, (-1, Length));
            Assert.Equal(CellState.Written, Assert.Single(desk.Told, t => t.Number == 4).Became);
            Assert.Equal(T("P9"), desk.Held(Pile, 2));
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void A_refused_paste_gives_back_whether_the_value_was_the_users(bool typed)
        {
            var desk = TakingRows();
            desk.Session.Add(1, -1);
            if (typed)
            {
                desk.Store.Inner.FailNext(WriteOutcome.Conflict);
                desk.Type(2, -1, Length, "32");
            }
            desk.Store.Inner.FailNext(WriteOutcome.Conflict);
            Assert.Equal(CellState.Refused, Paste(desk, -1, Length, "33", 3).Became);
            Assert.StartsWith(typed ? "-1.Length=32" : "-1.Length=12", desk.Cell(-1, Length));
            Assert.Equal(typed, desk.Session.IsTyping);
            Assert.Equal(typed, desk.Session.WhyNotFinished != null);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void A_value_given_while_the_row_was_on_its_way_counts_when_the_row_is_refused(bool paste)
        {
            var desk = TakingRows();
            desk.Session.Add(1, -1);
            desk.Store.InsertsBeforeFail = 0;
            desk.Type(2, -1, Length, "32");
            if (paste) Paste(desk, -1, Cover, "80", 3);
            else desk.Type(3, -1, Cover, "80");
            desk.Store.Inner.FailNext(WriteOutcome.Conflict);
            desk.Edits.RetryPending();
            while (desk.Later.Count > 0) desk.Later.Dequeue()();
            Assert.StartsWith("-1.Cover=80", desk.Cell(-1, Cover));
            desk.Clear(4, (-1, Length));
            if (desk.Session.SheetRowOf(-1) != 0) { Assert.Equal(N(80), desk.Held(Cover, 2)); return; }
            Assert.True(desk.Session.IsTyping);
            Assert.NotNull(desk.Session.WhyNotFinished);
        }

        [Fact]
        public void A_pasted_new_row_that_waited_and_was_refused_counts()
        {
            var desk = TakingRows();
            desk.Store.InsertsBeforeFail = 0;
            Paste(desk, -1, Pile, "P8\t30");
            desk.Store.Inner.FailNext(WriteOutcome.Conflict);
            desk.Edits.RetryPending();
            Assert.StartsWith("-1.Pile=P8", desk.Cell(-1, Pile));
            Assert.True(desk.Session.IsTyping);
            Assert.NotNull(desk.Session.WhyNotFinished);
        }

        [Fact]
        public void Esc_on_the_copied_fault_writes_the_row_the_user_named()
        {
            var desk = new Desk(part => part.WithWords(new TablePartWords("Add", "New", "Empty")).WithAddCopyingLast(),
                new[] { T("P1"), N(11), CellValue.Empty }, new[] { T("P2"), T("abc"), CellValue.Empty });
            desk.Session.Add(1, -1);
            desk.Type(2, -1, Pile, "P9");
            desk.Session.TakeBack(3, -1, Length);
            Assert.Equal(T("P9"), desk.Held(Pile, 2));
            Assert.Null(desk.Session.WhyNotFinished);
        }

        [Fact]
        public void A_pasted_value_that_Add_had_copied_already_counts()
        {
            var desk = TakingRows();
            desk.Session.Add(1, -1);
            Paste(desk, -1, Length, "12", 2);
            Assert.Equal(3, desk.Edits.Current.Tables[Piles].Rows.Count);
            Assert.Null(desk.Session.WhyNotFinished);
        }

        [Fact]
        public void A_deleted_new_row_is_not_inserted_by_a_clear_that_waited()
        {
            var d = TakingRows();
            d.Store.Inner.FailNext(WriteOutcome.Conflict);
            d.Type(1, -1, Pile, "P8");
            d.Store.Inner.FailNext(WriteOutcome.Conflict);
            d.Type(2, -1, Length, "8");
            d.Store.InsertsBeforeFail = 0;
            d.Type(3, -2, Pile, "P9");
            d.Type(4, -2, Length, "9");
            d.Clear(5, (-1, Length), (-2, Length));
            d.Session.Delete(6, new[] { -1 });
            d.Edits.RetryPending();
            while (d.Later.Count > 0) d.Later.Dequeue()();
            Assert.DoesNotContain(d.Edits.Current.Tables[Piles].Rows, r => r[Pile] == T("P8"));
        }

        [Fact]
        public void A_later_number_on_a_clear_that_also_inserts_is_answered()
        {
            var desk = new Desk(part => part.WithWords(new TablePartWords("Add", "New", "Empty")).WithAddCopyingLast(),
                new[] { T("P1"), N(11), CellValue.Empty }, new[] { T("P2"), T("abc"), CellValue.Empty });
            desk.Session.Add(1, -1);
            desk.Type(2, -1, Pile, "P9");
            desk.Store.InsertsBeforeFail = 0;
            desk.Clear(3, (-1, Length), (1, Length));
            Assert.Equal(CellState.Waiting, desk.Told.Last().Became);
            desk.Type(4, 1, Length, "");
            desk.Edits.RetryPending();
            while (desk.Later.Count > 0) desk.Later.Dequeue()();
            Assert.Equal(T("P9"), desk.Held(Pile, 2));
            Assert.True(desk.Held(Length).IsBlank);
            Assert.Equal(CellState.Written, desk.Told.Last(t => t.Number == 3).Became);
            Assert.Equal(CellState.Written, desk.Told.Last(t => t.Number == 4).Became);
        }

        // ---- The open cell ----

        [Fact]
        public void A_refused_deletion_is_no_typing()
        {
            var desk = new Desk();
            desk.Store.Inner.FailNext(WriteOutcome.Conflict);
            desk.Session.Delete(1, new[] { 2 });
            Assert.NotNull(desk.Session.States[2].Reason);
            Assert.False(desk.Session.IsTyping);
            Assert.Null(desk.Session.WhyNotFinished);
        }

        [Fact]
        public void Text_open_on_the_new_row_line_is_reported()
        {
            var desk = new Desk(part => part.WithWords(new TablePartWords("Add", "New", "Empty")));
            desk.Session.Draft(-1, Length, "5000");
            Assert.True(desk.Session.IsTyping);
            Assert.Equal((-1, Length), desk.Session.Unfinished);
            Assert.Equal("'5000' in Length is not finished. Go to its cell and press Enter, or Esc.", desk.Session.WhyNotFinished);
        }

        [Fact]
        public void Clearing_the_bad_copy_inserts_the_name_left_in_the_row()
        {
            var desk = new Desk(part => part.WithWords(new TablePartWords("Add", "New", "Empty")).WithAddCopyingLast(),
                new[] { T("P1"), N(11), CellValue.Empty }, new[] { T("P2"), T("abc"), CellValue.Empty });
            desk.Session.Add(1, -1);
            desk.Type(2, -1, Pile, "P9");
            Assert.Equal(CellState.Refused, desk.Told.Last().Became);
            desk.Clear(3, (-1, Length));
            Assert.Equal(T("P9"), desk.Held(Pile, 2));
            Assert.True(desk.Held(Length, 2).IsBlank);
            Assert.False(desk.Session.IsTyping);
            Assert.Null(desk.Session.WhyNotFinished);
        }

        [Fact]
        public void Taking_back_a_duplicate_leaves_only_the_copy()
        {
            var desk = TakingRows();
            desk.Session.Add(1, -1);
            desk.Type(2, -1, Pile, "P1");
            desk.Session.TakeBack(3, -1, Pile);
            Assert.False(desk.Session.IsTyping);
            Assert.Null(desk.Session.WhyNotFinished);
            Assert.Null(desk.Session.States[-1].Reason);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void A_column_the_page_now_fills_hides_the_draft_or_refusal(bool draft)
        {
            var desk = new Desk();
            if (draft) desk.Session.Draft(1, Length, "x");
            else desk.Type(1, 1, Length, "x");
            Assert.True(desk.Session.IsTyping);
            desk.Session.Take(desk.Part.WithNewRow(r => null, Length));
            Assert.Null(desk.Session.WhyNotFinished);
            Assert.False(desk.Session.IsTyping);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Each_settled_state_has_a_reason_exactly_while_typing(bool paste)
        {
            var desk = TakingRows();
            var session = desk.Session;
            void Check()
            {
                Assert.False(session.HasLater);
                Assert.Equal(session.IsTyping, session.WhyNotFinished != null);
            }
            Check();
            session.Draft(-1, Pile, "P");
            Check();
            session.CloseDraft();
            Check();
            session.Add(1, -1);
            Check();
            session.Type(2, -1, Pile, "P1");
            Check();
            session.TakeBack(3, -1, Pile);
            Check();
            session.Type(4, -1, Pile, "P1");
            Check();
            if (paste) session.Paste(5, new[] { -1 }, new[] { Length }, new CopiedText("32", null, false, false));
            else session.Type(5, -1, Length, "32");
            Check();
            session.TakeBack(6, -1, Pile);
            Check();
            session.Clear(7, new[] { (-1, Length) });
            Check();
            session.Type(8, 1, Length, "x");
            Check();
            session.TakeBack(9, 1, Length);
            Check();
            session.Type(10, 1, Length, "30");
            Check();
        }

        [Fact]
        public void A_row_with_user_input_and_no_mark_still_explains_why_it_is_missing()
        {
            var desk = TakingRows();
            desk.Session.Add(1, -1);
            desk.Store.Inner.FailNext(WriteOutcome.Conflict);
            desk.Type(2, -1, Pile, "P9");
            desk.Clear(3, (-1, Cover));
            Assert.True(desk.Session.IsTyping);
            Assert.Equal(desk.Session.IsTyping, desk.Session.WhyNotFinished != null);
            Assert.Equal("A new row is not in the table yet. Finish it, or delete it.", desk.Session.WhyNotFinished);
            Assert.Equal((-1, Pile), desk.Session.Unfinished);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void The_users_length_still_counts_after_a_failed_insert(bool paste)
        {
            var desk = TakingRows();
            var session = desk.Session;
            session.Add(1, -1);
            desk.Store.InsertsBeforeFail = 0;
            if (paste) session.Paste(2, new[] { -1 }, new[] { Length }, new CopiedText("32", null, false, false));
            else session.Type(2, -1, Length, "32");
            Assert.True(session.IsTyping);
            Assert.Null(session.WhyNotFinished);
            desk.Store.Inner.FailNext(WriteOutcome.Conflict);
            desk.Edits.RetryPending();
            Assert.True(session.IsTyping);
            Assert.Equal(session.IsTyping, session.WhyNotFinished != null);
            session.Clear(3, new[] { (-1, Length) });
            Assert.False(session.IsTyping);
            Assert.Null(session.WhyNotFinished);
        }

        [Fact]
        public void An_empty_added_row_counts_only_after_a_refused_insert()
        {
            var desk = new Desk(part => part.WithWords(new TablePartWords("Add", "New", "Empty")));
            int id = desk.Session.Add();
            Assert.False(desk.Session.IsTyping);
            desk.Store.Inner.FailNext(WriteOutcome.Conflict);
            desk.Type(1, id, Pile, "P3");
            Assert.Equal(CellState.Refused, desk.Told.Last().Became);
            Assert.True(desk.Session.IsTyping);
            Assert.NotNull(desk.Session.WhyNotFinished);
            Assert.Equal(desk.Told.Last().Reason, desk.Session.WhyNotFinished);
            Assert.Equal((id, Pile), desk.Session.Unfinished);
        }

        [Fact]
        public void Missing_text_is_reported_in_row_order_even_when_hidden()
        {
            bool all = true;
            var desk = new Desk(part => part.Showing(row => all || row[Pile].Text != "P1"));
            var session = desk.Session;
            session.Type(1, 2, Length, "x");
            session.Draft(1, Length, "5000");
            all = false;
            session.Take(desk.Part);
            Assert.True(session.IsTyping);
            Assert.Equal("'5000' in Length is not finished. Go to its cell and press Enter, or Esc.", session.WhyNotFinished);
            Assert.Equal((1, Length), session.Unfinished);
            session.CloseDraft();
            Assert.Equal((2, Length), session.Unfinished);
            Assert.Equal("'Length' needs a number, not the text 'x'.", session.WhyNotFinished);
            session.TakeBack(2, 2, Length);
            Assert.False(session.IsTyping);
            Assert.Null(session.Unfinished);
            Assert.Null(session.WhyNotFinished);
        }

        [Fact]
        public void A_refused_clear_is_not_typing_but_a_waiting_value_is()
        {
            var desk = new Desk();
            desk.Clear(1, (1, Pile));
            Assert.False(desk.Session.IsTyping);
            Assert.Null(desk.Session.WhyNotFinished);
            desk.Store.WritesBeforeFail = 0;
            desk.Session.Type(2, 2, Length, "20");
            Assert.True(desk.Session.IsTyping);
            Assert.Null(desk.Session.WhyNotFinished);
            desk.Edits.RetryPending();
            Assert.False(desk.Session.IsTyping);
        }

        [Fact]
        public void It_holds_something_typed_while_a_cell_waits_was_refused_or_is_open()
        {
            bool all = true;
            var desk = new Desk(part => part.Showing(row => all || row[Pile].Text != "P1"));
            TableSession session = desk.Session;
            Assert.False(session.HoldsTyped);
            session.Type(1, 1, Length, "10");
            Assert.False(session.HoldsTyped);

            session.Type(2, 1, Length, "x");
            Assert.True(session.HoldsTyped);
            all = false;
            session.Take(desk.Part);
            Assert.Equal(new[] { 2 }, session.Rows);
            Assert.True(session.HoldsTyped);
            session.TakeBack(3, 1, Length);
            Assert.False(session.HoldsTyped);

            desk.Store.WritesBeforeFail = 0;
            session.Type(4, 2, Length, "20");
            Assert.True(session.HoldsTyped);
            desk.Edits.RetryPending();
            Assert.False(session.HoldsTyped);

            session.Draft(2, Length, "3");
            Assert.True(session.HoldsTyped);
            session.CloseDraft();
            Assert.False(session.HoldsTyped);
            session.Draft(2, Length, "3");
            desk.Store.Inner.DeleteRows(Schema, new[] { new RowRef("P2", 3) });
            desk.Edits.Reload();
            Assert.False(session.HoldsTyped);
        }

        [Fact]
        public void The_open_cell_is_kept_until_it_is_typed_left_or_gone()
        {
            var desk = new Desk();
            Assert.Empty(desk.During(() => desk.Session.Draft(1, " length", "4")));
            desk.Type(1, 2, Length, "20");
            desk.Store.Inner.SetCell(Piles, 2, Length, N(30));
            desk.Edits.Reload();
            desk.Session.Take(desk.Part);
            Assert.Equal(("1.Length=4", 1, "1.Length=30.0<30>"), (desk.Open, desk.Session.HighestEdit, desk.Cell(1, Length)));

            desk.Type(2, 1, Length, "42");
            Assert.Equal("none", desk.Open);

            desk.Session.Draft(1, Cover, "6");
            desk.Clear(3, (1, Cover));
            Assert.Equal("none", desk.Open);
            desk.Session.Draft(1, Cover, "6");
            desk.Session.CloseDraft();
            Assert.Equal("none", desk.Open);

            desk.Session.Draft(9, Cover, "6");
            Assert.Equal("none", desk.Open);
            desk.Session.Draft(1, Double, "6");
            Assert.Equal("none", desk.Open);
            Assert.Throws<ArgumentException>(() => desk.Session.Draft(1, "Width", "6"));

            desk.Session.Draft(1, Cover, "6");
            desk.Store.Inner.DeleteRows(Schema, new[] { new RowRef("P1", 2) });
            desk.Edits.Reload();
            Assert.Equal("none", desk.Open);
        }

        [Fact]
        public void The_open_cell_stays_with_an_edit_beside_it_and_is_none_where_nothing_can_be_typed()
        {
            var desk = new Desk();
            // A row that comes later is not the one that was named before it was there.
            desk.Session.Draft(3, Cover, "6");
            desk.Store.Inner.InsertRows(Schema, 2, new[] { (IReadOnlyDictionary<string, CellValue>)new Dictionary<string, CellValue> { [Pile] = T("P3") } });
            desk.Edits.Reload();
            Assert.Equal((3, "none"), (desk.Session.Rows.Count, desk.Open));

            desk.Session.Draft(1, Cover, "6");
            desk.Type(1, 1, Length, "20");
            Assert.Equal("1.Cover=6", desk.Open);
            desk.Type(2, 1, Cover, "x");
            desk.Session.Draft(1, Cover, "6");
            // The page fills the column from now on: nothing the user typed can stand there.
            desk.Session.Take(desk.Part.WithNewRow(read => null, Cover));
            Assert.Equal(("none", "1.Cover=75"), (desk.Open, desk.Cell(1, Cover)));
            desk.Session.Take(desk.Part);
            Assert.Equal("1.Cover=6", desk.Open);
            desk.Session.Take(new TablePart(new TableSchema(Piles, "Piles", new[] { Pile }, Schema.Columns.Take(2).ToArray(), new TableSheetLayout("Piles"))));
            Assert.Equal("none", desk.Open);
        }

        // ---- A new part ----

        [Fact]
        public void A_new_part_with_a_column_more_shows_its_values()
        {
            var desk = new Desk(null, new[] { T("P1"), N(11), N(60) });
            var session = new TableSession(desk.Edits, new TablePart(new TableSchema(Piles, "Piles", new[] { Pile }, Schema.Columns.Take(2).ToArray(), new TableSheetLayout("Piles"))), new EditNumbers(), English);
            session.Take(desk.Part);
            Assert.Equal("60", session.CellsOf(1).Single(cell => cell.Header == Cover).Text);
        }

        // ---- A new part ----

        [Fact]
        public void A_new_part_keeps_what_was_typed_waits_and_is_open()
        {
            var desk = new Desk();
            desk.Type(1, 1, Length, "x");
            desk.Store.Inner.FailNext(WriteOutcome.Busy);
            desk.Type(2, 2, Length, "20");
            desk.Session.Draft(2, Cover, "6");

            // The covers offered now, and another usual one.
            TablePart next = desk.Part.WithLists(new PickList(Cover, new[] { "50" }, text => text + " is no cover.")).WithFallbacks(new[] { new BlankFallback(Cover, row => N(80), "The new one.") });
            Assert.Equal(new[] { "read: 1.Cover=80<>; 2.Cover=80<>" }, desk.During(() => desk.Session.Take(next)));

            Assert.Same(next, desk.Session.Part);
            Assert.Equal(("1.Length=x Refused ['Length' needs a number, not the text 'x'.] beside 11", "2.Length=20.0<20> Waiting", "2.Cover=6"), (desk.Cell(1, Length), desk.Cell(2, Length), desk.Open));
            Assert.True(desk.Told.Last().NewPart);
            Assert.Empty(desk.During(() => desk.Session.Take(next)));
            Assert.Throws<ArgumentException>(() => desk.Session.Take(new TablePart(CapsSchema)));

            // Another list alone changes no cell, and the page has to hear of it.
            Assert.Equal(new[] { "read: " }, desk.During(() => desk.Session.Take(next.WithLists(new PickList(Cover, new[] { "50", "70" }, text => text + " is no cover.")))));
        }

        [Fact]
        public void A_new_part_leaves_a_value_that_was_written_and_not_read_back()
        {
            var desk = new Desk();
            desk.Shy.AfterWrite = () => desk.Shy.Unread = true;
            desk.Type(1, 1, Length, "20");
            var same = new TableSchema(Piles, "Piles", new[] { Pile }, Schema.Columns.ToArray(), new TableSheetLayout("Piles"));
            var other = new TableSchema(Piles, "Piles", new[] { Pile }, Schema.Columns.Take(2).ToArray(), new TableSheetLayout("Piles"));
            foreach (TableSchema schema in new[] { same, other })
            {
                desk.Session.Take(new TablePart(schema));
                Assert.Equal("1.Length=20.0<20>", desk.Cell(1, Length));
            }
        }

        [Fact]
        public void A_new_part_can_have_other_columns_and_words()
        {
            var desk = new Desk();
            TablePart next = new TablePart(Schema).WithRefusalWords((ticket, table) => "Not that.");
            Assert.Equal(new[] { "read: 1.Pile=P1; 1.Length=11.0<11>; 1.Cover=; 2.Pile=P2; 2.Length=12.0<12>; 2.Cover=" }, desk.During(() => desk.Session.Take(next)));
            Assert.Equal(new[] { Pile, Length, Cover }, desk.Session.Headers);
            Assert.Equal(new[] { "1 Refused [Not that.]: 1.Length=x Refused [Not that.] beside 11" }, desk.Type(1, 1, Length, "x"));
        }

        [Fact]
        public void A_half_typed_length_outlives_a_size_that_was_renamed()
        {
            using (SampleProject project = DuctX.Sample(new Never()))
            {
                var pages = ((IPagedProduct)new DuctX()).CreatePages(project, project.Open);
                TablePart Ducts() => ((TablesBody)pages.Body(DuctX.DuctsPage)).Tables[0];
                var session = new TableSession(project.Edits, Ducts(), new EditNumbers(), English, project.Findings);
                session.Type(1, 2, "Size", "B");
                session.Draft(1, "Length", "42");

                project.Edits.Submit(new EditBatch("Edit Size").Set(DuctX.Sizes.TableId, new RowRef("B", project.Edits.Current.Tables[DuctX.Sizes.TableId].Rows[1].SheetRow), "Size", T("C")));
                session.Take(Ducts());

                Assert.Equal((1, "Length", "42"), (session.Open.Row, session.Open.Header, session.Open.Text));
                Assert.Equal("Warning: B is not a size in Duct sizes.", session.CellsOf(2).Single(cell => cell.Header == "Size").Mark.Text);
                Assert.Null(session.CellsOf(1).Single(cell => cell.Header == "Size").Mark);
            }
        }

        private sealed class Never : IValidationScheduler
        {
            public IDisposable After(TimeSpan delay, Action action) => new Nothing();

            public System.Threading.Tasks.Task<T> Background<T>(Func<System.Threading.Tasks.Task<T>> work) => new System.Threading.Tasks.TaskCompletionSource<T>().Task;

            private sealed class Nothing : IDisposable
            {
                public void Dispose() { }
            }
        }

        // ---- Marks ----

        [Fact]
        public void A_finding_is_told_when_it_comes_and_when_it_goes_beside_a_refusal()
        {
            var desk = new Desk();
            desk.Type(1, 1, Length, "x");
            const string refused = "1.Length=x Refused ['Length' needs a number, not the text 'x'.] beside 11";

            Assert.Equal(new[] { "read: " + refused + " !Error: Short.; 2.Cover=75<> !Error: Thin. row 2 !Error: No toe. column Length !Error: Odd." },
                         desk.During(() => desk.Found.Say(Wrong("Short.", TableEntities.Cell(Piles, "P1", Length)), Wrong("Thin.", TableEntities.Cell(Piles, "P2", Cover)),
                                                          Wrong("No toe.", TableEntities.Row(Piles, "P2")), Wrong("Odd.", TableEntities.Column(Piles, Length)))));
            Assert.Equal(("Error: No toe.", "Error: Odd."), (desk.Session.RowMarks[2].Text, desk.Session.HeaderMarks[Length].Text));
            Assert.Empty(desk.During(() => desk.Found.Say(desk.Found.Current.Findings.ToArray())));

            Assert.Equal(new[] { "read: " + refused + "; 2.Cover=75<> row 2 ! column Length !" }, desk.During(() => desk.Found.Say()));
            Assert.Empty(desk.Session.RowMarks);
            desk.Session.Dispose();
            Assert.Empty(desk.During(() => desk.Found.Say(Wrong("Short.", TableEntities.Cell(Piles, "P1", Length)))));
        }

        [Fact]
        public void A_value_off_its_list_is_marked_and_a_refused_text_is_no_value()
        {
            var desk = new Desk(part => part.WithLists(new PickList(Cover, new[] { "50", "60" }, text => text + " is no cover.")));
            Assert.Equal(new[] { "1 Written: 1.Cover=55 !Warning: 55 is no cover." }, desk.Type(1, 1, Cover, "55"));
            Assert.Equal(new[] { "2 Refused ['Cover' needs a number, not the text 'x'.]: 1.Cover=x Refused ['Cover' needs a number, not the text 'x'.] beside 55" }, desk.Type(2, 1, Cover, "x"));
            Assert.Equal(new[] { "3 Written: 1.Cover=60" }, desk.Type(3, 1, Cover, "60"));
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void A_read_s_problem_is_on_its_cell_unless_the_findings_say_it(bool inFindings)
        {
            var desk = new Desk(part => inFindings ? part.WithFaultsInFindings() : part, new[] { T("P1"), T("x"), CellValue.Empty });
            Assert.Equal("1.Length=x" + (inFindings ? "" : " !Error: 'Length' needs a number, not the text 'x'."), desk.Cell(1, Length));

            // A table that follows no findings says them itself.
            var alone = new TableSession(desk.Edits, desk.Part, desk.Numbers, English);
            Assert.NotNull(alone.CellsOf(1).Single(cell => cell.Header == Length).Mark);
        }

        [Fact]
        public void A_problem_of_a_column_is_on_its_header_and_one_of_a_hidden_row_in_the_table_s_list()
        {
            bool all = false;
            var desk = new Desk(part => part.Showing(row => all || !row[Pile].Equals(T("P2"))), new[] { T("P1"), N(11), CellValue.Empty }, new[] { T("P2"), T("x"), CellValue.Empty });
            const string words = "'Length' needs a number, not the text 'x'.";
            TableProblem hidden = Assert.Single(desk.Session.Problems);
            Assert.Equal(("P2", Length, words), (hidden.Key, hidden.Header, hidden.Message));
            Assert.All(desk.Session.CellsOf(1), cell => Assert.Null(cell.Mark));

            all = true;
            Assert.Equal(new[] { "read: 2.Pile=P2; 2.Length=x !Error: " + words + "; 2.Double=; 2.Cover=75<> rows 1,2 table: " }, desk.During(() => desk.Session.Take(desk.Part)));

            desk.Store.Inner.Remove(Piles);
            desk.Store.Inner.Add(Piles, "Piles", 1, new[] { Pile, Cover }, new[] { new[] { T("P1"), CellValue.Empty } });
            desk.Edits.Reload();
            Assert.StartsWith("Warning: ", desk.Session.HeaderMarks[Length].Text);
            Assert.Empty(desk.Session.Problems);
        }

        [Fact]
        public void Findings_that_come_with_an_edit_go_with_its_answer()
        {
            var desk = new Desk();
            desk.Edits.ModelChanged += (sender, change) => desk.Found.Say(Wrong("Long.", TableEntities.Cell(Piles, "P1", Length)));
            Assert.Equal(new[] { "1 Written: 1.Length=20.0<20> !Error: Long.; 1.Double=40" }, desk.Type(1, 1, Length, "20"));
        }

        [Fact]
        public void A_table_that_is_gone_has_no_problems()
        {
            var desk = new Desk(part => part.Showing(row => !row[Pile].Equals(T("P2"))), new[] { T("P1"), N(11), CellValue.Empty }, new[] { T("P2"), T("x"), CellValue.Empty });
            Assert.Single(desk.Session.Problems);
            desk.Store.Inner.Remove(Piles);
            Assert.Equal(new[] { "read:  rows  table: " }, desk.During(desk.Edits.Reload));
            Assert.Empty(desk.Session.Problems);

            // It comes back, with rows of new ids.
            desk.Store.Inner.Add(Piles, "Piles", 1, new[] { Pile, Length, Cover }, new[] { new[] { T("P1"), N(11), CellValue.Empty } });
            desk.During(desk.Edits.Reload);
            Assert.Equal(new[] { 3 }, desk.Session.Rows);
        }

        [Fact]
        public void A_hidden_row_s_problem_goes_with_it_and_a_table_s_own_is_said_beside_the_findings()
        {
            var desk = new Desk(part => part.Showing(row => row[Pile].Equals(T("P1"))), new[] { T("P1"), N(11), CellValue.Empty }, new[] { T("P2"), T("x"), CellValue.Empty }, new[] { T("P3"), N(1), CellValue.Empty });
            Assert.Equal(3, Assert.Single(desk.Session.Problems).SheetRow);
            desk.Store.Inner.MoveRow(Piles, 3, 4);
            desk.Edits.Reload();
            Assert.Equal(4, Assert.Single(desk.Session.Problems).SheetRow);

            desk.Store.Inner.SetCell(Piles, 4, Pile, T("P7"));
            desk.Edits.Reload();
            Assert.Equal("P7", Assert.Single(desk.Session.Problems).Key);

            // Two columns of one name: a fault of no row, so no finding says it.
            desk.Store.Inner.Remove(Piles);
            desk.Store.Inner.Add(Piles, "Piles", 1, new[] { Pile, Length, Length }, new[] { new[] { T("P1"), N(11), N(12) } });
            desk.Session.Take(desk.Part.WithFaultsInFindings());
            desk.Edits.Reload();
            Assert.Contains(desk.Session.Problems, problem => problem.Kind == TableProblemKind.DuplicateHeader);
        }

        // ---- Rows that are not shown ----

        [Fact]
        public void A_row_the_part_hides_keeps_its_id_its_wait_and_its_refused_text()
        {
            bool all = true;
            var desk = new Desk(part => part.Showing(row => all || !row[Pile].Equals(T("P1"))));
            desk.Store.Inner.FailNext(WriteOutcome.Busy);
            desk.Type(1, 1, Length, "20");
            desk.Type(2, 1, Cover, "x");
            desk.Session.Draft(1, Cover, "6");

            all = false;
            Assert.Equal(new[] { "read:  rows 2" }, desk.During(() => desk.Session.Take(desk.Part)));
            Assert.Equal(("none", 0), (desk.Open, desk.Session.CellsOf(1).Count));
            all = true;
            desk.Session.Take(desk.Part);
            Assert.Equal(new[] { 1, 2 }, desk.Session.Rows);
            Assert.Equal(("1.Length=20.0<20> Waiting", "1.Cover=6"), (desk.Cell(1, Length), desk.Open));
            Assert.StartsWith("1.Cover=x Refused [", desk.Cell(1, Cover));

            // It ends as another does while it is hidden, and is told of no cell.
            all = false;
            desk.Session.Take(desk.Part);
            Assert.Contains("1 Written: ", desk.During(() => desk.Edits.RetryPending()));
            Assert.Equal(N(20), desk.Held(Length));
        }

        [Fact]
        public void A_value_that_waits_moves_no_row_out_of_the_table_and_worked_out_columns_see_the_shown_rows()
        {
            int seen = 0;
            var desk = new Desk(part => part.Showing(row => row[Length].Kind == CellKind.Number && row[Length].Number < 12)
                .WithDerived(new[] { new DerivedColumn(Double, Length, rows => { seen = rows.Count; return rows.Select(row => CellValue.Empty).ToList(); }) }));
            Assert.Equal((1, 1), (Assert.Single(desk.Session.Rows), seen));
            desk.Store.Inner.FailNext(WriteOutcome.Busy);

            // Another cell of the row was typed in as well.
            desk.Session.Type(1, 1, Cover, "x");
            desk.Store.Inner.FailNext(WriteOutcome.Busy);
            Assert.Equal(new[] { "2 Waiting: 1.Length=20.0<20> Waiting" }, desk.Type(2, 1, Length, "20"));
            desk.Edits.RetryPending();
            Assert.Empty(desk.Session.Rows);
        }
    }
}
