using System;
using System.Collections.Generic;
using mbiXaddin.Core.Entities;
using mbiXaddin.Core.Licensing;
using mbiXaddin.Core.Models;

namespace mbiXaddin.Infrastructure.Services
{
    /// <summary>
    /// The in-memory registry of resolved <see cref="TableMetadataContext"/>s — the single source of
    /// truth handed to every downstream service after a metadata sync. Extracted to its own file (out of
    /// MetadataOrchestrator.cs) so consumers and tests can reference the contract without compiling the
    /// concrete orchestrator and its whole dependency graph. MetadataRegistry is the production impl.
    /// </summary>
    public interface IMetadataRegistry
    {
        void Register(TableMetadataContext context);
        void RegisterRange(IEnumerable<TableMetadataContext> contexts);
        void Clear();
        TableMetadataContext Get(string entityKey);
        bool Contains(string entityKey);
        IReadOnlyList<TableMetadataContext> GetAll();
        IReadOnlyList<TableMetadataContext> GetVisible(LicenseTier userTier);
        IReadOnlyList<TableMetadataContext> GetByType(EntityType type);
        IReadOnlyList<TableMetadataContext> GetByGroup(string group);
        IReadOnlyList<TableMetadataContext> GetByDomain(BusinessDomain domain);
        IReadOnlyList<TableMetadataContext> GetConversionTables();
        IReadOnlyList<TableMetadataContext> GetCostTables();
        IReadOnlyList<string> GetAllKeys();
        int Count { get; }
        string GetDiagnostics();
        event Action OnRegistryRebuilt;
        void Dispose();
    }
}
