// ModuleRuntimeMap.cs: pure mapping between mbi.platform.modules enums and host types (design 2.4.4, 2.5.6; guard G8).
// Kept pure (the gate holds one flag) and separate from ModuleBridge / ModuleHostAdapter so Modules.Tests can link it directly.

using System;
using mbi.platform.modules;
using mbiXaddin.Core.Modules;

namespace mbiXaddin.PlatformBridge
{
    /// <summary>
    /// Maps platform module runtime enums onto host state types and stable lowercase log/dialog codes (guard G8).
    /// </summary>
    public static class ModuleRuntimeMap
    {
        /// <summary>The log source of the module host's own lines (design 2.6.7). A module's own lines keep "Module.&lt;id&gt;".</summary>
        public const string HostLogSource = "ModuleHost";

#if DEBUG
        // The reporter shows a dialog on the press that exhausts the retry.
        internal static string WebStartProblem(ModuleRuntime runtime, bool told, string displayName)
        {
            if (runtime.RetryPending)
                return Core.UI.ModuleFailureCopy.Title(ModuleFailureDialogKind.StartFailed, displayName) + ". Press New window again.";
            return told
                ? Core.UI.ModuleFailureCopy.Body(ModuleFailureDialogKind.StartFailed, StartFailureCause(runtime.Failure), displayName)
                : null;
        }
#endif

        public static ModuleRuntimeStatus ToHostStatus(ModuleRuntimeState state)
        {
            switch (state)
            {
                case ModuleRuntimeState.NotLoaded: return ModuleRuntimeStatus.NotLoaded;
                case ModuleRuntimeState.Loading: return ModuleRuntimeStatus.Loading;
                case ModuleRuntimeState.Ready: return ModuleRuntimeStatus.Ready;
                case ModuleRuntimeState.Failed: return ModuleRuntimeStatus.Failed;
                case ModuleRuntimeState.Stopped: return ModuleRuntimeStatus.Stopped;
                default:
                    throw new ArgumentOutOfRangeException(nameof(state), state, "Unknown module runtime state.");
            }
        }

        public static string ReasonCode(ModuleFailureReason reason)
        {
            switch (reason)
            {
                case ModuleFailureReason.None: return "none";
                case ModuleFailureReason.AssemblyMissing: return "assembly-missing";
                case ModuleFailureReason.AssemblyInvalid: return "assembly-invalid";
                case ModuleFailureReason.TypeMissing: return "type-missing";
                case ModuleFailureReason.NotAModule: return "not-a-module";
                case ModuleFailureReason.ConstructorFailed: return "constructor-failed";
                case ModuleFailureReason.IdentityMismatch: return "identity-mismatch";
                case ModuleFailureReason.ContractMismatch: return "contract-mismatch";
                case ModuleFailureReason.InitializeFailed: return "initialize-failed";
                default:
                    throw new ArgumentOutOfRangeException(nameof(reason), reason, "Unknown module failure reason.");
            }
        }

        public static string StatusFailureCode(ModuleFailureReason reason)
            => reason == ModuleFailureReason.None ? null : ReasonCode(reason);

        /// <summary>
        /// Which dialog a reported failure shows (design 2.4.4, as the Module tab study amended it: #180 rows 37, 40, 41, 42).
        /// A load or Initialize failure shows StartFailed once per session, and none while its one retry is pending, because
        /// row 40's Warning waits for #301. An entry failure shows OpenFailed on every press. Any other operation only logs.
        /// </summary>
        public static ModuleFailureDialogKind FailureDialog(string operation, bool retryPending, bool startFailedShown)
        {
            if (string.Equals(operation, ModuleOperations.Load, StringComparison.Ordinal) ||
                string.Equals(operation, ModuleOperations.Initialize, StringComparison.Ordinal))
            {
                return retryPending || startFailedShown
                    ? ModuleFailureDialogKind.None
                    : ModuleFailureDialogKind.StartFailed;
            }

            if (operation != null && operation.StartsWith(ModuleOperations.EntryPrefix, StringComparison.Ordinal))
            {
                return ModuleFailureDialogKind.OpenFailed;
            }

            return ModuleFailureDialogKind.None;
        }

        /// <summary>
        /// The cause line a failure for the session names (#180 row 41), by design 2.4.4's rows: row 1 is the files missing
        /// or damaged, row 3 the files of another version, rows 2 and 4 any other cause (#354 issuecomment-7699413750).
        /// </summary>
        public static ModuleStartFailureCause StartFailureCause(ModuleFailureReason reason)
        {
            switch (reason)
            {
                case ModuleFailureReason.AssemblyMissing:
                case ModuleFailureReason.AssemblyInvalid:
                    return ModuleStartFailureCause.FilesMissingOrDamaged;
                case ModuleFailureReason.IdentityMismatch:
                case ModuleFailureReason.ContractMismatch:
                    return ModuleStartFailureCause.FilesOfAnotherVersion;
                case ModuleFailureReason.None:
                case ModuleFailureReason.TypeMissing:
                case ModuleFailureReason.NotAModule:
                case ModuleFailureReason.ConstructorFailed:
                case ModuleFailureReason.InitializeFailed:
                    return ModuleStartFailureCause.Other;
                default:
                    throw new ArgumentOutOfRangeException(nameof(reason), reason, "Unknown module failure reason.");
            }
        }

        /// <summary>
        /// The host's status for a module whose runtime changed state (design 2.5.6): the runtime's state, failure and
        /// retry, with the switch row's state and reason kept from the status it replaces.
        /// </summary>
        public static ModuleStatus Status(
            ModuleRuntimeState state, ModuleFailureReason failure, bool retryPending, ModuleStatus current)
        {
            if (current == null) throw new ArgumentNullException(nameof(current));
            return new ModuleStatus(
                ToHostStatus(state), StatusFailureCode(failure), retryPending, current.Switch, current.SwitchReason);
        }
    }

    /// <summary>
    /// Remembers, for one module's runtime, whether its failure for the session has had its dialog, and asks
    /// <see cref="ModuleRuntimeMap.FailureDialog"/> which dialog each reported failure shows, in the order reported.
    /// </summary>
    public sealed class ModuleFailureDialogGate
    {
        private bool _startFailedShown;

        public ModuleFailureDialogKind Next(string operation, bool retryPending)
        {
            ModuleFailureDialogKind kind = ModuleRuntimeMap.FailureDialog(operation, retryPending, _startFailedShown);
            if (kind == ModuleFailureDialogKind.StartFailed) _startFailedShown = true;
            return kind;
        }
    }
}
