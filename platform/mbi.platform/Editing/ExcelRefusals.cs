namespace mbi.platform.editing
{
    /// <summary>
    /// What a COM error raised by a table store's call to Excel means for the edit (design 3.6.4 step 5, SP-E2 #130
    /// -7759498052). Excel refuses an object-model call at once with an HRESULT that <c>MessageFilter.RetryRejectedCall</c>
    /// never sees, so the store catches it and maps it here.
    /// </summary>
    public static class ExcelRefusals
    {
        /// <summary>Excel's generic "exception occurred"; SP-E2 saw it for a write while a cell is being edited.</summary>
        public const int EditMode = unchecked((int)0x800A03EC);

        /// <summary>VBA_E_IGNORE: Excel is busy, calculating, or showing a modal dialog (SP-E2).</summary>
        public const int Suspended = unchecked((int)0x800AC472);

        /// <summary>RPC_E_CALL_REJECTED, the busy refusal of a marshalled call.</summary>
        public const int CallRejected = unchecked((int)0x80010001);

        /// <summary>RPC_E_SERVERCALL_RETRYLATER, the message filter's busy answer.</summary>
        public const int RetryLater = unchecked((int)0x8001010A);

        /// <summary>
        /// The outcome of a refused call. <see cref="EditMode"/> is also what a locked cell on a protected sheet is expected
        /// to give (unverified, <c>facts-excel.md</c> 3.6), so the store says whether a target cell is locked on a protected
        /// sheet and the two are told apart by that, not by the code. <c>Application.Ready</c> reads True in edit mode, so it
        /// tells nothing here (SP-E2). Excel also gives <see cref="EditMode"/> for a call that can never succeed (a text
        /// read as a bad formula), so the store rules those out before it writes, or the edit would wait for good.
        /// Any other code is <see cref="WriteOutcome.Failed"/>.
        /// </summary>
        public static WriteOutcome OutcomeOf(int hresult, bool lockedCell)
        {
            switch (hresult)
            {
                case EditMode:
                    return lockedCell ? WriteOutcome.Locked : WriteOutcome.Busy;
                case Suspended:
                case CallRejected:
                case RetryLater:
                    return WriteOutcome.Busy;
                default:
                    return WriteOutcome.Failed;
            }
        }
    }
}
