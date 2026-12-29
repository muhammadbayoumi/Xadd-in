using System;

namespace mbi.platform.drawing
{
    /// <summary>
    /// A window on a <see cref="ModelDrawing"/> in a <see cref="SheetPage"/> (#2889): a rectangle on paper, the point of the
    /// drawing it centres on, and its turn. Several views can look at one drawing, on one page or on several, and the drawing
    /// is still written once. <see cref="LayoutPlan"/> says where the point stands in the model.
    /// </summary>
    public sealed class SheetView
    {
        /// <summary>Creates a view.</summary>
        /// <param name="drawing">The drawing the view looks at, at the drawing's own scale.</param>
        /// <param name="paper">The view's rectangle on the page, in millimetres from the paper's lower left corner, x right and y up.</param>
        /// <param name="centre">The point of the drawing's scene at the rectangle's centre, in metres as the scene gives them.</param>
        /// <param name="turn">How far the drawing is turned in the view, in radians anticlockwise: 0, until a writer draws a turned view.</param>
        /// <exception cref="ArgumentNullException"><paramref name="drawing"/> is null.</exception>
        /// <exception cref="ArgumentException">The rectangle is empty, or has no width or no height.</exception>
        /// <exception cref="ArgumentOutOfRangeException">A coordinate of the centre passes <see cref="Scene.MostCoordinate"/>, or the turn is not a finite number within <see cref="Scene.MostAngle"/> either way, or is not 0.</exception>
        public SheetView(ModelDrawing drawing, Bounds paper, Point2 centre, double turn = 0)
        {
            if (drawing == null) throw new ArgumentNullException(nameof(drawing));
            if (paper.IsEmpty || !(paper.Width > 0) || !(paper.Height > 0))
                throw new ArgumentException("A view is a rectangle with a width and a height.", nameof(paper));
            Centre = Require.Point(centre, nameof(centre));

            // The turn is kept in this type, since a road's plan is seen turned (#2769's study). It is refused until a
            // writer draws it: delete this check, and give LayoutPlan the turned window, when one does.
            if (Require.Angle(turn, nameof(turn)) != 0)
                throw new ArgumentOutOfRangeException(nameof(turn), turn,
                    "No writer draws a view turned " + turn + " radians. A view's turn is 0 until a writer draws it.");

            Drawing = drawing;
            Paper = paper;
            Turn = turn;
        }

        /// <summary>The drawing the view looks at, at the drawing's own scale.</summary>
        public ModelDrawing Drawing { get; }

        /// <summary>The view's rectangle on the page, in millimetres from the paper's lower left corner, x right and y up.</summary>
        public Bounds Paper { get; }

        /// <summary>The point of the drawing's scene at the rectangle's centre, in metres as the scene gives them.</summary>
        public Point2 Centre { get; }

        /// <summary>How far the drawing is turned in the view, in radians anticlockwise: 0, until a writer draws a turned view.</summary>
        public double Turn { get; }
    }
}
