using System;
using System.Globalization;
using System.Threading;
using mbiXaddin.UI.TaskPane.Views.EtlInspector;
using Xunit;

namespace UI.Tests
{
    /// <summary>
    /// Guards EtlStyles.RelativeDate (Q4). The old code parsed the ISO string with the ambient culture
    /// (fails under a non-Gregorian default calendar such as ar-SA Umm al-Qura → the raw string leaked
    /// through) and subtracted a local-Kind DateTime from DateTime.UtcNow (a just-synced row could read a
    /// negative "time ago" in any non-UTC timezone). The fix parses via the InvariantCulture instant
    /// parser and compares in UTC.
    /// </summary>
    public class RelativeDateTests
    {
        private static string IsoUtcAgo(TimeSpan ago)
            => DateTime.UtcNow.Subtract(ago).ToString("o", CultureInfo.InvariantCulture);

        [Fact]
        public void EmptyOrNull_ReturnsQuestionMark()
        {
            Assert.Equal("?", EtlStyles.RelativeDate(null));
            Assert.Equal("?", EtlStyles.RelativeDate(""));
        }

        [Fact]
        public void Unparseable_ReturnsRawInput()
            => Assert.Equal("not-a-date", EtlStyles.RelativeDate("not-a-date"));

        [Fact]
        public void JustSynced_ReadsUnderOneHour_NeverNegative()
        {
            // The UTC-vs-local bug would make a 5-minutes-ago row render as a negative/huge elapsed.
            Assert.Equal("< 1h ago", EtlStyles.RelativeDate(IsoUtcAgo(TimeSpan.FromMinutes(5))));
        }

        [Fact]
        public void HoursAndDays_AreBucketed()
        {
            Assert.Equal("3h ago", EtlStyles.RelativeDate(IsoUtcAgo(TimeSpan.FromHours(3))));
            Assert.Equal("2d ago", EtlStyles.RelativeDate(IsoUtcAgo(TimeSpan.FromDays(2))));
        }

        [Theory]
        [InlineData("ar-SA")]   // Umm al-Qura default calendar — the exact Q4 target-market regression
        [InlineData("fa-IR")]   // Persian calendar — same class of non-Gregorian default
        public void GregorianIso_ParsesUnderNonGregorianCulture(string cultureName)
        {
            CultureInfo culture;
            try { culture = CultureInfo.GetCultureInfo(cultureName); }
            catch (CultureNotFoundException) { return; } // ICU without this locale — nothing to assert

            var prevCulture = Thread.CurrentThread.CurrentCulture;
            try
            {
                Thread.CurrentThread.CurrentCulture = culture;
                // Under the old ambient-culture parse this leaked the raw string; the invariant parse buckets it.
                Assert.Equal("3h ago", EtlStyles.RelativeDate(IsoUtcAgo(TimeSpan.FromHours(3))));
            }
            finally
            {
                Thread.CurrentThread.CurrentCulture = prevCulture;
            }
        }
    }
}
