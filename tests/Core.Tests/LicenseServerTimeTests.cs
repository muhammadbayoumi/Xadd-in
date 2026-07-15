using System;
using System.Globalization;
using System.Threading;
using mbiXaddin.Infrastructure.Security;
using Xunit;

namespace Core.Tests
{
    /// <summary>
    /// Pins the culture-invariant contract of the license-server date/time parse (assessment finding #1):
    /// server instants and expiry dates must parse identically regardless of the ambient Windows calendar.
    /// Under a Hijri (Umm-al-Qura) ambient culture — an ar-SA machine, the product's own target region —
    /// the old culture-less DateTime.TryParse rejected every Gregorian year, which stranded paying customers
    /// on Free and deleted valid offline proofs. The helper is unit-tested here because LicenseService itself
    /// drags BouncyCastle/_db/_security and cannot be file-linked.
    /// </summary>
    public class LicenseServerTimeTests
    {
        private sealed class HijriAmbientCulture : IDisposable
        {
            private readonly CultureInfo _original;

            public HijriAmbientCulture()
            {
                _original = Thread.CurrentThread.CurrentCulture;
                var hijri = (CultureInfo)CultureInfo.GetCultureInfo("ar-SA").Clone();
                hijri.DateTimeFormat.Calendar = new UmAlQuraCalendar();
                Thread.CurrentThread.CurrentCulture = hijri;
            }

            public void Dispose() => Thread.CurrentThread.CurrentCulture = _original;
        }

        [Fact]
        public void TryParseInstant_GregorianIso_UnderHijriAmbientCulture_ParsesToCorrectInstant()
        {
            using (new HijriAmbientCulture())
            {
                Assert.True(LicenseServerTime.TryParseInstant("2026-07-14T12:00:00Z", out var parsed));
                Assert.Equal(new DateTime(2026, 7, 14, 12, 0, 0, DateTimeKind.Utc), parsed.ToUniversalTime());
            }
        }

        [Fact]
        public void TryParseInstant_IsCultureIndependent()
        {
            const string iso = "2026-07-14T12:00:00Z";

            Assert.True(LicenseServerTime.TryParseInstant(iso, out var underInvariant));
            DateTime underHijri;
            using (new HijriAmbientCulture())
            {
                Assert.True(LicenseServerTime.TryParseInstant(iso, out underHijri));
            }

            Assert.Equal(underInvariant.ToUniversalTime(), underHijri.ToUniversalTime());
        }

        [Fact]
        public void TryParseDate_GregorianExpiry_UnderHijriAmbientCulture_ParsesWhereTheOldCultureLessParseFails()
        {
            using (new HijriAmbientCulture())
            {
                // The old expiry sites used the two-argument DateTime.TryParse (ambient culture): a Gregorian
                // year is out of the Umm-al-Qura range, so it fails and expiry falls back to a wrong default.
                Assert.False(DateTime.TryParse("2027-01-15", out _));

                // The invariant helper parses it correctly.
                Assert.True(LicenseServerTime.TryParseDate("2027-01-15", out var expiry));
                Assert.Equal(new DateTime(2027, 1, 15), expiry.Date);
            }
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("not-a-date")]
        public void TryParseInstant_InvalidInput_ReturnsFalse(string value)
        {
            Assert.False(LicenseServerTime.TryParseInstant(value, out _));
        }
    }
}
