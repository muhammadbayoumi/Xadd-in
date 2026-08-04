// UpdateRequiredView.cs — the "Update Required" panel shown in the task pane for a mandatory update.
//
// 9B rebuild: laid out with a single TableLayoutPanel (no manual Left/centering math, no magic-number
// absolute positioning), and every GDI resource is disposed. The previous version created a dead
// iconPanel and re-parented its label, allocated a new Pen on every Paint (a leak in the paint loop),
// never disposed its Fonts, and wired two separate Resize handlers.
//
// Every user-visible string now comes from Core.UI.RequiredUpdateCopy. This control is WinForms and
// cannot be linked into the net8 test projects, and the whole path is dormant (no manifest has ever
// shipped isRequired:true), so wording written inline here is wording nothing can verify — which is
// how it came to name a ribbon button that does not exist.

using mbiXaddin.Core.Logging;
using mbiXaddin.Core.UI;
using mbiXaddin.Infrastructure.Update;
using System.Drawing;
using System.Windows.Forms;

namespace mbiXaddin.UI.TaskPane.Views
{
    public class SimpleUpdateView : UserControl, IActivatable
    {
        private readonly UpdateCheckResult _updateInfo;
        private readonly ILoggerService _logger;

        // ─── Palette ───
        private static readonly Color BrandBlue = Color.FromArgb(0, 114, 198);
        private static readonly Color SurfaceWhite = Color.White;
        private static readonly Color TextPrimary = Color.FromArgb(51, 51, 51);
        private static readonly Color TextSecondary = Color.FromArgb(102, 102, 102);
        private static readonly Color AlertBg = Color.FromArgb(255, 250, 240);
        private static readonly Color AlertBorder = Color.FromArgb(255, 200, 150);

        // Fonts are owned by this control and disposed in Dispose — WinForms does NOT dispose a Font
        // that was assigned to a control's Font property.
        private readonly Font _iconFont = new Font("Segoe MDL2 Assets", 32F, FontStyle.Regular);
        private readonly Font _titleFont = new Font("Segoe UI", 18F, FontStyle.Bold);
        private readonly Font _versionFont = new Font("Segoe UI", 12F, FontStyle.Regular);
        private readonly Font _bodyFont = new Font("Segoe UI", 10F, FontStyle.Regular);

        public SimpleUpdateView(UpdateCheckResult updateInfo, ILoggerService logger)
        {
            _updateInfo = updateInfo;
            _logger = logger;
            DoubleBuffered = true;
            InitializeUI();
        }

        private void InitializeUI()
        {
            BackColor = SurfaceWhite;
            Padding = new Padding(24);

            // AutoScroll + a Top-docked AutoSize stack, so content taller than the pane scrolls instead
            // of being silently cut. Dock=Fill on an AutoSize TableLayoutPanel is self-cancelling — Fill
            // pins it to the client height, so the stack can never report that it needs more room and
            // nothing ever scrolls. Release notes are server-supplied and unbounded, and a task pane on
            // a laptop is often under 500px tall, so "it fits today" is not a property this panel has.
            AutoScroll = true;

            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                ColumnCount = 1,
                RowCount = 4,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                BackColor = SurfaceWhite
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            for (int i = 0; i < 4; i++)
                layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            // Centered icon — a full-width label centered by TextAlign, no manual positioning.
            var lblIcon = new Label
            {
                Text = "",
                Font = _iconFont,
                ForeColor = BrandBlue,
                Dock = DockStyle.Fill,
                Height = 52,
                TextAlign = ContentAlignment.MiddleCenter
            };

            var lblTitle = new Label
            {
                Text = RequiredUpdateCopy.Title,
                Font = _titleFont,
                ForeColor = TextPrimary,
                Dock = DockStyle.Fill,
                Height = 40,
                TextAlign = ContentAlignment.MiddleCenter,
                Margin = new Padding(0, 8, 0, 16)
            };

            // ─── Alert card ───
            var card = new Panel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                BackColor = AlertBg,
                Padding = new Padding(16),
                Margin = new Padding(0, 0, 0, 16)
            };
            card.Paint += (s, e) =>
            {
                // Dispose the Pen each paint (was leaked in the original paint handler).
                using (var pen = new Pen(AlertBorder, 1))
                    e.Graphics.DrawRectangle(pen, 0, 0, card.Width - 1, card.Height - 1);
            };

            var lblVersion = new Label
            {
                Text = RequiredUpdateCopy.VersionLine(_updateInfo?.NewVersion),
                Font = _versionFont,
                ForeColor = TextPrimary,
                AutoSize = true,
                Dock = DockStyle.Top,
                Margin = new Padding(0, 0, 0, 8)
            };
            var lblInstruction = new Label
            {
                Text = RequiredUpdateCopy.Instruction,
                Font = _bodyFont,
                ForeColor = TextSecondary,
                AutoSize = true,
                Dock = DockStyle.Top
            };
            // Docked children stack bottom-to-top by add order, so add the instruction first.
            card.Controls.Add(lblInstruction);
            card.Controls.Add(lblVersion);

            var lblDetails = new Label
            {
                Text = RequiredUpdateCopy.Details(_updateInfo?.ReleaseNotes),
                Font = _bodyFont,
                ForeColor = TextSecondary,
                AutoSize = true,
                Dock = DockStyle.Fill,
                MaximumSize = new Size(300, 0)
            };

            layout.Controls.Add(lblIcon, 0, 0);
            layout.Controls.Add(lblTitle, 0, 1);
            layout.Controls.Add(card, 0, 2);
            layout.Controls.Add(lblDetails, 0, 3);

            Controls.Add(layout);

            // Keep every wrapping label inside the width it actually has.
            //
            // lblVersion and lblInstruction were AutoSize labels with no MaximumSize: an AutoSize label
            // takes its one-line preferred width and does NOT wrap, so the instruction rendered ~297px
            // wide inside the card's 270px content box and its last glyphs were shaved off at the
            // default 350px pane width. Measured, not theoretical. Bounding them makes the text wrap.
            //
            // The card sizes them (it owns the padding they must fit inside); the UserControl sizes the
            // details block. Both fire on every layout pass, including the one AutoScroll triggers when
            // a scrollbar appears and takes ~17px of width.
            card.SizeChanged += (s, e) =>
            {
                int inner = card.ClientSize.Width - card.Padding.Horizontal;
                if (inner <= 0) return;
                lblVersion.MaximumSize = new Size(inner, 0);
                lblInstruction.MaximumSize = new Size(inner, 0);
            };

            Resize += (s, e) =>
            {
                int max = ClientSize.Width - Padding.Horizontal;
                if (max > 0) lblDetails.MaximumSize = new Size(max, 0);
            };
        }

        public void OnActivated() => Focus();

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _iconFont?.Dispose();
                _titleFont?.Dispose();
                _versionFont?.Dispose();
                _bodyFont?.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
