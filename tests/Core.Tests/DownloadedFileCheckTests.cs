using System;
using System.IO;
using System.Text;
using mbiXaddin.Core.Utils;
using Xunit;

namespace Core.Tests
{
    // Guards the check that keeps a web page from being saved, or served from the cache, as a library
    // file (#721: Drive's 2.5 KB warning page was saved as the AASHTO 2024 PDF and served on every open).
    public class DownloadedFileCheckTests
    {
        private static byte[] B(string s) => Encoding.UTF8.GetBytes(s);

        [Theory]
        [InlineData("<!DOCTYPE html><html><head>")]
        [InlineData("<!doctype html>")]
        [InlineData("<html lang=\"en\">")]
        [InlineData("  \r\n\t<HTML>")]
        [InlineData("\uFEFF<!DOCTYPE html>")]
        [InlineData("<?xml version=\"1.0\"?><Error><Code>AccessDenied</Code></Error>")]
        public void A_web_page_is_refused_where_a_pdf_was_expected(string head)
            => Assert.Equal(DownloadedFileCheck.WebPageInsteadOfFile,
                DownloadedFileCheck.Problem("Code.pdf", B(head)));

        [Fact]
        public void A_web_page_is_refused_whatever_the_extension()
            => Assert.Equal(DownloadedFileCheck.WebPageInsteadOfFile,
                DownloadedFileCheck.Problem("Sheet.xlsx", B("<!DOCTYPE html>")));

        [Theory]
        [InlineData("Page.html")]
        [InlineData("Page.HTM")]
        public void A_web_page_saved_as_html_is_accepted(string name)
            => Assert.Null(DownloadedFileCheck.Problem(name, B("<!DOCTYPE html>")));

        [Fact]
        public void A_pdf_is_accepted()
            => Assert.Null(DownloadedFileCheck.Problem("Code.pdf", B("%PDF-1.7\n%\u00e2\u00e3")));

        [Fact]
        public void A_pdf_header_after_leading_bytes_is_accepted()
            => Assert.Null(DownloadedFileCheck.Problem("Code.pdf", B(new string(' ', 200) + "%PDF-1.5")));

        [Fact]
        public void A_pdf_without_its_header_is_refused()
            => Assert.Equal(DownloadedFileCheck.NotAPdf,
                DownloadedFileCheck.Problem("Code.PDF", B("PK\u0003\u0004 not a pdf")));

        [Fact]
        public void A_pdf_header_past_the_first_kilobyte_is_refused()
            => Assert.Equal(DownloadedFileCheck.NotAPdf,
                DownloadedFileCheck.Problem("Code.pdf", B(new string(' ', 1100) + "%PDF-1.5")));

        [Fact]
        public void A_spreadsheet_is_accepted()
            => Assert.Null(DownloadedFileCheck.Problem("Sheet.xlsx", B("PK\u0003\u0004\u0014\u0000")));

        [Theory]
        [InlineData(null)]
        [InlineData(new byte[0])]
        public void An_empty_file_is_refused(byte[] head)
            => Assert.Equal(DownloadedFileCheck.EmptyFile, DownloadedFileCheck.Problem("Code.pdf", head));

        [Fact]
        public void ProblemOnDisk_reads_the_file_and_takes_the_extension_from_the_name_it_is_given()
        {
            string part = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".part");
            try
            {
                File.WriteAllText(part, "<!DOCTYPE html><html>");
                Assert.Equal(DownloadedFileCheck.WebPageInsteadOfFile,
                    DownloadedFileCheck.ProblemOnDisk(part, "Code.pdf"));
                File.WriteAllText(part, "%PDF-1.7");
                Assert.Null(DownloadedFileCheck.ProblemOnDisk(part, "Code.pdf"));
                File.WriteAllText(part, "plain text");
                Assert.Equal(DownloadedFileCheck.NotAPdf, DownloadedFileCheck.ProblemOnDisk(part, "Code.pdf"));
                Assert.Null(DownloadedFileCheck.ProblemOnDisk(part, null)); // its own ".part": no PDF rule
            }
            finally { File.Delete(part); }
        }

        [Fact]
        public void ProblemOnDisk_does_not_judge_a_file_it_cannot_read_now()
        {
            string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".pdf");
            try
            {
                File.WriteAllText(path, "%PDF-1.7");
                using (new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                    Assert.Null(DownloadedFileCheck.ProblemOnDisk(path));
            }
            finally { File.Delete(path); }
        }

        [Fact]
        public void ProblemOnDisk_calls_a_missing_file_empty()
            => Assert.Equal(DownloadedFileCheck.EmptyFile,
                DownloadedFileCheck.ProblemOnDisk(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".pdf")));
    }
}
