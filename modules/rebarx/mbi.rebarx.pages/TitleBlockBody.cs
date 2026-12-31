using System.Linq;
using mbi.platform.editing;
using mbi.rebarx.ui;
using mbi.rebarx.ui.results;
using mbi.window.pages;

namespace mbi.rebarx.pages
{
    internal static class TitleBlockBody
    {
        internal static TablesBody Tables() =>
            new TablesBody(RebarXPages.Of(RebarXPages.TitleBlockPage).Tables.Select(t => Part(t.Schema)).ToArray());

        // Add starts blank. Copying the previous revision would put a false statement on the drawing.
        internal static TablePart Part(TableSchema schema, string whyNoRows = null) =>
            new TablePart(schema)
                .WithCaption(RebarXPages.CaptionOf(schema.TableId))
                .WithAbout(RebarXTabs.HelpId)
                .WithNoRows(whyNoRows)
                .WithWords(RebarXWords.Of(schema.TableId))
                .WithRefusalWords(KeyFaults.Refused)
                .WithFaultsInFindings();
    }
}
