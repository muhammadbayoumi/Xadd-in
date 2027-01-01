using System.Collections.Generic;

namespace mbi.window.pages
{
    /// <summary>Available specifications for the bill. The price region is independent of the specification country.</summary>
    public sealed class ItemPicker
    {
        /// <summary>Project pricing context.</summary>
        public string Pricing { get; }
        /// <summary>Initial search filter. An empty value searches all sources.</summary>
        public string PreferredSource { get; }
        /// <summary>Distinct engineering scopes.</summary>
        public IReadOnlyList<CatalogueEntry> Entries { get; }

        /// <summary>Offers the expanded item picker on an item list.</summary>
        public ItemPicker(string pricing, IReadOnlyList<CatalogueEntry> entries, string preferredSource = "")
        {
            Pricing = pricing;
            PreferredSource = preferredSource;
            Entries = entries;
        }
    }

    /// <summary>A selectable master and its equivalent descriptions, with the default wording first.</summary>
    public sealed class CatalogueEntry
    {
        /// <summary>Master identifier.</summary>
        public string Key { get; }
        /// <summary>Measurement unit.</summary>
        public string Unit { get; }
        /// <summary>Category path from root to leaf.</summary>
        public IReadOnlyList<string> Category { get; }
        /// <summary>Additional search terms.</summary>
        public IReadOnlyList<string> Aliases { get; }
        /// <summary>Measurement basis.</summary>
        public string Measurement { get; }
        /// <summary>Work covered by the rate.</summary>
        public string Included { get; }
        /// <summary>Work outside this rate.</summary>
        public string Excluded { get; }
        /// <summary>Source-specific codes, descriptions and identifiers.</summary>
        public IReadOnlyList<(string Key, string Code, string Text, string Source, string Country, string Edition)> Variants { get; }

        /// <summary>Describes one scope, irrespective of the number of equivalent specifications.</summary>
        public CatalogueEntry(string key, string unit, IReadOnlyList<string> category, IReadOnlyList<string> aliases,
            string measurement, string included, string excluded,
            IReadOnlyList<(string Key, string Code, string Text, string Source, string Country, string Edition)> variants)
        {
            Key = key;
            Unit = unit;
            Category = category;
            Aliases = aliases;
            Measurement = measurement;
            Included = included;
            Excluded = excluded;
            Variants = variants;
        }
    }
}
