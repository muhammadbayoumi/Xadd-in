// ModuleRuntimeMap.cs: pure mapping between mbi.platform.modules enums and host types (design 2.4.4, 2.5.6; guard G8).
// Kept pure and separate from ModuleBridge / ModuleHostAdapter so Modules.Tests can link it directly.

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
        /// The per-session dialog deduplication key for a reported failure, or null when the failure is log-only
        /// (design 2.4.4). An entry failure carries reason None, so its distinct reason is its exception type.
        /// </summary>
        public static string DialogKey(string operation, ModuleFailureReason reason, Exception exception)
        {
            if (string.Equals(operation, ModuleOperations.Load, StringComparison.Ordinal) ||
                string.Equals(operation, ModuleOperations.Initialize, StringComparison.Ordinal))
            {
                return ReasonCode(reason);
            }

            if (operation != null && operation.StartsWith(ModuleOperations.EntryPrefix, StringComparison.Ordinal))
            {
                string exType = exception != null ? exception.GetType().FullName : "unknown";
                return ModuleOperations.EntryPrefix + exType;
            }

            return null;
        }
    }
}
