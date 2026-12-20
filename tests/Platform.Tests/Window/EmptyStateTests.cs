using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using mbi.platform.hosting;
using mbi.platform.window;
using mbi.window.core;
using Oxygen.Tokens;
using Xunit;

namespace Platform.Tests.Window
{
    /// <summary>
    /// C1, a page with nothing to show yet (#1224): its words alone are one muted line, as before; with a sentence under
    /// them, they are a bold heading in the foreground, and the heading, the sentence and the row are stacked 12 DIP apart
    /// and centred, as RebarX's concept draws its first open (v5). A Primary choice is drawn as a plain one until the
    /// window has a primary role. Each state is made directly and laid out; no window is shown.
    /// </summary>
    public class EmptyStateTests
    {
        private static readonly WindowTheme Light = WindowTheme.From(PackRegistry.ClayLight);

        private const string Heading = "No RebarX element in this workbook";
        private const string Sentence = "Choose an element to create its tables, or recognize a workbook that RebarX made before.";

        private static PageChoice Choice(ButtonEmphasis emphasis = ButtonEmphasis.Secondary) =>
            new PageChoice("rebarx.choose-element", "Choose element", null, new[]
            {
                new PageAction("rebarx.element.pile", "Pile", null, new ButtonAction(() => { })),
            }, emphasis);

        private static PageAction Recognize() =>
            new PageAction("rebarx.recognize", "Recognize this workbook", null, new ButtonAction(() => { }));

        private static EmptyState New(string text, string detail, int dpi, PageChoice choice = null, int width = 700, int height = 480)
        {
            var state = new EmptyState(Light, Light.Page, text, detail, choice ?? Choice(), Recognize(), PageArea.NewFont(dpi), dpi)
            {
                Size = new Size(DpiScale.ToPixels(width, dpi), DpiScale.ToPixels(height, dpi)),
            };
            state.PerformLayout();
            return state;
        }

        private static Control Named(Control parent, string name) => parent.Controls.Find(name, true).Single();

        private static FlowLayoutPanel Row(EmptyState state) => state.Controls.OfType<FlowLayoutPanel>().Single();

        [Theory]
        [InlineData(96)]
        [InlineData(144)]
        [InlineData(192)]
        public void Without_a_detail_the_words_are_one_muted_line_as_before(int dpi)
        {
            using (EmptyState state = New(Heading, null, dpi))
            {
                FlowLayoutPanel row = Row(state);
                Assert.True(row.Bottom <= state.Height);
                int gap = DpiScale.ToPixels(12, dpi), pad = DpiScale.ToPixels(24, dpi);

                var words = state.Controls.OfType<System.Windows.Forms.Label>().Single();
                Assert.Equal("C1.words", words.Name);
                Assert.Equal(Light.MutedForeground, words.ForeColor);
                Assert.Equal(FontStyle.Regular, words.Font.Style);
                Assert.Equal(Math.Max(pad, (state.Height - (words.PreferredSize.Height + gap) - row.Height) / 2), words.Top);
                Assert.Equal(words.Top + words.PreferredSize.Height + gap, row.Top);
            }
        }

        [Theory]
        [InlineData(96)]
        [InlineData(144)]
        [InlineData(192)]
        public void With_a_detail_the_words_are_a_bold_heading_in_the_foreground(int dpi)
        {
            using (EmptyState state = New(Heading, Sentence, dpi))
            {
                Assert.True(Row(state).Bottom <= state.Height);

                Control heading = Named(state, "C1.words");
                Assert.Equal(Light.Foreground, heading.ForeColor);
                Assert.True(heading.Font.Bold);
                Assert.Equal(state.Font.Size, heading.Font.Size);

                Control detail = Named(state, "C1.detail");
                Assert.Equal(Light.MutedForeground, detail.ForeColor);
                Assert.Equal(FontStyle.Regular, detail.Font.Style);
                Assert.Equal(state.Font.Size, detail.Font.Size);
            }
        }

        [Theory]
        [InlineData(96)]
        [InlineData(144)]
        [InlineData(192)]
        public void The_heading_the_sentence_and_the_row_are_stacked_12_DIP_apart_and_centred(int dpi)
        {
            using (EmptyState state = New(Heading, Sentence, dpi))
            {
                FlowLayoutPanel row = Row(state);
                Assert.True(row.Bottom <= state.Height);
                int gap = DpiScale.ToPixels(12, dpi), pad = DpiScale.ToPixels(24, dpi);
                Control heading = Named(state, "C1.words");
                Control detail = Named(state, "C1.detail");

                Assert.Equal(heading.Bottom + gap, detail.Top);
                Assert.Equal(detail.Bottom + gap, row.Top);
                foreach (Control label in new[] { heading, detail })
                    Assert.InRange(label.Left + label.Width / 2, state.Width / 2 - 1, state.Width / 2 + 1);
                int blockHeight = heading.Height + gap + detail.Height + gap + row.Height;
                Assert.Equal(Math.Max(pad, (state.Height - blockHeight) / 2), heading.Top);
            }
        }

        [Fact]
        public void A_long_sentence_wraps_inside_the_padding()
        {
            string sentence = string.Join(" ", Enumerable.Repeat("element", 60));
            using (EmptyState state = New(Heading, sentence, 96, width: 400))
            {
                Assert.True(Row(state).Bottom <= state.Height);
                Control heading = Named(state, "C1.words");
                Control detail = Named(state, "C1.detail");

                Assert.True(detail.Left >= 24, "The sentence starts at " + detail.Left + ".");
                Assert.True(detail.Right <= 400 - 24, "The sentence ends at " + detail.Right + ".");
                Assert.True(detail.Height > heading.Height, "The sentence is " + detail.Height + " high, the heading " + heading.Height + ".");
            }
        }

        [Fact]
        public void An_Arabic_sentence_is_drawn_right_to_left()
        {
            using (EmptyState state = New(Heading, "اختر عنصرًا لإنشاء جداوله.", 96))
            {
                Assert.Equal(RightToLeft.Yes, Named(state, "C1.detail").RightToLeft);
            }
        }

        [Fact]
        public void The_key_changes_with_the_detail_and_the_emphasis()
        {
            PageAction recognize = Recognize();

            Assert.NotEqual(EmptyState.KeyOf(Heading, null, Choice(), recognize), EmptyState.KeyOf(Heading, Sentence, Choice(), recognize));
            Assert.NotEqual(EmptyState.KeyOf(Heading, Sentence, Choice(), recognize), EmptyState.KeyOf(Heading, "Another sentence.", Choice(), recognize));
            Assert.NotEqual(
                EmptyState.KeyOf(Heading, Sentence, Choice(ButtonEmphasis.Secondary), recognize),
                EmptyState.KeyOf(Heading, Sentence, Choice(ButtonEmphasis.Primary), recognize));
        }

        [Fact]
        public void A_primary_choice_is_drawn_as_a_plain_one_until_the_window_has_a_primary_role()
        {
            using (EmptyState primary = New(Heading, Sentence, 96, Choice(ButtonEmphasis.Primary)))
            using (EmptyState secondary = New(Heading, Sentence, 96, Choice(ButtonEmphasis.Secondary)))
            {
                var one = (Button)Named(primary, "C1.choice");
                var other = (Button)Named(secondary, "C1.choice");

                Assert.Equal(FlatStyle.System, one.FlatStyle);
                Assert.False(one.UseVisualStyleBackColor);
                Assert.Equal(other.FlatStyle, one.FlatStyle);
                Assert.Equal(other.UseVisualStyleBackColor, one.UseVisualStyleBackColor);
            }
        }

        [Fact]
        public void A_secondary_choice_is_drawn_as_before()
        {
            using (EmptyState state = New(Heading, null, 96))
            {
                var button = (Button)Named(state, "C1.choice");

                Assert.Equal(FlatStyle.System, button.FlatStyle);
                // The button sets no back colour of its own and inherits the row's, the theme's background, which is not
                // SystemColors.Control: WinForms then reports UseVisualStyleBackColor false, as it did before #1224.
                Assert.False(button.UseVisualStyleBackColor);
                Assert.Equal("Choose element  ▾", button.Text);
                Assert.Equal("Choose element", button.AccessibleName);
                Assert.Equal(AccessibleRole.ButtonDropDown, button.AccessibleRole);
            }
        }

        [Fact]
        public void The_state_disposes_its_bold_font()
        {
            EmptyState state = New(Heading, Sentence, 96);
            Font font = Named(state, "C1.words").Font;
            Assert.True(font.Bold);

            state.Dispose();

            // GDI+ refuses a disposed font.
            Assert.Throws<ArgumentException>(() => font.GetHeight());
        }
    }
}
