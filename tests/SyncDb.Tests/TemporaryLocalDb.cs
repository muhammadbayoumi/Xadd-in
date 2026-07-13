using System;
using System.Data.SQLite;
using System.IO;
using mbiXaddin.Core;
using mbiXaddin.Infrastructure.Database;

namespace mbiXaddin.SyncDb.Tests
{
    /// <summary>
    /// Owns one isolated on-disk SQLite database per test. The production AppData database path is
    /// guarded explicitly and is never passed to LocalDbManager.
    /// </summary>
    internal sealed class TemporaryLocalDb : IDisposable
    {
        private readonly NullLogger _logger;
        private bool _disposed;

        public string DirectoryPath { get; }
        public string DatabasePath { get; }
        public LocalDbManager Manager { get; }

        public TemporaryLocalDb()
        {
            DirectoryPath = Path.Combine(
                Path.GetTempPath(),
                "mbix-syncdb-tests",
                Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(DirectoryPath);

            DatabasePath = Path.Combine(DirectoryPath, "characterization.db");
            if (string.Equals(
                Path.GetFullPath(DatabasePath),
                Path.GetFullPath(Paths.DatabaseFullPath),
                StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("A characterization test resolved to the production database path.");
            }

            _logger = new NullLogger();
            Manager = new LocalDbManager(_logger, DatabasePath);
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            Manager.Dispose();
            _logger.Dispose();
            SQLiteConnection.ClearAllPools();

            if (Directory.Exists(DirectoryPath))
                Directory.Delete(DirectoryPath, recursive: true);
        }
    }
}
