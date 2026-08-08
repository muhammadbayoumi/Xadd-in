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
    /// <summary>One row of the list: what the file is called and what happened to it.</summary>
    public sealed class FileListRow
    {
        public string Name { get; }

        /// <summary>"Downloaded", "Already current", "Failed" — short enough to sit in a right column.</summary>
        public string State { get; }

        /// <summary>Draws the state in the accent colour. For the rows the user is here to see.</summary>
        public bool Highlight { get; }

        public FileListRow(string name, string state, bool highlight = false)
        {
            Name = name ?? string.Empty;
            State = state ?? string.Empty;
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
            ClientSize = new Size(DialogTheme.Scale(460), DialogTheme.Scale(360));

            int summaryLines = CountLines(_summary);
            int listTop = Pad + DialogTheme.Scale(34) + summaryLines * DialogTheme.Scale(18) + DialogTheme.Scale(12);

            // The recessed, scrolling list. AutoScroll on a panel with an explicit Size is what makes the
            // scrollbar appear only when the content exceeds it — the panel must NOT be AutoSize, or it
            // grows to fit and nothing ever scrolls.
            _list = new BufferedPanel
            {
                Left = Pad,
                Top = listTop,
                Width = ClientSize.Width - Pad * 2,
                Height = ListHeight,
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
                panel.Paint += (s, e) =>
                {
                    var g = e.Graphics;
                    g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

                    using (var body = DialogTheme.FontBody())
                    using (var label = DialogTheme.FontLabel())
                    using (var nameBrush = new SolidBrush(DialogTheme.Body))
                    using (var stateBrush = new SolidBrush(
                               captured.Highlight ? DialogTheme.Body : DialogTheme.TextMuted))
                    using (var line = new Pen(DialogTheme.RowSeparator))
                    {
                        var stateSize = g.MeasureString(captured.State, label);
                        int stateLeft = panel.Width - (int)stateSize.Width - DialogTheme.Scale(10);

                        // The name is clipped to where the state begins, so a long path truncates
                        // instead of running underneath it.
                        var nameRect = new RectangleF(
                            DialogTheme.Scale(10), DialogTheme.Scale(4),
                            stateLeft - DialogTheme.Scale(16), RowHeight);

                        using (var fmt = new StringFormat
                        {
                            Trimming = StringTrimming.EllipsisPath,
                            FormatFlags = StringFormatFlags.NoWrap
                        })
                            g.DrawString(captured.Name, body, nameBrush, nameRect, fmt);

                        g.DrawString(captured.State, label, stateBrush, stateLeft, DialogTheme.Scale(5));
                        g.DrawLine(line, 0, panel.Height - 1, panel.Width, panel.Height - 1);
                    }
                };

                _list.Controls.Add(panel);
                y += RowHeight;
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
