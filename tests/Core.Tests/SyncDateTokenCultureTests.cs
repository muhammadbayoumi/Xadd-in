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
    /// as a Gregorian year ~579 years off — a valid-looking but wrong persisted date, with no parse failure
    /// to flag it. The token must be formatted with InvariantCulture so it round-trips to today's date.
    ///
    /// DETERMINISM: the corruption is characterized against FIXED reference dates, never DateTime.Now, and
    /// the Hijri token is built from UmAlQuraCalendar directly rather than from ambient formatting. An
    /// earlier version formatted DateTime.Now under the ambient Hijri calendar and asserted the round-trip
    /// produced a wrong YEAR — which quietly assumed the Hijri day-of-month is always a legal Gregorian one.
    /// It is not: Umm-al-Qura month 2 can hold 29 or 30 days, Gregorian February holds 28 or 29, so on one
    /// or two days a year the token reads e.g. "1448-02-30" and SmartConverter returns null instead of a
    /// wrong date. That day arrived on 2026-08-13 and turned main red on a commit that had already passed —
    /// a date-dependent landmine, not a regression. Both outcomes are the same bug, so both are pinned here.
    /// </summary>
    public class SyncDateTokenCultureTests
    {
        /// <summary>
        /// A Gregorian date whose Umm-al-Qura rendering ("1447-07-12") is ALSO a legal Gregorian date,
        /// so the mis-read is silent: it parses, and lands ~579 years in the past. The common case.
        /// </summary>
        private static readonly DateTime SilentlyCorruptedDate = new DateTime(2026, 1, 1);

        /// <summary>
        /// A Gregorian date whose Umm-al-Qura rendering ("1448-02-30") is NOT a legal Gregorian date:
        /// no February has 30 days. The parse fails outright. 1–2 days a year land here; this is the one
        /// that fired in 2026.
        /// </summary>
        private static readonly DateTime UnparseableDate = new DateTime(2026, 8, 13);

        [Fact]
        public void SyncDateToken_FormattedInvariant_RoundTripsToTodayUnderHijriCulture()
        {
            RunUnderHijriCulture(() =>
            {
                // The token as the fixed ResolveContextKey now produces it. Formatting with
                // InvariantCulture is what makes this independent of the ambient calendar — so this
                // assertion holds whether or not the runtime could supply the Hijri culture above.
                string token = DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

                DateTime? parsed = SmartConverter.ToDateTime(token);

                Assert.True(parsed.HasValue);
                Assert.Equal(DateTime.Today, parsed.Value.Date);
            });
        }

        [Fact]
        public void SyncDateToken_FormattedWithAmbientCulture_PersistsAWrongYear()
        {
            // The token as the OLD culture-less ResolveContextKey produced it under ar-SA.
            string oldToken = UmAlQuraToken(SilentlyCorruptedDate);

            DateTime? parsed = SmartConverter.ToDateTime(oldToken);

            // It still parses (no failure fires), but to the Hijri year read as Gregorian — the corruption.
            Assert.True(parsed.HasValue);
            Assert.NotEqual(SilentlyCorruptedDate.Year, parsed.Value.Year);
            Assert.Equal(new UmAlQuraCalendar().GetYear(SilentlyCorruptedDate), parsed.Value.Year);
        }

        [Fact]
        public void SyncDateToken_FormattedWithAmbientCulture_CanAlsoFailToParseOutright()
        {
            // Same bug, second face: the Hijri day-of-month has no Gregorian counterpart in that month.
            string oldToken = UmAlQuraToken(UnparseableDate);

            Assert.Null(SmartConverter.ToDateTime(oldToken));
        }

        [Fact]
        public void SyncDateToken_FormattedWithAmbientCulture_NeverRoundTripsOnAnyDayOfTheYear()
        {
            int silentlyWrong = 0;
            int failedToParse = 0;

            // A fixed year, swept in full — the invariant holds for every day, so no run date can flip it.
            for (DateTime day = new DateTime(2026, 1, 1); day.Year == 2026; day = day.AddDays(1))
            {
                DateTime? parsed = SmartConverter.ToDateTime(UmAlQuraToken(day));

                if (!parsed.HasValue) failedToParse++;
                else
                {
                    Assert.NotEqual(day, parsed.Value.Date);
                    silentlyWrong++;
                }
            }

            // Every day of the year corrupts — there is no safe day.
            Assert.Equal(365, silentlyWrong + failedToParse);

            // And both faces really occur inside a single year, which is why pinning only the first one
            // made the suite depend on the day CI happened to run. Bounds, not exact counts: the split is
            // a property of the Umm-al-Qura table (1–2 unparseable days a year), not of the code under test.
            Assert.True(failedToParse >= 1, "no day produced an unparseable token — the second face vanished");
            Assert.True(silentlyWrong >= 300, "silent mis-parsing is the common face and must stay the majority");
        }

        [Fact]
        public void AmbientHijriCulture_ProducesExactlyTheUmAlQuraToken()
        {
            CultureInfo hijri = TryGetHijriCulture();

            // Guarded, not asserted: a runtime without ar-SA/Umm-al-Qura (globalization-invariant mode,
            // trimmed ICU) cannot exercise the ambient-formatting link. The corruption itself is pinned
            // above without any culture, so skipping here costs no coverage of the documented bug.
            if (hijri == null) return;

            Assert.Equal(UmAlQuraToken(SilentlyCorruptedDate), SilentlyCorruptedDate.ToString("yyyy-MM-dd", hijri));
            Assert.Equal(UmAlQuraToken(UnparseableDate), UnparseableDate.ToString("yyyy-MM-dd", hijri));
            Assert.Equal(UmAlQuraToken(DateTime.Today), DateTime.Today.ToString("yyyy-MM-dd", hijri));
        }

        /// <summary>
        /// The "yyyy-MM-dd" token an ar-SA machine emits for <paramref name="date"/>, built from the
        /// calendar itself so no assertion here depends on the runner's culture data.
        /// </summary>
        private static string UmAlQuraToken(DateTime date)
        {
            var calendar = new UmAlQuraCalendar();
            return string.Format(
                CultureInfo.InvariantCulture,
                "{0:D4}-{1:D2}-{2:D2}",
                calendar.GetYear(date),
                calendar.GetMonth(date),
                calendar.GetDayOfMonth(date));
        }

        /// <summary>
        /// Runs <paramref name="body"/> under ar-SA + Umm-al-Qura when the runtime can supply it, and
        /// under the current culture otherwise. Callers must assert only things that hold either way.
        /// </summary>
        private static void RunUnderHijriCulture(Action body)
        {
            CultureInfo hijri = TryGetHijriCulture();
            if (hijri == null)
            {
                body();
                return;
            }

            CultureInfo original = Thread.CurrentThread.CurrentCulture;
            try
            {
                Thread.CurrentThread.CurrentCulture = hijri;
                body();
            }
            finally
            {
                Thread.CurrentThread.CurrentCulture = original;
            }
        }

        /// <summary>
        /// The ar-SA culture with the Umm-al-Qura calendar applied, or null when the runtime does not
        /// carry that culture (the calendar setter rejects a calendar outside OptionalCalendars).
        /// </summary>
        private static CultureInfo TryGetHijriCulture()
        {
            try
            {
                var hijri = (CultureInfo)CultureInfo.GetCultureInfo("ar-SA").Clone();
                hijri.DateTimeFormat.Calendar = new UmAlQuraCalendar();
                return hijri.DateTimeFormat.Calendar is UmAlQuraCalendar ? hijri : null;
            }
            catch (ArgumentException)
            {
                // Covers CultureNotFoundException (an ArgumentException) and the calendar rejection.
                return null;
            }
        }
    }
}
