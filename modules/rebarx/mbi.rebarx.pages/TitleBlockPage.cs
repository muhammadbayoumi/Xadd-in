using mbi.platform.editing;
using mbi.rebarx.ui;
using mbi.window.pages;

namespace mbi.rebarx.pages
{
    internal sealed class TitleBlockPage : ProductPage
    {
        internal override string Id => RebarXPages.TitleBlockPage;
        internal override bool Offered => true;
        internal override PageData Body() => TitleBlockBody.Tables();
        internal override bool Follows(ModelChange change) => false;
    }
}
