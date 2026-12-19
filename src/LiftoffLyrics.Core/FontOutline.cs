using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace LiftoffLyrics.Core
{
    public struct OutlinePoint
    {
        public double X;
        public double Y;
        public bool OnCurve;

        public OutlinePoint(double x, double y, bool onCurve)
        {
            X = x;
            Y = y;
            OnCurve = onCurve;
        }
    }

    public struct PointD
    {
        public double X;
        public double Y;

        public PointD(double x, double y)
        {
            X = x;
            Y = y;
        }
    }

    public struct Point3D
    {
        public double X;
        public double Y;
        public double Z;

        public Point3D(double x, double y, double z)
        {
            X = x;
            Y = y;
            Z = z;
        }
    }

    public sealed class GlyphContour
    {
        public readonly List<OutlinePoint> Points = new List<OutlinePoint>(32);
    }

    public sealed class GlyphOutline
    {
        public int Index;
        public short XMin;
        public short YMin;
        public short XMax;
        public short YMax;
        public readonly List<GlyphContour> Contours = new List<GlyphContour>(4);

        public List<List<PointD>> FlattenedContours(double flatness)
        {
            var result = new List<List<PointD>>(Contours.Count);
            foreach (var contour in Contours)
            {
                var flat = FlattenContour(contour.Points, flatness);
                if (flat.Count >= 3)
                {
                    result.Add(flat);
                }
            }

            return result;
        }

        private static List<PointD> FlattenContour(List<OutlinePoint> src, double flatness)
        {
            if (src == null || src.Count == 0)
            {
                return new List<PointD>();
            }

            int n = src.Count;
            var expanded = new List<OutlinePoint>(n * 2);
            for (int i = 0; i < n; i++)
            {
                expanded.Add(src[i]);
                var next = src[(i + 1) % n];
                if (!src[i].OnCurve && !next.OnCurve)
                {
                    expanded.Add(new OutlinePoint((src[i].X + next.X) * 0.5, (src[i].Y + next.Y) * 0.5, true));
                }
            }

            int m = expanded.Count;
            int startIdx = 0;
            for (int i = 0; i < m; i++)
            {
                if (expanded[i].OnCurve)
                {
                    startIdx = i;
                    break;
                }
            }

            var rot = new List<OutlinePoint>(m);
            for (int i = 0; i < m; i++)
            {
                rot.Add(expanded[(startIdx + i) % m]);
            }

            var result = new List<PointD>(m * 2);
            if (rot.Count == 0 || !rot[0].OnCurve)
            {
                return result;
            }

            result.Add(new PointD(rot[0].X, rot[0].Y));
            int iIndex = 1;
            while (iIndex < rot.Count)
            {
                if (rot[iIndex].OnCurve)
                {
                    result.Add(new PointD(rot[iIndex].X, rot[iIndex].Y));
                    iIndex++;
                }
                else
                {
                    var ctrl = rot[iIndex];
                    var end = rot[(iIndex + 1) % rot.Count];
                    PointD endPoint;
                    if (end.OnCurve)
                    {
                        endPoint = new PointD(end.X, end.Y);
                    }
                    else
                    {
                        endPoint = new PointD((ctrl.X + end.X) * 0.5, (ctrl.Y + end.Y) * 0.5);
                    }

                    FlattenQuad(result, result[result.Count - 1], new PointD(ctrl.X, ctrl.Y), endPoint, flatness);
                    if (end.OnCurve)
                    {
                        iIndex += 2;
                    }
                    else
                    {
                        iIndex += 1;
                    }
                }
            }

            if (result.Count > 1)
            {
                var first = result[0];
                var last = result[result.Count - 1];
                if (Math.Abs(first.X - last.X) < 1e-9 && Math.Abs(first.Y - last.Y) < 1e-9)
                {
                    result.RemoveAt(result.Count - 1);
                }
            }

            return result;
        }

        private static void FlattenQuad(List<PointD> output, PointD p0, PointD p1, PointD p2, double flatness)
        {
            double d = DistancePointToLine(p1, p0, p2);
            if (d <= flatness || output.Count > 20000)
            {
                output.Add(p2);
                return;
            }

            var q0 = new PointD((p0.X + p1.X) * 0.5, (p0.Y + p1.Y) * 0.5);
            var q1 = new PointD((p1.X + p2.X) * 0.5, (p1.Y + p2.Y) * 0.5);
            var r = new PointD((q0.X + q1.X) * 0.5, (q0.Y + q1.Y) * 0.5);
            FlattenQuad(output, p0, q0, r, flatness);
            FlattenQuad(output, r, q1, p2, flatness);
        }

        private static double DistancePointToLine(PointD p, PointD a, PointD b)
        {
            double dx = b.X - a.X;
            double dy = b.Y - a.Y;
            double len = Math.Sqrt(dx * dx + dy * dy);
            if (len < 1e-12)
            {
                return Math.Sqrt((p.X - a.X) * (p.X - a.X) + (p.Y - a.Y) * (p.Y - a.Y));
            }

            return Math.Abs(dx * (a.Y - p.Y) - (a.X - p.X) * dy) / len;
        }
    }

    public sealed class TrueTypeFont
    {
        public string Path = string.Empty;
        public ushort UnitsPerEm;
        public int NumGlyphs;
        public int IndexToLocFormat;
        public Dictionary<int, int> Cmap = new Dictionary<int, int>();
        public byte[] GlyfTable = new byte[0];
        public byte[] LocaTable = new byte[0];
        public int GlyfOffset;
        public int LocaOffset;

        private double _capHeightUnits = -1;
        private readonly Dictionary<int, double> _advances = new Dictionary<int, double>(128);

        /// <summary>
        /// Height of a capital letter in font units. The outline font is scaled by this, not by
        /// the em size, so a requested 0.35 m letter really is 0.35 m tall.
        /// </summary>
        public double CapHeightUnits
        {
            get
            {
                if (_capHeightUnits > 0)
                {
                    return _capHeightUnits;
                }

                char[] samples = new char[] { 'H', 'I', 'E', 'T' };
                for (int i = 0; i < samples.Length; i++)
                {
                    var glyph = GetGlyph(samples[i]);
                    if (glyph.Contours.Count > 0 && glyph.YMax > glyph.YMin)
                    {
                        _capHeightUnits = glyph.YMax - glyph.YMin;
                        return _capHeightUnits;
                    }
                }

                _capHeightUnits = UnitsPerEm > 0 ? UnitsPerEm * 0.7 : 700.0;
                return _capHeightUnits;
            }
        }

        /// <summary>
        /// Width of one character in font units, as the word builder lays it out. A space or a
        /// character with no outline gets the width of a space.
        /// </summary>
        public double AdvanceUnits(char character)
        {
            int code = character;
            double width;
            if (_advances.TryGetValue(code, out width))
            {
                return width;
            }

            GlyphOutline glyph;
            if (!TryGetGlyph(code, out glyph))
            {
                width = UnitsPerEm > 0 ? UnitsPerEm * 0.35 : 350.0;
            }
            else
            {
                width = Math.Max(1.0, glyph.XMax - glyph.XMin);
            }

            _advances[code] = width;
            return width;
        }

        /// <summary>
        /// True only for a real outline glyph. A code point missing from the font, or one
        /// that maps to the .notdef box, is left as a gap and never drawn as a box.
        /// </summary>
        public bool TryGetGlyph(int codePoint, out GlyphOutline outline)
        {
            outline = null;
            int index;
            if (!Cmap.TryGetValue(codePoint, out index) || index <= 0 || index >= NumGlyphs)
            {
                return false;
            }

            var glyph = GetGlyphByIndex(index);
            if (glyph == null || glyph.Contours.Count == 0)
            {
                return false;
            }

            outline = glyph;
            return true;
        }

        public GlyphOutline GetGlyph(int codePoint)
        {
            int index;
            if (!Cmap.TryGetValue(codePoint, out index))
            {
                index = 0;
            }

            return GetGlyphByIndex(index);
        }

        public GlyphOutline GetGlyphByIndex(int index)
        {
            if (index < 0 || index >= NumGlyphs)
            {
                return new GlyphOutline { Index = 0 };
            }

            int start = GetLoca(index);
            int end = GetLoca(index + 1);
            if (end <= start)
            {
                return new GlyphOutline { Index = index };
            }

            int offset = GlyfOffset + start;
            return ParseGlyph(index, this, GlyfTable, offset, end - start);
        }

        private int GetLoca(int index)
        {
            if (IndexToLocFormat == 0)
            {
                if (index * 2 + 1 >= LocaTable.Length)
                {
                    return 0;
                }

                return ReadUInt16(LocaTable, index * 2) * 2;
            }

            if (index * 4 + 3 >= LocaTable.Length)
            {
                return 0;
            }

            return (int)ReadUInt32(LocaTable, index * 4);
        }

        private static GlyphOutline ParseGlyph(int index, TrueTypeFont font, byte[] data, int offset, int length)
        {
            var outline = new GlyphOutline { Index = index };
            if (offset + 10 > data.Length)
            {
                return outline;
            }

            short numberOfContours = ReadInt16(data, offset);
            outline.XMin = ReadInt16(data, offset + 2);
            outline.YMin = ReadInt16(data, offset + 4);
            outline.XMax = ReadInt16(data, offset + 6);
            outline.YMax = ReadInt16(data, offset + 8);

            if (numberOfContours >= 0)
            {
                ParseSimpleGlyph(outline, data, offset, numberOfContours);
            }
            else
            {
                ParseCompoundGlyph(outline, font, data, offset);
            }

            return outline;
        }

        private static void ParseSimpleGlyph(GlyphOutline outline, byte[] data, int offset, int numberOfContours)
        {
            int pos = offset + 10;
            var endPts = new int[numberOfContours];
            for (int i = 0; i < numberOfContours; i++)
            {
                endPts[i] = ReadUInt16(data, pos);
                pos += 2;
            }

            int instructionLength = ReadUInt16(data, pos);
            pos += 2 + instructionLength;

            int pointCount = numberOfContours > 0 ? endPts[numberOfContours - 1] + 1 : 0;
            var flags = new byte[pointCount];
            int iFlag = 0;
            while (iFlag < pointCount)
            {
                byte flag = data[pos++];
                flags[iFlag++] = flag;
                if ((flag & 0x08) != 0 && iFlag < pointCount)
                {
                    int repeat = data[pos++];
                    for (int r = 0; r < repeat && iFlag < pointCount; r++)
                    {
                        flags[iFlag++] = flag;
                    }
                }
            }

            var x = new int[pointCount];
            int currentX = 0;
            for (int i = 0; i < pointCount; i++)
            {
                if ((flags[i] & 0x02) != 0)
                {
                    int dx = data[pos++];
                    if ((flags[i] & 0x10) == 0)
                    {
                        dx = -dx;
                    }

                    currentX += dx;
                }
                else if ((flags[i] & 0x10) == 0)
                {
                    currentX += ReadInt16(data, pos);
                    pos += 2;
                }

                x[i] = currentX;
            }

            var y = new int[pointCount];
            int currentY = 0;
            for (int i = 0; i < pointCount; i++)
            {
                if ((flags[i] & 0x04) != 0)
                {
                    int dy = data[pos++];
                    if ((flags[i] & 0x20) == 0)
                    {
                        dy = -dy;
                    }

                    currentY += dy;
                }
                else if ((flags[i] & 0x20) == 0)
                {
                    currentY += ReadInt16(data, pos);
                    pos += 2;
                }

                y[i] = currentY;
            }

            int start = 0;
            for (int c = 0; c < numberOfContours; c++)
            {
                var contour = new GlyphContour();
                int end = endPts[c];
                for (int p = start; p <= end; p++)
                {
                    contour.Points.Add(new OutlinePoint(x[p], y[p], (flags[p] & 0x01) != 0));
                }

                outline.Contours.Add(contour);
                start = end + 1;
            }
        }

        private static void ParseCompoundGlyph(GlyphOutline outline, TrueTypeFont font, byte[] data, int offset)
        {
            int pos = offset + 10;
            bool more = true;
            int depth = 0;
            while (more && depth < 8)
            {
                depth++;
                if (pos + 4 > data.Length)
                {
                    break;
                }

                ushort flags = ReadUInt16(data, pos);
                pos += 2;
                ushort glyphIndex = ReadUInt16(data, pos);
                pos += 2;

                double dx = 0;
                double dy = 0;
                if ((flags & 0x0001) != 0)
                {
                    dx = ReadInt16(data, pos);
                    pos += 2;
                    dy = ReadInt16(data, pos);
                    pos += 2;
                }
                else
                {
                    dx = (sbyte)data[pos++];
                    dy = (sbyte)data[pos++];
                }

                double scaleX = 1;
                double scaleY = 1;
                double scale01 = 0;
                double scale10 = 0;
                if ((flags & 0x0008) != 0)
                {
                    scaleX = ReadInt16(data, pos) / 16384.0;
                    pos += 2;
                    scaleY = scaleX;
                }
                else if ((flags & 0x0040) != 0)
                {
                    scaleX = ReadInt16(data, pos) / 16384.0;
                    pos += 2;
                    scaleY = ReadInt16(data, pos) / 16384.0;
                    pos += 2;
                }
                else if ((flags & 0x0080) != 0)
                {
                    scaleX = ReadInt16(data, pos) / 16384.0;
                    pos += 2;
                    scale01 = ReadInt16(data, pos) / 16384.0;
                    pos += 2;
                    scale10 = ReadInt16(data, pos) / 16384.0;
                    pos += 2;
                    scaleY = ReadInt16(data, pos) / 16384.0;
                    pos += 2;
                }

                if ((flags & 0x0100) != 0)
                {
                    int instructionLength = ReadUInt16(data, pos);
                    pos += 2 + instructionLength;
                }

                var componentOutline = font.GetGlyphByIndex(glyphIndex);
                foreach (var contour in componentOutline.Contours)
                {
                    var transformed = new GlyphContour();
                    foreach (var pt in contour.Points)
                    {
                        double tx = pt.X * scaleX + pt.Y * scale01 + dx;
                        double ty = pt.X * scale10 + pt.Y * scaleY + dy;
                        transformed.Points.Add(new OutlinePoint(tx, ty, pt.OnCurve));
                    }

                    outline.Contours.Add(transformed);
                }

                more = (flags & 0x0020) != 0;
            }
        }

        public static TrueTypeFont Load(string path)
        {
            try
            {
                if (string.IsNullOrEmpty(path) || !File.Exists(path))
                {
                    return null;
                }

                byte[] data = File.ReadAllBytes(path);
                return Load(data, path);
            }
            catch (Exception)
            {
                // A missing, locked or bad font file is a safe null, never a crash.
                return null;
            }
        }

        public static TrueTypeFont Load(byte[] data, string path)
        {
            try
            {
                return LoadSafe(data, path);
            }
            catch (Exception)
            {
                // A truncated or broken font file is a safe null, never a crash.
                return null;
            }
        }

        private static TrueTypeFont LoadSafe(byte[] data, string path)
        {
            if (data == null || data.Length < 12)
            {
                return null;
            }

            var font = new TrueTypeFont { Path = path ?? string.Empty };
            int numTables = ReadUInt16(data, 4);
            var tables = new Dictionary<string, Tuple<int, int>>(StringComparer.Ordinal);
            int pos = 12;
            for (int i = 0; i < numTables && pos + 16 <= data.Length; i++)
            {
                string tag = Encoding.ASCII.GetString(data, pos, 4);
                int offset = (int)ReadUInt32(data, pos + 8);
                int length = (int)ReadUInt32(data, pos + 12);
                tables[tag] = Tuple.Create(offset, length);
                pos += 16;
            }

            Tuple<int, int> headTable;
            if (!tables.TryGetValue("head", out headTable))
            {
                return null;
            }

            font.UnitsPerEm = ReadUInt16(data, headTable.Item1 + 18);
            font.IndexToLocFormat = ReadInt16(data, headTable.Item1 + 50);

            Tuple<int, int> maxpTable;
            if (tables.TryGetValue("maxp", out maxpTable))
            {
                font.NumGlyphs = ReadUInt16(data, maxpTable.Item1 + 4);
            }

            Tuple<int, int> cmapTable;
            if (tables.TryGetValue("cmap", out cmapTable))
            {
                ParseCmap(font, data, cmapTable.Item1, cmapTable.Item2);
            }

            Tuple<int, int> locaTable;
            if (tables.TryGetValue("loca", out locaTable))
            {
                font.LocaOffset = locaTable.Item1;
                font.LocaTable = new byte[locaTable.Item2];
                Buffer.BlockCopy(data, locaTable.Item1, font.LocaTable, 0, locaTable.Item2);
            }

            Tuple<int, int> glyfTable;
            if (tables.TryGetValue("glyf", out glyfTable))
            {
                font.GlyfOffset = glyfTable.Item1;
                font.GlyfTable = new byte[glyfTable.Item2];
                Buffer.BlockCopy(data, glyfTable.Item1, font.GlyfTable, 0, glyfTable.Item2);
                // Adjust offsets: GetLoca uses GlyfOffset + start, but GlyfTable is separate; set GlyfOffset=0 and store offset relative? 
                font.GlyfOffset = 0;
                // Loca offsets are relative to glyf table, and GlyfTable starts at 0, so fine.
            }

            if (font.NumGlyphs <= 0)
            {
                font.NumGlyphs = 256;
            }

            return font;
        }

        private static void ParseCmap(TrueTypeFont font, byte[] data, int tableOffset, int tableLength)
        {
            if (tableOffset + 4 > data.Length)
            {
                return;
            }

            int pos = tableOffset;
            ReadUInt16(data, pos); // version
            pos += 2;
            int numSubtables = ReadUInt16(data, pos);
            pos += 2;

            for (int i = 0; i < numSubtables; i++)
            {
                int subOffset = tableOffset + (int)ReadUInt32(data, pos + 4);
                pos += 8;
                int format = ReadUInt16(data, subOffset);
                if (format == 4)
                {
                    ParseCmapFormat4(font, data, subOffset);
                }
                else if (format == 12)
                {
                    ParseCmapFormat12(font, data, subOffset);
                }
            }
        }

        private static void ParseCmapFormat4(TrueTypeFont font, byte[] data, int offset)
        {
            int segCountX2 = ReadUInt16(data, offset + 6);
            int segCount = segCountX2 / 2;
            int endCodeOffset = offset + 14;
            int startCodeOffset = endCodeOffset + segCount * 2 + 2;
            int idDeltaOffset = startCodeOffset + segCount * 2;
            int idRangeOffsetOffset = idDeltaOffset + segCount * 2;
            int glyphIdArrayOffset = idRangeOffsetOffset + segCount * 2;

            for (int i = 0; i < segCount; i++)
            {
                int endCode = ReadUInt16(data, endCodeOffset + i * 2);
                int startCode = ReadUInt16(data, startCodeOffset + i * 2);
                int idDelta = ReadInt16(data, idDeltaOffset + i * 2);
                int idRangeOffset = ReadUInt16(data, idRangeOffsetOffset + i * 2);

                for (int c = startCode; c <= endCode && c <= 0xFFFF; c++)
                {
                    int glyphIndex;
                    if (idRangeOffset == 0)
                    {
                        glyphIndex = (c + idDelta) & 0xFFFF;
                    }
                    else
                    {
                        int glyphIdOffset = idRangeOffsetOffset + i * 2 + idRangeOffset + 2 * (c - startCode);
                        if (glyphIdOffset + 1 >= data.Length)
                        {
                            continue;
                        }

                        glyphIndex = ReadUInt16(data, glyphIdOffset);
                        if (glyphIndex != 0)
                        {
                            glyphIndex = (glyphIndex + idDelta) & 0xFFFF;
                        }
                    }

                    if (!font.Cmap.ContainsKey(c))
                    {
                        font.Cmap[c] = glyphIndex;
                    }
                }
            }
        }

        private static void ParseCmapFormat12(TrueTypeFont font, byte[] data, int offset)
        {
            int numGroups = (int)ReadUInt32(data, offset + 12);
            int pos = offset + 16;
            for (int i = 0; i < numGroups; i++)
            {
                uint startCode = ReadUInt32(data, pos);
                uint endCode = ReadUInt32(data, pos + 4);
                uint startGlyph = ReadUInt32(data, pos + 8);
                pos += 12;
                for (uint c = startCode; c <= endCode; c++)
                {
                    int glyphIndex = (int)(startGlyph + (c - startCode));
                    if (!font.Cmap.ContainsKey((int)c))
                    {
                        font.Cmap[(int)c] = glyphIndex;
                    }
                }
            }
        }

        private static ushort ReadUInt16(byte[] data, int offset)
        {
            if (offset + 1 >= data.Length)
            {
                return 0;
            }

            return (ushort)((data[offset] << 8) | data[offset + 1]);
        }

        private static short ReadInt16(byte[] data, int offset)
        {
            return (short)ReadUInt16(data, offset);
        }

        private static uint ReadUInt32(byte[] data, int offset)
        {
            if (offset + 3 >= data.Length)
            {
                return 0;
            }

            return (uint)((data[offset] << 24) | (data[offset + 1] << 16) | (data[offset + 2] << 8) | data[offset + 3]);
        }
    }

}