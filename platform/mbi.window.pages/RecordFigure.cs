using System;
using mbi.platform;
using mbi.platform.drawing;

namespace mbi.window.pages
{
    /// <summary>A setting's drawing, with one metre per CSS pixel at its intended size.</summary>
    public sealed class RecordFigure
    {
        /// <summary>Creates a drawing in the room from the origin to (width, height).</summary>
        public RecordFigure(Scene scene, double width, double height, string caption, bool toScale)
        {
            Scene = scene ?? throw new ArgumentNullException(nameof(scene));
            if (!(width > 0) || double.IsInfinity(width)) throw new ArgumentException("A figure needs a positive finite width.", nameof(width));
            if (!(height > 0) || double.IsInfinity(height)) throw new ArgumentException("A figure needs a positive finite height.", nameof(height));
            if (string.IsNullOrWhiteSpace(caption)) throw new ArgumentException("A figure needs a caption.", nameof(caption));
            Width = width;
            Height = height;
            Caption = caption;
            ToScale = toScale;
        }

        /// <summary>The shapes to draw.</summary>
        public Scene Scene { get; }

        /// <summary>The room's width in metres.</summary>
        public double Width { get; }

        /// <summary>The room's height in metres.</summary>
        public double Height { get; }

        /// <summary>The words beside the drawing.</summary>
        public string Caption { get; }

        /// <summary>Whether the drawing is to scale.</summary>
        public bool ToScale { get; }

        /// <summary>The mark for shapes that stand for the given setting.</summary>
        public static EntityRef MarkOf(string setting) => new EntityRef("setting", setting);
    }
}
