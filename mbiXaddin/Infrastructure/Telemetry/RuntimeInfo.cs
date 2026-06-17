using System;

namespace mbiXaddin.Infrastructure.Telemetry
{
    /// <summary>
    /// Process-wide runtime facts captured once and attached to error reports so a failure can be
    /// correlated with the environment it happened in. Office version + bitness are decisive for
    /// VSTO bugs (many are specific to a Office release or to 32-bit). SessionId groups every report
    /// from a single Excel launch so a cascade of errors can be read together.
    /// </summary>
    internal static class RuntimeInfo
    {
        /// <summary>Unique id for this Excel session — groups all of its error reports.</summary>
        public static readonly string SessionId = Guid.NewGuid().ToString("N");

        /// <summary>True when the add-in (and therefore Office) is running 64-bit.</summary>
        public static readonly bool Is64BitProcess = Environment.Is64BitProcess;

        /// <summary>Office/Excel version (e.g. "16.0"). Set once at startup from Excel.Application.</summary>
        public static string OfficeVersion { get; set; } = "Unknown";
    }
}
