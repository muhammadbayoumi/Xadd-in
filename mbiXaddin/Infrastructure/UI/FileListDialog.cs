/* ========================================================================================================
 * FILE: FileListDialog.cs
 * NAMESPACE: mbiXaddin.Infrastructure.UI
 * --------------------------------------------------------------------------------------------------------
 * An outcome dialog that lists the FILES behind a result, not just the counts.
 *
 * WHY IT IS NOT A MESSAGE BOX. "8 files updated" answers how many and not which. A user who has just
 * had files replaced under them wants the names, and a message box cannot hold a variable-length list:
 * ten files makes it tall, a hundred makes it taller than the screen. So the list lives in a recessed
 * panel of FIXED height that scrolls, and the dialog itself stays one size whatever the manifest holds.
 *
 * The panel is DialogTheme.FieldFill — the same recessed grey the design system already uses for a field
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
        // Fixed on purpose: the dialog must be the same size for 3 files and for 300. Roughly six rows,
        // which is enough to show that the list IS a list and can be scrolled.
        private static readonly int ListHeight = DialogTheme.Scale(148);
        private static readonly int RowHeight = DialogTheme.Scale(24);
        private static readonly int Pad = DialogTheme.Scale(20);

        private readonly string _title;
        private readonly string _summary;
        private readonly IReadOnlyList<FileListRow> _rows;
        private readonly Panel _list;

        private FileListDialog(string title, string summary, IReadOnlyList<FileListRow> rows)
        {
            _title = title ?? string.Empty;
            _summary = summary ?? string.Empty;
            _rows = rows ?? new List<FileListRow>();

            SuppressBuzz = true;
            StartPosition = FormStartPosition.CenterScreen;
            // Widened for the two date columns. At 460 the three right-hand columns squeezed the name
            // to about half a path, and a truncated file name is the one thing this list must not do.
            ClientSize = new Size(DialogTheme.Scale(600), DialogTheme.Scale(360));

            int summaryLines = CountLines(_summary);
            // + 18 for the column captions, which sit between the summary and the panel.
            int listTop = Pad + DialogTheme.Scale(34) + summaryLines * DialogTheme.Scale(18)
                        + DialogTheme.Scale(12) + DialogTheme.Scale(18);

            // The recessed, scrolling list. AutoScroll on a panel with an explicit Size is what makes the
            // scrollbar appear only when the content exceeds it — the panel must NOT be AutoSize, or it
            // grows to fit and nothing ever scrolls.
            _list = new BufferedPanel
            {
                Left = Pad,
                Top = listTop,
                Width = ClientSize.Width - Pad * 2,

                // Fixed is the CEILING, not the height. The ceiling is what keeps the dialog one size
                // for a long manifest; applying it to a one-file result just produced a tall panel of
                // empty grey with nothing to scroll. A floor of two rows stops a single-row list
                // looking like a rendering accident.
                Height = Math.Max(
                    RowHeight * 2,
                    Math.Min(ListHeight, _rows.Count * RowHeight + DialogTheme.Scale(2))),
                BackColor = DialogTheme.FieldFill,
                AutoScroll = true,
                Padding = new Padding(0)
            };
            Controls.Add(_list);

            FillRows();

            var ok = new FluentButton
            {
                Text = "OK",
                Width = DialogTheme.Scale(96),
                Height = DialogTheme.Scale(30)
            };
            ok.Left = ClientSize.Width - Pad - ok.Width;
            ok.Top = _list.Bottom + DialogTheme.Scale(18);
            ok.Click += (s, e) => Close();
            Controls.Add(ok);

            // Room for the product signature the base class paints, so it can never overlap the button.
            ClientSize = new Size(ClientSize.Width, ok.Bottom + DialogTheme.Scale(8) + SignatureHeight);
            AcceptButton = ok;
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
                    // Width leaves room for the scrollbar so a long name is never hidden under it.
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

        // Column geometry, measured from the RIGHT edge so the name column absorbs whatever is left.
        // Fixed widths rather than measured ones: every value in these three columns is the same shape
        // ("Already current", "08 Aug 2026"), so measuring per row would only make the columns jitter
        // as the user scrolls.
        private static int StateWidth => DialogTheme.Scale(100);

        // Wide enough for the HEADER, not just the value. "08 Aug 2026" fits in 84; "LAST CONFIRMED"
        // does not, and it rendered as "LAST CONFIR" — a caption clipped mid-word reads as a rendering
        // fault, which is worse than a slightly wider column.
        private static int DateWidth => DialogTheme.Scale(104);

        /// <summary>
        /// One row: name, state, first seen, last confirmed. The two dates are muted whatever the row's
        /// outcome — they are context, and highlighting them would compete with the state column, which
        /// is the thing the user is scanning for.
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
            using (var right = new StringFormat
            {
                Alignment = StringAlignment.Far,
                FormatFlags = StringFormatFlags.NoWrap
            })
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

                g.DrawString(row.LastConfirmed, label, dateBrush,
                    new RectangleF(firstRight, top, DateWidth, RowHeight), right);
                g.DrawString(row.FirstSeen, label, dateBrush,
                    new RectangleF(stateRight, top, DateWidth, RowHeight), right);
                g.DrawString(row.State, label, stateBrush,
                    new RectangleF(nameRight, top, StateWidth, RowHeight), right);

                g.DrawString(row.Name, body, nameBrush,
                    new RectangleF(pad, DialogTheme.Scale(4), nameRight - pad - DialogTheme.Scale(6), RowHeight),
                    nameFmt);

                g.DrawLine(line, 0, RowHeight - 1, width, RowHeight - 1);
            }
        }

        /// <summary>The column captions, drawn once above the list rather than scrolling with it.</summary>
        private void PaintColumnHeaders(Graphics g)
        {
            using (var font = DialogTheme.FontSection())
            using (var brush = new SolidBrush(DialogTheme.TextMuted))
            using (var right = new StringFormat
            {
                Alignment = StringAlignment.Far,
                FormatFlags = StringFormatFlags.NoWrap
            })
            {
                int width = _list.Width - SystemInformation.VerticalScrollBarWidth;
                int y = _list.Top - DialogTheme.Scale(15);
                int pad = DialogTheme.Scale(10);

                int lastRight = width - pad;
                int firstRight = lastRight - DateWidth;
                int stateRight = firstRight - DateWidth;
                int nameRight = stateRight - StateWidth;

                g.DrawString("LAST CONFIRMED", font, brush,
                    new RectangleF(_list.Left + firstRight, y, DateWidth, DialogTheme.Scale(14)), right);
                g.DrawString("FIRST SEEN", font, brush,
                    new RectangleF(_list.Left + stateRight, y, DateWidth, DialogTheme.Scale(14)), right);

                // The state column had no caption at all, so "Already current" sat under blank space
                // with nothing saying what it was.
                g.DrawString("STATUS", font, brush,
                    new RectangleF(_list.Left + nameRight, y, StateWidth, DialogTheme.Scale(14)), right);

                g.DrawString("FILE", font, brush, _list.Left + pad, y);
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

                // Drawn around the panel rather than as a control border: a WinForms border on an
                // AutoScroll panel is painted inside the scrollable area and slides away when scrolled.
                g.DrawRectangle(border, _list.Left - 1, _list.Top - 1, _list.Width + 1, _list.Height + 1);
            }

            // Outside the scrolling panel, so the captions stay put while the rows move under them.
            PaintColumnHeaders(g);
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

        /// <summary>Double-buffered so the rows do not flicker while the list scrolls.</summary>
        private sealed class BufferedPanel : Panel
        {
            public BufferedPanel()
            {
                SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
            }
        }
    }
}
