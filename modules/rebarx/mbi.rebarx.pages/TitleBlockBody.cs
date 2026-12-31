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

        internal static TablePart Part(TableSchema schema) =>
            new TablePart(schema)
                .WithCaption(RebarXPages.CaptionOf(schema.TableId))
                .WithAbout(RebarXTabs.HelpId)
                .WithWords(RebarXWords.Of(schema.TableId))
                .WithRefusalWords(KeyFaults.Refused)
                .WithFaultsInFindings();
    }
}
