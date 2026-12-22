using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.Windows.Forms;
using mbi.platform.drawing;
using mbi.platform.hosting;
using mbi.window.core;

namespace mbi.platform.window
{
    /// <summary>
    /// B2, the account button at the sidebar's foot (W-S6 part 2c, #807; #181's map, row B2): a native
    /// <see cref="ToolStripDropDownButton"/> holding a round avatar, the words "name · plan" and ⌄, in Claude's shape (oxygen#5
    /// -7492255666). Where nobody is signed in it shows the product's mark and name instead (the window study's B2 row,
    /// oxygen#7 buttons.md). Its place, B2.1, opens the account menu G4, which part 5 builds; until then the place holds no
    /// action and the button is drawn inactive with its reason, as every place is (#267, #262). With the sidebar at its
    /// icons only it shows the avatar alone. Words too long for the row end in an ellipsis, and the tooltip holds them whole
    /// (Windows' guidance on truncated text). UI thread only.
    /// </summary>
    internal sealed class AccountButton : ToolStripDropDownButton
    {
        /// <summary>The avatar's width, measured in Claude: 20 across (oxygen#5 -7492255666).</summary>
        internal const int AvatarSize = 20;

        /// <summary>The space between the words and ⌄.</summary>
        internal const int ChevronGap = 8;

        /// <summary>
        /// The space between the avatar and the words: Claude's, where an icon of 16 at 19 has its label at 43 (oxygen#5
        /// -7492255666), 8.
        /// </summary>
        internal const int WordsGap = 8;

        // The avatar's letter: 11 px semibold, the size Claude's initial takes in its 20 circle (the session's own reading of
        // the owner's screenshot, oxygen#5 -7492255666; the measurement gave the circle, not the letter).
        private const int LetterSize = 11;

        private readonly ButtonSlot _slot;

        /// <param name="slot">The place B2.1.</param>
        /// <exception cref="ArgumentNullException"><paramref name="slot"/> is null.</exception>
        public AccountButton(ButtonSlot slot)
        {
            _slot = slot ?? throw new ArgumentNullException(nameof(slot));
            Name = slot.Id;
            AutoSize = false;
            AutoToolTip = false;
            ImageScaling = ToolStripItemImageScaling.None;
            // The words are placed by the renderer after the avatar (WindowRenderer), not by WinForms' layout, which drops the
            // image when the words are too long for the row: the avatar always shows, and the words end in an ellipsis.
            TextImageRelation = TextImageRelation.Overlay;
            ImageAlign = ContentAlignment.MiddleLeft;
            TextAlign = ContentAlignment.MiddleLeft;
            ShowDropDownArrow = true;
            Click += (s, e) => SlotPress.Press(this, _slot);
        }

        /// <summary>The place the button holds.</summary>
        public ButtonSlot Slot => _slot;

        /// <summary>The line the button shows: "name · plan", the name alone, or the product's name.</summary>
        public string Line { get; private set; } = "";

        /// <summary>
        /// Who is signed in, "name · plan" or the name alone, as G4.1 says it; null when no account is signed in, where
        /// <see cref="Line"/> falls back to the product's name, which is not a person (#961, gate round 1).
        /// </summary>
        public string SignedIn { get; private set; }

        /// <summary>The letter the avatar shows: the name's first, the product's glyph or its first letter, or none.</summary>
        internal string Mark { get; private set; } = "";

        /// <summary>Whether the button shows only its avatar, as the sidebar does at its icons only.</summary>
        public bool Compact { get; private set; }

        /// <summary>Where the renderer last drew the avatar, in the button's own coordinates; the words start after it.</summary>
        internal Rectangle AvatarPlace { get; set; }

        /// <summary>
        /// Puts who is signed in, or the product, on the button, with its state and reason, and draws its avatar at the DPI in
        /// the theme's colours. The caller owns the avatar it returns and frees the old one once the new one is in place.
        /// </summary>
        /// <param name="info">The window's names, or null before the content is shown: the button then shows no one.</param>
        /// <param name="compact">Whether the sidebar shows its icons only.</param>
        /// <param name="theme">The colours.</param>
        /// <param name="dpi">The sidebar's DPI, as it holds it.</param>
        public Bitmap Put(ShellViewInfo info, bool compact, WindowTheme theme, int dpi)
        {
            if (theme == null) throw new ArgumentNullException(nameof(theme));
            Compact = compact;
            ShellAccount account = info?.Account;
            string mark;
            if (account != null)
            {
                Line = account.Plan == null ? account.Name : account.Name + " \u00B7 " + account.Plan;
                SignedIn = Line;
                mark = FirstLetter(account.Name);
            }
            else
            {
                Line = info?.ProductName ?? "";
                SignedIn = null;
                mark = info == null ? "" : FirstLetter(info.Glyph ?? info.ProductName);
            }

            string words = WindowWords.Of(_slot.Id);
            bool active = SlotLook.PutState(this, _slot, Line.Length == 0 ? words : words + ": " + Line);
            Text = Line;
            DisplayStyle = compact ? ToolStripItemDisplayStyle.Image : ToolStripItemDisplayStyle.ImageAndText;
            ImageAlign = compact ? ContentAlignment.MiddleCenter : ContentAlignment.MiddleLeft;
            ShowDropDownArrow = !compact;

            Mark = mark;
            Bitmap avatar = DrawAvatar(mark, theme, active ? theme.Foreground : theme.InactiveForeground, dpi);
            Image = avatar;
            return avatar;
        }

        /// <summary>
        /// The avatar: a circle 20 across in Supabase's <c>AvatarFallback</c> roles, <c>bg-surface-100</c> (the pack's card)
        /// with a 1-px <c>border</c> and the letter centred (<c>avatar.tsx@86c813ec:36-41</c>; <c>compat.css@86c813ec:29</c>).
        /// In a contrast theme Windows' own colours. Its bitmap is as wide as an icon's place, so it lines up with B1a's icons.
        /// </summary>
        internal static Bitmap DrawAvatar(string letter, WindowTheme theme, Color ink, int dpi)
        {
            int size = DpiScale.ToPixels(AvatarSize, dpi);
            var bitmap = new Bitmap(size, size);
            using (Graphics g = Graphics.FromImage(bitmap))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);
                float edge = Math.Max(1f, DpiScale.ToPixels(1, dpi));
                var circle = new RectangleF(edge / 2, edge / 2, size - edge, size - edge);
                using (var fill = new SolidBrush(theme.AvatarFill))
                    g.FillEllipse(fill, circle);
                using (var pen = new Pen(theme.Border, edge))
                    g.DrawEllipse(pen, circle);
                if (!string.IsNullOrEmpty(letter))
                {
                    g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                    using (var font = new Font(SceneRenderer.LabelTypeface, DpiScale.ToPixels(LetterSize, dpi), FontStyle.Bold, GraphicsUnit.Pixel))
                    using (var brush = new SolidBrush(ink))
                    using (var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                        g.DrawString(letter, font, brush, new RectangleF(0, 0, size, size), format);
                }
            }
            return bitmap;
        }

        /// <summary>The first letter of <paramref name="text"/>, upper-cased in the invariant culture, one whole text element.</summary>
        internal static string FirstLetter(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return "";
            string trimmed = text.Trim();
            string first = StringInfo.GetNextTextElement(trimmed, 0);
            return first.ToUpperInvariant();
        }
    }
}
