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

        // ─── Modern Minimal Palette ───
        private readonly Color BrandBlue = Color.FromArgb(0, 120, 212);
        private readonly Color SurfaceWhite = Color.White;
        private readonly Color TextDark = Color.FromArgb(32, 32, 32);
        private readonly Color TextGray = Color.FromArgb(120, 120, 120);
        private readonly Color BorderLight = Color.FromArgb(230, 230, 230);
        private readonly Color AlertBg = Color.FromArgb(255, 248, 240);

        public SimpleUpdateView(UpdateCheckResult updateInfo, ILoggerService logger)
        {
            _updateInfo = updateInfo;
            _logger = logger;
            this.DoubleBuffered = true;
            InitializeSimpleUI();
        }

        private void InitializeSimpleUI()
        {
            this.BackColor = SurfaceWhite;
            this.Padding = new Padding(20);

            // Main Layout: Simple vertical stack
            var mainPanel = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                RowCount = 4,
                ColumnCount = 1,
                BackColor = SurfaceWhite
            };

            mainPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // Icon
            mainPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // Title
            mainPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // Info Box
            mainPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100F)); // Details

            // 1. Icon
            var lblIcon = new Label
            {
                Text = "\uE896", // Download icon
                Font = new Font("Segoe MDL2 Assets", 32F, FontStyle.Regular),
                ForeColor = BrandBlue,
                AutoSize = true,
                Dock = DockStyle.Top,
                Margin = new Padding(0, 0, 0, 12)
            };

            // 2. Title
            var lblTitle = new Label
            {
                Text = "Update Required",
                Font = new Font("Segoe UI", 20F, FontStyle.Bold),
                ForeColor = TextDark,
                AutoSize = true,
                Dock = DockStyle.Top,
                Margin = new Padding(0, 0, 0, 16)
            };

            // 3. Alert Box (Simple card)
            var alertBox = new Panel
            {
                Dock = DockStyle.Top,
                BackColor = AlertBg,
                Padding = new Padding(16),
                Margin = new Padding(0, 0, 0, 16),
                Height = 80
            };

            var lblAlert = new Label
            {
                Text = $"Please install v{_updateInfo.NewVersion} via the Ribbon",
                Font = new Font("Segoe UI", 11F, FontStyle.Regular),
                ForeColor = TextDark,
                AutoSize = true,
                Dock = DockStyle.Fill
            };

            // Left blue accent line
            var accentLine = new Panel
            {
                Dock = DockStyle.Left,
                Width = 3,
                BackColor = BrandBlue,
                Margin = new Padding(0, 0, 12, 0)
            };

            alertBox.Controls.Add(lblAlert);
            alertBox.Controls.Add(accentLine);

            // 4. Details
            var lblDetails = new Label
            {
                Text = _updateInfo.ReleaseNotes ?? "Critical updates available. All features paused until installation.",
                Font = new Font("Segoe UI", 10F, FontStyle.Regular),
                ForeColor = TextGray,
                AutoSize = true,
                Dock = DockStyle.Top,
                MaximumSize = new Size(280, 0)
            };

            // Add to layout
            mainPanel.Controls.Add(lblIcon, 0, 0);
            mainPanel.Controls.Add(lblTitle, 0, 1);
            mainPanel.Controls.Add(alertBox, 0, 2);
            mainPanel.Controls.Add(lblDetails, 0, 3);

            this.Controls.Add(mainPanel);

            // Responsive: adjust text wrap on resize
            this.Resize += (s, e) =>
            {
                lblDetails.MaximumSize = new Size(this.Width - 40, 0);
            };
        }

        public void OnActivated()
        {
            this.Focus();
        }
    }
}