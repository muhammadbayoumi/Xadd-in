// Identity.cs — single source of truth for the Add-in's identity.
// Role: a Core root abstraction read across every layer (paths, registry, logging, networking,
// telemetry, updates) and mirrored into the assembly attributes by AssemblyInfo.cs.
// Exists as a dedicated module so stable storage keys, branding metadata, and the resolved
// version live in one authoritative place and can never drift apart.

using System;
using System.Diagnostics;
using System.Reflection;

namespace mbiXaddin.Core
{
    /// <summary>
    /// Central identity for the Add-in, split into three concerns:
    /// (1) stable storage keys that drive on-disk/registry locations — <b>must not change after release</b>;
    /// (2) assembly/branding metadata mirrored by AssemblyInfo — safe to change;
    /// (3) the resolved assembly version.
    /// </summary>
    public static class Identity
    {
        // ── Stable storage keys — ⚠️ DO NOT change after the first release ──
        // These drive the AppData folder, the database/log file names, registry keys, the task-pane
        // title, and the HTTP User-Agent. Changing them orphans existing users' data and settings.
        // They are kept separate from the branding values below so the brand can change freely
        // without ever relocating user data.

        /// <summary>Vendor folder segment under %AppData% (e.g. %AppData%\MBI\...). Stable storage key.</summary>
        public const string VendorKey = "MBI";

        /// <summary>
        /// Product storage key: the AppData subfolder, database/log file prefix, registry key,
        /// task-pane title, HTTP User-Agent product, and AssemblyTitle. Stable storage key.
        /// </summary>
        public const string StorageKey = "mbiXaddin";

        // ── Assembly / branding metadata (mirrored by AssemblyInfo — safe to change) ──

        /// <summary>AssemblyProduct — the user-facing product name (dialogs, status bar).</summary>
        public const string Product = "mbiX add-in";

        /// <summary>AssemblyDescription.</summary>
        public const string Description = "MBI Excel add-in Where Everything Begins";

        /// <summary>AssemblyCompany — the displayed company name.</summary>
        public const string Company = "MBI";

        /// <summary>AssemblyTrademark (currently none).</summary>
        public const string Trademark = "Where Everything Begins";

        /// <summary>AssemblyCopyright. The year reflects the publication year.</summary>
        public const string Copyright = "Copyright © 2025 MBI. All rights reserved.";

        /// <summary>ComVisible — whether the assembly's types are exposed to COM.</summary>
        public const bool ComVisible = false;

        /// <summary>Type-library GUID used if the assembly is exposed to COM. Stable identity — do not change.</summary>
        public const string TypeLibGuid = "3eec5af9-d3fe-4650-a403-1ae41149e7c6";

        // ── Version (resolved from the assembly at run time) ──

        /// <summary>Sentinel returned when the assembly version cannot be resolved; downstream treats it as "unknown".</summary>
        private const string UnknownVersion = "0.0.0.0";

        /// <summary>Resolved AssemblyFileVersion string, for display, telemetry, and update checks. Cached to avoid repeated reflection.</summary>
        public static readonly string Version = ResolveVersion();

        /// <summary>
        /// Resolves the AssemblyFileVersion of the assembly that declares this type — the file/release
        /// version, which is the correct one for update checks (unlike AssemblyVersion, the CLR binding
        /// identity, which is conventionally held stable). In VSTO, GetEntryAssembly() is null (Excel is
        /// the entry process), so the declaring assembly is used. The catch guards against a
        /// TypeInitializationException cascade and returns the <see cref="UnknownVersion"/> sentinel.
        /// </summary>
        private static string ResolveVersion()
        {
            try
            {
                var fileVersion = typeof(Identity).Assembly
                    .GetCustomAttribute<AssemblyFileVersionAttribute>()?.Version;
                return string.IsNullOrEmpty(fileVersion) ? UnknownVersion : fileVersion;
            }
            catch (Exception ex)
            {
                // LoggerService is unavailable during type initialization (it depends on Paths→Identity); trace instead.
                Debug.WriteLine($"[Identity] version resolution failed: {ex}");
                return UnknownVersion;
            }
        }
    }
}
