using System.Linq;
using mbi.platform.editing;
using mbi.rebarx.core;
using mbi.rebarx.project;
using mbi.rebarx.ui;
using mbi.window.pages;

namespace mbi.rebarx.pages
{
    /// <summary>One page of RebarX in the web window (#2631). A page that comes later has its own file, and turns itself on there.</summary>
    internal abstract class ProductPage
    {
        /// <summary>The page's id in <see cref="RebarXPages"/>.</summary>
        internal abstract string Id { get; }

        /// <summary>Whether the window has the page. Nothing else is asked of one that it does not have.</summary>
        internal abstract bool Offered { get; }

        /// <summary>What the page shows, from the tables as read now.</summary>
        internal abstract PageData Body();

        /// <summary>Whether a change of the tables changes what <see cref="Body"/> gives.</summary>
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
