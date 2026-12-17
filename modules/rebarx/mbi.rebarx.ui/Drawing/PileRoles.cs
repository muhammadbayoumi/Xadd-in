using System;
using System.Collections.Generic;
using System.Linq;
using mbi.rebarx.core;

namespace mbi.rebarx.ui.drawing
{
    /// <summary>
    /// The drawing roles RebarX's scenes name (#231): one layer per role, and which bar size takes which bar role.
    /// </summary>
    public static class PileRoles
    {
        /// <summary>The pile's concrete.</summary>
        public const string Concrete = "drawing.concrete";

        /// <summary>MOCK (#149 stage 5 fix round, #674): the concrete's area fill, apart from its outline, so dark can recess it.</summary>
        public const string ConcreteArea = "drawing.concrete.area";

        /// <summary>The spiral.</summary>
        public const string Spiral = "drawing.spiral";

        /// <summary>The stiffener rings.</summary>
        public const string Ring = "drawing.ring";

        /// <summary>The stretches where a bar line's bars overlap.</summary>
        public const string Lap = "drawing.lap";

        /// <summary>The marks where a section is cut.</summary>
        public const string SectionCut = "drawing.section-cut";

        /// <summary>The texts: the levels, the sections' letters, the zones and the title.</summary>
        public const string Annotation = "drawing.annotation";

        private const string BarPrefix = "drawing.bar.";
        private const int MostBarRoles = 4;

        /// <summary>
        /// The role of a pile type's longitudinal bars of one size: the type's sizes, largest first, take drawing.bar.1 to
        /// drawing.bar.4, and a fifth or smaller size takes drawing.bar.4 too.
        /// </summary>
        /// <param name="type">The pile type's schedule.</param>
        /// <param name="bar">A bar diameter, mm.</param>
        /// <exception cref="ArgumentNullException"><paramref name="type"/> is null.</exception>
        /// <exception cref="ArgumentException">No longitudinal bar of the type has that size.</exception>
        public static string Bar(PileTypeSchedule type, double bar)
        {
            if (type == null) throw new ArgumentNullException(nameof(type));
            int index = Sizes(type).IndexOf(bar);
            if (index < 0) throw new ArgumentException("No longitudinal bar of the type has that size.", nameof(bar));
            return Role(index);
        }

        /// <summary>
        /// The type's bar roles, drawing.bar.1 first and each once: the order its bar layers come in.
        /// </summary>
        internal static IReadOnlyList<string> BarRoles(PileTypeSchedule type)
        {
            return Sizes(type).Select((size, index) => Role(index)).Distinct().ToList();
        }

        /// <summary>
        /// Each of the type's longitudinal bar sizes with the role it takes, as <see cref="Bar"/> gives it, read from the
        /// type's bar lines once: a drawing that asks for many of the type's bars looks their roles up here, rather than
        /// ask <see cref="Bar"/>, which reads the lines again for each.
        /// </summary>
        internal static IReadOnlyDictionary<double, string> BarRolesBySize(PileTypeSchedule type)
        {
            List<double> sizes = Sizes(type);
            var roles = new Dictionary<double, string>();
            for (int index = 0; index < sizes.Count; index++) roles.Add(sizes[index], Role(index));
            return roles;
        }

        /// <summary>The type's longitudinal bar sizes, largest first.</summary>
        private static List<double> Sizes(PileTypeSchedule type)
        {
            return type.Lines.SelectMany(line => line.Bars).Select(bar => bar.Bar).Distinct().OrderByDescending(bar => bar).ToList();
        }

        /// <summary>The role of the size at an index among the type's sizes, largest first.</summary>
        private static string Role(int index)
        {
            return BarPrefix + Math.Min(index + 1, MostBarRoles);
        }
    }
}
