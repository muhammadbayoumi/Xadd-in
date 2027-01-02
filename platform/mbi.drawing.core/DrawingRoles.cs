using System.Collections.Generic;

namespace mbi.platform.drawing
{
    /// <summary>The names of the colour roles a drawing uses. A palette gives each its colour: a pack's on the screen, black on paper.</summary>
    public static class DrawingRoles
    {
        /// <summary>Opaque paper behind lettering or a contrasting point on steel.</summary>
        public const string Paper = "drawing.paper";

        /// <summary>The role of a concrete area's fill, apart from its outline, so the dark theme can recess it.</summary>
        public const string ConcreteArea = "drawing.concrete.area";

        /// <summary>Recess concrete fills on screen while keeping the original role for PDF and CAD.</summary>
        public static string ScreenFill(string role) => role == "drawing.concrete" ? ConcreteArea : role;

        /// <summary>The role of a link the canvas draws, such as the failure's way to the log: the brand's link colour.</summary>
        public const string Link = "drawing.link";

        /// <summary>The roles every palette names.</summary>
        public static readonly IReadOnlyList<string> All = new[]
        {
            "drawing.alignment", "drawing.annotation", "drawing.bar", "drawing.bar.1", "drawing.bar.2", "drawing.bar.3",
            "drawing.bar.4", "drawing.concrete", ConcreteArea, "drawing.lap", Link, "drawing.ring", "drawing.section-cut",
            "drawing.spiral", "drawing.structure",
        };
    }
}
