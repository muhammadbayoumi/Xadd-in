using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using mbi.platform.hosting;

namespace mbi.gallery
{
    /// <summary>How the product shows a surface: a dialog waits for its answer, a window does not.</summary>
    public enum ShowMode
    {
        Modal,
        Modeless
    }

    /// <summary>
    /// One size a scenario is drawn at. <see cref="Content"/> is the size the surface gives itself (a dialog:
    /// design profile, section 4); <see cref="Logical"/> is a client size in logical pixels, which the harness sets at the
    /// window's own DPI; any other size is the window's client size at 100 %.
    /// </summary>
    public sealed class ScenarioSize
    {
        public static readonly ScenarioSize Content = new ScenarioSize("content", null);

        public ScenarioSize(string name, Size? clientSize)
        {
            if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("A size needs a name.", nameof(name));
            Name = name;
            ClientSize = clientSize;
        }

        /// <summary>
        /// A client size in logical pixels, named "<paramref name="width"/>x<paramref name="height"/>": for a Per Monitor
        /// v2 window, whose breakpoints are in logical pixels, so it is pictured at the same logical size at every DPI.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">A side is not over 0.</exception>
        public static ScenarioSize Logical(int width, int height)
        {
            if (width <= 0) throw new ArgumentOutOfRangeException(nameof(width), width, "A side is over 0.");
            if (height <= 0) throw new ArgumentOutOfRangeException(nameof(height), height, "A side is over 0.");
            return new ScenarioSize(width + "x" + height, null) { LogicalSize = new Size(width, height) };
        }

        public string Name { get; }

        /// <summary>The client size in logical pixels for a <see cref="Logical"/> size; null otherwise.</summary>
        public Size? LogicalSize { get; private set; }

        /// <summary>
        /// A <see cref="Logical"/> size in device pixels at <paramref name="dpi"/>: the fewest that hold the whole of it,
        /// so the window's logical size, rounded down as the window rounds it, is exactly the size.
        /// </summary>
        /// <exception cref="InvalidOperationException">The size is not a logical one.</exception>
        public Size PixelsAt(int dpi)
        {
            if (!LogicalSize.HasValue) throw new InvalidOperationException("Only a logical size scales by DPI.");
            return new Size(Holding(LogicalSize.Value.Width, dpi), Holding(LogicalSize.Value.Height, dpi));
        }

        private static int Holding(int logical, int dpi) => (int)Math.Ceiling(logical * (double)dpi / DpiScale.Default);

        /// <summary>
        /// Null for <see cref="Content"/> and for a <see cref="Logical"/> size; otherwise the client size the harness sets
        /// before showing.
        /// </summary>
        public Size? ClientSize { get; }

        public override string ToString() => Name;
    }

    /// <summary>An element that gets a numbered marker in the capture and a row on the marker sheet.</summary>
    public sealed class Marker
    {
        public Marker(string element, Control control)
        {
            if (string.IsNullOrWhiteSpace(element)) throw new ArgumentException("A marker names its element.", nameof(element));
            Element = element;
            Control = control ?? throw new ArgumentNullException(nameof(control));
        }

        /// <summary>
        /// A marker on a part of a control that is no control of its own, such as a grid's cell: <paramref name="area"/>
        /// gives the part in the control's client coordinates once the surface is shown.
        /// </summary>
        public Marker(string element, Control control, Func<Rectangle> area) : this(element, control)
        {
            Area = area ?? throw new ArgumentNullException(nameof(area));
        }

        /// <summary>The part of the control the marker points at, or null for the whole control.</summary>
        public Func<Rectangle> Area { get; }

        /// <summary>
        /// #1377's mock: the number its disc and the marker sheet show, a row of the study's reference sheet, so the same
        /// element has the same number in every picture; null for its place in the list.
        /// </summary>
        public int? Number { get; set; }

        /// <summary>What the owner calls it on the sheet: "Button OK (default)".</summary>
        public string Element { get; }

        public Control Control { get; }

        /// <summary>The control's type as the sheet prints it.</summary>
        public string Type => Control.GetType().Name;
    }

    /// <summary>
    /// The scenario contract (#142): one named state of one surface, the unit the picker opens, the capture
    /// copies from the screen and the tests open, settle and close. One catalogue feeds all three, so a state
    /// that breaks turns CI red instead of rotting between two design reviews (harness-study 7).
    /// </summary>
    public sealed class Scenario
    {
        private readonly Func<Form> _open;
        private readonly Func<Form, bool> _isSettled;
        private readonly Func<Form, IEnumerable<Marker>> _markers;
        private readonly Action<Form> _arrange;

        public Scenario(
            string surface,
            string state,
            IReadOnlyList<ScenarioSize> sizes,
            ShowMode showMode,
            Func<Form> open,
            Func<Form, bool> isSettled,
            Func<Form, IEnumerable<Marker>> markers,
            Action<Form> arrange = null)
        {
            if (string.IsNullOrWhiteSpace(surface)) throw new ArgumentException("A scenario names its surface.", nameof(surface));
            if (string.IsNullOrWhiteSpace(state)) throw new ArgumentException("A scenario names its state.", nameof(state));
            if (sizes == null || sizes.Count == 0) throw new ArgumentException("A scenario has at least one size.", nameof(sizes));

            Surface = surface;
            State = state;
            Sizes = sizes;
            ShowMode = showMode;
            _open = open ?? throw new ArgumentNullException(nameof(open));
            _isSettled = isSettled ?? throw new ArgumentNullException(nameof(isSettled));
            _markers = markers ?? throw new ArgumentNullException(nameof(markers));
            _arrange = arrange;
        }

        /// <summary>
        /// Puts a built surface in the scenario's state once it has its size, as a user would, such as a toggle pressed: a
        /// state that depends on the size is reached only at it. Nothing for a scenario that needs no step.
        /// </summary>
        public void Arrange(Form form) => _arrange?.Invoke(form);

        public string Surface { get; }

        public string State { get; }

        /// <summary>"ModernDialog / Info": unique in the catalogue, and the name a test reports.</summary>
        public string Id => Surface + " / " + State;

        public IReadOnlyList<ScenarioSize> Sizes { get; }

        /// <summary>
        /// "Info", or "Sample 1, typical" for a scenario drawn at several sizes: the picker's entry, the picture's
        /// file name and the marker sheet's heading all read it.
        /// </summary>
        public string Label(ScenarioSize size) => Sizes.Count > 1 ? State + ", " + size.Name : State;

        public ShowMode ShowMode { get; }

        /// <summary>Builds the surface through its public API, with its data, and does not show it.</summary>
        public Form Open() => _open();

        /// <summary>
        /// True once the shown surface has stopped changing on its own (a fade-in finished), so a picture or a
        /// check taken now is the one the user sees.
        /// </summary>
        public bool IsSettled(Form form) => _isSettled(form);

        /// <summary>The elements that get markers, in marker order.</summary>
        public IReadOnlyList<Marker> Markers(Form form) => new List<Marker>(_markers(form));

        public override string ToString() => Id;
    }
}
