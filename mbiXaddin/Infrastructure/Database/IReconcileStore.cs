using System.Collections.Generic;

namespace mbiXaddin.Infrastructure.Database
{
    /// <summary>
    /// The narrow slice of <see cref="LocalDbManager"/> that the reconciliation engine
    /// (<c>ReconciliationExecutor</c>) depends on: the destructive table/state operations plus the reads
    /// that drive them. Extracted as a role interface (ISP) so the security-critical gate wiring can be
    /// exercised against a recording in-memory double — proving which destructive ops fire under each
    /// ReconciliationGate — without the SQLite / Office host. LocalDbManager is the sole production
    /// implementation; every member here already exists on it with an identical signature.
    /// </summary>
    internal interface IReconcileStore
    {
        Dictionary<string, SyncStateRecord> GetAllSyncStates();
        List<string> GetTableNames();
        bool TableExists(string tableName);
        bool DropTable(string tableName);
        bool TruncateTable(string tableName);
        int DeleteRowsForSource(string tableName, string sourceKey);
        SyncStateRecord GetSyncState(string entityKey, string sourceKey = "*");
        void SetSyncState(SyncStateRecord state);
        void ClearSyncState(string entityKey);
        void DeleteSyncState(string entityKey, string sourceKey = "*");
    }
}
