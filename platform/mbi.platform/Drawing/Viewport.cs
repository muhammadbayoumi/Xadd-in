using System;

namespace mbi.platform.drawing
{
    /// <summary>
    /// A scene drawn on a sheet through a <see cref="PaperTransform"/>, clipped to the transform's rectangle (#1106).
    /// Paper space is a viewport too: see <see cref="PaperSpace"/>.
    /// </summary>
    public sealed class Viewport
    {
        /// <summary>Creates a viewport.</summary>
        /// <param name="id">The viewport's id, once on its sheet.</param>
        /// <param name="scene">The scene the viewport draws.</param>
        /// <param name="transform">Where the scene's points fall on the sheet; it draws y as many times x as the scene.</param>
        /// <exception cref="ArgumentNullException"><paramref name="scene"/> or <paramref name="transform"/> is null.</exception>
        /// <exception cref="ArgumentException">The id is null, empty or white space, or the transform's exaggeration is not the scene's.</exception>
        public Viewport(string id, Scene scene, PaperTransform transform)
        {
            Id = Require.Text(id, nameof(id));
            if (scene == null) throw new ArgumentNullException(nameof(scene));
            if (transform == null) throw new ArgumentNullException(nameof(transform));
            if (transform.VerticalExaggeration != scene.VerticalExaggeration)
                throw new ArgumentException("The viewport draws y " + transform.VerticalExaggeration + " times x, and the scene "
                                            + scene.VerticalExaggeration + " times.", nameof(transform));
            Scene = scene;
            Transform = transform;
        }

        /// <summary>
        /// Paper space: a scene whose coordinates are millimetres from the sheet's lower left corner, drawn at its own size
        /// over the whole sheet, for the frame, tables and notes.
        /// </summary>
        /// <param name="id">The viewport's id, once on its sheet.</param>
        /// <param name="scene">The scene in paper millimetres, at an exaggeration of 1.</param>
        /// <param name="size">The sheet the scene covers.</param>
        /// <exception cref="ArgumentNullException"><paramref name="scene"/> or <paramref name="size"/> is null.</exception>
        /// <exception cref="ArgumentException">The id is null, empty or white space, or the scene's exaggeration is not 1.</exception>
        public static Viewport PaperSpace(string id, Scene scene, SheetSize size)
        {
            if (size == null) throw new ArgumentNullException(nameof(size));
            return new Viewport(id, scene, new PaperTransform(size.Paper, 1, 1, size.Paper.Centre));
        }

        /// <summary>The viewport's id, once on its sheet.</summary>
        public string Id { get; }

        /// <summary>The scene the viewport draws.</summary>
        public Scene Scene { get; }

        /// <summary>Where the scene's points fall on the sheet.</summary>
        public PaperTransform Transform { get; }

        /// <summary>The viewport's rectangle on the sheet, in millimetres: what it draws is clipped to it.</summary>
        public Bounds Paper => Transform.Paper;
    }
}
