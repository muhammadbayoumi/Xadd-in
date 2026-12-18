using mbiXaddin.Core.Utils;
using Xunit;

namespace UI.Tests
{
    // Guards the Drive share/view → direct-download URL conversion used by the MENU_DRIVE_URL role.
    public class DriveUrlResolverTests
    {
        private const string Id = "1IkfFIvcyg_OumYjZEHlFtpY6tyK2GDiE";
        // drive.usercontent.google.com with confirm=t returns the bytes for every size. The older
        // drive.google.com/uc?export=download form answers a file over about 100 MB with an HTML
        // "can't scan for viruses" page instead (#712).
        private static readonly string Direct =
            $"https://drive.usercontent.google.com/download?id={Id}&export=download&confirm=t";
        private static readonly string LegacyDirect = $"https://drive.google.com/uc?export=download&id={Id}";

        [Fact]
        public void File_view_link_is_converted()
            => Assert.Equal(Direct,
                DriveUrlResolver.ToDirectDownload($"https://drive.google.com/file/d/{Id}/view?usp=sharing"));

        [Fact]
        public void Open_id_link_is_converted()
            => Assert.Equal(Direct,
                DriveUrlResolver.ToDirectDownload($"https://drive.google.com/open?id={Id}"));

        [Fact]
        public void Already_direct_link_is_unchanged()
            => Assert.Equal(Direct, DriveUrlResolver.ToDirectDownload(Direct));

        [Fact]
        public void Legacy_uc_download_link_is_moved_to_the_usercontent_endpoint()
            => Assert.Equal(Direct, DriveUrlResolver.ToDirectDownload(LegacyDirect));

        [Fact]
        public void Link_without_export_is_converted()
            => Assert.Equal(Direct, DriveUrlResolver.ToDirectDownload($"https://drive.google.com/file/d/{Id}"));

        [Fact]
        public void Usercontent_link_with_its_own_query_is_left_as_is()
        {
            string own = $"https://drive.usercontent.google.com/download?id={Id}&export=download&authuser=0";
            Assert.Equal(own, DriveUrlResolver.ToDirectDownload(own));
        }

        [Fact]
        public void Non_drive_download_link_is_left_as_is()
        {
            string other = $"https://example.com/get?export=download&id={Id}";
            Assert.Equal(other, DriveUrlResolver.ToDirectDownload(other));
        }

        [Fact]
        public void Non_drive_link_is_left_as_is()
        {
            const string other = "https://example.com/docs/report.pdf";
            Assert.Equal(other, DriveUrlResolver.ToDirectDownload(other));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void Blank_input_is_returned_unchanged(string input)
            => Assert.Equal(input, DriveUrlResolver.ToDirectDownload(input));

        [Fact]
        public void ExtractId_reads_the_file_id()
            => Assert.Equal(Id, DriveUrlResolver.ExtractId($"https://drive.google.com/file/d/{Id}/view"));

        [Fact]
        public void ExtractId_returns_null_when_no_id()
            => Assert.Null(DriveUrlResolver.ExtractId("https://example.com/no-id-here"));
    }
}
