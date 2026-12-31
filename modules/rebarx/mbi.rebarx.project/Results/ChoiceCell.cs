using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;

namespace mbi.rebarx.ui.results
{
    /// <summary>One Settings cell of named switches. Preserve entries from newer project files.</summary>
    internal sealed class ChoiceCell
    {
        private readonly IReadOnlyList<string> _names;
        private readonly IReadOnlyList<string> _defaults;
        private readonly HashSet<string> _off;
        private readonly IReadOnlyList<string> _unknown;

        private ChoiceCell(IReadOnlyList<string> names, IReadOnlyList<string> defaults, HashSet<string> off, IReadOnlyList<string> unknown)
        {
            _names = names;
            _defaults = defaults;
            _off = off;
            _unknown = unknown;
        }

        internal static ChoiceCell Of(CellValue cell, IReadOnlyList<string> names, IReadOnlyList<string> defaults = null, IReadOnlyList<string> alwaysOn = null)
        {
            defaults = defaults ?? Array.Empty<string>();
            var off = new HashSet<string>(defaults, StringComparer.OrdinalIgnoreCase);
            var unknown = new List<string>();
            if (cell.Kind == CellKind.Text)
            {
                foreach (string entry in cell.Text.Split(','))
                {
                    string[] words = entry.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
                    if (words.Length == 0) continue;
                    if (words.Length == 2 && (words[1].Equals("on", StringComparison.OrdinalIgnoreCase)
                                            || words[1].Equals("off", StringComparison.OrdinalIgnoreCase)))
                    {
                        if (alwaysOn != null && alwaysOn.Contains(words[0], off.Comparer)) continue;
                        if (names.Contains(words[0], off.Comparer) || defaults.Contains(words[0], off.Comparer))
                        {
                            if (words[1].Equals("on", StringComparison.OrdinalIgnoreCase)) off.Remove(words[0]);
                            else off.Add(words[0]);
                            continue;
                        }
                    }
                    unknown.Add(entry.Trim());
                }
            }
            return new ChoiceCell(names, defaults, off, unknown);
        }

        internal bool IsOn(string id) => !_off.Contains(id);

        internal ChoiceCell With(string id, bool on)
        {
            if (!_names.Contains(id, _off.Comparer) && !_defaults.Contains(id, _off.Comparer))
                throw new ArgumentException("This choice cannot be switched.", nameof(id));
            var off = new HashSet<string>(_off, _off.Comparer);
            if (on) off.Remove(id);
            else off.Add(id);
            return new ChoiceCell(_names, _defaults, off, _unknown);
        }

        internal string Text => string.Join(", ", _names.Where(_off.Contains).Select(id => id + " off")
            .Concat(_defaults.Where(IsOn).Select(id => id + " on")).Concat(_unknown));
    }
}
