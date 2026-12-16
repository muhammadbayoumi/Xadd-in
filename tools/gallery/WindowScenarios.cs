using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using mbi.platform.hosting;
using mbi.platform.window;
using mbi.window.core;
using mbiXaddin.PlatformBridge;
using Oxygen.Tokens;

namespace mbi.gallery
{
    /// <summary>
    /// W-S6 part 1's states of the mbi window (#306): the root that shares the width, A, E and the drawn frame, in the
    /// shipped <see cref="ShellWindow"/> with <see cref="WindowView"/> over RebarX's window content, in Clay light and
    /// dark, at the window's minimum (600 x 400) and a typical working size (1040 x 640), each its client area at the
    /// window's DPI. The content is the record's: the 6e3 test's RebarX (#506, RebarXFirstVersionTests) and, for R4's
    /// shape, the owner's #526 answers (A2.2 left out, Recognize again in ⋯ More, Calculate in E2).
    /// </summary>
    public static class WindowScenarios
    {
        public const string Surface = "mbi window";

        private static readonly Size Minimum = new Size(WindowSizes.MinimumWidth, WindowSizes.MinimumHeight);
        private static readonly Size Typical = new Size(1040, 640);

        public static IEnumerable<Scenario> All()
        {
            foreach (Pack pack in new[] { PackRegistry.ClayLight, PackRegistry.ClayDark })
            {
                string theme = pack.ThemeId;
                foreach (Size size in new[] { Minimum, Typical })
                {
                    yield return Make(theme, pack, size, "normal", State.Normal);
                    yield return Make(theme, pack, size, "more open", State.MoreOpen);
                    yield return Make(theme, pack, size, "waiting for Excel", State.Waiting);
                    yield return Make(theme, pack, size, "BBS written", State.Written);
                    yield return Make(theme, pack, size, "q8 option 1 RebarX BBS written", State.WrittenSheet);
                    yield return Make(theme, pack, size, "q8 option 2 BBS written", State.WrittenShort);
                    yield return Make(theme, pack, size, "a main action", State.MainAction);
                    yield return Make(theme, pack, size, "close under the pointer", State.CloseHover);
                    yield return Make(theme, pack, size, "inactive", State.Inactive);
                    yield return Make(theme, pack, size, "keyboard focus", State.Focus);
                    yield return Make(theme, pack, size, "no further actions", State.NoMore);
                    yield return Make(theme, pack, size, "loading", State.Loading);
                    yield return Make(theme, pack, size, "running", State.Running);
                    yield return Make(theme, pack, size, "more item not available", State.MoreDisabled);
                    yield return Make(theme, pack, size, "more closed by Escape", State.MoreClosed);
                    yield return Make(theme, pack, size, "0 issues", State.Issues0);
                    yield return Make(theme, pack, size, "1 issue", State.Issues1);
                    yield return Make(theme, pack, size, "theme changed while open", State.ThemeChanged);
                }
                yield return Make(theme, pack, Minimum, "sidebar over the page", State.SidebarOver);
                // The owner's choices (stage 5, should 13 and 15), side by side.
                yield return Make(theme, pack, Typical, "q13 option 1 on in accent", State.OnAccent);
                yield return Make(theme, pack, Typical, "q13 option 2 on in tertiary", State.OnTertiary);
                if (pack == PackRegistry.ClayDark)
                {
                    foreach (Size size in new[] { Minimum, Typical })
                    {
                        yield return Make(theme, pack, size, "q15 option 1 themed from the pack", State.MainThemed);
                        yield return Make(theme, pack, size, "q15 option 2 Windows dark button", State.MainWindowsDark);
                        yield return Make(theme, pack, size, "q15 option 3 native light", State.MainAction);
                    }
                }
                yield return Make(theme, pack, Typical, "activity panel open", State.Activity);
                yield return Make(theme, pack, Typical, "sidebar collapsed", State.SidebarOff);
                yield return Make(theme, pack, Size.Empty, "maximised", State.Maximised);
            }
        }

        private enum State
        {
            Normal,
            MoreOpen,
            Waiting,
            Written,
            MainAction,
            CloseHover,
            Inactive,
            Activity,
            SidebarOff,
            Maximised,
            Focus,
            NoMore,
            Loading,
            Running,
            MoreDisabled,
            MoreClosed,
            Issues0,
            Issues1,
            ThemeChanged,
            SidebarOver,
            OnAccent,
            OnTertiary,
            WrittenSheet,
            WrittenShort,
            MainThemed,
            MainWindowsDark,
        }

        private static Scenario Make(string theme, Pack pack, Size size, string name, State state)
        {
            string sizeName = size.IsEmpty ? "screen" : size.Width + "x" + size.Height;
            return new Scenario(
                Surface,
                name + ", " + sizeName + ", " + theme,
                new[] { new ScenarioSize(sizeName, null) },
                ShowMode.Modeless,
                () => Open(pack, size, state),
                form => ((WindowHost)form.Tag).Ready,
                form => Markers(form, state));
        }

        private static Form Open(Pack pack, Size client, State state)
        {
            var owner = new Form { ShowInTaskbar = false, FormBorderStyle = FormBorderStyle.None, StartPosition = FormStartPosition.Manual,
                Location = new Point(-32000, -32000), Size = new Size(1, 1), TopMost = true };
            // The capture's backdrop is topmost; the window is owned by this form, never by the backdrop (ShellWindow's
            // owner is fixed when its handle is made), so the owner is topmost too and the window shows above the backdrop.
            IntPtr ownerHandle = owner.Handle;
            ShellWindow window = null;
            WindowView view = null;
            try
            {
                // As ShellHost opens a window: made, with its handle and parts, inside a Per Monitor v2 block (#545).
                using (DpiContext.Enter(DpiAwareness.PerMonitorV2, NativeDpiApi.Instance))
                {
                    window = new ShellWindow(NativeShellWindowApi.Instance, ownerHandle, WindowSizes.MinimumWidth, WindowSizes.MinimumHeight);
                    IntPtr handle = window.Handle;
                    // The window left open across a theme change opens in the other pack and takes this one once shown.
                    Pack first = state == State.ThemeChanged ? (pack == PackRegistry.ClayLight ? PackRegistry.ClayDark : PackRegistry.ClayLight) : pack;
                    WindowTheme look = WindowTheme.From(first);
                    if (state == State.OnAccent) look = look.WithPressed(look.Hover);
                    view = new WindowView(window, look, NativeWindowFrameApi.Instance, "Excel",
                        new ButtonAction(() => { }));
                    window.Frame = view.Frame;
                    window.SetContent(view.Root);
                    bool main = state == State.MainAction || state == State.MainThemed || state == State.MainWindowsDark;
                    RebarX rebarx = main ? RebarX.FirstVersion()
                        : RebarX.R4(state == State.MoreDisabled, state == State.Issues0 ? 0 : state == State.Issues1 ? 1 : 3);
                    if (state == State.Written) rebarx.Calculate.Text = "RebarX BBS written …";
                    // Question 8's options: the sheet's name as RebarX writes it (RebarXBbs.SheetName) and «written», or shorter.
                    if (state == State.WrittenSheet) rebarx.Calculate.Text = "RebarX BBS written";
                    if (state == State.WrittenShort) rebarx.Calculate.Text = "BBS written";
                    view.Show(rebarx.Content, new Bodies(rebarx.Content), new ShellViewInfo("RebarX", null, "Book1"));
                    if (state == State.Waiting) view.ShowLine(new LineMessage(LineState.WaitingForHost));
                    if (state == State.NoMore) view.OpenPage("rebarx.inputs");
                    if (state == State.Loading) view.ShowLine(new LineMessage(LineState.Loading));
                    if (state == State.Running) view.ShowLine(new LineMessage(LineState.Running));

                    Size size = client.IsEmpty ? Screen.PrimaryScreen.WorkingArea.Size - new Size(80, 80) : Scale(client, window.Dpi);
                    Size frame = window.Size - window.ClientSize;
                    window.Size = client.IsEmpty ? size : size + frame;
                }
                var host = new WindowHost(window, view, owner, state, pack);
                window.Tag = host;
                return window;
            }
            catch
            {
                view?.Dispose();
                window?.Dispose();
                owner.Dispose();
                throw;
            }
        }

        private static Size Scale(Size logical, int dpi) =>
            new Size(DpiScale.ToPixels(logical.Width, dpi), DpiScale.ToPixels(logical.Height, dpi));

        /// <summary>The elements each state is about, in marker order: the normal state marks every part.</summary>
        private static IEnumerable<Marker> Markers(Form form, State state)
        {
            var a1 = (ToolStrip)Find(form, "A1");
            var a2 = (ToolStrip)Find(form, "A2");
            Control a3 = Find(form, "a3");
            var e = (StatusStrip)Find(form, "E");
            switch (state)
            {
                case State.OnAccent:
                case State.OnTertiary:
                    yield return ItemMarker(a1, "a1.sidebar-toggle");
                    yield return ItemMarker(a2, "a2.activity-toggle");
                    break;
                case State.MainThemed:
                case State.MainWindowsDark:
                    yield return ItemMarker(a2, "a2.main");
                    break;
                case State.Normal:
                case State.MainAction:
                    foreach (string id in new[] { "a1.menu", "a1.sidebar-toggle", "a1.back", "a1.forward" })
                        yield return ItemMarker(a1, id);
                    yield return ItemMarker(a2, "a2.title");
                    if (state == State.MainAction) yield return ItemMarker(a2, "a2.main");
                    yield return ItemMarker(a2, "a2.more");
                    yield return ItemMarker(a2, "a2.share");
                    yield return ItemMarker(a2, "a2.activity-toggle");
                    yield return new Marker("A3 Minimize, Maximize, Close", a3);
                    yield return ItemMarker(e, "e1");
                    foreach (ToolStripItem status in e.Items.Cast<ToolStripItem>().Where(i => i.Name.StartsWith("rebarx.", StringComparison.Ordinal)))
                        yield return ItemMarker(e, status.Name);
                    Control b = Find(form, "B");
                    if (b.Visible) yield return new Marker("B, the sidebar (part 2)", b);
                    yield return new Marker("C1, the page (part 3)", Find(form, "C1"));
                    if (state == State.Normal) yield return new Marker("The window and its edge", form);
                    break;
                case State.MoreOpen:
                    yield return ItemMarker(a2, "a2.more");
                    var more = (ToolStripDropDownButton)a2.Items["a2.more"];
                    foreach (ToolStripItem entry in more.DropDownItems)
                        yield return new Marker("⋯ More: " + entry.Text, more.DropDown, () => entry.Bounds);
                    break;
                case State.Loading:
                case State.Running:
                    yield return ItemMarker(e, "e1");
                    break;
                case State.Issues0:
                case State.Issues1:
                    yield return ItemMarker(e, "rebarx.issue-count");
                    break;
                case State.ThemeChanged:
                    yield return new Marker("The window after the theme changed while it was open", form);
                    break;
                case State.SidebarOver:
                    yield return ItemMarker(a1, "a1.sidebar-toggle");
                    yield return new Marker("B over the page, at 700 or less", Find(form, "B"));
                    break;
                case State.MoreClosed:
                    yield return ItemMarker(a2, "a2.more");
                    break;
                case State.MoreDisabled:
                    yield return ItemMarker(a2, "a2.more");
                    var moreOff = (ToolStripDropDownButton)a2.Items["a2.more"];
                    foreach (ToolStripItem entry in moreOff.DropDownItems)
                        yield return new Marker("⋯ More: " + entry.Text + " (not available)", moreOff.DropDown, () => entry.Bounds);
                    break;
                case State.Waiting:
                    yield return ItemMarker(e, "e1");
                    yield return ItemMarker(e, "e1.retry");
                    break;
                case State.Written:
                case State.WrittenSheet:
                case State.WrittenShort:
                    yield return ItemMarker(e, "rebarx.calculate");
                    break;
                case State.CloseHover:
                    yield return new Marker("A3 Close under the pointer", a3);
                    break;
                case State.Inactive:
                    yield return ItemMarker(a2, "a2.title");
                    yield return new Marker("A3 while the window is not active", a3);
                    break;
                case State.Activity:
                    yield return ItemMarker(a2, "a2.activity-toggle");
                    yield return new Marker("D5, the Activity panel (part 4)", Find(form, "D5"));
                    break;
                case State.SidebarOff:
                    yield return ItemMarker(a1, "a1.sidebar-toggle");
                    yield return new Marker("C1, the page", Find(form, "C1"));
                    break;
                case State.Focus:
                    yield return ItemMarker(a1, "a1.sidebar-toggle");
                    break;
                case State.NoMore:
                    yield return ItemMarker(a2, "a2.title");
                    yield return new Marker("A2: no ⋯ More on a page with no further actions", a2);
                    break;
                case State.Maximised:
                    yield return new Marker("A, the top row, maximised", Find(form, "A"));
                    yield return new Marker("A3, restore", a3);
                    break;
            }
        }

        private static Marker ItemMarker(ToolStrip strip, string id)
        {
            ToolStripItem item = strip.Items[id];
            if (item == null) throw new InvalidOperationException(strip.Name + " has no item " + id + ".");
            string label = id + (string.IsNullOrEmpty(item.Text) ? "" : " «" + item.Text + "»");
            return new Marker(label, strip, () => item.Bounds);
        }

        private static Control Find(Control parent, string name)
        {
            Control[] found = parent.Controls.Find(name, true);
            if (found.Length == 0) throw new InvalidOperationException("The window has no part " + name + ".");
            return found[0];
        }

        /// <summary>RebarX's window content, as the record holds it.</summary>
        private sealed class RebarX
        {
            private RebarX(WindowContent content, StatusItem calculate)
            {
                Content = content;
                Calculate = calculate;
            }

            public WindowContent Content { get; }

            public StatusItem Calculate { get; }

            /// <summary>
            /// R4's shape, by the owner's #526 answers: no main action in A2.2; Recognize again in ⋯ More; Calculate in E2
            /// with its state text, beside the count of issues, which opens the Issues tab (6e3).
            /// </summary>
            public static RebarX R4(bool recognizeOff = false, int issues = 3)
            {
                // Not available: no reason is given, so the window's own fallback words show («Not available yet», #306 must 5).
                var recognize = recognizeOff
                    ? new PageAction("rebarx.recognize", "Recognize again", null, new ButtonAction(() => { }, canRun: () => false))
                    : Other("rebarx.recognize", "Recognize again");
                var schedule = new WindowPage("rebarx.schedule", "Bar schedule", actions: new[] { recognize }, opensWithTab: "rebarx.issues");
                var calculate = new StatusItem("rebarx.calculate", "Calculate · inputs changed", action: new ButtonAction(() => { }));
                return Make(schedule, calculate, issues);
            }

            /// <summary>Main's 6e3 shape (#506): Write schedule in A2.2, Check the inputs and Export the schedule in ⋯ More.</summary>
            public static RebarX FirstVersion()
            {
                var write = new PageAction("rebarx.write-schedule", "Write schedule", null,
                    new ButtonAction(() => { }, emphasis: ButtonEmphasis.Primary));
                var schedule = new WindowPage("rebarx.schedule", "Bar schedule",
                    actions: new[] { Other("rebarx.check", "Check the inputs"), write, Other("rebarx.export", "Export the schedule") },
                    opensWithTab: "rebarx.issues");
                return Make(schedule, null, 3);
            }

            private static RebarX Make(WindowPage schedule, StatusItem calculate, int issueCount)
            {
                var inputs = new WindowPage("rebarx.inputs", "Inputs");
                var piles = new PageElement("rebarx.piles", "Piles", new[] { schedule, inputs });
                var group = new PageGroup("rebarx", "RebarX", PageGroupKind.Module, new[] { piles });
                var issues = new SideTab("rebarx.issues", "Issues", new[] { Other("rebarx.issues.refresh", "Check again") });
                // The count's words are 6e3's test's, the record's only source (RebarXFirstVersionTests.Issues: count + " issues").
                var count = new StatusItem("rebarx.issue-count", issueCount + " issues", StatusTone.Warning, opensTab: "rebarx.issues");
                var items = calculate == null ? new[] { count } : new[] { count, calculate };
                return new RebarX(new WindowContent(new[] { group }, new[] { issues }, items), calculate);
            }

            private static PageAction Other(string id, string label) => new PageAction(id, label, null, new ButtonAction(() => { }));
        }

        /// <summary>No page or tab draws a body in part 1: C's states are part 3's.</summary>
        private sealed class Bodies : IShellContent
        {
            public Bodies(WindowContent content)
            {
                Content = content;
            }

            public WindowContent Content { get; }

            public Control CreatePageBody(string pageId) => null;

            public Control CreateTabBody(string tabId) => null;

            public void Dispose()
            {
            }
        }

        /// <summary>Runs a state's step once the window is shown, and owns what the window needs beside it.</summary>
        private sealed class WindowHost
        {
            private readonly ShellWindow _window;
            private readonly WindowView _view;
            private readonly Form _owner;
            private readonly State _state;
            private readonly Pack _pack;
            private Form _elsewhere;
            private bool _stepped;

            public WindowHost(ShellWindow window, WindowView view, Form owner, State state, Pack pack)
            {
                _pack = pack;
                _window = window;
                _view = view;
                _owner = owner;
                _state = state;
                window.Shown += (s, e) => Step();
                window.Disposed += (s, e) =>
                {
                    _view.Dispose();
                    _elsewhere?.Dispose();
                    _owner.Dispose();
                };
            }

            public bool Ready
            {
                get
                {
                    if (!_stepped || !_window.Visible) return false;
                    switch (_state)
                    {
                        case State.MoreOpen:
                        case State.MoreDisabled: return More.DropDown.Visible;
                        case State.MoreClosed: return !More.DropDown.Visible;
                        case State.Inactive: return Form.ActiveForm != _window;
                        case State.Maximised: return _window.WindowState == FormWindowState.Maximized;
                        default: return true;
                    }
                }
            }

            private ToolStripDropDownButton More =>
                (ToolStripDropDownButton)((ToolStrip)_window.Controls.Find("A2", true)[0]).Items["a2.more"];

            private void Step()
            {
                switch (_state)
                {
                    case State.MoreOpen:
                    case State.MoreDisabled:
                        More.ShowDropDown();
                        break;
                    case State.MoreClosed:
                        // Opened from the keyboard, then closed with Escape: focus goes back to ⋯ More (APG menu button).
                        var a2 = (ToolStrip)_window.Controls.Find("A2", true)[0];
                        SendMessage(_window.Handle, 0x0127, (IntPtr)((1 << 16) | 2), IntPtr.Zero);
                        a2.Focus();
                        More.Select();
                        More.ShowDropDown();
                        // Escape as the keyboard sends it to the open menu (WM_KEYDOWN, VK_ESCAPE).
                        PostMessage(More.DropDown.Handle, 0x0100, (IntPtr)0x1B, IntPtr.Zero);
                        break;
                    case State.ThemeChanged:
                        _view.ApplyTheme(WindowTheme.From(_pack));
                        break;
                    case State.OnAccent:
                    case State.OnTertiary:
                        // The Activity toggle on, and the pointer over the sidebar toggle (its hover fill).
                        Press("A2", "a2.activity-toggle");
                        ((ToolStrip)_window.Controls.Find("A1", true)[0]).Items["a1.sidebar-toggle"].Select();
                        break;
                    case State.MainThemed:
                    {
                        // Supabase's primary Button (Button.tsx@86c813ec:30-37): dark:bg-brand-500, dark:border-brand/30,
                        // from the pack. Its text-foreground is 2.96:1 on Clay's brand-500, so the words take the pack's
                        // brand-fill-foreground, Oxygen's role for words on a brand fill (5.90:1).
                        var b = (Button)_window.Controls.Find("a2.main", true)[0];
                        var c = new WinFormsColors(_pack.Colors);
                        b.FlatStyle = FlatStyle.Flat;
                        b.UseVisualStyleBackColor = false;
                        b.BackColor = c.Brand500;
                        b.ForeColor = c.BrandFillForeground;
                        b.FlatAppearance.BorderColor = Color.FromArgb(255, Blend(c.Brand500, c.BrandDefault, 0.3));
                        break;
                    }
                    case State.MainWindowsDark:
                    {
                        // Windows' own dark button: the theme class Explorer uses (undocumented).
                        var b = (Button)_window.Controls.Find("a2.main", true)[0];
                        SetWindowTheme(b.Handle, "DarkMode_Explorer", null);
                        b.Invalidate();
                        break;
                    }
                    case State.SidebarOver:
                        Press("A1", "a1.sidebar-toggle");
                        break;
                    case State.CloseHover:
                        ((CaptionButtons)_window.Controls.Find("a3", true)[0]).Hover = CaptionPart.Close;
                        break;
                    case State.Inactive:
                        // Another window takes the focus, off the screen, as when the user clicks elsewhere.
                        _elsewhere = new Form { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual,
                            Location = new Point(-32000, -32000), Size = new Size(100, 100) };
                        _elsewhere.Show();
                        _elsewhere.Activate();
                        break;
                    case State.Activity:
                        Press("A2", "a2.activity-toggle");
                        break;
                    case State.SidebarOff:
                        Press("A1", "a1.sidebar-toggle");
                        break;
                    case State.Maximised:
                        _window.WindowState = FormWindowState.Maximized;
                        break;
                    case State.Focus:
                        // As a keyboard user reaches A1: focus cues shown (WM_CHANGEUISTATE, UIS_CLEAR, UISF_HIDEFOCUS),
                        // the strip focused, its first active button selected.
                        var a1 = (ToolStrip)_window.Controls.Find("A1", true)[0];
                        SendMessage(_window.Handle, 0x0127, (IntPtr)((1 << 16) | 2), IntPtr.Zero);
                        a1.Focus();
                        a1.Items["a1.sidebar-toggle"].Select();
                        a1.Invalidate();
                        break;
                }
                _stepped = true;
            }

            [System.Runtime.InteropServices.DllImport("user32.dll")]
            private static extern bool PostMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);

            [System.Runtime.InteropServices.DllImport("uxtheme.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
            private static extern int SetWindowTheme(IntPtr window, string app, string list);

            [System.Runtime.InteropServices.DllImport("user32.dll")]
            private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);

            private static Color Blend(Color under, Color over, double a) => Color.FromArgb(
                (int)Math.Round(under.R + (over.R - under.R) * a), (int)Math.Round(under.G + (over.G - under.G) * a),
                (int)Math.Round(under.B + (over.B - under.B) * a));

            private void Press(string strip, string id) =>
                ((ToolStrip)_window.Controls.Find(strip, true)[0]).Items[id].PerformClick();
        }
    }
}
