using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.modules;
using mbiXaddin.Core.Modules;
using mbiXaddin.PlatformBridge;
using Xunit;

namespace Modules.Tests
{
    /// <summary>
    /// Guard G8 (design 2.9): host and platform runtime enums agree, and the bridge map covers every value.
    /// Access enums are deferred with CR-O9.
    /// </summary>
    public class ModuleRuntimeMapTests
    {
        [Fact]
        public void HostAndPlatformRuntimeEnumsAgreeOnEveryNameAndValue()
        {
            string[] platformNames = Enum.GetNames(typeof(ModuleRuntimeState));
            string[] hostNames = Enum.GetNames(typeof(ModuleRuntimeStatus));

            Assert.Equal(platformNames, hostNames);

            foreach (string name in platformNames)
            {
                int platformVal = (int)Enum.Parse(typeof(ModuleRuntimeState), name);
                int hostVal = (int)Enum.Parse(typeof(ModuleRuntimeStatus), name);
                Assert.Equal(platformVal, hostVal);
            }
        }

        [Fact]
        public void ToHostStatusMapsEveryPlatformStateAndRejectsUnknown()
        {
            foreach (ModuleRuntimeState state in Enum.GetValues(typeof(ModuleRuntimeState)))
            {
                ModuleRuntimeStatus mapped = ModuleRuntimeMap.ToHostStatus(state);
                Assert.Equal(state.ToString(), mapped.ToString());
            }

            Assert.Throws<ArgumentOutOfRangeException>(() =>
                ModuleRuntimeMap.ToHostStatus((ModuleRuntimeState)999));
        }

        [Fact]
        public void ReasonCodeMapsEveryFailureReasonToADistinctLowercaseCode()
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (ModuleFailureReason reason in Enum.GetValues(typeof(ModuleFailureReason)))
            {
                string code = ModuleRuntimeMap.ReasonCode(reason);
                Assert.False(string.IsNullOrWhiteSpace(code), $"Reason {reason} mapped to empty code.");
                Assert.Equal(code.ToLowerInvariant(), code);
                Assert.True(seen.Add(code), $"Duplicate reason code '{code}' for {reason}.");
            }

            Assert.Equal("assembly-missing", ModuleRuntimeMap.ReasonCode(ModuleFailureReason.AssemblyMissing));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                ModuleRuntimeMap.ReasonCode((ModuleFailureReason)999));
        }

        [Fact]
        public void StatusFailureCodeIsNullForNoneAndCodeOtherwise()
        {
            Assert.Null(ModuleRuntimeMap.StatusFailureCode(ModuleFailureReason.None));

            foreach (ModuleFailureReason reason in Enum.GetValues(typeof(ModuleFailureReason)))
            {
                if (reason == ModuleFailureReason.None) continue;
                Assert.Equal(ModuleRuntimeMap.ReasonCode(reason), ModuleRuntimeMap.StatusFailureCode(reason));
            }
        }

        [Fact]
        public void DialogKeyUsesReasonForLoadAndInitExceptionTypeForEntryAndNullForLogOnlyOps()
        {
            Assert.Equal("assembly-missing",
                ModuleRuntimeMap.DialogKey(ModuleOperations.Load, ModuleFailureReason.AssemblyMissing, new System.IO.FileNotFoundException()));
            Assert.Equal("initialize-failed",
                ModuleRuntimeMap.DialogKey(ModuleOperations.Initialize, ModuleFailureReason.InitializeFailed, new InvalidOperationException()));

            Assert.Equal("entry:System.InvalidOperationException",
                ModuleRuntimeMap.DialogKey(ModuleOperations.ForEntry("open"), ModuleFailureReason.None, new InvalidOperationException()));
            Assert.Equal("entry:System.ArgumentException",
                ModuleRuntimeMap.DialogKey(ModuleOperations.ForEntry("open"), ModuleFailureReason.None, new ArgumentException()));
            Assert.Equal("entry:unknown",
                ModuleRuntimeMap.DialogKey(ModuleOperations.ForEntry("open"), ModuleFailureReason.None, null));

            Assert.Null(ModuleRuntimeMap.DialogKey(ModuleOperations.StateChanged, ModuleFailureReason.None, new Exception()));
            Assert.Null(ModuleRuntimeMap.DialogKey(ModuleOperations.ForShutdown("excel-shutdown"), ModuleFailureReason.None, new Exception()));
        }
    }
}
