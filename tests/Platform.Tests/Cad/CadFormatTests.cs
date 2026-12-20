using System.IO;
using ACadSharp;
using ACadSharp.IO;
using mbi.cad;
using Xunit;

namespace Platform.Tests.Cad
{
    /// <summary>
    /// CadFormat (#1106, Q4): the version the CAD writer targets, and a new document at it, which ACadSharp's own
    /// readers give back at that version from a DXF file, a binary DXF file and a DWG file. Each file is written to a
    /// <see cref="MemoryStream"/> and read back from a new one over its bytes, since a writer may close its stream.
    /// </summary>
    public class CadFormatTests
    {
        [Fact]
        public void The_version_is_AC1032()
        {
            Assert.Equal(ACadVersion.AC1032, CadFormat.Version);
        }

        [Fact]
        public void A_new_document_is_at_the_version()
        {
            Assert.Equal(CadFormat.Version, CadFormat.NewDocument().Header.Version);
        }

        [Fact]
        public void A_new_document_reads_back_from_DXF()
        {
            var stream = new MemoryStream();
            DxfWriter.Write(stream, CadFormat.NewDocument(), false, null, null);

            byte[] bytes = stream.ToArray();
            CadDocument read = DxfReader.Read(new MemoryStream(bytes), null);

            Assert.Equal(CadFormat.Version, read.Header.Version);
            Assert.True(bytes.Length > 0);
        }

        [Fact]
        public void A_new_document_reads_back_from_binary_DXF()
        {
            var stream = new MemoryStream();
            DxfWriter.Write(stream, CadFormat.NewDocument(), true, null, null);

            byte[] bytes = stream.ToArray();
            CadDocument read = DxfReader.Read(new MemoryStream(bytes), null);

            Assert.Equal(CadFormat.Version, read.Header.Version);
            Assert.True(bytes.Length > 0);
            Assert.True(DxfReader.IsBinary(new MemoryStream(bytes), false));
        }

        [Fact]
        public void A_new_document_reads_back_from_DWG()
        {
            var stream = new MemoryStream();
            DwgWriter.Write(stream, CadFormat.NewDocument(), null, null);

            byte[] bytes = stream.ToArray();
            CadDocument read = DwgReader.Read(new MemoryStream(bytes), null);

            Assert.Equal(CadFormat.Version, read.Header.Version);
        }
    }
}
