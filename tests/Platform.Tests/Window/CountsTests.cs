using System.Globalization;
using System.Threading;
using mbi.platform.window;
using Xunit;

namespace Platform.Tests.Window
{
    /// <summary>
    /// The window's one wording of a count (#1438 round 4): the Issues tab's sign, its spoken name and the status line's words
    /// call it, so they never disagree.
    /// </summary>
    public class CountsTests
    {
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
