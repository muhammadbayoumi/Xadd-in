using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using mbi.platform;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.modules;
using mbi.platform.window;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using mbi.rebarx.ui.results;
using mbi.window.core;
using Xunit;

namespace RebarX.UI.Tests
{
    /// <summary>
    /// RebarX's Calculate (plan #310, part R4 step 2b; #1095): whether it can run, what it writes through the host's
    /// <see cref="IResultSheets"/>, and what its item in the status line says and tells the user after each ending of a press.
    /// The sheets are a fake that records each call and answers what the test sets; the tables are the example's, read through
    /// the platform's own reader; and the clock is fixed, so the stamp's moment is known.
    /// </summary>
    public class CalculateTests
    {
        // The item's words and the dialog's, typed here and not read from RebarXCalculate. The first has a middle dot (U+00B7)
        // between two spaces.
        private static readonly string InputsChanged = "Calculate " + (char)0xB7 + " inputs changed";
        private const string WrittenWords = "RebarX BBS written";
        private const string FailedTitle = "RebarX couldn't write the results";
        private const string FailedBody = "Nothing was written to the sheet 'RebarX BBS'. The reason is in the Log Viewer.";

        private static readonly WorkbookRef Workbook = new WorkbookRef("wb-1", "Towers.xlsx");
        private static readonly DateTimeOffset Pressed = new DateTimeOffset(2026, 12, 20, 9, 30, 0, TimeSpan.FromHours(3));

        // ---- Whether it can run ----

        [Fact]
        public void Calculate_cannot_run_without_the_hosts_result_sheets()
        {
            var calculate = new RebarXCalculate(null, TextHasher.Instance, Workbook, () => Pressed);

            Assert.False(calculate.CanRun(Reads()));
        }

        [Fact]
        public void Calculate_cannot_run_without_a_hasher()
        {
            var calculate = new RebarXCalculate(new Sheets(), null, Workbook, () => Pressed);

            Assert.False(calculate.CanRun(Reads()));
        }

        [Fact]
        public void Calculate_cannot_run_without_a_workbook()
        {
            var calculate = new RebarXCalculate(new Sheets(), TextHasher.Instance, null, () => Pressed);

            Assert.False(calculate.CanRun(Reads()));
        }

        [Theory]
        [InlineData(WriteOutcome.Busy)]
        [InlineData(WriteOutcome.Locked)]
        public void Calculate_cannot_run_while_a_table_was_refused(WriteOutcome outcome)
        {
            var calculate = new RebarXCalculate(new Sheets(), TextHasher.Instance, Workbook, () => Pressed);

            // Each of the seven pile tables in turn is the table Excel refused; the others were read.
            foreach (TableSchema schema in RebarXTables.BbsTables)
                Assert.False(calculate.CanRun(Reads(refused: schema.TableId, outcome: outcome)), schema.TableId);
        }

        [Theory]
        [InlineData(PileTables.Parties)]
        [InlineData(PileTables.Revisions)]
        [InlineData(PileTables.References)]
        public void Calculate_runs_while_a_sheet_block_table_is_busy(string table)
        {
            // The BBS never reads the sheet's blocks' tables (#1264): Excel refusing one does not stop Calculate.
            var calculate = new RebarXCalculate(new Sheets(), TextHasher.Instance, Workbook, () => Pressed);

            Assert.True(calculate.CanRun(Reads(refused: table, outcome: WriteOutcome.Busy)));
            Assert.Equal(RebarXTables.All.Take(7), RebarXTables.BbsTables);
        }

        [Fact]
        public void A_revision_edit_leaves_Calculates_fingerprint_unchanged()
        {
            var calculate = new RebarXCalculate(new Sheets(), TextHasher.Instance, Workbook, () => Pressed);
            TableSnapshot revision = Sheet.Read(RebarXTables.Revisions, Sheet.Row("0", 45999, "Issued for approval"));

            // A revision added, or the table refused: the BBS's inputs are the same, and so is their fingerprint.
            Assert.Equal(calculate.FingerprintOf(Reads()), calculate.FingerprintOf(Reads(instead: revision)));
            Assert.Equal(calculate.FingerprintOf(Reads()), calculate.FingerprintOf(Reads(refused: PileTables.Revisions)));
        }

        [Fact]
        public void Calculate_runs_with_missing_tables()
        {
            var sheets = new Sheets { Answer = AWrittenWrite() };
            var calculate = new RebarXCalculate(sheets, TextHasher.Instance, Workbook, () => Pressed);

            // The workbook holds no Pile caps: the core reads a table the workbook lacks as an empty one, so the BBS is written.
            Dictionary<TableSchema, ReadResult> noCaps = Reads(missing: PileTables.Caps);
            Assert.True(calculate.CanRun(noCaps));

            calculate.Run(noCaps);

            ResultSheet sheet = Assert.Single(Assert.Single(sheets.Calls).Set.Sheets);
            Assert.Equal("RebarX BBS", sheet.Name);
        }

        /// <summary>Refused form inputs hold back only the printed sheets.</summary>
        [Theory]
        [InlineData("Parties")]
        [InlineData("Revisions")]
        [InlineData("Parties and Revisions")]
        public void Locked(string names)
        {
            var reader = Reader.OfExample();
            if (names.Contains("Parties")) reader.Locked.Add(RebarXTables.Parties);
            if (names.Contains("Revisions")) reader.Locked.Add(RebarXTables.Revisions);
            var context = new Context();
            var sheets = new Sheets { Answer = AWrittenWrite() };
            using var content = Window(context, reader, sheets, TextHasher.Instance);
            Item(content).Place.Press();
            Assert.Null(sheets.Calls.Single().Set.Printed);
            Assert.Equal("RebarX BBS", sheets.Calls.Single().Set.Sheets.Single().Name);
            string body = "Excel could not read " + names + ", which the A4 bar schedules print. Any A4 bar schedule already in this workbook is from an earlier Calculate. Finish editing in Excel, then press Recognize again, and Calculate.";
            Assert.Equal(("RebarX did not write the A4 bar schedules", body), Assert.Single(context.Warned));
            Assert.Contains(body, context.Warnings);
            reader.Locked.Clear();
            RecognizeAgain(content);
            Item(content).Place.Press();
            Assert.Single(context.Warned);
            Assert.Single(sheets.Calls.Last().Set.Printed);
        }

        /// <summary>Title and revision come from the tables independently of the pile stamp.</summary>
        [Fact]
        public void Form_inputs()
        {
            var sheets = new Sheets { Answer = AWrittenWrite() };
            var calculate = new RebarXCalculate(sheets, TextHasher.Instance, Workbook, () => Pressed);
            var reads = Reads(PileTables.References, WriteOutcome.Locked, PileTables.Revisions,
                Example.Settings(Example.SettingsRow().Concat(new object[] { "Tower", "AB", "CD" }).ToArray()),
                Sheet.Read(RebarXTables.Parties, Sheet.Row("Contractor", "Builder")));
            calculate.Run(reads);
            var first = Assert.Single(sheets.Calls.Single().Set.Printed);
            reads[RebarXTables.Revisions] = ReadResult.Of(Sheet.Read(RebarXTables.Revisions,
                Sheet.Row("A", "2026-01-01", "First"), Sheet.Row("B", "2026-02-01", "Second")));
            calculate.Run(reads);
            var next = Assert.Single(sheets.Calls.Last().Set.Printed);
            Assert.Equal(sheets.Calls.First().Fingerprint, sheets.Calls.Last().Fingerprint);
            Assert.NotEqual(first.Fingerprint(TextHasher.Instance), next.Fingerprint(TextHasher.Instance));
            foreach (string text in new[] { "PROJECT: Tower", "Builder", "PREPARED BY: AB", "CD", "B", "DATE REVISED: 2026-02-01" })
                Assert.Contains(text, next.Cells.Select(c => c.Value.Text));
            calculate.Run(Reads(missing: PileTables.Types));
            Assert.Empty(sheets.Calls.Last().Set.Printed);
        }

        /// <summary>Report protection or a partial write and name every deleted form.</summary>
        [Theory]
        [InlineData(PrintedOperation.None)]
        [InlineData(PrintedOperation.Delete)]
        [InlineData(PrintedOperation.Create)]
        [InlineData(PrintedOperation.Rewrite)]
        public void Form_failure(PrintedOperation action)
        {
            bool blocked = action == PrintedOperation.None;
            var answer = blocked ? ResultSheetsWrite.Blocked(ResultSheetsBlock.SheetProtected, "P1 bar schedule")
                : ResultSheetsWrite.Failed(AWrittenWrite().Sheets, "P1 bar schedule", action == PrintedOperation.Rewrite,
                    null, new InvalidOperationException(), deletedSheets: new[] { "P2 bar schedule" }, printedAction: action);
            var context = new Context();
            var reader = Reader.OfExample();
            if (blocked) reader.Locked.Add(RebarXTables.Parties);
            using var content = Window(context, reader, new Sheets { Answer = answer }, TextHasher.Instance);
            Item(content).Place.Press();
            Assert.Equal(blocked ? (FailedTitle, "The sheet P1 bar schedule is protected. Unprotect it.") :
                ("RebarX couldn't finish the A4 bar schedules", ResultSheetsCopy.WhyNot(answer) + Environment.NewLine + "Calculate deleted P2 bar schedule and any edits on it."), Assert.Single(context.Warned));
            Assert.Equal(InputsChanged, Item(content).Text);
        }

        /// <summary>A protected structure tells of the form it holds back; of the results' own sheet the owner's one dialog says it, as before.</summary>
        [Theory]
        [InlineData("P1 bar schedule", false, "The workbook's structure is protected, so P1 bar schedule can't be added. Unprotect it.")]
        [InlineData("P1 bar schedule", true, "The workbook's structure is protected, so P1 bar schedule can't be deleted. Unprotect it.")]
        [InlineData("RebarX BBS", false, FailedBody)]
        [InlineData("RebarX BBS (2)", false, FailedBody)]
        public void Protected_structure(string sheet, bool deleting, string body)
        {
            var context = new Context();
            var sheets = new Sheets { Answer = ResultSheetsWrite.Blocked(ResultSheetsBlock.StructureProtected, sheet, deleting: deleting) };
            using var content = Window(context, Reader.OfExample(), sheets, TextHasher.Instance);
            Item(content).Place.Press();
            Assert.Equal((FailedTitle, body), Assert.Single(context.Warned));
        }

        /// <summary>A successful write names all deleted sheets on one line.</summary>
        [Fact]
        public void Deleted_forms()
        {
            var context = new Context();
            var sheets = new Sheets { Answer = ResultSheetsWrite.Written(AWrittenWrite().Sheets, new[] { "P2 bar schedule", "P3 bar schedule" }) };
            using var content = Window(context, Reader.OfExample(), sheets, TextHasher.Instance);
            Item(content).Place.Press();
            Assert.Equal("Calculate deleted P2 bar schedule, P3 bar schedule and any edits on them.", Assert.Single(context.Warned).Item2);
        }

        // ---- What it writes ----

        [Fact]
        public void Calculate_writes_the_BBS_set_with_the_reads_fingerprint()
        {
            var sheets = new Sheets { Answer = AWrittenWrite() };
            var calculate = new RebarXCalculate(sheets, TextHasher.Instance, Workbook, () => Pressed);
            Dictionary<TableSchema, ReadResult> reads = Reads();

            calculate.Run(reads);

            var call = Assert.Single(sheets.Calls);
            Assert.Same(Workbook, call.Workbook);
            ResultSheet sheet = Assert.Single(call.Set.Sheets);
            Assert.Equal("RebarX BBS", sheet.Name);
            Assert.Equal(calculate.FingerprintOf(reads), call.Fingerprint);
            // The fingerprint is of these reads: another Piles table gives another.
            Assert.NotEqual(call.Fingerprint, calculate.FingerprintOf(Reads(instead: OnePile())));
            // A first press agrees to nothing.
            Assert.Equal(ResultSheetAgreements.None, call.Agreed);
            // The stamp carries the clock's moment and the workbook's name as the host gives it.
            Assert.Equal(Pressed, call.Set.Stamp.Calculated);
            Assert.Equal("Towers.xlsx", call.Set.Stamp.WorkbookName);
        }

        [Fact]
        public void The_items_words_and_the_dialogs_are_the_owners()
        {
            // "Calculate, a middle dot, inputs changed" (#526 -7750097586); "RebarX BBS written" (#306 -7796198447, question 8).
            // Each is compared with the words typed above, never with itself.
            Assert.Equal(RebarXCalculate.InputsChangedText, InputsChanged);
            Assert.Equal(RebarXCalculate.WrittenText, WrittenWords);
            // One dialog after a press that wrote nothing (the owner's choice of 2026-12-20 on #1095).
            Assert.Equal(FailedTitle, RebarXCalculate.WriteFailedTitle("RebarX"));
            Assert.Equal(FailedBody, RebarXCalculate.WriteFailedBody);
        }

        [Fact]
        public void Calculate_needs_a_clock()
        {
            Assert.Throws<ArgumentNullException>(() => new RebarXCalculate(new Sheets(), TextHasher.Instance, Workbook, null));
        }

        [Fact]
        public void Calculate_refuses_to_run_where_it_cannot()
        {
            // The window gates the press by CanRun. The rule holds inside Run too, whoever calls it: a table Excel refused
            // would be written as one the workbook lacks.
            var calculate = new RebarXCalculate(new Sheets(), TextHasher.Instance, Workbook, () => Pressed);
            var withoutSheets = new RebarXCalculate(null, TextHasher.Instance, Workbook, () => Pressed);

            Assert.Throws<InvalidOperationException>(() => calculate.Run(Reads(refused: PileTables.Piles)));
            Assert.Throws<InvalidOperationException>(() => withoutSheets.Run(Reads()));
            Assert.Null(calculate.LastWritten);
        }

        [Fact]
        public void A_press_that_wrote_nothing_leaves_the_fingerprint_of_the_last_BBS_written()
        {
            var sheets = new Sheets { Answer = AWrittenWrite() };
            var calculate = new RebarXCalculate(sheets, TextHasher.Instance, Workbook, () => Pressed);
            Dictionary<TableSchema, ReadResult> reads = Reads();
            calculate.Run(reads);
            string written = calculate.LastWritten;
            Assert.Equal(calculate.FingerprintOf(reads), written);

            // The inputs change, and the presses that follow are refused, then fail, then throw.
            Dictionary<TableSchema, ReadResult> changed = Reads(instead: OnePile());
            sheets.Answer = ResultSheetsWrite.Refused("RebarX BBS", TablesElsewhere());
            calculate.Run(changed);
            sheets.Answer = ResultSheetsWrite.Failed(null, "RebarX BBS", cutOff: false, leftSheet: null,
                                                     error: new InvalidOperationException("midway"));
            calculate.Run(changed);
            sheets.Throw = new InvalidOperationException("planning failed");
            Assert.Throws<InvalidOperationException>(() => calculate.Run(changed));

            Assert.Equal(written, calculate.LastWritten);

            // A press that is written makes it the fingerprint of what it wrote.
            sheets.Throw = null;
            sheets.Answer = AWrittenWrite();
            calculate.Run(changed);
            Assert.Equal(calculate.FingerprintOf(changed), calculate.LastWritten);
        }

        // ---- The item in the status line ----

        [Fact]
        public void A_written_BBS_reads_RebarX_BBS_written_until_the_inputs_change()
        {
            var sheets = new Sheets { Answer = AWrittenWrite() };
            var context = new Context();
            var reader = Reader.OfExample();
            using (var content = Window(context, reader, sheets, TextHasher.Instance))
            {
                StatusItem item = Item(content);
                Assert.Equal(InputsChanged, item.Text);

                Assert.True(item.Place.Press());

                Assert.Equal(WrittenWords, item.Text);
                Assert.Single(sheets.Calls);
                Assert.Empty(context.Warned);
                Assert.Equal(1, context.Redraws);

                // The workbook's Piles change while the window is open, and Recognize again reads them.
                reader.Add(new[] { OnePile() });
                RecognizeAgain(content);

                Assert.Equal(InputsChanged, Item(content).Text);

                // And a press on the changed inputs writes them, and says so.
                Assert.True(Item(content).Place.Press());
                Assert.Equal(WrittenWords, Item(content).Text);
                Assert.Equal(2, sheets.Calls.Count);
            }
        }

        [Fact]
        public void Recognize_again_that_finds_the_same_tables_keeps_RebarX_BBS_written()
        {
            // The words follow the fingerprint of what was written, not the fact of a read.
            var sheets = new Sheets { Answer = AWrittenWrite() };
            using (var content = Window(new Context(), Reader.OfExample(), sheets, TextHasher.Instance))
            {
                Assert.True(Item(content).Place.Press());

                RecognizeAgain(content);

                Assert.Equal(WrittenWords, Item(content).Text);
                Assert.Single(sheets.Calls);
            }
        }

        // ---- How the press tells the user it wrote nothing ----

        [Fact]
        public void A_refused_write_keeps_inputs_changed_and_warns()
        {
            var sheets = new Sheets { Answer = ResultSheetsWrite.Refused("RebarX BBS", TablesElsewhere()) };
            var context = new Context();
            using (var content = Window(context, Reader.OfExample(), sheets, TextHasher.Instance))
            {
                StatusItem item = Item(content);
                Assert.True(item.Place.Press());

                Assert.Equal(InputsChanged, item.Text);
                // The log holds the status, the refusal's kind and the sheet; the dialog sends the user to it.
                string warning = Assert.Single(context.Warnings);
                Assert.Contains("Refused", warning);
                Assert.Contains("TablesElsewhere", warning);
                Assert.Contains("RebarX BBS", warning);
                Assert.Equal((FailedTitle, FailedBody), Assert.Single(context.Warned));
                Assert.Equal("log", context.First);
                Assert.Equal(1, context.Redraws);
            }
        }

        [Theory]
        [InlineData(ResultSheetsBlock.StructureProtected)]
        [InlineData(ResultSheetsBlock.WorkbookClosed)]
        public void A_blocked_write_is_logged_with_its_block_and_warns(ResultSheetsBlock block)
        {
            // A block of a sheet names the sheet; a block of the whole workbook names none.
            bool wholeWorkbook = block == ResultSheetsBlock.WorkbookClosed;
            var sheets = new Sheets
            {
                Answer = wholeWorkbook ? ResultSheetsWrite.Blocked(block) : ResultSheetsWrite.Blocked(block, "RebarX BBS"),
            };
            var context = new Context();
            using (var content = Window(context, Reader.OfExample(), sheets, TextHasher.Instance))
            {
                StatusItem item = Item(content);
                Assert.True(item.Place.Press());

                string warning = Assert.Single(context.Warnings);
                Assert.Contains("Blocked", warning);
                Assert.Contains(block.ToString(), warning);
                Assert.Equal(!wholeWorkbook, warning.Contains("RebarX BBS"));
                Assert.Equal((FailedTitle, FailedBody), Assert.Single(context.Warned));
                Assert.Equal(InputsChanged, item.Text);
            }
        }

        [Fact]
        public void A_failed_write_that_cut_off_no_sheet_is_logged_with_its_errors_type_and_warned()
        {
            // The sheet was added for this write, so none was cut off: it is deleted again. Of the error only its type reaches
            // the log, since its message may hold a path.
            var error = new InvalidOperationException(@"C:\Users\somebody\Book1.xlsx");
            var sheets = new Sheets
            {
                Answer = ResultSheetsWrite.Failed(null, "RebarX BBS", cutOff: false, leftSheet: null, error: error),
            };
            var context = new Context();
            using (var content = Window(context, Reader.OfExample(), sheets, TextHasher.Instance))
            {
                StatusItem item = Item(content);
                Assert.True(item.Place.Press());

                string warning = Assert.Single(context.Warnings);
                Assert.Contains("Failed", warning);
                Assert.Contains("InvalidOperationException", warning);
                Assert.Contains("RebarX BBS", warning);
                Assert.DoesNotContain("somebody", warning);
                Assert.Equal((FailedTitle, FailedBody), Assert.Single(context.Warned));
                Assert.Equal(InputsChanged, item.Text);
            }
        }

        [Fact]
        public void A_write_cut_off_warns_with_the_owners_words()
        {
            // The sheet rewritten in place is still in the workbook, here under a diverted name: the words name that sheet
            // (#638 -7799091212), not the sheet the set asked for.
            const string sheet = "RebarX BBS (2)";
            var sheets = new Sheets
            {
                Answer = ResultSheetsWrite.Failed(null, sheet, cutOff: true, leftSheet: null, error: new InvalidOperationException("midway")),
            };
            var context = new Context();
            using (var content = Window(context, Reader.OfExample(), sheets, TextHasher.Instance))
            {
                StatusItem item = Item(content);
                Assert.True(item.Place.Press());

                Assert.Equal(("RebarX couldn't finish the results",
                              "Writing stopped partway through the sheet '" + sheet + "', so it may hold only part of the new results. "
                              + "Calculate again. If RebarX then refuses the sheet, delete it or put its tables back as RebarX wrote them."),
                             Assert.Single(context.Warned));
                Assert.Equal((ResultSheetsCopy.CutOffTitle("RebarX"), ResultSheetsCopy.CutOffBody("RebarX", sheet)),
                             Assert.Single(context.Warned));
                Assert.Equal(InputsChanged, item.Text);
            }
        }

        [Fact]
        public void An_exception_from_the_write_is_logged_and_warned_and_the_window_stays()
        {
            // A failure while the host planned the write, before any sheet was touched (IResultSheets), reaches the content as
            // it is; its message holds a path.
            var sheets = new Sheets { Throw = new InvalidOperationException(@"C:\Users\somebody\Book1.xlsx") };
            var context = new Context();
            using (var content = Window(context, Reader.OfExample(), sheets, TextHasher.Instance))
            {
                StatusItem item = Item(content);

                // No exception leaves the press, and the press ran.
                bool pressed = false;
                Assert.Null(Record.Exception(() => pressed = item.Place.Press()));
                Assert.True(pressed);

                // The type alone is logged, with the sheet.
                string warning = Assert.Single(context.Warnings);
                Assert.Contains("InvalidOperationException", warning);
                Assert.Contains("RebarX BBS", warning);
                Assert.DoesNotContain("somebody", warning);
                Assert.Equal((FailedTitle, FailedBody), Assert.Single(context.Warned));
                Assert.Equal("log", context.First);
                Assert.Equal(InputsChanged, item.Text);
            }
        }

        // ---- The press gives the window what Calculate needs ----

        [Fact]
        public async Task A_press_gives_its_window_what_Calculate_needs()
        {
            var sheets = new Sheets { Answer = AWrittenWrite() };
            var shell = new Shell();
            var module = new RebarXModule();
            module.Initialize(new Host(shell, sheets, TextHasher.Instance, Reader.OfExample()));
            var workbook = new WorkbookRef("wb-2", "Bridges.xlsx");

            await module.RunEntryAsync(new EntryContext(RebarXModule.OpenCommand, workbook, IntPtr.Zero), CancellationToken.None);

            // The window's content, as the shell makes it for the press.
            using (IShellContent content = Assert.Single(shell.Opens).Factory.Create(null))
            {
                StatusItem item = Assert.Single(content.Content.StatusItems);
                Assert.Equal(ButtonState.Active, item.Place.State);
                Assert.True(item.Place.Press());

                // The write goes to the press's workbook, by the host's sheets.
                var call = Assert.Single(sheets.Calls);
                Assert.Same(workbook, call.Workbook);
                Assert.Equal("Bridges.xlsx", call.Set.Stamp.WorkbookName);
                Assert.Equal(WrittenWords, item.Text);
            }
        }

        [Theory]
        [InlineData(true, false)]
        [InlineData(false, true)]
        [InlineData(false, false)]
        public async Task A_host_without_what_Calculate_needs_opens_the_window_with_its_item_inactive(bool givesSheets, bool givesHasher)
        {
            var sheets = new Sheets { Answer = AWrittenWrite() };
            var shell = new Shell();
            var module = new RebarXModule();
            module.Initialize(new Host(shell, givesSheets ? sheets : null, givesHasher ? TextHasher.Instance : null, Reader.OfExample()));

            await module.RunEntryAsync(new EntryContext(RebarXModule.OpenCommand, Workbook, IntPtr.Zero), CancellationToken.None);

            using (IShellContent content = Assert.Single(shell.Opens).Factory.Create(null))
            {
                StatusItem item = Assert.Single(content.Content.StatusItems);
                Assert.Equal(InputsChanged, item.Text);
                Assert.Equal((ButtonState.Inactive, InactiveReason.CannotActNow), (item.Place.State, item.Place.Reason));

                // The window cannot press it, and nothing is written.
                Assert.False(item.Place.Press());
                Assert.Empty(sheets.Calls);
            }
        }

        // ---- What the tests stand on ----

        /// <summary>
        /// The ten tables as <see cref="RebarXContent"/> reads them: each found as the example has it, unless the table
        /// <paramref name="refused"/> names was refused with <paramref name="outcome"/>, or the table <paramref name="missing"/>
        /// names is not in the workbook. A table of <paramref name="instead"/> takes the example's place.
        /// </summary>
        private static Dictionary<TableSchema, ReadResult> Reads(string refused = null, WriteOutcome outcome = WriteOutcome.Busy,
                                                                 string missing = null, params TableSnapshot[] instead)
        {
            var reads = new Dictionary<TableSchema, ReadResult>();
            foreach (TableSchema schema in RebarXTables.All)
            {
                TableSnapshot table = instead.FirstOrDefault(t => t.TableId == schema.TableId) ?? Example.Table(schema.TableId);
                reads[schema] = schema.TableId == refused ? ReadResult.Fail(outcome, null)
                                : schema.TableId == missing ? ReadResult.Fail(WriteOutcome.Missing, null)
                                : ReadResult.Of(table);
            }
            return reads;
        }

        // The Piles table with one pile, where the example has 24.
        private static TableSnapshot OnePile() =>
            Sheet.Read(RebarXTables.Piles, Sheet.Row("P1", "P1", 1000, 2000, -2.5, -20.575, null, null, "PC1"));

        // A write that was written, as the host answers it.
        private static ResultSheetsWrite AWrittenWrite() =>
            ResultSheetsWrite.Written(new[]
            {
                new WrittenResultSheet("RebarX BBS", created: true, isDiverted: false, outputFingerprint: new string('b', 64),
                                       droppedTables: null, changedTables: null, pageSetupApplied: false),
            });

        // A refusal as the planner gives it: the BBS's table sits on a sheet the user renamed, as Modules.Tests builds one.
        private static ResultSheetRefusal TablesElsewhere()
        {
            ResultSheetSet set = RebarXBbs.Of(BbsSchedule.Of(PileInput.Read(Example.Workbook())), Pressed, "Piles.xlsx");
            var workbook = new WorkbookNames(new[] { "Mine" }, new[] { new WorkbookTable("RebarX_BBS", "Mine") }, new string[0]);

            ResultSheetPlan plan = ResultSheetPlanner.Plan(set.Stamp, set.Sheets[0], workbook, name => throw new InvalidOperationException(name));
            Assert.Equal(ResultSheetRefusalKind.TablesElsewhere, plan.Refusal.Kind);
            return plan.Refusal;
        }

        // RebarX's content with everything Calculate needs: the window's side, the reader's tables, the sheets and the hasher.
        private static RebarXContent Window(IShellContext context, ITableReader reader, Sheets sheets, IContentHasher hasher) =>
            new RebarXContent(context, reader, sheets, hasher, Workbook, () => Pressed);

        // Calculate's item, as the window reads it again from the content.
        private static StatusItem Item(RebarXContent content) => Assert.Single(content.Content.StatusItems);

        // Presses Recognize again on a page, as the window does.
        private static void RecognizeAgain(RebarXContent content)
        {
            PageAction again = Assert.Single(content.Content.Page(RebarXContent.PileTypesPage).OtherActions);
            Assert.True(new ButtonSlot(ButtonScope.Fixed, again.Id, null, again.Action).Press());
        }

        /// <summary>
        /// The host's result sheets: each call as it came, and the ending the test sets (<see cref="Answer"/>) or the exception
        /// it throws (<see cref="Throw"/>), which stands in for a failure while the host plans.
        /// </summary>
        private sealed class Sheets : IResultSheets
        {
            public List<(WorkbookRef Workbook, ResultSheetSet Set, string Fingerprint, ResultSheetAgreements Agreed)> Calls { get; } =
                new List<(WorkbookRef, ResultSheetSet, string, ResultSheetAgreements)>();

            public ResultSheetsWrite Answer { get; set; }

            public Exception Throw { get; set; }

            public ResultSheetsWrite Write(WorkbookRef workbook, ResultSheetSet set, string inputFingerprint, ResultSheetAgreements agreed)
            {
                Calls.Add((workbook, set, inputFingerprint, agreed));
                if (Throw != null) throw Throw;
                return Answer;
            }
        }

        /// <summary>
        /// The window's side as far as Calculate reaches it: its log's warnings, its Warn dialogs and its redraws.
        /// <see cref="First"/> says which of a warning and a dialog came first.
        /// </summary>
        private sealed class Context : IShellContext, IModuleLog, IDialogs
        {
            public List<string> Warnings { get; } = new List<string>();
            public List<(string Title, string Message)> Warned { get; } = new List<(string Title, string Message)>();
            public int Redraws { get; private set; }
            public string First { get; private set; }

            public IWorkbookInfo Workbook => null;
            public IShellDispatcher Dispatcher => null;
            public IDialogs Dialogs => this;
            public IModuleLog Log => this;
            public void Redraw() => Redraws++;
            public TableView CreateTable(TableSchema schema) => throw new InvalidOperationException("No window here.");
            public mbi.platform.drawing.DrawingCanvas CreateCanvas(string caption) => throw new InvalidOperationException("No window here.");
            public ChoiceRow CreateChoiceRow(string label) => throw new InvalidOperationException("No window here.");

            public void Info(string message) { }
            public void Warning(string message)
            {
                Warnings.Add(message);
                First = First ?? "log";
            }
            public void Error(string message, Exception exception) { }

            public void Inform(string title, string message) { }
            public void Warn(string title, string message)
            {
                Warned.Add((title, message));
                First = First ?? "warn";
            }
            public bool Confirm(string title, string message, string confirmLabel) => false;
            public void Success(string title, string message) { }
            public bool Confirm(string title, string message, string confirmLabel, ButtonEmphasis emphasis) => false;
            public string ChooseFolder(string title) => null;
            public string SaveFile(string title, string fileName, string filter) => null;
            // Named as its interface's, since the log's Error of two other arguments stands in the way.
            void IDialogs.Error(string title, string message) { }
        }

        /// <summary>A workbook's tables by id, the example's seven; the test may change them while the window is open.</summary>
        private sealed class Reader : ITableReader
        {
            internal readonly HashSet<TableSchema> Locked = new HashSet<TableSchema>();
            private readonly Dictionary<string, TableSnapshot> _tables = new Dictionary<string, TableSnapshot>(StringComparer.Ordinal);

            /// <summary>The example workbook: each of the seven tables as the example has it.</summary>
            public static Reader OfExample()
            {
                var reader = new Reader();
                foreach (TableSchema schema in RebarXTables.All) reader._tables[schema.TableId] = Example.Table(schema.TableId);
                return reader;
            }

            /// <summary>The workbook as it holds its tables now: each table given takes the place of the one of its id.</summary>
            public void Add(IEnumerable<TableSnapshot> tables)
            {
                foreach (TableSnapshot table in tables) _tables[table.TableId] = table;
            }

            public ReadResult Read(TableSchema schema)
            {
                if (Locked.Contains(schema)) return ReadResult.Fail(WriteOutcome.Locked, null);
                TableSnapshot found;
                return _tables.TryGetValue(schema.TableId, out found) ? ReadResult.Of(found) : ReadResult.Fail(WriteOutcome.Missing, null);
            }
        }

        /// <summary>An IShell that records each open.</summary>
        private sealed class Shell : IShell
        {
            public List<(IShellContentFactory Factory, WorkbookRef Workbook)> Opens { get; } = new List<(IShellContentFactory, WorkbookRef)>();

            public void OpenOrActivate(IShellContentFactory factory, WorkbookRef workbook) => Opens.Add((factory, workbook));
        }

        /// <summary>
        /// The host as RebarX's entry asks it: its shell, the reader of its workbooks' tables, and the two services the test
        /// gives. A service it has none of, or that is not asked for here, answers false.
        /// </summary>
        private sealed class Host : IModuleHost
        {
            private readonly IResultSheets _sheets;
            private readonly IContentHasher _hasher;
            private readonly Reader _reader;

            public Host(IShell shell, IResultSheets sheets, IContentHasher hasher, Reader reader)
            {
                Shell = shell;
                _sheets = sheets;
                _hasher = hasher;
                _reader = reader;
            }

            public IModuleLog Log => null;
            public IDialogs Dialogs => null;
            public IUiDispatcher Ui => null;
            public CancellationToken ShutdownToken => CancellationToken.None;
            public Version HostVersion { get; } = new Version(1, 0, 1, 0);
            public IShell Shell { get; }

            public bool TryGetService<T>(out T service) where T : class
            {
                if (typeof(T) == typeof(IWorkbookTables)) service = (T)(object)new Tables(_reader);
                else if (typeof(T) == typeof(IResultSheets)) service = _sheets as T;
                else if (typeof(T) == typeof(IContentHasher)) service = _hasher as T;
                else service = null;
                return service != null;
            }
        }

        /// <summary>The host's read of a workbook's tables: the one reader the test gave, whichever workbook is asked for.</summary>
        private sealed class Tables : IWorkbookTables
        {
            private readonly ITableReader _reader;

            public Tables(ITableReader reader)
            {
                _reader = reader;
            }

            public ITableReader ReaderFor(WorkbookRef workbook) => _reader;
        }
    }
}
