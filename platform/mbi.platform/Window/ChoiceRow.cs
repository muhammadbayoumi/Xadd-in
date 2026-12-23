using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using mbi.platform.designsystem;
using mbi.platform.drawing;
using mbi.platform.hosting;
using Oxygen.Tokens;

namespace mbi.platform.window
{
    /// <summary>
    /// How a <see cref="ChoiceRow"/> draws its choices: the three looks of #1299's stage 3, point 1, drawn for the owner side
    /// by side. Each is drawn over native radio buttons, so the keyboard, focus and UI Automation stay Windows' own. Only until
    /// the owner chooses: the chosen look then stays, and this goes with the two others.
    /// </summary>
    public enum ChoiceRowLook
    {
        /// <summary>
        /// Concept v26's group (<c>.seg15</c>, review-v26.html lines 24-25): one edge in <c>input</c>, the chosen choice filled
        /// with <c>foreground</c> and its words in <c>background</c>, the others' words in <c>muted-foreground</c>.
        /// </summary>
        A,

        /// <summary>
        /// Claude's segmented control: a <c>muted</c> track, the chosen choice raised on <c>card</c> with an edge in
        /// <c>border-control-hover</c>, so the choice clears 3:1 (stage 3, point 1).
        /// </summary>
        B,

        /// <summary>Windows' own push-like radio buttons (<see cref="FlatStyle.System"/>), which need no exception.</summary>
        C,
    }

    /// <summary>One choice of a <see cref="ChoiceRow"/>: its words, and why it carries the error glyph, where it does.</summary>
    public sealed class ChoiceRowItem
    {
        /// <summary>Makes a choice.</summary>
        /// <param name="text">Its words, which are also its name in UI Automation.</param>
        /// <param name="error">
        /// Why it carries Windows' error glyph, in the words its tooltip says; null or blank where it carries none.
        /// </param>
        /// <exception cref="ArgumentException"><paramref name="text"/> is null, empty or white space.</exception>
        public ChoiceRowItem(string text, string error = null)
        {
            if (string.IsNullOrWhiteSpace(text)) throw new ArgumentException("A choice has words.", nameof(text));
            Text = text;
            Error = string.IsNullOrWhiteSpace(error) ? null : error;
        }

        /// <summary>The choice's words.</summary>
        public string Text { get; }

        /// <summary>Why the choice carries the error glyph, or null where it carries none.</summary>
        public string Error { get; }
    }

    /// <summary>
    /// One part of the line under a <see cref="ChoiceRow"/>: words, then a value. The value takes its kind's look, as the
    /// tables draw a value of that kind (#1377 Q1 A, -7954919905):
    /// - a typed value is upright, in the grid's text colour, <c>foreground</c>;
    /// - a value worked out is italic, as a derived column's are;
    /// - another table's value taken as it is is italic and lighter, with «↓» after it.
    /// The words around the values are drawn in the line's colour. The row puts « · » between parts.
    /// </summary>
    public sealed class ChoiceRowRun
    {
        /// <summary>Makes a part of the line.</summary>
        /// <param name="words">What comes before the value, such as "cover "; may be empty.</param>
        /// <param name="value">The value, such as "75 mm"; may be empty.</param>
        /// <param name="kind">
        /// Where the value comes from where nobody typed it (<see cref="FallbackKind"/>): another table's value taken as it is,
        /// or a value worked out. Null draws the value as a typed one.
        /// </param>
        /// <param name="description">
        /// What the value's own cell says of it besides the value, such as where a value nobody typed comes from
        /// (<see cref="BlankFallback.Description"/>, <see cref="DerivedColumn.Description"/>). A screen reader hears it after
        /// the value, as it hears a cell's (#1299 stage 5 round 6). Null or empty says nothing more.
        /// </param>
        /// <exception cref="ArgumentException">
        /// Both <paramref name="words"/> and <paramref name="value"/> are empty, or a <paramref name="description"/> is
        /// given with no value to describe.
        /// </exception>
        public ChoiceRowRun(string words, string value = null, FallbackKind? kind = null, string description = null)
        {
            Words = words ?? string.Empty;
            Value = value ?? string.Empty;
            if (Words.Length + Value.Length == 0) throw new ArgumentException("A part of the line has words or a value.", nameof(words));
            Kind = kind;
            Description = string.IsNullOrEmpty(description) ? null : description;
            if (Description != null && Value.Length == 0)
                throw new ArgumentException("A part's description says what its cell says of its value, so it needs a value.", nameof(description));
        }

        /// <summary>What comes before the value.</summary>
        public string Words { get; }

        /// <summary>The value.</summary>
        public string Value { get; }

        /// <summary>Where the value comes from where nobody typed it, which decides its look; null for a typed value.</summary>
        public FallbackKind? Kind { get; }

        /// <summary>What the value's own cell says of it besides the value, or null where it says nothing more.</summary>
        public string Description { get; }

        /// <summary>
        /// The part as a screen reader reads it: its words and value, a value without its mark, as a cell's; then, after a
        /// comma, what the value's cell says of it (<see cref="Description"/>), where Narrator pauses as it does between a
        /// cell's value and its description (#1299 stage 5 round 6).
        /// </summary>
        public override string ToString() => Description == null ? Words + Value : Words + Value + ", " + Description;
    }

    /// <summary>
    /// One piece of the line under a <see cref="ChoiceRow"/> as the row draws it, for tests: its words, a value's mark
    /// included; whether they are italic; their colour; and where they go, in the row's coordinates.
    /// </summary>
    internal readonly struct ChoiceRowPiece
    {
        internal ChoiceRowPiece(string text, bool italic, Color colour, Rectangle box)
        {
            Text = text;
            Italic = italic;
            Colour = colour;
            Box = box;
        }

        internal string Text { get; }

        internal bool Italic { get; }

        internal Color Colour { get; }

        internal Rectangle Box { get; }
    }

    /// <summary>
    /// The colours a <see cref="ChoiceRow"/> is drawn in: one Oxygen pack's roles, each laid over what is under it, because
    /// GDI+ fills opaque, as <see cref="WindowTheme"/> lays the frame's. Which role each part takes is listed on #1299's
    /// reference map (stage 2, rows 5 to 11) and in stage 3, point 1. A Windows contrast theme takes Windows' own colours
    /// (<see cref="Contrast"/>), as the profile keeps contrast themes native (section 3).
    /// </summary>
    public sealed class ChoiceRowColours
    {
        private ChoiceRowColours(Color background, Color words, Color strong, Color edge, Color chosenFill, Color chosenWords,
            Color hover, Color hoverWords, Color track, Color trackWords, Color raised, Color raisedEdge, Color raisedWords,
            Color focus, bool contrast)
        {
            Background = background; Words = words; Strong = strong; Edge = edge; ChosenFill = chosenFill;
            ChosenWords = chosenWords; Hover = hover; HoverWords = hoverWords; Track = track; TrackWords = trackWords;
            Raised = raised; RaisedEdge = raisedEdge; RaisedWords = raisedWords; Focus = focus; IsContrast = contrast;
        }

        /// <summary>Makes the row's colours from one of Oxygen's packs.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="pack"/> is null.</exception>
        public static ChoiceRowColours From(Pack pack)
        {
            if (pack == null) throw new ArgumentNullException(nameof(pack));
            var t = new WinFormsColors(pack.Colors);
            Color bg = t.Background;
            Color hover = PackColours.Over(bg, t.Accent);
            Color track = PackColours.Over(bg, t.Muted);
            Color raised = PackColours.Over(track, t.Card);
            return new ChoiceRowColours(
                bg,
                // The label, the line and a choice at rest: Supabase's text-foreground-light (FormLabel and FormDescription,
                // form.tsx@86c813ec:103 and 144; toggle.tsx@86c813ec:10), which compat.css@86c813ec:16 maps to
                // muted-foreground.
                PackColours.Over(bg, t.MutedForeground),
                PackColours.Over(bg, t.Foreground),
                // A's edge: the toggle's border-control (toggle.tsx@86c813ec:16), the pack's input, raised to 3:1 by Oxygen
                // 0018 and 0023 (reference map row 8).
                PackColours.Over(bg, t.Input),
                // A's chosen choice: concept v26's pressed button, background:var(--fg); color:var(--bg) (review-v26.html line 25).
                PackColours.Over(bg, t.Foreground),
                bg,
                // A's hover and press: accent, the window's own (WindowTheme.Hover; the toggle's hover:bg-accent).
                hover,
                PackColours.Over(hover, t.Foreground),
                // B's track and its raised choice (stage 3, point 1): muted and card, with an edge in border-control-hover.
                track,
                PackColours.Over(track, t.MutedForeground),
                raised,
                PackColours.Over(track, t.BorderControlHover),
                PackColours.Over(raised, t.Foreground),
                // The keyboard's ring: the window's (WindowTheme.Focus, #149).
                PackColours.Over(bg, t.Ring),
                false);
        }

        /// <summary>Windows' own colours, for a contrast theme: the chosen choice in Highlight, the rest in WindowText.</summary>
        public static ChoiceRowColours Contrast() => new ChoiceRowColours(
            SystemColors.Window, SystemColors.WindowText, SystemColors.WindowText, SystemColors.WindowText,
            SystemColors.Highlight, SystemColors.HighlightText,
            // No fill under the pointer: Highlight there would read as chosen.
            SystemColors.Window, SystemColors.WindowText,
            SystemColors.Window, SystemColors.WindowText, SystemColors.Highlight, SystemColors.WindowText, SystemColors.HighlightText,
            SystemColors.WindowText, true);

        /// <summary><c>background</c>: the row's ground.</summary>
        public Color Background { get; }
        /// <summary><c>muted-foreground</c>: the label, the line, and A's choices at rest.</summary>
        public Color Words { get; }
        /// <summary><c>foreground</c>: B's choice under the pointer.</summary>
        public Color Strong { get; }
        /// <summary><c>input</c>: A's edge.</summary>
        public Color Edge { get; }
        /// <summary><c>foreground</c>: A's chosen choice's fill.</summary>
        public Color ChosenFill { get; }
        /// <summary><c>background</c>: A's chosen choice's words.</summary>
        public Color ChosenWords { get; }
        /// <summary><c>accent</c>: A's choice under the pointer or pressed.</summary>
        public Color Hover { get; }
        /// <summary><c>foreground</c> over <see cref="Hover"/>.</summary>
        public Color HoverWords { get; }
        /// <summary><c>muted</c>: B's track.</summary>
        public Color Track { get; }
        /// <summary><c>muted-foreground</c> over the track: B's choices at rest.</summary>
        public Color TrackWords { get; }
        /// <summary><c>card</c> over the track: B's chosen choice.</summary>
        public Color Raised { get; }
        /// <summary><c>border-control-hover</c>: B's chosen choice's edge.</summary>
        public Color RaisedEdge { get; }
        /// <summary><c>foreground</c>: B's chosen choice's words.</summary>
        public Color RaisedWords { get; }
        /// <summary><c>ring</c>: the keyboard's ring.</summary>
        public Color Focus { get; }
        /// <summary>Whether these are Windows' contrast colours: both drawn looks then draw as A does.</summary>
        public bool IsContrast { get; }
    }

    /// <summary>
    /// A row that chooses one of a few choices, such as Cage's pile type (#1299 part c): its label, the choices as a segmented
    /// row that wraps onto more lines in their order, and a line under them that describes the chosen one. Each choice is a
    /// native <see cref="RadioButton"/> (<see cref="Appearance.Button"/>), so Tab enters on the chosen one, the arrows move
    /// the choice and choose it, wrapping at the ends, and UI Automation reads a group named by the label holding radio
    /// buttons named by their words. The window makes it (<see cref="IShellContext.CreateChoiceRow"/>) and draws it again at
    /// each theme and DPI; the module docks it and fills it. With no choice to make, it says why in place of the choices
    /// (<see cref="SetNote"/>). It tells the page's legend line which kinds of value its line shows
    /// (<see cref="IShowsValueKinds"/>, #1596). UI thread only.
    /// </summary>
    public sealed class ChoiceRow : Control, IShowsValueKinds
    {
        // The sizes, in DIP, each from the reference map of #1299 (stage 2) unless said otherwise. Concept v26 is the floor of
        // RebarX's content (the owner, #1644 -7968946962 and -7970010243): where its row measures otherwise, the row takes
        // v26's, row by row of #1644's checklist (CG rows; #1299 stage 5 round 7, -7975079537).
        // A choice is 28 high, with 8 on each side of its words, which are 12 (row 6: LangSelector.tsx@86c813ec:68,
        // h-7 px-2 text-xs; Claude's 28, measured). Concept v26's group is 28 too, its buttons 26 inside its edge, and its
        // words 12.5, within a pixel of 12 at 150 % (#1644 CG-S4, CG-T2).
        private const int ChoiceHeight = 28;
        // A choice is never narrower than it is high. WCAG 2.2's 2.5.8 asks a target of 24 by 24 at least, and A's and B's
        // choices touch, so no spacing makes up for a narrow one: a one-letter mark made a choice 19 to 23 wide (stage 5
        // round 2, should fix 2). The study's own value; Supabase's toggle sets no width.
        private const int MinWidth = ChoiceHeight;
        private const int ChoicePadding = 8;
        // A's choices have concept v26's 12 on each side of their words, its group's buttons' padding 4 / 12 (#1644 CG-S4,
        // CG-A5). B and C keep the 8 above.
        private const int GroupPadding = 12;
        private const int ChoiceText = 12;
        // The corners: rounded-md (row 7: toggle.tsx@86c813ec:10).
        private const int Radius = 6;
        // The label and the line: concept v26's secondary text, 12.5, the row's label (.sub) and the card's sub line under it
        // (#1644 CG-T1, CG-09). They were text-sm, 14 (FormLabel and FormDescription, form.tsx@86c813ec:103 and 144). A font
        // takes a part of a pixel, and Windows draws it at the whole pixel above: 13 px at 100 %, 19 at 150 %.
        private const float WordsText = 12.5f;
        // Between the label and the choices: concept v26's row, gap 10 (review-v26.html line 25; #1644 CG-S3).
        private const int LabelGap = 10;
        // Between wrapped lines of choices, and between C's buttons: the toggle group's gap-1 (toggle-group.tsx@86c813ec:22).
        private const int Gap = 4;
        // The choices take at most this many lines. More scroll inside the row with Windows' own scrollbar, and the chosen one
        // is kept in view. This bound is the study's own (stage 5, must fix 3): 100 types once took about 8 lines and left
        // the tables about 56 DIP at the window's smallest size.
        private const int MaxLines = 2;
        // A choice is never wider than this, its words cut with an ellipsis and whole in its tooltip (point 2). The session's
        // own value, put to the owner with the mock: three long marks still fit beside the label at the window's smallest
        // width (WindowSizes.SidebarHiddenUpTo).
        private const int Cap = 160;
        // Between the error glyph and the words: the session's own, as a table's glyph sits beside its text.
        private const int GlyphGap = 4;
        // Above the choices and below the row: the tables' caption rhythm (TableView.LookCaption: 8 above, 4 below), so the
        // row sits as a caption does over the first table.
        private const int Above = 8;
        private const int Below = 4;
        // Between the choices and the line under them: the session's own, half the space above.
        private const int LineGap = 4;
        // B's raised choice sits this far inside the track: the study's own value, since no record measures Claude's control
        // (stage 5).
        private const int Inset = 2;
        // The keyboard's ring, and the band of the ground between it and the choice: the canvas's ring over its halo, read
        // from the canvas (DrawingCanvas.FocusRingDip and FocusHaloDip, the owner's answer on #149 -7800403240), so the two
        // cannot part. Supabase's toggle has the same shape, ring-2 and ring-offset-2 in the background (row 11:
        // toggle.tsx@86c813ec:10, utilities.css@86c813ec:196-198), and Claude's measured ring the same offset of 2 (#887
        // -7881855932; its 1 px gives way to #149's 2 DIP). The window's other rings, the tree's, the strips' and the close
        // button's, are a bare ring at offset 0 (#1542); on A's chosen fill a bare ring is under 3:1, so the row takes the
        // canvas's form. Both are whole DIPs: a part of one would be cut here, and the row's ring test fails then. The band
        // was 1 DIP, after WinUI's focus visual (stage 5 round 3).
        private const int FocusRing = (int)DrawingCanvas.FocusRingDip;
        private const int FocusOffset = (int)DrawingCanvas.FocusHaloDip;

        private const string Separator = " \u00b7 ";

        private const TextFormatFlags OneLine =
            TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding;

        private const TextFormatFlags Wrap =
            TextFormatFlags.NoPrefix | TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.NoPadding;

        // Windows' error glyph, the one the tables mark a row with (DataGridView's, #147 item 4, the owner's «دائرة Windows»).
        private static readonly Lazy<Bitmap> ErrorGlyph = new Lazy<Bitmap>(LoadErrorGlyph);
        private static readonly object ErrorGlyphLock = new object();

        private readonly List<Segment> _segments = new List<Segment>();
        // The choices sit in this area, which shows at most MaxLines of them. The scrollbar beside it is Windows' own, and is
        // the row's child, not the area's, so the arrows move only among the choices: ProcessArrowKey cycles within the
        // focused control's parent.
        private readonly ChoiceArea _area;
        private readonly ChoiceBar _bar;
        // How far the choices are scrolled, in pixels from their first line.
        private int _scrollTop;
        // While the row sets the scrollbar itself, so that its ValueChanged lays nothing out again.
        private bool _scrolling;
        // Whether the choices pass MaxLines, so they scroll: kept here, as a part's Visible is false while the row is not shown.
        private bool _scrolls;
        // The choice kept in view at each layout, as little scrolling as that takes, until the user scrolls: the chosen one the
        // host sets, or the one the focus moves to. -1 for none.
        private int _reveal = -1;
        private IControlThemeApi _themeApi;
        // Whether Windows' own parts are asked for their dark look: a dark pack, never a contrast theme (as TableEditor's).
        private bool _darkNative;
        private readonly ToolTip _tips = new ToolTip();
        private readonly List<Placed> _placed = new List<Placed>();
        private IReadOnlyList<ChoiceRowRun> _line = new ChoiceRowRun[0];
        private string _note;
        private ChoiceRowLook _look = ChoiceRowLook.A;
        private ChoiceRowColours _colours;
        // The looks of the line's values, the tables' own (#1377 Q1 A): the row decides none of its own.
        private TableEditorColours _values;
        private int _dpi;
        private Font _words;
        private Font _italic;
        private Font _choiceFont;
        private Bitmap _glyph;
        // The row measures its words through this surface, as SceneRenderer does: TextRenderer's overload with no device
        // context ignores NoPadding on .NET Framework, and adds Windows' text padding to each measure (13 px at 21 px,
        // measured), which the row's words are drawn without.
        private readonly Bitmap _measureSurface = new Bitmap(1, 1);
        private readonly Graphics _measuring;
        private Rectangle _labelBox;
        private Rectangle _noteBox;
        // Choices and the chosen one set by the module, not chosen by the user: no Chose for them.
        private bool _updating;

        /// <summary>
        /// Makes a row in Clay light at 96 DPI, for a host with no window (tests). A module asks the window for one
        /// (<see cref="IShellContext.CreateChoiceRow"/>), which draws it in the window's colours and at its DPI.
        /// </summary>
        /// <exception cref="ArgumentException"><paramref name="label"/> is null, empty or white space.</exception>
        public ChoiceRow(string label) : this(label, WindowTheme.From(PackRegistry.ClayLight), DpiScale.Default)
        {
        }

        internal ChoiceRow(string label, WindowTheme theme, int dpi)
        {
            if (string.IsNullOrWhiteSpace(label)) throw new ArgumentException("A choice row has a label.", nameof(label));
            if (theme == null) throw new ArgumentNullException(nameof(theme));
            Label = label;
            _measuring = Graphics.FromImage(_measureSurface);
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                     | ControlStyles.ResizeRedraw, true);
            // The row itself takes no focus: its choices do.
            SetStyle(ControlStyles.Selectable, false);
            TabStop = false;
            // A group named by its label (reference map row 4; concept v26's role=group aria-label).
            AccessibleRole = AccessibleRole.Grouping;
            AccessibleName = label;
            _tips.ShowAlways = true;
            // A tooltip stays while the pointer rests on its choice, up to the longest Windows keeps one, 32767 ms, where its
            // default is 5 s; it goes when the pointer leaves, on a press, and on Escape (Segment.ProcessDialogKey), as WCAG
            // 1.4.13 asks of content that opens over others (stage 5 round 2, should fix 1).
            _tips.AutoPopDelay = short.MaxValue;
            _area = new ChoiceArea(this) { Visible = false };
            _bar = new ChoiceBar(this) { Visible = false };
            _bar.ValueChanged += OnBarMoved;
            Controls.Add(_area);
            Controls.Add(_bar);
            TakeDpi(dpi);
            ApplyTheme(theme);
        }

        /// <summary>
        /// The host's seam for Windows' own parts of the row. In a dark pack it gives Explorer's dark theme to the choices'
        /// scrollbar, and in look C to the buttons Windows draws (stage 5, must fix 1). The window gives it the seam its tables
        /// take (<see cref="WindowView.CreateChoiceRow"/>). Without one, the parts keep Windows' default.
        /// </summary>
        internal IControlThemeApi ThemeApi
        {
            get => _themeApi;
            set
            {
                _themeApi = value;
                AskForNativeParts();
            }
        }

        /// <summary>The row's label, which also names its group in UI Automation.</summary>
        public string Label { get; }

        /// <summary>
        /// How the choices are drawn (stage 3, point 1): A, B or C. Only until the owner chooses; then this goes.
        /// </summary>
        public ChoiceRowLook Look
        {
            get => _look;
            set
            {
                if (!Enum.IsDefined(typeof(ChoiceRowLook), value)) throw new ArgumentOutOfRangeException(nameof(value));
                if (_look == value) return;
                _look = value;
                foreach (Segment segment in _segments) TakeLook(segment);
                Lay();
                Invalidate(true);
            }
        }

        /// <summary>The choices now shown, in their order; none while the row shows a note.</summary>
        public IReadOnlyList<ChoiceRowItem> Items => _segments.Select(s => s.Item).ToList();

        /// <summary>The chosen choice's words, or null where none is chosen.</summary>
        public string Chosen => _segments.FirstOrDefault(s => s.Checked)?.Item.Text;

        /// <summary>Why there is no choice to make, as the row says it in place of the choices; null while it shows choices.</summary>
        public string Note => _note;

        /// <summary>The line under the choices, part by part; empty where there is none.</summary>
        public IReadOnlyList<ChoiceRowRun> Line => _line;

        /// <summary>
        /// Whether the line shows an inherited value and a derived one now (#1377 Q1 A), for the page's legend line
        /// (<see cref="TableView.MakeLegend"/>, #1596): a value drawn in that kind's look. A part with no value shows neither,
        /// as a blank cell does, and so does a row with no line.
        /// </summary>
        public void KindsShown(out bool inherited, out bool derived)
        {
            inherited = _line.Any(r => r.Value.Length > 0 && KindOf(r.Kind) == ValueKind.Inherited);
            derived = _line.Any(r => r.Value.Length > 0 && KindOf(r.Kind) == ValueKind.Derived);
        }

        /// <summary>
        /// The kinds of value the line shows may have changed (#1596): raised after each <see cref="SetLine"/>, as a table
        /// raises it after each read.
        /// </summary>
        public event EventHandler KindsChanged;

        /// <summary>
        /// The user chose a choice, with the pointer or the keyboard: <see cref="Chosen"/> holds it. Never raised for what
        /// <see cref="SetChoices"/> sets.
        /// </summary>
        public event EventHandler Chose;

        /// <summary>
        /// Shows <paramref name="items"/>, in their order, with <paramref name="chosen"/> chosen. The choices already shown are
        /// given their new words in place, so a choice the keyboard is on keeps the focus; when the row held the focus, the
        /// chosen choice has it after. Raises no <see cref="Chose"/>.
        /// </summary>
        /// <param name="items">The choices; at least one.</param>
        /// <param name="chosen">The words of the chosen one, matched exactly; null to choose none.</param>
        /// <exception cref="ArgumentNullException"><paramref name="items"/> is null, or holds null.</exception>
        /// <exception cref="ArgumentException">
        /// <paramref name="items"/> is empty, or <paramref name="chosen"/> is not the words of one of them.
        /// </exception>
        public void SetChoices(IReadOnlyList<ChoiceRowItem> items, string chosen)
        {
            if (items == null || items.Any(i => i == null)) throw new ArgumentNullException(nameof(items));
            if (items.Count == 0) throw new ArgumentException("A choice row shows at least one choice; SetNote says why it has none.", nameof(items));
            if (chosen != null && !items.Any(i => string.Equals(i.Text, chosen, StringComparison.Ordinal)))
                throw new ArgumentException("The chosen one is not among the choices.", nameof(chosen));
            // The same choices again change nothing, the focus included: what the user just chose comes back this way, from
            // inside the radio button's own Enter while an arrow moves the focus.
            if (_note == null && Shows(items, chosen)) return;
            bool hadFocus = ContainsFocus;
            _updating = true;
            try
            {
                for (int i = 0; i < items.Count; i++)
                {
                    Segment segment = i < _segments.Count ? _segments[i] : Add();
                    segment.Item = items[i];
                    segment.AccessibleName = items[i].Text;
                    segment.AccessibleDescription = items[i].Error;
                }
                for (int i = 0; i < items.Count; i++)
                    _segments[i].Checked = chosen != null && string.Equals(items[i].Text, chosen, StringComparison.Ordinal);
                // Tab enters on the chosen choice, or on the first while none is chosen (APG radio group; WinForms keeps one
                // tab stop among radio buttons, which a choice added since must not undo).
                Segment entry = _segments.Take(items.Count).FirstOrDefault(s => s.Checked) ?? _segments[0];
                for (int i = 0; i < items.Count; i++) _segments[i].TabStop = ReferenceEquals(_segments[i], entry);
                // The focus moves to the chosen choice before a choice it was on goes, so it never passes through the tables.
                if (hadFocus) entry.Focus();
                while (_segments.Count > items.Count)
                {
                    Segment gone = _segments[_segments.Count - 1];
                    _segments.RemoveAt(_segments.Count - 1);
                    gone.Dispose();
                }
                _note = null;
            }
            finally
            {
                _updating = false;
            }
            Describe();
            // The chosen choice is kept in view, on a line the row scrolls to as well (stage 5, must fix 3).
            _reveal = _segments.FindIndex(s => s.Checked);
            Lay();
            Invalidate(true);
        }

        // Whether the row shows these choices, in this order, with these words and errors, and this one chosen.
        private bool Shows(IReadOnlyList<ChoiceRowItem> items, string chosen)
        {
            if (items.Count != _segments.Count) return false;
            for (int i = 0; i < items.Count; i++)
            {
                ChoiceRowItem shown = _segments[i].Item;
                if (shown == null || !string.Equals(shown.Text, items[i].Text, StringComparison.Ordinal)
                    || !string.Equals(shown.Error, items[i].Error, StringComparison.Ordinal)
                    || _segments[i].Checked != string.Equals(items[i].Text, chosen, StringComparison.Ordinal)) return false;
            }
            return true;
        }

        /// <summary>
        /// Shows why there is no choice to make, beside the label in place of the choices, such as a table that could not be
        /// read. The choices go.
        /// </summary>
        /// <exception cref="ArgumentException"><paramref name="note"/> is null, empty or white space.</exception>
        public void SetNote(string note)
        {
            if (string.IsNullOrWhiteSpace(note)) throw new ArgumentException("A note says why there is no choice.", nameof(note));
            // The focus leaves for what follows the row before the choice it is on goes, so it is not lost with the choice.
            if (ContainsFocus) Parent?.SelectNextControl(this, true, true, true, true);
            _updating = true;
            try
            {
                foreach (Segment segment in _segments) segment.Dispose();
                _segments.Clear();
            }
            finally
            {
                _updating = false;
            }
            _note = note;
            _scrollTop = 0;
            _reveal = -1;
            Describe();
            Lay();
            Invalidate(true);
        }

        /// <summary>
        /// Shows the line under the choices, part by part; null or none shows no line. When the user has just chosen, so the
        /// focus is on a choice, Windows also says the new line, after the choice it reads.
        /// </summary>
        public void SetLine(IReadOnlyList<ChoiceRowRun> runs)
        {
            if (runs != null && runs.Any(r => r == null)) throw new ArgumentNullException(nameof(runs));
            string before = AccessibleDescription;
            _line = runs == null ? new ChoiceRowRun[0] : runs.ToArray();
            Describe();
            // Stage 5's should fix: a choice made with the keyboard changes the line out of sight of a screen reader. It is
            // said the way the banner says itself (PageArea.Notify): after what Windows is reading, which is the choice.
            if (_line.Count > 0 && ContainsFocus && IsHandleCreated
                && !string.Equals(before, AccessibleDescription, StringComparison.Ordinal))
            {
                // Kept, as the table keeps its own (TableEditor.LastAnnouncement), for a test to read back (stage 5 round 2,
                // should fix 3).
                LastAnnouncement = AccessibleDescription;
                LastAnnouncementRaised = AccessibilityObject.RaiseAutomationNotification(
                    System.Windows.Forms.Automation.AutomationNotificationKind.Other,
                    System.Windows.Forms.Automation.AutomationNotificationProcessing.CurrentThenMostRecent,
                    AccessibleDescription);
            }
            Lay();
            Invalidate();
            // The page's legend line names the kinds this line shows with its tables' (#1596).
            KindsChanged?.Invoke(this, EventArgs.Empty);
        }

        // A screen reader reads the line as the group's description, as aria-describedby would give it. While the row shows a
        // note and no line, it reads the note there (stage 5's should fix: a line set to none had wiped the note).
        private void Describe() =>
            AccessibleDescription = _line.Count > 0 ? string.Join(Separator, _line.Select(r => r.ToString())) : _note;

        /// <summary>Draws the row in <paramref name="theme"/>'s colours.</summary>
        internal void ApplyTheme(WindowTheme theme)
        {
            if (theme == null) throw new ArgumentNullException(nameof(theme));
            _colours = theme.Choice;
            // The line's pieces keep their kinds, not colours (Placed), so they take the new theme's at the next paint.
            _values = TableEditorColours.For(theme);
            _darkNative = theme.IsDark && !theme.IsContrast;
            BackColor = _colours.Background;
            _area.BackColor = _colours.Background;
            foreach (Segment segment in _segments) segment.BackColor = _colours.Background;
            AskForNativeParts();
            Invalidate(true);
        }

        // Asks Windows, through the host's seam, for the look of its own parts of the row, as TableEditor.AskForNativeParts
        // does for the grid's. In a dark pack the scrollbar, and in look C the buttons, get Explorer's dark theme. Otherwise
        // they get Windows' default again.
        private void AskForNativeParts()
        {
            if (_themeApi == null) return;
            if (_bar.IsHandleCreated) _themeApi.SetDarkParts(_bar.Handle, _darkNative);
            foreach (Segment segment in _segments) AskForNativeParts(segment);
        }

        private void AskForNativeParts(Segment segment)
        {
            if (_themeApi == null || !segment.IsHandleCreated) return;
            _themeApi.SetDarkParts(segment.Handle, _darkNative && _look == ChoiceRowLook.C);
        }

        /// <summary>Draws the row at <paramref name="dpi"/>.</summary>
        internal void ApplyDpi(int dpi)
        {
            if (dpi == _dpi) return;
            TakeDpi(dpi);
            // The pixels scrolled at the old DPI mean nothing at the new one: the chosen choice is brought into view again.
            _scrollTop = 0;
            _reveal = _segments.FindIndex(s => s.Checked);
            Lay();
            Invalidate(true);
        }

        /// <summary>The row's height at <paramref name="width"/>, as it lays itself out.</summary>
        internal int HeightAt(int width) => Lay(width, false);

        private void TakeDpi(int dpi)
        {
            _dpi = dpi <= 0 ? DpiScale.Default : dpi;
            Font words = _words, italic = _italic, choice = _choiceFont;
            _words = new Font(SceneRenderer.LabelTypeface, FontPx(WordsText), FontStyle.Regular, GraphicsUnit.Pixel);
            _italic = new Font(SceneRenderer.LabelTypeface, FontPx(WordsText), FontStyle.Italic, GraphicsUnit.Pixel);
            _choiceFont = new Font(SceneRenderer.LabelTypeface, Px(ChoiceText), FontStyle.Regular, GraphicsUnit.Pixel);
            Font = _words;
            foreach (Segment segment in _segments) segment.Font = _choiceFont;
            words?.Dispose();
            italic?.Dispose();
            choice?.Dispose();
            Bitmap glyph = _glyph;
            _glyph = ScaledGlyph(_dpi);
            glyph?.Dispose();
        }

        private Segment Add()
        {
            var segment = new Segment(this) { Font = _choiceFont, BackColor = _colours?.Background ?? BackColor };
            TakeLook(segment);
            _segments.Add(segment);
            _area.Controls.Add(segment);
            return segment;
        }

        // A and B are drawn here, over the radio button. C is Windows' own push-like radio button, which draws itself, in
        // Explorer's dark theme in a dark pack. A change to or from C makes the button's handle anew, which asks again.
        private void TakeLook(Segment segment)
        {
            segment.FlatStyle = _look == ChoiceRowLook.C ? FlatStyle.System : FlatStyle.Standard;
            AskForNativeParts(segment);
        }

        // The user checked a choice: the pointer, Space, or an arrow that moved onto it.
        private void OnSegmentChecked(Segment segment)
        {
            if (_updating || !segment.Checked) return;
            Chose?.Invoke(this, EventArgs.Empty);
        }

        /// <inheritdoc/>
        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            Lay();
        }

        /// <inheritdoc/>
        protected override void OnPaintBackground(PaintEventArgs e)
        {
            e.Graphics.Clear(_colours.Background);
        }

        /// <inheritdoc/>
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics graphics = e.Graphics;
            TextRenderer.DrawText(graphics, Label, _words, _labelBox, _colours.Words,
                OneLine | TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
            if (_note != null) TextRenderer.DrawText(graphics, _note, _words, _noteBox, _colours.Words, Wrap | TextFormatFlags.Left);
            foreach (Placed piece in _placed)
                TextRenderer.DrawText(graphics, piece.Text, FontOf(piece.Kind), piece.Box, ColourOf(piece.Kind),
                    OneLine | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
        }

        // A piece of the line's font and colour. A value's come from its kind's look (#1377 Q1 A, TableEditorColours.LookOf),
        // and a typed value, which that look gives no colour, keeps the grid's, foreground, as the tables draw it and the
        // legend draws «Typed» (TableView.MakeLegend; #1299 stage 5 round 6, reviewer 1's N1). The words and separators
        // around the values are no value (kind null): upright, in the line's colour.
        private Font FontOf(ValueKind? kind) => kind != null && _values.LookOf(kind.Value).Italic ? _italic : _words;

        private Color ColourOf(ValueKind? kind)
        {
            if (kind == null) return _colours.Words;
            Color text = _values.LookOf(kind.Value).Text;
            return text.IsEmpty ? _values.Foreground : text;
        }

        // A part's value's kind, as the tables name it (TableEditor.KindAt): a value with no fallback kind is typed.
        private static ValueKind KindOf(FallbackKind? kind) =>
            kind == null ? ValueKind.Typed : kind == FallbackKind.Derived ? ValueKind.Derived : ValueKind.Inherited;

        /// <inheritdoc/>
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _tips.Dispose();
                _words?.Dispose();
                _italic?.Dispose();
                _choiceFont?.Dispose();
                _glyph?.Dispose();
                _words = _italic = _choiceFont = null;
                _glyph = null;
                _measuring.Dispose();
                _measureSurface.Dispose();
            }
            base.Dispose(disposing);
        }

        // Lays the label, the choices or the note, and the line out at the row's width, and takes the height they need.
        private void Lay()
        {
            if (_words == null) return;
            int height = Lay(ClientSize.Width, true);
            if (Height != height) Height = height;
        }

        // The layout at width: where each part goes, set on the parts where place is true; the height it needs either way.
        private int Lay(int width, bool place)
        {
            int top = Px(Above);
            int choiceHeight = Px(ChoiceHeight);
            Size label = TextRenderer.MeasureText(_measuring, Label, _words, Size.Empty, OneLine);
            int labelWidth = label.Width;
            // The label's words start where a table's caption's do under it: a Label draws its words after Windows' left
            // text padding, which the row's words are drawn without. WinForms' GlyphOverhangPadding puts it at ceil(h / 6)
            // for a line h high: 3 px for the label's 17 at 100 %.
            int inset = (int)Math.Ceiling(label.Height / 6.0);
            int x0 = inset + labelWidth + Px(LabelGap);
            int bottom = top + choiceHeight;
            if (place) _labelBox = new Rectangle(inset, top, labelWidth, choiceHeight);

            if (_segments.Count > 0)
            {
                int room = Math.Max(1, width - x0);
                Flow flow = FlowAt(room);
                int bar = 0;
                if (flow.Lines > MaxLines)
                {
                    // Past MaxLines the choices scroll: they are laid out again beside the scrollbar's width.
                    bar = SystemInformation.GetVerticalScrollBarWidthForDpi(_dpi);
                    flow = FlowAt(Math.Max(1, room - bar));
                }
                int lines = Math.Min(flow.Lines, MaxLines);
                int shown = lines * choiceHeight + (lines - 1) * Px(Gap);
                if (place) PlaceChoices(flow, new Rectangle(x0, top, room, shown), bar);
                bottom = top + shown;
            }
            else
            {
                if (place) HideChoices();
                if (_note != null)
                {
                    int room = Math.Max(1, width - x0);
                    Size size = TextRenderer.MeasureText(_measuring, _note, _words, new Size(room, int.MaxValue), Wrap);
                    int noteTop = top + Math.Max(0, (choiceHeight - _words.Height) / 2);
                    if (place) _noteBox = new Rectangle(x0, noteTop, room, size.Height);
                    bottom = Math.Max(bottom, noteTop + size.Height);
                }
            }

            if (place) _placed.Clear();
            if (_line.Count > 0)
            {
                int lineHeight = _words.Height;
                // The line starts where the label does, at the content's left, and so does each line it takes: mock A's line
                // and every block of concept v26's page start there (#1644 CG-A1, CG-09). It started under the choices.
                int left = inset, x = left, y = bottom + Px(LineGap);
                for (int i = 0; i < _line.Count; i++)
                {
                    ChoiceRowRun run = _line[i];
                    ValueKind kind = KindOf(run.Kind);
                    // The value as drawn: an inherited one with its mark, «↓», after it, measured with it, as a cell draws one
                    // (TableCellWords.Shown). A screen reader hears the value alone (Describe).
                    string shown = run.Value.Length == 0 ? string.Empty : run.Value + _values.LookOf(kind).Mark;
                    int separator = i == 0 ? 0 : Measure(Separator, _words);
                    int words = Measure(run.Words, _words);
                    int value = Measure(shown, FontOf(kind));
                    // A part that does not fit starts the next line, without its separator.
                    if (i > 0 && x + separator + words + value > width)
                    {
                        x = left;
                        y += lineHeight;
                        separator = 0;
                    }
                    if (place && separator > 0) _placed.Add(new Placed(Separator, null, new Rectangle(x, y, separator, lineHeight)));
                    x += separator;
                    if (words > 0)
                    {
                        if (x + words + value <= width)
                        {
                            if (place) _placed.Add(new Placed(run.Words, null, new Rectangle(x, y, words, lineHeight)));
                            x += words;
                        }
                        else
                        {
                            // A part wider than a whole line, such as why nothing is drawn at the window's least page, takes
                            // its words onto the lines after it, a word at a time, as the note's words wrap: it was cut, and
                            // the part cut was why (#1299 stage 5 round 7, reviewer 2's S1). A word keeps the spaces after
                            // it, measured with them, so each piece fits whole; one word wider than a line alone is cut.
                            string piece = string.Empty;
                            foreach (string word in Breaks(run.Words))
                            {
                                if (piece.Length > 0 && x + Measure(piece + word, _words) > width)
                                {
                                    PlaceWords(piece, x, y, width, place);
                                    x = left;
                                    y += lineHeight;
                                    piece = word;
                                }
                                else piece += word;
                            }
                            x = PlaceWords(piece, x, y, width, place);
                        }
                    }
                    if (value > 0)
                    {
                        // The value is never split: where it does not fit after its words, it starts the next line.
                        if (x > left && x + value > width)
                        {
                            x = left;
                            y += lineHeight;
                        }
                        if (place) _placed.Add(new Placed(shown, kind, new Rectangle(x, y, Math.Min(value, Math.Max(1, width - x)), lineHeight)));
                        x += value;
                    }
                }
                bottom = y + lineHeight;
            }
            if (place) UpdateTips();
            return bottom + Px(Below);
        }

        // Where each choice goes at a width, in the choices' own coordinates: in their order, onto a new line where the next one
        // does not fit, each no wider than the cap.
        private Flow FlowAt(int room)
        {
            var flow = new Flow();
            int gap = _look == ChoiceRowLook.C ? Px(Gap) : 0;
            int height = Px(ChoiceHeight);
            int x = 0, y = 0, line = 0, onLine = 0;
            foreach (Segment segment in _segments)
            {
                int natural = NaturalWidth(segment);
                int w = Math.Max(1, Math.Min(natural, Math.Min(Px(Cap), room)));
                if (onLine > 0 && x + gap + w > room)
                {
                    line++;
                    onLine = 0;
                    x = 0;
                    y += height + Px(Gap);
                }
                if (onLine > 0) x += gap;
                flow.Boxes.Add(new Rectangle(x, y, w, height));
                flow.Cut.Add(natural > w);
                flow.LineOf.Add(line);
                x += w;
                onLine++;
            }
            flow.Lines = line + 1;
            flow.Height = y + height;
            return flow;
        }

        // Puts the choices in the area, scrolled by _scrollTop, and shows the scrollbar beside the area where they scroll.
        private void PlaceChoices(Flow flow, Rectangle area, int bar)
        {
            if (_reveal >= 0 && _reveal < flow.Boxes.Count)
            {
                Rectangle kept = flow.Boxes[_reveal];
                if (kept.Top < _scrollTop) _scrollTop = kept.Top;
                else if (kept.Bottom > _scrollTop + area.Height) _scrollTop = kept.Bottom - area.Height;
            }
            _scrollTop = Math.Max(0, Math.Min(_scrollTop, flow.Height - area.Height));
            _scrolls = bar > 0;
            _area.Bounds = new Rectangle(area.X, area.Y, Math.Max(1, area.Width - bar), area.Height);
            for (int i = 0; i < _segments.Count; i++)
            {
                Rectangle box = flow.Boxes[i];
                _segments[i].Bounds = new Rectangle(box.X, box.Y - _scrollTop, box.Width, box.Height);
                _segments[i].Cut = flow.Cut[i];
            }
            for (int line = 0; line < flow.Lines; line++)
                CloseLine(_segments.Where((s, i) => flow.LineOf[i] == line).ToList());
            _area.Visible = true;
            _scrolling = true;
            try
            {
                if (bar > 0)
                {
                    _bar.Bounds = new Rectangle(area.Right - bar, area.Y, bar, area.Height);
                    _bar.Minimum = 0;
                    _bar.Maximum = flow.Height - 1;
                    _bar.LargeChange = area.Height;
                    _bar.SmallChange = Px(ChoiceHeight) + Px(Gap);
                    _bar.Value = _scrollTop;
                    _bar.Visible = true;
                }
                else
                {
                    _bar.Visible = false;
                }
            }
            finally
            {
                _scrolling = false;
            }
        }

        private void HideChoices()
        {
            _scrolls = false;
            _area.Visible = false;
            _bar.Visible = false;
        }

        // Keeps segment in view from now on, until the user scrolls: the focus is never on a choice out of sight. The row is
        // laid out again only where the choice is out of the area now; while the choices are set, SetChoices lays them out.
        private void Reveal(Segment segment)
        {
            _reveal = _segments.IndexOf(segment);
            if (_updating || !_scrolls) return;
            if (segment.Top >= 0 && segment.Bottom <= _area.Height) return;
            Lay();
        }

        // The user moved the scrollbar: no choice is held in view any more.
        private void OnBarMoved(object sender, EventArgs e)
        {
            if (_scrolling || _scrollTop == _bar.Value) return;
            _reveal = -1;
            _scrollTop = _bar.Value;
            Lay();
        }

        // The wheel over the choices or their scrollbar: a line of choices for each notch, as the window's lists scroll.
        private void ScrollChoices(int delta)
        {
            if (!_scrolls) return;
            _reveal = -1;
            int to = _scrollTop - delta * (Px(ChoiceHeight) + Px(Gap)) / SystemInformation.MouseWheelScrollDelta;
            if (to == _scrollTop) return;
            _scrollTop = to;
            Lay();
        }

        // The choices of one line: each knows where its line's group begins and ends, in its own coordinates, so that it draws
        // its part of the group's one edge and of the chosen fill, rounded at the line's ends.
        private static void CloseLine(List<Segment> line)
        {
            if (line.Count == 0) return;
            int left = line[0].Left, right = line[line.Count - 1].Right;
            foreach (Segment segment in line)
            {
                segment.GroupLeft = left - segment.Left;
                segment.GroupRight = right - segment.Left;
            }
        }

        // A choice's width with its words whole: its words, the glyph where it has one, and the padding on each side. C's
        // button adds its own edge.
        private int NaturalWidth(Segment segment)
        {
            int width = Measure(segment.Item.Text, _choiceFont) + 2 * PaddingPx;
            if (segment.Item.Error != null && _look != ChoiceRowLook.C) width += _glyph.Width + Px(GlyphGap);
            if (_look == ChoiceRowLook.C) width += 2 * Px(Gap);
            return Math.Max(width, Px(MinWidth));
        }

        // The tooltip of each choice: its whole words where they are cut, as Windows' full-name tooltips are (point 2), and
        // why it carries the error glyph. C's button shows its words cut, as Windows draws no ellipsis on a button.
        private void UpdateTips()
        {
            foreach (Segment segment in _segments)
            {
                if (segment.Item == null) continue;
                string shown = segment.Item.Text;
                if (_look == ChoiceRowLook.C && segment.Cut)
                    shown = Ellipsis(segment.Item.Text, _choiceFont, Math.Max(1, segment.Width - 2 * PaddingPx - 2 * Px(Gap)));
                if (!string.Equals(segment.Text, shown, StringComparison.Ordinal)) segment.Text = shown;
                var tip = new List<string>();
                if (segment.Cut) tip.Add(segment.Item.Text);
                if (segment.Item.Error != null) tip.Add(segment.Item.Error);
                _tips.SetToolTip(segment, tip.Count == 0 ? null : string.Join(Environment.NewLine, tip));
            }
        }

        // The words cut to width with an ellipsis, between whole text elements: a letter and its marks, or a surrogate pair,
        // is never split (stage 5's optional point).
        private string Ellipsis(string text, Font font, int width)
        {
            const string dots = "\u2026";
            int[] starts = StringInfo.ParseCombiningCharacters(text);
            for (int k = starts.Length - 1; k > 0; k--)
            {
                string cut = text.Substring(0, starts[k]).TrimEnd() + dots;
                if (Measure(cut, font) <= width) return cut;
            }
            return dots;
        }

        private int Measure(string text, Font font) =>
            string.IsNullOrEmpty(text) ? 0 : TextRenderer.MeasureText(_measuring, text, font, Size.Empty, OneLine).Width;

        // Where a line may end in a part's words: after a space, so each word keeps the spaces after it. A no-break space
        // holds.
        private static IEnumerable<string> Breaks(string words)
        {
            int start = 0;
            for (int i = 1; i < words.Length; i++)
            {
                if (words[i - 1] != ' ' || words[i] == ' ') continue;
                yield return words.Substring(start, i - start);
                start = i;
            }
            yield return words.Substring(start);
        }

        // Places a piece of a part's words at x on the line at y, at most to the row's width; where it ends.
        private int PlaceWords(string piece, int x, int y, int width, bool place)
        {
            int measured = Measure(piece, _words);
            if (place && measured > 0)
                _placed.Add(new Placed(piece, null, new Rectangle(x, y, Math.Min(measured, Math.Max(1, width - x)), _words.Height)));
            return x + measured;
        }

        private int Px(int logical) => DpiScale.ToPixels(logical, _dpi);

        // A font's size in pixels at the row's DPI, which may be a part of one (WordsText).
        private float FontPx(float logical) => logical * _dpi / DpiScale.Default;

        // The space on each side of a choice's words: A's is concept v26's (GroupPadding).
        private int PaddingPx => Px(_look == ChoiceRowLook.A ? GroupPadding : ChoicePadding);

        // Draws a choice of look A or B: its part of the group, its glyph and words, and the keyboard's ring.
        private void PaintSegment(Segment segment, Graphics graphics)
        {
            ChoiceRowColours c = _colours;
            Rectangle box = segment.ClientRectangle;
            graphics.Clear(c.Background);
            if (segment.Item == null) return;
            bool chosen = segment.Checked;
            bool hot = segment.Hot || segment.Pressed;
            bool ringed = segment.Focused && segment.Cues;
            var group = new Rectangle(segment.GroupLeft, 0, Math.Max(1, segment.GroupRight - segment.GroupLeft), box.Height);
            int radius = Px(Radius);
            int edge = Math.Max(1, Px(1));
            // A's choices, and the contrast theme's, are one group with one edge, which lies inside the line's first and last
            // choices: the first starts where the group does, the last ends where it does.
            bool grouped = _look == ChoiceRowLook.A || c.IsContrast;
            bool first = !grouped || segment.GroupLeft >= 0, last = !grouped || segment.GroupRight <= box.Width;
            SmoothingMode smoothing = graphics.SmoothingMode;
            PixelOffsetMode offset = graphics.PixelOffsetMode;
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            // With this mode a pixel is the square from its corner, not the square round its centre, so a shape whose sides
            // lie on whole pixels fills whole rows of them. Before, a 1-px edge at 100 % was spread over two rows by halves:
            // 1.69 to 1.83:1 for A's edge, under WCAG 1.4.11's 3:1 (stage 5, must fix 2).
            graphics.PixelOffsetMode = PixelOffsetMode.Half;
            // An edge is its shape filled whole, and what it holds is the same shape an edge inside it, on the same corner
            // centres, filled on top: round a corner, as along a side, a pixel of the edge's outer rim is then the edge and
            // what lies outside it only, and one of its inner rim the edge and the face only. A pen half its width inside the
            // shape, on the shape's own radius, lay inside the fill's outline round the corners, and the fill showed outside
            // it (stage 5 round 3).
            Color words;
            if (grouped)
            {
                if (chosen || hot)
                {
                    using (GraphicsPath shape = Rounded(group, radius))
                    using (var brush = new SolidBrush(c.Edge))
                        graphics.FillPath(brush, shape);
                    using (GraphicsPath face = Rounded(Rectangle.Inflate(group, -edge, -edge), Math.Max(1, radius - edge)))
                    using (var brush = new SolidBrush(chosen ? c.ChosenFill : c.Hover))
                        graphics.FillPath(brush, face);
                }
                else
                {
                    using (GraphicsPath line = Frame(group, radius, edge, true, true))
                    using (var brush = new SolidBrush(c.Edge))
                        graphics.FillPath(brush, line);
                }
                words = chosen ? c.ChosenWords : hot ? c.HoverWords : c.Words;
            }
            else
            {
                using (GraphicsPath track = Rounded(group, radius))
                using (var brush = new SolidBrush(c.Track))
                    graphics.FillPath(brush, track);
                if (chosen)
                {
                    Rectangle raised = Rectangle.Inflate(box, -Px(Inset), -Px(Inset));
                    int inner = Math.Max(1, radius - Px(Inset));
                    // With the keyboard's focus the band lies over the edge, the ring round it, so the face then fills the
                    // whole shape: an edge under the band showed at its corners (stage 5 round 3).
                    using (GraphicsPath shape = Rounded(raised, inner))
                    using (var brush = new SolidBrush(ringed ? c.Raised : c.RaisedEdge))
                        graphics.FillPath(brush, shape);
                    if (!ringed)
                        using (GraphicsPath face = Rounded(Rectangle.Inflate(raised, -edge, -edge), Math.Max(1, inner - edge)))
                        using (var brush = new SolidBrush(c.Raised))
                            graphics.FillPath(brush, face);
                }
                words = chosen ? c.RaisedWords : hot ? c.Strong : c.TrackWords;
            }
            graphics.SmoothingMode = smoothing;
            graphics.PixelOffsetMode = offset;

            // The words are centred on what the group's edge holds, so in the line's first and last choices they move half the
            // edge in from it: centred on the whole choice, P1's words were 12 px from its fill's left and 15 from its right
            // at 150 %, where concept v26's are 20 from each end (#1644 CG-A5; #1299 stage 5 round 7). Moved, not narrowed,
            // so no word is cut for it.
            Rectangle content = Rectangle.Inflate(box, -PaddingPx, 0);
            if (grouped) content.Offset(((first ? edge : 0) - (last ? edge : 0)) / 2, 0);
            if (segment.Item.Error != null && _glyph != null)
            {
                int textWidth = Math.Min(Measure(segment.Item.Text, _choiceFont), Math.Max(0, content.Width - _glyph.Width - Px(GlyphGap)));
                int start = content.Left + Math.Max(0, (content.Width - _glyph.Width - Px(GlyphGap) - textWidth) / 2);
                graphics.DrawImage(_glyph, start, box.Top + (box.Height - _glyph.Height) / 2, _glyph.Width, _glyph.Height);
                content = new Rectangle(start + _glyph.Width + Px(GlyphGap), content.Top, Math.Max(1, content.Right - start - _glyph.Width - Px(GlyphGap)), content.Height);
                TextRenderer.DrawText(graphics, segment.Item.Text, _choiceFont, content, words,
                    OneLine | TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
            }
            else
            {
                TextRenderer.DrawText(graphics, segment.Item.Text, _choiceFont, content, words,
                    OneLine | TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.EndEllipsis);
            }

            // The keyboard's ring: the canvas's ring over its halo, a band of the ground between the ring and the choice
            // (FocusRing, FocusOffset; row 11), in the shape of Supabase's toggle's focus-ring. Supabase's lies outside its
            // toggle; this one lies inside the choice, as the window's rings do (WindowTheme.Focus): a choice is a native
            // radio button and paints only itself, A's choices touch, and B's sit on the track. The focus is always on the
            // chosen choice, and on A's chosen fill the ring alone is under 3:1 (WCAG 1.4.11) in Clay light (2.59), Clay dark
            // (1.84) and Mint dark (1.97); the band is over 14:1 there, and the ring keeps over 4.5:1 to the ground. In B the
            // band lies over the raised choice's edge. The ring takes the choice's own corners, as Supabase's, a box-shadow,
            // takes its toggle's rounded-md: A's choice is its part of the group, square where it touches the next choice and
            // rounded only at the line's ends (stage 5 round 3 found the fill's square corners showing outside a ring rounded
            // at every corner); B's raised choice is rounded all round.
            if (ringed)
            {
                int ring = Math.Max(1, Px(FocusRing)), band = Math.Max(1, Px(FocusOffset));
                var whole = new Rectangle(0, 0, box.Width, box.Height);
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                graphics.PixelOffsetMode = PixelOffsetMode.Half;
                // Each is filled as the space between two of the choice's shapes, one inside the other on the same corner
                // centres: its width holds round a corner, and a square corner is whole, where a 1-px pen covers three
                // quarters of the corner's pixel.
                using (GraphicsPath outer = Frame(whole, radius, ring, first, last))
                using (var brush = new SolidBrush(c.Focus))
                    graphics.FillPath(brush, outer);
                using (GraphicsPath inner = Frame(Rectangle.Inflate(whole, -ring, -ring), Math.Max(1, radius - ring), band, first, last))
                using (var brush = new SolidBrush(c.Background))
                    graphics.FillPath(brush, inner);
                graphics.SmoothingMode = smoothing;
                graphics.PixelOffsetMode = offset;
            }
        }

        // The band width wide inside a rounded rectangle's edge: the shape, and the same shape width inside it on the same corner
        // centres, filled by the alternate rule.
        private static GraphicsPath Frame(Rectangle r, int radius, int width, bool left, bool right)
        {
            var frame = new GraphicsPath(FillMode.Alternate);
            using (GraphicsPath outside = Rounded(r, radius, left, right))
                frame.AddPath(outside, false);
            using (GraphicsPath inside = Rounded(Rectangle.Inflate(r, -width, -width), Math.Max(1, radius - width), left, right))
                frame.AddPath(inside, false);
            return frame;
        }

        // A rounded rectangle; the corners on a side not rounded are square.
        private static GraphicsPath Rounded(Rectangle r, int radius, bool left = true, bool right = true)
        {
            var box = new RectangleF(r.X, r.Y, Math.Max(1, r.Width), Math.Max(1, r.Height));
            float d = Math.Max(1f, Math.Min(radius * 2f, Math.Min(box.Width, box.Height)));
            var path = new GraphicsPath();
            if (left) path.AddArc(box.X, box.Y, d, d, 180, 90);
            else path.AddLine(box.X, box.Y, box.X, box.Y);
            if (right)
            {
                path.AddArc(box.Right - d, box.Y, d, d, 270, 90);
                path.AddArc(box.Right - d, box.Bottom - d, d, d, 0, 90);
            }
            else
            {
                path.AddLine(box.Right, box.Y, box.Right, box.Y);
                path.AddLine(box.Right, box.Bottom, box.Right, box.Bottom);
            }
            if (left) path.AddArc(box.X, box.Bottom - d, d, d, 90, 90);
            else path.AddLine(box.X, box.Bottom, box.X, box.Bottom);
            path.CloseFigure();
            return path;
        }

        // DataGridView's error glyph, the one the tables mark a row with, its ground made clear as DataGridView makes it.
        private static Bitmap LoadErrorGlyph()
        {
            try
            {
                var glyph = new Bitmap(typeof(DataGridViewCell), "DataGridViewRow.error.bmp");
                glyph.MakeTransparent();
                return glyph;
            }
            catch (ArgumentException)
            {
                return SystemIcons.Error.ToBitmap();
            }
        }

        // The rows share ErrorGlyph, and each scales it as it is made. GDI+ lets one thread at a time use an image, so a row
        // made at the same time on another thread waits here: without this lock it threw «Object is currently in use
        // elsewhere» (#1299 stage 5 round 3). Its bound: in Excel every row is made on Excel's own thread, as the window has no
        // thread of its own, so the lock never waits there; where two threads make rows at once, as the tests do, one waits
        // while the other draws the one glyph once.
        private static Bitmap ScaledGlyph(int dpi)
        {
            lock (ErrorGlyphLock)
            {
                Bitmap source = ErrorGlyph.Value;
                int width = DpiScale.ToPixels(source.Width, dpi), height = DpiScale.ToPixels(source.Height, dpi);
                var scaled = new Bitmap(width, height);
                using (Graphics graphics = Graphics.FromImage(scaled))
                {
                    graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    graphics.DrawImage(source, new Rectangle(0, 0, width, height));
                }
                return scaled;
            }
        }

        /// <summary>The choices, for tests and the gallery: each a native radio button.</summary>
        internal IReadOnlyList<RadioButton> Buttons => _segments.Cast<RadioButton>().ToList();

        /// <summary>Where the label's words are drawn, in the row's coordinates, for tests and the gallery's markers.</summary>
        internal Rectangle LabelBounds => _labelBox;

        /// <summary>Where the line's words are drawn, in the row's coordinates; empty with no line.</summary>
        internal Rectangle LineBounds => _placed.Count == 0 ? Rectangle.Empty : _placed.Select(p => p.Box).Aggregate(Rectangle.Union);

        /// <summary>The line's pieces as the row draws them, in order: each one's words, look and place (tests).</summary>
        internal IReadOnlyList<ChoiceRowPiece> LinePieces =>
            _placed.Select(p => new ChoiceRowPiece(p.Text, FontOf(p.Kind).Italic, ColourOf(p.Kind), p.Box)).ToList();

        /// <summary>A choice's tooltip as it shows it: its whole words where they are cut, and its error; empty with none.</summary>
        internal string TipOf(int index) => _tips.GetToolTip(_segments[index]);

        /// <summary>The last line the row said to UI Automation, or <c>null</c>: what a test reads back.</summary>
        internal string LastAnnouncement { get; private set; }

        /// <summary>Whether Windows took the last announcement.</summary>
        internal bool LastAnnouncementRaised { get; private set; }

        // Escape on a choice puts away any choice's tooltip, the one under the pointer included.
        private void HideTips()
        {
            foreach (Segment segment in _segments) _tips.Hide(segment);
        }

        /// <summary>Opens a choice's tooltip under it, as the pointer resting on it opens it, for the gallery's picture.</summary>
        internal void ShowTip(int index)
        {
            Segment segment = _segments[index];
            _tips.Show(TipOf(index), segment, 0, segment.Height + Px(Gap));
        }

        /// <summary>Whether a choice's words are cut at the row's width, for tests and the gallery.</summary>
        internal bool IsCut(int index) => _segments[index].Cut;

        /// <summary>
        /// Draws a choice as it is drawn under the pointer, or pressed, for the gallery's pictures of A and B: a synthetic
        /// pointer does not stay over a choice while a picture is taken.
        /// </summary>
        internal void ShowHot(int index, bool pressed) => _segments[index].ShowHot(pressed);

        /// <summary>The choices' scrollbar, for tests and the gallery: visible only where the choices pass MaxLines.</summary>
        internal ScrollBar ChoicesScrollBar => _bar;

        /// <summary>How far the choices are scrolled, in pixels from their first line, for tests.</summary>
        internal int ChoicesScrolled => _scrollTop;

        // Where each choice goes, line by line: see FlowAt.
        private sealed class Flow
        {
            internal readonly List<Rectangle> Boxes = new List<Rectangle>();
            internal readonly List<bool> Cut = new List<bool>();
            internal readonly List<int> LineOf = new List<int>();
            internal int Lines;
            internal int Height;
        }

        // The area the choices sit in: it shows MaxLines of them and clips the rest, which the row scrolls into it.
        private sealed class ChoiceArea : Panel
        {
            private readonly ChoiceRow _row;

            internal ChoiceArea(ChoiceRow row)
            {
                _row = row;
                TabStop = false;
                SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
            }

            // A wheel over a choice reaches here too: Windows passes it from the button to its parent.
            protected override void OnMouseWheel(MouseEventArgs e)
            {
                _row.ScrollChoices(e.Delta);
                if (e is HandledMouseEventArgs handled) handled.Handled = true;
                base.OnMouseWheel(e);
            }
        }

        // Windows' own scrollbar for the choices. It never takes the focus, so Tab and the arrows pass it by.
        private sealed class ChoiceBar : VScrollBar
        {
            private readonly ChoiceRow _row;

            internal ChoiceBar(ChoiceRow row)
            {
                _row = row;
                TabStop = false;
                SetStyle(ControlStyles.Selectable, false);
            }

            protected override void OnHandleCreated(EventArgs e)
            {
                base.OnHandleCreated(e);
                _row.AskForNativeParts();
            }

            protected override void OnMouseWheel(MouseEventArgs e)
            {
                _row.ScrollChoices(e.Delta);
                if (e is HandledMouseEventArgs handled) handled.Handled = true;
                base.OnMouseWheel(e);
            }
        }

        // A piece of the line where the row draws it: its words, and the kind of value whose look they take (FontOf, ColourOf),
        // or none for the words and separators around the values, which take the line's.
        private struct Placed
        {
            internal Placed(string text, ValueKind? kind, Rectangle box)
            {
                Text = text;
                Kind = kind;
                Box = box;
            }

            internal string Text { get; }
            internal ValueKind? Kind { get; }
            internal Rectangle Box { get; }
        }

        // One choice: a native radio button drawn as a button, whose look A and B the row draws.
        private sealed class Segment : RadioButton
        {
            private readonly ChoiceRow _row;

            internal Segment(ChoiceRow row)
            {
                _row = row;
                Appearance = Appearance.Button;
                AutoCheck = true;
                AutoSize = false;
                UseMnemonic = false;
                TextAlign = ContentAlignment.MiddleCenter;
                Margin = Padding.Empty;
                SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
            }

            internal ChoiceRowItem Item { get; set; }
            internal int GroupLeft { get; set; }
            internal int GroupRight { get; set; }
            internal bool Cut { get; set; }
            internal bool Hot { get; private set; }
            internal bool Pressed { get; private set; }
            internal bool Cues => ShowFocusCues;

            internal void ShowHot(bool pressed)
            {
                Hot = true;
                Pressed = pressed;
                Invalidate();
            }

            protected override void OnHandleCreated(EventArgs e)
            {
                base.OnHandleCreated(e);
                _row.AskForNativeParts(this);
            }

            protected override void OnPaint(PaintEventArgs pevent)
            {
                if (FlatStyle == FlatStyle.System) base.OnPaint(pevent);
                else _row.PaintSegment(this, pevent.Graphics);
            }

            protected override void OnPaintBackground(PaintEventArgs pevent)
            {
                if (FlatStyle == FlatStyle.System) base.OnPaintBackground(pevent);
            }

            protected override void OnCheckedChanged(EventArgs e)
            {
                base.OnCheckedChanged(e);
                Invalidate();
                _row.OnSegmentChecked(this);
            }

            protected override void OnMouseEnter(EventArgs eventargs)
            {
                Hot = true;
                Invalidate();
                base.OnMouseEnter(eventargs);
            }

            protected override void OnMouseLeave(EventArgs eventargs)
            {
                Hot = false;
                Pressed = false;
                Invalidate();
                base.OnMouseLeave(eventargs);
            }

            protected override void OnMouseDown(MouseEventArgs mevent)
            {
                if (mevent.Button == MouseButtons.Left) Pressed = true;
                Invalidate();
                base.OnMouseDown(mevent);
            }

            protected override void OnMouseUp(MouseEventArgs mevent)
            {
                Pressed = false;
                Invalidate();
                base.OnMouseUp(mevent);
            }

            protected override void OnGotFocus(EventArgs e)
            {
                // The focus is never on a choice scrolled out of sight.
                _row.Reveal(this);
                Invalidate();
                base.OnGotFocus(e);
            }

            protected override void OnLostFocus(EventArgs e)
            {
                Invalidate();
                base.OnLostFocus(e);
            }

            // Escape puts the tooltips away (WCAG 1.4.13, dismissible), then goes on as it would without them.
            protected override bool ProcessDialogKey(Keys keyData)
            {
                if (keyData == Keys.Escape) _row.HideTips();
                return base.ProcessDialogKey(keyData);
            }
        }
    }
}
