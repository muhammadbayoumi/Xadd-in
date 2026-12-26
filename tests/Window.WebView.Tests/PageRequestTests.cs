using System.IO;
using mbi.window.web;
using mbi.window.webview;
using Xunit;

namespace Window.WebView.Tests
{
    public class PageRequestTests
    {
        [Theory]
        [InlineData("https://mbi-window.invalid/index.html", true)]
        [InlineData("HTTPS://MBI-WINDOW.INVALID:443/a?b#c", true)]
        [InlineData("https://mbi-window.invalid", true)]
        [InlineData("http://mbi-window.invalid/", false)]
        [InlineData("https://mbi-window.invalid:8443/", false)]
        [InlineData("https://a.mbi-window.invalid/", false)]
        [InlineData("https://mbi-window.invalid.example.com/", false)]
        [InlineData("https://example.com/?a=https://mbi-window.invalid/", false)]
        [InlineData("https://mbi-window.invalid@example.com/", false)]
        [InlineData("https://user@mbi-window.invalid/", false)]
        [InlineData("file:///C:/a.html", false)]
        [InlineData("about:blank", false)]
        [InlineData("data:text/html,a", false)]
        [InlineData("index.html", false)]
        [InlineData("", false)]
        [InlineData(null, false)]
        public void Only_the_pages_own_addresses_are_allowed(string address, bool allowed) => Assert.Equal(allowed, PageRequest.Allows(address));

        [Theory]
        [InlineData("https://mbi-window.invalid/index.html", "index.html", "text/html; charset=utf-8")]
        [InlineData("https://mbi-window.invalid/main.js?a#b", "main.js", "text/javascript; charset=utf-8")]
        public void A_file_of_the_page_is_answered_with_its_type_and_the_policy(string address, string file, string type)
        {
            PageRequest answer = PageRequest.Answer(address);
            Assert.Equal(200, answer.Status);
            Assert.Equal("OK", answer.Reason);
            Assert.Equal("Content-Type: " + type + "\r\nContent-Security-Policy: default-src 'none'; script-src 'self'; style-src 'self'; img-src 'self' data:"
                + "\r\nX-Content-Type-Options: nosniff\r\nCache-Control: no-store", answer.Headers);
            Assert.Equal(new StreamReader(PageFiles.Open(file)).ReadToEnd(), new StreamReader(answer.Body).ReadToEnd());
        }

        [Theory]
        [InlineData("https://mbi-window.invalid/")]
        [InlineData("https://mbi-window.invalid/favicon.ico")]
        [InlineData("https://example.com/index.html")]
        [InlineData("not an address")]
        public void Anything_else_is_not_found(string address)
        {
            PageRequest answer = PageRequest.Answer(address);
            Assert.Equal(404, answer.Status);
            Assert.Equal("Not Found", answer.Reason);
            Assert.Equal("", answer.Headers);
            Assert.Null(answer.Body);
        }

        [Fact]
        public void The_policy_is_the_one_the_page_says_itself()
        {
            Assert.Equal("https://mbi-window.invalid/index.html", PageRequest.Start);
            Assert.Contains("content=\"" + PageRequest.Policy + "\"", new StreamReader(PageFiles.Open("index.html")).ReadToEnd());
        }
    }
}
