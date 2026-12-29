using System;
using System.Drawing;

namespace mbi.platform.drawing
{
    /// <summary>Where a <see cref="ModelDrawing"/> stands in a CAD model (#2889).</summary>
    public enum DrawingPlacement
    {
        /// <summary>The plan gives it a place, apart from every other drawing it places: <see cref="LayoutPlan"/>.</summary>
        Placed,

        /// <summary>
        /// It stands at its own coordinates: a point of its scene is where the scene's <see cref="Scene.LocalOrigin"/> says,
        /// as survey coordinates are. The plan moves nothing to make room for it.
        /// </summary>
        OwnCoordinates,
    }

    /// <summary>
    /// A drawing written once in a CAD model, for every layout that shows it (#2889, the first part of #2769): a scene laid
    /// out for one scale, 1:<see cref="Ratio"/>, with a lasting id, so that a later export finds what it wrote. Its text and
    /// its marks are sized for that scale, so every <see cref="SheetView"/> of it looks at it at the same one: a drawing shown
    /// at two scales is two drawings. <see cref="LayoutPlan"/> says where it stands and how its sizes grow in the model.
    /// </summary>
    public sealed class ModelDrawing
    {
        /// <summary>Creates a drawing.</summary>
        /// <param name="id">The drawing's lasting id, once in a <see cref="SheetSet"/>.</param>
        /// <param name="scene">The scene, laid out for the scale.</param>
        /// <param name="ratio">The n of the scale 1:n, as <see cref="PaperTransform.AtRatio"/> takes it: over 0, at most <see cref="Scene.MostSize"/>, and such that a view draws at it.</param>
        /// <param name="placement">Whether the plan places the drawing, or it stands at its own coordinates.</param>
        /// <exception cref="ArgumentNullException"><paramref name="scene"/> is null.</exception>
        /// <exception cref="ArgumentException">The id is null, empty or white space.</exception>
        /// <exception cref="ArgumentOutOfRangeException">The ratio is not over 0, not finite, too large, or one no view draws at, or the placement is not one of <see cref="DrawingPlacement"/>'s.</exception>
        public ModelDrawing(string id, Scene scene, double ratio, DrawingPlacement placement)
        {
            Id = Require.Text(id, nameof(id));
            if (scene == null) throw new ArgumentNullException(nameof(scene));
            Ratio = Require.Size(ratio, nameof(ratio));
            Placement = Require.Defined(placement, nameof(placement));

            // The drawing as a viewport at its scale sees it, a device pixel one paper millimetre. It is built here, so a
            // scale no viewport could draw at is refused where the drawing is made.
            PaperView = new ViewTransform(1000 / Ratio, scene.VerticalExaggeration, new Point2(0, 0), new Size(0, 0),
                                          PaperTransform.MillimetresPerInch);
            Scene = scene;
        }

        /// <summary>The drawing's lasting id, once in a <see cref="SheetSet"/>, compared ordinal.</summary>
        public string Id { get; }

        /// <summary>The scene, laid out for the scale <see cref="Ratio"/>.</summary>
        public Scene Scene { get; }

        /// <summary>The n of the scale 1:n every view of the drawing looks at it at.</summary>
        public double Ratio { get; }

        /// <summary>Whether the plan places the drawing, or it stands at its own coordinates.</summary>
        public DrawingPlacement Placement { get; }

        /// <summary>
        /// The drawing as a viewport at its scale sees it on paper, a device pixel one millimetre: what a shape may draw
        /// past its bounds is read from it, in paper millimetres.
        /// </summary>
        internal ViewTransform PaperView { get; }
    }
}
