using System;
using System.Linq;
using mbi.platform;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.validation;
using mbi.stationx.core;
using mbi.stationx.ui;
using mbi.window.pages;
using Xunit;

namespace StationX.Pages.Tests
{
    public class FindingTests : IContentHasher
    {
        private const string Project = StationXLayout.ProjectTable;
        private const string Elements = StationXLayout.AlignmentTable;
        private readonly StationProduct _product = new StationProduct();

        // Deliberately colliding fingerprints. A stable fingerprint alone cannot address a row after a sort.
        public string Sha256Hex(string text) => new string('0', 64);

        private (WorkbookSnapshot Snapshot, FindingSet Findings) Check(object[,] elements, TypedRow typing = null,
                                                                      object title = null)
        {
            var settings = new object[,]
            {
                { "Alignment start station", 1000d, "m" },
                { "Alignment start E", 500000d, "m" },
                { "Alignment start N", 2500000d, "m" },
                { "Alignment start azimuth", 0d, "°" },
                { "Matching tolerance", 0.03, "m" },
                { "Table layout version", 1d, null },
                { "Project name", title, null }
            };
            var tables = _product.Format.Tables.Select(schema =>
            {
                var headers = new object[1, schema.Columns.Count];
                for (int i = 0; i < schema.Columns.Count; ++i) headers[0, i] = schema.Columns[i].Header;
                object[,] body = schema.TableId == Project ? settings : elements;
                var raw = new RawTable(schema.TableId, 4, headers.Length, headers, body.GetLength(0), body, false);
                return TableReading.Read(schema, raw, this);
            }).ToArray();
            var snapshot = new WorkbookSnapshot(tables, 1, this);
            var read = ProjectReader.Read(tables.Select(t => new InputTable(t.TableId, t.Headers,
                t.TableId == Project ? settings : elements, false)).ToArray());
            return (snapshot, StationFindings.Of(snapshot, read, typing));
        }

        [Fact]
        public void A_fix_is_never_applied_to_a_reordered_snapshot_or_another_project()
        {
            var a = Check(new object[,] {
                { 1d, "Straigt", 30d, null, null, null },
                { 2d, "Straight", 90d, null, null, null }
            });
            var b = Check(new object[,] {
                { 2d, "Straight", 90d, null, null, null },
                { 1d, "Straigt", 30d, null, null, null }
            });
            var finding = Assert.Single(a.Findings.Findings);
            var fix = finding.Fixes.Single(f => f.Kind == FixKind.Edit);
            var set = Assert.Single(fix.Build(a.Snapshot).Sets);
            Assert.Equal(5, set.Row.SheetRow);
            Assert.Equal("1", set.Row.Key);
            Assert.Equal("Straight", set.Value.Text);
            Assert.Null(fix.Build(b.Snapshot));
            Assert.Equal("alignment", finding.SectionId);
            Assert.Contains(TableEntities.Row(Elements, "1"), finding.Subjects);
        }

        [Fact]
        public void The_same_excel_error_has_one_key_in_the_table_and_the_product()
        {
            object error = ExcelValues.ToValue2(CellValue.FromError(2007));
            var result = Check(new object[,] { { 2d, "Straight", error, null, null, null } }, title: error);
            var first = TableFindings.Of(result.Snapshot, _product.SectionOf);
            Assert.Equal(2, first.Count);
            Assert.Equal(2, result.Findings.Findings.Count);
            foreach (var fault in first)
            {
                var found = result.Findings.Findings.Single(f => f.Key == fault.Key);
                Assert.Contains("C-03", found.Detail);
                Assert.Contains(found.Fixes, f => f.Kind == FixKind.Navigate);
            }
            var project = result.Findings.Findings.Single(f => f.SectionId == "project");
            Assert.Contains(TableEntities.Cell(Project, "Project name", "Value"), project.Subjects);
        }

        [Fact]
        public void A_repeated_number_groups_the_rows_and_repairs_them_in_one_batch()
        {
            var result = Check(new object[,] {
                { 4d, "Straight", 100d, null, null, null },
                { 4d, "Straight", 50d, null, null, null }
            });
            var finding = Assert.Single(result.Findings.Findings);
            var table = Assert.Single(TableFindings.Of(result.Snapshot, _product.SectionOf));
            Assert.Equal(table.Key, finding.Key);
            Assert.Contains("H-05", finding.Detail);
            var destinations = StationIssues.IndexRows(result.Snapshot);
            Assert.Null(destinations[TableEntities.Row(Elements, "4")]);
            Assert.NotNull(destinations[TableEntities.Row(Project, "Project name")]);
            var fix = finding.Fixes.Single(f => f.Kind == FixKind.Edit);
            var sets = fix.Build(result.Snapshot).Sets;
            Assert.Equal(new[] { 5, 6 }, sets.Select(s => s.Row.SheetRow));
            Assert.Equal(new[] { 1d, 2d }, sets.Select(s => s.Value.Number));
        }

        [Fact]
        public void Missing_curve_fields_explain_what_to_enter_and_where()
        {
            var result = Check(new object[,] { { 1d, "Arc", 10d, 100d, null, null } });
            var finding = Assert.Single(result.Findings.Findings);
            Assert.Contains("Left or Right", finding.Title);
            Assert.Equal(TableEntities.Cell(Elements, "1", "Turn"), Assert.Single(finding.Fixes).Target);
        }

        [Fact]
        public void Two_bad_values_under_one_repeated_key_do_not_offer_an_ambiguous_edit()
        {
            var result = Check(new object[,] {
                { 4d, "Straigt", 100d, null, null, null },
                { 4d, "Arcc", 50d, null, null, null }
            });
            Assert.Equal(2, result.Findings.Count(Severity.Error));
            var finding = result.Findings.Findings.Single(f => f.RuleId == "C-06");
            Assert.DoesNotContain(finding.Fixes, f => f.Kind == FixKind.Edit);
        }

        [Fact]
        public void Only_blanks_on_the_row_being_typed_are_quiet()
        {
            var rows = new object[,] {
                { 1d, "Straight", null, null, null, null },
                { 2d, "Straight", null, null, null, null }
            };
            var active = Check(rows, new TypedRow(Elements, 5));
            Assert.DoesNotContain(active.Findings.Findings,
                f => f.Severity == Severity.Error && f.Subjects.Contains(TableEntities.Row(Elements, "1")));
            Assert.Equal(1, active.Findings.Count(Severity.Error));
            Assert.Equal(2, Check(rows).Findings.Count(Severity.Error));
        }
    }
}
