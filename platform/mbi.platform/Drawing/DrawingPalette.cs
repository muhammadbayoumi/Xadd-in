using System;
using System.Collections.Generic;
using System.Drawing;

namespace mbi.platform.drawing
{
    /// <summary>
    /// The colours a drawing is painted in for one theme (#149): the paper, the ink, the selection, and one colour per
    /// role a scene names (design-shell.md 8.1: colours are named by role, never by value). A role the palette does not
    /// know is drawn in ink, so a scene never draws invisibly. Immutable.
    /// </summary>
    public sealed class DrawingPalette
    {
        private readonly Dictionary<string, Color> roles;

        /// <summary>Makes a palette.</summary>
        /// <param name="background">The paper the drawing is painted on.</param>
        /// <param name="ink">The colour of symbols, and of any role the palette does not name.</param>
        /// <param name="selection">The colour the selected entity's shapes are drawn over in.</param>
        /// <param name="roles">Each role's colour, by its name as the scene gives it.</param>
        /// <exception cref="ArgumentNullException"><paramref name="roles"/> is null.</exception>
        /// <exception cref="ArgumentException">A role's name is empty or white space.</exception>
        public DrawingPalette(Color background, Color ink, Color selection, IReadOnlyDictionary<string, Color> roles)
        {
            if (roles == null) throw new ArgumentNullException(nameof(roles));
            this.roles = new Dictionary<string, Color>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, Color> role in roles)
            {
                if (string.IsNullOrWhiteSpace(role.Key))
                    throw new ArgumentException("A role has a name.", nameof(roles));
                this.roles.Add(role.Key, role.Value);
            }

            Background = background;
            Ink = ink;
            Selection = selection;
        }

        /// <summary>The paper the drawing is painted on.</summary>
        public Color Background { get; }

        /// <summary>The colour of symbols, and of any role the palette does not name.</summary>
        public Color Ink { get; }

        /// <summary>The colour the selected entity's shapes are drawn over in.</summary>
        public Color Selection { get; }

        /// <summary>The role's colour, or <see cref="Ink"/> where the palette does not name the role (or it is null).</summary>
        public Color Of(string role) => role != null && roles.TryGetValue(role, out Color colour) ? colour : Ink;
    }
}
