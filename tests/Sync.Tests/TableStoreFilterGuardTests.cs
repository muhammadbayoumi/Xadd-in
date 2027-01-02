using Xunit;

namespace Sync.Tests
{
    /// <summary>
    /// Holds which filter <c>ExcelTableStore</c> asks for before it changes rows (#3209). It takes Excel's own types, so no test project can compile it:
    /// <c>TableWriteMapTests</c> holds the rule, and this that the sheet's filters and the table's reach it, each in its place, before anything is written.
    /// Source-text assertions, scrubbed of comments and literals.
    /// </summary>
    public class TableStoreFilterGuardTests
    {
        private static string Store() => SourceTextGuard.Dense(SourceTextGuard.ReadScrubbed("mbiXaddin", "PlatformBridge", "ExcelTableStore.cs"));

        [Fact]
        public void A_change_of_rows_asks_for_the_filters_of_the_table_and_of_the_whole_sheet()
        {
            Assert.Contains("if(!TableWriteMap.TakesRows(plan,()=>ExcelTableBody.IsFiltered(listObject),()=>ExcelTableBody.HasFilterOn(worksheet)))returnTableWriteMap.RowsHidden(worksheet.Name);", Store());
        }

        [Fact]
        public void The_filters_are_asked_for_before_the_plan_is_carried_out()
        {
            string store = Store();
            int asked = store.IndexOf("WriteResulthidden=Hidden(worksheet,listObject,planned);if(hidden!=null)returnhidden;", System.StringComparison.Ordinal);
            int carriedOut = store.IndexOf("apply(worksheet,listObject,planned)", System.StringComparison.Ordinal);
            Assert.InRange(asked, 0, carriedOut);
        }
    }
}
