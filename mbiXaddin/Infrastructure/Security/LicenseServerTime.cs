/* ========================================================================================================
 * FILE: LicenseServerTime.cs
 * NAMESPACE: mbiXaddin.Infrastructure.Security
 * --------------------------------------------------------------------------------------------------------
 * The one place that parses date/time strings issued by the license server (replay timestamps, the proof
 * watermark, and the signed expiry). Every parse is done with CultureInfo.InvariantCulture — NEVER the
 * ambient culture. On .NET Framework a machine whose Windows culture is ar-SA defaults to the Umm-al-Qura
 * calendar, under which a Gregorian ISO 8601 year (e.g. 2026) is out of range and DateTime.TryParse fails
 * outright; that would reject every online verification and delete a valid offline proof for exactly the
 * Arabic-locale customers this product targets. Pure and dependency-free so it is unit-tested directly
 * (Core.Tests file-links it); LicenseService cannot be, as it drags BouncyCastle/_db/_security.
 * ======================================================================================================== */

using System;
using System.Globalization;

namespace mbiXaddin.Infrastructure.Security
{
    internal static class LicenseServerTime
    {
        /// <summary>
        /// Parses a server-issued ISO 8601 instant (replay timestamp / proof watermark) with
        /// InvariantCulture and RoundtripKind. Kind is preserved; callers convert to UTC as needed.
        /// </summary>
        public static bool TryParseInstant(string value, out DateTime result)
            => DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out result);

        /// <summary>
        /// Parses a signed expiry date string with InvariantCulture and no style flags — matching the
        /// historical two-argument DateTime.TryParse semantics except for the culture fix.
        /// </summary>
        public static bool TryParseDate(string value, out DateTime result)
            => DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None, out result);
    }
}
