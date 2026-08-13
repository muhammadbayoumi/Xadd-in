using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace mbiXaddin.EmailIntegration.Infrastructure
{
    /// <summary>
    /// Releases a COM object deterministically. Use with <c>using</c>.
    /// </summary>
    public sealed class ComScope : IDisposable
    {
        private object _comObject;
        private bool _disposed;

        public ComScope(object comObject) => _comObject = comObject;

        public T As<T>() where T : class => _comObject as T;

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            var obj = _comObject;
            _comObject = null;
            if (obj != null)
            {
                try { Marshal.ReleaseComObject(obj); }
                catch (Exception ex)
                {
                    Trace.WriteLine($"[ComScope] Failed to release COM object: {ex}");
                }
            }
        }
    }
}
