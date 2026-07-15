using System;
using mbiXaddin.Core.Utils;
using Xunit;

namespace Core.Tests
{
    /// <summary>
    /// Pins the day/month convention for ambiguous slash dates in SmartConverter.ToDateTime
    /// (assessment finding #11, owner decision: dd/MM day-first). The general invariant parse is
    /// month-first and used to hijack any slash date whose day is 12 or less, so "05/06/2025" was read
    /// as May 6 while "13/06/2025" (day over 12) fell through to dd/MM as June 13 — the same column
    /// parsed two ways. After the fix the explicit DateFormats (dd/MM first) win consistently.
    /// </summary>
    public class SmartConverterDateAmbiguityTests
    {
        [Theory]
        [InlineData("05/06/2025", 2025, 6, 5)]   // day <= 12: was wrongly May 6, now 5 June (dd/MM)
        [InlineData("13/06/2025", 2025, 6, 13)]  // day > 12: unambiguously 13 June (already correct)
        [InlineData("15/01/2025", 2025, 1, 15)]  // the existing pinned case stays 15 Jan
        public void ToDateTime_SlashDate_IsDayFirst(string input, int year, int month, int day)
        {
            DateTime? result = SmartConverter.ToDateTime(input);
            Assert.True(result.HasValue);
            Assert.Equal(new DateTime(year, month, day), result.Value.Date);
        }

        [Fact]
        public void ToDateTime_AmbiguousAndUnambiguousSlashDates_ShareTheSameMonthOrdering()
        {
            // Both are dd/MM/yyyy in June; a consistent parser must put both in month 6.
            Assert.Equal(6, SmartConverter.ToDateTime("05/06/2025").Value.Month);
            Assert.Equal(6, SmartConverter.ToDateTime("13/06/2025").Value.Month);
        }

        [Theory]
        [InlineData("2025-01-15", 2025, 1, 15)]          // ISO date preserved by the general fallback
        [InlineData("2025-01-15 14:30:00", 2025, 1, 15)] // ISO datetime preserved
        public void ToDateTime_IsoFormats_Unchanged(string input, int year, int month, int day)
        {
            DateTime? result = SmartConverter.ToDateTime(input);
            Assert.True(result.HasValue);
            Assert.Equal(new DateTime(year, month, day), result.Value.Date);
        }
    }
}
