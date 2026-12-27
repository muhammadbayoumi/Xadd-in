using System;
using System.Collections.Generic;
using System.Globalization;

namespace mbi.window.web
{
    /// <summary>The window supplies the product name when nobody is signed in.</summary>
    public sealed class FrameAccount
    {
        /// <param name="name">The name shown.</param>
        /// <param name="plan">The plan, or null.</param>
        /// <param name="menu">The groups of its menu.</param>
        public FrameAccount(string name, string plan, IEnumerable<IEnumerable<FrameButton>> menu)
        {
            if (string.IsNullOrWhiteSpace(name))
                throw new ArgumentException("An account has a name.", nameof(name));
            if (plan != null && string.IsNullOrWhiteSpace(plan))
                throw new ArgumentException("A plan is words, or null for none.", nameof(plan));
            Name = name.Trim();
            Plan = plan?.Trim();
            Menu = menu ?? throw new ArgumentNullException(nameof(menu));
        }

        internal string Name { get; }
        internal string Plan { get; }
        internal string Letter => StringInfo.GetNextTextElement(Name, 0).ToUpperInvariant();
        internal IEnumerable<IEnumerable<FrameButton>> Menu { get; }
    }
}
