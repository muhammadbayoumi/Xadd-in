using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.modules;

namespace mbi.platform.hosting
{
    /// <summary>
    /// The workbooks the host holds, each under the key it minted for it (design 3.2.1, STATIONX-DESIGN.md:928-930: the key
    /// is the held <c>Workbook</c> reference, which reference equality identifies within one domain). A key is minted once
    /// per held object and never from a name or a path, so it stays the same through Save As, a rename and View &gt; New
    /// Window (the <see cref="WorkbookRef.Key"/> rule). Used on the UI thread only, so it takes no lock.
    /// </summary>
    /// <typeparam name="TBook">The host's workbook object.</typeparam>
    public sealed class WorkbookKeyTable<TBook> where TBook : class
    {
        private const string KeyPrefix = "wb-";

        private readonly List<Entry> _entries = new List<Entry>();

        /// <summary>How many workbooks are held.</summary>
        public int Count => _entries.Count;

        /// <summary>
        /// The reference for <paramref name="book"/>, with the name it shows now. A book already held keeps its key and
        /// <paramref name="added"/> is false, so the caller lets go of its own fetch; a new book is held under a new key.
        /// </summary>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public WorkbookRef RefFor(TBook book, string displayName, out bool added)
        {
            if (book == null) throw new ArgumentNullException(nameof(book));
            if (displayName == null) throw new ArgumentNullException(nameof(displayName));

            var entry = _entries.FirstOrDefault(e => ReferenceEquals(e.Book, book));
            added = entry == null;
            if (added)
            {
                entry = new Entry(KeyPrefix + Guid.NewGuid().ToString("N"), book);
                _entries.Add(entry);
            }

            return new WorkbookRef(entry.Key, displayName);
        }

        /// <summary>Finds the book held under <paramref name="key"/>, compared ordinally.</summary>
        public bool TryFind(string key, out TBook book)
        {
            var entry = _entries.FirstOrDefault(e => string.Equals(e.Key, key, StringComparison.Ordinal));
            book = entry?.Book;
            return entry != null;
        }

        /// <summary>Drops the books <paramref name="gone"/> says are gone, and gives them back for the caller to release.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="gone"/> is null.</exception>
        public IReadOnlyList<TBook> RemoveWhere(Func<TBook, bool> gone)
        {
            if (gone == null) throw new ArgumentNullException(nameof(gone));

            // Asking the program can bring a signal of it that changes the table: a copy is gone through, and each book is given back by the one who took it out.
            return _entries.ToList().Where(e => gone(e.Book)).ToList().Where(_entries.Remove).Select(e => e.Book).ToList();
        }

        /// <summary>Drops every book and gives them back for the caller to release: the host's shutdown.</summary>
        public IReadOnlyList<TBook> Clear()
        {
            var all = _entries.Select(e => e.Book).ToList();
            _entries.Clear();
            return all;
        }

        private sealed class Entry
        {
            public Entry(string key, TBook book)
            {
                Key = key;
                Book = book;
            }

            public string Key { get; }

            public TBook Book { get; }
        }
    }
}
