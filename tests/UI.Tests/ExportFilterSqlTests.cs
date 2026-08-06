using mbiXaddin.Core.UI;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace UI.Tests
{
    // The single point where export-tree data becomes SQL. Everything here guards one rule: a value
    // never appears in the SQL text — only a parameter name does.
    public class ExportFilterSqlTests
    {
        private static ExportFilterStep Step(string col, params string[] values)
            => new ExportFilterStep(col, values);

        // ── 1. Shape ──

        [Fact]
        public void Single_value_uses_equality()
        {
            var q = ExportFilterSql.Build(new[] { Step("category", "Water proofing") });

            Assert.Equal("[category] = @g0_0", q.Where);
            Assert.Equal("Water proofing", q.Parameters["@g0_0"]);
            Assert.Single(q.Parameters);
        }

        // A node that merged spellings must match all of them, or its export returns fewer rows than
        // the menu item claimed.
        [Fact]
        public void Merged_values_use_IN_with_one_parameter_each()
        {
            var q = ExportFilterSql.Build(new[] { Step("category", "Epoxy", "EPOXY") });

            Assert.Equal("[category] IN (@g0_0, @g0_1)", q.Where);
            Assert.Equal("Epoxy", q.Parameters["@g0_0"]);
            Assert.Equal("EPOXY", q.Parameters["@g0_1"]);
        }

        [Fact]
        public void Levels_are_ANDed_with_parameter_names_that_cannot_collide()
        {
            var q = ExportFilterSql.Build(new[]
            {
                Step("category", "Chemicals", "CHEMICALS"),
                Step("sub", "Epoxy"),
            });

            Assert.Equal("[category] IN (@g0_0, @g0_1) AND [sub] = @g1_0", q.Where);
            Assert.Equal(3, q.Parameters.Count);
            Assert.Equal(q.Parameters.Count, q.Parameters.Keys.Distinct().Count());
        }

        [Fact]
        public void An_empty_path_produces_no_filter_so_everything_exports()
        {
            Assert.Equal(string.Empty, ExportFilterSql.Build(null).Where);
            Assert.Equal(string.Empty, ExportFilterSql.Build(new ExportFilterStep[0]).Where);
            Assert.Empty(ExportFilterSql.Build(new ExportFilterStep[0]).Parameters);
        }

        // ── 2. Values never reach the SQL text ──

        [Theory]
        [InlineData("Epoxy & Cement Flooring")]   // a real Sika category
        [InlineData("Bob's Mix")]
        [InlineData("x'; DROP TABLE T_SIKAEGSHOP; --")]
        [InlineData("100% \"pure\"")]
        public void No_value_ever_appears_in_the_sql_text(string value)
        {
            var q = ExportFilterSql.Build(new[] { Step("category", value) });

            Assert.DoesNotContain(value, q.Where);
            Assert.Equal(value, q.Parameters["@g0_0"]);   // it survives intact as a bound value
            Assert.Equal("[category] = @g0_0", q.Where);
        }

        [Fact]
        public void A_semicolon_in_a_value_cannot_terminate_the_statement()
        {
            // ExportQuerySql.CleanFragment truncates the fragment at the first ';'. If a value were
            // ever interpolated, that truncation would silently mangle the query instead of stopping it.
            var q = ExportFilterSql.Build(new[] { Step("category", "a;b") });
            Assert.DoesNotContain(";", q.Where);
        }

        // ── 3. Column names are identifiers, and get the identifier rule ──

        // Only ']' can close a bracketed identifier early, so only ']' is stripped — '[' inside is an
        // ordinary character. Same rule as Infrastructure.Database.SqlIdentifier.BracketQuote, which
        // this pure file restates rather than references.
        [Fact]
        public void Column_names_are_bracket_quoted_with_the_breakout_character_stripped()
        {
            Assert.Equal("[weird] = @g0_0", ExportFilterSql.Build(new[] { Step("we]i]rd", "v") }).Where);
            Assert.Equal("[we[ird] = @g0_0", ExportFilterSql.Build(new[] { Step("we[i]rd", "v") }).Where);
        }

        [Fact]
        public void A_step_with_no_column_is_skipped()
        {
            var q = ExportFilterSql.Build(new[] { Step(null, "v"), Step("category", "x") });

            // Parameter numbering follows the PATH POSITION, not the emitted-clause position — which is
            // what makes collisions impossible even when steps are skipped.
            Assert.Equal("[category] = @g1_0", q.Where);
            Assert.Equal("x", q.Parameters["@g1_0"]);
            Assert.Single(q.Parameters);
        }

        // ── 4. The dangerous degenerate case ──

        [Fact]
        public void A_step_with_no_values_matches_nothing_rather_than_everything()
        {
            // Omitting the clause would widen the export to the whole table under a menu item that
            // named one category — the failure would look like success.
            var q = ExportFilterSql.Build(new[] { Step("category") });

            Assert.Equal("1 = 0", q.Where);
            Assert.Empty(q.Parameters);
        }

        [Fact]
        public void A_null_value_inside_a_step_is_dropped_not_bound()
        {
            var q = ExportFilterSql.Build(new[] { new ExportFilterStep("category", new[] { "a", null, "b" }) });

            Assert.Equal("[category] IN (@g0_0, @g0_1)", q.Where);
            Assert.Equal(2, q.Parameters.Count);
        }

        // ── 5. End to end from the tree ──

        [Fact]
        public void A_path_straight_out_of_the_tree_builds_a_usable_query()
        {
            var rows = new[]
            {
                new Dictionary<string, string> { ["category"] = "Epoxy" },
                new Dictionary<string, string> { ["category"] = "EPOXY" },
            };
            var tree = ExportTreeBuilder.Build(rows, new ExportTreeOptions { GroupCols = new[] { "category" } });
            var node = Assert.Single(tree.Nodes);

            var q = ExportFilterSql.Build(node.Path);

            // Two rows counted, two values bound — the export cannot return fewer than the menu promised.
            Assert.Equal(2, node.RowCount);
            Assert.Equal(2, q.Parameters.Count);
            Assert.Equal("[category] IN (@g0_0, @g0_1)", q.Where);
        }
    }
}
