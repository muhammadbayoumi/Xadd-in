// ModuleSession.cs: the host's sole caller into PlatformBridge/ModuleBridge (design 2.4.2 rules L5/L7, 2.6.2).
// Static class under UI/Modules, never registered in AddinServices. Holds the session's ModuleActivations, so
// StartupAudit (G1a) knows which assemblies are expected and ShutdownIfActivated (L7) never loads mbi.platform
// when no module was ever pressed.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using mbiXaddin.Core.Modules;
using mbiXaddin.PlatformBridge;

namespace mbiXaddin.UI.Modules
{
    /// <summary>
    /// Tracks module activations for the current Excel session and dispatches open/shutdown calls to
    /// <see cref="ModuleBridge"/> without loading <c>mbi.platform</c> before a module is pressed.
    /// </summary>
    public static class ModuleSession
    {
        private static readonly ModuleActivations Activations = new ModuleActivations();

        /// <summary>Whether any module has been activated in this session.</summary>
        public static bool HasActivations
        {
            get
            {
                return Activations.HasActivations;
            }
        }

        /// <summary>Snapshot of the module ids activated so far this session, read by the start-up audit (G1a).</summary>
        public static IReadOnlyCollection<string> ActivatedIds
        {
            get
            {
                return Activations.ActivatedIds;
            }
        }

        /// <summary>Records the activation and opens the module through <see cref="ModuleBridge"/>.</summary>
        public static Task<bool> OpenAsync(string moduleId, string commandId, IntPtr ownerWindow)
        {
            if (string.IsNullOrEmpty(moduleId)) throw new ArgumentException("A module id is required.", nameof(moduleId));
            if (string.IsNullOrEmpty(commandId)) throw new ArgumentException("A command id is required.", nameof(commandId));

            Activations.Record(moduleId);

            return ModuleBridge.OpenAsync(moduleId, commandId, ownerWindow);
        }

        /// <summary>
        /// Stops every activated module during shutdown, with the reason given, or
        /// <see cref="ModuleActivations.ExcelShutdown"/> when it is null or empty. Does nothing (and never touches
        /// <see cref="ModuleBridge"/>) when no module was activated this session (rule L7).
        /// </summary>
        public static void ShutdownIfActivated(string reasonCode = null)
        {
            if (!Activations.HasActivations) return;
            ModuleBridge.ShutdownAll(ModuleActivations.ShutdownReason(reasonCode));
        }
    }
}
