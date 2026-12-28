using System;
using System.Linq;

namespace mbi.platform.projects
{
    /// <summary>
    /// Which row of one version of a table is which of another, where both can have changed: first those that are sure, then the rest by what they hold,
    /// between the rows that are sure around them. Two reads of one table are paired by all that a row holds, wherever it stands
    /// (<see cref="mbi.platform.editing.RowPairs"/>).
    /// </summary>
    internal sealed class AlignedRows
    {
        private readonly int[] _others;
        private readonly bool[] _isTaken;

        /// <param name="count">How many rows there are.</param>
        /// <param name="others">How many the other version has.</param>
        internal AlignedRows(int count, int others)
        {
            _others = Enumerable.Repeat(-1, count).ToArray();
            _isTaken = new bool[others];
        }

        /// <summary>By row, the other version's, or -1.</summary>
        internal int[] Others => _others;

        /// <summary>Whether a row of the other version has its pair.</summary>
        internal bool IsTaken(int other) => _isTaken[other];

        /// <summary>Makes two rows a pair, where neither has one and <paramref name="other"/> is a row.</summary>
        internal void Put(int row, int other)
        {
            if (other < 0 || _others[row] >= 0 || _isTaken[other]) return;
            _others[row] = other;
            _isTaken[other] = true;
        }

        /// <summary>Finds those that are left, each between the pairs above and below it.</summary>
        /// <param name="find">Gives the other version's row for one, after the second number and before the third, or -1.</param>
        internal void Between(Func<int, int, int, int> find)
        {
            var before = new int[_others.Length];
            for (int r = _others.Length - 1, next = _isTaken.Length; r >= 0; r--)
            {
                before[r] = next;
                if (_others[r] >= 0) next = _others[r];
            }
            for (int r = 0, last = -1; r < _others.Length; r++)
            {
                if (_others[r] < 0) Put(r, find(r, last, before[r]));
                if (_others[r] >= 0) last = _others[r];
            }
        }
    }
}
