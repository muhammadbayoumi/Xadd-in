using mbiXaddin.Infrastructure.Network;
using Xunit;

namespace Core.Tests
{
    /// <summary>
    /// Pins that a failed HTTP body never reaches a user as raw markup.
    ///
    /// The incident (2026-08-04 08:36:20): the license endpoint — a Google Apps Script /exec URL — answered
    /// 404 with a full Arabic HTML error page. HttpClientService concatenated the whole body into its
    /// failure message and LicenseService rendered it verbatim, so the "License Security" dialog filled
    /// with markup and inline JavaScript and told the operator nothing about what to fix.
    /// </summary>
    public class ApiErrorMessageTests
    {
        // The shape actually observed, abbreviated.
        private const string GoogleErrorPage =
            "<!DOCTYPE html><html lang=\"ar\" dir=\"rtl\"><head><script nonce=\"7XfAjmZznghYvhyXjyPc5g\">" +
            "window['ppConfig'] = {productName: '26981ed0d57bbad37e728ff58134270c', deletelsEnforced: false};" +
            "</script></head><body>Error 404</body></html>";

        [Fact]
        public void AnHtmlErrorPage_IsReplacedByWhatItMeans()
        {
            string described = ApiErrorMessage.Describe(GoogleErrorPage);

            Assert.DoesNotContain("<!DOCTYPE", described);
            Assert.DoesNotContain("<html", described);
            Assert.DoesNotContain("script", described);
            Assert.DoesNotContain("ppConfig", described);
            Assert.Contains("web page instead of data", described);
        }

        [Fact]
        public void AnHtmlErrorPage_ProducesAShortMessage_WhateverTheBodySize()
        {
            // A real viewer page runs to tens of KB; the dialog must not grow with it.
            string huge = GoogleErrorPage + new string('x', 200_000);
            Assert.True(ApiErrorMessage.Describe(huge).Length < 200,
                "A markup body must collapse to a fixed explanation, not scale with the payload.");
        }

        [Fact]
        public void AGenuineApiError_IsKept_BecauseItIsActuallyUseful()
        {
            const string body = "{\"error\":\"HWID not registered\"}";
            string described = ApiErrorMessage.Describe(body);

            Assert.Contains("HWID not registered", described);
        }

        [Fact]
        public void ALongNonMarkupBody_IsFlattenedAndClipped()
        {
            string body = "line one\nline two\r\n\t" + new string('z', 500);
            string described = ApiErrorMessage.Describe(body);

            Assert.DoesNotContain("\n", described);
            Assert.DoesNotContain("\r", described);
            Assert.DoesNotContain("\t", described);
            Assert.Contains("line one line two", described);
            Assert.EndsWith("…", described);
            Assert.True(described.Length <= ApiErrorMessage.PreviewChars + 4,
                $"expected a clipped preview, got {described.Length} chars");
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   \r\n\t  ")]
        public void AnEmptyBody_AddsNothingToTheStatusLine(string body)
        {
            // The caller renders "Server Error (NotFound)" + this; a bare status must stay bare.
            Assert.Equal(string.Empty, ApiErrorMessage.Describe(body));
        }

        [Fact]
        public void XmlAndBareHtmlOpenings_AreTreatedAsMarkupToo()
        {
            Assert.Contains("web page instead of data", ApiErrorMessage.Describe("<?xml version=\"1.0\"?><err/>"));
            Assert.Contains("web page instead of data", ApiErrorMessage.Describe("<html><body>nope</body></html>"));
        }

        [Fact]
        public void AMessageThatMerelyMentionsAngleBrackets_IsNotMistakenForMarkup()
        {
            // The sniff is anchored at the start of the payload, so a real API message survives intact.
            const string body = "Value must satisfy a < b for the requested range";
            Assert.Contains("Value must satisfy a < b", ApiErrorMessage.Describe(body));
        }

        [Fact]
        public void Clip_LeavesShortTextAloneAndMarksTruncation()
        {
            Assert.Equal("short", ApiErrorMessage.Clip("short", 10));
            Assert.Equal("abcde…", ApiErrorMessage.Clip("abcdefghij", 5));
            Assert.Equal(string.Empty, ApiErrorMessage.Clip(null, 10));
        }
    }
}
