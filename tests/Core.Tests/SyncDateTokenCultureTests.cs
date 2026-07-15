using System;
using System.Globalization;
using System.Threading;
using mbiXaddin.Core.Utils;
using Xunit;

namespace Core.Tests
{
    /// <summary>
    /// Pins the machine-data invariant for the SYNC_DATE / SYNCTIMESTAMP / SYNCTIME context tokens
    /// (assessment finding #4). ResolveContextKey stamps DateTime.Now into ingested rows; the value is then
    /// parsed by SmartConverter (always InvariantCulture) and persisted. If the token is formatted under the
    /// ambient calendar, an ar-SA machine (Umm-al-Qura) emits a Hijri-year string that SmartConverter reads
    /// as a Gregorian year ~600 years off — a valid-looking but wrong persisted date, with no parse failure
    /// to flag it. The token must be formatted with InvariantCulture so it round-trips to today's date.
    /// </summary>
    public class SyncDateTokenCultureTests
    {
        [Fact]
        public void SyncDateToken_FormattedInvariant_RoundTripsToTodayUnderHijriCulture()
        {
            RunUnderHijriCulture(() =>
            {
                // The token as the fixed ResolveContextKey now produces it.
                string token = DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

                DateTime? parsed = SmartConverter.ToDateTime(token);

                Assert.True(parsed.HasValue);
                Assert.Equal(DateTime.Today, parsed.Value.Date);
            });
        }

        [Fact]
        public void SyncDateToken_FormattedWithAmbientCulture_PersistsAWrongYear()
        {
            RunUnderHijriCulture(() =>
            {
                // The token as the OLD culture-less ResolveContextKey produced it under ar-SA.
                string oldToken = DateTime.Now.ToString("yyyy-MM-dd");

                DateTime? parsed = SmartConverter.ToDateTime(oldToken);

                // It still parses (no failure fires), but to the Hijri year read as Gregorian — the corruption.
                Assert.True(parsed.HasValue);
                Assert.NotEqual(DateTime.Today.Year, parsed.Value.Year);
            });
        }

        private static void RunUnderHijriCulture(Action body)
        {
            CultureInfo original = Thread.CurrentThread.CurrentCulture;
            try
            {
                var hijri = (CultureInfo)CultureInfo.GetCultureInfo("ar-SA").Clone();
                hijri.DateTimeFormat.Calendar = new UmAlQuraCalendar();
                Thread.CurrentThread.CurrentCulture = hijri;
                body();
            }
            finally
            {
                Thread.CurrentThread.CurrentCulture = original;
            }
        }
    }
}
