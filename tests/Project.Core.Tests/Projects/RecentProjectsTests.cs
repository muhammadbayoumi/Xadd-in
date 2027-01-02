using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.projects;
using Xunit;

namespace Project.Core.Tests.Projects
{
    public class RecentProjectsTests
    {
        private static readonly DateTimeOffset BaseTime = new DateTimeOffset(2027, 1, 1, 12, 0, 0, TimeSpan.Zero);

        private static RecentProject Row(string product, string path, int minutes)
        {
            return new RecentProject(product, path, BaseTime.AddMinutes(minutes));
        }

        [Fact]
        public void With_puts_a_new_path_first()
        {
            var old = Row("DuctX", @"C:\Projects\A.xlsx", 10);
            var list = new List<RecentProject> { old };
            var added = Row("DuctX", @"C:\Projects\B.xlsx", 20);

            IReadOnlyList<RecentProject> result = RecentProjects.With(list, added);

            Assert.Equal(new[] { @"C:\Projects\B.xlsx", @"C:\Projects\A.xlsx" }, result.Select(r => r.Path));
        }

        [Fact]
        public void With_replaces_same_path_in_other_letter_cases()
        {
            var list = new List<RecentProject>
            {
                Row("DuctX", @"C:\Projects\Alpha.xlsx", 10),
                Row("DuctX", @"C:\Projects\Beta.xlsx", 5)
            };
            var updated = Row("DuctX", @"c:\projects\alpha.XLSX", 20);

            IReadOnlyList<RecentProject> result = RecentProjects.With(list, updated);

            Assert.Equal(new[] { @"c:\projects\alpha.XLSX", @"C:\Projects\Beta.xlsx" }, result.Select(r => r.Path));
        }

        [Fact]
        public void With_replaces_same_path_under_another_product()
        {
            var list = new List<RecentProject> { Row("PipeY", @"C:\Projects\Shared.xlsx", 10) };
            var updated = Row("DuctX", @"c:\projects\shared.xlsx", 20);

            IReadOnlyList<RecentProject> result = RecentProjects.With(list, updated);

            RecentProject only = Assert.Single(result);
            Assert.Same(updated, only);
        }

        [Fact]
        public void With_places_an_older_time_at_its_position()
        {
            var list = new List<RecentProject>
            {
                Row("DuctX", @"C:\Projects\Newest.xlsx", 30),
                Row("DuctX", @"C:\Projects\Oldest.xlsx", 10)
            };
            var middle = Row("DuctX", @"C:\Projects\Middle.xlsx", 20);

            IReadOnlyList<RecentProject> result = RecentProjects.With(list, middle);

            Assert.Equal(
                new[] { @"C:\Projects\Newest.xlsx", @"C:\Projects\Middle.xlsx", @"C:\Projects\Oldest.xlsx" },
                result.Select(r => r.Path));
        }

        [Fact]
        public void With_keeps_equal_times_in_order_with_used_first()
        {
            var list = new List<RecentProject>
            {
                Row("DuctX", @"C:\Projects\First.xlsx", 10),
                Row("DuctX", @"C:\Projects\Second.xlsx", 10),
                Row("DuctX", @"C:\Projects\Older.xlsx", 5)
            };
            var added = Row("DuctX", @"C:\Projects\New.xlsx", 10);

            IReadOnlyList<RecentProject> result = RecentProjects.With(list, added);

            Assert.Equal(
                new[] { @"C:\Projects\New.xlsx", @"C:\Projects\First.xlsx", @"C:\Projects\Second.xlsx", @"C:\Projects\Older.xlsx" },
                result.Select(r => r.Path));
        }

        [Fact]
        public void With_drops_only_that_products_oldest_beyond_kept()
        {
            var list = new List<RecentProject> { Row("PipeY", @"C:\Projects\Other.xlsx", -10) };
            for (int i = 1; i <= RecentProjects.Kept; i++)
                list.Add(Row("DuctX", @"C:\Projects\D" + i + ".xlsx", i));

            var added = Row("DuctX", @"C:\Projects\New.xlsx", RecentProjects.Kept + 1);
            IReadOnlyList<RecentProject> result = RecentProjects.With(list, added);

            Assert.Equal(RecentProjects.Kept + 1, result.Count);
            Assert.Equal(RecentProjects.Kept, result.Count(r => r.Product == "DuctX"));
            Assert.DoesNotContain(result, r => r.Path == @"C:\Projects\D1.xlsx");
            Assert.Contains(result, r => r.Path == @"C:\Projects\D2.xlsx");
            Assert.Contains(result, r => r.Path == @"C:\Projects\New.xlsx");
            Assert.Contains(result, r => r.Path == @"C:\Projects\Other.xlsx");
        }

        [Fact]
        public void Without_removes_matching_path_in_other_letter_cases()
        {
            var list = new List<RecentProject>
            {
                Row("DuctX", @"C:\Projects\Alpha.xlsx", 10),
                Row("DuctX", @"C:\Projects\Beta.xlsx", 20)
            };

            IReadOnlyList<RecentProject> result = RecentProjects.Without(list, @"c:\projects\ALPHA.xlsx");

            Assert.Equal(new[] { @"C:\Projects\Beta.xlsx" }, result.Select(r => r.Path));
        }

        [Fact]
        public void Without_returns_equal_list_when_path_is_absent()
        {
            var list = new List<RecentProject>
            {
                Row("DuctX", @"C:\Projects\Alpha.xlsx", 10),
                Row("PipeY", @"C:\Projects\Beta.xlsx", 20)
            };

            IReadOnlyList<RecentProject> result = RecentProjects.Without(list, @"C:\Projects\Missing.xlsx");

            Assert.Equal(list, result);
        }

        [Fact]
        public void Of_filters_product_ordinally_skips_open_and_null_orders_newest_first_and_limits()
        {
            var list = new List<RecentProject>
            {
                Row("DuctX", @"C:\Projects\Old.xlsx", 10),
                Row("ductx", @"C:\Projects\WrongCase.xlsx", 50),
                Row("PipeY", @"C:\Projects\OtherProduct.xlsx", 60),
                Row("DuctX", @"C:\Projects\Open.xlsx", 40),
                Row("DuctX", @"C:\Projects\Newest.xlsx", 30),
                Row("DuctX", @"C:\Projects\Middle.xlsx", 20)
            };
            var open = new[] { null, @"c:\projects\open.XLSX" };

            IReadOnlyList<RecentProject> result = RecentProjects.Of(list, "DuctX", open, 2);

            Assert.Equal(new[] { @"C:\Projects\Newest.xlsx", @"C:\Projects\Middle.xlsx" }, result.Select(r => r.Path));
        }

        [Fact]
        public void Operations_leave_the_given_list_unchanged()
        {
            var first = Row("DuctX", @"C:\Projects\First.xlsx", 10);
            var second = Row("PipeY", @"C:\Projects\Second.xlsx", 20);
            var list = new List<RecentProject> { first, second };

            RecentProjects.With(list, Row("DuctX", @"C:\Projects\Third.xlsx", 30));
            RecentProjects.Without(list, @"C:\Projects\First.xlsx");
            RecentProjects.Of(list, "DuctX", new[] { @"C:\Projects\First.xlsx" }, 1);

            Assert.Equal(new[] { first, second }, list);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void RecentProject_rejects_blank_product_or_path(string blank)
        {
            Assert.Throws<ArgumentException>(() => new RecentProject(blank, @"C:\Projects\A.xlsx", BaseTime));
            Assert.Throws<ArgumentException>(() => new RecentProject("DuctX", blank, BaseTime));
        }

        [Fact]
        public void Methods_reject_null_arguments()
        {
            var empty = Array.Empty<RecentProject>();
            var row = Row("DuctX", @"C:\Projects\A.xlsx", 1);

            Assert.Throws<ArgumentNullException>(() => RecentProjects.With(null, row));
            Assert.Throws<ArgumentNullException>(() => RecentProjects.With(empty, null));
            Assert.Throws<ArgumentNullException>(() => RecentProjects.Without(null, @"C:\Projects\A.xlsx"));
            Assert.Throws<ArgumentNullException>(() => RecentProjects.Without(empty, null));
            Assert.Throws<ArgumentNullException>(() => RecentProjects.Of(null, "DuctX", Array.Empty<string>(), 5));
            Assert.Throws<ArgumentNullException>(() => RecentProjects.Of(empty, null, Array.Empty<string>(), 5));
            Assert.Throws<ArgumentNullException>(() => RecentProjects.Of(empty, "DuctX", null, 5));
        }
    }
}
