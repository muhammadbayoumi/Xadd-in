using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using mbi.platform.modules;
using mbi.platform.window;
using mbi.window.webview;
using Microsoft.Web.WebView2.Core;
using Xunit;

namespace Window.WebView.Tests
{
    public class WebRuntimeCardTests
    {
        private readonly List<string> _shown = new List<string>(), _opened = new List<string>();
        private readonly Log _log = new Log();

        // What the computer has at each question, null for nothing, and what the user answers to each card.
        private bool Ask(string[] found, params DialogResult[] answers)
        {
            var have = new Queue<string>(found);
            var answer = new Queue<DialogResult>(answers);
            bool can = WebRuntimeCard.Ask(() =>
            {
                string now = have.Dequeue();
                return WebRuntime.Problem(() => now ?? throw new WebView2RuntimeNotFoundException());
            }, () => true, words =>
            {
                _shown.Add(words);
                return answer.Dequeue();
            }, _log, _opened.Add);
            Assert.Empty(have);
            Assert.Empty(answer);
            return can;
        }

        [Fact]
        public void Where_nothing_is_wrong_no_card_is_shown()
        {
            Assert.True(Ask(new[] { "159.0.4402.78" }));
            Assert.Empty(_shown);
            // The theme is not asked for either: this one would throw.
            Assert.True(WebRuntime.Problem() != null || WebRuntimeCard.Ask(IntPtr.Zero, () => throw new InvalidOperationException(), () => 96, () => throw new InvalidOperationException(), null, null, _log, _opened.Add));
        }

        [Theory]
        [InlineData(DialogResult.Cancel)]
        [InlineData(DialogResult.None)]
        public void Cancel_and_any_answer_that_is_none_of_the_two_end_it(DialogResult answer)
        {
            Assert.False(Ask(new string[] { null }, answer));
            Assert.StartsWith("This window needs Microsoft Edge WebView2 Runtime, and it is not on this computer.", Assert.Single(_shown));
            Assert.Empty(_opened);
        }

        [Fact]
        public void Download_opens_Microsofts_page_and_the_card_stands_again()
        {
            Assert.False(Ask(new string[] { null }, DialogResult.OK, DialogResult.Cancel));
            Assert.Equal(WebRuntime.Address, Assert.Single(_opened));
            Assert.Equal(2, _shown.Count);
            Assert.Empty(_log.Lines);
        }

        [Fact]
        public void A_page_that_does_not_open_is_one_line_in_the_log()
        {
            var answer = new Queue<DialogResult>(new[] { DialogResult.OK, DialogResult.Cancel });
            Assert.False(WebRuntimeCard.Ask(() => "why", () => true, words => { _shown.Add(words); return answer.Dequeue(); }, _log, address => throw new InvalidOperationException("no browser")));
            Assert.Equal(new[] { "Microsoft's page did not open: no browser" }, _log.Lines);
            Assert.Equal(2, _shown.Count);
        }

        [Fact]
        public void Retry_asks_the_computer_again_until_the_window_can_open()
        {
            Assert.True(Ask(new[] { null, null, "141.0.3537.50" }, DialogResult.No, DialogResult.No));
            Assert.Equal(2, _shown.Count);
            Assert.Empty(_opened);
        }

        [Fact]
        public void Each_card_has_the_words_of_now()
        {
            Assert.False(Ask(new[] { null, "120.0.2210.61" }, DialogResult.No, DialogResult.Cancel));
            Assert.Equal(new[]
            {
                "This window needs Microsoft Edge WebView2 Runtime, and it is not on this computer. Install it from Microsoft, then try again:\n" + WebRuntime.Address,
                "This window needs Microsoft Edge WebView2 Runtime 141.0.3537.50 or later, and this computer has 120.0.2210.61. Install the new one from Microsoft, then try again:\n" + WebRuntime.Address
            }, _shown);
        }

        // Excel closes, or its window goes, while the card stands or while Microsoft's page opens.
        [Theory]
        [InlineData(DialogResult.OK, true, 0)]
        [InlineData(DialogResult.No, true, 0)]
        [InlineData(DialogResult.OK, false, 1)]
        public void A_press_that_counts_no_more_ends_with_no_other_card(DialogResult answer, bool inTheCard, int opened)
        {
            bool stands = true;
            int asked = 0;
            Assert.False(WebRuntimeCard.Ask(() => { asked++; return "why"; }, () => stands, words =>
            {
                _shown.Add(words);
                stands = !inTheCard;
                return answer;
            }, _log, address => { _opened.Add(address); stands = false; }));
            Assert.Equal((1, 1, opened), (_shown.Count, asked, _opened.Count));
        }

        [Fact]
        public void Another_failure_shows_no_card()
        {
            Assert.Throws<DllNotFoundException>(() => WebRuntimeCard.Ask(() => throw new DllNotFoundException(), () => true, words => throw new InvalidOperationException(), _log, _opened.Add));
            Assert.Throws<ArgumentNullException>(() => WebRuntimeCard.Ask(IntPtr.Zero, () => true, () => 96, null, null, null, _log, _opened.Add));
            Assert.Throws<ArgumentNullException>(() => WebRuntimeCard.Ask(() => null, () => true, words => DialogResult.Cancel, null, _opened.Add));
            Assert.Throws<ArgumentNullException>(() => WebRuntimeCard.Ask(() => null, () => true, words => DialogResult.Cancel, _log, null));
        }

        [Theory]
        [InlineData(96)]
        [InlineData(120)]
        [InlineData(144)]
        [InlineData(168)]
        [InlineData(192)]
        [InlineData(288)]
        public void Both_labels_fit_the_card(int dpi)
        {
            AlertCard.CheckConfirmLabel(WebRuntimeCard.Download, dpi, WebRuntimeCard.Retry);
            AlertCard.CheckConfirmLabel(WebRuntimeCard.Retry, dpi, WebRuntimeCard.Download);
        }

        private sealed class Log : IModuleLog
        {
            internal readonly List<string> Lines = new List<string>();

            public void Info(string message) { }

            public void Warning(string message) => Lines.Add(message);

            public void Error(string message, Exception exception) => Lines.Add(message);
        }
    }
}
