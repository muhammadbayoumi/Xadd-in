using System;

namespace mbi.stationx.core
{
    /// <summary>
    /// Places sections by shear: dX horizontal along the section line, dY vertical, the section plane vertical
    /// (facts-geometry 4.2-4.3). Each value is computed from what it needs, so a blocked road axis leaves the
    /// elevations of orthogonal sections computable (owner ruling R4; design 4.4.5).
    /// </summary>
    public sealed class SectionPlacer
    {
        private readonly HorizontalAlignment _road;
        private readonly VerticalProfile _profile;
        private readonly RoadSurface _surface;

        /// <summary>Creates a placer over the road axis, profile and road surface, each built or blocked.</summary>
        public SectionPlacer(Built<HorizontalAlignment> road, Built<VerticalProfile> profile,
                             Built<RoadSurface> surface)
        {
            _road = Check.NotNull(road, nameof(road)).Value;
            _profile = Check.NotNull(profile, nameof(profile)).Value;
            _surface = Check.NotNull(surface, nameof(surface)).Value;
        }

        /// <summary>
        /// Z_ref = profile(s) + rise(s, d) - surfacing(s): the structure reference level at the secondary axis. It needs
        /// no plan geometry. Call it only when the profile and the road surface are built.
        /// </summary>
        public Evaluation<double> ReferenceElevation(SecondaryAxis axis, double station)
        {
            Check.NotNull(axis, nameof(axis));
            Check.Finite(station, nameof(station));
            if (_profile == null || _surface == null)
                throw new InvalidOperationException("The reference level needs the profile and the road surface; one of them is not built.");
            Evaluation<double> offset = axis.OffsetAt(station);
            if (!offset.IsOk) return offset;
            return StructureLevel.At(_profile, _surface, station, offset.Value);
        }

        /// <summary>The section's frame at a road station. Call it only when the road axis is built.</summary>
        public Evaluation<PlacementFrame> Frame(SecondaryAxis axis, double station, double skew)
        {
            Check.NotNull(axis, nameof(axis));
            Check.Finite(station, nameof(station));
            Check.Finite(skew, nameof(skew));
            if (_road == null)
                throw new InvalidOperationException("The frame needs the road axis, which is not built.");
            Evaluation<SecondaryAxisState> at = axis.At(_road, station);
            if (!at.IsOk) return Evaluation<PlacementFrame>.FailedLike(at);
            double direction = at.Value.Road.Heading + 0.5 * Math.PI + skew;
            return Evaluation<PlacementFrame>.Of(new PlacementFrame(station, skew, at.Value.Point, direction, at.Value));
        }

        /// <summary>
        /// Places one point: E, N = B + dX u; Z = Z_ref + dY + [surface(P) - surface(B)], the surface taken at the
        /// point's own station and offset, exactly (s, d + dX) on an orthogonal section and from the inverse on a
        /// skewed one (facts-geometry 4.2, 8.4).
        /// </summary>
        public PlacedPoint Place(SecondaryAxis axis, double station, double skew, double dX, double dY)
        {
            Check.NotNull(axis, nameof(axis));
            Check.Finite(station, nameof(station));
            Check.Finite(skew, nameof(skew));
            Check.Finite(dX, nameof(dX));
            Check.Finite(dY, nameof(dY));

            Evaluation<double> offset = axis.OffsetAt(station);
            if (!offset.IsOk) return new PlacedPoint(dX, dY, null, null, null, null, null);
            double d = offset.Value;

            double? e = null;
            double? n = null;
            if (_road != null)
            {
                Evaluation<PlacementFrame> frame = Frame(axis, station, skew);
                if (frame.IsOk)
                {
                    e = frame.Value.Origin.E + dX * Math.Cos(frame.Value.Direction);
                    n = frame.Value.Origin.N + dX * Math.Sin(frame.Value.Direction);
                }
            }

            // The point's own station and offset: the section line is the road's normal when there is no skew.
            double? pointStation = null;
            double? pointOffset = null;
            if (skew == 0.0)
            {
                pointStation = station;
                pointOffset = d + dX;
            }
            else if (e.HasValue)
            {
                Evaluation<StationOffset> foot = _road.Locate(new PlanPoint(e.Value, n.Value));
                if (foot.IsOk)
                {
                    pointStation = foot.Value.Station;
                    pointOffset = foot.Value.Offset;
                }
            }

            double? z = null;
            if (pointStation.HasValue && _profile != null && _surface != null)
            {
                Evaluation<double> reference = StructureLevel.At(_profile, _surface, station, d);
                Evaluation<double> deckAtAxis = DeckSurface(station, d);
                Evaluation<double> deckAtPoint = DeckSurface(pointStation.Value, pointOffset.Value);
                if (reference.IsOk && deckAtAxis.IsOk && deckAtPoint.IsOk)
                    z = reference.Value + dY + (deckAtPoint.Value - deckAtAxis.Value);
            }
            return new PlacedPoint(dX, dY, e, n, z, pointStation, pointOffset);
        }

        /// <summary>The deck reference surface: the profile plus the rise, at a station and an offset.</summary>
        private Evaluation<double> DeckSurface(double station, double offset)
        {
            Evaluation<ProfilePoint> road = _profile.At(station);
            if (!road.IsOk) return Evaluation<double>.FailedLike(road);
            Evaluation<double> rise = _surface.Rise(station, offset);
            if (!rise.IsOk) return rise;
            return Evaluation<double>.Of(road.Value.Elevation + rise.Value);
        }
    }
}
