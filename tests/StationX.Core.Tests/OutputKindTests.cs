using System;
using System.IO;
using System.Linq;
using mbi.stationx.core;
using Xunit;

namespace StationX.Core.Tests
{
    /// <summary>
    /// The outputs an Error can block (design 4.4): the layout gate's two, Editing and Calculation, are kinds and keys
    /// like the others, and the design and the plan list the gate's rows alike (SX-3 part 1).
    /// </summary>
    public class OutputKindTests
    {
        [Fact]
        public void Every_output_kind_has_its_value()
        {
            var kinds = (OutputKind[])Enum.GetValues(typeof(OutputKind));

            Assert.Equal(new[]
                         {
                             "RoadAxis", "Profile", "RoadSurface", "AxisOffsets", "Editing", "Calculation",
                         },
                         Enum.GetNames(typeof(OutputKind)));
            Assert.Equal(new[] { 0, 1, 2, 3, 4, 5 }, kinds.Select(kind => (int)kind).ToArray());
        }

        [Theory]
        [InlineData(OutputKind.Editing)]
        [InlineData(OutputKind.Calculation)]
        public void The_gate_outputs_are_keys_like_the_others(OutputKind kind)
        {
            var key = new OutputKey(kind, null);

            Assert.Equal(kind, key.Kind);
            Assert.Null(key.Subject);
        }

        [Theory]
        [InlineData("design-stationx.md")]
        [InlineData("STATIONX-DESIGN.md")]
        public void The_design_lists_the_gate_rows_alike(string file)
        {
            // The last cell of an output table's row is what blocks the output directly (design 4.4, plan 4.4.5).
            Assert.Contains("T-05, T-06, T-07", Row(file, "| Editing |"));
            Assert.Contains("T-05, T-07", Row(file, "| Calculation |"));
            Assert.Contains("H-06; C-04 on an element's turn", Row(file, "| RoadAxis |"));
        }

        [Fact]
        public void The_catalogue_lists_H06()
        {
            string[] lines = Document("design-stationx.md");

            // The core raises H-06 (Rules.NoElements), so the catalogue lists it: one row, not none and not a copy.
            Assert.Single(lines, line => line.StartsWith("| H-06 |", StringComparison.Ordinal));
        }

        [Theory]
        [InlineData("design-stationx.md")]
        [InlineData("STATIONX-DESIGN.md")]
        public void The_sketches_name_the_core_table_InputTable(string file)
        {
            string[] lines = Document(file);

            // The core never reuses a platform type's name (plan 4.4.2), and mbi.platform.editing has a RawTable.
            Assert.Contains(lines, line => line.Contains("public sealed class InputTable"));
            Assert.DoesNotContain(lines, line => line.Contains("public sealed class RawTable"));
        }

        /// <summary>
        /// The lines of one of the two design documents in docs/stationx. The repository root is found as
        /// CoreRuleGuardTests finds it: the first folder above the test's that holds mbiXaddin.slnx.
        /// </summary>
        private static string[] Document(string file)
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "mbiXaddin.slnx")))
                dir = dir.Parent;
            Assert.True(dir != null, "Could not find the repository root from " + AppContext.BaseDirectory);

            string path = Path.Combine(dir.FullName, "docs", "stationx", file);
            Assert.True(File.Exists(path), "Expected a file at " + path);
            return File.ReadAllLines(path);
        }

        /// <summary>
        /// The one line of a document that starts with <paramref name="start"/>: a table row, found by its first cell.
        /// </summary>
        private static string Row(string file, string start)
        {
            return Assert.Single(Document(file), line => line.StartsWith(start, StringComparison.Ordinal));
        }
    }
}
