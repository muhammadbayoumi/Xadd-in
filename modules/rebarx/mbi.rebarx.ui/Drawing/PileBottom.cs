using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform;
using mbi.platform.drawing;
using mbi.rebarx.core;

namespace mbi.rebarx.ui.drawing
{
    /// <summary>
    /// The pile below its cage on sheet 2's elevation (#1523, part b): the concrete and the steel can end at different levels.
    /// A shaft of <see cref="BrokenFrom"/> or more below the cage is shortened by a break line, with the level of the cage's bottom,
    /// the toe and the length without steel (the owner's «A خط كسر» and «D المدى»). A shorter one is drawn at the elevation's own
    /// scale, and where the levels are not known it is the type's bottom cover. Every length and level is the schedule's.
    /// </summary>
    internal static class PileBottom
    {
        // The shaft below the cage that is long enough for the break line, mm: the coordinator's ruling of 2026-12-23 on #1523, not a source's.
        private const double BrokenFrom = 500;

        // The broken shaft on paper, mm: its length whatever the real one, the gap at its break, and the break's zigzag, how far it
        // reaches each side of the axis and up and down. #1523's own, as on the page the owner chose from.
        private const double BrokenMm = 44, GapMm = 3, ZigAcrossMm = 3, ZigMm = 1.5;

        // Two lengths this near are one, mm: the core's own tolerance.
        private const double Tol = 1e-6;

        // Off the pile's face on paper, mm: a level's mark, its words, and the length's dimension line and words. The
        // words stand under their line by their box, which has 1.9 mm of its own over the capitals. The session's own.
        private const double MarkOutMm = 4, WordsOutMm = 6.5, WordsUnderMm = -0.7, DimensionOutMm = 4, DimensionWordsMm = 3,
                             PitchMm = 1.45 * RebarXSheet2.TextMm;

        // What these words, all capitals, may take over DetailParts.Width's estimate, mm: «CAGE BOTTOM −8.000» takes 0.5 (the code review of #1913).
        internal const double CapitalsMm = 1;

        // Keep the full steel in the view without moving the toe or putting a shaft break through the bars (#1839).
        internal static double SteelBelowCage(PileTypeSchedule type)
            => Math.Max(0, type.Placements.Where(b => b.Role != BarRole.Ring).Select(b => b.To)
                .Concat(type.Rings.Select(r => r.At)).DefaultIfEmpty(0).Max() - type.Row.CageLength);

        internal static bool Broken(PileTypeSchedule type)
            => type.BelowCage != null && type.BelowCage.Most >= BrokenFrom - Tol && SteelBelowCage(type) <= Tol;

        // What is left below the cage, mm: the most of the type's piles, or its bottom cover where their levels are not known.
        internal static double Left(PileTypeSchedule type) => type.BelowCage?.Most ?? type.BottomCover ?? 0;

        /// <summary>The shaft below the cage in the elevation's own mm down, where the cage is drawn <paramref name="cageMm"/> of paper tall.</summary>
        internal static double Depth(PileTypeSchedule type, double cageMm) => Broken(type) ? BrokenMm * type.Row.CageLength / cageMm : Left(type);

        /// <summary>
        /// The cage's height on paper, mm, where the cage, <paramref name="above"/> mm over it and the shaft below it share
        /// <paramref name="room"/> mm of paper.
        /// </summary>
        internal static double CageHeight(PileTypeSchedule type, double room, double above)
            => Broken(type) ? (room - BrokenMm) / (1 + above / type.Row.CageLength) : room / (1 + (above + Math.Max(Left(type), SteelBelowCage(type))) / type.Row.CageLength);

        /// <summary>The pile's concrete from its top to its toe, in one piece or in two at the break.</summary>
        internal static IReadOnlyList<Primitive> Concrete(EntityRef pile, PileTypeSchedule type, double toe, double across, double down)
        {
            double half = type.Row.Diameter / 2;
            Primitive Piece(params Point2[] outline) => new Polygon(pile, outline, null, PileRoles.Concrete, PileStrokes.Concrete);
            Point2 P(double x, double at) => new Point2(x / 1000, -at / 1000);
            if (!Broken(type)) return new[] { Piece(P(-half, 0), P(half, 0), P(half, toe), P(-half, toe)) };
            double zig = Math.Min(ZigAcrossMm * across, half / 2), upper = (type.Row.CageLength + toe - GapMm * down) / 2, lower = upper + GapMm * down;
            return new[]
            {
                Piece(P(-half, 0), P(half, 0), P(half, upper), P(zig, upper), P(zig / 3, upper + ZigMm * down), P(-zig / 3, upper - ZigMm * down), P(-zig, upper), P(-half, upper)),
                Piece(P(-half, lower), P(-zig, lower), P(-zig / 3, lower - ZigMm * down), P(zig / 3, lower + ZigMm * down), P(zig, lower), P(half, lower), P(half, toe), P(-half, toe)),
            };
        }

        /// <summary>
        /// What a short shaft is called out as on the pile's right, or null: its bottom cover where that is all there is, else its
        /// length without steel, on two lines where <paramref name="room"/> mm of paper do not hold it. Nothing where the cage
        /// comes nearer the toe than its cover: P-05 says so, and the drawing shows it.
        /// </summary>
        internal static string[] Words(PileTypeSchedule type, double room)
        {
            if (Broken(type) || SteelBelowCage(type) > Tol || !type.BottomCover.HasValue || !(Left(type) > 0)) return null;
            double cover = type.BottomCover.Value;
            if (type.BelowCage == null || Math.Abs(type.BelowCage.Least - cover) <= Tol && Math.Abs(type.BelowCage.Most - cover) <= Tol)
                return new[] { "BOTTOM COVER " + DetailParts.Length(cover) };
            if (type.BelowCage.Most <= cover + Tol) return null;
            string length = Unreinforced(type);
            return DetailParts.Width(length) + CapitalsMm <= room ? new[] { length } : new[] { Bare, length.Substring(Bare.Length + 1) };
        }

        /// <summary>
        /// The levels left of the pile, each under its line: the toe's, or the highest to the deepest, and over a break the cage's
        /// bottom where the piles share a cut-off; and right of a break the length without steel. Words too long for the room
        /// beside the pile, <paramref name="reach"/> mm out from its axis, take two lines.
        /// </summary>
        internal static IReadOnlyList<Primitive> Texts(EntityRef pile, PileTypeSchedule type, double toe, double reach, double across, double down)
        {
            var texts = new List<Primitive>();
            double half = type.Row.Diameter / 2, cage = type.Row.CageLength;
            Point2 P(double x, double at) => new Point2(x / 1000, -at / 1000);
            void Level(string first, string second, double at)
            {
                string[] lines = half + (WordsOutMm + DetailParts.Width(first + " " + second) + CapitalsMm) * across <= reach ? new[] { (first + " " + second).Trim() } : new[] { first, second };
                double mark = -half - MarkOutMm * across, right = -half - WordsOutMm * across;
                texts.Add(new Polyline(pile, new[] { P(right - lines.Max(DetailParts.Width) * across, at), P(-half, at) }, false, DetailParts.Leader));
                texts.Add(new Polygon(pile, new[] { P(mark, at), P(mark - 1.1 * across, at + 2 * down), P(mark + 1.1 * across, at + 2 * down) }, null, PileRoles.Annotation, null));
                for (int i = 0; i < lines.Length; i++)
                    texts.Add(new Label(pile, P(right, at + (WordsUnderMm + i * PitchMm) * down), lines[i], RebarXSheet2.TextMm, SizeUnit.Paper,
                                        LabelAlignment.TopRight, 0, PileRoles.Annotation));
            }

            if (false && Broken(type) && type.CutOff.HasValue) Level("CAGE BOTTOM", ElevationScene.Level(type, cage), cage);
            if (false && type.Toe != null && toe > cage)
                Level("TOE " + ElevationScene.ThreeDecimals(type.Toe.Most),
                      type.Toe.Most > type.Toe.Least ? "TO " + ElevationScene.ThreeDecimals(type.Toe.Least) : "", toe);
            if (!Broken(type)) return texts;

            string length = Unreinforced(type), over = null;
            double line = half + DimensionOutMm * across, start = line + DimensionWordsMm * across, middle = (cage + toe) / 2;
            if (start + (DetailParts.Width(length) + CapitalsMm) * across > reach)
            {
                over = Bare;
                length = length.Substring(Bare.Length + 1);
            }
            double width = DetailParts.Width(over ?? length) * across;
            if (over != null)
                texts.Add(new Label(pile, P(start + width / 2, middle - PitchMm * down), over, RebarXSheet2.TextMm, SizeUnit.Paper, LabelAlignment.BottomCentre, 0,
                                    PileRoles.Annotation));
            texts.Add(new Dimension(pile, P(half, cage), P(half, toe), DimensionOutMm * across / 1000, length, RebarXSheet2.TextMm, SizeUnit.Paper,
                                    P(start + width / 2, middle), PileRoles.Annotation, DimensionTextSide.Above, false));
            texts.Add(new Polyline(pile, new[] { P(start + width / 2, middle), P(start + width, middle) }, false, DetailParts.Leader));
            return texts;
        }

        private const string Bare = "UNREINFORCED";

        /// <summary>The length without steel, in words: the shortest of the type's piles to the longest.</summary>
        internal static string Unreinforced(PileTypeSchedule type) => Bare + " " + Lengths(type);

        /// <summary>The shaft below the cage, mm, as the sheet writes it: the shortest of the type's piles to the longest.</summary>
        internal static string Lengths(PileTypeSchedule type)
            => DetailParts.Length(type.BelowCage.Least) + (type.BelowCage.Most > type.BelowCage.Least ? " TO " + DetailParts.Length(type.BelowCage.Most) : "");
    }
}
