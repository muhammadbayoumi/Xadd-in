/* ========================================================================================================
 * FILE: MetadataFetch.cs
 * NAMESPACE: mbiXaddin.Infrastructure.Services
 * --------------------------------------------------------------------------------------------------------
 * The result/error value types for the metadata TSV fetch, extracted from MetadataOrchestrator (god-class
 * decomposition #10). Pure DTOs shared by the orchestrator's fetch phase and TsvParser:
 *
 *   • FetchResult<T>         — the outcome of fetching+parsing one sheet: the valid rows, per-row errors,
 *                              and a transport/degenerate FailReason (distinguishing "never received" from
 *                              "received but some rows were bad").
 *   • FetchRowError          — one bad row (index + message + raw value).
 *   • MetadataFetchException — thrown when a registry-critical sheet failed to fetch or came back
 *                              degenerate; SyncManager catches it and falls back to the SQLite cache.
 * ======================================================================================================== */

using System;
using System.Collections.Generic;

namespace mbiXaddin.Infrastructure.Services
{
    /// <summary>
    /// Thrown when the metadata generation cannot be trusted: a registry-critical sheet failed to
    /// fetch (transport) or came back degenerate (zero valid rows over a non-empty cache). The
    /// message carries the REAL causes — never a data-shaped guess like the old
    /// "SYS_DEFINITIONS is empty". SyncManager catches it and falls back to the SQLite cache.
    /// </summary>
    public sealed class MetadataFetchException : Exception
    {
        public MetadataFetchException(IEnumerable<string> failures)
            : base("Metadata fetch incomplete: " + string.Join(" | ", failures))
        {
        }
    }

    public sealed class FetchResult<T>
    {
        public List<T> Valid { get; } = new List<T>();
        public List<FetchRowError> Errors { get; } = new List<FetchRowError>();
        public string FailReason { get; private set; }

        public bool HasData => Valid.Count > 0;

        // The sheet row each parsed row came from, by reference: filters that remove rows from Valid in place
        // (the Critical-row rule, ConfigKeyRepeats) leave the rest findable.
        private readonly Dictionary<T, int> _sheetRows = new Dictionary<T, int>(SameObject.Instance);

        /// <summary>Adds a parsed row with the sheet row it came from (the header is row 1).</summary>
        internal void AddParsed(T row, int sheetRow)
        {
            Valid.Add(row);
            if (row != null) _sheetRows[row] = sheetRow;
        }

        /// <summary>The sheet row <paramref name="row"/> was parsed from; 0 when it was not parsed (a cached row).</summary>
        public int SheetRowOf(T row) => row != null && _sheetRows.TryGetValue(row, out var r) ? r : 0;

        private sealed class SameObject : IEqualityComparer<T>
        {
            public static readonly SameObject Instance = new SameObject();
            public bool Equals(T x, T y) => ReferenceEquals(x, y);
            public int GetHashCode(T obj) => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(obj);
        }

        /// <summary>Transport/degenerate failure — the sheet was never actually received.</summary>
        public bool FetchFailed => !string.IsNullOrEmpty(FailReason);

        public static FetchResult<T> FromCache(List<T> items)
        {
            var r = new FetchResult<T>();
            if (items != null) r.Valid.AddRange(items);
            return r;
        }

        public static FetchResult<T> Empty(string reason = null)
            => new FetchResult<T> { FailReason = reason };
    }

    public sealed class FetchRowError
    {
        /// <summary>The sheet row, counted from 1; the header is row 1 (a header finding carries 1).</summary>
        public int RowIndex { get; set; }

        /// <summary>The finding's code from FindingCodes; the Message already ends with it.</summary>
        public string Code { get; set; }

        public string Message { get; set; }
        public string RawValue { get; set; }
    }
}
