using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.modules;
using mbi.window.pages;

namespace mbi.window.web
{
    /// <summary>An open project's frame data. The caller owns the project and its pages.</summary>
    public sealed class FrameProject
    {
        /// <param name="project">The project.</param>
        /// <param name="pages">Its product's pages.</param>
        /// <param name="shapes">The product's mark, as the icon family writes its shapes.</param>
        /// <param name="title">Its title now; its name where this is null.</param>
        /// <param name="ended">Called once after the project leaves the window.</param>
        public FrameProject(IProject project, IProductPages pages, IReadOnlyList<string> shapes, Func<string> title = null, Action ended = null)
        {
            Project = project ?? throw new ArgumentNullException(nameof(project));
            Pages = pages ?? throw new ArgumentNullException(nameof(pages));
            Mark = shapes.Select(Shape).ToArray();
            Title = title ?? (() => Project.Name);
            Ended = ended;
        }

        internal IProject Project { get; }
        internal Func<string> Title { get; set; }
        internal Action Ended { get; }
        internal IProductPages Pages { get; }
        internal IReadOnlyList<JsonText> Mark { get; }

        internal static JsonText Shape(string shape)
        {
            int space = shape?.IndexOf(' ') ?? -1;
            if (space <= 0 || string.IsNullOrWhiteSpace(shape.Substring(space + 1)))
                throw new ArgumentException("A mark needs a shape and its values.", nameof(shape));

            string tag = shape.Substring(0, space);
            string data = shape.Substring(space + 1);
            var fields = new JsonText();
            if (tag == "path" || tag == "polyline")
                fields.Add(tag == "path" ? "d" : "points", data);
            else
            {
                string[] values = data.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                string[] names;
                switch (tag)
                {
                    case "line": names = new[] { "x1", "y1", "x2", "y2" }; break;
                    case "circle": names = new[] { "cx", "cy", "r" }; break;
                    case "rect": names = values.Length == 4 ? new[] { "x", "y", "width", "height" }
                        : new[] { "x", "y", "width", "height", "rx" }; break;
                    default: throw new ArgumentException("Unknown mark shape.", nameof(shape));
                }
                if (values.Length != names.Length)
                    throw new ArgumentException("Wrong number of mark values.", nameof(shape));
                for (int i = 0; i < names.Length; i++) fields.Add(names[i], values[i]);
            }
            return new JsonText().Add("tag", tag).Add("fields", fields);
        }
    }
}
