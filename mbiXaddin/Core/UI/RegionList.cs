/* ========================================================================================================
 * FILE: RegionList.cs
 * NAMESPACE: mbiXaddin.Core.UI
 * --------------------------------------------------------------------------------------------------------
 * Which countries the Region dropdown of the RateX tab offers, in which order, and under which names
 * (#854). The owner's decision, 2026-12-19: the countries are kept in one config row («صف في الإعدادات»),
 * the ddRegion row of _SYS_RIBBON_CONTROLS, whose REGION cell lists two-letter codes in the order shown;
 * the names and the ISO three-letter key come from the countries asset, not the database sheet.
 *
 * Until that row exists, the list is the one the add-in has always built: the codes of every other
 * country-specific row and of the active data sources, A to Z. Pure, so the tests compile it;
 * RibbonControlService gathers the rows and the sources and fills the dropdown.
 * ======================================================================================================== */

using mbiXaddin.Core.Assets;
using mbiXaddin.Core.Entities;
using System;
using System.Collections.Generic;
using System.Linq;

namespace mbiXaddin.Core.UI
{
    /// <summary>One entry of the Region dropdown.</summary>
    public sealed class RegionChoice
    {
        /// <summary>The two-letter code ("AE"), or ExportRegion.GlobalCode for Global.</summary>
        public string Code { get; }

        /// <summary>What the dropdown shows: the English name, or the code when the asset does not know it.</summary>
        public string Label { get; }

        /// <summary>The Arabic name, or null.</summary>
        public string ArabicName { get; }

        /// <summary>The ISO three-letter key a table's country column holds ("ARE"); null for Global or unknown.</summary>
        public string Key { get; }

        public RegionChoice(string code, string label, string arabicName, string key)
        {
            Code = code;
            Label = label;
            ArabicName = arabicName;
            Key = key;
        }
    }

    /// <summary>The Region dropdown's entries, and the codes the countries asset could not name.</summary>
    public sealed class RegionListResult
    {
        /// <summary>Global first, then the countries.</summary>
        public IReadOnlyList<RegionChoice> Choices { get; }

        /// <summary>True when the ddRegion row decided the list; false for the list built from other rows.</summary>
        public bool FromRow { get; }

        /// <summary>Codes listed but unknown to the asset, shown as their code; worth a warning.</summary>
        public IReadOnlyList<string> Unknown { get; }

        public RegionListResult(IReadOnlyList<RegionChoice> choices, bool fromRow, IReadOnlyList<string> unknown)
        {
            Choices = choices;
            FromRow = fromRow;
            Unknown = unknown;
        }
    }

    public static class RegionList
    {
        /// <summary>What the dropdown shows for Global, which keeps every row.</summary>
        public const string GlobalLabel = "Global";

        /// <summary>
        /// Builds the Region dropdown's entries. <paramref name="rows"/> are the active ribbon rows in
        /// ORDER; the first Region list row (CONTROL_KEY ddRegion) decides the list, in its own order.
        /// With no such row, the list is every other country-specific row's codes plus
        /// <paramref name="sourceRegions"/>, A to Z. Global comes first either way; blanks, Global codes
        /// and repeats are dropped. A null <paramref name="countries"/> names nothing.
        /// </summary>
        public static RegionListResult Build(IEnumerable<RibbonControlEntity> rows,
            IEnumerable<string> sourceRegions, CountryCatalog countries)
        {
            var all = (rows ?? Enumerable.Empty<RibbonControlEntity>()).Where(r => r != null).ToList();
            var listRow = all.FirstOrDefault(r => r.IsRegionList);

            IEnumerable<string> codes;
            if (listRow != null)
            {
                codes = Codes(listRow.REGION);
            }
            else
            {
                codes = all.SelectMany(r => Codes(r.REGION))   // a Global row's cell yields no code
                    .Concat(Codes(sourceRegions))
                    .OrderBy(c => c, StringComparer.Ordinal);
            }

            var choices = new List<RegionChoice> { new RegionChoice(ExportRegion.GlobalCode, GlobalLabel, null, null) };
            var unknown = new List<string>();
            var seen = new HashSet<string>(StringComparer.Ordinal);

            foreach (string code in codes)
            {
                if (!seen.Add(code)) continue;

                Country c = (countries ?? CountryCatalog.Empty).Find(code);
                if (c == null) unknown.Add(code);
                choices.Add(c == null
                    ? new RegionChoice(code, code, null, null)
                    : new RegionChoice(code, c.Name, c.ArabicName, c.Key));
            }

            return new RegionListResult(choices, listRow != null, unknown);
        }

        // A REGION cell's codes: comma-separated, trimmed, upper-cased; blanks, Global codes and single letters dropped.
        private static IEnumerable<string> Codes(string cell)
            => Codes((cell ?? "").Split(','));

        private static IEnumerable<string> Codes(IEnumerable<string> raw)
            => (raw ?? Enumerable.Empty<string>())
                .Where(c => !ExportRegion.IsGlobalCode(c))
                .Select(c => c.Trim().ToUpperInvariant())
                .Where(c => c.Length >= 2);   // as the list has always read a cell: one letter is a typo
    }
}
