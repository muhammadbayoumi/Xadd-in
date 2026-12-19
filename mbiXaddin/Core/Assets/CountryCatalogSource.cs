/* ========================================================================================================
 * FILE: CountryCatalogSource.cs
 * NAMESPACE: mbiXaddin.Core.Assets
 * --------------------------------------------------------------------------------------------------------
 * Hands the Region list the countries asset (#854): the catalog read from the file the manifest names
 * today, read once and kept until the manifest names another file. Before the asset has been downloaded,
 * or when it cannot be read, the answer is CountryCatalog.Empty and nothing is kept, so the next ask (the
 * ribbon reloads after every sync) tries again. Never throws.
 * ======================================================================================================== */

using mbiXaddin.Core.Logging;
using System;

namespace mbiXaddin.Core.Assets
{
    public sealed class CountryCatalogSource
    {
        private const string SourceName = "CountryCatalogSource";

        private readonly IAssetService _assets;
        private readonly ILoggerService _log;
        private readonly Func<string, CountryCatalog> _read;

        private string _path;              // the file _catalog was read from
        private CountryCatalog _catalog;   // null until a read succeeds

        public CountryCatalogSource(IAssetService assets, ILoggerService log = null)
            : this(assets, log, CountryCatalog.FromFile) { }

        /// <summary>For the tests: <paramref name="read"/> stands in for reading the file.</summary>
        public CountryCatalogSource(IAssetService assets, ILoggerService log, Func<string, CountryCatalog> read)
        {
            _assets = assets;
            _log = log;
            _read = read ?? throw new ArgumentNullException(nameof(read));
        }

        /// <summary>The countries asset, or CountryCatalog.Empty when it is not there or cannot be read.</summary>
        public CountryCatalog Get()
        {
            try
            {
                if (_assets == null || !_assets.TryGetAssetPath(CountryCatalog.AssetKey, out string path))
                {
                    _log?.LogDebug("Countries asset not downloaded yet: the Region list shows codes.", SourceName);
                    return CountryCatalog.Empty;
                }

                if (_catalog != null && string.Equals(path, _path, StringComparison.OrdinalIgnoreCase))
                    return _catalog;

                CountryCatalog read = _read(path) ?? CountryCatalog.Empty;
                _catalog = read;
                _path = path;
                _log?.LogDebug($"Countries asset read: {read.Count} countries.", SourceName);
                return read;
            }
            catch (Exception ex)
            {
                // The exception's message is left out: it can carry the file's full path (Rule 4).
                _log?.LogWarning(
                    $"Countries asset could not be read ({ex.GetType().Name}): the Region list shows codes.",
                    SourceName);
                return CountryCatalog.Empty;
            }
        }
    }
}
