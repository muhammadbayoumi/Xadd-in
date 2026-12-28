using System;
using mbi.platform.editing;
using mbi.rebarx.ui;
using mbi.window.pages;

namespace mbi.rebarx.pages
{
    internal sealed class PileCapsPage : ProductPage
    {
        internal override string Id => RebarXPages.PileCapsPage;
        internal override bool Offered => false;
        internal override PageData Body() => throw new NotSupportedException();
        internal override bool Follows(ModelChange change) => false;
    }
}
