using System;
using System.Collections.Generic;
using System.IO;

namespace mbi.platform.drawing
{
    public sealed partial class ImageData
    {
        // ITU-T T.81, annexes B, F and G. Walk the Huffman codes to verify every block, without
        // reconstructing pixels. Only progressive refinement needs to remember nonzero coefficients.
        private sealed class JpegReader
        {
            private const string Bad = "Incomplete or damaged JPEG.";
            private readonly ImageData image;
            private readonly byte[] bytes;
            private readonly Dictionary<int, Component> components = new Dictionary<int, Component>();
            private readonly bool[] quant = new bool[4];
            private readonly Huffman[] tables = new Huffman[8];
            private int pos = 2, remaining, bits, restart, maxH = 1, maxV = 1, run;
            private bool progressive;

            private sealed class Component
            {
                internal int H, V, Table;
                internal Huffman Dc, Ac;
                internal readonly int[] Approximation = new int[64];
                internal ulong[] Nonzero;
            }

            private sealed class Huffman
            {
                internal readonly int[] First = new int[16], Limit = new int[16], Offset = new int[16];
            }

            internal JpegReader(ImageData data)
            {
                image = data;
                bytes = data.Encoded;
            }

            private int Next()
            {
                Check(pos < bytes.Length, Bad);
                return bytes[pos++];
            }

            private int Pair() => Next() * 256 + Next();

            private int Marker()
            {
                Check(Next() == 255, Bad);
                int code;
                do code = Next(); while (code == 255);
                return code;
            }

            internal void Read()
            {
                while (true)
                {
                    int marker = Marker();
                    if (marker == 217)
                    {
                        // Cameras and editors may append data after the end-of-image marker.
                        Check(components.Count > 0, Bad);
                        foreach (Component c in components.Values) Check(c.Approximation[0] > 0, Bad);
                        return;
                    }
                    int length = Pair() - 2, end = pos + length;
                    Check(length >= 0 && end <= bytes.Length, Bad);
                    switch (marker)
                    {
                        case 225:
                            CheckOrientation(end);
                            pos = end;
                            break;
                        case 192:
                        case 193:
                        case 194:
                            progressive = marker == 194;
                            Frame();
                            break;
                        case 219:
                            while (pos < end)
                            {
                                int id = Next();
                                Check((id & 15) < 4 && id < 20, Bad);
                                for (int k = 0; k < 64; k++) Check((id < 16 ? Next() : Pair()) != 0, Bad);
                                quant[id & 15] = true;
                            }
                            break;
                        case 196:
                            while (pos < end) Table();
                            break;
                        case 221:
                            restart = Pair();
                            break;
                        case 218:
                            Scan(end);
                            continue;
                        default:
                            Check(marker == 254 || marker >= 224 && marker <= 239, "Unsupported or damaged JPEG marker.");
                            pos = end;
                            break;
                    }
                    Check(pos == end, Bad);
                }
            }

            // APP1 may also contain unrelated metadata. EXIF's TIFF offsets start after Exif and
            // its two zero bytes. Only the primary image directory describes this raster.
            private void CheckOrientation(int end)
            {
                if (end - pos < 6 || bytes[pos] != 'E' || bytes[pos + 1] != 'x' || bytes[pos + 2] != 'i'
                    || bytes[pos + 3] != 'f' || bytes[pos + 4] != 0 || bytes[pos + 5] != 0) return;

                const string invalid = "The JPEG has damaged EXIF information.";
                int start = pos + 6;
                Check(end - start >= 8, invalid);
                bool little = bytes[start] == 'I';
                Check((little || bytes[start] == 'M') && bytes[start + 1] == bytes[start], invalid);
                int Short(int p) => little ? bytes[p] + 256 * bytes[p + 1] : 256 * bytes[p] + bytes[p + 1];
                uint Long(int p) => little ? (uint)Short(p) | ((uint)Short(p + 2) << 16)
                                          : ((uint)Short(p) << 16) | (uint)Short(p + 2);
                Check(Short(start + 2) == 42, invalid);
                uint offset = Long(start + 4);
                Check(offset >= 8 && offset <= end - start - 2, invalid);
                int directory = start + (int)offset;
                int count = Short(directory);
                Check(count * 12 <= end - directory - 2, invalid);
                for (int i = 0; i < count; i++)
                {
                    int entry = directory + 2 + 12 * i;
                    if (Short(entry) != 0x112) continue;
                    Check(Short(entry + 2) == 3 && Long(entry + 4) == 1, invalid);
                    int orientation = Short(entry + 8);
                    Check(orientation >= 1 && orientation <= 8, invalid);
                    Check(orientation == 1, "This JPEG needs rotation or mirroring. Save it upright before adding it.");
                }
            }

            private void Frame()
            {
                Check(components.Count == 0 && Next() == 8, "Expected one 8-bit JPEG frame.");
                int height = Pair();
                image.Dimensions((uint)Pair(), (uint)height);
                image.Bits = 8;
                image.Colours = Next();
                Check(image.Colours != 4, "CMYK JPEG inversion is unsupported. Save an RGB JPEG.");
                Check(image.Colours == 1 || image.Colours == 3, "Expected a grey or three-channel JPEG.");
                for (int i = 0; i < image.Colours; i++)
                {
                    int id = Next(), sampling = Next();
                    var c = new Component { H = sampling >> 4, V = sampling & 15, Table = Next() };
                    Check(!components.ContainsKey(id) && c.H >= 1 && c.H <= 4 && c.V >= 1 && c.V <= 4 && c.Table < 4, Bad);
                    maxH = Math.Max(maxH, c.H);
                    maxV = Math.Max(maxV, c.V);
                    components.Add(id, c);
                }
            }

            private void Table()
            {
                int id = Next();
                Check((id & 15) < 4 && id < 20, Bad);
                var table = new Huffman();
                int total = 0, code = 0;
                for (int i = 0; i < 16; i++)
                {
                    int count = Next();
                    table.First[i] = code;
                    table.Offset[i] = pos + 15 - i + total - code;
                    total += count;
                    code += count;
                    Check(code < 2 << i && total <= 256, Bad);
                    table.Limit[i] = code;
                    code *= 2;
                }
                Check(total > 0 && pos + total <= bytes.Length, Bad);
                pos += total;
                tables[(id & 3) + (id < 16 ? 0 : 4)] = table;
            }

            private int Take(int count)
            {
                while (remaining < count)
                {
                    int value = Next();
                    if (value == 255) Check(Next() == 0, Bad);
                    bits = (bits << 8) | value;
                    remaining += 8;
                }
                remaining -= count;
                return (bits >> remaining) & ((1 << count) - 1);
            }

            private int Symbol(Huffman table)
            {
                Check(table != null, Bad);
                int code = 0;
                for (int i = 0; i < 16; i++)
                {
                    code = 2 * code + Take(1);
                    if (code >= table.First[i] && code < table.Limit[i]) return bytes[table.Offset[i] + code];
                }
                throw new InvalidDataException(Bad);
            }

            private void Align()
            {
                int padding = remaining;
                Check(run == 0 && Take(padding) == (1 << padding) - 1, Bad);
            }

            private void Scan(int end)
            {
                int count = Next(), blocks = 0;
                Check(count > 0 && count <= components.Count, Bad);
                var scan = new List<Component>();
                for (int i = 0; i < count; i++)
                {
                    int id = Next(), selectors = Next();
                    Check(components.TryGetValue(id, out Component c) && !scan.Contains(c) &&
                        selectors < 64 && (selectors & 15) < 4 && quant[c.Table], Bad);
                    c.Dc = tables[selectors >> 4];
                    c.Ac = tables[4 + (selectors & 15)];
                    blocks += c.H * c.V;
                    scan.Add(c);
                }
                int first = Next(), last = Next(), approx = Next(), high = approx >> 4, low = approx & 15;
                Check(pos == end && (count == 1 || blocks <= 10), Bad);
                Check(progressive ? (first == 0 ? last == 0 : count == 1 && first <= last && last < 64)
                    && low <= 13 && (high == 0 || high == low + 1) : first == 0 && last == 63 && approx == 0, Bad);
                foreach (Component c in scan)
                    for (int k = first; k <= last; k++)
                    {
                        Check(c.Approximation[k] == (high == 0 ? 0 : high + 1), Bad);
                        c.Approximation[k] = low + 1;
                    }

                int columns = (image.Width * (count == 1 ? scan[0].H : 1) + 8 * maxH - 1) / (8 * maxH);
                int rows = (image.Height * (count == 1 ? scan[0].V : 1) + 8 * maxV - 1) / (8 * maxV);
                if (first > 0 && scan[0].Nonzero == null) scan[0].Nonzero = new ulong[columns * rows];
                for (int i = 0; i < rows * columns; i++)
                {
                    if (restart > 0 && i > 0 && i % restart == 0)
                    {
                        Align();
                        Check(Marker() == 208 + (i / restart - 1) % 8, Bad);
                    }
                    foreach (Component c in scan)
                        for (int j = 0; j < (count == 1 ? 1 : c.H * c.V); j++)
                            Block(c, i, first, last, high);
                }
                Align();
            }

            private void Block(Component c, int index, int first, int last, int high)
            {
                if (first == 0)
                {
                    int size = high == 0 ? Symbol(c.Dc) : 1;
                    Check(size <= 11, Bad);
                    Take(size);
                    if (last == 0) return;
                }
                ulong present = progressive ? c.Nonzero[index] : 0;
                int k = Math.Max(first, 1);
                while (k <= last && run == 0)
                {
                    int code = Symbol(c.Ac), zeros = code >> 4, size = code & 15;
                    Check(size <= (high == 0 ? 10 : 1), Bad);
                    if (size == 0 && zeros < 15)
                    {
                        Check(progressive || zeros == 0, Bad);
                        run = (1 << zeros) + Take(zeros);
                        break;
                    }
                    Take(size);
                    while (k <= last)
                    {
                        if ((present & (1UL << k)) != 0) Take(1);
                        else if (zeros-- == 0) break;
                        k++;
                    }
                    Check(k <= last, Bad);
                    if (size != 0) present |= 1UL << k;
                    k++;
                }
                if (run > 0)
                {
                    if (high > 0)
                        for (; k <= last; k++) if ((present & (1UL << k)) != 0) Take(1);
                    run--;
                }
                if (progressive) c.Nonzero[index] = present;
            }
        }
    }
}
