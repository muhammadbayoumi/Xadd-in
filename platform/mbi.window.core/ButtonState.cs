namespace mbi.window.core
{
    /// <summary>How the window draws the button in a place.</summary>
    public enum ButtonState
    {
        /// <summary>Drawn, and pressing it does its job.</summary>
        Active,

        /// <summary>
        /// Drawn in its place, but pressing it does nothing: its use is not decided yet, or its job cannot act now,
        /// as back cannot at the first page.
        /// </summary>
        Inactive,

        /// <summary>Not drawn: the product hid it, and may show it again.</summary>
        Hidden,

        /// <summary>Not drawn: the product left it out, and only another button can take its place.</summary>
        LeftOut,
    }
}
