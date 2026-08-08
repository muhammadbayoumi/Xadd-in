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
            => Resolve(status, plan, expiry, nowUtc, out tier, out expiryOverrideFired, out _);

        /// <summary>
        /// As above, and additionally reports whether the server sent a plan this build does not
        /// recognise.
        ///
        /// WHY THIS MATTERS ENOUGH TO BE AN OUT PARAMETER. The fallback to Free is correct — a tier we
        /// cannot name must not grant access — but it is INVISIBLE at every layer below. The licence
        /// check succeeds, the kernel is marked Verified, and the user is quietly demoted to Free: they
        /// paid, the server says they are Premium, and the add-in loads the Free table subset. Nothing
        /// downstream can detect it either, because a demotion caused by a typo is indistinguishable
        /// from a genuine Free account once the tier is resolved. So the one place that CAN tell — this
        /// parse — has to say so.
        ///
        /// A missing plan is not a defect and does not set the flag: absence of a plan IS Free. Only a
        /// non-empty value that fails to resolve does.
        ///
        /// <see cref="Enum.TryParse{T}(string, bool, out T)"/> also accepts NUMERIC strings and returns
        /// true for values outside the enum, so "7" would otherwise become an undefined
        /// <see cref="LicenseTier"/>. <see cref="Enum.IsDefined"/> rejects those — the same guard the
        /// security kernel applies when it builds its snapshot.
        /// </summary>
        public static LicenseStatus Resolve(
            string status, string plan, DateTime? expiry, DateTime nowUtc,
            out LicenseTier tier, out bool expiryOverrideFired, out bool planUnrecognised)
        {
            expiryOverrideFired = false;

            bool resolved = Enum.TryParse<LicenseTier>(plan, ignoreCase: true, out var parsed)
                            && Enum.IsDefined(typeof(LicenseTier), parsed);

            tier = resolved ? parsed : LicenseTier.Free;
            planUnrecognised = !resolved && !string.IsNullOrWhiteSpace(plan);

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
