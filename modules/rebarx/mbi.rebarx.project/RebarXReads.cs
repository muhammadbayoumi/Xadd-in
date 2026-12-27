using System;
using System.Collections.Generic;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.modules;
using mbi.rebarx.ui.results;

namespace mbi.rebarx.ui
{
    /// <summary>
    /// The one read of the core for each state of the tables, which the result columns, the drawings and an open project share (#1377 task 5:
    /// «one schedule per change», -7961871097).
    /// </summary>
    internal sealed class RebarXReads
    {
        private readonly IContentHasher _hasher;
        private readonly IModuleLog _log;
        private readonly Func<IReadOnlyDictionary<TableSchema, ReadResult>> _reads;
        // The reads the last read was made of, and what the core made of them (Current); both null before the first.
        private IReadOnlyDictionary<TableSchema, ReadResult> _readOf;
        private RebarXRead _read;

        /// <summary>Reads the tables <paramref name="reads"/> gives, again each time they change.</summary>
        /// <param name="hasher">The hasher the tables' snapshot is made with; with none, there is no read.</param>
        /// <param name="log">Where a failure of the core is written, or null.</param>
        /// <param name="reads">The tables as read now, asked each time; it gives null before a read.</param>
        /// <exception cref="ArgumentNullException"><paramref name="reads"/> is null.</exception>
        internal RebarXReads(IContentHasher hasher, IModuleLog log, Func<IReadOnlyDictionary<TableSchema, ReadResult>> reads)
        {
            _hasher = hasher;
            _log = log;
            _reads = reads ?? throw new ArgumentNullException(nameof(reads));
        }

        /// <summary>How a read is made of the tables: <see cref="RebarXRead.Of"/>, or, in a test, one that fails.</summary>
        internal Func<IReadOnlyDictionary<TableSchema, ReadResult>, IContentHasher, RebarXRead> Make { get; set; } = RebarXRead.Of;

        /// <summary>What the core makes of the tables as read now (<see cref="ReadOf"/>).</summary>
        internal RebarXRead Current => ReadOf(_reads());

        /// <summary>
        /// What the core makes of <paramref name="reads"/>, made once for each reads and shared: the result columns read it
        /// (<see cref="Current"/>), and so does the Drawing tab, so the core runs once for each change (#1377 task 5's «one
        /// schedule per change», -7961871097). Null for no reads, where a table was refused or there is no hasher
        /// (<see cref="RebarXRead.Of"/>), and where the core failed, which is logged once.
        /// </summary>
        internal RebarXRead ReadOf(IReadOnlyDictionary<TableSchema, ReadResult> reads)
        {
            if (reads == null) return null;
            if (ReferenceEquals(reads, _readOf)) return Told();
            _readOf = reads;
            _read = null;
            try
            {
                _read = Make(reads, _hasher);
            }
            catch (Exception ex)
            {
                // The type alone: a message may hold a cell's text or a path (as RebarXDrawingTab logs its own).
                _log?.Warning("RebarX could not work out the results (" + ex.GetType().Name + ").");
            }
            return Told();
        }

        /// <summary>The new row the user is typing (<see cref="RebarXRead.Typed"/>), asked for each read.</summary>
        internal Func<TypedRow> Typed { get; set; }

        /// <summary>Tells the read already made the row typed now.</summary>
        internal void Refresh() => Told();

        // The read, told the row typed now.
        private RebarXRead Told()
        {
            if (_read != null) _read.Typed = Typed?.Invoke();
            return _read;
        }
    }
}
