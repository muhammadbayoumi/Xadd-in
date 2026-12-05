/* ========================================================================================================
 * FILE: SetupRecordStore.cs
 * NAMESPACE: mbiXaddin.Infrastructure.Setup
 * --------------------------------------------------------------------------------------------------------
 * Reads and writes the setup record (Core/Setup/FirstRunSetup.cs) at %LOCALAPPDATA%\MBI\mbiXaddin\setup.json,
 * beside the icon set it describes. Local, not roaming: the icon set is per machine.
 *
 * A FILE THAT CANNOT BE READ IS NOT A LEGACY INSTALL. It used to read as Missing, which handed the decision to
 * the legacy rule: an icon set on disk then wrote setup Complete, so a first run interrupted before its data,
 * whose record was then unreadable, opened the full ribbon with nothing to run on. It reads as Unreadable now,
 * which resumes setup (the owner's ruling of 2026-12-03 on the merge gate's finding on #79). A lock is retried
 * first, so a record another Excel is replacing at that instant does not put an existing user through setup.
 *
 * Its own file, so UI.Tests links it and proves those paths (SetupRecordStoreTests).
 * ======================================================================================================== */

using mbiXaddin.Core.Logging;
using mbiXaddin.Core.Setup;
using System;
using System.IO;
using System.Threading;

namespace mbiXaddin.Infrastructure.Setup
{
    internal sealed class SetupRecordStore
    {
        private const string SourceName = "Setup";

        private readonly string _path;
        private readonly ILoggerService _logger;
        private readonly int _readAttempts;
        private readonly TimeSpan _retryDelay;
        private readonly Func<string, string> _readAllText;

        /// <param name="readAttempts">Reads tried before a locked file counts as unreadable.</param>
        /// <param name="retryDelay">
        /// Between tries. Short on purpose: the first read happens at ribbon load, on Excel's UI thread, and only a
        /// failed read ever waits (two retries cost 50 ms at most).
        /// </param>
        /// <param name="readAllText">File.ReadAllText; a test passes one that fails on purpose.</param>
        public SetupRecordStore(string path, ILoggerService logger,
            int readAttempts = 3, TimeSpan? retryDelay = null, Func<string, string> readAllText = null)
        {
            _path = path ?? throw new ArgumentNullException(nameof(path));
            _logger = logger;
            _readAttempts = Math.Max(1, readAttempts);
            _retryDelay = retryDelay ?? TimeSpan.FromMilliseconds(25);
            _readAllText = readAllText ?? File.ReadAllText;
        }

        /// <summary>Missing when there is no file; Unreadable when there is one that is not a record. Never throws.</summary>
        public SetupRecord Read()
        {
            if (!File.Exists(_path)) return SetupRecord.Missing;

            for (int attempt = 1; ; attempt++)
            {
                try
                {
                    var record = SetupRecord.Parse(_readAllText(_path));
                    if (record.State == SetupRecordState.Unreadable)
                        _logger?.LogWarning("Setup record is damaged — setup resumes rather than trusting the icon folder.", SourceName);
                    return record;
                }
                catch (Exception ex) when (ex is FileNotFoundException || ex is DirectoryNotFoundException)
                {
                    // Gone between the look and the read: no record after all.
                    return SetupRecord.Missing;
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    if (attempt >= _readAttempts)
                    {
                        _logger?.LogWarning(
                            $"Setup record unreadable after {attempt} attempts ({ex.GetType().Name}) — setup resumes " +
                            "rather than trusting the icon folder.", SourceName);
                        return SetupRecord.Unreadable;
                    }

                    if (_retryDelay > TimeSpan.Zero) Thread.Sleep(_retryDelay);
                }
            }
        }

        /// <summary>
        /// Write-then-replace, so a crash mid-write leaves the previous record rather than a torn one. A write
        /// that fails costs a resume (setup runs again next start), never a lock-out, so it is logged and absorbed.
        ///
        /// <para>
        /// The temp name is UNIQUE per write. It was <c>setup.json.tmp</c>, one fixed name in a folder every Excel
        /// on the machine shares: a second Excel writing at the same moment made this write fail on it, or had its
        /// own content published by this one's replace, and a lost Complete put the user through setup again.
        /// IconService.TrySaveRendered fixed the same race the same way. A failed write deletes its temp, so a
        /// unique name never leaves one behind per failure.
        /// </para>
        /// </summary>
        public void Write(SetupRecord record)
        {
            string temp = _path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_path));
                File.WriteAllText(temp, record.Serialize());

                if (File.Exists(_path)) File.Replace(temp, _path, null);
                else File.Move(temp, _path);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                DeleteTemp(temp);
                _logger?.LogWarning($"Setup record could not be saved ({ex.GetType().Name}: {ex.Message}).", SourceName);
            }
        }

        private static void DeleteTemp(string temp)
        {
            try { File.Delete(temp); }   // no file is not an error: the write may have failed before creating it
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                // Left behind, it is never read: only setup.json is. The write's own warning already says it failed.
            }
        }
    }
}
