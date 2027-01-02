using System.Globalization;
using System.Threading;
using mbi.platform.validation;
using mbi.platform.window;
using Xunit;

namespace Platform.Tests.Window
{
    /// <summary>
    /// The window's one wording of a count (#1438 round 4), which the status line's words call.
    /// </summary>
    public class CountsTests
    {
        [Theory]
        [InlineData(".")]
        [InlineData(" ")]
        public void Sidebar_uses_the_users_group(string group)
        {
            var before = System.Globalization.CultureInfo.CurrentCulture;
            try
            {
                var culture = new System.Globalization.CultureInfo("de-DE");
                culture.NumberFormat.NumberGroupSeparator = group;
                System.Globalization.CultureInfo.CurrentCulture = culture;
                var page = new mbi.window.core.WindowPage("items", "Items") { Count = 1234 };
                Assert.Equal("1" + group + "234", PageTree.SignOf(new System.Windows.Forms.TreeNode { Tag = page }));
            }
            finally { System.Globalization.CultureInfo.CurrentCulture = before; }
        }

        [Fact]
        public void A_count_is_grouped_the_same_on_every_machine()
        {
            CultureInfo was = Thread.CurrentThread.CurrentCulture;
            try
            {
                foreach (string name in new[] { "en-US", "de-DE", "fr-FR", "ar-EG" })
                {
                    Thread.CurrentThread.CurrentCulture = new CultureInfo(name);
                    Assert.Equal("1,234", Counts.Number(1234));
                    Assert.Equal("1,003 warnings", Counts.Of(1003, "warning"));
                }
            }
            finally
            {
                Thread.CurrentThread.CurrentCulture = was;
            }
        }

        [Theory]
        [InlineData(0, 0, "")]
        [InlineData(1, 0, "1 error")]
        [InlineData(0, 1, "1 warning")]
        [InlineData(0, 2, "2 warnings")]
        [InlineData(2, 1, "2 errors · 1 warning")]
        [InlineData(1, 1003, "1 error · 1,003 warnings")]
        public void Errors_and_warnings_leave_a_count_of_none_out(int errors, int warnings, string words)
        {
            Assert.Equal(words, Counts.ErrorsAndWarnings(errors, warnings));
            Assert.Equal(words.Replace(" · ", ", "), Counts.ErrorsAndWarnings(errors, warnings, ", "));
        }
    }
}
