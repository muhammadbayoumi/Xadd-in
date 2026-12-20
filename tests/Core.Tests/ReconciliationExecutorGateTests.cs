using System;
using System.Collections.Generic;
using System.Linq;
using mbiXaddin.Core.Entities;
using mbiXaddin.Core.Licensing;
using mbiXaddin.Core.Logging;
using mbiXaddin.Core.Models;
using mbiXaddin.Core.Security;
using mbiXaddin.Infrastructure.Database;
using mbiXaddin.Infrastructure.Engines;
using mbiXaddin.Infrastructure.Services;
using Xunit;

namespace Core.Tests
{
    /// <summary>
    /// T3 — proves the DESTRUCTIVE-step WIRING of the reconciliation engine: that each of the four
    /// ReconciliationGate flags actually guards its step. ReconciliationGateTests already pins the value
    /// object (which flags are set for a given trust state); the atomic-write and provenance tests pin the
    /// destructive DB primitives. The gap closed here is the join between them — a regression that dropped
    /// or mis-wired an `if (gate.Allow…)` guard would compile and pass every other test, yet purge
    /// paid-for data on a cache/offline/unverified run.
    ///
    /// The engine is exercised through the REAL ReconciliationExecutor against recording doubles for the
    /// DB store, the metadata registry, and the library-file cleaner, so each case asserts exactly which
    /// destructive operations fired under a given gate — no reimplementation, no SQLite/Office host needed.
    ///
    /// Fixed scenario (a downgrade + a region change + an orphan, all pending):
    ///   registry  = KEEP (Free), PREMIUM_TBL (Premium, library), REGION_TBL (Free)
    ///   tables    = those three + ORPHAN_TBL (absent from the registry)
    ///   watermark = previous tier Premium, previous region EG
    ///   this run  = tier Free (a downgrade), region SA (a change); REGION_TBL holds an EG-region SYNCED
    ///               row that is stale under SA.
    /// </summary>
    public class ReconciliationExecutorGateTests
    {
        private const string LicenseKey = "_LICENSE_TIER";
        private const string RegionKey = "_USER_REGION";

        [Fact]
        public void UntrustedRun_MakesNoDestructiveChange_AndDoesNotAdvanceWatermark()
        {
            var (store, lib, exec) = Build();

            var report = new SyncReport();
            exec.Reconcile(report, new ReconciliationGate(licenseVerified: false, metadataFresh: false),
                LicenseTier.Free, MetadataOutcome.Cached);

            Assert.Empty(store.Dropped);
            Assert.Empty(store.Truncated);
            Assert.Empty(store.DeletedStates);
            Assert.Empty(store.Written);      // watermark NOT advanced
            Assert.Empty(lib.Cleaned);
            Assert.Equal(0, report.OrphansRemoved);
            Assert.Equal(0, report.LicensePurged);
            Assert.Equal(0, report.RegionPurged);
        }

        [Fact]
        public void FreshButUnverified_CleansOrphansOnly_NeverEnforcesTierOrRegionOrWatermark()
        {
            var (store, lib, exec) = Build();

            var report = new SyncReport();
            exec.Reconcile(report, new ReconciliationGate(licenseVerified: false, metadataFresh: true),
                LicenseTier.Free, MetadataOutcome.Fresh);

            Assert.Contains("ORPHAN_TBL", store.Dropped);         // orphan cleanup depends on metadata freshness
            Assert.DoesNotContain("PREMIUM_TBL", store.Dropped);  // license enforcement is OFF (unverified)
            Assert.Empty(store.Truncated);                        // region enforcement is OFF
            Assert.Empty(store.Written);                          // watermark NOT advanced
            Assert.Empty(lib.Cleaned);
            Assert.True(report.OrphansRemoved >= 1);
            Assert.Equal(0, report.LicensePurged);
            Assert.Equal(0, report.RegionPurged);
        }

        [Fact]
        public void VerifiedButStaleMetadata_EnforcesTierRegionWatermark_ButNeverDropsOrphans()
        {
            var (store, lib, exec) = Build();

            var report = new SyncReport();
            exec.Reconcile(report, new ReconciliationGate(licenseVerified: true, metadataFresh: false),
                LicenseTier.Free, MetadataOutcome.Cached);

            Assert.DoesNotContain("ORPHAN_TBL", store.Dropped);   // orphan cleanup is OFF (stale metadata)
            Assert.Contains("PREMIUM_TBL", store.Dropped);        // license downgrade purge fired
            Assert.Contains("PREMIUM_TBL", lib.Cleaned);          // and its on-disk library files
            Assert.Contains("REGION_TBL", store.Truncated);       // region enforcement fired
            Assert.Contains(LicenseKey, store.Written.Select(s => s.EntityKey));   // watermark advanced
            Assert.Contains(RegionKey, store.Written.Select(s => s.EntityKey));
            Assert.Equal(0, report.OrphansRemoved);
            Assert.True(report.LicensePurged >= 1);
            Assert.True(report.RegionPurged >= 1);
        }

        [Fact]
        public void FullyTrustedRun_RunsEveryDestructiveStep()
        {
            var (store, lib, exec) = Build();

            var report = new SyncReport();
            exec.Reconcile(report, new ReconciliationGate(licenseVerified: true, metadataFresh: true),
                LicenseTier.Free, MetadataOutcome.Fresh);

            Assert.Contains("ORPHAN_TBL", store.Dropped);     // orphan cleanup
            Assert.Contains("PREMIUM_TBL", store.Dropped);    // license downgrade purge
            Assert.Contains("PREMIUM_TBL", lib.Cleaned);      // library file cleanup
            Assert.Contains("REGION_TBL", store.Truncated);   // region enforcement
            Assert.Contains(LicenseKey, store.Written.Select(s => s.EntityKey));   // watermark advanced
            Assert.Contains(RegionKey, store.Written.Select(s => s.EntityKey));
            Assert.True(report.OrphansRemoved >= 1);
            Assert.True(report.LicensePurged >= 1);
            Assert.True(report.RegionPurged >= 1);
        }

        // ── scenario ──

        // ── #729: a config row left out for a Critical finding is hidden, not removed (owner: «Keep the data») ──

        [Fact]
        public void FreshRun_KeepsTheTableOfADefinitionLeftOutThisSync()
        {
            var (store, _, exec) = Build();
            store.SeedState(SyncedState("ORPHAN_TBL", "SRC", "SA"));

            exec.Reconcile(new SyncReport(), new ReconciliationGate(licenseVerified: false, metadataFresh: true),
                LicenseTier.Free, MetadataOutcome.Fresh,
                new LeftOutConfigKeys(new[] { ("ORPHAN_TBL", "Orphan") }, null));

            Assert.DoesNotContain("ORPHAN_TBL", store.Dropped);
            Assert.DoesNotContain("ORPHAN_TBL", store.ClearedStates);
            Assert.DoesNotContain("ORPHAN_TBL|SRC", store.DeletedStates);
        }

        [Fact]
        public void FreshRun_KeepsTheRowsOfASourceLeftOutThisSync_AndStillCleansAnotherOrphanSource()
        {
            var (store, _, exec) = Build();
            store.SeedState(SyncedState("KEEP", "BAD_URI_SRC", "SA"));   // its source row is left out
            store.SeedState(SyncedState("KEEP", "GONE_SRC", "SA"));      // its source row was removed

            exec.Reconcile(new SyncReport(), new ReconciliationGate(licenseVerified: false, metadataFresh: true),
                LicenseTier.Free, MetadataOutcome.Fresh,
                new LeftOutConfigKeys(null, new[] { ("KEEP", "BAD_URI_SRC") }));

            Assert.DoesNotContain("KEEP|BAD_URI_SRC", store.DeletedStates);
            Assert.Contains("KEEP|GONE_SRC", store.DeletedStates);
            Assert.Contains("ORPHAN_TBL", store.Dropped);   // a truly removed table still goes
        }

        [Fact]
        public void LeftOutKeys_IgnoreBlankKeys_AndMatchWithoutCase()
        {
            var keys = new LeftOutConfigKeys(
                new[] { ("", "x"), ("  ", "x"), ((string)null, "x"), ("T_A", "A") },
                new[] { ("T_B", ""), ("T_B", "S1"), ("", "S9") });

            Assert.True(keys.KeepsTable("t_a"));
            Assert.False(keys.KeepsTable(""));
            Assert.True(keys.KeepsState("T_A", "ANY"));
            Assert.True(keys.KeepsState("t_b", "s1"));
            Assert.False(keys.KeepsState("T_B", "S2"));
            Assert.True(keys.KeepsState("T_B", ""));          // a left-out source with a blank key is still one
            Assert.False(keys.KeepsState("", "S9"));          // a source linked to no table protects nothing
            Assert.True(keys.HasSourcesLeftOutFor("t_b"));
            Assert.False(keys.HasSourcesLeftOutFor("T_A"));
            Assert.Single(keys.Definitions);
            Assert.True(LeftOutConfigKeys.None.IsEmpty);
        }

        [Fact]
        public void LeftOutKeys_SurviveTheCacheRecord_RoundTrip()
        {
            // #749 gate r3: the keys are saved beside the metadata cache, so a cache boot or a restart knows them.
            var keys = new LeftOutConfigKeys(
                new[] { ("T_A", "Diesel\tprices"), ("T_C", null) },
                new[] { ("T_B", "S1"), ("T_B", "") });

            var back = LeftOutConfigKeys.Parse(keys.Serialize());

            Assert.True(back.KeepsTable("T_A"));
            Assert.True(back.KeepsTable("T_C"));
            Assert.True(back.KeepsState("T_B", "S1"));
            Assert.True(back.KeepsState("T_B", ""));
            Assert.True(back.HasSourcesLeftOutFor("T_B"));
            Assert.Contains(back.Definitions, d => d.Key == "T_A" && d.Value == "Diesel prices");
            Assert.Equal(2, back.Definitions.Count());
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("garbage")]
        [InlineData("X\ta\tb")]
        public void LeftOutKeys_FromNoRecordOrAnUnreadableOne_AreNone(string text)
        {
            Assert.True(LeftOutConfigKeys.Parse(text).IsEmpty);
        }

        [Fact]
        public void VerifiedDowngrade_AlsoPurgesATableKeptBecauseItsDefinitionIsLeftOut()
        {
            // #749 gate r2 SHOULD-1: a left-out definition has no tier to compare, so a downgrade takes its table.
            var (store, lib, exec) = Build();

            exec.Reconcile(new SyncReport(), new ReconciliationGate(licenseVerified: true, metadataFresh: false),
                LicenseTier.Free, MetadataOutcome.Stale,
                new LeftOutConfigKeys(new[] { ("ORPHAN_TBL", "Orphan Library") }, null));

            Assert.Contains("ORPHAN_TBL", store.Dropped);
            Assert.Contains("Orphan Library", lib.Cleaned);
        }

        [Fact]
        public void RegionChange_AlsoTruncatesATableKeptBecauseItsDefinitionIsLeftOut()
        {
            var (store, _, exec) = Build();
            store.SeedState(SyncedState("ORPHAN_TBL", "SRC", "EG"));   // other-region rows under SA

            exec.Reconcile(new SyncReport(), new ReconciliationGate(licenseVerified: true, metadataFresh: false),
                LicenseTier.Premium, MetadataOutcome.Stale,
                new LeftOutConfigKeys(new[] { ("ORPHAN_TBL", "Orphan") }, null));

            Assert.Contains("ORPHAN_TBL", store.Truncated);
        }

        private static (RecordingReconcileStore store, RecordingLibraryCleaner lib, ReconciliationExecutor exec) Build()
        {
            var store = new RecordingReconcileStore();
            store.AddTable("KEEP");
            store.AddTable("PREMIUM_TBL");
            store.AddTable("REGION_TBL");
            store.AddTable("ORPHAN_TBL");   // absent from the registry → orphan

            store.SeedState(Watermark(LicenseKey, "Premium"));            // previous verified tier
            store.SeedState(Watermark(RegionKey, "EG"));                  // previous verified region
            store.SeedState(SyncedState("REGION_TBL", "SRC", "EG"));      // stale under SA
            store.SeedState(SyncedState("KEEP", "SRC", "SA"));            // matches the current region

            var registry = new StubRegistry(
                Ctx("KEEP", LicenseTier.Free),
                Ctx("PREMIUM_TBL", LicenseTier.Premium, library: true),
                Ctx("REGION_TBL", LicenseTier.Free));

            var lib = new RecordingLibraryCleaner();
            var exec = new ReconciliationExecutor(new SilentLogger(), store, registry, new FakeSecurity("SA"), lib);
            return (store, lib, exec);
        }

        private static TableMetadataContext Ctx(string key, LicenseTier tier, bool library = false)
        {
            var def = new TableDefinitionEntity
            {
                ENTITY_KEY = key,
                DISPLAY_NAME = key,
                ENTITY_TYPE = EntityType.REFERENCE,
                LICENSE_TIER = tier,
                IS_ACTIVE = true
            };
            var cols = new List<SchemaRuleEntity>();
            if (library)
                cols.Add(new SchemaRuleEntity { ATTRIBUTE_KEY = "URL", SEMANTIC_ROLE = SemanticRole.MENU_URL, ORDINAL_POS = 1 });
            var sources = new List<DataSourceEntity>
            {
                new DataSourceEntity { SOURCE_KEY = "SRC", PROFILE_KEY = key, IS_ACTIVE = true }
            };
            return new TableMetadataContext(def, cols, sources, maps: null, views: null);
        }

        private static SyncStateRecord SyncedState(string entity, string source, string region)
            => new SyncStateRecord
            {
                EntityKey = entity,
                SourceKey = source,
                SyncStatus = "SYNCED",
                SourceRegion = region,
                SyncedAt = new DateTime(2026, 7, 15, 0, 0, 0, DateTimeKind.Utc)
            };

        private static SyncStateRecord Watermark(string key, string version)
            => new SyncStateRecord { EntityKey = key, SourceKey = "*", SourceVersion = version };

        // ── doubles ──

        // Records every destructive call and answers reads from seeded state — no SQLite involved.
        private sealed class RecordingReconcileStore : IReconcileStore
        {
            private readonly HashSet<string> _tables = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            private readonly Dictionary<string, SyncStateRecord> _states =
                new Dictionary<string, SyncStateRecord>(StringComparer.OrdinalIgnoreCase);

            public readonly List<string> Dropped = new List<string>();
            public readonly List<string> Truncated = new List<string>();
            public readonly List<string> ClearedStates = new List<string>();
            public readonly List<string> DeletedStates = new List<string>();
            public readonly List<SyncStateRecord> Written = new List<SyncStateRecord>();

            public void AddTable(string name) => _tables.Add(name);
            public void SeedState(SyncStateRecord s) => _states[Key(s.EntityKey, s.SourceKey)] = s;

            private static string Key(string entity, string source) => entity + "|" + (source ?? "*");

            public Dictionary<string, SyncStateRecord> GetAllSyncStates()
                => new Dictionary<string, SyncStateRecord>(_states);

            public List<string> GetTableNames() => _tables.ToList();
            public bool TableExists(string tableName) => _tables.Contains(tableName);

            public bool DropTable(string tableName) { Dropped.Add(tableName); _tables.Remove(tableName); return true; }
            public bool TruncateTable(string tableName) { Truncated.Add(tableName); return true; }
            public int DeleteRowsForSource(string tableName, string sourceKey) => 0;

            public SyncStateRecord GetSyncState(string entityKey, string sourceKey = "*")
                => _states.TryGetValue(Key(entityKey, sourceKey), out var s) ? s : null;

            public void SetSyncState(SyncStateRecord state)
            {
                Written.Add(state);
                _states[Key(state.EntityKey, state.SourceKey)] = state;
            }

            public void ClearSyncState(string entityKey) => ClearedStates.Add(entityKey);

            public void DeleteSyncState(string entityKey, string sourceKey = "*")
            {
                DeletedStates.Add(Key(entityKey, sourceKey));
                _states.Remove(Key(entityKey, sourceKey));
            }
        }

        private sealed class RecordingLibraryCleaner : ILibraryFileCleaner
        {
            public readonly List<string> Cleaned = new List<string>();
            public void DeleteLibraryFiles(string libraryDisplayName) => Cleaned.Add(libraryDisplayName);
        }

        // Only GetAll() feeds reconciliation — every other member throws so a future coupling is caught.
        private sealed class StubRegistry : IMetadataRegistry
        {
            private readonly List<TableMetadataContext> _all;
            public StubRegistry(params TableMetadataContext[] all) => _all = all.ToList();

            public IReadOnlyList<TableMetadataContext> GetAll() => _all;
            public int Count => _all.Count;

            public void Register(TableMetadataContext context) => throw new NotSupportedException();
            public void RegisterRange(IEnumerable<TableMetadataContext> contexts) => throw new NotSupportedException();
            public void Clear() => throw new NotSupportedException();
            public TableMetadataContext Get(string entityKey) => throw new NotSupportedException();
            public bool Contains(string entityKey) => throw new NotSupportedException();
            public IReadOnlyList<TableMetadataContext> GetVisible(LicenseTier userTier) => throw new NotSupportedException();
            public IReadOnlyList<TableMetadataContext> GetByType(EntityType type) => throw new NotSupportedException();
            public IReadOnlyList<TableMetadataContext> GetByGroup(string group) => throw new NotSupportedException();
            public IReadOnlyList<TableMetadataContext> GetByDomain(BusinessDomain domain) => throw new NotSupportedException();
            public IReadOnlyList<TableMetadataContext> GetConversionTables() => throw new NotSupportedException();
            public IReadOnlyList<TableMetadataContext> GetCostTables() => throw new NotSupportedException();
            public IReadOnlyList<string> GetAllKeys() => throw new NotSupportedException();
            public string GetDiagnostics() => throw new NotSupportedException();
            public event Action OnRegistryRebuilt { add { } remove { } }
            public void Dispose() { }
        }

        // Only IsUserActive / GetCurrentRegion / IsRegionMatch feed reconciliation.
        private sealed class FakeSecurity : ISecurityContext
        {
            private readonly string _region;
            public FakeSecurity(string region) => _region = region;

            public bool IsUserActive => true;
            public string GetCurrentRegion() => _region;
            public bool IsRegionMatch(string sourceRegion)
                => string.Equals(sourceRegion, _region, StringComparison.OrdinalIgnoreCase);

            public void SetUserContext(UserProfile profile) => throw new NotSupportedException();
            public void SetOfflineContext(UserProfile cachedProfile) => throw new NotSupportedException();
            public LicenseTier GetCurrentTier() => throw new NotSupportedException();
            public TierVerification Verification => throw new NotSupportedException();
            public bool IsTierVerified => throw new NotSupportedException();
            public bool CanOpenTable(LicenseTier requiredTier, bool isFeatureEnabled) => throw new NotSupportedException();
            public bool IsColumnAllowed(LicenseTier requiredTier, bool isColumnVisible) => throw new NotSupportedException();
            public bool CanSyncSource(LicenseTier requiredTier, string sourceRegion, bool isSourceActive) => throw new NotSupportedException();
        }

        private sealed class SilentLogger : ILoggerService
        {
            public void AddSink(ILogSink sink) { }
            public void RemoveSink(ILogSink sink) { }
            public void LogTrace(string message, string source = null) { }
            public void LogDebug(string message, string source = null) { }
            public void LogInfo(string message, string source = null) { }
            public void LogWarning(string message, string source = null) { }
            public void LogError(string message, Exception ex = null, string source = null) { }
            public void LogCritical(string message, Exception ex = null, string source = null) { }
            public string GetBreadcrumbs() => string.Empty;
            public void Dispose() { }
        }
    }
}
