using System;
using System.Runtime.InteropServices;
using System.Threading;
using mbiXaddin.Infrastructure.Logging;

namespace mbiXaddin.Infrastructure.UI
{
    // ═══════════════════════════════════════════════════════════════
    // IOleMessageFilter — التعريف الرسمي من Microsoft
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
    // MessageFilter — يُسجّل مرة واحدة عند الإقلاع
    // ═══════════════════════════════════════════════════════════════
    /// <summary>
    /// فلتر رسائل COM يُسجّل مرة واحدة في ThisAddIn_Startup.
    /// عندما يكون Excel مشغولاً، يطلب إعادة المحاولة تلقائياً
    /// بدلاً من رمي COMException فوراً.
    /// 
    /// الفرق عن التطبيق البسيط:
    /// - حد زمني أقصى (3 ثوانٍ) لمنع التعليق اللانهائي
    /// - تأخير تصاعدي (100ms → 200ms → 300ms) بدلاً من retry فوري
    /// - تسجيل اختياري للأحداث عبر ILoggerService
    /// </summary>
    public sealed class MessageFilter : IOleMessageFilter
    {
        // ─── ثوابت COM ───
        private const int SERVERCALL_ISHANDLED = 0;
        private const int SERVERCALL_RETRYLATER = 2;
        private const int PENDINGMSG_WAITDEFPROCESS = 2;

        // ─── إعدادات إعادة المحاولة ───
        /// <summary>الحد الأقصى بالمللي ثانية قبل التخلي عن المحاولة</summary>
        private const int MaxRetryMs = 3000;

        /// <summary>التأخير الأولي بين المحاولات (يتصاعد تلقائياً)</summary>
        private const int BaseRetryDelayMs = 100;

        // ─── حالة داخلية ───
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
        // API العامة
        // ═══════════════════════════════════════════════════════════

        /// <summary>
        /// تسجيل الفلتر على UI Thread. يُستدعى مرة واحدة في ThisAddIn_Startup.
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
        /// إزالة الفلتر وإعادة السابق. يُستدعى في ThisAddIn_Shutdown.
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
                // dwTickCount = عدد المللي ثوانٍ منذ أول محاولة
                if (dwTickCount < MaxRetryMs)
                {
                    // تأخير تصاعدي: 100ms, 200ms, 300ms, ...
                    int delay = Math.Min(BaseRetryDelayMs + (dwTickCount / 3), 500);
                    return delay;
                }

                // تجاوز الحد — سجّل تحذير واتركه يرمي COMException
                _logger?.LogWarning(
                    $"COM retry timeout reached ({dwTickCount}ms). Operation will fail gracefully.",
                    "MessageFilter");
                return -1;
            }

            return -1; // رفض نهائي — لا إعادة محاولة
        }

        int IOleMessageFilter.MessagePending(
            IntPtr htaskCallee, int dwTickCount, int dwPendingType)
        {
            return PENDINGMSG_WAITDEFPROCESS;
        }
    }
}