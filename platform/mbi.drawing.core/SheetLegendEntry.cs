using System;

namespace mbi.platform.drawing
{
    /// <summary>A symbol and its explanation on one line of a sheet legend.</summary>
    public sealed class SheetLegendEntry
    {
        /// <summary>The symbol as printed.</summary>
        public string Symbol { get; }

        /// <summary>The explanation beside the symbol.</summary>
        public string Meaning { get; }

        /// <summary>Whether a level mark precedes the symbol.</summary>
        public bool Level { get; }

        /// <summary>Creates a row with text in both columns.</summary>
        public SheetLegendEntry(string symbol, string meaning, bool level = false)
        {
            if (string.IsNullOrWhiteSpace(symbol)) throw new ArgumentException("A symbol is required.", nameof(symbol));
            if (string.IsNullOrWhiteSpace(meaning)) throw new ArgumentException("A meaning is required.", nameof(meaning));
            Symbol = symbol;
            Meaning = meaning;
            Level = level;
        }
    }
}
