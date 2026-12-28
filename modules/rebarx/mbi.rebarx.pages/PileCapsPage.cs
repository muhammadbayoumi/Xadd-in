using mbi.platform.editing;
using mbi.rebarx.ui;
using mbi.window.pages;

namespace mbi.rebarx.pages
{
    internal sealed class PileCapsPage : ProductPage
    {
        internal override string Id => RebarXPages.PileCapsPage;
        internal override bool Offered => true;
        internal override PageData Body() => PileCapsBody.Table();
        internal override bool Follows(ModelChange change) => false;
    }
}
