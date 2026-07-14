/* ========================================================================================================
 * FILE: StagedSourceFile.cs
 * NAMESPACE: mbiXaddin.Infrastructure.Services
 * --------------------------------------------------------------------------------------------------------
 * Owns the lifetime of one streamed source download (defect #7). A source is streamed to a unique file on
 * disk, read back row-by-row into the atomic write, then this handle deletes the file on Dispose. Making the
 * temp file a disposable resource means the delete happens on EVERY exit path — success, skip, failure,
 * cancellation, or exception — from the single place PreparedSource is disposed, instead of a File.Delete
 * scattered across each site (and forgotten on the one exception path that matters).
 *
 * Delete is best-effort: a locked/failed delete is reported (never thrown) and left for the startup staging
 * sweep (Paths.SweepStagingDir) as a backstop. Pure and dependency-free (System.IO only) — the error hook is
 * an Action so production can route it to the logger while tests capture it, with no ILoggerService
 * coupling. Mirrors BatchAccumulator / StreamingTsvReader.
 * ======================================================================================================== */

using System;
using System.Diagnostics;
using System.IO;

namespace mbiXaddin.Infrastructure.Services
{
    /// <summary>
    /// A staged download file that deletes itself on <see cref="Dispose"/> (best-effort). Construct with the
    /// path the download was written to; dispose it wherever the owning PreparedSource is disposed.
    /// </summary>
    public sealed class StagedSourceFile : IDisposable
    {
        private readonly Action<Exception> _onDeleteError;
        private bool _disposed;

        /// <summary>Absolute path of the staged file this handle owns.</summary>
        public string FilePath { get; }

        /// <param name="filePath">Path the source was streamed to.</param>
        /// <param name="onDeleteError">
        /// Optional hook invoked (not thrown) if the delete fails. Null falls back to Debug output.
        /// </param>
        public StagedSourceFile(string filePath, Action<Exception> onDeleteError = null)
        {
            FilePath = filePath ?? throw new ArgumentNullException(nameof(filePath));
            _onDeleteError = onDeleteError;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            try
            {
                if (File.Exists(FilePath))
                    File.Delete(FilePath);
            }
            catch (Exception ex)
            {
                // Best-effort: leave a stuck file for the startup staging sweep. Never propagate — cleanup
                // must not turn into a failure on an otherwise-successful sync.
                if (_onDeleteError != null) _onDeleteError(ex);
                else Debug.WriteLine($"[StagedSourceFile] Could not delete staged file: {ex.GetType().Name}");
            }
        }
    }
}
