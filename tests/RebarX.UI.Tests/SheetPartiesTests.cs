using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;
using mbi.platform.modules;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using Xunit;

namespace RebarX.UI.Tests
{
    /// <summary>
    /// The parties, the revisions and the references tables (#1264, part of #1106 T5a): the three input tables the owner's
    /// agreement on the sheet's blocks adds (#1106 -7891703007), created empty with the other tables, and read into the core
    /// values the sheet's blocks print later. A blank required cell is the platform's Error alone, and its row is left out
    /// (the task owner's answer 2 on #1264).
    /// </summary>
    public class SheetPartiesTests
    {
        [Fact]
        public void Parties_Revisions_References_AreCreatedEmpty()
        {
            var creation = new Creation();
            TableCreationResult result = new RebarXCreate(creation, new WorkbookRef("wb-1", "Towers.xlsx")).Run();

            Assert.Equal(TableCreationStatus.Created, result.Status);
            Assert.Contains(RebarXTables.Parties, creation.Schemas);
            Assert.Contains(RebarXTables.Revisions, creation.Schemas);
            Assert.Contains(RebarXTables.References, creation.Schemas);
            // The Settings row alone: no row in the three new tables (#310, «Settings row only»).
            Assert.Equal(new[] { RebarXTables.Settings.TableId }, creation.StartingRows.Keys);
        }

        [Fact]
        public void All_HasTenTables_TheNewThreeLast()
        {
            Assert.Equal(10, RebarXTables.All.Count);
            Assert.Equal(new[]
            {
                "Parties | RebarX_Parties | RebarX Parties | Role",
                "Revisions | RebarX_Revisions | RebarX Revisions | Rev",
                "References | RebarX_References | RebarX References | Document no.",
            }, RebarXTables.All.Skip(7).Select(t => t.TableId + " | " + t.DefaultName + " | " + t.Layout.SheetName + " | "
                                                    + string.Join(", ", t.KeyHeaders)));
            Assert.Same(RebarXTables.PileCaps, RebarXTables.All[6]);
            Assert.Equal(new[] { PileTables.Parties, PileTables.Revisions, PileTables.References },
                         new[] { RebarXTables.Parties.TableId, RebarXTables.Revisions.TableId, RebarXTables.References.TableId });
        }

        [Fact]
        public void Parties_ReadInRoleOrder()
        {
            TableSnapshot parties = Sheet.Read(RebarXTables.Parties,
                Sheet.Row("Owner", "The owner", "المالك", "Riyadh"),
                Sheet.Row("PMO", "The PMO"),
                Sheet.Row("Contractor", "The contractor"),
                Sheet.Row("owner's designer", "The owner's designer"),
                Sheet.Row("Contractor's designer", "The contractor's designer"),
                Sheet.Row("Owner's consultant", "The consultant"));
            PileInput input = PileInput.Read(Example.Workbook(parties));

            Assert.Equal(new[]
            {
                "2 Contractor The contractor", "4 ContractorDesigner The contractor's designer", "5 OwnerConsultant The consultant",
                "3 OwnerDesigner The owner's designer", "1 Pmo The PMO", "0 Owner The owner",
            }, input.Parties.Select(p => p.Row + " " + p.Role + " " + p.Name));
            Party owner = input.Parties.Last();
            Assert.Equal(("المالك", "Riyadh"), (owner.ArabicName, owner.Address));
        }

        [Fact]
        public void Party_BlankName_IsLeftOut()
        {
            TableSnapshot parties = Sheet.Read(RebarXTables.Parties,
                Sheet.Row("Owner", "  "),
                Sheet.Row("Contractor", "The contractor"),
                Sheet.Row(null, "Nobody's"),
                Sheet.Row("Client", "A client"));
            PileInput input = PileInput.Read(Example.Workbook(parties));

            Assert.Equal(new[] { "1 Contractor" }, input.Parties.Select(p => p.Row + " " + p.Role));
            // The platform reports each row left out, as an Error; the core raises nothing of its own.
            Assert.Equal(new[] { "table.missing-key", "value.missing", "value.not-a-choice" },
                         parties.Problems.Select(p => p.RuleId).OrderBy(r => r, StringComparer.Ordinal));
            Assert.All(parties.Problems, p => Assert.False(PileInput.IsWarning(p)));
            Assert.DoesNotContain(PileSchedule.Build(input.Project).Issues, i => i.Cells.Any(c => c.Table == PileTables.Parties));
        }

        [Fact]
        public void Party_OptionalCellsBlank_ReadEmpty()
        {
            TableSnapshot parties = Sheet.Read(RebarXTables.Parties, Sheet.Row(" Pmo ", "  The PMO  ", null, "   "));
            Party party = Assert.Single(PileInput.Read(Example.Workbook(parties)).Parties);

            Assert.Equal((PartyRole.Pmo, "The PMO", "", ""), (party.Role, party.Name, party.ArabicName, party.Address));
        }

        [Fact]
        public void Revisions_OldestFirst_NumbersCompareAsNumbers()
        {
            TableSnapshot revisions = Sheet.Read(RebarXTables.Revisions,
                Sheet.Row("10", null, "Tenth"),
                Sheet.Row(2, null, "Second"),
                Sheet.Row("0", null, "Issued for approval"),
                Sheet.Row("1", null, "First"));
            PileInput input = PileInput.Read(Example.Workbook(revisions));

            Assert.Equal(new[] { "2 0 Issued for approval", "3 1 First", "1 2 Second", "0 10 Tenth" },
                         input.Revisions.Select(r => r.Row + " " + r.Rev + " " + r.Description));
            Assert.True(Revision.CompareRevs("2", "10") < 0);
        }

        [Fact]
        public void Revisions_LettersCompareIgnoringCase()
        {
            TableSnapshot revisions = Sheet.Read(RebarXTables.Revisions,
                Sheet.Row("c", null, "Third"),
                Sheet.Row("A", null, "First"),
                Sheet.Row("b", null, "Second"));
            PileInput input = PileInput.Read(Example.Workbook(revisions));

            Assert.Equal(new[] { "A", "b", "c" }, input.Revisions.Select(r => r.Rev));
            Assert.Equal(0, Revision.CompareRevs("a", "A"));
            // A number and a letter compare as text: "10" before "1a" before "2".
            Assert.True(Revision.CompareRevs("10", "1a") < 0);
            Assert.True(Revision.CompareRevs("1a", "2") < 0);
        }

        [Fact]
        public void Revision_DateNumber_PrintsIsoDate()
        {
            TableSnapshot revisions = Sheet.Read(RebarXTables.Revisions,
                Sheet.Row("0", 45999, "First issue"),
                Sheet.Row("1", 46000.75, "Second issue"),
                Sheet.Row("2", 1e300, "A number that is no date"));
            PileInput input = PileInput.Read(Example.Workbook(revisions));

            Assert.Equal(new[] { "2025-12-08", "2025-12-09", "1.0000000000000001E+300" }, input.Revisions.Select(r => r.Date));
            Assert.Empty(revisions.Problems);
        }

        [Fact]
        public void Revision_DateNumberFromOADateRefuses_ReadsAsItsText()
        {
            // Under the old guard's bound of 2958466 yet past 9999-12-31 once rounded to the millisecond, and below the
            // lowest OLE date: FromOADate throws on each, so each reads as its text, as 1e300 does, and the read does not
            // throw.
            TableSnapshot revisions = Sheet.Read(RebarXTables.Revisions,
                Sheet.Row("0", 2958465.999999999, "Just under the bound"),
                Sheet.Row("1", -700000, "Before year 100"));
            PileInput input = PileInput.Read(Example.Workbook(revisions));

            Assert.Equal(new[] { "2958465.9999999991", "-700000" }, input.Revisions.Select(r => r.Date));
        }

        [Fact]
        public void Revision_BlankDescription_IsLeftOut()
        {
            TableSnapshot revisions = Sheet.Read(RebarXTables.Revisions,
                Sheet.Row("0", null, "Issued for approval"),
                Sheet.Row("1", null, null),
                Sheet.Row("2", null, "   "));
            PileInput input = PileInput.Read(Example.Workbook(revisions));

            Assert.Equal(new[] { "0 0" }, input.Revisions.Select(r => r.Row + " " + r.Rev));
        }

        [Fact]
        public void References_SharingAKey_OrderedByTheirCells_NotTheirRows()
        {
            // Two rows with one Document no., which the platform reports: they read in the order of their cells, Type "A"
            // before "B", whichever row comes first in the table (the task owner's answer 4 on #1264).
            TableSnapshot bFirst = Sheet.Read(RebarXTables.References, Sheet.Row("B", "GA-1"), Sheet.Row("A", "GA-1"));
            TableSnapshot aFirst = Sheet.Read(RebarXTables.References, Sheet.Row("A", "GA-1"), Sheet.Row("B", "GA-1"));

            Assert.Equal(new[] { "A", "B" }, PileInput.Read(Example.Workbook(bFirst)).References.Select(r => r.Type));
            Assert.Equal(new[] { "A", "B" }, PileInput.Read(Example.Workbook(aFirst)).References.Select(r => r.Type));
        }

        [Fact]
        public void Revision_DateText_KeptAsTyped()
        {
            TableSnapshot revisions = Sheet.Read(RebarXTables.Revisions,
                Sheet.Row("0", "  9 Dec 2025 ", "First issue", " M. B. ", "A. C.", "D. E."),
                Sheet.Row("1", null, "Second issue"));
            PileInput input = PileInput.Read(Example.Workbook(revisions));

            Revision first = input.Revisions.First();
            Assert.Equal(("9 Dec 2025", "M. B.", "A. C.", "D. E."), (first.Date, first.By, first.Checked, first.Approved));
            Revision second = input.Revisions.Last();
            Assert.Equal(("", "", "", ""), (second.Date, second.By, second.Checked, second.Approved));
        }

        [Fact]
        public void References_InDocumentOrder()
        {
            TableSnapshot references = Sheet.Read(RebarXTables.References,
                Sheet.Row("STRUCTURAL", "ST-002"),
                Sheet.Row("GENERAL ARRANGEMENT", "ga-001"),
                Sheet.Row("PILING", "PL-010"),
                Sheet.Row("NOTES", null),
                Sheet.Row(null, "XX-1"));
            PileInput input = PileInput.Read(Example.Workbook(references));

            Assert.Equal(new[] { "1 GENERAL ARRANGEMENT ga-001", "2 PILING PL-010", "0 STRUCTURAL ST-002" },
                         input.References.Select(r => r.Row + " " + r.Type + " " + r.Document));
        }

        [Fact]
        public void MissingTables_ReadAsEmpty()
        {
            // A workbook made before #1264: the seven tables alone.
            PileInput before = PileInput.Read(Sheet.Workbook(RebarXTables.All.Take(7).Select(t => Example.Table(t.TableId)).ToArray()));
            Assert.Empty(before.Parties);
            Assert.Empty(before.Revisions);
            Assert.Empty(before.References);

            PileInput none = PileInput.Read(Sheet.Workbook());
            Assert.Empty(none.Parties);
            Assert.Empty(none.Revisions);
            Assert.Empty(none.References);

            // The three tables raise no core issue: the example's schedule is complete with or without them.
            Assert.True(PileSchedule.Build(before.Project).IsComplete);
        }

        [Fact]
        public void ErrorCell_ReadsBlank()
        {
            TableSnapshot parties = Sheet.Read(RebarXTables.Parties,
                Sheet.Row("Owner", "The owner", Sheet.Error(2042), Sheet.Error(2007)),
                Sheet.Row("Pmo", Sheet.Error(2042)));
            TableSnapshot revisions = Sheet.Read(RebarXTables.Revisions,
                Sheet.Row(1, Sheet.Error(2042), "First", Sheet.Error(2042)),
                Sheet.Row(Sheet.Error(2042), null, "No rev"));
            TableSnapshot references = Sheet.Read(RebarXTables.References,
                Sheet.Row(Sheet.Error(2042), "GA-1"),
                Sheet.Row("PILING", 12));
            PileInput input = PileInput.Read(Example.Workbook(parties, revisions, references));

            Party owner = Assert.Single(input.Parties);
            Assert.Equal((PartyRole.Owner, "", ""), (owner.Role, owner.ArabicName, owner.Address));
            Revision first = Assert.Single(input.Revisions);
            Assert.Equal(("1", "", ""), (first.Rev, first.Date, first.By));
            // A number in a text cell is read as its text.
            Reference piling = Assert.Single(input.References);
            Assert.Equal(("PILING", "12"), (piling.Type, piling.Document));
        }

        [Fact]
        public void Headers_AsTheSpec()
        {
            Assert.Equal(new[]
            {
                "Role | Choice | required |  | Contractor; Contractor's designer; Owner's consultant; Owner's designer; PMO; Owner",
                "Name | Text | required | ",
                "Arabic name | Text | optional | ",
                "Address | Text | optional | ",
            }, RebarXTables.Parties.Columns.Select(Describe));
            Assert.Equal(new[]
            {
                "Rev | Text | required | ", "Date | Text | optional | ", "Description | Text | required | ",
                "By | Text | optional | ", "Checked | Text | optional | ", "Approved | Text | optional | ",
            }, RebarXTables.Revisions.Columns.Select(Describe));
            Assert.Equal(new[] { "Type | Text | required | ", "Document no. | Text | required | " },
                         RebarXTables.References.Columns.Select(Describe));

            // Each column carries the core's name of it, in the spec's order.
            Assert.Equal(new[] { PileTables.Role, PileTables.Name, PileTables.ArabicName, PileTables.Address },
                         RebarXTables.CoreColumns(PileTables.Parties));
            Assert.Equal(new[] { PileTables.Rev, PileTables.Date, PileTables.Description, PileTables.By, PileTables.Checked, PileTables.Approved },
                         RebarXTables.CoreColumns(PileTables.Revisions));
            Assert.Equal(new[] { PileTables.Type, PileTables.Document }, RebarXTables.CoreColumns(PileTables.References));

            // No unit and no number format: these tables hold words.
            Assert.All(new[] { RebarXTables.Parties, RebarXTables.Revisions, RebarXTables.References }.SelectMany(t => t.Columns),
                       c => Assert.Equal((null, null), (c.Unit, c.NumberFormat)));
        }

        [Fact]
        public void Descriptions_NameEveryColumn()
        {
            string Parties(string column) => RebarXTables.HeaderOf(PileTables.Parties, column);
            string Revisions(string column) => RebarXTables.HeaderOf(PileTables.Revisions, column);
            string References(string column) => RebarXTables.HeaderOf(PileTables.References, column);

            string[] expected =
            {
                "One row for each party the drawing sheet prints a block for, by its " + Parties(PileTables.Role) + ". Its block prints its "
                    + Parties(PileTables.Name) + ", its " + Parties(PileTables.ArabicName) + " and its " + Parties(PileTables.Address)
                    + "; a blank " + Parties(PileTables.ArabicName) + " or " + Parties(PileTables.Address) + " prints nothing.",
                "One row for each revision of the drawing sheets. The sheet's revisions block prints its " + Revisions(PileTables.Rev) + ", "
                    + Revisions(PileTables.Date) + ", " + Revisions(PileTables.Description) + ", " + Revisions(PileTables.By) + ", "
                    + Revisions(PileTables.Checked) + " and " + Revisions(PileTables.Approved) + ", the oldest " + Revisions(PileTables.Rev)
                    + " first. A " + Revisions(PileTables.Date) + " is an Excel date, printed as 2025-12-09, or text, printed as typed.",
                "One row for each drawing or document the sheet refers to. The sheet's references block prints its " + References(PileTables.Type)
                    + ", such as GENERAL ARRANGEMENT, and its " + References(PileTables.Document) + ", in the order of the "
                    + References(PileTables.Document) + ".",
            };

            Assert.Equal(expected, RebarXTables.All.Skip(7).Select(t => t.Layout.Description));
            foreach (TableSchema table in RebarXTables.All.Skip(7))
                Assert.All(table.Columns, c => Assert.Contains(c.Header, table.Layout.Description));
        }

        private static string Describe(ColumnSpec column)
        {
            string line = column.Header + " | " + column.Type + " | " + (column.Required ? "required" : "optional") + " | " + column.Unit;
            return column.Choices.Count == 0 ? line : line + " | " + string.Join("; ", column.Choices);
        }

        /// <summary>The host's table creation, which records the one call and answers that every table was created.</summary>
        private sealed class Creation : IWorkbookTableCreation
        {
            public IReadOnlyList<TableSchema> Schemas { get; private set; }

            public IReadOnlyDictionary<string, IReadOnlyList<IReadOnlyDictionary<string, CellValue>>> StartingRows { get; private set; }

            public TableCreationResult Create(WorkbookRef workbook, IReadOnlyList<TableSchema> schemas,
                                              IReadOnlyDictionary<string, IReadOnlyList<IReadOnlyDictionary<string, CellValue>>> startingRows)
            {
                Schemas = schemas;
                StartingRows = startingRows;
                return TableCreationResult.Created(schemas.Select(s => s.DefaultName).ToArray(), new[] { RebarXTables.Settings.DefaultName },
                                                   null, null, null);
            }
        }
    }
}
