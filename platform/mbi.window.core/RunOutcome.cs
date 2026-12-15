namespace mbi.window.core
{
    /// <summary>
    /// How a run of background work ended, or that it has not yet: what D5 shows for each run the window
    /// holds (#456).
    /// </summary>
    public enum RunOutcome
    {
        /// <summary>The work is still running.</summary>
        Running,

        /// <summary>The work ran to completion.</summary>
        Done,

        /// <summary>The work faulted: it ended with an error.</summary>
        Failed,

        /// <summary>The work was cancelled: it stopped before it finished.</summary>
        Cancelled
    }
}
