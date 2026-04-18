using System.Runtime.InteropServices;

namespace mbiXaddin.Infrastructure.Interop
{
    // ════════════════════════════════════════════════════════════════════════════
    // PHASE 4 — NEW FILE (Bonus 7)
    //
    // Replaces the magic number `0x8001010A` scattered across 7 call sites
    // with a named constant and an IsExcelBusy(COMException) helper.
    //
    // Callers should prefer:
    //     catch (COMException ex) when (InteropConstants.IsExcelBusy(ex))
    // over the unreadable:
    //     catch (COMException ex) when (ex.HResult == unchecked((int)0x8001010A))
    //
    // HRESULT reference: RPC_E_SERVERCALL_RETRYLATER is raised when Excel
    // (the COM server) rejects an inbound COM call because it is currently
    // handling something else (modal dialog, another STA call, etc.).
    // Typical remedy: back off and let Excel settle, usually via the MessageFilter.
    // ════════════════════════════════════════════════════════════════════════════

    public static class InteropConstants
    {
        /// <summary>
        /// HRESULT value of RPC_E_SERVERCALL_RETRYLATER.
        /// Raised by Excel when it rejects an incoming COM call because it is busy.
        /// </summary>
        public const int RpcE_ServerCall_RetryLater = unchecked((int)0x8001010A);

        /// <summary>
        /// Returns true when the COMException indicates Excel is too busy to
        /// service the call. Call sites should handle this by logging at
        /// Debug/Warning level and skipping the operation safely.
        /// </summary>
        public static bool IsExcelBusy(COMException ex)
        {
            return ex != null && ex.HResult == RpcE_ServerCall_RetryLater;
        }
    }
}