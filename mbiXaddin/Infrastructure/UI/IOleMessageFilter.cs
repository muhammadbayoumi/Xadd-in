using System;
using System.Runtime.InteropServices;
using System.Threading;
using mbiXaddin.Core.Logging;

namespace mbiXaddin.Infrastructure.UI
{
    // ═══════════════════════════════════════════════════════════════
    // IOleMessageFilter — the official definition from Microsoft
    // ═══════════════════════════════════════════════════════════════
    [ComImport, Guid("00000016-0000-0000-C000-000000000046"),
     InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IOleMessageFilter
    {
        [PreserveSig]
        int HandleInComingCall(int dwCallType, IntPtr htaskCaller,
                               int dwTickCount, IntPtr lpInterfaceInfo);
        [PreserveSig]
        int RetryRejectedCall(IntPtr htaskCallee, int dwTickCount,
                               int dwRejectType);
        [PreserveSig]
        int MessagePending(IntPtr htaskCallee, int dwTickCount,
                            int dwPendingType);
    }

    // ═══════════════════════════════════════════════════════════════
    // MessageFilter — registered once at startup
    // ═══════════════════════════════════════════════════════════════
    /// <summary>
    /// COM message filter registered once in ThisAddIn_Startup.
    /// When Excel is busy, it automatically requests a retry
    /// instead of throwing COMException immediately.
    /// 
    /// The difference from the simple implementation:
    /// - A maximum time limit (3 seconds) to prevent infinite hanging
    /// - Escalating delay (100ms → 200ms → 300ms) instead of immediate retry
    /// - Optional event logging via ILoggerService
    /// </summary>
    public sealed class MessageFilter : IOleMessageFilter
    {
        // ─── COM constants ───
        private const int SERVERCALL_ISHANDLED = 0;
        private const int SERVERCALL_RETRYLATER = 2;
        private const int PENDINGMSG_WAITDEFPROCESS = 2;

        // ─── Retry settings ───
        /// <summary>The maximum in milliseconds before giving up the attempt</summary>
        private const int MaxRetryMs = 3000;

        /// <summary>The initial delay between attempts (escalates automatically)</summary>
        private const int BaseRetryDelayMs = 100;

        // ─── Internal state ───
        private static IOleMessageFilter _oldFilter;
        private static ILoggerService _logger;
        private static volatile bool _isRegistered;

        // P/Invoke declarations are grouped in a NativeMethods class per CA1060. The plain
        // 'NativeMethods' name (no SuppressUnmanagedCodeSecurity) signals that this unmanaged
        // entry point still requires the full runtime security check.
        private static class NativeMethods
        {
            [DllImport("Ole32.dll")]
            internal static extern int CoRegisterMessageFilter(
                IOleMessageFilter newFilter, out IOleMessageFilter oldFilter);
        }

        // ═══════════════════════════════════════════════════════════
        // Public API
        // ═══════════════════════════════════════════════════════════

        /// <summary>
        /// Register the filter on the UI Thread. Called once in ThisAddIn_Startup.
        /// </summary>
        public static void Register(ILoggerService logger = null)
        {
            if (_isRegistered) return;

            _logger = logger;
            NativeMethods.CoRegisterMessageFilter(new MessageFilter(), out _oldFilter);
            _isRegistered = true;

            _logger?.LogDebug("COM MessageFilter registered successfully.", "MessageFilter");
        }

        /// <summary>
        /// Remove the filter and restore the previous one. Called in ThisAddIn_Shutdown.
        /// </summary>
        public static void Revoke()
        {
            if (!_isRegistered) return;

            NativeMethods.CoRegisterMessageFilter(_oldFilter, out _);
            _oldFilter = null;
            _isRegistered = false;

            _logger?.LogDebug("COM MessageFilter revoked.", "MessageFilter");
            _logger = null;
        }

        // ═══════════════════════════════════════════════════════════
        // IOleMessageFilter Implementation
        // ═══════════════════════════════════════════════════════════

        int IOleMessageFilter.HandleInComingCall(
            int dwCallType, IntPtr htaskCaller, int dwTickCount, IntPtr lpInterfaceInfo)
        {
            return SERVERCALL_ISHANDLED;
        }

        int IOleMessageFilter.RetryRejectedCall(
            IntPtr htaskCallee, int dwTickCount, int dwRejectType)
        {
            if (dwRejectType == SERVERCALL_RETRYLATER)
            {
                // dwTickCount = number of milliseconds since the first attempt
                if (dwTickCount < MaxRetryMs)
                {
                    // Escalating delay: 100ms, 200ms, 300ms, ...
                    int delay = Math.Min(BaseRetryDelayMs + (dwTickCount / 3), 500);
                    return delay;
                }

                // Exceeded the limit — log a warning and let it throw COMException
                _logger?.LogWarning(
                    $"COM retry timeout reached ({dwTickCount}ms). Operation will fail gracefully.",
                    "MessageFilter");
                return -1;
            }

            return -1; // Final rejection — no retry
        }

        int IOleMessageFilter.MessagePending(
            IntPtr htaskCallee, int dwTickCount, int dwPendingType)
        {
            return PENDINGMSG_WAITDEFPROCESS;
        }
    }
}