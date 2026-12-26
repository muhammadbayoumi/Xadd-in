namespace mbi.platform.drawing
{
    /// <summary>
    /// One block of a sheet's right-hand column (#1263, #1106 T5a): its id, the small label printed at its top left, and
    /// its height in paper millimetres, or none for the one block that takes the height left over, as the key plan does.
    /// </summary>
    public sealed class SheetBlock
    {
        /// <summary>Creates a block of a fixed height.</summary>
        /// <param name="id">The block's id, unique in its stack.</param>
        /// <param name="label">The label printed at its top left; null, empty or white space means none, as the title block has none.</param>
        /// <param name="heightMm">The height in millimetres: over 0 and at most <see cref="Scene.MostSize"/>.</param>
        /// <exception cref="System.ArgumentException">The id is null, empty or white space.</exception>
        /// <exception cref="System.ArgumentOutOfRangeException">The height is not over 0, not finite or too large.</exception>
        public SheetBlock(string id, string label, double heightMm)
            : this(id, label, Require.Size(heightMm, nameof(heightMm)), false)
        {
        }

        private SheetBlock(string id, string label, double height, bool fills)
        {
            Id = Require.Text(id, nameof(id));
            Label = label;
            Height = height;
            Fills = fills;
        }

        /// <summary>Makes the block that takes the column's height left over by the others.</summary>
        /// <param name="id">The block's id, unique in its stack.</param>
        /// <param name="label">The label printed at its top left; null, empty or white space means none.</param>
        /// <exception cref="System.ArgumentException">The id is null, empty or white space.</exception>
        public static SheetBlock Filling(string id, string label) => new SheetBlock(id, label, double.NaN, true);

        /// <summary>The block's id.</summary>
        public string Id { get; }

        /// <summary>The label as given; it may be null, empty or white space.</summary>
        public string Label { get; }

        /// <summary>Whether the block has a label: <see cref="Label"/> is not null, empty or white space.</summary>
        public bool HasLabel => !string.IsNullOrWhiteSpace(Label);

        /// <summary>The height in millimetres; NaN for a filling block.</summary>
        public double Height { get; }

        /// <summary>Whether the block takes the height left over.</summary>
        public bool Fills { get; }
    }

    /// <summary>One row of a sheet's revision table (#1263): each field as given, and null, empty or white space draws nothing.</summary>
    public sealed class SheetRevision
    {
        /// <summary>Creates a revision.</summary>
        public SheetRevision(string rev, string date, string description, string by, string @checked, string approved)
        {
            Rev = rev;
            Date = date;
            Description = description;
            By = by;
            Checked = @checked;
            Approved = approved;
        }

        /// <summary>The revision's mark, such as "0" or "A".</summary>
        public string Rev { get; }

        /// <summary>The revision's date, as printed.</summary>
        public string Date { get; }

        /// <summary>What the revision changed.</summary>
        public string Description { get; }

        /// <summary>Who made it.</summary>
        public string By { get; }

        /// <summary>Who checked it.</summary>
        public string Checked { get; }

        /// <summary>Who approved it.</summary>
        public string Approved { get; }
    }
}
