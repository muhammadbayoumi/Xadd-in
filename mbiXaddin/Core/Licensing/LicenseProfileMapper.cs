// LicenseProfileMapper.cs — the PURE, testable core of LicenseService.MapDto (T4). Extracted so the
// security-critical status/tier resolution — including the client-side "server says active but the
// subscription already expired -> Expired" backstop — can be unit-tested in isolation. LicenseService
// itself drags BouncyCastle/_db/_security and cannot be file-linked into the net8 test seam; this class
// depends only on the Core.Licensing enums + DateTime.

using System;

namespace mbiXaddin.Core.Licensing
{
    public static class LicenseProfileMapper
    {
        /// <summary>
        /// Resolves the server-reported (status, plan, expiry) into the local (LicenseStatus, LicenseTier)
        /// at <paramref name="nowUtc"/>. Deliberate client-side backstop: a server that returns
        /// "active"/"success" on a lapsed subscription is overridden to Expired (strict &lt; on the DATE),
        /// so a buggy or compromised license server can never grant premium/Admin access locally.
        /// Unknown/empty plan → Free; unknown status → None; empty status → None (tier still parsed).
        /// <paramref name="expiryOverrideFired"/> reports whether the expiry backstop replaced an
        /// otherwise-Active status, so the caller can log it.
        /// </summary>
        public static LicenseStatus Resolve(
            string status, string plan, DateTime? expiry, DateTime nowUtc,
            out LicenseTier tier, out bool expiryOverrideFired)
        {
            expiryOverrideFired = false;

            tier = Enum.TryParse<LicenseTier>(plan, ignoreCase: true, out var parsed)
                ? parsed
                : LicenseTier.Free;

            if (string.IsNullOrEmpty(status))
                return LicenseStatus.None;

            switch (status.ToLowerInvariant())
            {
                case "active":
                case "success":
                    // Don't trust the server's status alone: an already-passed expiry (by DATE) is Expired.
                    if (expiry.HasValue && expiry.Value.Date < nowUtc.Date)
                    {
                        expiryOverrideFired = true;
                        return LicenseStatus.Expired;
                    }
                    return LicenseStatus.Active;

                case "expired":
                    return LicenseStatus.Expired;

                case "suspended":
                    return LicenseStatus.Suspended;

                default:
                    return LicenseStatus.None;
            }
        }
    }
}
