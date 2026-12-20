using System;
using System.Collections.Generic;
using mbi.rebarx.core;
using Xunit;

namespace RebarX.Core.Tests
{
    /// <summary>
    /// The project notes' lines (#681): the user's lines of the drawing sheet's notes block, PROJECT NOTES, which
    /// the sheet prints under the model's notes, as the core reads them from one Settings cell
    /// (docs/rebarx/pages/2026-12-17-drawing-sheet-notes).
    /// </summary>
    public sealed class ProjectNotesTests
    {
        [Fact]
        public void A_null_cell_has_no_lines()
        {
            Assert.Empty(ProjectNotes.Lines(null));
        }

        [Fact]
        public void An_empty_cell_has_no_lines()
        {
            Assert.Empty(ProjectNotes.Lines(""));
        }

        [Fact]
        public void A_blank_cell_has_no_lines()
        {
            Assert.Empty(ProjectNotes.Lines("  \n \r\n\t"));
        }

        [Fact]
        public void One_line_is_one_note()
        {
            Assert.Equal(new[] { "Piles to be tested per spec section 31" },
                         ProjectNotes.Lines("Piles to be tested per spec section 31"));
        }

        [Fact]
        public void Each_line_feed_starts_a_note()
        {
            Assert.Equal(new[] { "A", "B", "C" }, ProjectNotes.Lines("A\nB\nC"));
        }

        [Fact]
        public void A_carriage_return_and_line_feed_is_one_break()
        {
            Assert.Equal(new[] { "A", "B" }, ProjectNotes.Lines("A\r\nB"));
        }

        [Fact]
        public void A_lone_carriage_return_is_a_break()
        {
            Assert.Equal(new[] { "A", "B" }, ProjectNotes.Lines("A\rB"));
        }

        [Fact]
        public void Each_line_is_trimmed()
        {
            Assert.Equal(new[] { "A", "B" }, ProjectNotes.Lines("  A  \n\tB "));

            // string.Trim() trims every white-space character, U+00A0 (a no-break space) among them.
            string noBreakSpace = char.ConvertFromUtf32(0xA0);
            Assert.Equal(new[] { "A" }, ProjectNotes.Lines(noBreakSpace + " A " + noBreakSpace));
        }

        [Fact]
        public void Blank_lines_are_left_out()
        {
            Assert.Equal(new[] { "A", "B" }, ProjectNotes.Lines("\nA\n\n  \nB\n"));
        }

        [Fact]
        public void Case_and_text_are_kept()
        {
            Assert.Equal(new[] { "use B500B steel", "- see spec" }, ProjectNotes.Lines("use B500B steel\n- see spec"));
        }

        [Fact]
        public void There_is_no_limit_on_lines()
        {
            var ten = new List<string>();
            for (int number = 1; number <= 10; number++) ten.Add("N" + number);
            string cell = string.Join("\n", ten);

            Assert.Equal(ten, ProjectNotes.Lines(cell));
        }

        [Fact]
        public void The_lines_cannot_be_changed()
        {
            IList<string> lines = (IList<string>)ProjectNotes.Lines("A\nB");

            Assert.True(lines.IsReadOnly);
            Assert.Throws<NotSupportedException>(() => lines.Add("C"));
        }
    }
}
