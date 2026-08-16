namespace mbiXaddin.EmailIntegration.Constants
{
    /// <summary>
    /// SQLite schema names, default values, and reusable SQL fragments for the email vault.
    /// </summary>
    public static class DatabaseSchema
    {
        // Table names
        public const string IntelVaultTable = "IntelVault";
        public const string LegacyIntelVaultTable = "IntelVault_legacy";
        public const string RuntimeMetadataTable = "RuntimeMetadata";

        // Column names
        public const string IdColumn = "id";
        public const string MachineIdColumn = "machine_id";
        public const string VendorColumn = "vendor";
        public const string AppNameColumn = "app_name";
        public const string EngineColumn = "engine";
        public const string CategoryColumn = "category";
        public const string AnalysisDetailColumn = "analysis_detail";
        public const string ScopeColumn = "scope";
        public const string EmailColumn = "email";
        public const string SourcePathColumn = "source_path";
        public const string HitCountColumn = "hit_count";
        public const string ConfidenceScoreColumn = "confidence_score";
        public const string FirstDiscoveryColumn = "first_discovery";
        public const string LastDiscoveryColumn = "last_discovery";
        public const string KeyColumn = "key";
        public const string ValueColumn = "value";

        // Default values
        public const string DefaultVendor = "Unknown";
        public const string DefaultAppName = "Unknown";
        public const string DefaultEngine = "Unknown";
        public const string DefaultCategory = "General";
        public const string DefaultDetail = "Static Scan";
        public const string DefaultPath = "Not Captured";
        public const int DefaultConfidenceScore = 70;

        // Metadata keys
        public const string LastRunDateKey = "LastRunDate";
        public const string LastCompletedRunIdKey = "LastCompletedRunId";

        // Filter patterns
        public const string WhatsAppDomainFilter = "%@c.us%";

        // Reusable column lists
        public static readonly string[] AllVaultColumns =
        {
            MachineIdColumn, VendorColumn, AppNameColumn, EngineColumn, CategoryColumn,
            AnalysisDetailColumn, ScopeColumn, EmailColumn, SourcePathColumn,
            HitCountColumn, ConfidenceScoreColumn, FirstDiscoveryColumn, LastDiscoveryColumn
        };

        public static readonly string[] UniqueVaultColumns =
        {
            EmailColumn, AppNameColumn, EngineColumn, SourcePathColumn
        };
    }
}
