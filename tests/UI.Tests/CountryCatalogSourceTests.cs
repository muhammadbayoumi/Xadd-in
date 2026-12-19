using mbiXaddin.Core.Assets;
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace UI.Tests
{
    /// <summary>
    /// <see cref="CountryCatalogSource"/>: the countries asset for the Region list, read once per file,
    /// and Empty, never an exception, when it is missing or unreadable (#854).
    /// </summary>
    public class CountryCatalogSourceTests
    {
        private sealed class FakeAssets : IAssetService
        {
            public string Path;          // null: not downloaded
            public string AskedKey;
            public Task InitializeAsync(CancellationToken ct = default) => Task.CompletedTask;
            public Task<AssetSyncResult> CheckAndDownloadAsync(bool force = false, CancellationToken ct = default)
                => Task.FromResult(new AssetSyncResult());
            public bool TryGetAssetPath(string key, out string fullPath)
            {
                AskedKey = key;
                fullPath = Path;
                return Path != null;
            }
            public string LocalVersion => null;
        }

        private static readonly CountryCatalog One = CountryCatalog.Read(new StringReader(
            "[{\"cca2\":\"AE\",\"cca3\":\"ARE\",\"name\":{\"common\":\"United Arab Emirates\"}}]"));

        [Fact]
        public void Asks_the_manifest_for_the_countries_key_and_reads_that_file()
        {
            var assets = new FakeAssets { Path = "a/countriesV4.json" };
            string readPath = null;
            var source = new CountryCatalogSource(assets, null, p => { readPath = p; return One; });

            Assert.Same(One, source.Get());
            Assert.Equal("countries", assets.AskedKey);
            Assert.Equal("a/countriesV4.json", readPath);
        }

        [Fact]
        public void The_file_is_read_once()
        {
            int reads = 0;
            var source = new CountryCatalogSource(new FakeAssets { Path = "a.json" }, null, p => { reads++; return One; });

            source.Get();
            source.Get();

            Assert.Equal(1, reads);
        }

        [Fact]
        public void A_new_file_in_the_manifest_is_read_again()
        {
            var assets = new FakeAssets { Path = "countriesV4.json" };
            int reads = 0;
            var source = new CountryCatalogSource(assets, null, p => { reads++; return One; });

            source.Get();
            assets.Path = "countriesV5.json";
            source.Get();

            Assert.Equal(2, reads);
        }

        [Fact]
        public void Not_downloaded_gives_Empty_and_the_next_ask_tries_again()
        {
            var assets = new FakeAssets();
            var source = new CountryCatalogSource(assets, null, p => One);

            Assert.Same(CountryCatalog.Empty, source.Get());
            assets.Path = "a.json";
            Assert.Same(One, source.Get());
        }

        [Fact]
        public void An_unreadable_file_gives_Empty_and_the_next_ask_tries_again()
        {
            bool fail = true;
            var source = new CountryCatalogSource(new FakeAssets { Path = "a.json" }, null,
                p => fail ? throw new IOException("locked") : One);

            Assert.Same(CountryCatalog.Empty, source.Get());
            fail = false;
            Assert.Same(One, source.Get());
        }

        [Fact]
        public void No_asset_service_gives_Empty()
            => Assert.Same(CountryCatalog.Empty, new CountryCatalogSource(null, null, p => One).Get());

        [Fact]
        public void A_null_read_is_refused()
            => Assert.Throws<ArgumentNullException>(() => new CountryCatalogSource(new FakeAssets(), null, null));
    }
}
