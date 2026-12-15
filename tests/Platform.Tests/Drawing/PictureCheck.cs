using System;
using System.IO;
using System.Text;
using Xunit;

namespace Platform.Tests.Drawing
{
    /// <summary>
    /// Compares a picture as a test drew it with the picture committed for it, line by line with CRLF read as LF; with
    /// <see cref="WriteVariable"/> set to a folder, <see cref="WriteOrCompare"/> writes the picture there instead. It
    /// reads the committed picture embedded as <c>Pictures.&lt;name&gt;.svg</c> in the assembly that compiles the file,
    /// so a project that links it embeds its own pictures the way Platform.Tests.csproj does, with
    /// <c>&lt;EmbeddedResource Include="&lt;folder&gt;\*.svg" LogicalName="Pictures.%(Filename)%(Extension)" /&gt;</c>.
    /// To draw the pictures afresh after a deliberate change, run
    /// <c>dotnet test &lt;the test project&gt; -e MBI_WRITE_PICTURES=&lt;folder&gt;</c>, where a relative folder is read
    /// from the test's output folder (bin/Debug/net48): from there, ../../../Drawing/Pictures is the Drawing/Pictures
    /// of Platform.Tests, the project it comes from.
    /// </summary>
    internal static class PictureCheck
    {
        /// <summary>The environment variable that makes <see cref="WriteOrCompare"/> write instead of compare: its value is the folder.</summary>
        internal const string WriteVariable = "MBI_WRITE_PICTURES";

        /// <summary>Writes the picture with <see cref="WriteVariable"/> set; compares it with the committed one otherwise.</summary>
        internal static void WriteOrCompare(string name, string drawn)
        {
            string folder = Environment.GetEnvironmentVariable(WriteVariable);
            if (!string.IsNullOrEmpty(folder))
            {
                File.WriteAllText(Path.Combine(folder, name + ".svg"), drawn, new UTF8Encoding(false));
                return;
            }

            Assert.Equal(Lines(Committed(name)), Lines(drawn));
        }

        /// <summary>The picture committed for <paramref name="name"/>, read from Pictures.&lt;name&gt;.svg in this assembly.</summary>
        private static string Committed(string name)
        {
            using (Stream stream = typeof(PictureCheck).Assembly.GetManifestResourceStream("Pictures." + name + ".svg"))
            {
                Assert.True(stream != null, "No committed picture " + name + ".svg. Draw it with " + WriteVariable + " set.");
                using (var reader = new StreamReader(stream, Encoding.UTF8))
                {
                    return reader.ReadToEnd();
                }
            }
        }

        /// <summary>The text with CRLF read as LF: git may check the pictures out with CRLF, and the drawing writes LF.</summary>
        private static string Lines(string text) => text.Replace("\r\n", "\n");
    }
}
