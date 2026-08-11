using System;
using System.Runtime.InteropServices;
using mbiXaddin.Infrastructure.Interop;
using Xunit;

namespace Core.Tests
{
    /// <summary>
    /// The fourth external resource, and the only one that had no failure test: Excel itself refusing a
    /// COM call. Disk, lock and network each got one while fixing a defect; this one is here because the
    /// audit asked what happens when each resource says no — not because something broke.
    ///
    /// <para>
    /// This predicate decides, at eleven call sites, whether an exception is a transient "Excel is busy,
    /// try later" or a real fault. Getting it wrong is expensive in both directions: too narrow and a
    /// user editing a cell sees a critical error and a telemetry report for a non-event; too wide and a
    /// genuine COM failure is silently skipped as if it were nothing.
    /// </para>
    /// </summary>
    public class ExcelBusyRecognitionTests
    {
        private static COMException Com(int hresult) => new COMException("test", hresult);

        [Theory]
        [InlineData(unchecked((int)0x8001010A))]   // RPC_E_SERVERCALL_RETRYLATER — the filter says busy
        [InlineData(unchecked((int)0x80010001))]   // RPC_E_CALL_REJECTED — a cell is being edited
        [InlineData(unchecked((int)0x800AC472))]   // VBA_E_IGNORE — a drag is in progress
        public void The_three_transient_refusals_are_recognised(int hresult)
            => Assert.True(InteropConstants.IsExcelBusy(Com(hresult)),
                $"HRESULT 0x{hresult:X8} is Excel being busy. Treating it as a real fault raises a " +
                "critical error, and a telemetry report, for a user who is simply typing in a cell.");

        [Theory]
        [InlineData(unchecked((int)0x80004005))]   // E_FAIL — a real failure
        [InlineData(unchecked((int)0x80070005))]   // E_ACCESSDENIED
        [InlineData(unchecked((int)0x800401E3))]   // MK_E_UNAVAILABLE — no running instance
        [InlineData(0)]                            // S_OK, which no exception should really carry
        public void A_real_com_failure_is_not_mistaken_for_busy(int hresult)
            => Assert.False(InteropConstants.IsExcelBusy(Com(hresult)),
                $"HRESULT 0x{hresult:X8} is a genuine failure. Swallowing it as 'busy' means the " +
                "operation is skipped and nothing is ever reported.");

        [Fact]
        public void A_missing_exception_is_not_busy()
        {
            // Reached from `catch (COMException ex) when (...)` filters, so null should be impossible —
            // but an exception filter that throws is swallowed by the runtime and the catch simply does
            // not match, which would turn a busy Excel into an unhandled exception.
            Assert.False(InteropConstants.IsExcelBusy(null));
        }

        [Fact]
        public void The_named_constants_match_the_documented_hresults()
        {
            // The call sites read as names; these are the numbers Windows actually sends. A typo here
            // would be invisible in review and would silently stop recognising one of the three.
            Assert.Equal(unchecked((int)0x8001010A), InteropConstants.RpcE_ServerCall_RetryLater);
            Assert.Equal(unchecked((int)0x80010001), InteropConstants.RpcE_Call_Rejected);
            Assert.Equal(unchecked((int)0x800AC472), InteropConstants.Vba_E_Ignore);
        }
    }
}
