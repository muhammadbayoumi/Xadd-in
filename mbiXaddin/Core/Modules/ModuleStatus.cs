// ModuleStatus.cs: one module's status in the add-in's state (design 2.5.6). Immutable and PURE, so it is file-linked
// into Core.Tests and UI.Tests. AddinState.cs carries the map, and UI.Tests holds it there (AddinStateModulesTests);
// this file holds the map's value type and its two operations, so Core.Tests tests them without the state service.

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace mbiXaddin.Core.Modules
{
    /// <summary>
    /// The host's copy of where a module is in its life (design 2.5.6). The bridge maps the platform runtime's own state
    /// onto it, and guard G8 holds the two enums equal.
    /// </summary>
    public enum ModuleRuntimeStatus { NotLoaded, Loading, Ready, Failed, Stopped }

    /// <summary>
    /// What the module's switch row says (design 2.5.4): None when no row applies, Unknown before the first registry
    /// rebuild. Nothing reads the row before piece M2, so until then every module's switch is Unknown.
    /// </summary>
    public enum ModuleSwitchState { Unknown, None, On, Off }

    /// <summary>One module's status: what its runtime and its switch row say (design 2.5.6).</summary>
    public sealed class ModuleStatus
    {
        /// <summary>A module no press has reached: not loaded, its switch not yet read.</summary>
        public static readonly ModuleStatus Initial =
            new ModuleStatus(ModuleRuntimeStatus.NotLoaded, null, false, ModuleSwitchState.Unknown, null);

        public ModuleStatus(ModuleRuntimeStatus runtime, string failureReason, bool retryPending,
                            ModuleSwitchState switchState, string switchReason)
        {
            Runtime = runtime;
            FailureReason = failureReason;
            RetryPending = runtime == ModuleRuntimeStatus.Failed && retryPending;
            Switch = switchState;
            SwitchReason = switchReason;
        }

        /// <summary>Where the module is in its life.</summary>
        public ModuleRuntimeStatus Runtime { get; }

        /// <summary>A stable code for the last load or initialisation failure, such as "assembly-missing"; null while none.</summary>
        public string FailureReason { get; }

        /// <summary>
        /// The module failed its first Initialize, and the next press tries once more with a new instance (design 2.4.4;
        /// the owner kept the retry, #274, 2026-12-09). Never true unless <see cref="Runtime"/> is Failed.
        /// </summary>
        public bool RetryPending { get; }

        /// <summary>What the module's switch row says.</summary>
        public ModuleSwitchState Switch { get; }

        /// <summary>The switch row's reason, shown on the disabled button; null when the row gives none.</summary>
        public string SwitchReason { get; }
    }

    /// <summary>
    /// The state's map of module statuses, keyed by module id. A map is never changed: a write makes a new one, so a
    /// snapshot shares the map it was given instead of copying it at every change of state.
    /// </summary>
    public static class ModuleStatuses
    {
        /// <summary>The map before any module has a status.</summary>
        public static readonly IReadOnlyDictionary<string, ModuleStatus> None =
            new ReadOnlyDictionary<string, ModuleStatus>(new Dictionary<string, ModuleStatus>(StringComparer.Ordinal));

        /// <summary>The module's status, or <see cref="ModuleStatus.Initial"/> when the map holds none.</summary>
        public static ModuleStatus Of(IReadOnlyDictionary<string, ModuleStatus> map, string moduleId)
        {
            if (map == null) throw new ArgumentNullException(nameof(map));
            if (moduleId == null) throw new ArgumentNullException(nameof(moduleId));
            ModuleStatus status;
            return map.TryGetValue(moduleId, out status) ? status : ModuleStatus.Initial;
        }

        /// <summary>A new map that holds this status for the module; the map given is left as it was.</summary>
        public static IReadOnlyDictionary<string, ModuleStatus> With(
            IReadOnlyDictionary<string, ModuleStatus> map, string moduleId, ModuleStatus status)
        {
            if (map == null) throw new ArgumentNullException(nameof(map));
            if (string.IsNullOrEmpty(moduleId)) throw new ArgumentException("A module id is required.", nameof(moduleId));
            if (status == null) throw new ArgumentNullException(nameof(status));

            var copy = new Dictionary<string, ModuleStatus>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, ModuleStatus> entry in map) copy[entry.Key] = entry.Value;
            copy[moduleId] = status;
            return new ReadOnlyDictionary<string, ModuleStatus>(copy);
        }
    }
}
