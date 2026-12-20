using System;
using System.Collections.Generic;

namespace mbi.window.core
{
    /// <summary>
    /// A drop-down a page's empty state offers beside its action (#306, part 6, task 6e2): its label, and the items it
    /// lists, in the product's order. Choosing an item runs that item's action; the choice itself has no job. The
    /// owner put two actions on a page's first open, a choice and an action (2026-12-15, #310 issuecomment-7746445570,
    /// relayed on #306 issuecomment-7746678292): the items come from the page's data, and the core names no module.
    /// The core holds the choice as data, made and read on the window's UI thread.
    /// </summary>
    public sealed class PageChoice
    {
        /// <summary>Makes a drop-down a page's empty state offers.</summary>
        /// <param name="id">The choice's id, the page's own and none of the window's list.</param>
        /// <param name="label">The choice's label: the product's own words for it, which its button shows.</param>
        /// <param name="glyph">The choice's glyph, or null where it has none.</param>
        /// <param name="items">
        /// The items the drop-down lists, in the order it lists them: at least one, each with an id of its own.
        /// </param>
        /// <param name="emphasis">
        /// How strongly the empty state draws the choice's button: Secondary, the window's plain button, by default;
        /// Primary for the page's first step (RebarX's concept, v5).
        /// </param>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="id"/>, <paramref name="label"/> or <paramref name="items"/> is null.
        /// </exception>
        /// <exception cref="ArgumentException">
        /// <paramref name="id"/>, <paramref name="label"/> or <paramref name="glyph"/> is empty or only white space;
        /// <paramref name="id"/> is one of the window's list; or <paramref name="items"/> is empty, holds a null
        /// entry, or holds two items with one id; or <paramref name="emphasis"/> is neither Secondary nor Primary.
        /// </exception>
        public PageChoice(
            string id, string label, string glyph, IEnumerable<PageAction> items,
            ButtonEmphasis emphasis = ButtonEmphasis.Secondary)
        {
            ButtonSlot.RequireButton(id, glyph);
            CoreText.Require(label, nameof(label), "A page's choice needs words that are not empty.");
            if (WindowButtons.HasId(id))
            {
                throw new ArgumentException(
                    "The id '" + id + "' is one of the window's list (#267): a page's choice takes an id of its own.",
                    nameof(id));
            }
            if (items == null)
                throw new ArgumentNullException(nameof(items));

            var copy = new List<PageAction>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (PageAction item in items)
            {
                if (item == null)
                    throw new ArgumentException("An item of a page's choice is not null.", nameof(items));
                if (!seen.Add(item.Id))
                {
                    throw new ArgumentException(
                        "Two of a choice's items have the id '" + item.Id + "'.", nameof(items));
                }
                copy.Add(item);
            }
            if (copy.Count == 0)
                throw new ArgumentException("A page's choice lists at least one item.", nameof(items));
            if (emphasis != ButtonEmphasis.Secondary && emphasis != ButtonEmphasis.Primary)
            {
                throw new ArgumentException(
                    "A page's choice is drawn Secondary or Primary: a drop-down removes nothing itself.",
                    nameof(emphasis));
            }

            Id = id;
            Label = label;
            Glyph = glyph;
            Emphasis = emphasis;
            Items = copy.AsReadOnly();
        }

        /// <summary>The choice's id: the part in small letters, a dot, and the choice's name.</summary>
        public string Id { get; }

        /// <summary>The choice's label: the product's own words for it, which its button shows.</summary>
        public string Label { get; }

        /// <summary>The choice's glyph, or null where it has none.</summary>
        public string Glyph { get; }

        /// <summary>
        /// How strongly the empty state draws the choice's button: Secondary, the window's plain button, by default;
        /// Primary for the page's first step (RebarX's concept, v5).
        /// </summary>
        public ButtonEmphasis Emphasis { get; }

        /// <summary>
        /// The items the drop-down lists, in the order given, which is the product's: choosing one runs its
        /// <see cref="PageAction.Action"/>, and an item whose action is null is drawn inactive.
        /// </summary>
        public IReadOnlyList<PageAction> Items { get; }
    }
}
