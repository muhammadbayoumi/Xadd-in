using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using mbi.rebarx.ui.results;
using mbi.window.pages;
using static mbi.rebarx.core.PileRules;

namespace mbi.rebarx.pages
{
    /// <summary>The warning rules in display order, sharing one settings cell.</summary>
    internal static class RebarXWarningsTopic
    {
        internal static RecordTopic Of()
        {
            var words = new RecordChoiceWords("Warning", "Show", "Recommended", "rule", "All groups",
                "Errors, table checks and export omissions always show. These choices only affect what you see.");
            var choices = new RecordChoices(RebarXTables.HeaderOf(PileTables.Settings, RebarXTables.WarningChoices),
                words, Items(),
                Chosen, With, Line);
            return new RecordTopic("warnings", "Project setup", "Warnings",
                new[] { "path M12 3 1.5 21h21L12 3zm0 6v5m0 3v.5" }, choices);
        }

        private static int Chosen(CellValue cell, string id)
        {
            var choices = WarningChoices.Of(cell);
            if (id != RingGapsDiffer) return choices.IsOn(id) ? 0 : 1;
            if (!choices.IsOn(id)) return 2;
            return choices.IsOn(LastRingGapDiffers) ? 1 : 0;
        }

        private static string With(CellValue cell, string id, int option)
        {
            var choices = WarningChoices.Of(cell);
            return id == RingGapsDiffer
                ? choices.With(id, option != 2).With(LastRingGapDiffers, option == 1).Text
                : choices.With(id, option == 0).Text;
        }

        private static string Line(CellValue cell)
        {
            var choices = WarningChoices.Of(cell);
            int off = WarningChoices.Switchable.Count(id => !choices.IsOn(id));
            return $"{off} off · {WarningChoices.AlwaysOn.Count} always on";
        }

        private static IEnumerable<RecordChoice> Items()
        {
            var options = new[] { "On", "Off" };
            RecordChoice Rule(string id, string group, string title, string words, string note = null)
                => WarningChoices.AlwaysOn.Contains(id)
                    ? RecordChoice.Always(id, group, title, words, "Always on", note)
                    : new RecordChoice(id, group, title, words, options, 0, note);

            yield return Rule(ValueImpossible, "Piles", "Unusable value", "A value is missing, outside its range or does not fit the others. A default may be used.");
            yield return Rule(TypeWithoutMark, "Piles", "Missing pile type mark", "A pile type has no mark and its row is left out.");
            yield return Rule(TypeMarkRepeated, "Piles", "Repeated pile type mark", "Several types have the same mark. Only the first row is scheduled.");
            yield return Rule(UnknownType, "Piles", "Unknown pile type", "A zone or pile refers to a type that is missing from Pile types.");
            yield return Rule(TypeMarkTooLong, "Piles", "Shortened bar marks", "The pile type mark is too long to fit in the bar mark.");
            yield return Rule(CageShorterThanDiameter, "Piles", "Short cage", "The cage is shorter than the pile diameter. Check the units.");
            yield return Rule(PileMarkRepeated, "Piles", "Repeated pile mark", "More than one pile has the same mark.");
            yield return Rule(PileWithoutMark, "Piles", "Missing pile mark", "A pile has no mark.");
            yield return Rule(TypeWithoutPiles, "Piles", "No piles of this type", "The pile count is zero. Bars are listed for one pile with zero totals.");
            yield return Rule(PileCountDiffers, "Piles", "Incomplete coordinates", "Some piles have coordinates, but their number differs from the pile count.");
            yield return Rule(LevelsDoNotHoldCage, "Piles", "Pile levels and cage length", "The toe is above cut-off or the cage and bottom cover do not fit.");
            yield return Rule(TypedCountDiffers, "Piles", "Pile count differs", "The typed count differs from the rows in Piles. The schedule uses the rows.");
            yield return Rule(PileLengthsDiffer, "Piles", "Different pile lengths", "Piles of the same type have different lengths.");
            yield return Rule(CountedAsTyped, "Piles", "Typed pile count used", "Piles contains other types but has no rows for this one.", "Info");
            yield return Rule(MissingPileLevels, "Piles", "Missing pile levels", "Some piles of a type have no cut-off level or no toe level.");

            yield return Rule(ClearSpacing, "Cage", "Tight bar spacing", "Clear spacing falls below the project minimum. Touching bars still raise an error.");
            yield return Rule(NoRoom, "Cage", "No room for a ring or cage", "A ring does not fit inside the main bars, or the cage inside the pile. It is left out.");
            yield return Rule(ZonesDoNotCover, "Cage", "Zone coverage", "Zones leave a gap, overlap, end short of the cage or extend beyond it.");
            yield return Rule(NoZones, "Cage", "Missing reinforcement zones", "A required zone is absent or there is no room for its bars.");
            yield return Rule(BundleChange, "Cage", "Bundle change", "Bundles do not line up at a zone boundary, or their bars change size there.");
            yield return Rule(BarsContinue, "Cage", "Bars through a short zone", "Continuing bars change the count or size in a short zone.");
            yield return Rule(BarsOutsideZone, "Cage", "Bars outside their zone", "Bars start above or stop below the specified zone.");
            yield return Rule(ShortSizeLap, "Cage", "Short lap at a size change", "The bars overlap by less than the lap for the larger bar.");
            yield return Rule(CageSplitByStock, "Cage", "Cage split at stock length", "The cage is split at the stock length because the project has no usable lift limit.", "Info");
            yield return Rule(CageOverLimit, "Cage", "Cage over the lift limit", "A finished cage exceeds the maximum lifted length.");

            yield return Rule(LapTooLong, "Laps and bars", "Long lap or limited stagger", "A lap uses at least half a stock bar or the bar cannot take the stagger.");
            yield return Rule(LapTooShort, "Laps and bars", "Short lap", "A main bar or spiral lap falls below the minimum length.");
            yield return Rule(LastBarHalfLap, "Laps and bars", "Short last bar", "At least half of the last bar in a run is lap.", "Info");
            yield return Rule(LapOnLap, "Laps and bars", "Overlapping laps", "The last bar in a run laps two bars at once.", "Info");
            yield return Rule(RunOverStock, "Laps and bars", "Multiple stock bars", "A run needs several stock bars and less than half the last bar is lap.", "Info");
            yield return Rule(LapNotRaised, "Laps and bars", "Lap not raised as entered", "Raise lap by is more than the lap can rise, or its zone has no lap to raise.");
            yield return Rule(SteelGradeUnknown, "Laps and bars", "Unknown steel grade", "Automatic lengths use the fallback steel grade.");
            yield return Rule(ConcreteGradeUnusable, "Laps and bars", "Concrete grade needs review", "The concrete grade is low, or cannot be read and a fallback strength is used.");
            yield return Rule(ConcreteGradeAsCube, "Laps and bars", "Cube strength assumed", "One number for the concrete grade is read as cube strength.");
            yield return Rule(BundleLapShort, "Laps and bars", "Short lap for three bars", "The typed lap falls short of the reference for a bundle of three.");
            yield return Rule(BundleStaggerShort, "Laps and bars", "Insufficient stagger", "Lap starts in a bundle are closer together than specified.");
            yield return Rule(BundleLapsLevel, "Laps and bars", "Level laps at a cage joint", "Bars in a bundle lap at the same level between cages.");

            yield return Rule(EmptyRingZone, "Rings and spiral", "Empty ring zone", "One ring zone places no rings while another places some.");
            yield return Rule(TransverseAboveToe, "Rings and spiral", "Rings or spiral stop early", "The toe limit puts the last ring or turn above the cage end.");
            yield return Rule(SpiralPitchRounded, "Rings and spiral", "Rounded spiral pitch", "The pitch used is smaller than the pitch entered.");
            yield return Rule(EmptySpiralZone, "Rings and spiral", "Empty spiral zone", "One spiral zone makes no turn while another makes turns.");
            yield return new RecordChoice(RingGapsDiffer, "Rings and spiral", "Ring spacing",
                "The rings of a zone are closer together than the spacing entered.",
                new[] { "Only where it matters", "Every difference", "Off" }, 0, null);
            yield return Rule(TransverseAtHead, "Rings and spiral", "Ties at the head", "The first ring or spiral turn starts at the pile head.");
            yield return Rule(CageEndRingLeftOut, "Rings and spiral", "Ring left out at the cage end", "One ring fewer keeps the spacing you entered.");
            yield return Rule(RingLongerThanStock, "Rings and spiral", "Ring longer than stock", "A ring needs more than one stock length.");
            yield return Rule(SpiralLapPastJoint, "Rings and spiral", "Spiral lap crosses a joint", "The lap between two spiral sizes extends past a cage joint.");
            yield return Rule(RingLapRounded, "Rings and spiral", "Rounded ring lap", "Rounding changes the typed ring lap.");

            yield return Rule(DetailingBarCount, "Code checks", "Main bar count", "The zone has fewer main bars than the detailing reference requires.");
            yield return Rule(DetailingLeastSteel, "Code checks", "Main steel area", "The main steel ratio falls below the reference minimum.");
            yield return Rule(DetailingTopLength, "Code checks", "Main bar length", "The main bars stop above the depth required by the reference.");
            yield return Rule(DetailingTieSize, "Code checks", "Spiral bar size", "The spiral bar is smaller than the reference requires.");
            yield return Rule(DetailingEndTurns, "Code checks", "Spiral end turns", "There are too few extra turns at the ends of the spiral.");
            yield return Rule(DetailingTieLap, "Code checks", "Spiral lap", "The typed spiral lap is shorter than the Class B splice.");
            yield return Rule(DetailingCover, "Code checks", "Concrete cover", "The cover falls below the reference minimum.");
            yield return Rule(DetailingPitch, "Code checks", "Spiral pitch", "The main steel ratio is over 1 % and the pitch exceeds the reference limit.");

            yield return Rule(CapWithoutName, "Pile cap", "Missing cap name", "A cap has no name. Its row is left out.");
            yield return Rule(CapNameRepeated, "Pile cap", "Repeated cap name", "Several caps have the same name. Only the first row is used.");
            yield return Rule(UnknownCap, "Pile cap", "Unknown cap", "A pile names a cap that does not appear in Pile caps.");
            yield return Rule(CapThicknessesDiffer, "Pile cap", "Different cap thicknesses", "One pile type sits under caps of different thicknesses.");
            yield return Rule(BarsPassCap, "Pile cap", "Projection exceeds cap space", "The typed projection extends past the available space in the thinnest cap.");
            yield return Rule(CapTies, "Pile cap", "Cap reinforcement cannot fit", "Cap steel lacks room, exceeds the projection or has no working spiral at the head.");
            yield return Rule(AutomaticProjection, "Pile cap", "Automatic bar projection", "Bar projection is blank, so it is worked out. It may reach the top of the thinnest cap.");

            yield return Rule(ProjectNameTooLong, "Sheet", "Long project name", "The name extends beyond the title block.");
            yield return Rule(WarningChoices.MissingLetters, "Sheet", "Missing letters", "The sheet's font can't print one or more characters.");
        }
    }
}
