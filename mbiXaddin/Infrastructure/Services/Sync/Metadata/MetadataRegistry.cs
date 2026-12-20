/* ========================================================================================================
 * FILE: MetadataRegistry.cs
 * NAMESPACE: mbiXaddin.Infrastructure.Services
 * --------------------------------------------------------------------------------------------------------
 * The in-memory store for all resolved TableMetadataContext objects.
 * Built once by MetadataOrchestrator — read by every downstream service.
 *
 * DESIGN:
 *   - Thread-safe: ReaderWriterLockSlim (many readers, one writer)
 *   - O(1) lookup by ENTITY_KEY (Dictionary)
 *   - Filtered views: by EntityType, BusinessDomain, LicenseTier
 *   - Event: OnRegistryRebuilt — notifies Ribbon and UI on refresh
 * ======================================================================================================== */

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using mbiXaddin.Core.Entities;
using mbiXaddin.Core.Licensing;
using mbiXaddin.Core.Models;
using mbiXaddin.Core.Logging;

namespace mbiXaddin.Infrastructure.Services
{
    /// <summary>
    /// Thread-safe in-memory store for all resolved TableMetadataContext objects.
    /// Registered as singleton in AddinServices.
    /// </summary>
    // Implements System.IDisposable (not just the interface's Dispose() method) so the DI
    // ServiceProvider releases the ReaderWriterLockSlim when it is disposed at shutdown. Declared on
    // the concrete type rather than on IMetadataRegistry to keep the published interface API stable.
    public class MetadataRegistry : IMetadataRegistry, IDisposable
    {
        // --------------------------------------------------------
        // FIELDS
        // --------------------------------------------------------

        private readonly ILoggerService _log;

        private readonly ReaderWriterLockSlim _lock =
            new ReaderWriterLockSlim(LockRecursionPolicy.SupportsRecursion);

        // Primary store: ENTITY_KEY → context
        private Dictionary<string, TableMetadataContext> _store =
            new Dictionary<string, TableMetadataContext>(StringComparer.OrdinalIgnoreCase);

        private const string SourceName = "MetadataRegistry";

        // --------------------------------------------------------
        // EVENT
        // --------------------------------------------------------

        /// <summary>
        /// Fired after RegisterRange() completes.
        /// Subscribers: DataMenuBuilder (rebuilds Ribbon), mbiXRibbon (refreshes UI).
        /// </summary>
        public event Action OnRegistryRebuilt;

        // --------------------------------------------------------
        // CONSTRUCTOR
        // --------------------------------------------------------

        public MetadataRegistry(ILoggerService log)
        {
            _log = log ?? throw new ArgumentNullException(nameof(log));
        }

        // --------------------------------------------------------
        // WRITE OPERATIONS
        // --------------------------------------------------------

        /// <summary>
        /// Registers a single context.
        /// Replaces any existing context with the same ENTITY_KEY.
        /// </summary>
        public void Register(TableMetadataContext context)
        {
            if (context == null) return;

            _lock.EnterWriteLock();
            try
            {
                _store[context.EntityKey] = context;
            }
            finally { _lock.ExitWriteLock(); }
        }

        /// <summary>
        /// Registers a full set of contexts atomically.
        /// Replaces the entire store in one operation — no partial state.
        /// Fires OnRegistryRebuilt after registration.
        /// </summary>
        public void RegisterRange(IEnumerable<TableMetadataContext> contexts)
        {
            if (contexts == null) return;

            var newStore = new Dictionary<string, TableMetadataContext>(
                StringComparer.OrdinalIgnoreCase);

            foreach (var ctx in contexts)
                if (ctx != null)
                    newStore[ctx.EntityKey] = ctx;

            _lock.EnterWriteLock();
            try { _store = newStore; }
            finally { _lock.ExitWriteLock(); }

            _log.LogInfo(
                $"[MetadataRegistry] Registered {newStore.Count} contexts.", SourceName);

            SafeFireEvent();
        }

        /// <summary>Clears the entire store.</summary>
        public void Clear()
        {
            _lock.EnterWriteLock();
            try { _store = new Dictionary<string, TableMetadataContext>(StringComparer.OrdinalIgnoreCase); }
            finally { _lock.ExitWriteLock(); }
        }

        // --------------------------------------------------------
        // READ OPERATIONS — single lookup
        // --------------------------------------------------------

        /// <summary>
        /// Get a context by ENTITY_KEY.
        /// Returns null if not found.
        /// </summary>
        public TableMetadataContext Get(string entityKey)
        {
            if (string.IsNullOrWhiteSpace(entityKey)) return null;

            _lock.EnterReadLock();
            try
            {
                _store.TryGetValue(entityKey, out var ctx);
                return ctx;
            }
            finally { _lock.ExitReadLock(); }
        }

        /// <summary>
        /// Returns true if ENTITY_KEY is registered.
        /// </summary>
        public bool Contains(string entityKey)
        {
            if (string.IsNullOrWhiteSpace(entityKey)) return false;

            _lock.EnterReadLock();
            try { return _store.ContainsKey(entityKey); }
            finally { _lock.ExitReadLock(); }
        }

        // --------------------------------------------------------
        // READ OPERATIONS — filtered views
        // --------------------------------------------------------

        /// <summary>All registered contexts (snapshot copy — safe to iterate).</summary>
        public IReadOnlyList<TableMetadataContext> GetAll()
        {
            _lock.EnterReadLock();
            try { return _store.Values.ToList().AsReadOnly(); }
            finally { _lock.ExitReadLock(); }
        }

        /// <summary>
        /// All active contexts the user's license can access.
        /// </summary>
        public IReadOnlyList<TableMetadataContext> GetVisible(LicenseTier userTier)
        {
            _lock.EnterReadLock();
            try
            {
                return _store.Values
                    .Where(c => c.IsActive &&
                                c.Definition.LICENSE_TIER <= userTier)
                    .OrderBy(c => c.Definition.EffectiveGroup ?? string.Empty)
                    .ThenBy(c => c.Definition.EffectiveOrder)
                    .ToList()
                    .AsReadOnly();
            }
            finally { _lock.ExitReadLock(); }
        }

        /// <summary>
        /// All contexts of a specific EntityType.
        /// </summary>
        public IReadOnlyList<TableMetadataContext> GetByType(EntityType type)
        {
            _lock.EnterReadLock();
            try
            {
                return _store.Values
                    .Where(c => c.IsActive && c.Definition.ENTITY_TYPE == type)
                    .OrderBy(c => c.Definition.EffectiveOrder)
                    .ToList()
                    .AsReadOnly();
            }
            finally { _lock.ExitReadLock(); }
        }

        /// <summary>
        /// All contexts belonging to a specific UI group (Ribbon section).
        /// </summary>
        public IReadOnlyList<TableMetadataContext> GetByGroup(string uiGroup)
        {
            if (string.IsNullOrWhiteSpace(uiGroup)) return GetAll();

            _lock.EnterReadLock();
            try
            {
                return _store.Values
                    .Where(c => c.IsActive &&
                                string.Equals(c.Definition.EffectiveGroup, uiGroup,
                                    StringComparison.OrdinalIgnoreCase))
                    .OrderBy(c => c.Definition.EffectiveOrder)
                    .ToList()
                    .AsReadOnly();
            }
            finally { _lock.ExitReadLock(); }
        }

        /// <summary>
        /// All contexts belonging to a specific BusinessDomain.
        /// </summary>
        public IReadOnlyList<TableMetadataContext> GetByDomain(BusinessDomain domain)
        {
            _lock.EnterReadLock();
            try
            {
                return _store.Values
                    .Where(c => c.IsActive && c.Definition.BUSINESS_DOMAIN == domain)
                    .OrderBy(c => c.Definition.EffectiveOrder)
                    .ToList()
                    .AsReadOnly();
            }
            finally { _lock.ExitReadLock(); }
        }

        /// <summary>
        /// All active conversion tables (exchange rates + unit converters).
        /// Used by CostEngine to find the right converter.
        /// </summary>
        public IReadOnlyList<TableMetadataContext> GetConversionTables()
        {
            _lock.EnterReadLock();
            try
            {
                return _store.Values
                    .Where(c => c.IsActive && c.IsConversionTable)
                    .ToList()
                    .AsReadOnly();
            }
            finally { _lock.ExitReadLock(); }
        }

        /// <summary>
        /// All active cost-related tables.
        /// Used by CostEngine to build the full price lookup.
        /// </summary>
        public IReadOnlyList<TableMetadataContext> GetCostTables()
        {
            _lock.EnterReadLock();
            try
            {
                return _store.Values
                    .Where(c => c.IsActive && c.IsCostRelated)
                    .OrderBy(c => c.Definition.EffectiveOrder)
                    .ToList()
                    .AsReadOnly();
            }
            finally { _lock.ExitReadLock(); }
        }

        // --------------------------------------------------------
        // DIAGNOSTICS
        // --------------------------------------------------------

        /// <summary>Count of registered contexts.</summary>
        public int Count
        {
            get
            {
                _lock.EnterReadLock();
                try { return _store.Count; }
                finally { _lock.ExitReadLock(); }
            }
        }

        /// <summary>All registered ENTITY_KEYs — for diagnostics.</summary>
        public IReadOnlyList<string> GetAllKeys()
        {
            _lock.EnterReadLock();
            try { return _store.Keys.OrderBy(k => k).ToList().AsReadOnly(); }
            finally { _lock.ExitReadLock(); }
        }

        public string GetDiagnostics()
        {
            _lock.EnterReadLock();
            try
            {
                int active = _store.Values.Count(c => c.IsActive);
                int withSrc = _store.Values.Count(c => c.HasActiveSources);
                int withCols = _store.Values.Count(c => c.HasColumns);
                return $"Total={_store.Count} | Active={active} | " +
                       $"WithSources={withSrc} | WithColumns={withCols}";
            }
            finally { _lock.ExitReadLock(); }
        }

        // --------------------------------------------------------
        // HELPERS
        // --------------------------------------------------------

        private void SafeFireEvent()
        {
            var handler = OnRegistryRebuilt;
            if (handler == null) return;

            foreach (var sub in handler.GetInvocationList())
            {
                try { ((Action)sub)(); }
                catch (Exception ex)
                {
                    _log.LogError(
                        $"[MetadataRegistry] OnRegistryRebuilt subscriber error: {sub.Method?.Name}",
                        ex, SourceName);
                }
            }
        }

        // --------------------------------------------------------
        // DISPOSE
        // --------------------------------------------------------

        public void Dispose()
        {
            _lock?.Dispose();
        }
    }
}

/*
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 * USER GUIDE — MetadataRegistry
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 *
 * REGISTRATION (AddinServices.cs):
 *   services.AddSingleton<IMetadataRegistry, MetadataRegistry>();
 *
 * WHO WRITES:
 *   MetadataOrchestrator → RegisterRange() once after pipeline completes
 *
 * WHO READS:
 *   DataMenuBuilder   → GetVisible(userTier)       builds Ribbon buttons
 *   DataIngestionService → Get(entityKey)          gets context per sync
 *   DynamicQueryService  → Get(entityKey)          gets context per query
 *   CostEngine           → GetCostTables()         price lookup
 *   CurrencyConverter    → GetConversionTables()   exchange rate lookup
 *
 * SUBSCRIBE TO REBUILD EVENT:
 *   _registry.OnRegistryRebuilt += () => RebuildRibbonMenu();
 *   ← Called automatically after every SyncMetadataAsync()
 *
 * FILTERED VIEWS (all return snapshot copies — safe to iterate without lock):
 *   GetAll()             → every registered context
 *   GetVisible(tier)     → active + license-filtered + ordered by UI_GROUP/UI_ORDER
 *   GetByType(type)      → PRICE_LIST / CONVERSION / DOCUMENT_LIBRARY / REFERENCE
 *   GetByGroup(group)    → Ribbon section grouping
 *   GetByDomain(domain)  → RateX / StationX / RebarX / Repository / XTable
 *   GetConversionTables()→ exchange rates + unit converters
 *   GetCostTables()      → tables with PRICE columns
 *
 * THREAD SAFETY:
 *   ReaderWriterLockSlim → multiple concurrent readers, one writer
 *   RegisterRange()      → atomic swap of entire store (no partial state)
 *   All Get* methods     → return List copies (caller holds no lock)
 *
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 */