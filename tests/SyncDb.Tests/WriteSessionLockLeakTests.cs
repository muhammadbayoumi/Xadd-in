using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using mbiXaddin.Core;
using mbiXaddin.Core.Logging;
using mbiXaddin.Infrastructure.Database;
using Xunit;

namespace mbiXaddin.SyncDb.Tests
{
    /// <summary>
    /// The write lock must be released on EVERY exit path out of SourceWriteSession's constructor.
    ///
    /// <para>
    /// The defect: <c>Monitor.Enter</c> was taken as the constructor's first statement, and the refusal
    /// branch that follows it called the logger OUTSIDE any try. A logger that throws — a full disk, a
    /// locked log file, a faulted sink — therefore escaped the CONSTRUCTOR. Every call site uses
    /// <c>using (var session = BeginSourceWrite(...))</c>, so a constructor that throws leaves the
    /// variable unassigned, Dispose never runs, and the monitor stays owned by a thread that has moved
    /// on. Once that thread ends the lock is owned by a dead thread: every later write blocks forever,
    /// and LocalDbManager.Dispose() — which takes the same lock on the UI thread at Excel exit — hangs,
    /// leaving a ghost EXCEL.EXE that only Task Manager can end.
    /// </para>
    /// </summary>
    public sealed class WriteSessionLockLeakTests
    {
        private const string Ddl =
            "CREATE TABLE [ITEMS] ([ID] INTEGER NOT NULL PRIMARY KEY, [NAME] TEXT NOT NULL);";

        /// <summary>Throws from LogError only — the exact call the refusal branch makes.</summary>
        private sealed class ThrowingLogger : ILoggerService
        {
            public void AddSink(ILogSink sink) { }
            public void RemoveSink(ILogSink sink) { }
            public void LogTrace(string message, string source = null) { }
            public void LogDebug(string message, string source = null) { }
            public void LogInfo(string message, string source = null) { }
            public void LogWarning(string message, string source = null) { }
            public void LogCritical(string message, Exception ex = null, string source = null) { }
            public string GetBreadcrumbs() => string.Empty;
            public void Dispose() { }

            public void LogError(string message, Exception ex = null, string source = null)
                => throw new IOException("There is not enough space on the disk.");
        }

        private static Dictionary<string, object> Item(long id, string name)
            => new Dictionary<string, object> { ["ID"] = id, ["NAME"] = name };

        private static SyncStateRecord State() => new SyncStateRecord
        {
            EntityKey = "ITEMS",
            SourceKey = "SOURCE-1",
            SourceVersion = "1",
            SourceActive = true,
            SyncStatus = "SYNCED",
            RowCount = 1,
            SyncedAt = new DateTime(2026, 8, 11, 12, 0, 0, DateTimeKind.Utc),
            DecisionHash = "h1"
        };

        /// <summary>
        /// Runs the leak on a DEDICATED thread. Monitor is thread-affine, so the damage is only visible
        /// from another thread — and a monitor owned by a thread that has EXITED is never released.
        /// </summary>
        private static void LeakOnItsOwnThread(LocalDbManager db)
        {
            var worker = new Thread(() =>
            {
                using (var outer = db.BeginSourceWrite("ITEMS", truncateFirst: false, replaceOnConflict: false))
                {
                    Assert.True(outer.Started);

                    // Second session on the same thread, written the way EVERY real call site writes it
                    // (see ApplySourceWrite). Monitor is re-entrant, so the enter succeeds and the
                    // recursion count goes to 2; the refusal branch then calls the logger.
                    //
                    // Before the fix that call threw straight out of the CONSTRUCTOR — so `using` had no
                    // object to dispose, nothing decremented the count, and the outer using took it from
                    // 2 to 1 instead of to 0. The `using` here is the whole point: it proves the leak is
                    // not the caller forgetting to dispose, but the constructor never handing them
                    // anything to dispose.
                    try { using (db.BeginSourceWrite("ITEMS", truncateFirst: false, replaceOnConflict: false)) { } }
                    catch (IOException) { /* the pre-fix behaviour: it escaped the constructor */ }
                }
            });

            worker.Start();
            Assert.True(worker.Join(TimeSpan.FromSeconds(10)), "The leaking thread never finished.");
        }

        [Fact]
        public void A_logger_that_throws_in_the_refusal_branch_does_not_strand_the_write_lock()
        {
            using (var log = new ThrowingLogger())
            using (var tmp = new TemporaryLocalDbWith(log))
            {
                Assert.True(tmp.Manager.CreateTable(Ddl));

                LeakOnItsOwnThread(tmp.Manager);

                // THE ASSERTION. A write from any other thread must still be possible. Before the fix
                // this blocks forever on a monitor owned by a thread that no longer exists.
                var after = Task.Run(() => tmp.Manager.ApplySourceWrite(
                    "ITEMS", false, new[] { Item(1, "a") }, false, State(), allowEmptySnapshot: true));

                Assert.True(after.Wait(TimeSpan.FromSeconds(5)),
                    "The write lock was never released: a session whose constructor threw left the " +
                    "monitor owned by a thread that has since exited, so every later write — and " +
                    "LocalDbManager.Dispose() on the UI thread at Excel exit — blocks forever.");
            }
        }

        [Fact]
        public void A_refused_session_reports_not_started_and_still_releases_the_lock()
        {
            // The ordinary refusal path, with a logger that behaves. This is the behaviour the fix must
            // PRESERVE: a nested BeginSourceWrite is refused, Started is false, and the lock comes back.
            using (var db = new TemporaryLocalDb())
            {
                Assert.True(db.Manager.CreateTable(Ddl));

                var worker = new Thread(() =>
                {
                    using (var outer = db.Manager.BeginSourceWrite("ITEMS", false, false))
                    using (var refused = db.Manager.BeginSourceWrite("ITEMS", false, false))
                    {
                        Assert.True(outer.Started);
                        Assert.False(refused.Started);
                    }
                });

                worker.Start();
                Assert.True(worker.Join(TimeSpan.FromSeconds(10)));

                var after = Task.Run(() => db.Manager.ApplySourceWrite(
                    "ITEMS", false, new[] { Item(2, "b") }, false, State(), allowEmptySnapshot: true));

                Assert.True(after.Wait(TimeSpan.FromSeconds(5)),
                    "A refused session must still release the write lock on Dispose.");
            }
        }

        /// <summary>Same isolation as TemporaryLocalDb, but with a caller-supplied logger.</summary>
        private sealed class TemporaryLocalDbWith : IDisposable
        {
            private readonly string _dir;
            public LocalDbManager Manager { get; }

            public TemporaryLocalDbWith(ILoggerService logger)
            {
                _dir = Path.Combine(Path.GetTempPath(), "mbix-locktests", Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(_dir);

                string path = Path.Combine(_dir, "leak.db");
                if (string.Equals(Path.GetFullPath(path), Path.GetFullPath(Paths.DatabaseFullPath),
                        StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("Test resolved to the production database path.");

                Manager = new LocalDbManager(logger, path);
            }

            /// <summary>
            /// Disposal is BOUNDED, and that is not defensive padding — it is the second half of the
            /// defect. LocalDbManager.Dispose() takes the same write lock with no timeout, so against a
            /// stranded lock it never returns. Left unbounded, this test would hang the whole test run
            /// instead of failing it — exactly as Excel hangs at exit instead of closing, which is what
            /// leaves a ghost EXCEL.EXE behind.
            /// </summary>
            public void Dispose()
            {
                var closing = Task.Run(() => Manager.Dispose());
                closing.Wait(TimeSpan.FromSeconds(5));   // a stranded lock means this never completes

                System.Data.SQLite.SQLiteConnection.ClearAllPools();
                try { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); } catch { /* temp dir */ }
            }
        }
    }
}
