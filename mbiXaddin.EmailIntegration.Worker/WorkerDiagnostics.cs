using System;
using System.IO;

namespace mbiXaddin.EmailIntegration.Worker
{
    /// <summary>
    /// Lightweight process-local trace log used to diagnose native or early startup failures
    /// before the regular logging infrastructure is available.
    /// </summary>
    internal sealed class WorkerDiagnostics
    {
        private readonly string _path;

        public WorkerDiagnostics()
        {
            _path = Path.Combine(Path.GetTempPath(), $"mbi_email_worker_diag_{Guid.NewGuid():N}.log");
        }

        public void Log(string message)
        {
            try
            {
                string line = $"{DateTime.Now:O} [{System.Threading.Thread.CurrentThread.ManagedThreadId}] {message}";
                File.AppendAllText(_path, line + Environment.NewLine);
            }
            catch
            {
                // Diagnostics are best-effort; never crash because of logging failure.
            }
        }

        public override string ToString()
        {
            try
            {
                return _path;
            }
            catch
            {
                return string.Empty;
            }
        }
    }
}
