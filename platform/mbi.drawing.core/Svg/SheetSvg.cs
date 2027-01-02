using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using mbi.platform.drawing.pdf;

namespace mbi.platform.drawing.svg
{
    /// <summary>
    /// A sheet as the text of one SVG element, from the walk that writes its PDF (<see cref="SheetPdf.Draw"/>): the same
    /// lines, fills and texts at the same places, by the same numbers, with y running down the page and one user unit a
    /// millimetre. Each viewport is a group clipped to its rectangle. The text names no colour: a stroke, a fill and a
    /// line of text are variables (<see cref="VariableOf"/>), with the ink as their stand-in, and it holds no style
    /// attribute. So the page that shows it does three things the text leaves out: it gives the variables their colours;
    /// it paints the paper behind the drawing, which the text does not; and it sets <c>font-kerning: none</c> and
    /// <c>font-variant-ligatures: none</c> on the drawing's text in its style sheet, as the PDF neither kerns nor joins
    /// letters into ligatures of the font's own, and SVG has no attribute for either.
    /// </summary>
    public static class SheetSvg
    {
        // The family of the PDF's font (SheetPdf.FontName), by the name a style sheet knows it. SceneRenderer.LabelTypeface,
        // in mbi.platform, holds the same name: this assembly never references that one.
        private const string Family = "Segoe UI";

        // The start of every id the text makes: a letter, then letters, digits and hyphens, which an XML id, a CSS id
        // selector and a URL fragment all keep as they are.
        private static readonly Regex IdStart = new Regex(@"\A[A-Za-z][A-Za-z0-9-]*\z", RegexOptions.CultureInvariant);

        /// <summary>
        /// A sheet as one SVG element, with no line breaks: its paper's size as its viewBox, in millimetres. The same
        /// sheet, font and prefix give the same text.
        /// </summary>
        /// <param name="sheet">The sheet.</param>
        /// <param name="bold">Optional face for bold labels.</param>
        /// <param name="font">The font the text is written in, whose widths give each line of text its length: Segoe UI.</param>
        /// <param name="idPrefix">
        /// The start of every id the text makes: a letter, then letters, digits and hyphens. The ids count from one for
        /// each drawing, so two on a page take two prefixes.
        /// </param>
        /// <exception cref="ArgumentNullException"><paramref name="sheet"/>, <paramref name="font"/> or <paramref name="idPrefix"/> is null.</exception>
        /// <exception cref="ArgumentException">
        /// <paramref name="idPrefix"/> is not a letter followed by letters, digits and hyphens: nothing is drawn then. Or
        /// a line of the sheet's text holds a lone surrogate.
        /// </exception>
        /// <exception cref="InvalidOperationException">The font's licence forbids a subset, or the sheet holds a shape the walk has no drawing for.</exception>
        public static string Write(Sheet sheet, TrueTypeFont font, string idPrefix, BoldFace bold = null)
        {
            if (sheet == null) throw new ArgumentNullException(nameof(sheet));
            if (font == null) throw new ArgumentNullException(nameof(font));
            if (idPrefix == null) throw new ArgumentNullException(nameof(idPrefix));
            if (!IdStart.IsMatch(idPrefix))
                throw new ArgumentException("The prefix is a letter, then letters, digits and hyphens.", nameof(idPrefix));
            var page = new Page(sheet.Size.Paper, idPrefix);
            SheetPdf.Draw(sheet, font, FontSubset.Of(font, SheetPdf.TextOf(sheet)), page, bold);
            return page.Finish();
        }

        /// <summary>
        /// The name of the CSS variable that holds the colour of a drawing's <paramref name="role"/>: the role with each
        /// full stop as a hyphen, after two. A null role is the paper's own colour, a halo's.
        /// </summary>
        /// <param name="role">A colour role, as a shape's stroke or fill names it; null for the paper.</param>
        public static string VariableOf(string role) => role == null ? "--drawing-paper" : "--" + role.Replace('.', '-');

        // The page of a sheet, or of a scene on its own (SceneSvg): what the walk gives it, in paper millimetres with y up,
        // written as SVG as it comes, into one builder. One user unit is a millimetre and y runs down from the rectangle's
        // upper edge, so a paper height is written as that edge's without it, a curve's control points and a rectangle's
        // far edge too. A path is gathered as the text of a d attribute until it is painted, a stroke, a fill or a clip,
        // and is begun again after.
        internal sealed class Page : IScenePage, IBoldPage, IImagePage
        {
            private readonly StringBuilder text = new StringBuilder();
            private readonly StringBuilder path = new StringBuilder();
            private readonly Bounds paper;
            private readonly string prefix;

            // The graphics state the walk sets, with what a save keeps: the colour roles, the line's width, dash and ends,
            // the fill's opacity and how many clip groups are open. A page starts solid, round-ended and opaque.
            private string strokeRole, fillRole, dashes;
            private double width, opacity = 1;
            private bool butt;
            private int groups, clips;

            // What the shapes drawn now stand for, until the walk names the next, and their layer's priority for a press.
            private EntityRef entity;
            private int priority;

            // Each save's state, in its order, for the restore that matches it.
            private readonly Stack<(string StrokeRole, string FillRole, double Width, string Dashes, bool Butt, double Opacity, int Groups)> saved
                = new Stack<(string, string, double, string, bool, double, int)>();

            // The rectangle the drawing falls in, and the start of the ids its clips take: null for a drawing with none. `most`
            // is how far a scene on its own zooms in, in CSS pixels a user unit; null for a sheet.
            public Page(Bounds paper, string prefix, double? most = null, Point2? at = null)
            {
                this.paper = paper;
                this.prefix = prefix;
                text.Append("<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"").Append(Number(paper.MinX)).Append(" 0 ")
                    .Append(Number(paper.Width)).Append(' ').Append(Number(paper.Height)).Append(Most(most))
                    .Append(at.HasValue ? "\" data-at=\"" + Metres(at.Value.X) + " " + Metres(at.Value.Y) : "")
                    .Append("\" fill=\"none\" stroke-linecap=\"round\" stroke-linejoin=\"round\" font-family=\"")
                    .Append(Family).Append("\">");
            }

            // The whole text, its element closed: the walk has closed every clip's group by then.
            public string Finish()
            {
                text.Append("</svg>");
                return text.ToString();
            }

            public void Save() => saved.Push((strokeRole, fillRole, width, dashes, butt, opacity, groups));

            // The state a save kept comes back, and every clip group opened since it is closed, the last first.
            public void Restore()
            {
                var was = saved.Pop();
                for (int i = was.Groups; i < groups; i++) text.Append("</g>");
                (strokeRole, fillRole, width, dashes, butt, opacity, groups) = was;
            }

            void IImagePage.Picture(ImageData data, Bounds box)
            {
                text.Append("<image x=\"").Append(Number(box.MinX)).Append("\" y=\"").Append(Number(FromTop(box.MaxY)))
                    .Append("\" width=\"").Append(Number(box.Width)).Append("\" height=\"").Append(Number(box.Height))
                    .Append("\" href=\"data:image/").Append(data.IsJpeg ? "jpeg" : "png").Append(";base64,")
                    .Append(Convert.ToBase64String(data.Encoded)).Append("\"/>");
            }

            public void Rectangle(double x, double y, double width, double height)
                => path.Append('M').Append(Number(x)).Append(' ').Append(Number(FromTop(y)))
                       .Append('H').Append(Number(x + width)).Append('V').Append(Number(FromTop(y + height)))
                       .Append('H').Append(Number(x)).Append('Z');

            // A clip of the current path by the even-odd rule, in its own element with the next id, and the group it cuts,
            // which stays open until the restore that matches its save. The path is not painted, and is begun again.
            public void ClipEvenOdd()
            {
                string id = prefix + "-clip" + ++clips;
                text.Append("<clipPath id=\"").Append(id).Append("\"><path clip-rule=\"evenodd\" d=\"").Append(path)
                    .Append("\"/></clipPath><g clip-path=\"url(#").Append(id).Append(")\">");
                path.Clear();
                groups++;
            }

            public void MoveTo(double x, double y) => path.Append('M').Append(Number(x)).Append(' ').Append(Number(FromTop(y)));

            public void LineTo(double x, double y) => path.Append('L').Append(Number(x)).Append(' ').Append(Number(FromTop(y)));

            public void CurveTo(double x1, double y1, double x2, double y2, double x3, double y3)
                => path.Append('C').Append(Number(x1)).Append(' ').Append(Number(FromTop(y1))).Append(' ')
                       .Append(Number(x2)).Append(' ').Append(Number(FromTop(y2))).Append(' ')
                       .Append(Number(x3)).Append(' ').Append(Number(FromTop(y3)));

            public void ClosePath() => path.Append('Z');

            public void Stroke()
            {
                Start();
                text.Append(" stroke=\"").Append(Colour(strokeRole)).Append("\" stroke-width=\"").Append(Number(width)).Append('"');
                if (dashes != null) text.Append(" stroke-dasharray=\"").Append(dashes).Append('"');
                if (butt) text.Append(" stroke-linecap=\"butt\"");
                Close();
            }

            public void Fill()
            {
                Start();
                text.Append(" fill=\"").Append(Colour(fillRole)).Append('"');
                Alpha();
                Close();
            }

            public void FillEvenOdd()
            {
                Start();
                text.Append(" fill=\"").Append(Colour(DrawingRoles.ScreenFill(fillRole))).Append('"');
                Alpha();
                text.Append(" fill-rule=\"evenodd\"");
                Close();
            }

            public void LineWidth(double mm) => width = mm;

            // A dash's lengths only, a space between them: the walk always gives a line its pattern from its start, at phase 0,
            // so no phase is written.
            public void Dash(IReadOnlyList<double> mm, double phase) => dashes = string.Join(" ", mm.Select(Number));

            public void SolidLine() => dashes = null;

            public void ButtCaps() => butt = true;

            public void RoundCaps() => butt = false;

            // The page has colours, so it keeps no gray level: the PDF's print colours are not its concern.
            public void StrokeGray(double level)
            {
            }

            public void FillGray(double level)
            {
            }

            public void FillAlpha(double alpha) => opacity = alpha;

            // A line of text at the start of its baseline, as it was typed: the page orders and shapes it. It is given its
            // size and the length the walk laid it out to, and, where it is turned, its turn about its start, the other way
            // round as y is. Its spaces are kept.
            public void ShowText(double x, double y, double sizeMm, double angle, double width, string line, string typed)
                => ShowLine(x, y, sizeMm, angle, width, line, typed, false);

            void IBoldPage.ShowBold(double x, double y, double sizeMm, double angle, double width, string line, string typed, FontSubset subset)
                => ShowLine(x, y, sizeMm, angle, width, line, typed, true);

            private void ShowLine(double x, double y, double sizeMm, double angle, double width, string line, string typed, bool bold)
            {
                string start = Number(x) + " " + Number(FromTop(y));
                text.Append("<text");
                if (bold) text.Append(" font-weight=\"bold\"");
                Named();
                text.Append(" fill=\"").Append(Colour(fillRole)).Append('"');
                Alpha();
                text.Append(" x=\"").Append(Number(x)).Append("\" y=\"").Append(Number(FromTop(y))).Append("\" font-size=\"")
                    .Append(Number(sizeMm)).Append("\" textLength=\"").Append(Number(width)).Append('"');
                string degrees = Number(-angle * 180 / Math.PI);
                if (degrees != "0") text.Append(" transform=\"rotate(").Append(degrees).Append(' ').Append(start).Append(")\"");
                if (line != typed) text.Append(" unicode-bidi=\"plaintext\"");
                text.Append(" xml:space=\"preserve\">").Append(Escape(typed)).Append("</text>");
            }

            public void Entity(EntityRef entity) => this.entity = entity;

            public void StrokeRole(string role) => strokeRole = role;

            public void FillRole(string role) => fillRole = role;

            // A label or a marker that keeps its size: a group with its anchor, which the page scales about it (SceneSvg).
            public void StartFixedSize(double x, double y)
                => StartFixedSize(x, y, null);

            public void StartFixedSize(double x, double y, string shortText)
            {
                text.Append("<g data-anchor=\"").Append(Number(x)).Append(' ').Append(Number(FromTop(y))).Append('"');
                if (shortText != null) text.Append(" data-short=\"").Append(Escape(shortText)).Append('"');
                text.Append('>');
            }

            public void EndFixedSize() => text.Append("</g>");

            public void HitPriority(int priority) => this.priority = priority;

            private static string Most(double? most) => most == null ? "" : "\" data-most=\"" + Number(most.Value);

            // A paper height as the SVG writes it: from the rectangle's upper edge.
            private double FromTop(double y) => paper.MaxY - y;

            // A painted path's element, started: what it stands for where it is something. A clip's path has none, as it
            // does not start here.
            private void Start()
            {
                text.Append("<path");
                Named();
            }

            // What a path or a text stands for, where it is something, and its layer's priority, where it is not 0. What stands
            // for nothing is never pressed, so its priority is not written.
            private void Named()
            {
                if (entity.IsEmpty) return;
                text.Append(" data-entity=\"").Append(Escape(entity.ToString())).Append('"');
                if (priority != 0) text.Append(" data-hit=\"").Append(priority.ToString(CultureInfo.InvariantCulture)).Append('"');
            }

            // How opaque a fill is, where it is not fully: a number from 0 to 1.
            private void Alpha()
            {
                if (opacity != 1) text.Append(" fill-opacity=\"").Append(Number(opacity)).Append('"');
            }

            // A painted path's element, closed with the path that was gathered, which is begun again.
            private void Close()
            {
                text.Append(" d=\"").Append(path).Append("\"/>");
                path.Clear();
            }

            // A colour as a variable, with the ink as its stand-in where the page gives none; a null role is the paper's own.
            private static string Colour(string role) => role == null || role == DrawingRoles.Paper ? "var(--drawing-paper)" : "var(" + VariableOf(role) + ",var(--drawing-ink))";

            // A place in metres. At the furthest zoom three places would be 10 px wrong, so it has six.
            private static string Metres(double value) => Number(value, 6, "0.######");

            // A number as the PDF writes it (<see cref="PdfContent.Number"/>), to three places.
            private static string Number(double value) => Number(value, 3, "0.###");

            private static string Number(double value, int places, string format)
            {
                string number = Math.Round(Require.Finite(value, nameof(value)), places, MidpointRounding.AwayFromZero)
                    .ToString(format, CultureInfo.InvariantCulture);
                return number == "-0" ? "0" : number;
            }

            // A text or a name as XML's: and, less than, greater than and a double quote as their entities, and a character
            // XML refuses, a control character, as U+FFFD. A surrogate pair is kept as the one character it is. A tab and a
            // line's end are written by number: a reader gives a plain one in an attribute back as a space, another name.
            private static string Escape(string value)
            {
                var escaped = new StringBuilder(value.Length);
                for (int i = 0; i < value.Length; i++)
                {
                    char c = value[i];
                    switch (c)
                    {
                        case '&':
                            escaped.Append("&amp;");
                            break;
                        case '<':
                            escaped.Append("&lt;");
                            break;
                        case '>':
                            escaped.Append("&gt;");
                            break;
                        case '"':
                            escaped.Append("&quot;");
                            break;
                        case '\t':
                        case '\n':
                        case '\r':
                            escaped.Append("&#").Append((int)c).Append(';');
                            break;
                        default:
                            if (char.IsHighSurrogate(c) && i + 1 < value.Length && char.IsLowSurrogate(value[i + 1]))
                                escaped.Append(c).Append(value[++i]);
                            else if (XmlConvert.IsXmlChar(c))
                                escaped.Append(c);
                            else
                                escaped.Append('\uFFFD');
                            break;
                    }
                }

                return escaped.ToString();
            }
        }
    }
}
