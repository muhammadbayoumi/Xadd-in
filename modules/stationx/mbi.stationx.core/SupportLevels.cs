using System;

namespace mbi.stationx.core
{
    /// <summary>What the comparison says. Never pass or fail (owner ruling R14).</summary>
    public enum LevelReading
    {
        /// <summary>No height was typed from the drawing.</summary>
        NoDrawingValue = 0,

        /// <summary>The difference is within the matching tolerance.</summary>
        Matches = 1,

        /// <summary>The difference is beyond the matching tolerance: information to act on (L-01, Info).</summary>
        Differs = 2,
    }

    /// <summary>A support's level inputs.</summary>
    public sealed class SupportLevels
    {
        /// <summary>Creates a support's level inputs.</summary>
        /// <param name="support">The support's name, such as "A1".</param>
        /// <param name="station">Road station, metres.</param>
        /// <param name="superstructureDepth">Metres, from the structure reference level down.</param>
        /// <param name="bearingHeight">Metres; 0 for a monolithic support.</param>
        /// <param name="foundingLevel">Elevation of the foundation's underside, metres.</param>
        /// <param name="foundationThickness">Metres.</param>
        /// <param name="heightInDrawing">The pier height typed from the drawing, metres; null when there is none.</param>
        /// <param name="source">The row the values came from.</param>
        public SupportLevels(string support, double station, double superstructureDepth, double bearingHeight,
                             double foundingLevel, double foundationThickness, double? heightInDrawing,
                             SourceRef source)
        {
            Support = Check.NotNull(support, nameof(support));
            Station = Check.Finite(station, nameof(station));
            SuperstructureDepth = Check.Finite(superstructureDepth, nameof(superstructureDepth));
            BearingHeight = Check.Finite(bearingHeight, nameof(bearingHeight));
            FoundingLevel = Check.Finite(foundingLevel, nameof(foundingLevel));
            FoundationThickness = Check.Finite(foundationThickness, nameof(foundationThickness));
            if (heightInDrawing.HasValue) Check.Finite(heightInDrawing.Value, nameof(heightInDrawing));
            HeightInDrawing = heightInDrawing;
            Source = source;
        }

        /// <summary>The support's name.</summary>
        public string Support { get; }

        /// <summary>Road station, metres.</summary>
        public double Station { get; }

        /// <summary>Metres.</summary>
        public double SuperstructureDepth { get; }

        /// <summary>Metres; 0 for a monolithic support.</summary>
        public double BearingHeight { get; }

        /// <summary>Elevation of the foundation's underside, metres.</summary>
        public double FoundingLevel { get; }

        /// <summary>Metres.</summary>
        public double FoundationThickness { get; }

        /// <summary>The pier height typed from the drawing, metres; null when there is none.</summary>
        public double? HeightInDrawing { get; }

        /// <summary>The row the values came from.</summary>
        public SourceRef Source { get; }
    }

    /// <summary>The level comparison at one support (facts-geometry 5).</summary>
    public sealed class LevelComparison
    {
        internal LevelComparison(string support, double station, double roadElevation, double gradeBehind,
                                 double gradeAhead, double offsetToAxis, double riseAtAxis, double surfacing,
                                 double structureElevation, double pierTopElevation, double foundationTopElevation,
                                 double currentHeight, double? heightInDrawing, double? difference,
                                 LevelReading reading)
        {
            Support = support;
            Station = station;
            RoadElevation = roadElevation;
            GradeBehind = gradeBehind;
            GradeAhead = gradeAhead;
            OffsetToAxis = offsetToAxis;
            RiseAtAxis = riseAtAxis;
            Surfacing = surfacing;
            StructureElevation = structureElevation;
            PierTopElevation = pierTopElevation;
            FoundationTopElevation = foundationTopElevation;
            CurrentHeight = currentHeight;
            HeightInDrawing = heightInDrawing;
            Difference = difference;
            Reading = reading;
        }

        /// <summary>The support's name.</summary>
        public string Support { get; }

        /// <summary>Road station, metres.</summary>
        public double Station { get; }

        /// <summary>The profile at the station, on the road axis, metres.</summary>
        public double RoadElevation { get; }

        /// <summary>The grade just before the station.</summary>
        public double GradeBehind { get; }

        /// <summary>The grade just after the station.</summary>
        public double GradeAhead { get; }

        /// <summary>d: the secondary axis's offset at the station, metres, positive to the left.</summary>
        public double OffsetToAxis { get; }

        /// <summary>rise(s, d): the road surface above the road axis's elevation, at the secondary axis, metres.</summary>
        public double RiseAtAxis { get; }

        /// <summary>The surfacing at the station, metres.</summary>
        public double Surfacing { get; }

        /// <summary>Road elevation + rise - surfacing, metres.</summary>
        public double StructureElevation { get; }

        /// <summary>Structure elevation - depth - bearing height, metres.</summary>
        public double PierTopElevation { get; }

        /// <summary>Founding level + foundation thickness, metres.</summary>
        public double FoundationTopElevation { get; }

        /// <summary>Pier top - foundation top: the height from current levels, metres.</summary>
        public double CurrentHeight { get; }

        /// <summary>The height typed from the drawing, metres; null when there is none.</summary>
        public double? HeightInDrawing { get; }

        /// <summary>Current minus drawing, metres (owner's answer D-X4); null without a drawing value.</summary>
        public double? Difference { get; }

        /// <summary>Matches within the tolerance, Differs beyond it; never pass or fail (R14).</summary>
        public LevelReading Reading { get; }
    }
}
