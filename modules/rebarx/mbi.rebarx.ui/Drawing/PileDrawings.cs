using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using mbi.platform.drawing;
using mbi.rebarx.core;

namespace mbi.rebarx.ui.drawing
{
    /// <summary>Why the project's drawings leave a pile type out (#310 -7736065657).</summary>
    public enum PileLeftOutReason
    {
        /// <summary>
        /// Its bars run into each other (<see cref="PileTypeSchedule.BarsCollide"/>), the one thing the owner's rule stops a
        /// drawing for (#1839). The bar schedule still lists them where they could be worked out.
        /// </summary>
        BarsCollide,

        /// <summary>Its Diameter, Cover or Cage length is missing or cannot be used, so there is no pile to draw (#1839).</summary>
        SizeMissing,

        /// <summary>It has no zone in any table: its cage is not entered yet, so there is nothing to draw but the pile's outline (#1886).</summary>
        NoZones,

        /// <summary>
        /// An Error left a bar type of it out (<see cref="PileTypeSchedule.DrawingStops"/>), such as zones that leave a gap
        /// (Z-01). A Warning stops no drawing.
        /// </summary>
        Error,

        /// <summary>
        /// Its cage is too short for the elevation's proportion: the cage drawn four times as tall as the pile is wide needs a
        /// vertical exaggeration no scene takes (<see cref="Scene.TakesExaggeration"/>). Only a wrong input gives one.
        /// </summary>
        Proportion,
    }

    /// <summary>A pile type the project's drawings leave out, and why (the owner's answer, #310 -7736065657).</summary>
    public sealed class PileLeftOut
    {
        internal PileLeftOut(string mark, PileLeftOutReason reason, double cageLength, string shortCage = null)
        {
            Mark = mark;
            Reason = reason;
            CageLength = cageLength;
            _shortCage = shortCage;
        }

        private readonly string _shortCage;      // PileScenes.ShortCage

        /// <summary>The pile type's mark.</summary>
        public string Mark { get; }

        /// <summary>Why it is left out.</summary>
        public PileLeftOutReason Reason { get; }

        /// <summary>
        /// Its cage's length as typed, mm, which the window names for <see cref="PileLeftOutReason.Proportion"/>; NaN when blank.
        /// </summary>
        public double CageLength { get; }

        /// <summary>
        /// The reason in the words the Drawing tab and Cage's type line give after "Not drawn". A proportion names the
        /// cage where it is too short (<see cref="PileScenes.ShortCage"/>); one too long, and an Error, are the enum's names
        /// for now (#1464).
        /// </summary>
        internal string Why
        {
            get
            {
                switch (Reason)
                {
                    case PileLeftOutReason.BarsCollide: return "bars run into each other";
                    case PileLeftOutReason.SizeMissing: return "needs a valid Diameter, Cover and Cage length";
                    case PileLeftOutReason.NoZones: return "cage not entered yet";
                    case PileLeftOutReason.Proportion: return _shortCage ?? Reason.ToString();
                    default: return Reason.ToString();
                }
            }
        }
    }

    /// <summary>One cross-section of a pile type: where it is cut, and its scene.</summary>
    public sealed class PileSectionDrawing
    {
        internal PileSectionDrawing(SectionCut cut, Scene scene)
        {
            Cut = cut;
            Scene = scene;
        }

        /// <summary>Where the section is cut, and its letter (<see cref="PileSections.Cuts"/>).</summary>
        public SectionCut Cut { get; }

        /// <summary>The section's scene (<see cref="SectionScene.Draw"/>).</summary>
        public Scene Scene { get; }
    }

    /// <summary>One pile type's drawings: its elevation, and a section at each of its cuts.</summary>
    public sealed class PileTypeDrawing
    {
        internal PileTypeDrawing(string mark, Scene elevation, IList<PileSectionDrawing> sections)
        {
            Mark = mark;
            Elevation = elevation;
            Sections = new ReadOnlyCollection<PileSectionDrawing>(sections);
        }

        /// <summary>The pile type's mark.</summary>
        public string Mark { get; }

        /// <summary>The type's elevation (<see cref="ElevationScene.Draw"/>).</summary>
        public Scene Elevation { get; }

        /// <summary>A section at each of the type's cuts, in order down the cage; empty when the type has no cut.</summary>
        public IReadOnlyList<PileSectionDrawing> Sections { get; }
    }

    /// <summary>
    /// The project's drawings (plan #310, part R2f2): every pile type drawn, or left out with its reason. A type is drawn
    /// with the bars it has: a bar type a Warning left out is absent from its drawings (the owner's rule, #1839), and no type
    /// is left out without a reason (#310 -7736065657).
    /// </summary>
    public sealed class PileDrawings
    {
        private PileDrawings(IList<PileTypeDrawing> types, IList<PileLeftOut> leftOut)
        {
            Types = new ReadOnlyCollection<PileTypeDrawing>(types);
            LeftOut = new ReadOnlyCollection<PileLeftOut>(leftOut);
        }

        /// <summary>The types drawn, in the schedule's order.</summary>
        public IReadOnlyList<PileTypeDrawing> Types { get; }

        /// <summary>
        /// The types left out, each with its reason, in the schedule's order.
        /// </summary>
        public IReadOnlyList<PileLeftOut> LeftOut { get; }

        /// <summary>
        /// Draws every pile type of a schedule. A type is left out only where its drawing stops
        /// (<see cref="PileLeftOutReason"/>), or where its elevation's exaggeration is one no scene takes. Each type is
        /// asked before it is drawn, by the same rule the elevation refuses by, and the version is checked first, so no
        /// scene is begun and none refuses. A mark typed twice (V-03) is drawn from its first row. A type row with no mark
        /// (V-02) is in neither list: it has no mark to list it under, and its Warning is in the schedule's issues.
        /// </summary>
        /// <param name="schedule">The project's schedule, as the core computed it.</param>
        /// <param name="version">The fingerprint of the inputs, kept as each scene's version.</param>
        /// <returns>The types drawn and the types left out.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="schedule"/> is null.</exception>
        /// <exception cref="ArgumentException">
        /// <paramref name="version"/> is null, empty or white space, which no scene takes (<see cref="Scene"/>'s constructor).
        /// </exception>
        public static PileDrawings Draw(PileSchedule schedule, string version)
        {
            if (schedule == null) throw new ArgumentNullException(nameof(schedule));
            // The scene's own rule for its version (Scene.cs, Require.Text, internal to the platform), asked before any type,
            // so that whether it refuses does not hang on whether a type is drawn.
            if (string.IsNullOrWhiteSpace(version))
                throw new ArgumentException("The version is null, empty or white space.", nameof(version));

            var types = new List<PileTypeDrawing>();
            // One pass over the types; each drawn type costs its elevation and one section per cut. A type is drawn where
            // LeftOutOf leaves it in, by the one rule both ask (PileScenes.Refusal).
            foreach (PileTypeSchedule type in schedule.Types)
            {
                if (PileScenes.Refusal(type) != null) continue;
                var sections = new List<PileSectionDrawing>();
                foreach (SectionCut cut in PileSections.CutsOf(type))
                    sections.Add(new PileSectionDrawing(cut, SectionScene.Draw(type, cut, version)));
                types.Add(new PileTypeDrawing(type.Mark, ElevationScene.Draw(type, version), sections));
            }
            return new PileDrawings(types, new List<PileLeftOut>(LeftOutOf(schedule)));
        }

        /// <summary>
        /// The pile types the drawings of a schedule leave out, each with its reason, with no scene drawn: the list
        /// <see cref="Draw"/> gives as <see cref="LeftOut"/>, by the same rules and in the same order. Cage's row of pile types
        /// marks each type in it at every change, where the Drawing tab may not be open, so it does not pay for the drawings
        /// (#1299 stage 5, cost): one pass over the types, each asked only whether it is drawn.
        /// </summary>
        /// <param name="schedule">The project's schedule, as the core computed it.</param>
        /// <returns>The types left out, in the schedule's order.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="schedule"/> is null.</exception>
        public static IReadOnlyList<PileLeftOut> LeftOutOf(PileSchedule schedule)
        {
            if (schedule == null) throw new ArgumentNullException(nameof(schedule));
            var leftOut = new List<PileLeftOut>();
            foreach (PileTypeSchedule type in schedule.Types)
            {
                PileLeftOutReason? refusal = PileScenes.Refusal(type);
                if (refusal != null) leftOut.Add(new PileLeftOut(type.Mark, refusal.Value, type.Row.CageLength, PileScenes.ShortCage(type)));
            }
            return new ReadOnlyCollection<PileLeftOut>(leftOut);
        }
    }
}
