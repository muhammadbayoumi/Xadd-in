using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Xml;
using System.Xml.Linq;
using mbi.platform.drawing;
using mbi.platform.projects;
using mbi.rebarx.core;

namespace mbi.rebarx.ui
{
    /// <summary>Drawing parties with their ordered pictures. The calculation keeps only its original rows.</summary>
    internal sealed class PartyLogos : ReadOnlyCollection<Party>
    {
        private static readonly XNamespace Ns = ProjectDocument.Namespace;
        private readonly Dictionary<PartyRole, List<ImageData>> _images = new Dictionary<PartyRole, List<ImageData>>();
        // One 34 x 9 mm slot of a party box at 600 dpi.
        internal const int MaxWidthPx = 804, MaxHeightPx = 213;
        internal readonly List<string> Warnings = new List<string>();

        internal static int Capacity(double width) => (int)((width + SheetBlockContent.LogoGapMm) /
            (SheetBlockContent.LogoWidthMm + SheetBlockContent.LogoGapMm));

        internal static string Write(IReadOnlyDictionary<PartyRole, IReadOnlyList<ImageData>> logos)
        {
            var root = new XElement(Ns + "logos", new XAttribute("version", 1));
            foreach (var pair in logos.OrderBy(p => p.Key))
                foreach (var picture in pair.Value)
                    root.Add(new XElement(Ns + "png", new XAttribute("role", pair.Key), Convert.ToBase64String(picture.Bytes)));
            return root.HasElements ? root.ToString(SaveOptions.DisableFormatting) : null;
        }

        internal PartyLogos(IReadOnlyList<Party> parties, string data, double width) : base(parties.ToArray())
        {
            Document document = Documents.GetValue(data, text => new Document(text));
            if (document.Problem != null)
            {
                Warnings.Add(document.Problem);
                return;
            }
            foreach (var party in parties.GroupBy(p => p.Role).Select(g => g.First()))
            {
                var images = new List<ImageData>();
                _images.Add(party.Role, images);
                string name = RebarXTables.PartyRoleName(party.Role) + " (" + party.Name + ")";
                bool damaged = false;
                foreach (ImageData picture in document.Pictures[party.Role.ToString()])
                {
                    if (picture == null) damaged = true;
                    else images.Add(picture);
                }
                if (damaged) Warnings.Add(name + " has an unreadable logo. Remove it and add a PNG copy.");
                int count = Capacity(width);
                if (images.Count > count)
                    Warnings.Add(name + " prints " + count + " of " + images.Count + " logos, " + (images.Count - count) + " left out. Reorder or remove logos.");
            }
        }

        // Checking six logos took 90 ms, and every edit draws the sheets again (#3207). The project gives the same text until the
        // logos change, and each text's pictures go when it goes.
        private static readonly ConditionalWeakTable<string, Document> Documents = new ConditionalWeakTable<string, Document>();

        // One text's pictures by role, null for one that cannot be read, or the problem with all of it.
        private sealed class Document
        {
            internal readonly string Problem;
            internal readonly ILookup<string, ImageData> Pictures;

            internal Document(string data)
            {
                XElement root;
                try
                {
                    using (var reader = XmlReader.Create(new StringReader(data), new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null }))
                        root = XElement.Load(reader);
                }
                catch (XmlException)
                {
                    Problem = "The logos could not be read. Restore a good copy or replace the logos.";
                    return;
                }
                if (root.Name != Ns + "logos" || (string)root.Attribute("version") != "1")
                {
                    Problem = "Open this project in a newer RebarX to print its logos.";
                    return;
                }
                var shared = new Dictionary<string, ImageData>(StringComparer.Ordinal);
                Pictures = root.Elements().ToLookup(e => (string)e.Attribute("role") ?? "", e => Picture(e, shared));
            }

            private static ImageData Picture(XElement item, Dictionary<string, ImageData> shared)
            {
                if (item.Name != Ns + "png" || item.HasElements) return null;
                string text = item.Value;
                if (shared.TryGetValue(text, out ImageData picture)) return picture;
                if (text.Length > 4 * ((ImageData.MaxBytes + 2) / 3)) return null;
                try
                {
                    picture = new ImageData(Convert.FromBase64String(text));
                }
                catch (Exception e) when (e is FormatException || e is InvalidDataException) { return null; }
                if (picture.IsJpeg || picture.Width > MaxWidthPx || picture.Height > MaxHeightPx) return null;
                shared.Add(text, picture);
                return picture;
            }
        }

        internal IReadOnlyList<ImageData> For(PartyRole role, double width) => _images.TryGetValue(role, out var images)
            ? images.Take(Capacity(width)).ToArray() : Array.Empty<ImageData>();
    }
}
