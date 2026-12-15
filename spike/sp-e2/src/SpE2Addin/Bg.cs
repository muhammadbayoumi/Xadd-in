using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Threading;

namespace SpE2
{
    /// <summary>
    /// A call into Excel from a background STA thread inside Excel's process, through a real COM proxy
    /// (CoMarshalInterThreadInterfaceInStream), with its own message filter that logs every rejected call.
    /// This is the in-process cross-apartment path: the call is sent to Excel's main thread as a message, so
    /// Excel can refuse it while busy and the calling thread's IMessageFilter.RetryRejectedCall sees the refusal.
    /// </summary>
    internal static class Bg
    {
        [DllImport("ole32.dll")] private static extern int CoMarshalInterThreadInterfaceInStream(ref Guid riid, [MarshalAs(UnmanagedType.IUnknown)] object pUnk, out IntPtr ppStm);
        [DllImport("ole32.dll")] private static extern int CoGetInterfaceAndReleaseStream(IntPtr pStm, ref Guid riid, [MarshalAs(UnmanagedType.IUnknown)] out object ppv);
        [DllImport("ole32.dll")] private static extern int CoRegisterMessageFilter(IOleMessageFilter newFilter, out IOleMessageFilter oldFilter);
        private static Guid IID_IDispatch = new Guid("00020400-0000-0000-C000-000000000046");
        public static readonly Stopwatch Clock = Stopwatch.StartNew();

        internal sealed class Result
        {
            public volatile bool Done;
            public string What = "", Outcome = "";
            public long Scheduled, CallStart, CallEnd;
            public readonly List<string> Filter = new List<string>();
            public override string ToString()
            {
                if (!Done) return What + ": still running";
                lock (Filter)
                    return string.Format(CultureInfo.InvariantCulture, "{0}: {1}; call started +{2} ms, returned +{3} ms (took {4} ms); message filter: {5}",
                        What, Outcome, CallStart, CallEnd, CallEnd - CallStart, Filter.Count == 0 ? "never called" : Filter.Count + " calls: " + Summ(Filter));
            }
            private static string Summ(List<string> f) => f.Count <= 4 ? string.Join(", ", f) : string.Join(", ", f.GetRange(0, 2)) + ", ..., " + string.Join(", ", f.GetRange(f.Count - 2, 2));
        }

        /// <summary>Marshals comObj (on the main thread), then on a new STA thread waits delayMs and runs act(proxy).</summary>
        public static Result Start(string what, object comObj, int delayMs, bool retry, int retryForMs, Func<object, string> act)
        {
            var res = new Result { What = what, Scheduled = Clock.ElapsedMilliseconds };
            Marshal.ThrowExceptionForHR(CoMarshalInterThreadInterfaceInStream(ref IID_IDispatch, comObj, out IntPtr stm));
            var t = new Thread(() =>
            {
                var filter = new LoggingFilter(res, retry, retryForMs);
                CoRegisterMessageFilter(filter, out _);
                try
                {
                    Marshal.ThrowExceptionForHR(CoGetInterfaceAndReleaseStream(stm, ref IID_IDispatch, out object proxy));
                    Thread.Sleep(delayMs);
                    res.CallStart = Clock.ElapsedMilliseconds;
                    try { res.Outcome = "ok " + act(proxy); }
                    catch (COMException ex) { res.Outcome = "COMException 0x" + ex.ErrorCode.ToString("X8", CultureInfo.InvariantCulture) + " " + ex.Message; }
                    catch (Exception ex) { res.Outcome = ex.GetType().Name + " " + ex.Message + (ex.InnerException is COMException ce ? " inner 0x" + ce.ErrorCode.ToString("X8", CultureInfo.InvariantCulture) : ""); }
                    res.CallEnd = Clock.ElapsedMilliseconds;
                    try { Marshal.ReleaseComObject(proxy); } catch { }
                }
                catch (Exception ex) { res.Outcome = "setup failed: " + U.Err(ex); res.CallEnd = Clock.ElapsedMilliseconds; }
                finally { CoRegisterMessageFilter(null, out _); res.Done = true; }
            });
            t.IsBackground = true;
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            return res;
        }
    }

    [ComImport, Guid("00000016-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IOleMessageFilter
    {
        [PreserveSig] int HandleInComingCall(int dwCallType, IntPtr hTaskCaller, int dwTickCount, IntPtr lpInterfaceInfo);
        [PreserveSig] int RetryRejectedCall(IntPtr hTaskCallee, int dwTickCount, int dwRejectType);
        [PreserveSig] int MessagePending(IntPtr hTaskCallee, int dwTickCount, int dwPendingType);
    }

    /// <summary>Logs every RetryRejectedCall (tick count, reject type: 1 = SERVERCALL_REJECTED, 2 = SERVERCALL_RETRYLATER).</summary>
    internal sealed class LoggingFilter : IOleMessageFilter
    {
        private readonly Bg.Result _r; private readonly bool _retry; private readonly int _max;
        public LoggingFilter(Bg.Result r, bool retry, int max) { _r = r; _retry = retry; _max = max; }
        public int HandleInComingCall(int dwCallType, IntPtr hTaskCaller, int dwTickCount, IntPtr lpInterfaceInfo) => 0;
        public int RetryRejectedCall(IntPtr hTaskCallee, int dwTickCount, int dwRejectType)
        {
            int ret = _retry && dwRejectType == 2 && dwTickCount < _max ? 100 : -1;
            lock (_r.Filter) _r.Filter.Add("RetryRejectedCall(tick " + dwTickCount + ", type " + dwRejectType + ") -> " + ret);
            return ret;
        }
        public int MessagePending(IntPtr hTaskCallee, int dwTickCount, int dwPendingType) => 2;
    }
}
