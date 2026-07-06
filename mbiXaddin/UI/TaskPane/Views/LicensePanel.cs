/* ========================================================================================================
 * FILE: LicensePanel.cs
 * NAMESPACE: mbiXaddin.UI.TaskPane.Views
 * --------------------------------------------------------------------------------------------------------
 * License tab — shows full subscription details.
 * Uses SystemColors, async loading with spinner, Office-style sections.
 * ======================================================================================================== */

using mbiXaddin.Core;
using mbiXaddin.Core.Licensing;
using System;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace mbiXaddin.UI.TaskPane.Views
{
    public sealed class LicensePanel : UserControl, IActivatable
    {
        private readonly IAddinState _state;
        private Panel _contentPanel;
        private Label _spinner;
        private bool _loading;

        public LicensePanel(IAddinState state)
        {
            _state = state ?? throw new ArgumentNullException(nameof(state));
            Dock = DockStyle.Fill;
            BackColor = SystemColors.Window;
            BuildLayout();
        }

        // ════════════════════════════════════════════════════════════
        // LAYOUT
        // ════════════════════════════════════════════════════════════

        private void BuildLayout()
        {
            // Spinner (centered)
            _spinner = new Label
            {
                Text = "●",
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font(SystemFonts.MessageBoxFont.FontFamily, 18f),
                ForeColor = SystemColors.Highlight,
                Visible = false
            };

            // Content
            _contentPanel = new Panel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                Padding = new Padding(16, 20, 16, 12),
                BackColor = SystemColors.Window
            };

            // Refresh button at bottom
            var pnlBottom = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 40,
                Padding = new Padding(16, 8, 16, 8),
                BackColor = SystemColors.Window
            };
            var btn = new Button
            {
                Text = "Refresh",
                Width = 80,
                Height = 26,
                Dock = DockStyle.Right,
                FlatStyle = FlatStyle.System,
                Cursor = Cursors.Hand
            };
            btn.Click += async (s, e) => await LoadAsync();
            pnlBottom.Controls.Add(btn);

            Controls.Add(_contentPanel);
            Controls.Add(_spinner);
            Controls.Add(pnlBottom);
        }

        // ════════════════════════════════════════════════════════════
        // IActivatable
        // ════════════════════════════════════════════════════════════

        public async void OnActivated() => await LoadAsync();

        private async Task LoadAsync()
        {
            if (_loading) return;
            _loading = true;

            ShowSpinner(true);

            // Snapshot is immutable — safe to read from any thread
            var snap = await Task.Run(() => _state.Snapshot);

            Action buildUi = () =>
            {
                BuildContent(snap);
                ShowSpinner(false);
                _loading = false;
            };

            if (InvokeRequired)
                BeginInvoke(buildUi);
            else
                buildUi();
        }

        private void ShowSpinner(bool show)
        {
            Action act = () =>
            {
                _spinner.Visible = show;
                _contentPanel.Visible = !show;
            };
            if (InvokeRequired) BeginInvoke(act);
            else act();
        }

        // ════════════════════════════════════════════════════════════
        // BUILD CONTENT
        // ════════════════════════════════════════════════════════════

        private void BuildContent(AddinSnapshot snap)
        {
            _contentPanel.SuspendLayout();
            _contentPanel.Controls.Clear();

            var user = snap.User;
            var lic = snap.LicenseCheck;
            int y = 0;

            // ── Section: Account ──
            y = AddSection("Account", y);
            y = AddRow("Name", user?.RegisteredName ?? "Guest", SystemColors.ControlText, y);
            y = AddRow("Hardware ID", TruncHwid(user?.HardwareID), SystemColors.GrayText, y);
            y = AddRow("Region", user?.RegionCode ?? "GLOBAL", SystemColors.ControlText, y);

            y += 8;

            // ── Section: Subscription ──
            y = AddSection("Subscription", y);

            string tierText = user?.Tier.ToString() ?? "Free";
            Color tierColor = user?.Tier >= LicenseTier.Premium
                ? SystemColors.Highlight
                : SystemColors.ControlText;
            y = AddRow("Plan", tierText, tierColor, y);

            string statusText = user?.Status.ToString() ?? "None";
            bool isActive = snap.IsLicenseActive;
            Color statusColor = isActive ? Color.FromArgb(16, 137, 62) :
                                statusText == "Expired" ? Color.FromArgb(215, 130, 20) :
                                Color.FromArgb(205, 49, 49);
            y = AddRow("Status", Dot(statusText), statusColor, y);

            string expiry = user?.ExpiryDate?.ToString("dd MMM yyyy") ?? "—";
            bool expired = user?.ExpiryDate.HasValue == true && user.ExpiryDate.Value.Date < DateTime.UtcNow.Date;
            y = AddRow("Expires", expiry, expired ? Color.FromArgb(205, 49, 49) : SystemColors.ControlText, y);

            y += 8;

            // ── Section: Verification ──
            y = AddSection("Verification", y);

            bool online = snap.IsOnline;
            y = AddRow("Network", Dot(online ? "Online" : "Offline"),
                online ? Color.FromArgb(16, 137, 62) : Color.FromArgb(205, 49, 49), y);

            string syncStatus = lic.Status == LicenseSyncStatus.Succeeded ? "Verified" :
                                lic.Status == LicenseSyncStatus.Running ? "Checking..." :
                                lic.Status == LicenseSyncStatus.Failed ? "Failed" :
                                lic.Status == LicenseSyncStatus.CachedGrace ? "Offline (grace)" : "Pending";
            Color syncColor = lic.Status == LicenseSyncStatus.Succeeded ? Color.FromArgb(16, 137, 62) :
                              lic.Status == LicenseSyncStatus.Failed ? Color.FromArgb(205, 49, 49) :
                              Color.FromArgb(215, 130, 20);   // amber: Pending / Checking / CachedGrace
            y = AddRow("Last Check", Dot(syncStatus), syncColor, y);

            // Grace details ("Offline entitlement — verified …, valid until …") ride the Error slot.
            if (lic.Status == LicenseSyncStatus.CachedGrace && !string.IsNullOrEmpty(lic.Error))
                y = AddRow("Grace", Trunc(lic.Error, 45), Color.FromArgb(215, 130, 20), y);

            if (lic.UtcTime > DateTime.MinValue)
                y = AddRow("Checked At", lic.UtcTime.ToLocalTime().ToString("dd MMM, hh:mm tt"), SystemColors.ControlText, y);

            if (lic.Status == LicenseSyncStatus.Failed && !string.IsNullOrEmpty(lic.Error))
                y = AddRow("Error", Trunc(lic.Error, 45), Color.FromArgb(205, 49, 49), y);
            y += 8;

            // ── Section: Network ──


            _contentPanel.ResumeLayout(true);
        }

        // ════════════════════════════════════════════════════════════
        // ROW BUILDERS
        // ════════════════════════════════════════════════════════════

        private int AddSection(string title, int y)
        {
            var lbl = new Label
            {
                Text = title,
                Location = new Point(0, y),
                Size = new Size(_contentPanel.ClientSize.Width - 32, 22),
                Font = new Font(SystemFonts.MessageBoxFont.FontFamily, 8.75f, FontStyle.Bold),
                ForeColor = SystemColors.ControlText,
                Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top
            };
            _contentPanel.Controls.Add(lbl);
            y += 22;

            // Separator line
            var sep = new Panel
            {
                Location = new Point(0, y),
                Size = new Size(_contentPanel.ClientSize.Width - 32, 1),
                BackColor = SystemColors.ControlLight,
                Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top
            };
            _contentPanel.Controls.Add(sep);
            return y + 6;
        }

        private int AddRow(string label, string value, Color valueColor, int y)
        {
            var lblLabel = new Label
            {
                Text = label,
                Location = new Point(4, y),
                Size = new Size(90, 20),
                Font = SystemFonts.MessageBoxFont,
                ForeColor = SystemColors.GrayText,
                TextAlign = ContentAlignment.MiddleLeft
            };

            var lblValue = new Label
            {
                Text = value ?? "—",
                Location = new Point(96, y),
                Size = new Size(_contentPanel.ClientSize.Width - 130, 20),
                Font = new Font(SystemFonts.MessageBoxFont, FontStyle.Regular),
                ForeColor = valueColor,
                TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true,
                Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top
            };

            _contentPanel.Controls.Add(lblLabel);
            _contentPanel.Controls.Add(lblValue);
            return y + 22;
        }

        // ════════════════════════════════════════════════════════════
        // HELPERS
        // ════════════════════════════════════════════════════════════

        private static string Dot(string text) => "● " + text;

        private static string Trunc(string s, int max)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Length <= max ? s : s.Substring(0, max) + "...";
        }

        private static string TruncHwid(string hwid)
        {
            if (string.IsNullOrEmpty(hwid) || hwid.Length < 12) return hwid ?? "—";
            return hwid.Substring(0, 8) + "..." + hwid.Substring(hwid.Length - 4);
        }
    }
}