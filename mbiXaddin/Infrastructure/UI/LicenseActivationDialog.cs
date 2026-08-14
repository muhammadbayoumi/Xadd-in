/* ========================================================================================================
 * FILE: LicenseActivationDialog.cs
 * NAMESPACE: mbiXaddin.Infrastructure.UI
 * --------------------------------------------------------------------------------------------------------
 * The dialog shown when a device is NOT licensed (SubscriptionCommand → "Activation Required").
 *
 * Built on the shared design system (FluentDialog chrome + DialogTheme tokens + FluentButton).
 *
 * Layout (Excel "Save your changes to this file?" style, content re-mapped):
 *   - "File name"          → "Device ID (HWID)"  (read-only + an inline Copy icon button)
 *   - "Choose a Location"  → "Choose a plan"     (a CUSTOM picker + list — fully themed, green selection,
 *                                                 lives inside the dialog so it never triggers the
 *                                                 outside-click buzz and shows no Win11 blue highlight)
 *   - a price line under the picker (from the external plans catalog)
 *   - "More options…"      → "Visit website"     (opens Endpoints.WebsiteUri)
 *   - Save / Don't Save…   → [Send]  [Cancel]    (Send opens WhatsApp with a pre-filled request)
 * ======================================================================================================== */

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using mbiXaddin.Core;
using mbiXaddin.Core.Licensing;

namespace mbiXaddin.Infrastructure.UI
{
    public sealed class LicenseActivationDialog : FluentDialog
    {
        private readonly string _hwid;
        private readonly string _pcName;
        private readonly List<LicensePlan> _plans;
        private int _selectedIndex;
        private int _hoverIndex = -1;

        private Panel _pickerBox;
        private ListBox _planList;
        private ToolStripDropDown _dropHost;
        private ToolStripControlHost _listHost;
        private Label _costLabel;
        private CopyIconButton _copyIcon;
        private FluentButton _sendBtn;
        private int _headerHeight;

        // Cached fonts (reused every paint — never allocate inside a paint handler).
        private readonly Font _nameFont = new Font("Segoe UI", 10f);
        private readonly Font _subFont = new Font("Segoe UI", 8.25f);
        private readonly Font _glyphFont = new Font("Segoe UI Semibold", 11f, FontStyle.Bold);

        /// <param name="plansTask">
        /// The live plans read, ALREADY STARTED by the caller and deliberately NOT awaited by it. This
        /// dialog opens at once saying "Loading plans…" and fills the picker when the answer lands.
        /// <para>
        /// It used to be a finished list, which meant the caller awaited the read before opening — and
        /// that was measurably wrong. plans.json is served by raw.githubusercontent.com, which answers
        /// 503 under load; the retry backoff (~2s, then ~4s) outran the caller's own six-second patience
        /// budget, so the user watched nothing happen for six seconds and got an empty picker anyway.
        /// Observed twice in one session. Nobody waits now, and all three attempts get to finish.
        /// </para>
        /// A null task, or one that yields nothing, lands on the same empty state as before.
        /// </param>
        public LicenseActivationDialog(string hwid, string pcName, Task<IReadOnlyList<LicensePlan>> plansTask)
        {
            _hwid = string.IsNullOrWhiteSpace(hwid) ? "N/A" : hwid.Trim();
            _pcName = string.IsNullOrWhiteSpace(pcName) ? Environment.MachineName : pcName.Trim();
            _plans = new List<LicensePlan>();
            _selectedIndex = -1;
            _plansPending = plansTask != null && !plansTask.IsCompleted;

            BuildUi();
            Shown += (s, e) => { if (_sendBtn != null) { ActiveControl = _sendBtn; _sendBtn.Focus(); } };
            Shown += (s, e) => AwaitPlans(plansTask);
        }

        /// <summary>True until the plans read has settled, so the picker can say so instead of guessing.</summary>
        private bool _plansPending;

        /// <summary>
        /// Fills the picker when the live read lands. <c>async void</c> is right here and almost nowhere
        /// else: this is a Shown handler, so the continuation resumes on the WinForms UI thread and may
        /// touch controls. FetchAsync never throws — every failure is already an empty list — so the
        /// catch exists only for a task that faulted before reaching it.
        /// </summary>
        private async void AwaitPlans(Task<IReadOnlyList<LicensePlan>> plansTask)
        {
            IReadOnlyList<LicensePlan> plans = null;

            if (plansTask != null)
            {
                try { plans = await plansTask; }
                catch { /* [EXPECTED] a faulted task is still just "no plans" — the picker says so. */ }
            }

            // The user is free to close this dialog while the read is still in flight, and often will:
            // it opens instantly now. Touching controls after that would throw on a disposed handle.
            if (IsDisposed || Disposing) return;

            ApplyPlans(plans);
        }

        /// <summary>Swaps in the plans that arrived and re-renders every control that depends on them.</summary>
        private void ApplyPlans(IReadOnlyList<LicensePlan> plans)
        {
            _plansPending = false;

            _plans.Clear();
            if (plans != null) _plans.AddRange(plans);

            _selectedIndex = PickDefaultIndex(_plans);
            _hoverIndex = -1;

            if (_planList != null && !_planList.IsDisposed)
            {
                _planList.Items.Clear();
                foreach (var p in _plans) _planList.Items.Add(p);
            }

            if (_pickerBox != null && !_pickerBox.IsDisposed)
            {
                // Re-applied, not just set once at build time: the answer arrives after the control
                // exists, and an empty picker must not offer a hand cursor it cannot honour.
                _pickerBox.Cursor = _plans.Count > 0 ? Cursors.Hand : Cursors.Default;
                _pickerBox.Invalidate();
            }

            UpdateCostLine();
        }

        protected override int DragRegionBottom => _headerHeight;
        protected override void PaintContent(Graphics g) { } // base draws the subtle window border

        private LicensePlan SelectedPlan =>
            (_selectedIndex >= 0 && _selectedIndex < _plans.Count) ? _plans[_selectedIndex] : null;

        // ════════════════════════════════════════════════════════════
        // BUILD UI
        // ════════════════════════════════════════════════════════════

        private void BuildUi()
        {
            int pad = DialogTheme.Scale(24);
            int width = DialogTheme.Scale(430);
            int fieldH = DialogTheme.Scale(32);
            int closeReserve = DialogTheme.Scale(36);

            ClientSize = new Size(width, DialogTheme.Scale(330)); // finalized at the end

            // ── Title ──
            var title = new Label
            {
                Text = "This device isn't activated yet",
                ForeColor = DialogTheme.AccentPrimary,
                Font = new Font("Segoe UI Semibold", 13.5f, FontStyle.Bold),
                AutoSize = false,
                Location = new Point(pad, DialogTheme.Scale(40)),
                Size = new Size(width - pad * 2 - closeReserve, DialogTheme.Scale(30)),
                BackColor = Color.Transparent,
            };
            Controls.Add(title);
            int y = title.Bottom + DialogTheme.Scale(18);
            _headerHeight = y;

            // ── Device ID + inline Copy icon ──
            Controls.Add(MakeCaption("Device ID (HWID)", pad, y, width - pad * 2));
            y += DialogTheme.Scale(20);

            var hwidHost = new Panel
            {
                Location = new Point(pad, y),
                Size = new Size(width - pad * 2, fieldH),
                BackColor = DialogTheme.Surface,
            };
            hwidHost.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (var pen = new Pen(DialogTheme.AccentPrimary, 1f))
                using (var path = DialogTheme.RoundRect(new Rectangle(0, 0, hwidHost.Width - 1, hwidHost.Height - 1), DialogTheme.Scale(3)))
                    e.Graphics.DrawPath(pen, path);
            };

            int copyW = DialogTheme.Scale(34);
            var hwidBox = new TextBox
            {
                Text = _hwid,
                ReadOnly = true,
                BorderStyle = BorderStyle.None,
                Font = new Font("Consolas", 10.5f),
                ForeColor = DialogTheme.Body,
                BackColor = DialogTheme.Surface,
                Location = new Point(DialogTheme.Scale(10), (fieldH - DialogTheme.Scale(18)) / 2),
                Width = hwidHost.Width - copyW - DialogTheme.Scale(16),
                TabStop = false,
            };
            hwidBox.GotFocus += (s, e) => hwidBox.SelectAll();
            hwidHost.Controls.Add(hwidBox);

            _copyIcon = new CopyIconButton
            {
                Size = new Size(copyW, fieldH - DialogTheme.Scale(6)),
                Location = new Point(hwidHost.Width - copyW - DialogTheme.Scale(3), DialogTheme.Scale(3)),
            };
            _copyIcon.Click += (s, e) => CopyHwid();
            var tip = new ToolTip();
            tip.SetToolTip(_copyIcon, "Copy Device ID");
            hwidHost.Controls.Add(_copyIcon);

            Controls.Add(hwidHost);
            y = hwidHost.Bottom + DialogTheme.Scale(18);

            // ── Choose a plan (custom picker + list) ──
            Controls.Add(MakeCaption("Choose a plan", pad, y, width - pad * 2));
            y += DialogTheme.Scale(20);

            _pickerBox = new Panel
            {
                Location = new Point(pad, y),
                Size = new Size(width - pad * 2, DialogTheme.Scale(40)),
                BackColor = DialogTheme.FieldFill,
                // An empty picker CANNOT open — ShowPlanList returns immediately on Count == 0 — so it
                // must not offer a hand cursor promising otherwise. OnPaintPickerBox drops the chevron
                // for the same reason. The box still reads "No plans available", which is the honest
                // part; the cursor and the chevron were the part that lied.
                Cursor = _plans.Count > 0 ? Cursors.Hand : Cursors.Default,
            };
            _pickerBox.Paint += OnPaintPickerBox;
            _pickerBox.Click += (s, e) => TogglePlanList();
            Controls.Add(_pickerBox);
            y = _pickerBox.Bottom + DialogTheme.Scale(10);

            // ── Cost line ──
            _costLabel = new Label
            {
                AutoSize = false,
                Font = new Font("Consolas", 9.5f, FontStyle.Regular),
                ForeColor = DialogTheme.Label,
                Location = new Point(pad, y),
                Size = new Size(width - pad * 2, DialogTheme.Scale(22)),
                TextAlign = ContentAlignment.MiddleLeft,
                BackColor = Color.Transparent,
            };
            Controls.Add(_costLabel);
            y = _costLabel.Bottom + DialogTheme.Scale(14);

            // ── Footer ──
            int footerH = DialogTheme.Scale(52);
            ClientSize = new Size(width, y + footerH);

            var footer = new Panel { Dock = DockStyle.Bottom, Height = footerH, BackColor = DialogTheme.FooterSurface };
            footer.Paint += (s, e) =>
            {
                using (var pen = new Pen(DialogTheme.HairLine))
                    e.Graphics.DrawLine(pen, 0, 0, footer.Width, 0);
            };

            var websiteLink = new LinkLabel
            {
                Text = "Visit website…",
                AutoSize = true,
                LinkColor = DialogTheme.AccentPrimary,
                ActiveLinkColor = DialogTheme.Lighten(DialogTheme.AccentPrimary, -0.15f),
                LinkBehavior = LinkBehavior.HoverUnderline,
                Font = new Font("Segoe UI", 9.5f),
                Location = new Point(pad, (footerH - DialogTheme.Scale(18)) / 2),
            };
            websiteLink.LinkClicked += (s, e) => OpenWebsite();
            footer.Controls.Add(websiteLink);

            int bw = DialogTheme.ButtonWidth, bh = DialogTheme.ButtonHeight, sp = DialogTheme.ButtonSpacing;
            int btnY = (footerH - bh) / 2;

            var cancelBtn = new FluentButton
            {
                Text = "Cancel",
                IsPrimary = false,
                Cursor = Cursors.Hand,
                Width = bw,
                Height = bh,
                Location = new Point(width - pad - bw, btnY),
            };
            cancelBtn.Click += (s, e) => Close();
            footer.Controls.Add(cancelBtn);

            _sendBtn = new FluentButton
            {
                Text = "Send",
                IsPrimary = true,
                AccentColor = DialogTheme.AccentPrimary,
                Cursor = Cursors.Hand,
                Width = bw,
                Height = bh,
                Location = new Point(cancelBtn.Left - sp - bw, btnY),
            };
            _sendBtn.Click += (s, e) => SendViaWhatsApp();
            footer.Controls.Add(_sendBtn);

            Controls.Add(footer);
            AcceptButton = _sendBtn;
            CancelButton = cancelBtn;

            // ── The plan list, hosted in a ToolStripDropDown ──
            // A real popup: it opens downward and can extend past the dialog (no clipping), doesn't steal
            // activation, and auto-closes on outside click. Owner-drawn ListBox → fully green-themed, no
            // Win11 blue selection. SuppressBuzz while it's open so clicking it isn't seen as "outside".
            _planList = new ListBox
            {
                DrawMode = DrawMode.OwnerDrawFixed,
                ItemHeight = DialogTheme.Scale(34),
                BorderStyle = BorderStyle.None,
                IntegralHeight = false,
                BackColor = DialogTheme.Surface,
                Font = _nameFont,
            };
            foreach (var p in _plans) _planList.Items.Add(p);
            _planList.DrawItem += OnDrawListItem;
            _planList.MouseMove += (s, e) =>
            {
                int i = _planList.IndexFromPoint(e.Location);
                if (i != _hoverIndex) { _hoverIndex = i; _planList.Invalidate(); }
            };
            _planList.MouseLeave += (s, e) =>
            {
                if (_hoverIndex != -1) { _hoverIndex = -1; _planList.Invalidate(); }
            };
            _planList.MouseClick += (s, e) =>
            {
                int i = _planList.IndexFromPoint(e.Location);
                if (i >= 0) { CommitSelection(i); HidePlanList(); }
            };
            _planList.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter) { CommitSelection(_planList.SelectedIndex); HidePlanList(); e.Handled = true; }
                else if (e.KeyCode == Keys.Escape) { HidePlanList(); e.Handled = true; }
            };

            _listHost = new ToolStripControlHost(_planList) { AutoSize = false, Margin = Padding.Empty, Padding = Padding.Empty };
            _dropHost = new ToolStripDropDown { AutoClose = true, Padding = Padding.Empty, DropShadowEnabled = true };
            _dropHost.Items.Add(_listHost);
            _dropHost.Opened += (s, e) => { SuppressBuzz = true; _planList.Focus(); };
            _dropHost.Closed += (s, e) => SuppressBuzz = false;

            UpdateCostLine();
        }

        private static Label MakeCaption(string text, int x, int y, int w) => new Label
        {
            Text = text,
            ForeColor = DialogTheme.Label,
            Font = new Font("Segoe UI", 9f),
            AutoSize = false,
            Location = new Point(x, y),
            Size = new Size(w, DialogTheme.Scale(18)),
            BackColor = Color.Transparent,
        };

        private static int PickDefaultIndex(IReadOnlyList<LicensePlan> plans)
        {
            if (plans == null || plans.Count == 0) return -1;
            int best = 0;
            for (int i = 1; i < plans.Count; i++)
                if (plans[i].Price > plans[best].Price) best = i;
            return plans[best].Price > 0 ? best : plans.Count - 1;
        }

        // ════════════════════════════════════════════════════════════
        // PLAN PICKER (closed box) + LIST (dropdown)
        // ════════════════════════════════════════════════════════════

        private void OnPaintPickerBox(object sender, PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new Rectangle(0, 0, _pickerBox.Width - 1, _pickerBox.Height - 1);

            using (var fill = new SolidBrush(DialogTheme.FieldFill))
            using (var path = DialogTheme.RoundRect(rect, DialogTheme.Scale(3)))
                g.FillPath(fill, path);
            using (var pen = new Pen(DialogTheme.FieldBorder, 1f))
            using (var path = DialogTheme.RoundRect(rect, DialogTheme.Scale(3)))
                g.DrawPath(pen, path);

            var plan = SelectedPlan;
            if (plan == null)
            {
                // THREE states, not two. Saying "No plans available" while the read is still in flight is
                // a statement with a two-to-six-second shelf life, and it is the wrong one — the answer
                // is on its way. This is the whole reason the dialog no longer waits for the fetch.
                string message = _plansPending
                    ? "Loading plans…"
                    : "No plans available — see our website";

                var textRect = new Rectangle(DialogTheme.Scale(12), 0, _pickerBox.Width - DialogTheme.Scale(30), _pickerBox.Height);
                TextRenderer.DrawText(g, message, _subFont, textRect,
                    DialogTheme.TextMuted, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            }
            else
            {
                DrawPlanRow(g, _pickerBox.ClientRectangle, plan, twoLine: true);
            }

            // Chevron — only when there is something to drop down. With no plans ShowPlanList returns
            // straight away, so painting it would advertise an interaction that does nothing at all.
            if (_plans.Count == 0) return;

            int cx = _pickerBox.Width - DialogTheme.Scale(18);
            int cy = _pickerBox.Height / 2;
            int cs = DialogTheme.Scale(4);
            using (var pen = new Pen(DialogTheme.TextMuted, 1.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                g.DrawLine(pen, cx - cs, cy - cs / 2, cx, cy + cs / 2);
                g.DrawLine(pen, cx, cy + cs / 2, cx + cs, cy - cs / 2);
            }
        }

        private void OnDrawListItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= _plans.Count) return;
            var plan = _plans[e.Index];

            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            // While the mouse is over the list, the HOVERED row is highlighted (follows the cursor);
            // otherwise the currently-selected row is highlighted.
            bool hot = (_hoverIndex >= 0) ? (e.Index == _hoverIndex) : ((e.State & DrawItemState.Selected) != 0);
            using (var bg = new SolidBrush(hot ? DialogTheme.SelectionBg : DialogTheme.Surface))
                g.FillRectangle(bg, e.Bounds);
            if (e.Index < _plans.Count - 1)
                using (var sep = new Pen(DialogTheme.RowSeparator))
                    g.DrawLine(sep, e.Bounds.Left + DialogTheme.Scale(6), e.Bounds.Bottom - 1, e.Bounds.Right - DialogTheme.Scale(6), e.Bounds.Bottom - 1);

            DrawPlanRow(g, e.Bounds, plan, twoLine: false);
        }

        /// <summary>Shared row renderer: green icon tile + name; description (two-line) or price (one-line).</summary>
        private void DrawPlanRow(Graphics g, Rectangle bounds, LicensePlan plan, bool twoLine)
        {
            if (plan == null) return;

            int pad = DialogTheme.Scale(8);
            int iconSize = DialogTheme.Scale(26);
            var iconRect = new Rectangle(bounds.Left + pad, bounds.Top + (bounds.Height - iconSize) / 2, iconSize, iconSize);
            using (var iconBg = new SolidBrush(DialogTheme.AccentPrimary))
            using (var iconPath = DialogTheme.RoundRect(iconRect, DialogTheme.Scale(6)))
                g.FillPath(iconBg, iconPath);

            string glyph = string.IsNullOrEmpty(plan.Name) ? "•" : plan.Name.Trim().Substring(0, 1).ToUpperInvariant();
            TextRenderer.DrawText(g, glyph, _glyphFont, iconRect, Color.White,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);

            int textX = iconRect.Right + DialogTheme.Scale(10);

            if (twoLine)
            {
                int textW = bounds.Right - textX - DialogTheme.Scale(24);
                var nameRect = new Rectangle(textX, bounds.Top + DialogTheme.Scale(4), textW, DialogTheme.Scale(19));
                TextRenderer.DrawText(g, plan.DisplayName, _nameFont, nameRect, DialogTheme.Body,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
                string sub = string.IsNullOrWhiteSpace(plan.Description) ? (plan.Price > 0 ? plan.PriceText : "") : plan.Description;
                if (!string.IsNullOrEmpty(sub))
                {
                    var subRect = new Rectangle(textX, nameRect.Bottom - DialogTheme.Scale(1), textW, DialogTheme.Scale(16));
                    TextRenderer.DrawText(g, sub, _subFont, subRect, DialogTheme.TextMuted,
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
                }
            }
            else
            {
                string price = plan.Price > 0 ? plan.PriceText : "";
                int priceW = string.IsNullOrEmpty(price) ? 0 : DialogTheme.Scale(96);
                var nameRect = new Rectangle(textX, bounds.Top, bounds.Right - textX - priceW - DialogTheme.Scale(8), bounds.Height);
                TextRenderer.DrawText(g, plan.DisplayName, _nameFont, nameRect, DialogTheme.Body,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
                if (priceW > 0)
                {
                    var priceRect = new Rectangle(bounds.Right - priceW - DialogTheme.Scale(8), bounds.Top, priceW, bounds.Height);
                    TextRenderer.DrawText(g, price, _subFont, priceRect, DialogTheme.TextMuted,
                        TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
                }
            }
        }

        private void TogglePlanList()
        {
            if (_dropHost.Visible) HidePlanList(); else ShowPlanList();
        }

        private void ShowPlanList()
        {
            if (_plans.Count == 0 || _dropHost.Visible) return;
            _hoverIndex = -1;
            int w = _pickerBox.Width;
            int h = _plans.Count * _planList.ItemHeight;
            _planList.Size = new Size(w, h);
            _listHost.Size = new Size(w, h);
            _dropHost.Show(_pickerBox, new Point(0, _pickerBox.Height + DialogTheme.Scale(2)));
            _planList.SelectedIndex = _selectedIndex;
        }

        private void HidePlanList()
        {
            if (_dropHost.Visible) _dropHost.Close();
        }

        private void CommitSelection(int idx)
        {
            if (idx < 0 || idx >= _plans.Count) return;
            _selectedIndex = idx;
            _pickerBox.Invalidate();
            UpdateCostLine();
        }

        private void UpdateCostLine()
        {
            var plan = SelectedPlan;
            if (plan != null && plan.Price > 0) { _costLabel.Text = "Price:  " + plan.PriceText; _costLabel.ForeColor = DialogTheme.Label; }
            // Blank, not "Pricing available on our website", while the read is still running: pointing the
            // user at the website is an answer, and we do not have one yet.
            else if (_plansPending) { _costLabel.Text = string.Empty; _costLabel.ForeColor = DialogTheme.TextMuted; }
            else { _costLabel.Text = "Pricing available on our website"; _costLabel.ForeColor = DialogTheme.TextMuted; }
        }

        // ════════════════════════════════════════════════════════════
        // ACTIONS
        // ════════════════════════════════════════════════════════════

        private void CopyHwid()
        {
            bool ok = TrySetClipboard(_hwid);
            if (ok) _copyIcon?.FlashCopied();
            else
                DialogHelper.ShowWarning(
                    "The Device ID could not be copied to the clipboard.\n\n" +
                    "You can select the text in the field and copy it manually.",
                    "Copy Failed");
        }

        private void SendViaWhatsApp()
        {
            var plan = SelectedPlan;
            string planLine = plan == null ? "(no plan selected)"
                : (plan.Price > 0 ? plan.DisplayName + " (" + plan.PriceText + ")" : plan.DisplayName);
            string number = NormalizeWhatsApp(Endpoints.SupportWhatsAppNumber);

            string message =
                "Hello, I would like to activate the mbiX Add-in.\n\n" +
                "Plan: " + planLine + "\n" +
                "Device ID: " + _hwid + "\n" +
                "Workstation: " + _pcName;

            if (!IsConfigured(number))
            {
                TrySetClipboard(_hwid);
                OpenWebsite();
                DialogHelper.ShowInfo(
                    "Your Device ID has been copied to the clipboard and the website has been opened.\n\n" +
                    "Please send your Device ID there to activate your license.",
                    "Activation Request");
                return;
            }

            string url = "https://wa.me/" + number + "?text=" + Uri.EscapeDataString(message);
            if (TryOpenUrl(url))
                Close();
            else
            {
                TrySetClipboard(_hwid);
                DialogHelper.ShowWarning(
                    "WhatsApp could not be opened automatically.\n\n" +
                    "Your Device ID has been copied to the clipboard — please send it to support to activate your license.",
                    "Couldn't Open WhatsApp");
            }
        }

        private void OpenWebsite()
        {
            if (!TryOpenUrl(Endpoints.WebsiteUri.AbsoluteUri))
            {
                TrySetClipboard(Endpoints.WebsiteUri.AbsoluteUri);
                DialogHelper.ShowInfo("The website link has been copied to your clipboard:\n\n" + Endpoints.WebsiteUri.AbsoluteUri, "Website");
            }
        }

        // ════════════════════════════════════════════════════════════
        // HELPERS
        // ════════════════════════════════════════════════════════════

        private static string NormalizeWhatsApp(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "";
            var digits = new string(raw.Where(char.IsDigit).ToArray());
            if (digits.StartsWith("00")) digits = digits.Substring(2);
            return digits;
        }

        private static bool IsConfigured(string number)
        {
            if (string.IsNullOrWhiteSpace(number) || number.Length < 6) return false;
            return number.Any(c => c != '0');
        }

        private static bool TrySetClipboard(string text)
        {
            bool ok = false;
            var t = new Thread(() =>
            {
                try { Clipboard.SetText(text); ok = true; }
                catch { /* clipboard can be locked by another app — best effort */ }
            });
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            t.Join(1500);
            return ok;
        }

        private static bool TryOpenUrl(string url)
        {
            try { using (Process.Start(new ProcessStartInfo(url) { UseShellExecute = true })) { } return true; }
            catch { return false; }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _dropHost?.Dispose();
                _nameFont?.Dispose();
                _subFont?.Dispose();
                _glyphFont?.Dispose();
            }
            base.Dispose(disposing);
        }

        // ════════════════════════════════════════════════════════════
        // INLINE COPY ICON BUTTON  (two overlapping rounded squares)
        // ════════════════════════════════════════════════════════════

        private sealed class CopyIconButton : Control
        {
            private bool _hover;
            private bool _copied;
            private System.Windows.Forms.Timer _revert;

            public CopyIconButton()
            {
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);
                BackColor = Color.Transparent;
                Cursor = Cursors.Hand;
                TabStop = false;
            }

            protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
            protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

            public void FlashCopied()
            {
                _copied = true; Invalidate();
                _revert?.Stop(); _revert?.Dispose();
                _revert = new System.Windows.Forms.Timer { Interval = 1200 };
                _revert.Tick += (s, e) => { _copied = false; Invalidate(); _revert.Stop(); };
                _revert.Start();
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;

                if (_hover)
                    using (var hb = new SolidBrush(DialogTheme.ButtonSecondaryHover))
                    using (var hp = DialogTheme.RoundRect(new Rectangle(0, 0, Width - 1, Height - 1), DialogTheme.Scale(4)))
                        g.FillPath(hb, hp);

                int s = DialogTheme.Scale(11);
                int gap = DialogTheme.Scale(3);
                int totalW = s + gap, totalH = s + gap;
                int ox = (Width - totalW) / 2;
                int oy = (Height - totalH) / 2;

                if (_copied)
                {
                    using (var pen = new Pen(DialogTheme.AccentPrimary, 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    {
                        int cx = Width / 2, cy = Height / 2, r = DialogTheme.Scale(6);
                        g.DrawLines(pen, new[] { new Point(cx - r, cy), new Point(cx - r / 3, cy + r * 2 / 3), new Point(cx + r, cy - r * 2 / 3) });
                    }
                    return;
                }

                using (var back = DialogTheme.RoundRect(new Rectangle(ox + gap, oy, s, s), DialogTheme.Scale(2)))
                using (var pen = new Pen(DialogTheme.AccentPrimary, 1.4f))
                    g.DrawPath(pen, back);

                var frontRect = new Rectangle(ox, oy + gap, s, s);
                using (var fillFront = new SolidBrush(_hover ? DialogTheme.ButtonSecondaryHover : DialogTheme.Surface))
                using (var frontFill = DialogTheme.RoundRect(frontRect, DialogTheme.Scale(2)))
                    g.FillPath(fillFront, frontFill);
                using (var frontPath = DialogTheme.RoundRect(frontRect, DialogTheme.Scale(2)))
                using (var pen = new Pen(DialogTheme.AccentPrimary, 1.4f))
                    g.DrawPath(pen, frontPath);
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing) _revert?.Dispose();
                base.Dispose(disposing);
            }
        }
    }
}
