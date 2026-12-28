using System;

namespace mbi.window.pages
{
    /// <summary>
    /// The numbers of a window's edits, one count for the whole window and given to each of its tables (#2101). The page numbers
    /// its edits upwards, and a page that starts anew counts on from the highest one that was received, answered or not. With a
    /// count for each table it could use the number of an edit that still waits in another one.
    /// </summary>
    public sealed class EditNumbers
    {
        /// <summary>The highest number received, or 0.</summary>
        public int Highest { get; private set; }

        /// <summary>The lowest row id received by any table, or zero before the first.</summary>
        public int LowestRow { get; private set; }

        /// <summary>Records a row named by the page, including a selection or draft.</summary>
        public void ReceiveRow(int row) => LowestRow = Math.Min(LowestRow, row);

        /// <summary>
        /// Goes below every id that the page can have given to a new row and not told yet, which are far fewer than these. Once it hears
        /// of the number given back the page goes on below it, so an id above it is from before that.
        /// </summary>
        internal int PassRows() => LowestRow -= 1000;

        /// <summary>Takes the number of an edit that has come in. Nothing of the edit is written before that.</summary>
        /// <exception cref="ArgumentOutOfRangeException">The number is not above the highest one.</exception>
        internal void Receive(int number)
        {
            if (number <= Highest) throw new ArgumentOutOfRangeException(nameof(number), number, "An edit's number is above " + Highest + ", the highest one received.");
            Highest = number;
        }
    }
}
