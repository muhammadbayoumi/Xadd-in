using System;
using Xunit;

namespace Sync.Tests
{
    /// <summary>
    /// #865: an export keeps only the rows of the country chosen in Region, through the table's COUNTRY
    /// column, and says so when none is left. ExportEngine carries Office, so no test project compiles it;
    /// the wiring is asserted against its source text, as RequiredUpdateLockWiringGuardTests does.
    /// </summary>
    public class ExportRegionFilterGuardTests
    {
        private static string Engine()
            => SourceTextGuard.Dense(SourceTextGuard.ReadScrubbed("mbiXaddin", "Infrastructure", "Engines", "ExportEngine.cs"));

        private static void Has(string text, string expected, string where)
            => Assert.True(text.IndexOf(expected, StringComparison.Ordinal) >= 0,
                where + " no longer contains '" + expected + "'.");

        [Fact]
        public void The_engine_receives_the_shared_region()
        {
            string dense = Engine();
            Has(dense, "privatereadonlyExportRegion_region;", "ExportEngine");
            Has(dense, "MetadataOrchestratormetaOrchestrator,ExportRegionregion)", "ExportEngine's constructor");
        }

        [Fact]
        public void The_country_column_comes_from_the_role()
        {
            string body = SourceTextGuard.Body(Engine(), "privatestringRegionColumn(TableMetadataContextctx)");
            Has(body, "SemanticRole.COUNTRY", "RegionColumn");
            Has(body, "_region.FilterColumn(col?.ATTRIBUTE_KEY)", "RegionColumn");
        }

        [Fact]
        public void The_read_adds_the_region_clause_and_binds_the_code()
        {
            string body = SourceTextGuard.Body(Engine(),
                "privateUnifiedDataLoadFromSqlite(TableMetadataContextctx,ExportViewEntityview=null,ExportFilterQueryfilter=null)");
            Has(body, "ExportQuerySql.WithRegion(whereFilter,country)", "LoadFromSqlite");
            Has(body, "ExportQuerySql.RegionParameter", "LoadFromSqlite");
            Has(body, "_region.Key", "LoadFromSqlite");
        }

        [Fact]
        public void Every_store_read_passes_its_context()
        {
            string dense = Engine();
            Has(dense, "LoadFromSqlite(ctx,view)", "RenderToSheet");
            Has(dense, "LoadFromSqlite(ctx,view:null,filter:filter)", "RenderFilteredToSheet");
            Has(dense, "LoadFromSqlite(ctx)", "RenderToSheet(existing sheet)");
            Has(dense, "LoadFromSqlite(linkedCtx,linkedView)", "RenderLinkedEntities");
            Assert.True(dense.IndexOf("LoadFromSqlite(entityKey", StringComparison.Ordinal) < 0,
                "A store read passes an entity key again, so it skips the Region filter.");
            Assert.True(dense.IndexOf("LoadFromSqlite(link.EntityKey", StringComparison.Ordinal) < 0,
                "The linked read passes an entity key again, so it skips the Region filter.");
        }

        [Fact]
        public void No_rows_for_the_region_writes_the_owners_line()
        {
            string dense = Engine();
            string render = SourceTextGuard.Body(dense,
                "privatevoidRenderInternal(Worksheetsheet,TableMetadataContextctx,UnifiedDatadata,ExportViewEntityview=null,boolfromStore=false)");
            Has(render, "elseif(fromStore&&rowsWritten==0&&!data.ReadFailed&&RegionColumn(ctx)!=null)", "RenderInternal");

            string notice = SourceTextGuard.Body(dense, "privatevoidApplyNoRowsNotice(Worksheetsheet,stringentityKey,intcolCount)");
            Has(notice, "_region.NoRowsLine()", "ApplyNoRowsNotice");
            Has(notice, "WriteBannerLine(sheet,2,", "ApplyNoRowsNotice");
        }

        [Fact]
        public void A_failed_read_is_not_told_as_no_rows()
        {
            // #952 review SHOULD-1: a read that throws (a COUNTRY role on a missing column, a bad view
            // filter) must not show "No rows for <country>. Choose Global ...".
            string dense = Engine();
            string load = SourceTextGuard.Body(dense,
                "privateUnifiedDataLoadFromSqlite(TableMetadataContextctx,ExportViewEntityview=null,ExportFilterQueryfilter=null)");
            int c = load.IndexOf("catch(Exceptionex)", StringComparison.Ordinal);
            Assert.True(c >= 0, "LoadFromSqlite no longer catches its read error.");
            Assert.True(load.IndexOf("returnUnifiedData.Failed;", c, StringComparison.Ordinal) > c,
                "LoadFromSqlite's catch no longer returns UnifiedData.Failed, so a failed read reads as no rows.");
            Has(dense, "publicstaticUnifiedDataFailed=>newUnifiedData{ReadFailed=true};", "UnifiedData");
        }
    }
}
