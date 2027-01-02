using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using mbi.platform.editing;
using mbi.platform.projects;
using mbi.project.file;
using mbi.rebarx.core;
using mbi.rebarx.pages;
using mbi.rebarx.ui;
using mbi.rebarx.ui.results;
using mbi.window.pages;
using RebarX.Tests;
using RebarX.UI.Tests;
using Xunit;

namespace RebarX.Pages.Tests
{
    /// <summary>The Piles page as data (#2067), with no window.</summary>
    public class PilesBodyTests
    {
        private static readonly string TypeColumn = RebarXTables.HeaderOf(PileTables.Piles, PileTables.Type), CapColumn = RebarXTables.HeaderOf(PileTables.Piles, PileTables.Cap);

        // The page over the example's tables, but for the reads given.
        private static TablePart Part(params (TableSchema Schema, ReadResult Read)[] reads) => Assert.Single(PilesBody.Of(schema =>
        {
            Assert.Contains(schema, new[] { RebarXTables.Piles, RebarXTables.PileTypes, RebarXTables.PileCaps });
            return reads.Where(r => r.Schema == schema).Select(r => r.Read).FirstOrDefault() ?? ReadResult.Of(Example.Table(schema.TableId));
        }).Tables);

        private static string[] Offered(TablePart part, string column) => part.Lists.Single(l => l.Header == column).Items.ToArray();

        [Fact]
        public void The_part_is_what_the_window_adds_to_Piles()
        {
            TablePart part = Part();

            Assert.Same(RebarXTables.Piles, part.Schema);
            Assert.Null(part.Caption);
            Assert.Null(part.WhyNoRows);
            Assert.Equal(("Add pile", "New pile", "No piles yet. Add one, or leave the table empty: the schedule then uses each type's typed count.", true), (part.Words.Add, part.Words.NewRow, part.Words.Empty, part.Words.RowMarks));
            Assert.Equal(new[] { TypeColumn, CapColumn }, part.Lists.Select(l => l.Header));
            Assert.Equal(new[] { "X9 is not a pile type in Pile types.", "X9 is not a pile cap in Pile caps." }, part.Lists.Select(l => l.OffList("X9")));
            Assert.Equal((Func<EditTicket, TableSnapshot, string>)KeyFaults.Refused, part.RefusalWords);
            Assert.True(part.FaultsInFindings);
            Assert.True(part.Derived.Count == 0 && part.Fallbacks.Count == 0 && part.Filled.Count == 0 && part.Shows == null && part.NewRow == null && part.AfterDelete == null);
        }

        [Fact]
        public void The_lists_hold_each_name_once()
        {
            object[][] names = new[] { " P1 ", "", "p1", "P2" }.Select(n => Sheet.Row(n, 1000)).ToArray();
            TablePart part = Part((RebarXTables.PileTypes, ReadResult.Of(Sheet.Read(RebarXTables.PileTypes, names))),
                                  (RebarXTables.PileCaps, ReadResult.Of(Sheet.Read(RebarXTables.PileCaps, names))));

            Assert.Equal(new[] { "P1", "P2" }, Offered(part, TypeColumn));
            Assert.Equal(new[] { "P1", "P2" }, Offered(part, CapColumn));
        }

        public static IEnumerable<object[]> Sources() =>
            from types in new[] { true, false } from outcome in new[] { WriteOutcome.Missing, WriteOutcome.Busy } select new object[] { types, outcome.ToString() };

        [Theory]
        [MemberData(nameof(Sources))]
        public void A_source_not_read_offers_nothing(bool types, string outcome)
        {
            TablePart part = Part((types ? RebarXTables.PileTypes : RebarXTables.PileCaps, ReadResult.Fail((WriteOutcome)Enum.Parse(typeof(WriteOutcome), outcome), null)));

            Assert.Empty(Offered(part, types ? TypeColumn : CapColumn));
            Assert.NotEmpty(Offered(part, types ? CapColumn : TypeColumn));
        }

        [Fact]
        public void Piles_not_read_says_why()
        {
            TablePart missing = Part((RebarXTables.Piles, ReadResult.Fail(WriteOutcome.Missing, null))), busy = Part((RebarXTables.Piles, ReadResult.Fail(WriteOutcome.Busy, "editing")));

            Assert.Equal("The table RebarX_Piles is not in this workbook.", missing.WhyNoRows);
            Assert.Equal("Piles could not be read while Excel was busy. Choose Recognize again.", busy.WhyNoRows);
            Assert.Equal(("Add pile", "Add pile"), (missing.Words.Add, busy.Words.Add));
        }

        private static readonly string PileName = RebarXTables.HeaderOf(PileTables.Piles, PileTables.Pile);
        private static readonly string[] LastPile = { "", "P1", "1018", "2010.8", "-2.5", CellValue.FromNumber(-20.575).ToString(), "", "", "PC1" };

        private static string[] Pile(string name) => LastPile.Select((v, i) => i == 0 ? name : v).ToArray();

        private static CellValue CellOf(object cell) =>
            cell == null ? CellValue.Empty : cell is string text ? CellValue.FromText(text)
            : cell is bool flag ? CellValue.FromBoolean(flag) : CellValue.FromNumber(Convert.ToDouble(cell, CultureInfo.InvariantCulture));

        private static async Task OpenExampleAsync(Action<OpenProject, TableSession> test)
        {
            string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".xlsx");
            var host = new NoHost();
            var owner = new RebarXPaged(host, SheetFontOfWindows.Read, null);
            var tables = RebarXTables.All.Select(schema =>
            {
                var headers = schema.Columns.Select(c => c.Header).ToArray();
                return new TableContent(schema.TableId, schema.DefaultName, TableSheetLayout.HeaderRow, headers,
                    Example.Rows()[schema.TableId].Select(r => (IReadOnlyList<CellValue>)Enumerable.Range(0, headers.Length)
                        .Select(i => CellOf(i < r.Length ? r[i] : null)).ToArray()));
            }).ToArray();
            try
            {
                File.WriteAllBytes(path, ProjectFileWriter.Write(owner.Product.Format, new ProjectFileContent(tables)));
                using var projects = new Projects(new[] { owner.Product }, new ProjectFiles(), TextHasher.Instance, host, host, () => DateTimeOffset.Now, TimeSpan.Zero);
                var project = (await projects.OpenAsync(path)).Project;
                Assert.NotNull(project);
                using var pages = owner.CreatePages(project, project.Work);
                TablePart PilesPart() => Assert.Single(Assert.IsType<TablesBody>(pages.Body(RebarXPages.PilesPage)).Tables);
                using var session = new TableSession(project.Edits, PilesPart(), new EditNumbers(), NumberFormatInfo.InvariantInfo);
                pages.BodyChanged += id => { if (id == RebarXPages.PilesPage) session.Take(PilesPart()); };
                test(project, session);
            }
            finally { File.Delete(path); }
        }

        // Add pile starts with the last pile's values, and not its name (#2068, #1719).
        [Fact]
        public Task Add_copies_the_last_pile_but_not_its_name() => OpenExampleAsync((project, session) =>
        {
            var before = project.Edits.Current;
            int rows = before.Tables[PileTables.Piles].Rows.Count;
            int added = session.Add();
            Assert.Equal(rows + 1, session.Rows.Count);
            Assert.Equal(new[] { "", "P1", "1018", "2010.8", "-2.5", (-20.575).ToString("G15", NumberFormatInfo.InvariantInfo), "", "", "PC1" },
                session.CellsOf(added).Take(LastPile.Length).Select(c => c.Opens));
            Assert.Same(before, project.Edits.Current);

            session.Type(1, added, PileName, "P99");
            var stored = project.Edits.Current.Tables[PileTables.Piles].Rows;
            Assert.Equal(rows + 1, stored.Count);
            Assert.Equal(Pile("P99"), RebarXTables.Piles.Columns.Take(LastPile.Length).Select(c => stored[rows][c.Header].ToString()));
        });

        // The renamed type is offered; Piles' P1, which Pile types no longer holds, is marked (#1301).
        [Fact]
        public Task TypeList_FollowsANewType() => OpenExampleAsync((project, session) =>
        {
            Assert.Equal(new[] { "P1" }, Offered(session.Part, TypeColumn));
            var row = project.Edits.Current.Tables[PileTables.Types].Rows[0];
            Assert.Equal(EditStatus.Written, project.Edits.Submit(new EditBatch("Rename")
                .Set(PileTables.Types, new RowRef(row.Key, row.SheetRow), RebarXTables.HeaderOf(PileTables.Types, PileTables.Type), CellValue.FromText("P7"))).Status);

            Assert.Equal(new[] { "P7" }, Offered(session.Part, TypeColumn));
            Assert.Equal("Warning: P1 is not a pile type in Pile types.",
                session.CellsOf(session.Rows[0]).Single(c => c.Header == TypeColumn).Mark.Text);
        });

        // The renamed cap is offered; Piles' PC1, which Pile caps no longer holds, is marked (#1301).
        [Fact]
        public Task CapList_FollowsPileCaps() => OpenExampleAsync((project, session) =>
        {
            Assert.Equal(new[] { "PC1" }, Offered(session.Part, CapColumn));
            var row = project.Edits.Current.Tables[PileTables.Caps].Rows[0];
            Assert.Equal(EditStatus.Written, project.Edits.Submit(new EditBatch("Rename")
                .Set(PileTables.Caps, new RowRef(row.Key, row.SheetRow), RebarXTables.HeaderOf(PileTables.Caps, PileTables.Cap), CellValue.FromText("PC2"))).Status);

            Assert.Equal(new[] { "PC2" }, Offered(session.Part, CapColumn));
            Assert.Equal("Warning: PC1 is not a pile cap in Pile caps.",
                session.CellsOf(session.Rows[0]).Single(c => c.Header == CapColumn).Mark.Text);
        });

        // RebarX's checks trim a mark before matching it (PileMarks.Normalize): a mark with spaces around it is not marked (#1301).
        [Fact]
        public Task MarkWithSpaces_TypedInExcel_IsNotMarked() => OpenExampleAsync((project, session) =>
        {
            var row = project.Edits.Current.Tables[PileTables.Piles].Rows[0];
            Assert.Equal(EditStatus.Written, project.Edits.Submit(new EditBatch("Spaces")
                .Set(PileTables.Piles, new RowRef(row.Key, row.SheetRow), TypeColumn, CellValue.FromText(" p1 "))).Status);

            Assert.Null(session.CellsOf(session.Rows[0]).Single(c => c.Header == TypeColumn).Mark);
        });
    }
}
