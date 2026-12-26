using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.window;

namespace mbi.window.pages
{
    /// <summary>
    /// A row of choices over a page's tables or its drawing, with one chosen, such as the pile type whose zones the page shows: the
    /// choices, a mark and its reason on each that has a fault, and a line about the chosen one.
    /// </summary>
    public sealed class RowChoice
    {
        /// <summary>Creates a row of choices.</summary>
        /// <param name="label">What is chosen, such as "Pile type".</param>
        /// <param name="items">The choices, in order.</param>
        /// <param name="chosen">The words of the one chosen, one of <paramref name="items"/>.</param>
        /// <param name="choose">
        /// Tells the product that the user chose another, by its words. The product then raises
        /// <see cref="IProductPages.BodyChanged"/> for what follows it.
        /// </param>
        /// <param name="line">The line under the row, about the chosen one, or null for none.</param>
        /// <exception cref="ArgumentException">
        /// <paramref name="label"/> is blank, there is no choice, one is null, two have the same words, or none is <paramref name="chosen"/>.
        /// </exception>
        /// <exception cref="ArgumentNullException"><paramref name="choose"/> is null.</exception>
        public RowChoice(string label, IEnumerable<ChoiceRowItem> items, string chosen, Action<string> choose, IEnumerable<ChoiceRowRun> line = null)
        {
            if (string.IsNullOrWhiteSpace(label)) throw new ArgumentException("The words are missing.", nameof(label));
            Label = label;
            Items = PageData.Copy(items, nameof(items));
            if (Items.Count == 0) throw new ArgumentException("A row of choices has at least one.", nameof(items));
            if (Items.Select(i => i.Text).Distinct(StringComparer.Ordinal).Count() != Items.Count)
                throw new ArgumentException("Two choices have the same words.", nameof(items));
            Chosen = Items.Any(i => string.Equals(i.Text, chosen, StringComparison.Ordinal)) ? chosen : throw new ArgumentException("No choice has the words chosen.", nameof(chosen));
            Choose = choose ?? throw new ArgumentNullException(nameof(choose));
            Line = PageData.Copy(line, nameof(line));
        }

        /// <summary>What is chosen.</summary>
        public string Label { get; }

        /// <summary>The choices, in order.</summary>
        public IReadOnlyList<ChoiceRowItem> Items { get; }

        /// <summary>The words of the one chosen.</summary>
        public string Chosen { get; }

        /// <summary>Tells the product that the user chose another, by its words.</summary>
        public Action<string> Choose { get; }

        /// <summary>The line about the chosen one; empty for none.</summary>
        public IReadOnlyList<ChoiceRowRun> Line { get; }
    }
}
