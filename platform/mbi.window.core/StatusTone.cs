namespace mbi.window.core
{
    /// <summary>
    /// How the window draws an item of the status line (#306, part 6c). This is the shell design's
    /// <c>StatusTone</c> (docs/stationx/design-shell.md 6.3), so SH-1a's adapter maps it one to one.
    /// </summary>
    public enum StatusTone
    {
        /// <summary>The item reports as the line's own text does, without a tone.</summary>
        Neutral,

        /// <summary>The item reports something the user may want to know.</summary>
        Info,

        /// <summary>The item reports something the user should look at, such as a count of issues.</summary>
        Warning,

        /// <summary>The item reports that something went wrong.</summary>
        Error,

        /// <summary>The item reports that something worked.</summary>
        Success,
    }
}
