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
    // HRESULT reference: Excel (the COM server) rejects an inbound COM call when it is busy with
    // something else (editing a cell, a modal dialog, a ribbon rebuild, another STA call). It does so
    // with one of THREE common HRESULTs — all transient, all "retry later", none a real error:
    //     RPC_E_SERVERCALL_RETRYLATER (0x8001010A) — message filter says the app is busy
    //     RPC_E_CALL_REJECTED         (0x80010001) — call rejected by callee (the most common one)
    //     VBA_E_IGNORE                (0x800AC472) — server temporarily suspended (e.g. a cell drag)
    // Typical remedy: back off and let Excel settle, usually via the MessageFilter.
    // ════════════════════════════════════════════════════════════════════════════

    public static class InteropConstants
    {
        /// <summary>
        /// HRESULT of RPC_E_SERVERCALL_RETRYLATER — the message filter reports the app is busy.
        /// </summary>
        public const int RpcE_ServerCall_RetryLater = unchecked((int)0x8001010A);

        /// <summary>
        /// HRESULT of RPC_E_CALL_REJECTED — "call was rejected by callee". The MOST common busy
        /// rejection: Excel is editing a cell, showing a modal dialog, or rebuilding the ribbon.
        /// </summary>
        public const int RpcE_Call_Rejected = unchecked((int)0x80010001);

        /// <summary>
        /// HRESULT of VBA_E_IGNORE — the automation server is temporarily suspended and cannot service
        /// the call (e.g. a cell drag is in progress).
        /// </summary>
        public const int Vba_E_Ignore = unchecked((int)0x800AC472);

        /// <summary>
        /// Returns true when the COMException indicates Excel is too busy to service the call — ANY of
        /// the three common busy/rejected HRESULTs. These are transient ("retry later"), NOT real
        /// errors, so call sites should log at Debug/Warning and skip the operation safely rather than
        /// letting it surface as a critical error (which previously also flooded error telemetry).
        /// </summary>
        public static bool IsExcelBusy(COMException ex)
        {
            if (ex == null) return false;

            int hr = ex.HResult;
            return hr == RpcE_ServerCall_RetryLater
                || hr == RpcE_Call_Rejected
                || hr == Vba_E_Ignore;
        }
    }
}