// ExcelTableCreationResult.cs: what ExcelTableCreation.Create returns (P2b; #1220). COM-free, so Modules.Tests links it with
// TableCreationMap.cs and proves the map over every status. Moved here from ExcelTableCreation.cs unchanged.

using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;

namespace mbiXaddin.PlatformBridge
{
    /// <summary>How creating a module's tables ended (design 4.2.7).</summary>
    internal enum ExcelTableCreationStatus
    {
        /// <summary>Every table to create was created, or none was missing.</summary>
        Created,

        /// <summary>A check stopped the creation before anything was written.</summary>
        Blocked,

        /// <summary>A step failed after writing began; the sheets this run created were deleted, as far as Excel allowed.</summary>
        Failed,
    }

    /// <summary>What creating a module's tables did (design 4.2.7).</summary>
    internal sealed class ExcelTableCreationResult
    {
        /// <summary>Stores a run's outcome; a null list is stored as an empty one.</summary>
        public ExcelTableCreationResult(ExcelTableCreationStatus status, TableCreationBlock block, TableCreationPlan plan,
                                        IReadOnlyList<string> createdSheets, Exception error, IReadOnlyList<string> sheetsLeft,
                                        IReadOnlyList<string> choiceListsLeftOut)
        {
            Status = status;
            Block = block;
            Plan = plan;
            CreatedSheets = Copy(createdSheets);
            Error = error;
            SheetsLeft = Copy(sheetsLeft);
            ChoiceListsLeftOut = Copy(choiceListsLeftOut);
        }

        /// <summary>How the run ended.</summary>
        public ExcelTableCreationStatus Status { get; }

        /// <summary>What stopped the creation when <see cref="Status"/> is <see cref="ExcelTableCreationStatus.Blocked"/>; otherwise <see cref="TableCreationBlock.None"/>.</summary>
        public TableCreationBlock Block { get; }

        /// <summary>
        /// The plan the run followed, always set: its <see cref="TableCreationPlan.SheetsTaken"/> and
        /// <see cref="TableCreationPlan.NamesTaken"/> say which names are in the way, and its
        /// <see cref="TableCreationPlan.ToCreate"/> and <see cref="TableCreationPlan.Present"/> what was missing and what was there.
        /// </summary>
        public TableCreationPlan Plan { get; }

        /// <summary>When <see cref="Status"/> is <see cref="ExcelTableCreationStatus.Created"/>, the sheets created, in the order created (empty when nothing was missing); otherwise empty.</summary>
        public IReadOnlyList<string> CreatedSheets { get; }

        /// <summary>The exception that stopped the run when <see cref="Status"/> is <see cref="ExcelTableCreationStatus.Failed"/>; otherwise <c>null</c>.</summary>
        public Exception Error { get; }

        /// <summary>When <see cref="Status"/> is <see cref="ExcelTableCreationStatus.Failed"/>, the sheets this run created that could not be deleted, in the order tried; otherwise empty.</summary>
        public IReadOnlyList<string> SheetsLeft { get; }

        /// <summary>
        /// When <see cref="Status"/> is <see cref="ExcelTableCreationStatus.Created"/>, each created column that has choices
        /// but got no in-cell list (<see cref="ColumnDraft.ChoiceListLeftOut"/>), as <c>Table[Header]</c>, in the order
        /// created; otherwise empty. The window reports them, so that a list left out is never silent.
        /// </summary>
        public IReadOnlyList<string> ChoiceListsLeftOut { get; }

        /// <summary>
        /// <see cref="Error"/> as the log writes it, or <c>null</c> when there is none: the type, then for an
        /// <see cref="InvalidOperationException"/> itself (not a type derived from it) its message, since ExcelTableSheet
        /// and the renderer throw it with a sheet or table name and never a path. Any other exception, a COM one
        /// above all, is its type alone, since its message may hold the workbook's path.
        /// </summary>
        public string ErrorForLog =>
            Error == null ? null
            : Error.GetType() == typeof(InvalidOperationException) ? Error.GetType().Name + ": " + Error.Message
            : Error.GetType().Name;

        private static IReadOnlyList<string> Copy(IReadOnlyList<string> list) =>
            (list ?? new string[0]).ToList().AsReadOnly();
    }
}
