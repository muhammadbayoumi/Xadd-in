using System.Collections.Generic;
using mbiXaddin.Infrastructure.Icon;
using Newtonsoft.Json;
using Xunit;

namespace Icon.Tests
{
    // 3-A refined — the PendingRetryFiles ledger: assets that failed a partial sync are persisted
    // inside the LOCAL manifest copy so every future sync retries them (human-error resilience).
    public class IconManifestTests
    {
        [Fact]
        public void PendingRetryFiles_round_trips_through_json()
        {
            var cfg = new IconConfig
            {
                Version = "v1",
                PendingRetryFiles = new List<string> { "toolbar/delete.png", "status/error.png" },
            };

            var restored = JsonConvert.DeserializeObject<IconConfig>(JsonConvert.SerializeObject(cfg));

            Assert.Equal(new[] { "toolbar/delete.png", "status/error.png" }, restored.PendingRetryFiles);
        }

        [Fact]
        public void Remote_manifest_without_ledger_deserializes_with_null_pending()
        {
            // A pristine remote icons_map.json never contains the ledger — must come back null,
            // so hasPendingRetry stays false and the fast-path skip keeps working.
            var cfg = JsonConvert.DeserializeObject<IconConfig>(
                "{\"Version\":\"v1\",\"Icons\":[{\"ControlName\":\"btnX\",\"FileName\":\"x.svg\"}]}");

            Assert.Null(cfg.PendingRetryFiles);
        }

        [Fact]
        public void Null_ledger_is_omitted_from_serialized_json()
        {
            // NullValueHandling.Ignore: a clean local copy stays byte-identical in spirit to the
            // remote one — no phantom "PendingRetryFiles": null noise.
            var json = JsonConvert.SerializeObject(new IconConfig { Version = "v1" });

            Assert.DoesNotContain("PendingRetryFiles", json);
        }

        [Fact]
        public void Empty_ledger_list_counts_as_no_pending()
        {
            // The sync gate checks Count > 0 — an empty (not null) list must not force a re-sync.
            var cfg = new IconConfig { PendingRetryFiles = new List<string>() };

            Assert.False(cfg.PendingRetryFiles?.Count > 0);
        }
    }
}
