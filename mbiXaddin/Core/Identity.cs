using System;
using System.Reflection;

namespace mbiXaddin.Core
{
    /// <summary>
    /// Central identity for the Add-in (Name, Company, Version).
    /// </summary>
    public static class Identity
    {
        // Public display name
        public const string ToolName = "mbiX add-in";

        // Internal name for paths, registry, and cache
        public const string TechnicalName = "mbiXaddin";

        public const string CompanyName = "MBI Corp";

        // Short identifier for encryption or file prefixes
        public const string ProductCode = "MBI";

        public const string Copyright = "Copyright © 2026 MBI Corp. All rights reserved.";

        // Cached version to avoid repeated Reflection
        public static readonly string Version = GetVersion();

        private static string GetVersion()
        {
            try
            {
                // In VSTO, GetEntryAssembly is null (Excel is the entry process)
                // We use the assembly containing this class instead.
                var assembly = typeof(Identity).Assembly;
                var v = assembly.GetName().Version;

                return v != null ? v.ToString() : "1.0.0.0";
            }
            catch
            {
                return "1.0.0.0";
            }
        }
    }
}