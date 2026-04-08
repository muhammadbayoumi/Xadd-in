using mbiXaddin.Infrastructure.Logging;
using mbiXaddin.Infrastructure.Update;
using System.Drawing;
using System.Windows.Forms;

namespace mbiXaddin.UI.TaskPane.Views
{
    public class SimpleUpdateView : UserControl, IActivatable
    {
        private readonly UpdateCheckResult _updateInfo;
        private readonly ILoggerService _logger;

        // ─── Refined Color Palette ───
        private readonly Color BrandBlue = Color.FromArgb(0, 114, 198);
        private readonly Color SurfaceWhite = Color.White;
        private readonly Color TextPrimary = Color.FromArgb(51, 51, 51);
        private readonly Color TextSecondary = Color.FromArgb(102, 102, 102);
        private readonly Color AlertBg = Color.FromArgb(255, 250, 240);
        private readonly Color AlertBorder = Color.FromArgb(255, 200, 150);

        public SimpleUpdateView(UpdateCheckResult updateInfo, ILoggerService logger)
        {
            _updateInfo = updateInfo;
            _logger = logger;
            this.DoubleBuffered = true;
            InitializeUI();
        }

        private void InitializeUI()
        {
            this.BackColor = SurfaceWhite;
            this.Padding = new Padding(24);

            // Container
            var container = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                RowCount = 3,
                BackColor = SurfaceWhite
            };

            container.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            container.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            container.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            // Header Section
            var header = new Panel
            {
                Dock = DockStyle.Top,
                Height = 100,
                BackColor = SurfaceWhite,
                Margin = new Padding(0, 0, 0, 20)
            };

            // Centered Icon
            var iconPanel = new Panel
            {
                Dock = DockStyle.Top,
                Height = 48,
                BackColor = SurfaceWhite
            };

            var lblIcon = new Label
            {
                Text = "\uE896",
                Font = new Font("Segoe MDL2 Assets", 36F, FontStyle.Regular),
                ForeColor = BrandBlue,
                AutoSize = true,
                Location = new Point((this.Width - 40) / 2, 0)
            };

            this.Resize += (s, e) =>
            {
                lblIcon.Left = (header.Width - lblIcon.Width) / 2;
            };

            iconPanel.Controls.Add(lblIcon);

            // Title
            var lblTitle = new Label
            {
                Text = "Update Required",
                Font = new Font("Segoe UI", 18F, FontStyle.Bold),
                ForeColor = TextPrimary,
                AutoSize = true,
                Dock = DockStyle.Bottom,
                TextAlign = ContentAlignment.MiddleCenter,
                Margin = new Padding(0, 16, 0, 0)
            };

            header.Controls.Add(lblIcon);
            header.Controls.Add(lblTitle);

            // Alert Card
            var card = new Panel
            {
                Dock = DockStyle.Top,
                BackColor = AlertBg,
                Padding = new Padding(16),
                Margin = new Padding(0, 0, 0, 16)
            };

            // Rounded corners effect via border
            card.Paint += (s, e) =>
            {
                e.Graphics.DrawRectangle(
                    new Pen(AlertBorder, 1),
                    0, 0, card.Width - 1, card.Height - 1
                );
            };

            var lblVersion = new Label
            {
                Text = $"Version {_updateInfo.NewVersion} is ready",
                Font = new Font("Segoe UI", 12F, FontStyle.Regular),
                ForeColor = TextPrimary,
                AutoSize = true,
                Dock = DockStyle.Top,
                Margin = new Padding(0, 0, 0, 8)
            };

            var lblInstruction = new Label
            {
                Text = "Click 'Install Update' in the Ribbon to continue",
                Font = new Font("Segoe UI", 10F, FontStyle.Regular),
                ForeColor = TextSecondary,
                AutoSize = true,
                Dock = DockStyle.Top
            };

            card.Controls.Add(lblInstruction);
            card.Controls.Add(lblVersion);

            // Details
            var lblDetails = new Label
            {
                Text = _updateInfo.ReleaseNotes ?? "This update includes security improvements and bug fixes. All features are temporarily disabled until the update is installed.",
                Font = new Font("Segoe UI", 10F, FontStyle.Regular),
                ForeColor = TextSecondary,
                AutoSize = true,
                Dock = DockStyle.Top,
                MaximumSize = new Size(300, 0),
            };

            // Assembly
            container.Controls.Add(header, 0, 0);
            container.Controls.Add(card, 0, 1);
            container.Controls.Add(lblDetails, 0, 2);

            this.Controls.Add(container);

            // Responsive
            this.Resize += (s, e) =>
            {
                lblDetails.MaximumSize = new Size(this.Width - 48, 0);
            };
        }

        public void OnActivated()
        {
            this.Focus();
        }
    }
}