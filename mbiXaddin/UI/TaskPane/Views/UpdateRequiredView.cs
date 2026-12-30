// UpdateRequiredView.cs — the mandatory-update panel shown in the task pane.
//
// Rebuilt as a status sheet: a heading, a bordered card stating the facts, the one action, and the
// release notes. Four blocks separated by space, not by rules. The previous layout was an alert
// dialog — a 32pt centred glyph and an 18pt centred bold title over a pastel orange card — which told
// the user something had gone wrong. Nothing had; the add-in is simply locked until an update installs.
//
// The card adds the only genuinely new information on the screen: the version the user IS running,
// beside the one on offer. Before this, a locked-out user could see what was coming but not what they
// had, so a one-patch bump and a year-behind install looked identical.
//
// Every user-visible string comes from Core.UI.RequiredUpdateCopy, and every colour, size and font from
// Infrastructure.UI.DialogTheme. This control is WinForms and cannot be linked into the net8 test
// projects, and the whole path is dormant (no manifest has ever shipped isRequired:true), so anything
// written inline here is something nothing can verify — which is how it came to name a ribbon button
// that does not exist.
//
// ZERO GDI BEYOND FONTS. The card's border is a Panel with 1px padding whose child fills everything
// except that ring. There is no Paint handler, so the Pen-per-paint leak this file used to carry is
// not fixed but structurally impossible. Ledger: Font x5 (owned, disposed), Pen x0, Brush x0,
// GraphicsPath x0. The install button is a native FlatStyle.System Button — no custom paint at all.

using mbiXaddin.Core;
using mbiXaddin.Core.Logging;
using mbiXaddin.Core.UI;
using mbiXaddin.Infrastructure.UI;
using mbiXaddin.Infrastructure.Update;
using System.Drawing;
using System.Windows.Forms;

namespace mbiXaddin.UI.TaskPane.Views
{
    public class SimpleUpdateView : UserControl, IActivatable
    {
        private readonly UpdateCheckResult _updateInfo;
        private readonly ILoggerService _logger;
        private readonly System.Func<System.Threading.Tasks.Task> _onInstall;

        private Button _btnInstall;
        private readonly IAddinState _state;
        private bool _installStarted;

        // Fonts are owned by this control and disposed below — WinForms does NOT dispose a Font that
        // was assigned to a control's Font property.
        private readonly Font _titleFont = DialogTheme.FontTitle();
        private readonly Font _bodyFont = DialogTheme.FontBody();
        private readonly Font _bodyStrongFont = DialogTheme.FontBodyStrong();
        private readonly Font _labelFont = DialogTheme.FontLabel();
        private readonly Font _sectionFont = DialogTheme.FontSection();

        // Labels that wrap. Their MaximumSize is bound to the live content width on every layout pass;
        // an AutoSize label with no MaximumSize takes its one-line preferred width and does not wrap.
        private Label _heading;
        private Label _lblAvailable;
        private Label _lblReason;
        private Label _lblInstruction;
        private Label _lblNotes;

        /// <param name="onInstall">
        /// Runs the update. Null when the caller has no way to start one — the pane then points at the
        /// ribbon instead of showing a button it cannot honour.
        /// </param>
        public SimpleUpdateView(UpdateCheckResult updateInfo, ILoggerService logger, IAddinState state,
                                System.Func<System.Threading.Tasks.Task> onInstall = null)
        {
            _updateInfo = updateInfo;
            _logger = logger;
            _onInstall = onInstall;
            _state = state;

            // DoubleBuffered alone only buffers this control's own painting. OptimizedDoubleBuffer plus
            // AllPaintingInWmPaint stops WinForms erasing the background in a separate message first —
            // that erase is the white flash seen while dragging the pane wider.
            DoubleBuffered = true;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);

            InitializeUI();
            _state.Changed += RefreshInstallButton;
            RefreshInstallButton(_state.Snapshot);
        }

        private void InitializeUI()
        {
            BackColor = DialogTheme.Surface;
            Padding = new Padding(DialogTheme.Scale(16), DialogTheme.Scale(16),
                                  DialogTheme.Scale(16), DialogTheme.Scale(20));

            // AutoScroll with a Top-docked AutoSize stack. Dock=Fill on an AutoSize panel is
            // self-cancelling — Fill pins it to the client height, so it can never report needing more
            // room and nothing ever scrolls. Release notes are server-supplied and unbounded, and a
            // task pane on a laptop is often under 500px tall.
            AutoScroll = true;

            // Four blocks, one boundary. An earlier draft had six dividing elements and three section
            // headers on a 350px column; each was defensible alone, but together they chopped a short
            // pane into pieces. Only the card's own edge is left, and blocks are separated by space.
            var stack = NewStack(1);
            stack.Dock = DockStyle.Top;

            _heading = BuildHeader();
            stack.Controls.Add(_heading);
            stack.Controls.Add(BuildFactsCard());
            stack.Controls.Add(BuildAction());

            if (RequiredUpdateCopy.HasNotes(_updateInfo?.ReleaseNotes))
                stack.Controls.Add(BuildNotes());

            Controls.Add(stack);

            Resize += (s, e) => ApplyWrapWidths();
            ApplyWrapWidths();
        }

        // ── Sections ──────────────────────────────────────────────────────────────────────────────

        /// <summary>
        /// The heading, and nothing else. No warning glyph: the word "Critical" already carries the
        /// severity, and an icon that only repeats the title costs a column and a colour.
        /// No summary line either — it read "Version 1.0.1.75 is ready" directly above a card whose
        /// Available row states the same number, beside the version you are actually on.
        /// </summary>
        private Label BuildHeader() => new Label
        {
            Text = RequiredUpdateCopy.Title,
            Font = _titleFont,
            ForeColor = DialogTheme.Body,
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(0, 0, 0, DialogTheme.Scale(14))
        };

        /// <summary>
        /// The bordered facts card. The border is the frame Panel's 1px padding — the child fills
        /// everything except that ring — so no Pen and no Paint handler are involved.
        /// </summary>
        private Control BuildFactsCard()
        {
            var frame = new BufferedPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                BackColor = DialogTheme.FieldBorder,
                Padding = new Padding(DialogTheme.Scale(1)),
                Margin = Padding.Empty
            };

            var card = NewStack(1);
            card.Dock = DockStyle.Top;
            card.BackColor = DialogTheme.FieldFill;
            card.Padding = new Padding(DialogTheme.Scale(12), DialogTheme.Scale(10),
                                       DialogTheme.Scale(12), DialogTheme.Scale(12));

            // Two one-line rows do not need a rule between them — spacing is enough, and a rule per row
            // is what made the card look like a table of many things instead of two facts.
            card.Controls.Add(NewFieldRow(RequiredUpdateCopy.FieldInstalled, Identity.Version));

            // Conditional, never hidden: an invisible control still contributes its margins.
            string offered = _updateInfo?.NewVersion;
            if (!string.IsNullOrWhiteSpace(offered))
                card.Controls.Add(NewFieldRow(RequiredUpdateCopy.FieldAvailable, offered, true));

            // No "Why this is required" label above it. The sentence explains itself, and a caption
            // that only restates what follows costs a line and adds a division.
            _lblReason = new Label
            {
                Text = RequiredUpdateCopy.LockExplanation,
                Font = _bodyFont,
                ForeColor = DialogTheme.Label,
                AutoSize = true,
                Anchor = AnchorStyles.Left,
                Margin = new Padding(0, DialogTheme.Scale(10), 0, 0)
            };
            card.Controls.Add(_lblReason);

            frame.Controls.Add(card);
            return frame;
        }

        /// <summary>
        /// The one thing the user must do. A real button when this pane was given a way to run the
        /// install, and only then — otherwise it falls back to pointing at the ribbon.
        /// <para>
        /// That condition is not defensive padding. A button that looks live and does nothing is worse
        /// than a sentence, and this panel already shipped once naming a control that did not exist.
        /// </para>
        /// </summary>
        private Control BuildAction()
        {
            if (_onInstall != null) return BuildInstallButton();
            return BuildRibbonPointer();
        }

        /// <summary>
        /// A native button, deliberately — not the FluentButton the dialogs use.
        /// <para>
        /// FluentButton clears itself to <c>Parent.BackColor</c> before painting, and this pane's
        /// containers are <c>Color.Transparent</c>, so filling with a transparent brush left BLACK
        /// edges around it. Office task panes are also chrome the user reads as part of Excel rather
        /// than as our dialog surface, so FlatStyle.System — the real Windows button — belongs here
        /// more than a custom-painted one does.
        /// </para>
        /// <para>
        /// AutoSize with GrowAndShrink is what keeps the width stable: a fixed Width inside a
        /// percent-width TableLayoutPanel column was being re-stretched on resize.
        /// </para>
        /// </summary>
        private Control BuildInstallButton()
        {
            _btnInstall = new Button
            {
                Text = RequiredUpdateCopy.ButtonInstall,
                FlatStyle = FlatStyle.System,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(DialogTheme.Scale(14), DialogTheme.Scale(4),
                                      DialogTheme.Scale(14), DialogTheme.Scale(4)),
                MinimumSize = new Size(DialogTheme.Scale(120), DialogTheme.ButtonHeight),
                Anchor = AnchorStyles.Left,
                Margin = new Padding(0, DialogTheme.Scale(16), 0, 0),
                UseVisualStyleBackColor = true
            };
            _btnInstall.Click += OnInstallClicked;
            return _btnInstall;
        }

        private async void OnInstallClicked(object sender, System.EventArgs e)
        {
            if (_onInstall == null || _installStarted || !_btnInstall.Enabled) return;

            _installStarted = true;
            RefreshInstallButton(_state.Snapshot);
            try
            {
                await _onInstall();
            }
            catch (System.Exception ex)
            {
                _logger?.LogError("Install from the update pane failed.", ex, "UpdatePane");
            }
            finally
            {
                // The command handles offline, cancellation and installer failures itself.
                // Its Task completing normally does not mean a deployment is pending.
                _installStarted = false;
                RefreshInstallButton(_state.Snapshot);
            }
        }

        private void RefreshInstallButton(AddinSnapshot snapshot)
        {
            if (IsDisposed) return;
            // The pane can outlive the mandatory offer after a reconnect.
            bool optional = !snapshot.IsUpdateRequired;
            var button = RequiredUpdateCopy.InstallButton(snapshot.UpdateState, _installStarted);
            _heading.Text = optional ? RequiredUpdateCopy.OptionalTitle(snapshot.UpdateState) : RequiredUpdateCopy.Title;
            if (_lblAvailable != null) _lblAvailable.Text = snapshot.NewVersion ?? "";
            if (_lblNotes != null) _lblNotes.Text = RequiredUpdateCopy.Notes(snapshot.UpdateNotes);
            if (_lblInstruction != null) _lblInstruction.Visible = !optional;
            if (_btnInstall != null && !_btnInstall.IsDisposed)
            {
                _btnInstall.Visible = !optional;
                _btnInstall.Enabled = !optional && button.Enabled;
                _btnInstall.Text = button.Label;
            }
            _lblReason.Text = !string.IsNullOrEmpty(button.ScreenTip) ? button.ScreenTip
                : snapshot.UpdateState == UpdateStatus.UpToDate ? UpdateLabels.UpToDate
                : optional ? RequiredUpdateCopy.NoLongerRequired : RequiredUpdateCopy.LockExplanation;
        }

        private Control BuildRibbonPointer()
        {
            var action = new BufferedTable
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                BackColor = DialogTheme.Surface,
                Margin = new Padding(0, DialogTheme.Scale(14), 0, 0),
                ColumnCount = 2,
                RowCount = 1
            };
            action.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, DialogTheme.Scale(3)));
            action.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            action.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            // Dock=Fill gives the stripe the full height of the row, whatever the sentence wraps to.
            // The explicit Size is load-bearing: an AutoSize row measures a Panel by its PREFERRED
            // size, and a Panel's default is 200x100 — without this the stripe silently forced the
            // action row to ~100px tall and opened a gap under the card.
            var bar = new BufferedPanel
            {
                Size = new Size(DialogTheme.Scale(4), DialogTheme.Scale(1)),
                Dock = DockStyle.Fill,
                BackColor = DialogTheme.AccentQuestion,
                Margin = new Padding(0, 0, DialogTheme.Scale(12), 0)
            };

            // The stripe takes its height from this label's margins, so the vertical padding here is
            // what makes it readable. Without it the row is exactly one line tall and the only
            // accent on the panel shrinks to a tick mark nobody notices.
            _lblInstruction = new Label
            {
                Text = RequiredUpdateCopy.Instruction,
                Font = _bodyStrongFont,
                ForeColor = DialogTheme.Body,
                AutoSize = true,
                Anchor = AnchorStyles.Left,
                Margin = new Padding(0, DialogTheme.Scale(3), 0, DialogTheme.Scale(3))
            };

            action.Controls.Add(bar, 0, 0);
            action.Controls.Add(_lblInstruction, 1, 0);
            return action;
        }

        private Control BuildNotes()
        {
            var notes = NewStack(1);
            notes.Dock = DockStyle.Fill;
            notes.Margin = new Padding(0, DialogTheme.Scale(18), 0, 0);

            notes.Controls.Add(new Label
            {
                Text = RequiredUpdateCopy.SectionWhatsNew,
                Font = _sectionFont,
                ForeColor = DialogTheme.TextMuted,
                AutoSize = true,
                Anchor = AnchorStyles.Left,
                Margin = new Padding(0, 0, 0, DialogTheme.Scale(6))
            });

            _lblNotes = new Label
            {
                Text = RequiredUpdateCopy.Notes(_updateInfo?.ReleaseNotes),
                Font = _bodyFont,
                ForeColor = DialogTheme.Label,
                AutoSize = true,
                Anchor = AnchorStyles.Left,
                Margin = Padding.Empty
            };
            notes.Controls.Add(_lblNotes);
            return notes;
        }

        // ── Builders ──────────────────────────────────────────────────────────────────────────────

        /// <summary>
        /// TableLayoutPanel does not double-buffer. Dragging the task pane wider fires dozens of Resize
        /// events a second, each rebinding label widths and repainting every nested panel — which is
        /// exactly what the flicker was. WinForms exposes DoubleBuffered as protected, so a subclass is
        /// the supported way to turn it on; the reflection trick people reach for is the same thing
        /// through a keyhole.
        /// </summary>
        private sealed class BufferedTable : TableLayoutPanel
        {
            public BufferedTable() { DoubleBuffered = true; }
        }

        /// <summary>Same reason as <see cref="BufferedTable"/> — used for the card frame and the rules.</summary>
        private sealed class BufferedPanel : Panel
        {
            public BufferedPanel() { DoubleBuffered = true; }
        }

        private static TableLayoutPanel NewStack(int columns)
        {
            var t = new BufferedTable
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = columns,
                Margin = Padding.Empty,
                BackColor = Color.Transparent
            };
            for (int i = 0; i < columns; i++)
                t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F / columns));
            return t;
        }

        /// <summary>A short key/value pair side by side — for values that cannot wrap, like a version.</summary>
        private Control NewFieldRow(string key, string value, bool available = false)
        {
            var row = new BufferedTable
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Margin = Padding.Empty,
                BackColor = Color.Transparent,
                ColumnCount = 2,
                RowCount = 1
            };
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            row.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            row.Controls.Add(new Label
            {
                Text = key,
                Font = _labelFont,
                ForeColor = DialogTheme.Label,
                AutoSize = true,
                Anchor = AnchorStyles.Left,
                Margin = Padding.Empty
            }, 0, 0);

            var field = new Label
            {
                Text = value,
                Font = _bodyStrongFont,
                ForeColor = DialogTheme.Body,
                AutoSize = true,
                Anchor = AnchorStyles.Right,
                Margin = Padding.Empty
            };
            if (available) _lblAvailable = field;
            row.Controls.Add(field, 1, 0);

            return row;
        }

        // ── Wrapping ──────────────────────────────────────────────────────────────────────────────

        /// <summary>
        /// Binds every wrapping label to the width it actually has. Runs on every resize, including the
        /// one AutoScroll triggers when a scrollbar appears and takes ~17px of width.
        /// </summary>
        private void ApplyWrapWidths()
        {
            int content = ClientSize.Width - Padding.Horizontal;
            if (content <= 0) return;

            // Bail out when nothing moved. Dragging the pane wider fires Resize dozens of times a
            // second and several of those arrive at the same width; without this each one still ran a
            // layout pass. This is the cheapest of the three anti-flicker measures and the one that
            // removes the most work.
            if (content == _lastBoundWidth) return;
            _lastBoundWidth = content;

            // One layout pass for all four labels instead of one per label. Each MaximumSize
            // assignment would otherwise re-run layout for the whole nested tree beneath us.
            SuspendLayout();
            try
            {
                    Bind(_lblNotes, content);

                // Inside the card: less its 1px frame and its horizontal padding.
                int cardInner = content - DialogTheme.Scale(2) - DialogTheme.Scale(24);
                Bind(_lblReason, cardInner);

                // Beside the accent stripe and its gap.
                Bind(_lblInstruction, content - DialogTheme.Scale(13));
            }
            finally
            {
                ResumeLayout(true);
            }
        }

        /// <summary>Last content width the labels were bound to; -1 until the first pass.</summary>
        private int _lastBoundWidth = -1;

        /// <summary>The inequality guard matters: reassigning MaximumSize unconditionally re-triggers layout.</summary>
        private static void Bind(Label label, int width)
        {
            if (label == null || width <= 0) return;
            var size = new Size(width, 0);
            if (label.MaximumSize != size) label.MaximumSize = size;
        }

        public void OnActivated() => Focus();

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _state.Changed -= RefreshInstallButton;
                _titleFont?.Dispose();
                _bodyFont?.Dispose();
                _bodyStrongFont?.Dispose();
                _labelFont?.Dispose();
                _sectionFont?.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
