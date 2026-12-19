using mbiXaddin.Core;                 // AssetSyncState
using mbiXaddin.Core.Assets;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace UI.Tests
{
    /// <summary>
    /// <see cref="CountryCatalogSource"/>: the countries asset for the Region list (#854), read once per file
    /// and off the caller's thread, Empty, never an exception, when it is missing, unreadable or still being
    /// read, and Changed raised when a read ends.
    /// </summary>
    public class CountryCatalogSourceTests
    {
        private sealed class FakeAssets : IAssetService
        {
            public string Path;          // null: not downloaded
            public string AskedKey;
            public bool Throws;          // the manifest lookup itself fails
            public Task InitializeAsync(CancellationToken ct = default) => Task.CompletedTask;
            public Task<AssetSyncResult> CheckAndDownloadAsync(bool force = false, CancellationToken ct = default)
                => Task.FromResult(new AssetSyncResult());
            public bool TryGetAssetPath(string key, out string fullPath)
            {
                AskedKey = key;
                if (Throws) throw new InvalidOperationException("manifest");
                fullPath = Path;
                return Path != null;
            }
            public string LocalVersion => null;
        }

        /// <summary>Holds each background job until the test runs it, as Task.Run would later.</summary>
        private sealed class HeldRunner
        {
            public readonly List<Action> Jobs = new List<Action>();
            public void Run(Action job) => Jobs.Add(job);
            public void RunAll() { var jobs = Jobs.ToArray(); Jobs.Clear(); foreach (var j in jobs) j(); }
        }

        private static readonly Action<Action> AtOnce = job => job();

        private static readonly CountryCatalog One = CountryCatalog.Read(new StringReader(
            "[{\"cca2\":\"AE\",\"cca3\":\"ARE\",\"name\":{\"common\":\"United Arab Emirates\"}}]"));

        [Fact]
        public void Asks_the_manifest_for_the_countries_key_and_reads_that_file()
        {
            var assets = new FakeAssets { Path = "a/countriesV4.json" };
            string readPath = null;
            var source = new CountryCatalogSource(assets, null, p => { readPath = p; return One; }, AtOnce);

            Assert.Same(One, source.Get());
            Assert.Equal("countries", assets.AskedKey);
            Assert.Equal("a/countriesV4.json", readPath);
        }

        [Fact]
        public void The_read_runs_in_the_background_and_Get_answers_Empty_until_it_ends()
        {
            var runner = new HeldRunner();
            int reads = 0, changed = 0;
            var source = new CountryCatalogSource(new FakeAssets { Path = "a.json" }, null,
                p => { reads++; return One; }, runner.Run);
            source.Changed += () => changed++;

            Assert.Same(CountryCatalog.Empty, source.Get());
            Assert.Equal(0, reads);                 // nothing was read on the caller's thread
            Assert.Single(runner.Jobs);

            runner.RunAll();

            Assert.Equal(1, reads);
            Assert.Equal(1, changed);
            Assert.Same(One, source.Get());
        }

        [Fact]
        public void A_second_ask_while_the_file_is_read_starts_no_second_read()
        {
            var runner = new HeldRunner();
            var source = new CountryCatalogSource(new FakeAssets { Path = "a.json" }, null, p => One, runner.Run);

            source.Get();
            source.Get();

            Assert.Single(runner.Jobs);
        }

        [Fact]
        public void The_file_is_read_once()
        {
            int reads = 0;
            var source = new CountryCatalogSource(new FakeAssets { Path = "a.json" }, null,
                p => { reads++; return One; }, AtOnce);

            source.Get();
            source.Get();

            Assert.Equal(1, reads);
        }

        [Fact]
        public void A_new_file_in_the_manifest_is_read_again()
        {
            var assets = new FakeAssets { Path = "countriesV4.json" };
            int reads = 0;
            var source = new CountryCatalogSource(assets, null, p => { reads++; return One; }, AtOnce);

            source.Get();
            assets.Path = "countriesV5.json";
            source.Get();

            Assert.Equal(2, reads);
        }

        [Fact]
        public void While_a_newer_file_is_read_the_last_catalog_stands_in()
        {
            var assets = new FakeAssets { Path = "countriesV4.json" };
            var runner = new HeldRunner();
            var two = CountryCatalog.Read(new StringReader(
                "[{\"cca2\":\"SA\",\"cca3\":\"SAU\",\"name\":{\"common\":\"Saudi Arabia\"}}]"));
            var source = new CountryCatalogSource(assets, null, p => p == "countriesV4.json" ? One : two, runner.Run);

            source.Get();
            runner.RunAll();
            assets.Path = "countriesV5.json";

            Assert.Same(One, source.Get());          // V5 is being read: V4's names, not none
            Assert.Single(runner.Jobs);
            runner.RunAll();
            Assert.Same(two, source.Get());
        }

        [Fact]
        public void Not_downloaded_gives_Empty_and_the_next_ask_tries_again()
        {
            var assets = new FakeAssets();
            var source = new CountryCatalogSource(assets, null, p => One, AtOnce);

            Assert.Same(CountryCatalog.Empty, source.Get());
            assets.Path = "a.json";
            Assert.Same(One, source.Get());
        }

        [Fact]
        public void An_unreadable_file_gives_Empty_raises_nothing_and_the_next_ask_tries_again()
        {
            bool fail = true;
            int changed = 0;
            var source = new CountryCatalogSource(new FakeAssets { Path = "a.json" }, null,
                p => fail ? throw new IOException("locked") : One, AtOnce);
            source.Changed += () => changed++;

            Assert.Same(CountryCatalog.Empty, source.Get());
            Assert.Equal(0, changed);
            fail = false;
            Assert.Same(One, source.Get());
            Assert.Equal(1, changed);
        }

        [Fact]
        public void A_failing_Changed_handler_does_not_escape_the_background_read()
        {
            var source = new CountryCatalogSource(new FakeAssets { Path = "a.json" }, null, p => One, AtOnce);
            source.Changed += () => throw new InvalidOperationException("handler");

            Assert.Same(One, source.Get());
        }

        [Fact]
        public void The_shipped_constructor_reads_the_file_off_the_caller_thread()
        {
            string file = Path.Combine(Path.GetTempPath(), "countries-" + Guid.NewGuid().ToString("N") + ".json");
            File.WriteAllText(file,
                "[{\"cca2\":\"AE\",\"cca3\":\"ARE\",\"name\":{\"common\":\"United Arab Emirates\"}}]");
            try
            {
                int caller = Environment.CurrentManagedThreadId, reader = -1;
                using (var ended = new ManualResetEventSlim())
                {
                    var source = new CountryCatalogSource(new FakeAssets { Path = file });
                    source.Changed += () => { reader = Environment.CurrentManagedThreadId; ended.Set(); };

                    source.Get();

                    Assert.True(ended.Wait(TimeSpan.FromSeconds(10)), "The background read never ended.");
                    Assert.NotEqual(caller, reader);
                    Assert.Equal("ARE", source.Get().Find("AE")?.Key);
                }
            }
            finally
            {
                File.Delete(file);
            }
        }

        [Fact]
        public void A_failing_manifest_lookup_gives_Empty_and_never_throws()
        {
            // Get runs on Excel's UI thread outside RibbonControlService.LoadRegions' own try.
            var source = new CountryCatalogSource(new FakeAssets { Path = "a.json", Throws = true }, null, p => One, AtOnce);

            Assert.Same(CountryCatalog.Empty, source.Get());
        }

        private static AssetSyncState Synced(int downloaded, AssetSyncStatus status = AssetSyncStatus.Succeeded)
            => new AssetSyncState(status, "1.0.1", downloaded);

        [Fact]
        public void A_first_download_starts_the_read_and_raises_Changed()
        {
            // First install: the ribbon asked before the asset was there; nothing else would ask again.
            var assets = new FakeAssets();
            var runner = new HeldRunner();
            int changed = 0;
            var source = new CountryCatalogSource(assets, null, p => One, runner.Run);
            source.Changed += () => changed++;
            Assert.Same(CountryCatalog.Empty, source.Get());

            assets.Path = "a.json";
            source.AssetsSynced(Synced(3));

            Assert.Single(runner.Jobs);
            runner.RunAll();
            Assert.Equal(1, changed);
            Assert.Same(One, source.Get());
        }

        [Fact]
        public void A_download_reads_the_same_file_again_and_the_kept_names_stand_in()
        {
            var runner = new HeldRunner();
            var two = CountryCatalog.Read(new StringReader(
                "[{\"cca2\":\"SA\",\"cca3\":\"SAU\",\"name\":{\"common\":\"Saudi Arabia\"}}]"));
            int reads = 0, changed = 0;
            var source = new CountryCatalogSource(new FakeAssets { Path = "a.json" }, null,
                p => ++reads == 1 ? One : two, runner.Run);
            source.Changed += () => changed++;
            source.Get();
            runner.RunAll();

            source.AssetsSynced(Synced(1));

            Assert.Same(One, source.Get());         // read again, the old names meanwhile
            Assert.Single(runner.Jobs);
            runner.RunAll();
            Assert.Equal(2, reads);
            Assert.Equal(2, changed);
            Assert.Same(two, source.Get());
            Assert.Empty(runner.Jobs);              // and once read, kept again
        }

        [Theory]
        [InlineData(AssetSyncStatus.Succeeded, 0)]
        [InlineData(AssetSyncStatus.UpToDate, 0)]
        [InlineData(AssetSyncStatus.Checking, 0)]
        [InlineData(AssetSyncStatus.Error, 2)]
        [InlineData(AssetSyncStatus.Offline, 1)]
        public void A_sync_that_downloaded_nothing_reads_nothing(AssetSyncStatus status, int downloaded)
        {
            int reads = 0;
            var source = new CountryCatalogSource(new FakeAssets { Path = "a.json" }, null,
                p => { reads++; return One; }, AtOnce);
            source.Get();

            source.AssetsSynced(Synced(downloaded, status));
            source.Get();

            Assert.Equal(1, reads);
        }

        [Fact]
        public void The_same_sync_state_told_twice_reads_once()
        {
            // Every state change repeats the snapshot's AssetSync; only a new one is a new download.
            int reads = 0;
            var source = new CountryCatalogSource(new FakeAssets { Path = "a.json" }, null,
                p => { reads++; return One; }, AtOnce);
            source.Get();
            var sync = Synced(1);

            source.AssetsSynced(sync);
            source.AssetsSynced(sync);
            source.AssetsSynced(null);

            Assert.Equal(2, reads);
        }

        [Fact]
        public void A_download_during_a_read_reads_once_more_after_it()
        {
            // The running read may have opened the file before the download replaced it.
            var runner = new HeldRunner();
            int reads = 0;
            var source = new CountryCatalogSource(new FakeAssets { Path = "a.json" }, null,
                p => { reads++; return One; }, runner.Run);
            source.Get();                           // read 1 starts

            source.AssetsSynced(Synced(1));         // a download lands during it
            Assert.Single(runner.Jobs);             // no second read at once
            runner.RunAll();

            source.Get();                           // the refresh Changed causes asks again
            runner.RunAll();
            Assert.Equal(2, reads);
            source.Get();
            Assert.Empty(runner.Jobs);
        }

        [Fact]
        public void No_asset_service_gives_Empty()
            => Assert.Same(CountryCatalog.Empty, new CountryCatalogSource(null, null, p => One, AtOnce).Get());

        [Fact]
        public void A_null_read_or_runner_is_refused()
        {
            Assert.Throws<ArgumentNullException>(() => new CountryCatalogSource(new FakeAssets(), null, null, AtOnce));
            Assert.Throws<ArgumentNullException>(() => new CountryCatalogSource(new FakeAssets(), null, p => One, null));
        }
    }
}
