using System;
using System.Collections.Generic;
using System.Linq;
using ACadSharp;
using ACadSharp.Entities;
using UglyToad.PdfPig;

namespace RebarX.UI.Tests.Drawing
{
    // Also used by the workbook sweep in docs/rebarx/cases. Compare individual lines, including repetitions.
    internal static class CadSheetText
    {
        internal static string[] FromPdf(byte[] bytes)
        {
            using (var document = PdfDocument.Open(bytes))
            {
                // PdfPig reports both passes of a halo's ActualText span. Count each filled line once.
                return Lines(document.GetPages().SelectMany(page => page.Letters
                    .Where(l => l.RenderingMode != UglyToad.PdfPig.Core.TextRenderingMode.Stroke).GroupBy(l => l.TextSequence)
                    .Select(group => string.Concat(group.Select(l => l.Value)))));
            }
        }

        internal static string[] FromCad(CadDocument document)
        {
            // Dimension text is on the native entity. Its anonymous drawing block would count it twice.
            var labels = document.Entities.OfType<MText>().Select(t => t.Value);
            var dimensions = document.Entities.OfType<Dimension>().Select(d => d.Text);
            return Lines(labels.Concat(dimensions).SelectMany(s => s.Split(new[] { @"\P" }, StringSplitOptions.None)));
        }

        private static string[] Lines(IEnumerable<string> values) => values.Select(s => s.Trim()).Where(s => s.Length > 0)
            .OrderBy(s => s, StringComparer.Ordinal).ToArray();
    }
}
