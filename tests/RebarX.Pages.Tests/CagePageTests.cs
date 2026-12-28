using System;
using mbi.rebarx.pages;
using RebarXPages = mbi.rebarx.ui.RebarXPages;
using Xunit;

namespace RebarX.Pages.Tests
{
    public sealed partial class RebarXProductPagesTests
    {
        [Fact]
        public void Cage_is_not_offered()
        {
            Open("12-three-types");
            var page = new CagePage();
            Assert.Equal(RebarXPages.CagePage, page.Id);
            Assert.False(page.Offered);
            Assert.False(page.Follows(null));
            Assert.Throws<NotSupportedException>(() => page.Body());
            Assert.Null(_pages.Content.Page(page.Id));
            Assert.Throws<ArgumentException>(() => _pages.Body(page.Id));
            Edit();
            Assert.DoesNotContain(page.Id, _events);
        }
    }
}
