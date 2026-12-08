using System;
using System.Collections.Generic;

namespace mbi.window.core
{
    /// <summary>
    /// The pages the user visited, behind the window's back and forward buttons: part A1, whose role the owner
    /// approved on 2026-12-08 (muhammadbayoumi/oxygen#5, issuecomment-7508587188). It works as a browser's history
    /// does:
    /// <list type="bullet">
    /// <item><description>visiting a page makes it the current one, and visiting the current page again changes nothing;</description></item>
    /// <item><description>back returns to the page visited before, and forward undoes a back;</description></item>
    /// <item><description>a visit after going back drops the pages that were ahead;</description></item>
    /// <item><description>a page that goes away, such as one whose module was switched off, leaves the history (<see cref="Remove"/>).</description></item>
    /// </list>
    /// A page is known by its id, text the window does not read: each product chooses its ids, and they are
    /// compared exactly (ordinal). Every visit is kept, since one entry is a short string. Not thread-safe: the
    /// window uses it on its UI thread.
    /// </summary>
    public sealed class NavigationHistory
    {
        private readonly List<string> _pages = new List<string>();
        private int _current = -1;

        /// <summary>The page shown now, or null before the first visit and after the last page has gone.</summary>
        public string Current
        {
            get { return _current < 0 ? null : _pages[_current]; }
        }

        /// <summary>Whether a page was visited before the current one. The back button is inactive without it.</summary>
        public bool CanGoBack
        {
            get { return _current > 0; }
        }

        /// <summary>Whether back was used and not yet undone. The forward button is inactive without it.</summary>
        public bool CanGoForward
        {
            get { return _current >= 0 && _current < _pages.Count - 1; }
        }

        /// <summary>
        /// Makes <paramref name="page"/> the current page, dropping any pages that were ahead of the current one.
        /// Visiting the current page again changes nothing.
        /// </summary>
        /// <returns>Whether the current page changed.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="page"/> is null.</exception>
        /// <exception cref="ArgumentException"><paramref name="page"/> is empty or only white space.</exception>
        public bool Visit(string page)
        {
            Require(page);
            if (_current >= 0 && Same(_pages[_current], page))
                return false;

            int ahead = _pages.Count - (_current + 1);
            if (ahead > 0)
                _pages.RemoveRange(_current + 1, ahead);
            _pages.Add(page);
            _current = _pages.Count - 1;
            return true;
        }

        /// <summary>Returns to the page visited before the current one, if there is one.</summary>
        /// <returns>Whether it moved.</returns>
        public bool Back()
        {
            if (!CanGoBack)
                return false;
            _current--;
            return true;
        }

        /// <summary>Undoes a back, if one was not yet undone.</summary>
        /// <returns>Whether it moved.</returns>
        public bool Forward()
        {
            if (!CanGoForward)
                return false;
            _current++;
            return true;
        }

        /// <summary>
        /// Takes a page that went away out of the history, so neither button leads to it. Every entry of it goes,
        /// and entries of one page that end up side by side merge into one. The current page stays if it remains.
        /// Otherwise the nearest page before it becomes current, then the nearest page after it, then none.
        /// </summary>
        /// <returns>Whether the current page changed, so the window shows the new <see cref="Current"/>.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="page"/> is null.</exception>
        /// <exception cref="ArgumentException"><paramref name="page"/> is empty or only white space.</exception>
        public bool Remove(string page)
        {
            Require(page);
            if (!_pages.Exists(p => Same(p, page)))
                return false;

            string before = Current;
            var kept = new List<string>(_pages.Count);
            int current = -1;
            for (int i = 0; i < _pages.Count; i++)
            {
                string entry = _pages[i];
                if (Same(entry, page))
                    continue;
                if (kept.Count == 0 || !Same(kept[kept.Count - 1], entry))
                    kept.Add(entry);
                // An entry at or before the old current one: the last of them that survives is where the user was.
                if (i <= _current)
                    current = kept.Count - 1;
            }
            if (current < 0 && kept.Count > 0)
                current = 0;

            _pages.Clear();
            _pages.AddRange(kept);
            _current = current;
            return !Same(before, Current);
        }

        private static bool Same(string a, string b)
        {
            return string.Equals(a, b, StringComparison.Ordinal);
        }

        private static void Require(string page)
        {
            if (page == null)
                throw new ArgumentNullException(nameof(page));
            if (string.IsNullOrWhiteSpace(page))
                throw new ArgumentException("A page needs an id that is not empty.", nameof(page));
        }
    }
}
