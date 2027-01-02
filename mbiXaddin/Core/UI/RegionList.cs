/* ========================================================================================================
 * FILE: RegionList.cs
 * NAMESPACE: mbiXaddin.Core.UI
 * --------------------------------------------------------------------------------------------------------
 * Which countries the Region dropdown of the RateX tab offers, in which order, and under which names
 * (#854). The owner's decision, 2026-12-19: the countries are kept in the config sheet's Regions tab
 * («تبويب Regions (موصى به)»), one row per ISO three-letter key with an ORDER and IS_ACTIVE; the names and
 * the two-letter code come from the countries asset.
 *
 * Until that tab has rows, the list is the one the add-in has always built: the codes of the ribbon rows'
 * REGION cells and of the active data sources, A to Z. Pure, so the tests compile it; RibbonControlService
 * reads the tables and fills the dropdown.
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

    /// <summary>The Region dropdown's entries, and what the countries asset could not name.</summary>
    public sealed class RegionListResult
    {
        /// <summary>Global first, then the countries.</summary>
        public IReadOnlyList<RegionChoice> Choices { get; }

        /// <summary>True when the Regions tab decided the list; false for the list built from other rows.</summary>
        public bool FromTab { get; }

        /// <summary>
        /// Keys (from the tab) or codes (from the old list) unknown to the asset; worth a warning. A key is
        /// left out of the list, since the ribbon needs a two-letter code; a code shows as itself.
        /// </summary>
        public IReadOnlyList<string> Unknown { get; }

        public RegionListResult(IReadOnlyList<RegionChoice> choices, bool fromTab, IReadOnlyList<string> unknown)
        {
            Choices = choices;
            FromTab = fromTab;
            Unknown = unknown;
        }
    }

    public static class RegionList
    {
        /// <summary>What the dropdown shows for Global, which keeps every row.</summary>
        public const string GlobalLabel = "Global";

        /// <summary>
        /// A _SYS_REGIONS row as the local database returns it: the key as text, ORDER and IS_ACTIVE as
        /// numbers (SQLite keeps a bool as 1 or 0; TRUE or FALSE as text is read too), any of them possibly
        /// DBNull. A value that is neither gives ORDER 0 and an active row, as a blank cell does in the tab.
        /// </summary>
        public static RegionEntity Row(object countryKey, object order, object isActive)
        {
            return new RegionEntity
            {
                CountryKey = countryKey == null || countryKey is DBNull ? null : countryKey.ToString(),
                ORDER = AsLong(order) is long o && o >= int.MinValue && o <= int.MaxValue ? (int)o : 0,
                IS_ACTIVE = !(AsLong(isActive) is long a) || a != 0,
            };
        }

        private static long? AsLong(object value)
        {
            if (value == null || value is DBNull) return null;
            if (value is bool b) return b ? 1 : 0;
            if (value is string t && bool.TryParse(t, out bool tb)) return tb ? 1 : 0;
            return long.TryParse(Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture),
                System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture,
                out long n) ? n : (long?)null;
        }

        /// <summary>
        /// Builds the Region dropdown's entries. When <paramref name="regions"/> (the Regions tab) has any
        /// row, its active rows decide the list, by ORDER and then by their place in the tab. When it has
        /// none, the list is the codes of <paramref name="ribbonRows"/>' REGION cells plus
        /// <paramref name="sourceRegions"/>, A to Z. Global comes first either way; blanks, Global codes and
        /// repeats are dropped. A null <paramref name="countries"/> names nothing.
        /// </summary>
        public static RegionListResult Build(IEnumerable<RegionEntity> regions,
            IEnumerable<RibbonControlEntity> ribbonRows, IEnumerable<string> sourceRegions, CountryCatalog countries)
        {
            var catalog = countries ?? CountryCatalog.Empty;
            var tab = (regions ?? Enumerable.Empty<RegionEntity>()).Where(r => r != null).ToList();

            var choices = new List<RegionChoice> { new RegionChoice(ExportRegion.GlobalCode, GlobalLabel, null, null) };
            var unknown = new List<string>();
            var seen = new HashSet<string>(StringComparer.Ordinal);

            if (tab.Count > 0)
            {
                // By country as well as by key: Kosovo has two keys (#3215).
                var seenCodes = new HashSet<string>(StringComparer.Ordinal);
                // OrderBy is stable: rows with one ORDER keep their place in the tab.
                foreach (var row in tab.Where(r => r.IS_ACTIVE).OrderBy(r => r.ORDER))
                {
                    string key = row.CountryKey?.Trim().ToUpperInvariant();
                    if (string.IsNullOrEmpty(key) || !seen.Add(key)) continue;

                    Country c = catalog.FindByKey(key);
                    if (c == null) { unknown.Add(key); continue; }
                    if (!seenCodes.Add(c.Code)) continue;
                    choices.Add(new RegionChoice(c.Code, c.Name, c.ArabicName, c.Key));
                }
                return new RegionListResult(choices, true, unknown);
            }

            var codes = (ribbonRows ?? Enumerable.Empty<RibbonControlEntity>())
                .Where(r => r != null)
                .SelectMany(r => (r.REGION ?? "").Split(','))
                .Concat(sourceRegions ?? Enumerable.Empty<string>())
                .Where(c => !ExportRegion.IsGlobalCode(c))
                .Select(c => c.Trim().ToUpperInvariant())
                .Where(c => c.Length >= 2)   // as the list has always read a cell: one letter is a typo
                .OrderBy(c => c, StringComparer.Ordinal);

            foreach (string code in codes)
            {
                if (!seen.Add(code)) continue;

                Country c = catalog.Find(code);
                if (c == null) unknown.Add(code);
                choices.Add(c == null
                    ? new RegionChoice(code, code, null, null)
                    : new RegionChoice(code, c.Name, c.ArabicName, c.Key));
            }
            return new RegionListResult(choices, false, unknown);
        }
    }
}
