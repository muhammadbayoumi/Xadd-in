using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using mbi.platform.drawing;
using mbi.window.core;
using Oxygen.Tokens;

namespace mbi.gallery
{
    /// <summary>
    /// The drawing canvas as a pane tab's body (#149, C4; design 3.7): the shipped <see cref="DrawingCanvas"/> filling a
    /// plain window, with RebarX's elevation and section, the fake piles on a grid, an empty scene and a failed draw, in
    /// Clay light and Clay dark. The side pane's chrome is W-S6 part 4's, so only the canvas is pictured. It is pictured
    /// at the side pane's narrowest width (<see cref="WindowSizes.SidePaneNarrowest"/>, 280 DIP) and at a wide one.
    /// </summary>
    public static class CanvasScenarios
    {
        public const string Surface = "DrawingCanvas";

        /// <summary>The sizes, in logical pixels: the narrowest side pane, and a pane as wide as a half of a 1,280 DIP window.</summary>
        public static readonly ScenarioSize[] Sizes =
        {
            ScenarioSize.Logical(WindowSizes.SidePaneNarrowest, 480),
            ScenarioSize.Logical(640, 480),
        };

        /// <summary>What a scenario draws: a scene's name and how to make it, or a draw that fails.</summary>
        private static readonly (string Name, Func<Scene> Make, bool Fails)[] Drawings =
        {
            ("rebarx-elevation", () => CanvasScenes.Elevation("gallery"), false),
            ("rebarx-section", () => CanvasScenes.Section("gallery"), false),
            ("piles-on-grid", () => CanvasScenes.PilesOnGrid("gallery"), false),
            ("empty", CanvasScenes.Empty, false),
            ("failed", () => CanvasScenes.PilesOnGrid("gallery"), true),
        };

        public static IEnumerable<Scenario> All()
        {
            foreach (var theme in new[] { ("clay-light", PackRegistry.ClayLight), ("clay-dark", PackRegistry.ClayDark) })
            {
                foreach (var drawing in Drawings)
                {
                    var (name, make, fails) = drawing;
                    Pack pack = theme.Item2;
                    yield return new Scenario(Surface, name + ", " + theme.Item1, Sizes, ShowMode.Modeless,
                        () => Open(fails ? new FailingCanvas() : new DrawingCanvas(), make(), pack), IsSettled, Markers);
                }
            }
        }

        /// <summary>The canvas a scenario's window holds.</summary>
        public static DrawingCanvas CanvasOf(Form form)
        {
            foreach (Control child in form.Controls)
                if (child is DrawingCanvas canvas) return canvas;
            throw new InvalidOperationException("The window holds no canvas.");
        }

        /// <summary>A window holding <paramref name="canvas"/>, filling it, drawing <paramref name="scene"/> in <paramref name="pack"/>'s palette.</summary>
        public static Form Open(DrawingCanvas canvas, Scene scene, Pack pack)
        {
            DrawingPalette palette = DrawingPalettes.From(pack);
            var form = new Form { Text = Surface, ShowInTaskbar = false, BackColor = palette.Background };
            try
            {
                canvas.Dock = DockStyle.Fill;
                canvas.Palette = palette;
                canvas.AccessibleName = "Drawing";
                canvas.Scene = scene;
                form.Controls.Add(canvas);
                // The window gives the canvas its DPI, as the mbi window gives it to every part (design 3.3, rule 8).
                form.HandleCreated += (s, e) => canvas.ApplyDpi(form.DeviceDpi);
                form.DpiChanged += (s, e) => canvas.ApplyDpi(e.DeviceDpiNew);
                return form;
            }
            catch
            {
                canvas.Dispose();
                form.Dispose();
                throw;
            }
        }

        /// <summary>
        /// Shown, as WindowView's scenarios settle: the canvas draws its scene whole on its first paint, with nothing that
        /// changes after. Its paint is not waited for, because a window off the screen of a desktop that is not composed
        /// gets no paint message at all (a desktop of its own, seen 2026-12-18); the capture's PrintWindow and the tests'
        /// DrawToBitmap paint it themselves.
        /// </summary>
        private static bool IsSettled(Form form) => form.Visible;

        private static IEnumerable<Marker> Markers(Form form)
        {
            yield return new Marker("The window", form);
            yield return new Marker("The canvas", CanvasOf(form));
        }

        /// <summary>A canvas whose every draw throws, as a renderer that met a scene it cannot draw: the failure placeholder.</summary>
        private sealed class FailingCanvas : DrawingCanvas
        {
            protected override void PaintScene(Graphics graphics, Scene drawn, ViewTransform through) =>
                throw new InvalidOperationException("The gallery's failing canvas: no scene is drawn.");
        }
    }
}
