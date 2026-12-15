/* ========================================================================================================
 * FILE: BootLimits.cs
 * NAMESPACE: mbiXaddin.Core
 * --------------------------------------------------------------------------------------------------------
 * The boot's time limits that something outside the Bootstrapper must honour too - one definition each, so
 * the two cannot drift. The first-run setup coordinator re-declared the licence limit as its own literal
 * (merge gate on #79, should fix); it reads it from here now, as the boot's lane A does.
 * ======================================================================================================== */

namespace mbiXaddin.Core
{
    public static class BootLimits
    {
        /// <summary>How long a licence check may take: the boot's lane A, and setup's Retry before its data lane.</summary>
        public const int LicenseCheckMs = 30_000;
    }
}
