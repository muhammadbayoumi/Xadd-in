using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using Xunit;

namespace UI.Tests
{
    /// <summary>
    /// The Module tab's entry buttons take their pictures from <c>Icons/icons_map.json</c> like every other ribbon control
    /// (#1183). RebarX's button shows the mark the owner approved for the window on #1027, B mesh outline
    /// («اعتمد الايقونة الموصى بها», #1027 -7883642283), drawn as a black 512 px PNG in the set's style by
    /// <c>docs/modules/pages/2026-12-20-module-button-icons/make_ribbon_png.py</c>. StationX's button has no picture yet:
    /// the owner turned down all three options and will sketch a new one (#1183 -7888862498).
    /// </summary>
    public class ModuleButtonIconTests
    {
        private static string Root()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "mbiXaddin.slnx"))) dir = dir.Parent;
            Assert.True(dir != null, "Could not locate the repository root (mbiXaddin.slnx).");
            return dir.FullName;
        }

        private static JObject[] Entries(string control)
        {
            var map = JObject.Parse(File.ReadAllText(Path.Combine(Root(), "Icons", "icons_map.json")));
            return map["Icons"].Children<JObject>().Where(o => (string)o["ControlName"] == control).ToArray();
        }

        [Fact]
        public void RebarX_button_shows_the_approved_mark_mapped_once_and_fetched()
        {
            var entries = Entries("btnRebarX");
            Assert.Single(entries);
            Assert.Equal("btnRebarX/rebarx.png", (string)entries[0]["FileName"]);
            // A new file under an unchanged manifest Version reaches clients only through ForceRefresh
            // (docs/RELEASE-AUTOMATION.md, "Change or add an icon").
            Assert.True((bool?)entries[0]["ForceRefresh"] == true);

            string png = Path.Combine(Root(), "Icons", "btnRebarX", "rebarx.png");
            Assert.True(File.Exists(png));
            byte[] head = File.ReadAllBytes(png).Take(24).ToArray();
            Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47 }, head.Take(4).ToArray());
            // IHDR's width and height, big-endian at bytes 16 and 20: the set's 512 px masters.
            Assert.Equal(512, (head[16] << 24) | (head[17] << 16) | (head[18] << 8) | head[19]);
            Assert.Equal(512, (head[20] << 24) | (head[21] << 16) | (head[22] << 8) | head[23]);
        }

        [Fact]
        public void RebarX_button_binds_to_the_designer_control()
            => Assert.Contains("internal Microsoft.Office.Tools.Ribbon.RibbonButton btnRebarX;",
                File.ReadAllText(Path.Combine(Root(), "mbiXaddin", "mbiXRibbon.Designer.cs")), StringComparison.Ordinal);

        [Fact]
        public void StationX_button_has_no_picture_until_the_owner_chooses_one()
            => Assert.Empty(Entries("btnStationX"));
    }
}
