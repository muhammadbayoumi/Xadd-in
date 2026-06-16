using System.Runtime.InteropServices;

namespace mbiXaddin.Infrastructure.Interop
{
    /// <summary>
    /// Single, authoritative helper for releasing Excel/Office COM Runtime Callable
    /// Wrappers (RCWs). Every site that obtains a COM object via a property/indexer call
    /// (Range, Window, Application-from-sheet, ...) must release it here so RCWs do not
    /// accumulate and leave a ghost Excel.exe after the workbook closes.
    ///
    /// RULES (see "Conventions &amp; Coding Rules", Rule 5):
    ///   - Only pass objects WE obtained locally — NEVER the VSTO-owned roots
    ///     (Globals.ThisAddIn.Application, the passed-in sheet). VSTO owns their lifetime,
    ///     and releasing them corrupts VSTO's own teardown.
    ///   - One Release per Get. Releasing an already-released/disconnected RCW is harmless
    ///     and is swallowed here.
    /// </summary>
    public static class ComInterop
    {
        /// <summary>
        /// Releases a single COM RCW if it is a live COM object. Null and non-COM values
        /// are ignored. Never throws — releasing a disconnected RCW is expected during teardown.
        /// </summary>
        public static void Release(object comObject)
        {
            try
            {
                if (comObject != null && Marshal.IsComObject(comObject))
                    Marshal.ReleaseComObject(comObject);
            }
            catch
            {
                // [EXPECTED] Releasing an already-released or disconnected RCW is harmless.
            }
        }

        /// <summary>
        /// Releases several COM RCWs in order. Convenience for finally blocks that hold
        /// multiple locals (e.g. Window + Application). Nulls are skipped.
        /// </summary>
        public static void Release(params object[] comObjects)
        {
            if (comObjects == null) return;
            foreach (var obj in comObjects)
                Release(obj);
        }
    }
}
