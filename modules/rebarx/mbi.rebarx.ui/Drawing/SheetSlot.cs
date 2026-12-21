using System;
using mbi.platform.drawing;

namespace mbi.rebarx.ui.drawing
{
    /// <summary>
    /// A reserved place on a sheet: its id and its box on paper, which a later part fills (#1313). A slot is known to the
    /// sheet's composition, which keeps every viewport out of it, and nothing of it is printed.
    /// </summary>
    public sealed class SheetSlot
    {
        /// <summary>Creates a slot.</summary>
        /// <param name="id">The slot's id, once on its sheet.</param>
        /// <param name="paper">Its box on paper, in millimetres from the sheet's lower left corner, x right and y up.</param>
        /// <exception cref="ArgumentException">The id is null, empty or white space, or the box has no width or no height.</exception>
        public SheetSlot(string id, Bounds paper)
        {
            if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException("A slot's id is not blank.", nameof(id));
            if (paper.IsEmpty || !(paper.Width > 0) || !(paper.Height > 0))
                throw new ArgumentException("A slot is a box with a width and a height.", nameof(paper));
            Id = id;
            Paper = paper;
        }

        /// <summary>The slot's id, once on its sheet.</summary>
        public string Id { get; }

        /// <summary>Its box on paper, in millimetres from the sheet's lower left corner, x right and y up.</summary>
        public Bounds Paper { get; }
    }
}
