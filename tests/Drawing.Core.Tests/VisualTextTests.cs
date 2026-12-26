using System;
using System.Linq;
using mbi.platform.drawing;
using Xunit;

namespace Platform.Tests.Drawing
{
    /// <summary>
    /// VisualText (#1265): a line shaped into Arabic presentation forms and put in display order by the UAX #9 subset the
    /// class names. Each case gives the code points expected, left to right. Nothing opens a window.
    /// </summary>
    public class VisualTextTests
    {
        private static string Text(params int[] codePoints) => string.Concat(codePoints.Select(char.ConvertFromUtf32));

        private static string Hex(string text) => string.Join(" ", text.Select(c => ((int)c).ToString("X4")));

        private static void Shows(string expected, string line) => Assert.Equal(Hex(expected), Hex(VisualText.Of(line)));

        [Theory]
        [InlineData("P1")]
        [InlineData("12\u00D816 (A) [B] <C>")]
        [InlineData("\u22121.250")]
        [InlineData("Dimensions in metres: 1,250.5 m / 45%")]
        [InlineData("caf\u00E9 \u0301 \u200B")]
        [InlineData("")]
        public void A_line_with_no_right_to_left_letter_comes_back_as_the_same_string(string line)
            => Assert.Same(line, VisualText.Of(line));

        [Fact]
        public void A_word_joins_initial_medial_and_final_and_reads_right_to_left()
        {
            // محمد: meem initial, hah medial, meem medial, dal final; drawn from its end.
            Shows(Text(0xFEAA, 0xFEE4, 0xFEA4, 0xFEE3), "\u0645\u062D\u0645\u062F");
        }

        [Fact]
        public void Lam_before_alef_with_hamza_is_one_ligature()
        {
            // الأساسات: alef, lam-alef with hamza above (isolated: the alef before it does not join on), seen initial,
            // alef final, seen initial, alef final, teh isolated.
            Shows(Text(0xFE95, 0xFE8E, 0xFEB3, 0xFE8E, 0xFEB3, 0xFEF7, 0xFE8D),
                "\u0627\u0644\u0623\u0633\u0627\u0633\u0627\u062A");
        }

        [Fact]
        public void A_lam_joined_on_its_right_takes_the_final_ligature()
        {
            // كلا: kaf initial, then lam-alef final.
            Shows(Text(0xFEFC, 0xFEDB), "\u0643\u0644\u0627");
        }

        [Fact]
        public void A_mark_between_lam_and_alef_keeps_the_ligature_and_comes_before_it()
        {
            // لَا: the fatha is transparent to joining; reversed with the run, it is drawn before the ligature it sits on.
            Shows(Text(0x064E, 0xFEFB), "\u0644\u064E\u0627");
        }

        [Fact]
        public void Latin_and_digits_keep_their_order_inside_a_right_to_left_line()
        {
            // خازوق P1 Ø25: an Arabic first letter makes the line right to left; "P1 Ø25" stays one left-to-right run, to
            // the left of the word.
            Shows("P1 \u00D825 " + Text(0xFED5, 0xFEED, 0xFEAF, 0xFE8E, 0xFEA7), "\u062E\u0627\u0632\u0648\u0642 P1 \u00D825");
        }

        [Fact]
        public void Arabic_digits_keep_their_order()
        {
            // رقم ١٢: reh isolated, qaf initial, meem final; the digits stay ١ then ٢.
            Shows("\u0661\u0662 " + Text(0xFEE2, 0xFED7, 0xFEAD), "\u0631\u0642\u0645 \u0661\u0662");
        }

        [Fact]
        public void A_number_after_Arabic_in_a_left_to_right_line_stays_with_the_Arabic()
        {
            // Pile محمد 3: the line is left to right (its first strong letter is P); "محمد 3" is one right-to-left run.
            Shows("Pile 3 " + Text(0xFEAA, 0xFEE4, 0xFEA4, 0xFEE3), "Pile \u0645\u062D\u0645\u062F 3");
        }

        [Fact]
        public void Brackets_in_a_right_to_left_run_are_mirrored()
        {
            // (أ): both brackets resolve right to left and are drawn as each other's mirror.
            Shows("(" + Text(0xFE83) + ")", "(\u0623)");
        }

        [Theory]
        [InlineData('\u2265', '\u2264')]
        [InlineData('\u2264', '\u2265')]
        [InlineData('>', '<')]
        [InlineData('<', '>')]
        public void A_comparison_sign_in_an_Arabic_note_still_opens_towards_the_same_word(char typed, char drawn)
        {
            // الغطاء ≥ 75, cover at least 75: read from the right, the sign opens towards the cover, not towards 75.
            Shows("75 " + drawn + " " + Text(0xFE80, 0xFE8E, 0xFEC4, 0xFED0, 0xFEDF, 0xFE8D),
                  "\u0627\u0644\u063A\u0637\u0627\u0621 " + typed + " 75");
            // Between words that read from the left it is drawn as it was typed.
            Shows("Cover " + typed + " 75 " + Text(0xFE83), "Cover " + typed + " 75 \u0623");
        }

        [Fact]
        public void A_tatweel_and_a_zero_width_joiner_join_but_the_joiner_is_not_drawn()
        {
            // بـ: beh initial before the tatweel. ب + ZWJ: beh initial, the joiner left out.
            Shows("\u0640" + Text(0xFE91), "\u0628\u0640");
            Shows(Text(0xFE91), "\u0628\u200D");
        }

        [Fact]
        public void Hamza_and_a_trailing_space_take_the_paragraph_s_level()
        {
            // "ماء ": meem initial, alef final, hamza isolated; the trailing space takes the line's level (L1), so it ends
            // the right-to-left line on its left.
            Shows(" " + Text(0xFE80, 0xFE8E, 0xFEE3), "\u0645\u0627\u0621 ");
        }

        [Fact]
        public void A_directional_mark_steers_the_line_and_is_not_drawn()
        {
            // RLM first makes the line right to left: the number and the letter, each its own left-to-right run, swap.
            Shows("A 1", "\u200F1 A");
        }

        [Fact]
        public void Each_presentation_form_copies_back_as_its_letters()
        {
            Assert.Equal("\u0645", VisualText.LettersFor(0xFEE3));
            Assert.Equal("\u0644\u0623", VisualText.LettersFor(0xFEF7));
            Assert.Equal("\u0644\u0627", VisualText.LettersFor(0xFEFC));
            Assert.Equal("A", VisualText.LettersFor('A'));
            Assert.Equal("\U0001F600", VisualText.LettersFor(0x1F600));
        }

        [Theory]
        // طول (drawn FEDD FEEE FEC3) after a European number: W4 keeps "1.5" and "1+2" whole, W5 keeps "45%" whole.
        [InlineData("1.5 \u0637\u0648\u0644", "1.5")]
        [InlineData("1+2 \u0637\u0648\u0644", "1+2")]
        [InlineData("45% \u0637\u0648\u0644", "45%")]
        public void A_number_with_a_separator_or_percent_stays_whole_in_a_right_to_left_line(string line, string number)
            => Shows(Text(0xFEDD, 0xFEEE, 0xFEC3, ' ') + number, line);

        [Fact]
        public void A_number_after_an_Arabic_letter_is_Arabic_so_its_percent_sign_goes_left()
        {
            // W2: 5 after طول is AN, so W5 does not join % to it; N1 gives % the line's level, drawn left of 5.
            Shows("%5 " + Text(0xFEDD, 0xFEEE, 0xFEC3), "\u0637\u0648\u0644 5%");
        }

        [Fact]
        public void A_superscript_digit_stays_with_its_unit()
        {
            // عزم 1200 mm⁴: ⁴ is EN, so it follows mm as ² does.
            Shows("mm\u2074 1200 " + Text(0xFEE1, 0xFEB0, 0xFECB), "\u0639\u0632\u0645 1200 mm\u2074");
        }

        [Fact]
        public void Null_is_refused()
            => Assert.Throws<ArgumentNullException>(() => VisualText.Of(null));
    }
}
