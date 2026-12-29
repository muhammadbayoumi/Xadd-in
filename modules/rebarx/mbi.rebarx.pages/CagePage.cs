using System;
using System.Globalization;
using System.Linq;
using mbi.platform.editing;
using mbi.platform.modules;
using mbi.rebarx.project;
using mbi.rebarx.ui;
using mbi.rebarx.ui.results;
using mbi.window.pages;

namespace mbi.rebarx.pages
{
    internal sealed class CagePage : ProductPage
    {
        private readonly RebarXProject _work;
        private readonly RebarXResults _results;
        private readonly CageTypeRow _row;
        private readonly Action<string> _choose;

        internal CagePage(RebarXProject work, IModuleLog log, Action<string> choose)
        {
            _work = work;
            _results = new RebarXResults(work.Core);
            Zones = new CageZones(work.ReadOf);
            Zones.KeepCageType();
            _row = new CageTypeRow(Zones, work.ReadOf, work.Core, log);
            _choose = choose;
        }

        internal CageZones Zones { get; }
        internal override string Id => RebarXPages.CagePage;
        internal override bool Offered => true;
        internal override PageData Body() =>
            CageBody.Of(_work.ReadOf, _results, Zones, () => NumberFormatInfo.CurrentInfo, _row.Of(NumberFormatInfo.CurrentInfo, _choose));

        internal override bool Follows(ModelChange change) =>
            RebarXTables.BbsTables.Any(table => change.Tables.Contains(table.TableId));
    }
}
