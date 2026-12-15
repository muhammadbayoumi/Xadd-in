namespace mbi.rebarx.ui.drawing
{
    /// <summary>
    /// The kinds of entity RebarX's scenes name (#231 issuecomment-7565739264): what each shape stands for, so that one
    /// selection finds a shape in every view.
    /// </summary>
    public static class PileEntities
    {
        /// <summary>A pile type, keyed by the type's mark.</summary>
        public const string Type = "type";

        /// <summary>A bar mark of the schedule, keyed by the mark.</summary>
        public const string Bar = "bar";
    }
}
