using System.Collections.Generic;

namespace mbi.platform.drawing.pdf
{
    /// <summary>
    /// The page a sheet's walk draws on (<see cref="SheetPdf.Draw"/>), in paper millimetres from the page's lower left corner,
    /// x right and y up, as <see cref="PdfContent"/> is. Every page is given the same paths, strokes, fills and lines of text.
    /// A page that has colours is given too what the shapes stand for (<see cref="Entity"/>) and the colour role of what is
    /// stroked and filled (<see cref="StrokeRole"/>, <see cref="FillRole"/>), and each line of text as it was typed. A
    /// scene drawn on its own (<see cref="SheetPdf.DrawScene"/>) also marks each label and marker that keeps its size on the screen.
    /// </summary>
    public interface IPaperPage
    {
        /// <summary>Saves the graphics state, the colour roles in it, until the matching <see cref="Restore"/>.</summary>
        void Save();

        /// <summary>Restores the graphics state the last <see cref="Save"/> has not given back yet, its colour roles too.</summary>
        void Restore();

        /// <summary>
        /// Adds a closed rectangle as a subpath: its lower left corner at (<paramref name="x"/>, <paramref name="y"/>),
        /// <paramref name="width"/> by <paramref name="height"/> millimetres.
        /// </summary>
        void Rectangle(double x, double y, double width, double height);

        /// <summary>
        /// Cuts drawing to the current path's inside by the even-odd rule, until the next <see cref="Restore"/>, and ends the
        /// path without painting it.
        /// </summary>
        void ClipEvenOdd();

        /// <summary>Starts a subpath at the point (<paramref name="x"/>, <paramref name="y"/>).</summary>
        void MoveTo(double x, double y);

        /// <summary>Adds a straight segment from the current point to (<paramref name="x"/>, <paramref name="y"/>).</summary>
        void LineTo(double x, double y);

        /// <summary>
        /// Adds a cubic Bezier segment from the current point to (<paramref name="x3"/>, <paramref name="y3"/>): it leaves
        /// towards (<paramref name="x1"/>, <paramref name="y1"/>) and arrives from (<paramref name="x2"/>, <paramref name="y2"/>).
        /// </summary>
        void CurveTo(double x1, double y1, double x2, double y2, double x3, double y3);

        /// <summary>Closes the current subpath with a straight segment back to where it started.</summary>
        void ClosePath();

        /// <summary>Strokes the current path, then ends it.</summary>
        void Stroke();

        /// <summary>Fills the current path by the nonzero winding rule, then ends it.</summary>
        void Fill();

        /// <summary>Fills the current path by the even-odd rule, so that a loop inside another stays a hole, then ends it.</summary>
        void FillEvenOdd();

        /// <summary>Sets the width of the lines stroked from now on, in millimetres.</summary>
        void LineWidth(double mm);

        /// <summary>
        /// Sets the dash pattern of the lines stroked from now on: the lengths in <paramref name="mm"/> of its dashes and
        /// gaps, in turn, and the distance <paramref name="phase"/> into the pattern at which a line starts.
        /// </summary>
        void Dash(IReadOnlyList<double> mm, double phase);

        /// <summary>Sets a solid line from now on: no dash.</summary>
        void SolidLine();

        /// <summary>
        /// Sets square ends, at the ends themselves, on the lines stroked from now on and on each dash of a dashed one: butt caps.
        /// </summary>
        void ButtCaps();

        /// <summary>Sets round ends on the lines stroked from now on.</summary>
        void RoundCaps();

        /// <summary>Sets the gray level of the lines stroked from now on: 0 is black and 1 white.</summary>
        void StrokeGray(double level);

        /// <summary>Sets the gray level of the paths filled and the text written from now on: 0 is black and 1 white.</summary>
        void FillGray(double level);

        /// <summary>
        /// Sets how opaque the paths and text filled from now on are, from 0, clear, to 1, opaque, until the next
        /// <see cref="Restore"/> or call.
        /// </summary>
        void FillAlpha(double alpha);

        /// <summary>
        /// Writes one line of text <paramref name="sizeMm"/> millimetres high, its baseline starting at
        /// (<paramref name="x"/>, <paramref name="y"/>) and turned <paramref name="angle"/> radians anticlockwise.
        /// <paramref name="width"/> is how long the line is along its baseline, in millimetres, as the walk laid it out.
        /// <paramref name="line"/> is the line in display order with its Arabic letters shaped (<see cref="VisualText.Of"/>),
        /// for a page that lays glyphs left to right. <paramref name="typed"/> is the same line as it was typed, for a page
        /// that orders and shapes text itself.
        /// </summary>
        void ShowText(double x, double y, double sizeMm, double angle, double width, string line, string typed);

        /// <summary>Names what the shapes drawn from now on stand for; it is empty where they are drawing only.</summary>
        void Entity(EntityRef entity);

        /// <summary>Sets the colour role of what is stroked from now on.</summary>
        void StrokeRole(string role);

        /// <summary>Sets the colour role of what is filled and written from now on; a null role is the paper's own colour, a halo's.</summary>
        void FillRole(string role);

        /// <summary>
        /// Starts what keeps its size on the screen while the drawing is zoomed, a label with its halo and all its lines or a
        /// marker, with its anchor at (<paramref name="x"/>, <paramref name="y"/>), until <see cref="EndFixedSize"/>. The two
        /// come in pairs, never one inside another, for a scene drawn on its own and never for a sheet. They change no
        /// graphics state.
        /// </summary>
        void StartFixedSize(double x, double y);

        /// <summary>Ends what <see cref="StartFixedSize"/> started.</summary>
        void EndFixedSize();

        /// <summary>
        /// Says which layer the shapes drawn from now on are in, by its <see cref="Layer.HitPriority"/>, so that a press on the
        /// page finds what <see cref="HitTesting.Pick"/> finds. For a scene drawn on its own and never for a sheet.
        /// </summary>
        void HitPriority(int priority);
    }

    // Only a scene on screen can use a shorter label. Printed pages need no second form.
    internal interface IScenePage : IPaperPage
    {
        void StartFixedSize(double x, double y, string shortText);
    }
}
