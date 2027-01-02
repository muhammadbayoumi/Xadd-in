using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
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
            XElement root;
            try
            {
                using (var reader = XmlReader.Create(new StringReader(data), new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null }))
                    root = XElement.Load(reader);
            }
            catch (XmlException)
            {
                Warnings.Add("The logos could not be read. Restore a good copy or replace the logos.");
                return;
            }
            if (root.Name != Ns + "logos" || (string)root.Attribute("version") != "1")
            {
                Warnings.Add("Open this project in a newer RebarX to print its logos.");
                return;
            }
            var shared = new Dictionary<string, ImageData>(StringComparer.Ordinal);
            foreach (var party in parties.GroupBy(p => p.Role).Select(g => g.First()))
            {
                var images = new List<ImageData>();
                _images.Add(party.Role, images);
                string name = RebarXTables.PartyRoleName(party.Role) + " (" + party.Name + ")";
                bool damaged = false;
                foreach (var item in root.Elements().Where(e => (string)e.Attribute("role") == party.Role.ToString()))
                {
                    if (item.Name != Ns + "png" || item.HasElements) { damaged = true; continue; }
                    string text = item.Value;
                    if (!shared.TryGetValue(text, out ImageData picture))
                    {
                        if (text.Length > 4 * ((ImageData.MaxBytes + 2) / 3)) { damaged = true; continue; }
                        try
                        {
                            picture = new ImageData(Convert.FromBase64String(text));
                            if (picture.IsJpeg || picture.Width > MaxWidthPx || picture.Height > MaxHeightPx) { damaged = true; continue; }
                            shared.Add(text, picture);
                        }
                        catch (Exception e) when (e is FormatException || e is InvalidDataException)
                        { damaged = true; continue; }
                    }
                    images.Add(picture);
                }
                if (damaged) Warnings.Add(name + " has an unreadable logo. Remove it and add a PNG copy.");
                int count = Capacity(width);
                if (images.Count > count)
                    Warnings.Add(name + " prints " + count + " of " + images.Count + " logos, " + (images.Count - count) + " left out. Reorder or remove logos.");
            }
        }

        internal IReadOnlyList<ImageData> For(PartyRole role, double width) => _images.TryGetValue(role, out var images)
            ? images.Take(Capacity(width)).ToArray() : Array.Empty<ImageData>();
    }
}
