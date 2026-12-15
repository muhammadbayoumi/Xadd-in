using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using mbi.platform.drawing;
using mbi.rebarx.core;

namespace mbi.rebarx.ui.drawing
{
    /// <summary>Why the project's drawings leave a pile type out (#310 -7736065657).</summary>
    public enum PileLeftOutReason
    {
        /// <summary>An Error stopped a bar type of it, or its section is unknown. The Error itself is in the schedule's issues.</summary>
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
        internal PileLeftOut(string mark, PileLeftOutReason reason, double cageLength)
        {
            Mark = mark;
            Reason = reason;
            CageLength = cageLength;
        }

        /// <summary>The pile type's mark.</summary>
        public string Mark { get; }

        /// <summary>Why it is left out.</summary>
        public PileLeftOutReason Reason { get; }

        /// <summary>Its cage's length as typed, mm, which the window names for <see cref="PileLeftOutReason.Proportion"/>.</summary>
        public double CageLength { get; }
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
    /// The project's drawings (plan #310, part R2f2): every pile type drawn whole, or left out with its reason. A type is
    /// whole or absent (the owner's answer 4, #310 -7690109669): no type is drawn in part, and none is left out without a
    /// reason (#310 -7736065657).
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

        /// <summary>The types left out, in the schedule's order, each with its reason.</summary>
        public IReadOnlyList<PileLeftOut> LeftOut { get; }

        /// <summary>
        /// Draws every pile type of a schedule. A type that is not <see cref="PileScenes.Drawable"/> is left out for an
        /// Error; one whose elevation's exaggeration no scene takes is left out for its proportion. Each type is asked
        /// before it is drawn, so no scene is begun and none refuses.
        /// </summary>
        /// <param name="schedule">The project's schedule, as the core computed it.</param>
        /// <param name="version">The fingerprint of the inputs, kept as each scene's version.</param>
        /// <returns>The types drawn and the types left out.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="schedule"/> is null.</exception>
        public static PileDrawings Draw(PileSchedule schedule, string version)
        {
            if (schedule == null) throw new ArgumentNullException(nameof(schedule));

            var types = new List<PileTypeDrawing>();
            var leftOut = new List<PileLeftOut>();
            // One pass over the types; each drawn type costs its elevation and one section per cut.
            foreach (PileTypeSchedule type in schedule.Types)
            {
                if (!PileScenes.Drawable(type))
                {
                    leftOut.Add(new PileLeftOut(type.Mark, PileLeftOutReason.Error, type.Row.CageLength));
                    continue;
                }
                if (!Scene.TakesExaggeration(ElevationScene.Exaggeration(type.Row)))
                {
                    leftOut.Add(new PileLeftOut(type.Mark, PileLeftOutReason.Proportion, type.Row.CageLength));
                    continue;
                }

                var sections = new List<PileSectionDrawing>();
                foreach (SectionCut cut in PileSections.Cuts(type.Row.CageLength, type.LongitudinalZones, type.SpiralZones,
                                                             type.RingZones))
                    sections.Add(new PileSectionDrawing(cut, SectionScene.Draw(type, cut, version)));
                types.Add(new PileTypeDrawing(type.Mark, ElevationScene.Draw(type, version), sections));
            }
            return new PileDrawings(types, leftOut);
        }
    }
}
