// TableCreationMap.cs: maps what ExcelTableCreation.Create returns onto the platform's TableCreationResult (#1220).
// COM-free, so Modules.Tests links it and proves it over every ExcelTableCreationStatus: the two enums cannot drift apart.

using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;
using mbi.platform.modules;

namespace mbiXaddin.PlatformBridge
{
    /// <summary>The one place an <see cref="ExcelTableCreationResult"/> becomes a <see cref="TableCreationResult"/>.</summary>
    internal static class TableCreationMap
    {
        /// <summary>The platform's result for <paramref name="result"/>, naming each table by its <see cref="TableSchema.DefaultName"/>, in the plan's order.</summary>
        public static TableCreationResult From(ExcelTableCreationResult result)
        {
            if (result == null) throw new ArgumentNullException(nameof(result));

            // The host's result always carries the plan it followed (ExcelTableCreationResult.Plan).
            TableCreationPlan plan = result.Plan;
            switch (result.Status)
            {
                case ExcelTableCreationStatus.Created:
                    return TableCreationResult.Created(Names(plan.ToCreate),
                                                       Names(plan.ToCreate.Where(s => plan.RowsFor(s).Count > 0)),
                                                       Names(plan.Present), Names(plan.RowsNotWritten), result.ChoiceListsLeftOut);
                case ExcelTableCreationStatus.Blocked:
                    bool byNames = result.Block == TableCreationBlock.NamesTaken;
                    return TableCreationResult.Blocked(result.Block, Names(plan.Present), Names(plan.RowsNotWritten),
                                                       byNames ? plan.SheetsTaken : null, byNames ? plan.NamesTaken : null);
                case ExcelTableCreationStatus.Failed:
                    return TableCreationResult.Failed(result.Error, result.SheetsLeft, Names(plan.Present), Names(plan.RowsNotWritten));
                default:
                    throw new ArgumentOutOfRangeException(nameof(result), result.Status, "Not a status TableCreationMap knows.");
            }
        }

        private static IEnumerable<string> Names(IEnumerable<TableSchema> schemas) => schemas.Select(s => s.DefaultName);
    }
}
