using System;
using System.Collections.Generic;

namespace mbi.window.pages
{
    /// <summary>A priced line or catalogue choice. Keys identify instances, not item codes.</summary>
    public sealed class ItemLine
    {
        /// <summary>The values are display text. The product owns calculation and validation.</summary>
        public ItemLine(string key, string code, string description, string unit, string rate, string quantity,
            string total, string search, IReadOnlyList<string> settings, IReadOnlyList<string> analysis, string descriptionKey = null)
        {
            Key = key;
            Code = code;
            Description = description;
            Unit = unit;
            Rate = rate;
            Quantity = quantity;
            Total = total;
            Search = search;
            Settings = settings;
            Analysis = analysis;
            DescriptionKey = descriptionKey;
        }

        /// <summary>Identifier of the selected catalogue wording, if any.</summary>
        public string DescriptionKey { get; }
        /// <summary>Stable row key.</summary>
        public string Key { get; }
        /// <summary>Catalogue code, which may repeat in the bill.</summary>
        public string Code { get; }
        /// <summary>Item description.</summary>
        public string Description { get; }
        /// <summary>Measurement unit.</summary>
        public string Unit { get; }
        /// <summary>Computed cost per unit.</summary>
        public string Rate { get; }
        /// <summary>Measured quantity.</summary>
        public string Quantity { get; }
        /// <summary>Extended cost.</summary>
        public string Total { get; }
        /// <summary>Additional search words.</summary>
        public string Search { get; }
        /// <summary>Editable pricing inputs, in the order of the form.</summary>
        public IReadOnlyList<string> Settings { get; }
        /// <summary>Calculation steps in reading order.</summary>
        public IReadOnlyList<string> Analysis { get; }
    }

    /// <summary>A catalogue-backed bill, available only on a page that opts in.</summary>
    public sealed class ItemListBody : PageData
    {
        /// <summary>Describes the list and the product handler for its commands.</summary>
        public ItemListBody(string caption, IReadOnlyList<ItemLine> items, IReadOnlyList<ItemLine> library,
            IReadOnlyList<ItemLine> favorites, IReadOnlyList<string> fields, string selected, string readOnly,
            Func<string, string, Func<string, string>, string> apply, ItemPicker picker = null)
        {
            Caption = caption;
            Items = items;
            Library = library;
            Favorites = favorites;
            Fields = fields;
            Selected = selected;
            ReadOnly = readOnly;
            Apply = apply;
            Picker = picker;
        }

        /// <summary>Optional multi-source selection dialog.</summary>
        public ItemPicker Picker { get; }
        /// <summary>Heading beside Add item.</summary>
        public string Caption { get; }
        /// <summary>Current bill in order.</summary>
        public IReadOnlyList<ItemLine> Items { get; }
        /// <summary>Available items.</summary>
        public IReadOnlyList<ItemLine> Library { get; }
        /// <summary>Saved reusable configurations.</summary>
        public IReadOnlyList<ItemLine> Favorites { get; }
        /// <summary>Names of pricing inputs.</summary>
        public IReadOnlyList<string> Fields { get; }
        /// <summary>Current row key.</summary>
        public string Selected { get; }
        /// <summary>Why edits are unavailable, or null.</summary>
        public string ReadOnly { get; }
        /// <summary>Command, key and field reader. A nonempty answer explains a refusal.</summary>
        public Func<string, string, Func<string, string>, string> Apply { get; }
    }
}
