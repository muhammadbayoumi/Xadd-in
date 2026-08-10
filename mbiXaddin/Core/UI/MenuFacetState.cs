/* ========================================================================================================
 * FILE: MenuFacetState.cs
 * NAMESPACE: mbiXaddin.Core.UI
 * --------------------------------------------------------------------------------------------------------
 * Which facet values the reader has switched off, per control, for THIS Excel session only.
 *
 * DELIBERATELY NOT PERSISTED. This is the first thing in the ribbon whose output is not a pure function
 * of the data, and that is a real cost: it makes possible a bug that could not happen before — a document
 * that exists, is licensed, downloads fine, and is simply absent from the menu. Every property here
 * exists to bound that cost.
 *
 *   Session-only    — closing Excel restores the full menu. A reader who forgets they hid something has
 *                     a guaranteed way back that needs no knowledge of this feature at all.
 *   Per control     — hiding a value in one menu never reaches into another that happens to share a
 *                     column name.
 *   Never silent    — the caller MUST announce a filtered menu (FacetView.IsFiltered). This class holds
 *                     no opinion about drawing, but the rule is why it reports Count.
 *
 * The menus are Dynamic and refill from ItemsLoading on every open, so a toggle needs no Invalidate and
 * no repaint — it lands the next time the menu is opened. Clicking an item closes the menu, so "next
 * open" is the very next thing the reader does.
 * ======================================================================================================== */

using System;
using System.Collections.Generic;

namespace mbiXaddin.Core.UI
{
    /// <summary>
    /// Pure, so the toggling rules are testable without a ribbon. One instance lives on
    /// RibbonControlService for the life of the add-in.
    /// </summary>
    public sealed class MenuFacetState
    {
        private readonly Dictionary<string, HashSet<string>> _hidden =
            new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Keys switched OFF for this control. Never null; empty means the menu is complete.</summary>
        public IReadOnlyCollection<string> HiddenFor(string controlKey)
        {
            if (string.IsNullOrEmpty(controlKey)) return Empty;

            return _hidden.TryGetValue(controlKey, out var set) ? (IReadOnlyCollection<string>)set : Empty;
        }

        /// <summary>Switches a value off if it is on, and on if it is off. Returns the new hidden state.</summary>
        public bool Toggle(string controlKey, string facetKey)
        {
            if (string.IsNullOrEmpty(controlKey) || string.IsNullOrEmpty(facetKey)) return false;

            if (!_hidden.TryGetValue(controlKey, out var set))
            {
                set = new HashSet<string>(StringComparer.Ordinal);
                _hidden[controlKey] = set;
            }

            if (set.Remove(facetKey)) return false;   // was hidden → now shown

            set.Add(facetKey);
            return true;
        }

        /// <summary>Everything back on for one control — the reader's undo, and the reset on a data sync.</summary>
        public void ClearFor(string controlKey)
        {
            if (!string.IsNullOrEmpty(controlKey)) _hidden.Remove(controlKey);
        }

        /// <summary>
        /// Everything back on, everywhere. Called when the data is re-synced: the rows a key referred to
        /// may no longer exist, and a hidden key pointing at a value that is gone is a filter nobody can
        /// see, find, or switch back on.
        /// </summary>
        public void ClearAll() => _hidden.Clear();

        /// <summary>How many values are switched off across all controls — for the log line, not the UI.</summary>
        public int Count
        {
            get
            {
                int n = 0;
                foreach (var set in _hidden.Values) n += set.Count;
                return n;
            }
        }

        private static readonly string[] Empty = new string[0];
    }
}
