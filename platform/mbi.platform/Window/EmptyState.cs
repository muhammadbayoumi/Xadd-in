using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using mbi.platform.hosting;
using mbi.window.core;
using ButtonState = mbi.window.core.ButtonState;

namespace mbi.platform.window
{
    /// <summary>
    /// A page with nothing to show yet (C1, #181 -7741051762): its words, then its choice as a drop-down button and its
    /// action (6e2's shape, #306 -7747888077), centred in the page as Supabase's presentational empty state
    /// (empty-states.mdx@86c813ec:6-58), the owner's answer «في المنتصف (مُوصى به)» (#903 -7863303737). C shows it for a
    /// page with no body; a module's table (<see cref="TableView"/>) shows it over its body, under its headers, while it
    /// holds no row (#915). Its words, choice and action are the page's or the table's.
    /// </summary>
    internal sealed class EmptyState : Panel
    {
        /// <summary>The gap under each line of words, DIP.</summary>
        private const int WordsGap = 12;

        private readonly int _dpi;
        private readonly System.Windows.Forms.Label _words;
        private readonly System.Windows.Forms.Label _detail;
        private Font _bold;
        private readonly FlowLayoutPanel _row;
        private readonly List<ActionButton> _actions = new List<ActionButton>();
        private readonly List<KeyValuePair<ToolStripItem, ButtonSlot>> _items = new List<KeyValuePair<ToolStripItem, ButtonSlot>>();
        private readonly Button _choice;
        private readonly InactiveTips _tips;

        internal EmptyState(WindowTheme theme, PageColours colours, WindowPage page, Font font, int dpi)
            : this(theme, colours, page.EmptyText, page.EmptyDetail, page.EmptyChoice, page.EmptyAction, font, dpi)
        {
        }

        /// <summary>Draws <paramref name="text"/>, then <paramref name="choice"/> and <paramref name="action"/>; each may be null.</summary>
        internal EmptyState(WindowTheme theme, PageColours colours, string text, PageChoice choice, PageAction action, Font font, int dpi)
            : this(theme, colours, text, null, choice, action, font, dpi)
        {
        }

        /// <summary>
        /// Draws <paramref name="text"/>, then <paramref name="detail"/> under it, then <paramref name="choice"/> and
        /// <paramref name="action"/>; each may be null. With a detail, the text is the state's heading.
        /// </summary>
        internal EmptyState(WindowTheme theme, PageColours colours, string text, string detail, PageChoice choice, PageAction action, Font font, int dpi)
        {
            _dpi = dpi;
            Key = KeyOf(text, detail, choice, action);
            BackColor = theme.Background;
            _row = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = true, BackColor = theme.Background };
            _tips = new InactiveTips(_row);
            if (choice != null)
            {
                // The menu takes the window's renderer and C's words (stage 5 round 1, S2): popover fill, border edge, the
                // pack's hover, no image margin.
                ContextMenuStrip menu = WindowMenus.New(choice.Label, theme, colours, () => _dpi);
                menu.ShowImageMargin = false;
                menu.Font = font;
                foreach (PageAction item in choice.Items)
                {
                    ButtonSlot slot = ActionButton.SlotOf(item);
                    ToolStripItem entry = menu.Items.Add(item.Label, null, (s, e) => SlotPress.Press((ToolStripItem)s, slot));
                    entry.Name = item.Id;
                    _items.Add(new KeyValuePair<ToolStripItem, ButtonSlot>(entry, slot));
                }
                // Each item draws its place as the window's other places do: inactive with its reason (SlotLook, #262).
                menu.Opening += (s, e) =>
                {
                    foreach (var pair in _items) SlotLook.PutState(pair.Key, pair.Value, pair.Key.Text);
                };
                // «▾» is drawn, not named: the button's name is the choice's label, its role a drop-down, and Alt+Down or
                // F4 opens it as a combo box does (stage 5 round 1, S7).
                var button = new PageButton(theme, dpi, choice.Emphasis)
                {
                    Text = choice.Label.EndsWith("…") ? choice.Label : choice.Label + "  ▾", Name = "C1.choice",
                    AccessibleName = choice.Label, AccessibleRole = AccessibleRole.ButtonDropDown,
                };
                if (Bidi.IsRightToLeft(choice.Label)) button.RightToLeft = RightToLeft.Yes;
                Action open = () => menu.Show(button, new Point(0, button.Height));
                button.Click += (s, e) => open();
                button.KeyDown += (s, e) =>
                {
                    if ((e.Alt && e.KeyCode == Keys.Down) || e.KeyCode == Keys.F4) { e.Handled = true; open(); }
                };
                button.Disposed += (s, e) => menu.Dispose();
                _choice = button;
                _row.Controls.Add(button);
            }
            if (action != null)
            {
                var pressable = new ActionButton(action, theme, dpi) { Name = "C1.action" };
                _actions.Add(pressable);
                _row.Controls.Add(pressable);
            }
            if (text != null)
            {
                bool rtl = Bidi.IsRightToLeft(text);
                // Wrapped words centre each line (stage 5 round 1, O4). With a detail they are the heading, in the
                // foreground and C's font in bold, as TableView's caption is; the bold font is put in OnFontChanged.
                _words = new System.Windows.Forms.Label
                {
                    Text = text, AutoSize = true, Name = "C1.words",
                    ForeColor = detail == null ? theme.MutedForeground : theme.Foreground, BackColor = theme.Background,
                    TextAlign = ContentAlignment.TopCenter, RightToLeft = rtl ? RightToLeft.Yes : RightToLeft.No,
                };
                Controls.Add(_words);
            }
            if (detail != null)
            {
                // The sentence under the heading takes the muted words' look (RebarX's concept, v5).
                _detail = new System.Windows.Forms.Label
                {
                    Text = detail, AutoSize = true, Name = "C1.detail", ForeColor = theme.MutedForeground,
                    BackColor = theme.Background, TextAlign = ContentAlignment.TopCenter,
                    RightToLeft = Bidi.IsRightToLeft(detail) ? RightToLeft.Yes : RightToLeft.No,
                };
                Controls.Add(_detail);
            }
            Controls.Add(_row);
            // C's font, given to the empty state itself, not through C to the hosted body (round 2, R2-S6); last, since a
            // new font lays the state out.
            if (font != null) Font = font;
        }

        /// <summary>The colour it stands on, where that is not the page's: a table's card (#1698).</summary>
        internal void StandOn(Color ground)
        {
            BackColor = _row.BackColor = ground;
            if (_words != null) _words.BackColor = ground;
            if (_detail != null) _detail.BackColor = ground;
        }

        /// <summary>
        /// The empty shape this draws: its words and its detail, its choice's id, words and emphasis, and its choice's
        /// items' and action's ids, words and glyphs.
        /// </summary>
        internal string Key { get; }

        internal static string KeyOf(WindowPage page) =>
            KeyOf(page.EmptyText, page.EmptyDetail, page.EmptyChoice, page.EmptyAction);

        internal static string KeyOf(string text, string detail, PageChoice choice, PageAction action)
        {
            Func<PageAction, string> one = a => a == null ? "-" : a.Id + "|" + a.Label + "|" + a.Glyph;
            string chosen = choice == null ? "-"
                : choice.Id + "|" + choice.Label + "|" + choice.Emphasis
                    + "[" + string.Join(";", choice.Items.Select(one)) + "]";
            return (text ?? "-") + "\n" + (detail ?? "-") + "\n" + chosen + "\n" + one(action);
        }

        /// <summary>
        /// Takes the page's actions of the same shape into the places and reads them again. The choice is pressable while
        /// any of its items can run (round 2, optional 2).
        /// </summary>
        internal void Refresh(WindowPage page) => Refresh(page.EmptyChoice, page.EmptyAction);

        /// <summary>As <see cref="Refresh(WindowPage)"/>, for a choice and an action of the same shape.</summary>
        internal void Refresh(PageChoice choice, PageAction action)
        {
            if (action != null && _actions.Count == 1) _actions[0].Take(action);
            if (choice != null)
                for (int i = 0; i < _items.Count && i < choice.Items.Count; i++) _items[i].Value.Put(choice.Items[i]);
            if (_choice != null) _choice.Enabled = _items.Any(pair => pair.Value.State == ButtonState.Active);
        }

        /// <summary>The height that shows the whole state at a width: its words wrapped, its buttons, and the room round them.</summary>
        internal int HeightAt(int width)
        {
            int gap = DpiScale.ToPixels(WordsGap, _dpi), pad = DpiScale.ToPixels(PageArea.Gap, _dpi);
            var most = new Size(Math.Max(1, width - 2 * pad), 0);
            int height = 2 * pad;
            if (_words != null) height += _words.GetPreferredSize(most).Height + gap;
            if (_detail != null) height += _detail.GetPreferredSize(most).Height + gap;
            return height + (_row.Controls.Count == 0 ? 0 : _row.GetPreferredSize(most).Height);
        }

        protected override void OnLayout(LayoutEventArgs levent)
        {
            base.OnLayout(levent);
            int gap = DpiScale.ToPixels(WordsGap, _dpi), pad = DpiScale.ToPixels(PageArea.Gap, _dpi);
            var most = new Size(Math.Max(1, Width - 2 * pad), 0);
            _row.MaximumSize = most;
            int wordsH = 0, detailH = 0;
            if (_words != null)
            {
                _words.MaximumSize = most;
                wordsH = _words.PreferredSize.Height + gap;
            }
            if (_detail != null)
            {
                _detail.MaximumSize = most;
                detailH = _detail.PreferredSize.Height + gap;
            }
            Size row = _row.PreferredSize;
            int top = Math.Max(pad, (Height - wordsH - detailH - row.Height) / 2);
            if (_words != null) _words.Location = new Point((Width - _words.PreferredSize.Width) / 2, top);
            if (_detail != null) _detail.Location = new Point((Width - _detail.PreferredSize.Width) / 2, top + wordsH);
            _row.Size = row;
            _row.Location = new Point(Math.Max(pad, (Width - row.Width) / 2), top + wordsH + detailH);
        }

        protected override void OnFontChanged(EventArgs e)
        {
            // The heading follows C's font in bold; a state with no detail keeps its words in C's font.
            if (_words != null && _detail != null) _bold = BoldFont.Swap(_bold, Font, f => _words.Font = f);
            base.OnFontChanged(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _tips.Dispose();
                _bold?.Dispose();
                _bold = null;
            }
            base.Dispose(disposing);
        }
    }
}
