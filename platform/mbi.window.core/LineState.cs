namespace mbi.window.core
{
    /// <summary>
    /// The state the status line shows at its start, E1 (#306, part 6c): whether nothing runs, the open page reads
    /// its data, work the user started runs, or the window waits for the host. The core never names the host
    /// program: the state is "waiting for the host".
    /// </summary>
    public enum LineState
    {
        /// <summary>Nothing runs and nothing waits.</summary>
        Ready,

        /// <summary>The open page reads its data.</summary>
        Loading,

        /// <summary>Work the user started runs; D5 shows it.</summary>
        Running,

        /// <summary>
        /// The host cannot take a call now, so the window waits and offers Retry (E1.1) beside this state.
        /// </summary>
        WaitingForHost,
    }
}
