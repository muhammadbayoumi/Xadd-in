using System.Text;
using mbiXaddin.Core.UI;
using Xunit;

namespace UI.Tests
{
    // Regression guards for RibbonText.Clamp — the guard that stops a dynamic SuperTip (e.g. the Data
    // sync report) from exceeding the Office ribbon's 1024-char limit and throwing ArgumentException in
    // the COM setter (the "String length should not exceed 1024 characters." first-chance seen when
    // pressing a ribbon button while another button carried a long report tooltip).
    public class RibbonTextTests
    {
        [Fact]
        public void Null_and_empty_pass_through()
        {
            Assert.Null(RibbonText.Clamp(null));
            Assert.Equal("", RibbonText.Clamp(""));
        }

        [Fact]
        public void Short_text_is_unchanged()
        {
            const string s = "Icons Updated";
            Assert.Same(s, RibbonText.Clamp(s));
        }

        [Fact]
        public void Text_at_the_limit_is_unchanged()
        {
            string s = new string('x', RibbonText.MaxLength); // exactly 1024
            Assert.Equal(RibbonText.MaxLength, s.Length);
            Assert.Same(s, RibbonText.Clamp(s));
        }

        [Fact]
        public void Over_limit_is_clamped_to_the_limit()
        {
            string s = new string('x', RibbonText.MaxLength + 500);
            string clamped = RibbonText.Clamp(s);

            Assert.True(clamped.Length <= RibbonText.MaxLength,
                $"clamped length {clamped.Length} must be <= {RibbonText.MaxLength}");
            Assert.EndsWith("…", clamped);
        }

        [Fact]
        public void One_over_the_limit_is_clamped()
        {
            string s = new string('x', RibbonText.MaxLength + 1);
            string clamped = RibbonText.Clamp(s);
            Assert.True(clamped.Length <= RibbonText.MaxLength);
            Assert.EndsWith("…", clamped);
        }

        [Fact]
        public void Does_not_split_a_surrogate_pair_at_the_boundary()
        {
            // Fill up to the boundary with 1-unit chars, then an emoji (surrogate pair) straddling it.
            var sb = new StringBuilder();
            sb.Append('a', RibbonText.MaxLength - 2); // reaches index 1022
            sb.Append("😀");                           // occupies indices 1022,1023 (2 code units)
            sb.Append('b', 50);                        // pushes past the limit

            string clamped = RibbonText.Clamp(sb.ToString());

            Assert.True(clamped.Length <= RibbonText.MaxLength);
            // The trailing char before the ellipsis must not be a lone high surrogate.
            char beforeEllipsis = clamped[clamped.Length - 2];
            Assert.False(char.IsHighSurrogate(beforeEllipsis),
                "clamp must not leave a lone high surrogate at the cut");
        }
    }
}
