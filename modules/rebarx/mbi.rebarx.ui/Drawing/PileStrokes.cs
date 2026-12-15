using mbi.platform.drawing;

namespace mbi.rebarx.ui.drawing
{
    /// <summary>
    /// The strokes both of RebarX's views draw with, from the R2 drawing page (#350, template.html): the concrete's
    /// outline and the ring.
    /// </summary>
    internal static class PileStrokes
    {
        /// <summary>The concrete's outline: the page's .conc, 1 px wide.</summary>
        internal static readonly StrokeStyle Concrete = new StrokeStyle(PileRoles.Concrete, LineKind.Solid, 1, SizeUnit.Device);

        /// <summary>The rings, in a section and in the elevation: the page's .ringc and .ring, 1.6 px wide.</summary>
        internal static readonly StrokeStyle Ring = new StrokeStyle(PileRoles.Ring, LineKind.Solid, 1.6, SizeUnit.Device);
    }
}
