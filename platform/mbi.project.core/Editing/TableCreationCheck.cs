using System;

namespace mbi.platform.editing
{
    /// <summary>What stops a module's tables from being created (design 4.2.7, step 1); <see cref="None"/> when nothing does.</summary>
    public enum TableCreationBlock
    {
        /// <summary>Nothing stops the creation.</summary>
        None,

        /// <summary>The workbook is open in Protected View, so it cannot be edited.</summary>
        ProtectedView,

        /// <summary>The workbook is a legacy shared workbook, which cannot hold tables.</summary>
        SharedWorkbook,

        /// <summary>The workbook's structure is protected, so no sheet can be added.</summary>
        StructureProtected,

        /// <summary>A sheet or a defined name of the workbook already uses a name a table to create would take (<see cref="TableCreationPlan.SheetsTaken"/>, <see cref="TableCreationPlan.NamesTaken"/>).</summary>
        NamesTaken,

        /// <summary>The workbook is no longer open. Only the host's service gives it (<c>IWorkbookTableCreation</c>); <see cref="TableCreationCheck.Check"/> never does.</summary>
        WorkbookClosed,
    }

    /// <summary>The checks made before a module's tables are created (design 4.2.7, step 1).</summary>
    public static class TableCreationCheck
    {
        /// <summary>
        /// Gives the first thing that stops the creation, in design 4.2.7's order (the workbook is editable, its structure
        /// is not protected, then the names), so the window names one finding at a time; <see cref="TableCreationBlock.None"/>
        /// when nothing does, also when every table is already present. It reads nothing and writes nothing.
        /// </summary>
        /// <param name="protectedView">Whether the workbook is open in Protected View.</param>
        /// <param name="sharedWorkbook">Whether the workbook is a legacy shared workbook.</param>
        /// <param name="structureProtected">Whether the workbook's structure is protected.</param>
        /// <param name="plan">The plan of the module's tables in this workbook (<see cref="TableCreationPlanner.Plan"/>).</param>
        /// <exception cref="ArgumentNullException"><paramref name="plan"/> is null.</exception>
        public static TableCreationBlock Check(bool protectedView, bool sharedWorkbook, bool structureProtected,
                                               TableCreationPlan plan)
        {
            if (plan == null) throw new ArgumentNullException(nameof(plan));
            if (protectedView) return TableCreationBlock.ProtectedView;
            if (sharedWorkbook) return TableCreationBlock.SharedWorkbook;
            if (structureProtected) return TableCreationBlock.StructureProtected;
            if (!plan.CanCreate) return TableCreationBlock.NamesTaken;
            return TableCreationBlock.None;
        }
    }
}
