using System;
using System.IO;
using System.Linq;
using mbi.platform.drawing;
using mbi.platform.drawing.pdf;
using Xunit;

namespace Platform.Tests.Drawing
{
    /// <summary>Names break only at spaces, before the letters shrink.</summary>
    public class NameFitTests
    {
        internal const string Short = "MIXED-USE DEVELOPMENT, PHASE 2, FOUNDATIONS";
        internal const string Case = "RebarX case studies (#1513): a mixed-use development with a long name, phase 2, foundations package";
        internal const string Long = "Mixed-use development of two residential towers, a hotel, a shopping centre and an underground car park, phase 2, enabling works, shoring and deep foundations package, plots 14 to 22";
        private const double Least = 1.8 / Label.CapHeightPerEm;

        /// <summary>Half an em per character, six characters across at full size.</summary>
        [Theory]
        [InlineData("   ", "")]
        [InlineData(" a   b ", "a b")]
        [InlineData("aa bb c d", "aa bb|c d")]
        [InlineData("aaa b ccc", "aaa b|ccc")]
        [InlineData("aaa bbb ccc", "aaa|bbb|ccc")]
        [InlineData("aa b c d", "aa b|c d")]
        public void Balanced(string text, string expected)
        {
            var fit = NameFit.Of(text, 6, 10, 2, 1, 3, 1.33, s => s.Length * .5);
            Assert.True(fit.Fits);
            Assert.Equal(2, fit.Em);
            Assert.Equal(expected, string.Join("|", fit.Lines));
        }

        /// <summary>Height limits the line count even when width alone would allow three.</summary>
        [Fact]
        public void TwoHigh()
        {
            var fit = NameFit.Of("aaa bbb ccc", 6, 4.1, 2, 1, 3, 1.33, s => s.Length * .5);
            Assert.Equal(1.7, fit.Em, 9);
            Assert.Equal(new[] { "aaa bbb", "ccc" }, fit.Lines);
        }

        /// <summary>Neither a word nor the full name is truncated.</summary>
        [Theory]
        [InlineData("abcdefghijklm")]
        [InlineData("abcdef abcdef abcdef abcdef")]
        public void NoRoom(string text)
        {
            var fit = NameFit.Of(text, 6, 10, 2, 1, 3, 1.33, s => s.Length * .5);
            Assert.False(fit.Fits);
            Assert.Equal(1, fit.Em);
            Assert.Equal(text, Assert.Single(fit.Lines));
        }

        /// <summary>The three reference prints and the lower limit in the sheet font.</summary>
        [Fact]
        public void Segoe()
        {
            var font = new TrueTypeFont(File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf")));
            double Width(string s) => s.Sum(c => font.Advance(font.GlyphOf(c))) / (double)font.UnitsPerEm;
            (double Em, string[] Lines, bool Fits) Fit(string s) => NameFit.Of(s, 144, 15, 4.2, Least, 3, 1.33, Width);
            foreach (string name in new[] { Short, Case, Long }) Assert.Equal(4.2, Fit(name).Em);
            Assert.Equal(Short, Assert.Single(Fit(Short).Lines));
            Assert.Equal(new[] { "RebarX case studies (#1513): a mixed-use development", "with a long name, phase 2, foundations package" }, Fit(Case).Lines);
            Assert.Equal(new[] { "Mixed-use development of two residential towers, a hotel, a",
                "shopping centre and an underground car park, phase 2, enabling", "works, shoring and deep foundations package, plots 14 to 22" }, Fit(Long).Lines);
            var twice = Fit(Long + " " + Long);
            Assert.Equal(Least, twice.Em);
            Assert.Equal(3, twice.Lines.Length);
            Assert.False(Fit(Long + " " + Long + " " + Long).Fits);
            Assert.Equal(4, Fit(new string('X', 60) + " " + new string('Y', 60) + " " + new string('Z', 60)).Em, 9);
            Assert.False(Fit(new string('W', 130)).Fits);
        }
    }
}
