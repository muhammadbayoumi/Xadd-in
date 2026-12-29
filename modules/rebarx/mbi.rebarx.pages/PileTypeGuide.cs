using System.Collections.Generic;
using mbi.platform.drawing;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using mbi.window.pages;
using static mbi.rebarx.pages.GuideLines;

namespace mbi.rebarx.pages
{
    internal static class PileTypeGuide
    {
        internal static GuideSketch[] Of(GuideRow guide)
        {
            string mark = guide.Value(PileTables.Type);
            var section = new List<Primitive>
            {
                Circle(80, 75, 69, Strong), Circle(80, 75, 50, Dash),
                Line(11, 75, 149, 75, Light), Line(130, 75, 149, 75, Strong),
                Text(12, 158, guide.Name(PileTables.Diameter)),
                Text(155, 75, guide.Name(PileTables.Cover, 91))
            };
            if (!RebarXTables.IsLeftOut(PileTables.Types, PileTables.CslTubes))
            {
                foreach (int x in new[] { 52, 108 })
                    foreach (int y in new[] { 47, 103 }) section.Add(Circle(x, y, 5, Strong));
                section.Add(Line(113, 103, 143, 122, Light));
                section.Add(Text(145, 128, guide.Name(PileTables.CslTubes, 102)));
            }

            var elevation = new List<Primitive>
            {
                Block(12, 30, 76, 158, Strong), Block(23, 49, 65, 158, Dash),
                Text(104, 133, guide.Name(PileTables.PileCount)),
                Text(104, 96, guide.Name(PileTables.CageLength, 142)),
                Text(88, 15, guide.Name(PileTables.BottomCover))
            };
            Dimension(elevation, 91, 49, 158);
            Dimension(elevation, 91, 30, 49);
            return new[] { guide.Sketch("Section", section, mark), guide.Sketch("Elevation", elevation, mark) };
        }
    }
}
