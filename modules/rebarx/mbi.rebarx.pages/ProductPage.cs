using System.Linq;
using mbi.platform.editing;
using mbi.rebarx.core;
using mbi.rebarx.project;
using mbi.rebarx.ui;
using mbi.window.pages;

namespace mbi.rebarx.pages
{
    internal abstract class ProductPage
    {
        internal abstract string Id { get; }
        internal abstract bool Offered { get; }
        internal abstract PageData Body();
        internal abstract bool Follows(ModelChange change);
    }

    internal sealed class PileTypesPage : ProductPage
    {
        private readonly RebarXProject _work;
        private readonly RebarXResults _results;

        internal PileTypesPage(RebarXProject work)
        {
            _work = work;
            _results = new RebarXResults(work.Core);
        }

        internal override string Id => RebarXPages.PileTypesPage;
        internal override bool Offered => true;
        internal override PageData Body() => PileTypesBody.Of(_work.ReadOf, _results);
        internal override bool Follows(ModelChange change) =>
            RebarXTables.BbsTables.Any(table => change.Tables.Contains(table.TableId));
    }

    internal sealed class PilesPage : ProductPage
    {
        private readonly RebarXProject _work;

        internal PilesPage(RebarXProject work) => _work = work;

        internal override string Id => RebarXPages.PilesPage;
        internal override bool Offered => true;
        internal override PageData Body() => PilesBody.Of(_work.ReadOf);
        internal override bool Follows(ModelChange change) =>
            change.Tables.Contains(PileTables.Types) || change.Tables.Contains(PileTables.Caps);
    }
}
