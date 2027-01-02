using System.Linq;
using mbi.platform.editing;
using mbi.rebarx.project;
using mbi.rebarx.ui;
using mbi.window.pages;

namespace mbi.rebarx.pages
{
    internal sealed class SettingsPage : ProductPage
    {
        private readonly RebarXProject _work;

        internal SettingsPage(RebarXProject work) => _work = work;

        internal override string Id => RebarXPages.SettingsPage;
        internal override bool Offered => true;
        internal override bool Follows(ModelChange change) => change.Tables.Contains(RebarXTables.Settings.TableId);

        internal override PageData Body()
        {
            var schema = RebarXTables.Settings;
            var read = _work.ReadOf(schema);
            var table = new TablePart(schema).WithAbout(RebarXTabs.HelpId)
                .WithWords(RebarXWords.Of(schema.TableId))
                .WithNoRows(read.Found ? null : RebarXWords.Unread(schema, read))
                .WithFaultsInFindings();
            return new RecordBody(table, RebarXSettingsTopics.Of(_work.Read), "cover", RebarXTabs.IssuesId, onlyRecordTabs: true);
        }

        internal FactsBody Help(string header)
        {
            var fixedRow = RebarXSettings.Sections.SelectMany(s => s.Rows)
                .FirstOrDefault(r => r.IsFixed && r.Label == header);
            if (fixedRow != null)
                return new FactsBody("About · " + fixedRow.Label, new[] {
                    new FactSection(null, new[] { new Fact("Fixed value", fixedRow.FixedValue + " " + fixedRow.FixedUnit) }, card: true),
                    new FactSection("Summary", new[] { new Fact("Source", fixedRow.Source) })
                }, look: FactsLook.Words);

            var row = _work.ReadOf(RebarXTables.Settings).Snapshot?.Rows.FirstOrDefault();
            var setting = RebarXSettings.Sections.SelectMany(s => s.Rows)
                .FirstOrDefault(r => r.UnitHeader != null && r.UnitHeader == header);
            return RebarXSettingsHelp.Of(setting?.Header ?? header ?? "Cover",
                column => row?[column] ?? CellValue.Empty, _work.Read.Input);
        }
    }
}
