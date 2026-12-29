using System.Collections.Generic;
using mbi.platform.drawing;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using mbi.window.pages;
using static mbi.rebarx.pages.GuideLines;

namespace mbi.rebarx.pages
{
    internal static class PileCapGuide
    {
        internal static GuideSketch[] Of(GuideRow guide)
        {
            var shapes = new List<Primitive>
            {
                Block(17, 10, 45, 54, Light), Block(98, 10, 126, 54, Light),
                Block(4, 54, 139, 119, Strong), Text(10, 86, guide.Name(PileTables.Cap, 125)),
                Text(104, 137, guide.Name(PileTables.Thickness, 142))
            };
            Dimension(shapes, 151, 54, 119);
            return new[] { guide.Sketch("Section", shapes, guide.Value(PileTables.Cap), 150) };
        }
    }
}
