using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;
using Xunit;

namespace Platform.Tests.Editing
{
    /// <summary>
    /// A store over <see cref="InMemoryTableStore"/> that refuses or throws on chosen calls, for the paths the in-memory
    /// store's own <c>FailNext</c> cannot reach: an insert refused after the batch's set was written, the second insert
    /// of a batch, a write refused after another was written, a throw.
    /// </summary>
    internal sealed class GateStore : ITableStore
    {
        public GateStore(InMemoryTableStore inner)
        {
            Inner = inner;
        }

        public InMemoryTableStore Inner { get; }

        /// <summary>Every insert is refused with this outcome while it is set.</summary>
        public WriteOutcome? FailInserts;

        /// <summary>When 0 or more: that many inserts are written, then the next one is refused with <see cref="FailWith"/>, once.</summary>
        public int InsertsBeforeFail = -1;

        /// <summary>
        /// When 0 or more: that many cell writes are written, then the next one is refused with <see cref="FailWith"/>, once:
        /// a batch written and the one queued behind it refused in the same retry.
        /// </summary>
        public int WritesBeforeFail = -1;

        public WriteOutcome FailWith = WriteOutcome.Busy;

        /// <summary>The next write, insert or delete throws.</summary>
        public bool ThrowNext;

        public ReadResult Read(TableSchema schema) => Inner.Read(schema);

        public WriteResult Write(TableSchema schema, IReadOnlyList<CellWrite> writes)
        {
            Throw();
            if (WritesBeforeFail == 0)
            {
                WritesBeforeFail = -1;
                return WriteResult.Fail(FailWith, "Write refused as asked (" + FailWith + ").");
            }
            if (WritesBeforeFail > 0) WritesBeforeFail--;
            return Inner.Write(schema, writes);
        }

        public WriteResult InsertRows(TableSchema schema, int position, IReadOnlyList<IReadOnlyDictionary<string, CellValue>> rows)
        {
            Throw();
            if (FailInserts.HasValue) return WriteResult.Fail(FailInserts.Value, "Insert refused as asked (" + FailInserts.Value + ").");
            if (InsertsBeforeFail == 0)
            {
                InsertsBeforeFail = -1;
                return WriteResult.Fail(FailWith, "Insert refused as asked (" + FailWith + ").");
            }
            if (InsertsBeforeFail > 0) InsertsBeforeFail--;
            return Inner.InsertRows(schema, position, rows);
        }

        public WriteResult DeleteRows(TableSchema schema, IReadOnlyList<RowRef> rows)
        {
            Throw();
            return Inner.DeleteRows(schema, rows);
        }

        private void Throw()
        {
            if (!ThrowNext) return;
            ThrowNext = false;
            throw new InvalidOperationException("The store threw as asked.");
        }
    }
}
