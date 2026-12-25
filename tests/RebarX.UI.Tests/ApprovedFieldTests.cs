using System.IO;
using System.Linq;
using System.Xml.Linq;
using mbi.rebarx.ui;
using Xunit;

namespace RebarX.UI.Tests
{
    public class ApprovedFieldTests
    {
        [Fact]
        public void EmbeddedJointChoicesKeepTheirIdentityAndApplicability()
        {
            var field = ApprovedField.Load().Single(f => f.Id == "joint");
            Assert.Equal("D1.7", field.Decision);
            Assert.Equal("Joint detail", field.Label);
            Assert.Equal("No default", field.IfBlank);
            Assert.Equal("Detail support", field.Source);
            Assert.Equal("Select a detail to update the preview.", field.Help);
            Assert.Equal(new[] { "lap", "turns", "both", "mechanical", "welded" }, field.Options.Select(o => o.Id));
            Assert.Equal(new[] { "Lap", "Closing turns", "Lap + closing turns" },
                field.Options.Where(o => !o.Conditional).Select(o => o.Label));
            Assert.Equal(new[] { "Mechanical", "Welded" }, field.Options.Where(o => o.Conditional).Select(o => o.Label));
        }

        private const string Option = "<option id='item' label='Item' applicability='supported'/>";
        private const string Entry = "<field id='key' decision='D1' status='approved' label='Label' " +
            "ifBlank='Empty' source='Source' help='Help'>" + Option + "</field>";
        private const string Catalog = "<settings version='1'>" + Entry + "</settings>";

        [Fact]
        public void PlainRowsAndChoicesKeepTheirOrder()
        {
            var plain = Entry.Replace(Option, "").Replace("'key'", "'plain'");
            var fields = ApprovedField.Read(XElement.Parse(Catalog.Replace(Entry, plain + Entry)));
            Assert.Equal("plain", fields[0].Id);
            Assert.Empty(fields[0].Options);
            Assert.Equal("item", Assert.Single(fields[1].Options).Id);
        }

        [Theory]
        [InlineData("version='1'", "version='2'")]
        [InlineData(Entry, "")]
        [InlineData(Entry, Entry + Entry)]
        [InlineData(Entry, Entry + "<draft/>")]
        [InlineData("approved", "proposed")]
        [InlineData("decision='D1'", "decision=' '")]
        [InlineData("decision='D1'", "other='D1'")]
        [InlineData("id='key'", "id='key '")]
        [InlineData("label='Label'", "label='Label' default='item'")]
        [InlineData("supported", "unknown")]
        [InlineData(Option, Option + "<option id='item' label='Other' applicability='conditional'/>")]
        [InlineData(Option, Option + "<option id='other' label='Item' applicability='supported'/>")]
        [InlineData(Option, "<option id='x' label='X' applicability='supported'><draft/></option>")]
        [InlineData(Option, Option + "proposed")]
        [InlineData(Option, Option + "<choice id='y' label='Y' applicability='conditional'/>")]
        public void RejectsTheWholeDocumentOnInvalidContent(string oldValue, string replacement)
        {
            var root = XElement.Parse(Catalog.Replace(oldValue, replacement));
            Assert.Throws<InvalidDataException>(() => ApprovedField.Read(root));
        }
    }
}
