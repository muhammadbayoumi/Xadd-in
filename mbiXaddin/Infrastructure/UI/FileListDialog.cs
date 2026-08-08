/* ========================================================================================================
 * FILE: FileListDialog.cs
 * NAMESPACE: mbiXaddin.Infrastructure.UI
 * --------------------------------------------------------------------------------------------------------
 * An outcome dialog that lists the FILES behind a result, not just the counts.
 *
 * WHY IT IS NOT A MESSAGE BOX. "8 files updated" answers how many and not which. A user who has just
 * had files replaced under them wants the names, and a message box cannot hold a variable-length list:
 * ten files makes it tall, a hundred makes it taller than the screen. So the list lives in a recessed
 * panel that scrolls once it reaches a ceiling, and the dialog stays one size whatever the manifest holds.
 *
 * THE BOX OWNS ITS OWN CHROME. Its total and its column captions sit INSIDE it, under a header strip
 * that collapses the whole thing. That is the point of a box: everything about the list is in it, so the
 * summary above stays a sentence about the outcome rather than a legend for a table below it.
 *
 * The panel is DialogTheme.FieldFill — the recessed grey the design system already uses for a field
 * inside a white dialog — so the list reads as content the dialog contains rather than more dialog.
 * ======================================================================================================== */

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace mbiXaddin.Infrastructure.UI
{
    /// <summary>One row of the list: what the file is called, what happened to it, and its two dates.</summary>
    public sealed class FileListRow
    {
        public string Name { get; }

        /// <summary>"Downloaded", "Already current", "Failed" — short enough to sit in a column.</summary>
        public string State { get; }

        /// <summary>When this machine first saw the file arrive, already formatted. "—" when unknown.</summary>
        public string FirstSeen { get; }

        /// <summary>When a check last confirmed it, already formatted.</summary>
        public string LastConfirmed { get; }

        /// <summary>Draws the state in the accent colour. For the rows the user is here to see.</summary>
        public bool Highlight { get; }

        public FileListRow(string name, string state, string firstSeen = null,
                           string lastConfirmed = null, bool highlight = false)
        {
            Name = name ?? string.Empty;
            State = state ?? string.Empty;
            FirstSeen = firstSeen ?? "—";
            LastConfirmed = lastConfirmed ?? "—";
            Highlight = highlight;
        }
    }

    public sealed class FileListDialog : FluentDialog
    {
        private static int RowHeight => DialogTheme.Scale(24);
        private static int HeaderHeight => DialogTheme.Scale(28);   // the clickable total strip
        private static int ColumnsHeight => DialogTheme.Scale(20);  // the caption row
        private static int MaxListHeight => DialogTheme.Scale(148); // ceiling, not a height
        private static int Pad => DialogTheme.Scale(20);

        // Column geometry, measured from the RIGHT so the name column absorbs what is left. Fixed rather
        // than measured: every value in these columns is the same shape, so measuring per row would only
        // make the columns jitter as the list scrolls. Each is sized for its HEADER, not its value —
        // "LAST CONFIRMED" is wider than "08 Aug 2026", and a caption clipped mid-word reads as a
        // rendering fault rather than a narrow column.
        private static int StateWidth => DialogTheme.Scale(100);
        private static int DateWidth => DialogTheme.Scale(104);

        private readonly string _title;
        private readonly string _summary;
        private readonly IReadOnlyList<FileListRow> _rows;

        private readonly Panel _box;        // the recessed grey container
        private readonly Panel _headerStrip;// total + chevron, clickable
        private readonly Panel _columns;    // captions
        private readonly Panel _list;       // the scrolling rows
        private readonly FluentButton _ok;

        private bool _expanded = true;
        private bool _headerHover;

        private FileListDialog(string title, string summary, IReadOnlyList<FileListRow> rows)
        {
            _title = title ?? string.Empty;
            _summary = summary ?? string.Empty;
            _rows = rows ?? new List<FileListRow>();

            SuppressBuzz = true;
            StartPosition = FormStartPosition.CenterScreen;

            int width = DialogTheme.Scale(600);
            int boxTop = Pad + DialogTheme.Scale(34) + CountLines(_summary) * DialogTheme.Scale(18)
                       + DialogTheme.Scale(14);

            _box = new BufferedPanel
            {
                Left = Pad,
                Top = boxTop,
                Width = width - Pad * 2,
                BackColor = DialogTheme.FieldFill
            };

            _headerStrip = new BufferedPanel
            {
                Left = 0,
                Top = 0,
                Width = _box.Width,
                Height = HeaderHeight,
                BackColor = DialogTheme.FieldFill,
                Cursor = Cursors.Hand
            };
            _headerStrip.Paint += (s, e) => PaintHeaderStrip(e.Graphics, _headerStrip.Width);
            _headerStrip.Click += (s, e) => Toggle();
            _headerStrip.MouseEnter += (s, e) => { _headerHover = true; _headerStrip.Invalidate(); };
            _headerStrip.MouseLeave += (s, e) => { _headerHover = false; _headerStrip.Invalidate(); };

            _columns = new BufferedPanel
            {
                Left = 0,
                Top = HeaderHeight,
                Width = _box.Width,
                Height = ColumnsHeight,
                BackColor = DialogTheme.FieldFill
            };
            _columns.Paint += (s, e) => PaintColumns(e.Graphics, _columns.Width);

            // AutoScroll on a panel with an explicit Size is what makes the scrollbar appear only when
            // the content exceeds it — the panel must NOT be AutoSize, or it grows to fit and nothing
            // ever scrolls.
            _list = new BufferedPanel
            {
                Left = 0,
                Top = HeaderHeight + ColumnsHeight,
                Width = _box.Width,
                Height = ListHeight(),
                BackColor = DialogTheme.FieldFill,
                AutoScroll = true
            };

            _box.Controls.Add(_headerStrip);
            _box.Controls.Add(_columns);
            _box.Controls.Add(_list);
            Controls.Add(_box);

            FillRows();

            _ok = new FluentButton
            {
                Text = "OK",
                Width = DialogTheme.Scale(96),
                Height = DialogTheme.Scale(30)
            };
            _ok.Click += (s, e) => Close();
            Controls.Add(_ok);

            ClientSize = new Size(width, 0);   // height set by Relayout
            Relayout();
            AcceptButton = _ok;
        }

        /// <summary>Fits the rows up to the ceiling; the ceiling is what keeps a long manifest one size.</summary>
        private int ListHeight()
            => Math.Max(RowHeight, Math.Min(MaxListHeight, _rows.Count * RowHeight + DialogTheme.Scale(2)));

        private void Toggle()
        {
            _expanded = !_expanded;
            Relayout();
            Invalidate();
        }

        /// <summary>
        /// One place decides every height, so collapsing cannot leave the button floating over the list
        /// or the signature underneath a control.
        /// </summary>
        private void Relayout()
        {
            _columns.Visible = _expanded;
            _list.Visible = _expanded;

            _box.Height = _expanded
                ? HeaderHeight + ColumnsHeight + _list.Height
                : HeaderHeight;

            _ok.Left = ClientSize.Width - Pad - _ok.Width;
            _ok.Top = _box.Bottom + DialogTheme.Scale(18);

            ClientSize = new Size(
                ClientSize.Width,
                _ok.Bottom + DialogTheme.Scale(8) + SignatureHeight);
        }

        private void FillRows()
        {
            int y = 0;
            foreach (var row in _rows)
            {
                var panel = new BufferedPanel
                {
                    Left = 0,
                    Top = y,
                    // Leaves room for the scrollbar so a long name is never hidden under it.
                    Width = _list.ClientSize.Width - SystemInformation.VerticalScrollBarWidth,
                    Height = RowHeight,
                    BackColor = DialogTheme.FieldFill
                };

                var captured = row;
                panel.Paint += (s, e) => PaintRow(e.Graphics, panel.Width, captured);

                _list.Controls.Add(panel);
                y += RowHeight;
            }
        }

        // ── painting ─────────────────────────────────────────────────────────────────────────────

        /// <summary>The strip that carries the total and collapses the box.</summary>
        private void PaintHeaderStrip(Graphics g, int width)
        {
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            using (var font = DialogTheme.FontBodyStrong())
            using (var hint = DialogTheme.FontLabel())
            using (var brush = new SolidBrush(DialogTheme.Body))
            using (var muted = new SolidBrush(DialogTheme.TextMuted))
            using (var chevron = new Pen(DialogTheme.Label, Math.Max(1f, DialogTheme.Scale(2) * 0.7f)))
            using (var line = new Pen(DialogTheme.FieldBorder))
            using (var right = new StringFormat { Alignment = StringAlignment.Far, FormatFlags = StringFormatFlags.NoWrap })
            {
                int pad = DialogTheme.Scale(10);
                int cx = pad + DialogTheme.Scale(4);
                int cy = HeaderHeight / 2;
                int arm = DialogTheme.Scale(4);

                // A chevron, not a +/-: it points at where the content is — down when open, right when
                // shut — so the control states its own direction without a legend.
                if (_expanded)
                {
                    g.DrawLine(chevron, cx - arm, cy - arm / 2, cx, cy + arm / 2);
                    g.DrawLine(chevron, cx + arm, cy - arm / 2, cx, cy + arm / 2);
                }
                else
                {
                    g.DrawLine(chevron, cx - arm / 2, cy - arm, cx + arm / 2, cy);
                    g.DrawLine(chevron, cx - arm / 2, cy + arm, cx + arm / 2, cy);
                }

                string total = _rows.Count == 1 ? "1 file" : _rows.Count + " files";
                g.DrawString(total, font, brush, cx + arm + DialogTheme.Scale(8), DialogTheme.Scale(6));

                // Only on hover: a permanent instruction on a control the user may never need to touch
                // is noise, and the chevron plus the hand cursor already say it is clickable.
                if (_headerHover)
                    g.DrawString(_expanded ? "Hide" : "Show", hint, muted,
                        new RectangleF(0, DialogTheme.Scale(7), width - pad, HeaderHeight), right);

                if (_expanded)
                    g.DrawLine(line, pad, HeaderHeight - 1, width - pad, HeaderHeight - 1);
            }
        }

        /// <summary>The column captions — inside the box, above the rows, and not scrolling with them.</summary>
        private void PaintColumns(Graphics g, int width)
        {
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            using (var font = DialogTheme.FontSection())
            using (var brush = new SolidBrush(DialogTheme.TextMuted))
            using (var line = new Pen(DialogTheme.RowSeparator))
            using (var right = new StringFormat { Alignment = StringAlignment.Far, FormatFlags = StringFormatFlags.NoWrap })
            {
                int usable = width - SystemInformation.VerticalScrollBarWidth;
                int pad = DialogTheme.Scale(10);
                int y = DialogTheme.Scale(4);

                int lastRight = usable - pad;
                int firstRight = lastRight - DateWidth;
                int stateRight = firstRight - DateWidth;
                int nameRight = stateRight - StateWidth;

                g.DrawString("LAST CONFIRMED", font, brush, new RectangleF(firstRight, y, DateWidth, ColumnsHeight), right);
                g.DrawString("FIRST SEEN", font, brush, new RectangleF(stateRight, y, DateWidth, ColumnsHeight), right);
                g.DrawString("STATUS", font, brush, new RectangleF(nameRight, y, StateWidth, ColumnsHeight), right);
                g.DrawString("FILE", font, brush, pad, y);

                g.DrawLine(line, 0, ColumnsHeight - 1, width, ColumnsHeight - 1);
            }
        }

        /// <summary>
        /// One row. The two dates stay muted whatever the outcome — they are context, and highlighting
        /// them would compete with the status column, which is what the user is scanning.
        /// </summary>
        private static void PaintRow(Graphics g, int width, FileListRow row)
        {
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            using (var body = DialogTheme.FontBody())
            using (var label = DialogTheme.FontLabel())
            using (var nameBrush = new SolidBrush(DialogTheme.Body))
            using (var stateBrush = new SolidBrush(row.Highlight ? DialogTheme.Body : DialogTheme.TextMuted))
            using (var dateBrush = new SolidBrush(DialogTheme.TextMuted))
            using (var line = new Pen(DialogTheme.RowSeparator))
            using (var right = new StringFormat { Alignment = StringAlignment.Far, FormatFlags = StringFormatFlags.NoWrap })
            using (var nameFmt = new StringFormat
            {
                // EllipsisPath keeps the file name and eats the folder — ".../sika-catalogue.json" is
                // more use than "materials/sika-cat…".
                Trimming = StringTrimming.EllipsisPath,
                FormatFlags = StringFormatFlags.NoWrap
            })
            {
                int pad = DialogTheme.Scale(10);
                int top = DialogTheme.Scale(5);

                int lastRight = width - pad;
                int firstRight = lastRight - DateWidth;
                int stateRight = firstRight - DateWidth;
                int nameRight = stateRight - StateWidth;

                g.DrawString(row.LastConfirmed, label, dateBrush, new RectangleF(firstRight, top, DateWidth, RowHeight), right);
                g.DrawString(row.FirstSeen, label, dateBrush, new RectangleF(stateRight, top, DateWidth, RowHeight), right);
                g.DrawString(row.State, label, stateBrush, new RectangleF(nameRight, top, StateWidth, RowHeight), right);

                g.DrawString(row.Name, body, nameBrush,
                    new RectangleF(pad, DialogTheme.Scale(4), nameRight - pad - DialogTheme.Scale(6), RowHeight),
                    nameFmt);

                g.DrawLine(line, 0, RowHeight - 1, width, RowHeight - 1);
            }
        }

        protected override void PaintContent(Graphics g)
        {
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            using (var title = DialogTheme.FontTitle())
            using (var body = DialogTheme.FontBody())
            using (var titleBrush = new SolidBrush(DialogTheme.Body))
            using (var bodyBrush = new SolidBrush(DialogTheme.Label))
            using (var border = new Pen(DialogTheme.FieldBorder))
            {
                g.DrawString(_title, title, titleBrush, Pad, Pad);

                if (!string.IsNullOrEmpty(_summary))
                    g.DrawString(_summary, body, bodyBrush,
                        new RectangleF(Pad, Pad + DialogTheme.Scale(32),
                                       ClientSize.Width - Pad * 2, DialogTheme.Scale(80)));

                // Drawn around the box rather than as a control border: a WinForms border on an
                // AutoScroll panel is painted inside the scrollable area and slides away when scrolled.
                g.DrawRectangle(border, _box.Left - 1, _box.Top - 1, _box.Width + 1, _box.Height + 1);
            }
        }

        private static int CountLines(string s)
        {
            if (string.IsNullOrEmpty(s)) return 0;
            int n = 1;
            foreach (char c in s) if (c == '\n') n++;
            return n;
        }

        /// <summary>Shows the dialog modally over Excel.</summary>
        public static void Show(string title, string summary, IReadOnlyList<FileListRow> rows)
        {
            try
            {
                using (var dlg = new FileListDialog(title, summary, rows))
                    dlg.ShowDialog(DialogHelper.GetExcelOwner());
            }
            catch (Exception)
            {
                // A dialog must never take the add-in down. The counts are already in the log.
            }
        }

        /// <summary>Double-buffered so nothing flickers while the list scrolls or the box collapses.</summary>
        private sealed class BufferedPanel : Panel
        {
            public BufferedPanel()
            {
                SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
            }
        }
    }
}
