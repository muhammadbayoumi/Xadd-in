using System;
using System.Data.SQLite;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using mbiXaddin.Infrastructure.Database;
using Xunit;

namespace mbiXaddin.SyncDb.Tests
{
    /// <summary>
    /// Every database wait must be bounded, because three read paths run on the Excel UI THREAD:
    /// ThisAddIn.CreateRibbonObjects (inside Office's ribbon query, before the Bootstrapper exists), the
    /// ribbon Load handler (five queries), and every dynamic menu open (MenuRowReader).
    ///
    /// <para>
    /// Two independent waits sit on that path and BOTH were unbounded. The connection string set no
    /// BusyTimeout and no DefaultTimeout, so a contended file — a second Excel, OneDrive KFM syncing the
    /// Roaming AppData folder this database lives in, an antivirus scanner — fell through to the
    /// provider's 30-second retry loop. And in front of the statement sat `lock (_readLock)`, which has
    /// no timeout at all: a statement ceiling does nothing for a thread parked before the statement.
    /// </para>
    /// </summary>
    public sealed class LocalDbTimeoutTests
    {
        private static SQLiteConnectionStringBuilder Production()
            => new SQLiteConnectionStringBuilder(LocalDbManager.BuildConnectionString(@"C:\temp\x.db"));

        // ── The connection contract ──

        [Fact]
        public void The_connection_sets_a_busy_timeout_so_a_contended_file_fails_fast()
        {
            var cs = Production();

            Assert.True(cs.BusyTimeout > 0,
                "No BusyTimeout means SQLite installs no busy handler, so a locked database falls " +
                "through to the provider's 30s retry loop — on the UI thread that is a frozen Excel.");

            Assert.True(cs.BusyTimeout <= 5000,
                $"BusyTimeout is {cs.BusyTimeout} ms — long enough for a user to call it a freeze, on a " +
                "path that runs inside a ribbon callback.");
        }

        [Fact]
        public void The_connection_caps_a_single_statement()
        {
            var cs = Production();

            Assert.True(cs.DefaultTimeout > 0 && cs.DefaultTimeout <= 15,
                $"DefaultTimeout is {cs.DefaultTimeout}s. Unset means the provider default of 30s, which " +
                "is what a UI-thread read actually waits when another process holds the file.");
        }

        [Fact]
        public void Pooling_stays_off_so_a_disposed_manager_releases_the_file()
        {
            // Load-bearing, not cosmetic: with pooling on, Dispose returns the connection to a pool and
            // the file stays open — which is how a "closed" Excel keeps holding the database.
            Assert.False(Production().Pooling);
        }

        [Fact]
        public void The_database_path_survives_the_round_trip()
        {
            // Guards the extraction itself: a connection string that lost its DataSource would open a
            // different (or in-memory) database and every test above would still pass.
            Assert.Equal(@"C:\temp\x.db", Production().DataSource);
        }

        // ── The lock in front of the statement ──

        [Fact]
        public void A_bounded_lock_gives_up_instead_of_waiting_forever()
        {
            object gate = new object();
            var held = new ManualResetEventSlim(false);
            var release = new ManualResetEventSlim(false);

            var holder = new Thread(() =>
            {
                lock (gate) { held.Set(); release.Wait(TimeSpan.FromSeconds(30)); }
            }) { IsBackground = true };
            holder.Start();

            Assert.True(held.Wait(TimeSpan.FromSeconds(5)), "The holder never took the gate.");

            bool bodyRan = false;
            var sw = Stopwatch.StartNew();
            bool ok = BoundedMonitor.TryRun(gate, 300, () => bodyRan = true);
            sw.Stop();

            release.Set();
            holder.Join(TimeSpan.FromSeconds(5));

            Assert.False(ok, "A contended lock must be REFUSED, not waited on forever.");
            Assert.False(bodyRan, "The body must not run when the lock was never taken.");
            Assert.True(sw.ElapsedMilliseconds < 5000,
                $"Gave up after {sw.ElapsedMilliseconds} ms — the timeout was not honoured.");
        }

        [Fact]
        public void An_uncontended_bounded_lock_runs_the_body_and_reports_success()
        {
            object gate = new object();
            bool ran = false;

            Assert.True(BoundedMonitor.TryRun(gate, 1000, () => ran = true));
            Assert.True(ran);
        }

        [Fact]
        public void A_refused_value_lock_never_returns_a_value_that_looks_real()
        {
            // The reason for the out-parameter shape: a timeout must not be mistakable for "the body ran
            // and produced default(T)" — an empty table and a lock we never got are different answers.
            object gate = new object();
            var held = new ManualResetEventSlim(false);
            var release = new ManualResetEventSlim(false);

            var holder = new Thread(() =>
            {
                lock (gate) { held.Set(); release.Wait(TimeSpan.FromSeconds(30)); }
            }) { IsBackground = true };
            holder.Start();
            Assert.True(held.Wait(TimeSpan.FromSeconds(5)));

            int value;
            bool ok = BoundedMonitor.TryRun(gate, 200, () => 42, out value);

            release.Set();
            holder.Join(TimeSpan.FromSeconds(5));

            Assert.False(ok);
            Assert.Equal(0, value);
        }

        [Fact]
        public void The_lock_is_released_even_when_the_body_throws()
        {
            // Without the finally this is the SourceWriteSession defect all over again: one throwing body
            // strands the gate for the life of the process.
            object gate = new object();

            Assert.Throws<InvalidOperationException>(() =>
                BoundedMonitor.TryRun(gate, 1000, () => throw new InvalidOperationException("boom")));

            bool reacquired = false;
            var second = Task.Run(() => reacquired = BoundedMonitor.TryRun(gate, 1000, () => { }));

            Assert.True(second.Wait(TimeSpan.FromSeconds(5)) && reacquired,
                "A body that threw left the gate held — every later caller is now blocked.");
        }
    }
}
