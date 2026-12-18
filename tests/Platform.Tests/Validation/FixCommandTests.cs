using System;
using System.Collections.Generic;
using mbi.platform;
using mbi.platform.editing;
using mbi.platform.validation;
using Xunit;

namespace Platform.Tests.Validation
{
    /// <summary>FixCommand (design 3.6.8): a fix is an edit, a module action, or a move to a cell or field.</summary>
    public class FixCommandTests
    {
        private static readonly EntityRef Pile = new EntityRef("row", "piles/P-01");

        [Fact]
        public void An_edit_fix_keeps_its_build_and_nothing_of_the_other_kinds()
        {
            Func<WorkbookSnapshot, EditBatch> build = snapshot => new EditBatch("Set the length");

            FixCommand fix = FixCommand.Edit("Set the length to 12 m", true, build);

            Assert.Equal(FixKind.Edit, fix.Kind);
            Assert.Equal("Set the length to 12 m", fix.Label);
            Assert.True(fix.IsPrimary);
            Assert.Same(build, fix.Build);
            Assert.Null(fix.ActionId);
            Assert.Empty(fix.Arguments);
            Assert.True(fix.Target.IsEmpty);
        }

        [Fact]
        public void An_action_fix_keeps_its_action_and_a_copy_of_its_arguments()
        {
            var arguments = new Dictionary<string, string> { { "table", "piles" }, { "from", "1" } };

            FixCommand fix = FixCommand.Action("Renumber the piles", false, "rebarx.renumber", arguments);
            arguments["from"] = "7";
            arguments.Add("extra", "x");

            Assert.Equal(FixKind.Action, fix.Kind);
            Assert.Equal("Renumber the piles", fix.Label);
            Assert.False(fix.IsPrimary);
            Assert.Equal("rebarx.renumber", fix.ActionId);
            Assert.Equal(2, fix.Arguments.Count);
            Assert.Equal("1", fix.Arguments["from"]);
            Assert.Throws<NotSupportedException>(() => ((IDictionary<string, string>)fix.Arguments).Add("x", "y"));
            Assert.False(fix.Arguments.ContainsKey("FROM"));
            Assert.Null(fix.Build);
            Assert.True(fix.Target.IsEmpty);
        }

        [Fact]
        public void An_action_fix_without_arguments_has_none()
        {
            FixCommand fix = FixCommand.Action("Convert formulas to values", true, "table.values", null);

            Assert.NotNull(fix.Arguments);
            Assert.Empty(fix.Arguments);
        }

        [Fact]
        public void A_navigate_fix_keeps_its_target_and_nothing_of_the_other_kinds()
        {
            FixCommand fix = FixCommand.Navigate("Go to pile P-01", false, Pile);

            Assert.Equal(FixKind.Navigate, fix.Kind);
            Assert.Equal(Pile, fix.Target);
            Assert.Null(fix.Build);
            Assert.Null(fix.ActionId);
            Assert.Empty(fix.Arguments);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void Every_kind_needs_a_label(string label)
        {
            Assert.Throws<ArgumentException>(() => FixCommand.Edit(label, true, s => new EditBatch("x")));
            Assert.Throws<ArgumentException>(() => FixCommand.Action(label, true, "a.b", null));
            Assert.Throws<ArgumentException>(() => FixCommand.Navigate(label, true, Pile));
        }

        [Fact]
        public void An_edit_fix_needs_its_build()
        {
            Assert.Throws<ArgumentNullException>(() => FixCommand.Edit("Fix it", true, null));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("  ")]
        public void An_action_fix_needs_its_action_id(string actionId)
        {
            Assert.Throws<ArgumentException>(() => FixCommand.Action("Fix it", true, actionId, null));
        }

        [Fact]
        public void A_navigate_fix_needs_a_target()
        {
            Assert.Throws<ArgumentException>(() => FixCommand.Navigate("Go there", true, default(EntityRef)));
        }
    }
}
