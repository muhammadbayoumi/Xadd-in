using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.Linq;
using mbiXaddin.EmailIntegration.Diagnostics;

namespace mbiXaddin.EmailIntegration.Storage
{
    /// <summary>
    /// A single named schema change applied to the SQLite database. Migrations are applied
    /// exactly once and tracked in the <c>SchemaVersion</c> table.
    /// </summary>
    internal sealed class SqliteSchemaMigration
    {
        public SqliteSchemaMigration(string name, Action<SQLiteConnection> apply)
        {
            Name = name ?? throw new ArgumentNullException(nameof(name));
            Apply = apply ?? throw new ArgumentNullException(nameof(apply));
        }

        public string Name { get; }
        public Action<SQLiteConnection> Apply { get; }
    }
}
