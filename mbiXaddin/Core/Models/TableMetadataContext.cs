/* ========================================================================================================
 * FILE: TableMetadataContext.cs
 * NAMESPACE: mbiXaddin.Core.Models
 * --------------------------------------------------------------------------------------------------------
 * The complete, resolved metadata for ONE table.
 * Aggregates all TIER-1 entities into a single ready-to-use context object.
 *
 * This is what MetadataRegistry hands to every downstream service:
 *   DataIngestionService  → uses Sources + Columns + Maps
 *   SqlBuilderService     → uses Definition + Columns
 *   DynamicQueryService   → uses Definition + Columns
 *   DataMenuBuilder       → uses Definition + Columns
 *   CostEngine            → uses Columns (by SemanticRole)
 *
 * SECTIONS:
 *   1. Core Data        → Definition, Columns, Sources, Maps, Presets
 *   2. Fast Lookups     → dictionaries built once at construction
 *   3. Computed Props   → derived facts about the table
 *   4. Column Accessors → typed shortcuts for engine use
 *   5. Validation       → completeness check
 * ======================================================================================================== */

using System;
using System.Collections.Generic;
using System.Linq;
using mbiXaddin.Core.Constants;
using mbiXaddin.Core.Entities;
using mbiXaddin.Core.Validation;

namespace mbiXaddin.Core.Models
{
    /// <summary>
    /// The complete, resolved metadata for one table.
    /// Built once by MetadataRegistry and reused by all downstream services.
    /// Immutable after construction — thread-safe for concurrent reads.
    /// </summary>
    public class TableMetadataContext
    {
        // ============================================================
        // SECTION 1: CORE DATA
        // ============================================================

        /// <summary>
        /// The table's identity and display settings.
        /// Source: SYS_DEFINITIONS
        /// </summary>
        public TableDefinitionEntity Definition { get; }

        /// <summary>
        /// All column definitions for this table, ordered by ORDINAL_POS.
        /// Source: SYS_SCHEMA_RULES
        /// </summary>
        public IReadOnlyList<SchemaRuleEntity> Columns { get; }

        /// <summary>
        /// All active data sources for this table.
        /// Source: SYS_DATA_SOURCES (IS_ACTIVE = true only)
        /// </summary>
        public IReadOnlyList<DataSourceEntity> Sources { get; }

        /// <summary>
        /// All column mappings for this table, grouped by PROFILE_KEY.
        /// Source: SYS_DATA_MAP
        /// Key: PROFILE_KEY  Value: ordered list of mappings for that profile
        /// </summary>
        public IReadOnlyDictionary<string, IReadOnlyList<DataMapEntity>> Maps { get; }

        // ============================================================
        // SECTION 2: FAST LOOKUPS (built once at construction)
        // ============================================================

        /// <summary>
        /// Column lookup by ATTRIBUTE_KEY — O(1) access.
        /// Key: ATTRIBUTE_KEY (case-insensitive)
        /// </summary>
        public IReadOnlyDictionary<string, SchemaRuleEntity> ColumnByKey { get; }

        /// <summary>
        /// Column lookup by SemanticRole — O(1) access.
        /// Key: SemanticRole  Value: first matching column (most tables have one per role)
        /// </summary>
        public IReadOnlyDictionary<SemanticRole, SchemaRuleEntity> ColumnByRole { get; }

        /// <summary>
        /// Source lookup by PROFILE_KEY — O(1) access.
        /// Key: PROFILE_KEY (case-insensitive)
        /// </summary>
        public IReadOnlyDictionary<string, DataSourceEntity> SourceByProfile { get; }

        /// <summary>
        /// Export views for this entity — multiple display configurations.
        /// Source: SYS_EXPORT_VIEWS (filtered by ENTITY_KEY, IS_ACTIVE=true)
        /// Empty list if no views are defined.
        /// </summary>
        public IReadOnlyList<ExportViewEntity> ExportViews { get; }

        /// <summary>
        /// Memoized physical-schema hash (P4-A). Computed once on first request by
        /// SqlBuilderService.BuildSchemaHash(context) and reused — the context is immutable, so
        /// the hash never changes for its lifetime. Internal: only the SQL builder fills it.
        /// </summary>
        internal string CachedSchemaHash { get; set; }

        /// <summary>
        /// Memoized context-stable portion of the v2 data-decision fingerprint (defect #5): storage
        /// strategy + the full column set. Identical for every source of this entity, so it is computed
        /// once (DecisionFingerprint.ContextStableHash) and reused across the entity's sources. The
        /// context is immutable, so this never changes for its lifetime.
        /// </summary>
        internal string CachedDecisionColumnsHash { get; set; }

        // ============================================================
        // CONSTRUCTOR
        // ============================================================

        /// <summary>
        /// Builds the complete context for one table.
        /// All lookups are pre-built here — zero cost on every subsequent read.
        /// </summary>
        public TableMetadataContext(
            TableDefinitionEntity definition,
            IEnumerable<SchemaRuleEntity> columns,
            IEnumerable<DataSourceEntity> sources,
            IEnumerable<DataMapEntity> maps,
            IEnumerable<ExportViewEntity> views = null)
        {
            Definition = definition
                ?? throw new ArgumentNullException(nameof(definition));

            // Columns — ordered by ORDINAL_POS
            var colList = (columns ?? Enumerable.Empty<SchemaRuleEntity>())
                .OrderBy(c => c.ORDINAL_POS)
                .ToList();
            Columns = colList.AsReadOnly();

            // Sources — active only
            var srcList = (sources ?? Enumerable.Empty<DataSourceEntity>())
                .Where(s => s.IS_ACTIVE)
                .ToList();
            Sources = srcList.AsReadOnly();

            // Maps — grouped by PROFILE_KEY
            // Build with mutable List first, then seal as ReadOnly
            var mapsBuild = new Dictionary<string, List<DataMapEntity>>(
                StringComparer.OrdinalIgnoreCase);
            foreach (var map in maps ?? Enumerable.Empty<DataMapEntity>())
            {
                if (!mapsBuild.ContainsKey(map.PROFILE_KEY))
                    mapsBuild[map.PROFILE_KEY] = new List<DataMapEntity>();
                mapsBuild[map.PROFILE_KEY].Add(map);
            }
            var mapsDict = new Dictionary<string, IReadOnlyList<DataMapEntity>>(
                StringComparer.OrdinalIgnoreCase);
            foreach (var kv in mapsBuild)
                mapsDict[kv.Key] = kv.Value.AsReadOnly();
            Maps = mapsDict;

            // --- Build fast lookups ---

            // ColumnByKey
            var byKey = new Dictionary<string, SchemaRuleEntity>(
                StringComparer.OrdinalIgnoreCase);
            foreach (var col in colList)
                if (!byKey.ContainsKey(col.ATTRIBUTE_KEY))
                    byKey[col.ATTRIBUTE_KEY] = col;
            ColumnByKey = byKey;

            // ColumnByRole
            var byRole = new Dictionary<SemanticRole, SchemaRuleEntity>();
            foreach (var col in colList)
                if (!byRole.ContainsKey(col.SEMANTIC_ROLE))
                    byRole[col.SEMANTIC_ROLE] = col;
            ColumnByRole = byRole;

            // SourceByProfile
            var byProfile = new Dictionary<string, DataSourceEntity>(
                StringComparer.OrdinalIgnoreCase);
            foreach (var src in srcList)
                if (!byProfile.ContainsKey(src.PROFILE_KEY))
                    byProfile[src.PROFILE_KEY] = src;
            SourceByProfile = byProfile;

            // ExportViews — ordered by GROUP_NAME then SORT_ORDER
            ExportViews = (views ?? Enumerable.Empty<ExportViewEntity>())
                .Where(v => v.IS_ACTIVE)
                .OrderBy(v => v.GROUP_NAME ?? string.Empty)
                .ThenBy(v => v.SORT_ORDER)
                .ToList()
                .AsReadOnly();
        }

        // ============================================================
        // SECTION 3: COMPUTED PROPERTIES
        // ============================================================

        /// <summary>Shortcut to the table's primary key.</summary>
        public string EntityKey => Definition.ENTITY_KEY;

        /// <summary>Shortcut to the table's display name.</summary>
        public string DisplayName => Definition.DISPLAY_NAME;

        /// <summary>Is this table active?</summary>
        public bool IsActive => Definition.IS_ACTIVE;

        /// <summary>Does this table have at least one active source?</summary>
        public bool HasActiveSources => Sources.Count > 0;

        /// <summary>Does this table have column definitions?</summary>
        public bool HasColumns => Columns.Count > 0;

        /// <summary>Does this table have at least one mapping profile?</summary>
        public bool HasMappings => Maps.Count > 0;

        /// <summary>Is this a cost-related table?</summary>
        public bool IsCostRelated => Definition.IsCostRelated;

        /// <summary>Is this a conversion table (exchange rates or units)?</summary>
        public bool IsConversionTable => Definition.IsConversionTable;

        /// <summary>
        /// True if any column carries a MENU_* role — i.e. this entity feeds a document-library menu.
        /// The menu build, the download/open, and the license file-cleanup are ALL driven by these roles,
        /// so tagging ENTITY_TYPE=LIBRARY is OPTIONAL (a classifier/filter aid), not a functional switch.
        /// </summary>
        public bool IsMenuSource =>
            ColumnByRole.ContainsKey(SemanticRole.MENU_KEY) ||
            ColumnByRole.ContainsKey(SemanticRole.MENU_URL) ||
            ColumnByRole.ContainsKey(SemanticRole.MENU_DRIVE_URL) ||
            ColumnByRole.ContainsKey(SemanticRole.MENU_LABEL);

        /// <summary>
        /// All visible columns ordered by ORDINAL_POS.
        /// Excludes IS_VISIBLE = false columns.
        /// </summary>
        public IEnumerable<SchemaRuleEntity> VisibleColumns =>
            Columns.Where(c => c.IS_VISIBLE);

        /// <summary>
        /// Columns that are stored in SQLite (excludes virtual columns).
        /// </summary>
        public IEnumerable<SchemaRuleEntity> PersistedColumns =>
            Columns.Where(c => c.ShouldPersist);

        /// <summary>
        /// The primary key column for this table.
        /// Returns null if no column has IS_PK = true.
        /// </summary>
        public SchemaRuleEntity PrimaryKeyColumn =>
            Columns.FirstOrDefault(c => c.IS_PK);

        /// <summary>
        /// All available PROFILE_KEYs (from both Sources and Maps).
        /// </summary>
        public IEnumerable<string> ProfileKeys =>
            SourceByProfile.Keys
                .Union(Maps.Keys, StringComparer.OrdinalIgnoreCase);


        /// <summary>Does this entity have export views defined?</summary>
        public bool HasExportViews => ExportViews.Count > 0;

        /// <summary>
        /// Get a specific export view by VIEW_KEY.
        /// Returns null if not found.
        /// </summary>
        public ExportViewEntity GetExportView(string viewKey)
        {
            if (string.IsNullOrWhiteSpace(viewKey)) return null;
            return ExportViews.FirstOrDefault(v =>
                string.Equals(v.VIEW_KEY, viewKey, StringComparison.OrdinalIgnoreCase));
        }

        // ============================================================
        // SECTION 4: COLUMN ACCESSORS (typed shortcuts for CostEngine)
        // ============================================================

        /// <summary>
        /// Get a column by its ATTRIBUTE_KEY.
        /// Returns null if not found.
        /// </summary>
        public SchemaRuleEntity GetColumn(string attributeKey)
        {
            if (string.IsNullOrWhiteSpace(attributeKey)) return null;
            ColumnByKey.TryGetValue(attributeKey, out var col);
            return col;
        }

        /// <summary>
        /// Get the first column with a specific SemanticRole.
        /// Returns null if no column has that role.
        /// </summary>
        public SchemaRuleEntity GetColumnByRole(SemanticRole role)
        {
            ColumnByRole.TryGetValue(role, out var col);
            return col;
        }

        /// <summary>
        /// Get all columns with a specific SemanticRole.
        /// Useful when multiple columns share the same role (e.g. multiple PRICE columns).
        /// </summary>
        public IEnumerable<SchemaRuleEntity> GetColumnsByRole(SemanticRole role) =>
            Columns.Where(c => c.SEMANTIC_ROLE == role);

        /// <summary>
        /// Get the mapping profile for a specific PROFILE_KEY.
        /// Returns empty list if not found.
        /// </summary>
        public IReadOnlyList<DataMapEntity> GetMappings(string profileKey)
        {
            if (string.IsNullOrWhiteSpace(profileKey)) return new List<DataMapEntity>().AsReadOnly();
            Maps.TryGetValue(profileKey, out var maps);
            return maps ?? new List<DataMapEntity>().AsReadOnly();
        }

        /// <summary>
        /// Get the data source for a specific PROFILE_KEY.
        /// Returns null if not found.
        /// </summary>
        public DataSourceEntity GetSource(string profileKey)
        {
            if (string.IsNullOrWhiteSpace(profileKey)) return null;
            SourceByProfile.TryGetValue(profileKey, out var src);
            return src;
        }

        // ============================================================
        // SECTION 5: VALIDATION (completeness check)
        // ============================================================

        /// <summary>
        /// Validates the completeness of this context.
        /// Does NOT re-validate individual entities — assumes they were validated on load.
        /// Focuses on cross-entity consistency.
        /// </summary>
        public ValidationReport ValidateCompleteness()
        {
            var report = new ValidationReport($"Context:{EntityKey}");

            // 1. Definition must be valid
            foreach (var r in Definition.Validate())
                report.Add(r);

            // 2. Must have at least one column
            if (!HasColumns)
                report.Add(ValidationResult.Fail(
                    "Columns",
                    $"Table '{EntityKey}' has no column definitions in SYS_SCHEMA_RULES.",
                    SystemConstants.ErrorCodes.MissingRequired));

            // 3. Must have exactly one PK column
            var pkCols = Columns.Where(c => c.IS_PK).ToList();
            if (pkCols.Count == 0)
                report.Add(ValidationResult.Warn(
                    "PrimaryKey",
                    $"Table '{EntityKey}' has no column with IS_PK=true. " +
                    $"MergeUpsert strategy will not work correctly.",
                    SystemConstants.ErrorCodes.MissingRequired));
            else if (pkCols.Count > 1)
                report.Add(ValidationResult.Warn(
                    "PrimaryKey",
                    $"Table '{EntityKey}' has {pkCols.Count} PK columns: " +
                    $"{string.Join(", ", pkCols.Select(c => c.ATTRIBUTE_KEY))}. " +
                    $"Composite PK is not yet supported — only the first will be used.",
                    SystemConstants.ErrorCodes.InvalidFormat));

            // 4. Each active source must have a matching mapping profile
            // Profile resolution: null/"DEFAULT" → ENTITY_KEY (same as MetadataOrchestrator)
            foreach (var src in Sources)
            {
                string resolvedProfile = src.PROFILE_KEY;
                if (string.IsNullOrWhiteSpace(resolvedProfile) ||
                    string.Equals(resolvedProfile, "DEFAULT", StringComparison.OrdinalIgnoreCase))
                    resolvedProfile = EntityKey;

                if (!Maps.ContainsKey(resolvedProfile))
                    report.Add(ValidationResult.Warn(
                        "Maps",
                        $"[ERR_REF] Source '{src.SOURCE_KEY}' has PROFILE_KEY='{src.PROFILE_KEY}' " +
                        $"(resolved to '{resolvedProfile}') " + $"but no matching mappings found in SYS_DATA_MAP. " +
                        $"DataIngestionService will skip this source at sync time. " +
                        $"Fix: add rows to SYS_DATA_MAP with PROFILE_KEY='{resolvedProfile}'.",
                        SystemConstants.ErrorCodes.MissingRequired));
            }

            // 4b. Each mapping must reference a column that exists in SYS_SCHEMA_RULES
            // This catches typos in TARGET_ATTRIBUTE_KEY before sync starts — not after.
            foreach (var profileMaps in Maps)
            {
                foreach (var map in profileMaps.Value)
                {
                    if (!ColumnByKey.ContainsKey(map.TARGET_ATTRIBUTE_KEY))
                    {
                        report.Add(ValidationResult.Warn(
                            "Maps",
                            $"[ERR_REF] Mapping in profile '{profileMaps.Key}' targets column " +
                            $"'{map.TARGET_ATTRIBUTE_KEY}' which is NOT defined in SYS_SCHEMA_RULES " +
                            $"for table '{EntityKey}'. " +
                            $"This mapping will be silently ignored during sync and its data will be lost. " +
                            $"Fix: correct the TARGET_ATTRIBUTE_KEY spelling in SYS_DATA_MAP, " +
                            $"or add the column to SYS_SCHEMA_RULES.",
                            SystemConstants.ErrorCodes.InvalidReference));
                    }
                }
            }

            // 5. CONVERSION tables must have all required semantic roles
            if (IsConversionTable)
            {
                var requiredRoles = new[]
                {
                    SemanticRole.CONV_SOURCE,
                    SemanticRole.CONV_TARGET,
                    SemanticRole.CONV_FACTOR
                };

                foreach (var role in requiredRoles)
                {
                    if (!ColumnByRole.ContainsKey(role))
                        report.Add(ValidationResult.Fail(
                            "SemanticRoles",
                            $"Conversion table '{EntityKey}' is missing a column " +
                            $"with SEMANTIC_ROLE='{role}'.",
                            SystemConstants.ErrorCodes.MissingRequired));
                }
            }

            // 6. COST tables should have a PRICE column
            if (IsCostRelated && !ColumnByRole.ContainsKey(SemanticRole.PRICE))
                report.Add(ValidationResult.Warn(
                    "SemanticRoles",
                    $"Cost table '{EntityKey}' has no column with SEMANTIC_ROLE=PRICE. " +
                    $"CostEngine may not be able to calculate costs for this table.",
                    SystemConstants.ErrorCodes.MissingRequired));

            // 7. LIBRARY tables must be able to key rows and (usually) resolve a file URL, or the
            //    data-driven menu / download breaks. Bindings are by MENU_* role, never by column name.
            if (Definition.ENTITY_TYPE == EntityType.LIBRARY || IsMenuSource)
            {
                if (!ColumnByRole.ContainsKey(SemanticRole.MENU_KEY) && PrimaryKeyColumn == null)
                    report.Add(ValidationResult.Fail(
                        "SemanticRoles",
                        $"Library '{EntityKey}' has no MENU_KEY column and no primary key. " +
                        $"Menu rows cannot be keyed or downloaded.",
                        SystemConstants.ErrorCodes.MissingRequired));

                if (!ColumnByRole.ContainsKey(SemanticRole.MENU_URL) &&
                    !ColumnByRole.ContainsKey(SemanticRole.MENU_DRIVE_URL))
                    report.Add(ValidationResult.Warn(
                        "SemanticRoles",
                        $"Library '{EntityKey}' has no MENU_URL or MENU_DRIVE_URL column. " +
                        $"Its menu items cannot open or download files.",
                        SystemConstants.ErrorCodes.MissingRequired));

                if (!ColumnByRole.ContainsKey(SemanticRole.MENU_LABEL))
                    report.Add(ValidationResult.Warn(
                        "SemanticRoles",
                        $"Library '{EntityKey}' has no MENU_LABEL column. " +
                        $"Button text will fall back to the file name, then the key.",
                        SystemConstants.ErrorCodes.MissingRequired));

                // Duplicate SINGULAR menu roles → only the first (by ORDINAL_POS) is used; flag the rest.
                // MENU_GROUP is intentionally excluded — it is the one repeatable role (one level each).
                var singularRoles = new[]
                {
                    SemanticRole.MENU_KEY, SemanticRole.MENU_LABEL, SemanticRole.MENU_URL,
                    SemanticRole.MENU_DRIVE_URL, SemanticRole.MENU_SCREENTIP, SemanticRole.MENU_SUPERTIP,
                    SemanticRole.MENU_ICON, SemanticRole.MENU_ACTION, SemanticRole.MENU_FORMAT,
                    SemanticRole.MENU_ORDER
                };
                foreach (var role in singularRoles)
                {
                    var cols = GetColumnsByRole(role).ToList();
                    if (cols.Count > 1)
                        report.Add(ValidationResult.Warn(
                            "SemanticRoles",
                            $"Library '{EntityKey}' has {cols.Count} columns tagged {role} " +
                            $"({string.Join(", ", cols.Select(c => c.ATTRIBUTE_KEY))}). " +
                            $"This is a singular role — only the first (by ORDINAL_POS) is used.",
                            SystemConstants.ErrorCodes.InvalidFormat));
                }
            }

            report.Complete();
            return report;
        }

        public override string ToString() =>
            $"[Context] {EntityKey} | " +
            $"Cols:{Columns.Count} | " +
            $"Sources:{Sources.Count} | " +
            $"Profiles:{Maps.Count}";
    }
}

/*
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 * USER GUIDE — TableMetadataContext
 * How every downstream service uses this object.
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 *
 * HOW IT IS BUILT:
 * ────────────────
 *   MetadataRegistry.GetContext("T_MATERIAL_PRICES")
 *     → reads Definition from SYS_DEFINITIONS
 *     → reads Columns  from SYS_SCHEMA_RULES   WHERE ENTITY_KEY = 'T_MATERIAL_PRICES'
 *     → reads Sources  from SYS_DATA_SOURCES   WHERE TARGET_ENTITY_KEY = 'T_MATERIAL_PRICES'
 *     → reads Maps     from SYS_DATA_MAP        WHERE PROFILE_KEY IN (sources profile keys)
 *     → reads Presets  referenced by any JSON bag
 *     → constructs TableMetadataContext once
 *     → caches it for all subsequent requests
 *
 * HOW EACH SERVICE USES IT:
 * ──────────────────────────
 *
 *  SqlBuilderService:
 *    context.PersistedColumns      → builds CREATE TABLE column list
 *    context.PrimaryKeyColumn      → sets PRIMARY KEY constraint
 *    context.Definition.PK_TYPE    → sets column data type
 *    context.Definition.STORAGE_STRATEGY → decides INSERT or UPSERT
 *
 *  DataIngestionService:
 *    context.Sources               → fetches each source URI
 *    context.GetMappings(profile)  → maps TSV headers to ATTRIBUTE_KEYs
 *    context.GetColumn(key)        → gets DATA_TYPE for SmartConverter
 *    context.Definition.STORAGE_STRATEGY → decides how to write to SQLite
 *
 *  CostEngine:
 *    context.GetColumnByRole(SemanticRole.PRICE)    → finds the price column
 *    context.GetColumnByRole(SemanticRole.QTY)      → finds the quantity column
 *    context.GetColumnByRole(SemanticRole.UNIT)     → finds the unit column
 *    context.GetColumnsByRole(SemanticRole.PRICE)   → when multiple prices exist
 *    context.IsConversionTable                       → routes to CurrencyConverter
 *
 *  DataMenuBuilder:
 *    context.Definition.EffectiveGroup  → places button in correct Ribbon group
 *    context.Definition.EffectiveOrder  → orders buttons within the group
 *    context.Definition.EffectiveIcon   → sets button icon
 *    context.ExportViews                → builds sub-menus when ExpandViews=true
 *    context.VisibleColumns        → builds column headers for Excel output
 *
 *  DynamicQueryService:
 *    context.EntityKey             → table name in SQLite query
 *    context.VisibleColumns        → SELECT column list
 *    context.PrimaryKeyColumn      → WHERE clause for single-record lookup
 *
 * FAST LOOKUP EXAMPLES:
 * ──────────────────────
 *
 *   // Get a column by name
 *   var priceCol = context.GetColumn("UNIT_PRICE");
 *
 *   // Get the price column by semantic role
 *   var priceCol = context.GetColumnByRole(SemanticRole.PRICE);
 *
 *   // Get all mappings for the KSA profile
 *   var maps = context.GetMappings("KSA_2025");
 *
 *   // Check completeness before sync
 *   var report = context.ValidateCompleteness();
 *   if (!report.IsValid) { ... }
 *
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 */