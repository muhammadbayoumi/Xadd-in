using System;
using System.IO;
using mbi.window.web;
using Xunit;

namespace Window.Web.Tests
{
    public class PageFilesTests
    {
        [Fact]
        public void A_file_is_opened_by_its_path_in_the_page()
        {
            string source = Path.Combine(ProjectRuleTests.RepoRoot(), "tests", "Window.Web.Tests", "PageFilesTests.cs");
            using var stream = PageFiles.Open(typeof(PageFilesTests).Assembly, "deep/a.js");
            Assert.NotNull(stream);
            using var reader = new StreamReader(stream);
            Assert.Equal(File.ReadAllText(source), reader.ReadToEnd());
        }

        [Theory]
        [InlineData("")]
        [InlineData("none.js")]
        [InlineData("deep/A.js")]
        [InlineData(@"deep\a.js")]
        [InlineData("/deep/a.js")]
        [InlineData("outside.js")]
        [InlineData("../outside.js")]
        public void A_path_the_page_does_not_have_opens_nothing(string path)
        {
            using var stream = PageFiles.Open(typeof(PageFilesTests).Assembly, path);
            Assert.Null(stream);
        }

        [Fact]
        public void The_page_opened_is_the_projects_own()
        {
            string file = Path.Combine(ProjectRuleTests.RepoRoot(), "platform", "mbi.window.web", "page", "index.html");
            using var index = PageFiles.Open("index.html");
            Assert.Equal(File.Exists(file), index != null);
            using var testFile = PageFiles.Open("deep/a.js");
            Assert.Null(testFile);
        }

        [Theory]
        [InlineData("index.html", "text/html; charset=utf-8")]
        [InlineData("deep/main.js", "text/javascript; charset=utf-8")]
        [InlineData("main.css", "text/css; charset=utf-8")]
        [InlineData("main.js.map", "application/octet-stream")]
        [InlineData("MAIN.JS", "application/octet-stream")]
        public void Each_ending_has_its_content_type(string path, string expected)
        {
            Assert.Equal(expected, PageFiles.ContentType(path));
        }

        [Fact]
        public void A_null_path_is_refused()
        {
            Assert.Throws<ArgumentNullException>(() => PageFiles.Open(null));
            Assert.Throws<ArgumentNullException>(() => PageFiles.ContentType(null));
        }
    }
}
