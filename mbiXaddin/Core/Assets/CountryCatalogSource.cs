/* ========================================================================================================
 * FILE: CountryCatalogSource.cs
 * NAMESPACE: mbiXaddin.Core.Assets
 * --------------------------------------------------------------------------------------------------------
 * Hands the Region list the countries asset (#854): the catalog read from the file the manifest names
 * today, read once and kept until the manifest names another file.
 *
 * The file is about 2 MB, and reading it took 440 to 570 ms on the development machine (2026-12-19). The
 * Region list is built on Excel's UI thread, so the read never runs there: Get() answers at once with what
 * has been read (CountryCatalog.Empty before the first read; the last catalog read while the manifest's
 * newer file is being read, so a list never loses its names for the length of a read), and starts the read
 * in the background. When a read ends,
 * Changed is raised on that background thread, and the ribbon marshals to its UI thread and builds the
 * list again. Before the asset has been downloaded, or when it cannot be read, nothing is kept, so the
 * next ask (the ribbon reloads after every sync) tries again. Never throws.
 *
 * A download does not reach the ribbon through the registry, so nothing would ask again after the asset
 * arrives (first install; the asset lane's first download). AssetsSynced is told every state the asset
 * sync publishes; one that downloaded files marks the kept catalog stale, so the file is read again, even
 * at the same path, and Changed refreshes the list.
 *
 * What still runs on the caller's thread: the manifest lookup, IAssetService.TryGetAssetPath, which is a
 * search of the manifest's few entries and one File.Exists.
 * ======================================================================================================== */

using mbiXaddin.Core.Logging;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace mbiXaddin.Core.Assets
{
    public sealed class CountryCatalogSource
    {
        private const string SourceName = "CountryCatalogSource";

        private readonly IAssetService _assets;
        private readonly ILoggerService _log;
        private readonly Func<string, CountryCatalog> _read;
        private readonly Action<Action> _runInBackground;

        /// <summary>A finished read: the file and what it gave. Replaced whole, never changed.</summary>
        private sealed class Done
        {
            public readonly string Path;
            public readonly CountryCatalog Catalog;
            public Done(string path, CountryCatalog catalog) { Path = path; Catalog = catalog; }
        }

        private volatile Done _done;   // null until a read succeeds
        private string _reading;       // the file being read now, or null; changed only through Interlocked
        private volatile bool _stale;  // a download may have replaced the file: read it again
        private AssetSyncState _lastSync;   // the last asset-sync state AssetsSynced was told; caller's thread only

        /// <summary>
        /// Raised when a read has finished and Get() now gives a different catalog. Raised on the thread
        /// the read ran on, never the UI thread; a handler marshals before it touches the ribbon.
        /// </summary>
        public event Action Changed;

        public CountryCatalogSource(IAssetService assets, ILoggerService log = null)
            : this(assets, log, CountryCatalog.FromFile, work => Task.Run(work)) { }

        /// <summary>
        /// For the tests: <paramref name="read"/> stands in for reading the file, and
        /// <paramref name="runInBackground"/> for Task.Run (a test runs the read at once, on its own thread).
        /// </summary>
        public CountryCatalogSource(IAssetService assets, ILoggerService log, Func<string, CountryCatalog> read,
            Action<Action> runInBackground)
        {
            _assets = assets;
            _log = log;
            _read = read ?? throw new ArgumentNullException(nameof(read));
            _runInBackground = runInBackground ?? throw new ArgumentNullException(nameof(runInBackground));
        }

        /// <summary>
        /// The countries asset as far as it has been read: the last catalog read, even while a newer file the
        /// manifest names is being read; CountryCatalog.Empty when the asset is not there or no read has
        /// succeeded yet. Starts the read when the file has not been read yet.
        /// </summary>
        public CountryCatalog Get()
        {
            try
            {
                if (_assets == null || !_assets.TryGetAssetPath(CountryCatalog.AssetKey, out string path))
                {
                    _log?.LogDebug("Countries asset not downloaded yet: the Region list cannot name countries.",
                        SourceName);
                    return CountryCatalog.Empty;
                }

                Done done = _done;
                if (done != null && !_stale && string.Equals(path, done.Path, StringComparison.OrdinalIgnoreCase))
                    return done.Catalog;

                // One read at a time: a second ask while the file is being read waits for Changed. The
                // stale mark is cleared as the read starts, so a download that lands during it marks again.
                if (Interlocked.CompareExchange(ref _reading, path, null) == null)
                {
                    _stale = false;
                    _runInBackground(() => ReadInBackground(path));
                }

                // A runner that ran the read at once has filled _done already. Otherwise the last catalog
                // read stands in until Changed: names from the older file beat no names at all.
                done = _done;
                return done != null ? done.Catalog : CountryCatalog.Empty;
            }
            catch (Exception ex)
            {
                // The exception's message is left out: it can carry the file's full path (Rule 4).
                _log?.LogWarning(
                    $"Countries asset could not be looked up ({ex.GetType().Name}): the Region list cannot name countries.",
                    SourceName);
                return CountryCatalog.Empty;
            }
        }

        /// <summary>
        /// Told each asset-sync state the add-in publishes (AddinSnapshot.AssetSync), on the caller's thread.
        /// A new state that downloaded files marks the kept catalog stale and starts the read at once, so
        /// Changed refreshes the Region list without waiting for the next sync. Never throws.
        /// </summary>
        public void AssetsSynced(AssetSyncState sync)
        {
            if (sync == null || ReferenceEquals(sync, _lastSync)) return;
            _lastSync = sync;
            if (sync.Status != AssetSyncStatus.Succeeded || sync.Downloaded <= 0) return;

            _stale = true;
            Get();
        }

        private void ReadInBackground(string path)
        {
            bool read = false;
            try
            {
                CountryCatalog catalog = _read(path) ?? CountryCatalog.Empty;
                _done = new Done(path, catalog);
                read = true;
                _log?.LogDebug($"Countries asset read: {catalog.Count} countries.", SourceName);
            }
            catch (Exception ex)
            {
                // Nothing is kept, so the next ask reads again. The message is left out (Rule 4).
                _log?.LogWarning(
                    $"Countries asset could not be read ({ex.GetType().Name}): the Region list cannot name countries.",
                    SourceName);
            }
            finally
            {
                Interlocked.CompareExchange(ref _reading, null, path);
            }

            if (!read) return;
            try
            {
                Changed?.Invoke();
            }
            catch (Exception ex)
            {
                // A background thread's unhandled exception would take Excel down (Rule 6).
                _log?.LogWarning($"A handler of the countries asset's Changed failed: {ex.Message}", SourceName);
            }
        }
    }
}
