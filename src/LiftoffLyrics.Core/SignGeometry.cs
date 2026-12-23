using System;
using System.Collections.Generic;

namespace LiftoffLyrics.Core
{
    /// <summary>All meshes of one sign object, grouped by the material that draws them.</summary>
    public sealed class SignBuildResult
    {
        /// <summary>Lit, tinted part: letter faces, bulb glass, neon gas tubes.</summary>
        public SimpleMesh Lit = new SimpleMesh();

        /// <summary>Clear glass shell of the bracket neon tubes.</summary>
        public SimpleMesh Glass = new SimpleMesh();

        /// <summary>Soft additive halo of the bracket neon tubes.</summary>
        public SimpleMesh Halo = new SimpleMesh();

        /// <summary>Brushed steel: scaffold frame, channel trim lip, marquee rim, brackets and clips.</summary>
        public SimpleMesh Metal = new SimpleMesh();

        /// <summary>Painted steel: boards, channel returns, marquee can and bowl board, transformer can.</summary>
        public SimpleMesh Paint = new SimpleMesh();

        /// <summary>Style detail: rust on the scaffold feet and braces, dark acrylic in the channel letters.</summary>
        public SimpleMesh Detail = new SimpleMesh();

        /// <summary>Soft dark wall shadow (lit styles only).</summary>
        public SimpleMesh Shadow = new SimpleMesh();

        public SignStyle Style;
        public double Width;
        public double Height;
        public double MinX;
        public double MinY;
        public double MaxX;
        public double MaxY;
        public double MinZ;
        public double MaxZ;

        public int Letters;
        public int Bulbs;
        public int Bolts;
        public int Braces;
        public int Boards;
        public int BulbSides;
        public int BulbRings;
        public int TubeSides;

        // 1.158.0 hero detail counters: the small parts that read at arm's length.
        public int Washers;
        public int WeldBeads;
        public int Sockets;
        public int Rivets;
        public int EdgeStrips;
        public int Screws;
        public int GlassCollars;
        public int CableSegments;
        /// <summary>Deepest cable sag below the straight line between its ends, as a share of cap height.</summary>
        public double CableSag;

        public int TriangleCount(SimpleMesh mesh)
        {
            return mesh != null ? mesh.TriangleCount : 0;
        }

        public int Triangles
        {
            get
            {
                return Lit.TriangleCount + Glass.TriangleCount + Halo.TriangleCount + Metal.TriangleCount +
                       Paint.TriangleCount + Detail.TriangleCount + Shadow.TriangleCount;
            }
        }

        /// <summary>Number of non-empty mesh parts; each part is one draw call on one sign.</summary>
        public int PartCount
        {
            get
            {
                var count = 0;
                if (Lit.Positions.Count > 0) count++;
                if (Glass.Positions.Count > 0) count++;
                if (Halo.Positions.Count > 0) count++;
                if (Metal.Positions.Count > 0) count++;
                if (Paint.Positions.Count > 0) count++;
                if (Detail.Positions.Count > 0) count++;
                if (Shadow.Positions.Count > 0) count++;
                return count;
            }
        }

        public string PartLine()
        {
            return "lit=" + Lit.TriangleCount + ", glass=" + Glass.TriangleCount +
                   ", halo=" + Halo.TriangleCount + ", metal=" + Metal.TriangleCount +
                   ", paint=" + Paint.TriangleCount + ", detail=" + Detail.TriangleCount +
                   ", shadow=" + Shadow.TriangleCount;
        }
    }

    /// <summary>
    /// Builds one word as a real physical sign object in metres. X is right, Y is up and Z is
    /// out of the wall toward the viewer: z = 0 is the wall plane and larger z is in front.
    /// Every style fits its own placement box [0, width] x [minY, maxY] so the existing fit,
    /// placement, timing, colour, emphasis and wrap rules keep working unchanged. Letters are
    /// laid out with the same advances as FontWordBuilder.Measure, so the fitter leaves room for
    /// the whole sign object.
    /// </summary>
    public static class SignGeometry
    {
        public const double Tile = SignTextures.TileMetres;

        // Letter cap height inside the box, as a share of the requested cap height.
        public const double RooftopLetterShare = 0.58;
        public const double IndustrialLetterShare = 0.62;
        public const double MarqueeLetterShare = 0.60;
        public const double BracketLetterShare = 0.59;
        public const double PaintedLetterShare = 0.90;

        // Painted: Archivo Black's tallest ascender and deepest descender, as shares of its
        // cap height. The painted letters are centred with these so the ascenders and
        // descenders lean past the word box by the same kind of amount as the outline word
        // styles, instead of shrinking the whole letter to keep the rim inside the box.
        public const double PaintedAscender = 1.0712;
        public const double PaintedDescender = 0.3052;

        // Whole-word triangle budgets per LOD, as base + per letter. The outline flattening
        // coarsens until the word fits, the same way the old neon look does, so a long line
        // never blows the frame. Per letter cost is on par with the current Neon look
        // (about 540 triangles per letter close, 430 mid and 325 far for 'HELLO WORLD').
        public static int WordBudget(SignStyle style, WordLodLevel level, int letters)
        {
            int baseCost;
            int perLetter;
            switch (style)
            {
                case SignStyle.Rooftop:
                    baseCost = level == WordLodLevel.Close ? 900 : (level == WordLodLevel.Mid ? 700 : 500);
                    perLetter = level == WordLodLevel.Close ? 380 : (level == WordLodLevel.Mid ? 300 : 180);
                    break;
                case SignStyle.Industrial:
                    baseCost = level == WordLodLevel.Close ? 900 : (level == WordLodLevel.Mid ? 700 : 500);
                    perLetter = level == WordLodLevel.Close ? 400 : (level == WordLodLevel.Mid ? 330 : 150);
                    break;
                case SignStyle.Marquee:
                    // 1.158.0: Close adds a base cup under every bulb, so the Close budget is
                    // a little higher. Mid and Far are unchanged.
                    baseCost = level == WordLodLevel.Close ? 1600 : (level == WordLodLevel.Mid ? 600 : 400);
                    perLetter = level == WordLodLevel.Close ? 780 : (level == WordLodLevel.Mid ? 260 : 140);
                    break;
                case SignStyle.Painted:
                    // 1.159.0: one thick painted metal letter with a raised rim and an inset
                    // plastic face. Close keeps the chamfer, Mid the rim and Far only the
                    // wall and the flat inset face.
                    baseCost = level == WordLodLevel.Close ? 500 : (level == WordLodLevel.Mid ? 300 : 200);
                    perLetter = level == WordLodLevel.Close ? 500 : (level == WordLodLevel.Mid ? 300 : 200);
                    break;
                default:
                    baseCost = level == WordLodLevel.Close ? 700 : (level == WordLodLevel.Mid ? 600 : 500);
                    perLetter = level == WordLodLevel.Close ? 620 : (level == WordLodLevel.Mid ? 480 : 330);
                    break;
            }

            return baseCost + perLetter * Math.Max(0, letters);
        }

        // Z stacks (share of cap height). They are the real build depths of each sign.
        public const double RooftopBoardBackZ = 0.112;
        public const double RooftopBoardFrontZ = 0.165;
        public const double RooftopFaceZ = 0.215;
        public const double RooftopBoardBorderFrontZ = 0.184;
        public const double IndustrialBackplateBackZ = 0.035;
        public const double IndustrialBackplateFrontZ = 0.065;
        public const double IndustrialLipFrontZ = 0.302;
        public const double IndustrialAcrylicZ = 0.272;
        public const double IndustrialTubeZ = 0.305;
        public const double MarqueeCanFrontZ = 0.140;
        public const double MarqueeRimFrontZ = 0.170;
        public const double MarqueeBoardFrontZ = 0.160;
        public const double BracketTubeZ = 0.220;
        public const double BracketArmBackZ = 0.060;
        public const double BracketArmFrontZ = 0.115;

        // 1.159.0 Painted: depths as a share of the letter height (letter cap, not the word box).
        // The back sits just off the wall; the outer wall rises to the chamfer, the raised rim
        // is at the full 0.18 letter heights, and the white plastic face is recessed 0.054 below it.
        public const double PaintedBackZ = 0.010;
        public const double PaintedWallTopZ = 0.156;
        public const double PaintedRimZ = 0.180;
        public const double PaintedFaceZ = 0.126;
        public const double PaintedChamferInset = 0.014;
        // 1.161.0: the painted shell is the glyph contour offset OUTWARD by this share of the
        // letter height, like the curve offset in the reference model (the reference letter S
        // is offset 0.035 m on a 0.770 m letter, which is 0.0455 h). The white plastic face is
        // the original glyph contour, not a shrunk copy.
        public const double PaintedRimOffsetShare = 0.045;

        // 1.160.0 distance read: Marquee bulb sizes as a share of cap height. The front-row
        // bulbs are bigger (was 0.027 and 0.026) so the lit bulbs carry the letter shapes from
        // about 30 m, and the dome is deeper (was 0.86 of the radius) so they show from the side.
        public const double MarqueeGlyphBulbRadius = 0.040;
        public const double MarqueeBorderBulbRadius = 0.038;
        public const double MarqueeBulbDomeShare = 0.95;

        private const int MaxGlyphEntries = 4096;
        private static readonly object Gate = new object();
        private static readonly Dictionary<string, GlyphParts> Glyphs = new Dictionary<string, GlyphParts>(512);
        private static readonly Queue<string> GlyphOrder = new Queue<string>(512);

        private sealed class GlyphParts
        {
            public SimpleMesh Lit = new SimpleMesh();
            public SimpleMesh Glass = new SimpleMesh();
            public SimpleMesh Halo = new SimpleMesh();
            public SimpleMesh Metal = new SimpleMesh();
            public SimpleMesh Paint = new SimpleMesh();
            public SimpleMesh Detail = new SimpleMesh();
            public double LeftInCell;
            public double Width;
            public double YMin;
            public double YMax;
            public int Bulbs;
            public int Sockets;
            public int Rivets;
            public int GlassCollars;
        }

        public static int CachedGlyphs
        {
            get
            {
                lock (Gate)
                {
                    return Glyphs.Count;
                }
            }
        }

        public static void ClearCache()
        {
            lock (Gate)
            {
                Glyphs.Clear();
                GlyphOrder.Clear();
            }
        }

        // ------------------------------------------------------------------ layout

        public static double LetterShare(SignStyle style)
        {
            switch (style)
            {
                case SignStyle.Rooftop:
                    return RooftopLetterShare;
                case SignStyle.Industrial:
                    return IndustrialLetterShare;
                case SignStyle.Marquee:
                    return MarqueeLetterShare;
                case SignStyle.Bracket:
                    return BracketLetterShare;
                case SignStyle.Painted:
                    return PaintedLetterShare;
                default:
                    return 1.0;
            }
        }

        /// <summary>Baseline height above the box bottom for the inset letters of one style.</summary>
        public static double BaselineOffset(SignStyle style, double capHeight)
        {
            var share = LetterShare(style);
            var room = Math.Max(0.0, 1.0 - share);
            switch (style)
            {
                case SignStyle.Industrial:
                    return capHeight * room * 0.86;
                case SignStyle.Bracket:
                    return capHeight * 0.32;
                case SignStyle.Painted:
                    return capHeight * (0.5 + (PaintedDescender - PaintedAscender) * share * 0.5);
                default:
                    return capHeight * room * 0.80;
            }
        }

        private static double Advance(TrueTypeFont font, char c, double capHeight)
        {
            if (c == ' ')
            {
                return FontWordBuilder.SpaceWidth(font, capHeight);
            }

            return font.AdvanceUnits(c) * (capHeight / Math.Max(1.0, font.CapHeightUnits));
        }

        private static double Flatness(int quality)
        {
            switch (quality)
            {
                case 1:
                    return 3.0;
                case 2:
                    return 12.0;
                case 3:
                    return 40.0;
                case 4:
                    return 90.0;
                default:
                    return FontWordBuilder.OutlineFlatness;
            }
        }

        /// <summary>Estimated triangles for one outline point, for the adaptive quality choice.</summary>
        private static int CostPerPoint(SignStyle style, WordLodLevel level, out int fixedCost)
        {
            switch (style)
            {
                case SignStyle.Rooftop:
                    fixedCost = 330;
                    return 5;
                case SignStyle.Industrial:
                    fixedCost = 420;
                    if (level == WordLodLevel.Far)
                    {
                        return 5;
                    }

                    return level == WordLodLevel.Close ? 20 : 18;
                case SignStyle.Marquee:
                    fixedCost = 900;
                    return 5;
                case SignStyle.Bracket:
                    fixedCost = 560;
                    if (level == WordLodLevel.Close)
                    {
                        return 20;
                    }

                    return level == WordLodLevel.Mid ? 16 : 12;
                case SignStyle.Painted:
                    fixedCost = 40;
                    if (level == WordLodLevel.Close)
                    {
                        return 11;
                    }

                    return level == WordLodLevel.Mid ? 9 : 7;
                default:
                    fixedCost = 0;
                    return 4;
            }
        }

        /// <summary>
        /// Outline quality for the whole word: the finest flattening whose estimated triangle
        /// count fits the budget for this style and level. It depends only on the full text,
        /// the style and the level, so the base word and its bright layer always line up.
        /// </summary>
        private static int ChooseQuality(TrueTypeFont font, string text, SignStyle style, WordLodLevel level)
        {
            int fixedCost;
            var perPoint = CostPerPoint(style, level, out fixedCost);
            var letters = 0;
            for (var i = 0; i < text.Length; i++)
            {
                if (text[i] != ' ' && text[i] != '\n' && text[i] != '\r')
                {
                    letters++;
                }
            }

            var budget = WordBudget(style, level, letters);
            for (var quality = 0; quality <= 4; quality++)
            {
                var flatness = Flatness(quality);
                var points = 0;
                for (var i = 0; i < text.Length; i++)
                {
                    var c = text[i];
                    if (c == ' ' || c == '\n' || c == '\r')
                    {
                        continue;
                    }

                    GlyphOutline outline;
                    if (!font.TryGetGlyph(c, out outline))
                    {
                        continue;
                    }

                    points += CountPoints(outline.FlattenedContours(flatness));
                }

                if (quality == 4 || fixedCost + points * perPoint <= budget)
                {
                    return quality;
                }
            }

            return 4;
        }

        private static int CountPoints(List<List<PointD>> contours)
        {
            var count = 0;
            for (var c = 0; c < contours.Count; c++)
            {
                if (contours[c] != null)
                {
                    count += contours[c].Count;
                }
            }

            return count;
        }

        /// <summary>Build one word (or a character range of it) as a sign object in its own box.</summary>
        public static SignBuildResult Build(TrueTypeFont font, string text, int fromChar, int visibleChars,
            SignStyle style, double capHeight, double lineSpacing, WordLodLevel level, bool litOnly)
        {
            var result = new SignBuildResult { Style = style };
            if (font == null || string.IsNullOrEmpty(text) || capHeight <= 0.0 || !SignStyles.IsSignObject(style))
            {
                return result;
            }

            if (lineSpacing <= 0.0)
            {
                lineSpacing = FontWordBuilder.DefaultLineSpacing;
            }

            fromChar = Math.Max(0, Math.Min(text.Length, fromChar));
            visibleChars = Math.Max(0, Math.Min(text.Length - fromChar, visibleChars));
            var visibleEnd = fromChar + visibleChars;
            var capUnits = Math.Max(1.0, font.CapHeightUnits);
            var share = LetterShare(style);
            var letterCap = capHeight * share;
            var scale = letterCap / capUnits;
            var tracking = capHeight * FontWordBuilder.TrackingShare;
            var rowStep = capHeight * lineSpacing;
            var baseline = BaselineOffset(style, capHeight);
            var quality = ChooseQuality(font, text, style, level);

            // Full layout: the box and the letters never move when only the bright range is built.
            double xCursor = 0.0;
            double layoutWidth = 0.0;
            double yCursor = 0.0;
            double minY = 0.0;
            double maxY = capHeight;

            for (var i = 0; i < text.Length; i++)
            {
                var c = text[i];
                if (c == '\n')
                {
                    layoutWidth = Math.Max(layoutWidth, xCursor > 0.0 ? xCursor - tracking : 0.0);
                    yCursor -= rowStep;
                    xCursor = 0.0;
                    if (yCursor < minY) minY = yCursor;
                    continue;
                }

                var advance = Advance(font, c, capHeight);
                xCursor += advance + tracking;
            }

            layoutWidth = Math.Max(layoutWidth, xCursor > 0.0 ? xCursor - tracking : 0.0);
            var boxLeft = 0.0;
            var boxRight = layoutWidth;
            var boxBottom = minY;
            var boxTop = maxY;

            if (boxRight <= 0.0001)
            {
                return result;
            }

            // Structural parts of the sign object, built once for the full word box.
            if (!litOnly)
            {
                switch (style)
                {
                    case SignStyle.Rooftop:
                        BuildRooftopFrame(result, boxLeft, boxRight, boxBottom, boxTop, capHeight, level);
                        break;
                    case SignStyle.Industrial:
                        BuildIndustrialFrame(result, boxLeft, boxRight, boxBottom, boxTop, capHeight, level);
                        break;
                    case SignStyle.Marquee:
                        BuildMarqueeCan(result, boxLeft, boxRight, boxBottom, boxTop, capHeight, level);
                        break;
                    case SignStyle.Bracket:
                        BuildBracketHardware(result, boxLeft, boxRight, boxBottom, boxTop, capHeight, level);
                        break;
                }
            }

            // Letters: every visible character is appended from the cached glyph parts.
            xCursor = 0.0;
            yCursor = 0.0;
            for (var i = 0; i < text.Length; i++)
            {
                var c = text[i];
                if (c == '\n')
                {
                    xCursor = 0.0;
                    yCursor -= rowStep;
                    continue;
                }

                var advance = Advance(font, c, capHeight);
                if (c == ' ' || c == '\r')
                {
                    xCursor += advance + tracking;
                    continue;
                }

                if (i >= fromChar && i < visibleEnd && font.TryGetGlyph(c, out var glyph))
                {
                    var parts = GetGlyph(font, c, style, level, capHeight, quality);
                    if (parts != null && parts.Width > 0.0)
                    {
                        var originX = xCursor + parts.LeftInCell;
                        var originY = yCursor + baseline;
                        AppendOriented(result.Lit, parts.Lit, originX, originY, 0.0);
                        // 1.159.0: the Painted bright layer is only the plastic face. It has no
                        // frame and the shell stays on the base sign, so the bright layer is
                        // smaller than the base sign and never repeats the painted shell.
                        if (litOnly && style == SignStyle.Painted)
                        {
                            // Only the lit face goes into the bright layer.
                        }
                        else
                        {
                            AppendOriented(result.Glass, parts.Glass, originX, originY, 0.0);
                            AppendOriented(result.Halo, parts.Halo, originX, originY, 0.0);
                            AppendOriented(result.Metal, parts.Metal, originX, originY, 0.0);
                            AppendOriented(result.Paint, parts.Paint, originX, originY, 0.0);
                            AppendOriented(result.Detail, parts.Detail, originX, originY, 0.0);
                        }
                        result.Letters++;
                        result.Bulbs += parts.Bulbs;
                        result.Sockets += parts.Sockets;
                        result.Rivets += parts.Rivets;
                        result.GlassCollars += parts.GlassCollars;
                    }
                }

                xCursor += advance + tracking;
            }

            if (litOnly)
            {
                // The bright layer is only the lit part of the same sign: faces, bulbs or tubes.
                // It sits a few millimetres in front of the base and never repeats the frame.
                result.Width = boxRight - boxLeft;
                result.MinX = boxLeft;
                result.MaxX = boxRight;
                result.MinY = boxBottom;
                result.MaxY = boxTop;
                result.Height = boxTop - boxBottom;
            }
            else
            {
                result.Width = boxRight - boxLeft;
                result.MinX = boxLeft;
                result.MaxX = boxRight;
                result.MinY = boxBottom;
                result.MaxY = boxTop;
                result.Height = boxTop - boxBottom;
            }

            MeasureBounds(result, litOnly);
            return result;
        }

        private static void MeasureBounds(SignBuildResult result, bool litOnly)
        {
            double minZ = double.MaxValue;
            double maxZ = double.MinValue;
            double minX = double.MaxValue;
            double maxX = double.MinValue;
            double minY = double.MaxValue;
            double maxY = double.MinValue;
            for (var p = 0; p < 7; p++)
            {
                var mesh = PartAt(result, p);
                if (mesh == null) continue;
                for (var i = 0; i < mesh.Positions.Count; i++)
                {
                    var v = mesh.Positions[i];
                    if (v.X < minX) minX = v.X;
                    if (v.X > maxX) maxX = v.X;
                    if (v.Y < minY) minY = v.Y;
                    if (v.Y > maxY) maxY = v.Y;
                    if (v.Z < minZ) minZ = v.Z;
                    if (v.Z > maxZ) maxZ = v.Z;
                }
            }

            if (minZ == double.MaxValue)
            {
                minZ = 0.0;
                maxZ = 0.0;
                minX = result.MinX;
                maxX = result.MaxX;
                minY = result.MinY;
                maxY = result.MaxY;
            }

            result.MinZ = minZ;
            result.MaxZ = maxZ;
            // The measured bounds are the real geometry extents, for the offline checks. The
            // base sign frames span the whole box; the bright layer holds only some letters,
            // so its X extent is the real one while Y keeps the full word box for alignment.
            if (litOnly)
            {
                result.MinX = minX;
                result.MaxX = maxX;
            }
            else
            {
                result.MinX = Math.Min(result.MinX, minX);
                result.MaxX = Math.Max(result.MaxX, maxX);
                result.MinY = Math.Min(result.MinY, minY);
                result.MaxY = Math.Max(result.MaxY, maxY);
            }
        }

        private static SimpleMesh PartAt(SignBuildResult r, int index)
        {
            switch (index)
            {
                case 0: return r.Lit;
                case 1: return r.Glass;
                case 2: return r.Halo;
                case 3: return r.Metal;
                case 4: return r.Paint;
                case 5: return r.Detail;
                default: return r.Shadow;
            }
        }

        /// <summary>
        /// Turn every tube triangle so it faces the way its vertex normals point. BuildNeon
        /// winds its tubes against its normals, and at very tight bends a single corner
        /// triangle can twist; flipping just those triangles keeps the glass and gas shells
        /// facing out on every level.
        /// </summary>
        private static void FlipWinding(SimpleMesh mesh)
        {
            if (mesh == null)
            {
                return;
            }

            var triangles = mesh.Triangles;
            var positions = mesh.Positions;
            var normals = mesh.Normals;
            for (var i = 0; i + 2 < triangles.Count; i += 3)
            {
                var ia = triangles[i];
                var ib = triangles[i + 1];
                var ic = triangles[i + 2];
                var a = positions[ia];
                var b = positions[ib];
                var c = positions[ic];
                var ux = b.X - a.X;
                var uy = b.Y - a.Y;
                var uz = b.Z - a.Z;
                var vx = c.X - a.X;
                var vy = c.Y - a.Y;
                var vz = c.Z - a.Z;
                var fx = uy * vz - uz * vy;
                var fy = uz * vx - ux * vz;
                var fz = ux * vy - uy * vx;
                var nx = (ia < normals.Count ? normals[ia].X : 0.0) +
                         (ib < normals.Count ? normals[ib].X : 0.0) +
                         (ic < normals.Count ? normals[ic].X : 0.0);
                var ny = (ia < normals.Count ? normals[ia].Y : 0.0) +
                         (ib < normals.Count ? normals[ib].Y : 0.0) +
                         (ic < normals.Count ? normals[ic].Y : 0.0);
                var nz = (ia < normals.Count ? normals[ia].Z : 0.0) +
                         (ib < normals.Count ? normals[ib].Z : 0.0) +
                         (ic < normals.Count ? normals[ic].Z : 0.0);
                if (fx * nx + fy * ny + fz * nz < 0.0)
                {
                    triangles[i + 1] = ic;
                    triangles[i + 2] = ib;
                }
            }
        }

        private static void AppendOriented(SimpleMesh target, SimpleMesh source, double dx, double dy, double dz)
        {
            if (target == null || source == null || source.Positions.Count == 0)
            {
                return;
            }

            FontMeshBuilder.Append(target, source, dx, dy, dz, 1.0);
        }

        // ------------------------------------------------------------------ glyph cache

        private static string GlyphKey(TrueTypeFont font, char c, SignStyle style, WordLodLevel level,
            double capHeight, int quality)
        {
            return (font.Path ?? string.Empty) + "|" + font.UnitsPerEm + "|" + font.NumGlyphs + "|" +
                   (int)style + "|" + (int)c + "|" + (int)level + "|" +
                   capHeight.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture) + "|" +
                   quality;
        }

        private static GlyphParts GetGlyph(TrueTypeFont font, char c, SignStyle style, WordLodLevel level,
            double capHeight, int quality)
        {
            var key = GlyphKey(font, c, style, level, capHeight, quality);
            lock (Gate)
            {
                GlyphParts hit;
                if (Glyphs.TryGetValue(key, out hit))
                {
                    return hit;
                }
            }

            var parts = BuildGlyph(font, c, style, level, capHeight, quality);
            lock (Gate)
            {
                if (Glyphs.Count >= MaxGlyphEntries)
                {
                    Glyphs.Remove(GlyphOrder.Dequeue());
                }

                if (!Glyphs.ContainsKey(key))
                {
                    Glyphs[key] = parts;
                    GlyphOrder.Enqueue(key);
                }
            }

            return parts;
        }

        private static GlyphParts BuildGlyph(TrueTypeFont font, char c, SignStyle style, WordLodLevel level,
            double capHeight, int quality)
        {
            var parts = new GlyphParts();
            GlyphOutline glyph;
            if (!font.TryGetGlyph(c, out glyph))
            {
                return parts;
            }

            var capUnits = Math.Max(1.0, font.CapHeightUnits);
            var letterCap = capHeight * LetterShare(style);
            var scale = letterCap / capUnits;
            var flat = glyph.FlattenedContours(Flatness(quality));
            if (flat.Count == 0)
            {
                return parts;
            }

            var advance = font.AdvanceUnits(c) * (capHeight / capUnits);
            var glyphWidth = (glyph.XMax - glyph.XMin) * scale;
            parts.LeftInCell = Math.Max(0.0, (advance - glyphWidth) * 0.5);
            parts.Width = glyphWidth;
            parts.YMin = glyph.YMin * scale;
            parts.YMax = glyph.YMax * scale;

            var mapped = MapContours(flat, glyph.XMin, scale);
            switch (style)
            {
                case SignStyle.Rooftop:
                    BuildRooftopGlyph(parts, mapped, glyphWidth, capHeight, level, (advance - glyphWidth) * 0.5);
                    break;
                case SignStyle.Industrial:
                    BuildIndustrialGlyph(parts, mapped, glyphWidth, capHeight, level);
                    break;
                case SignStyle.Marquee:
                    BuildMarqueeGlyph(parts, mapped, glyphWidth, capHeight, level);
                    break;
                case SignStyle.Bracket:
                    BuildBracketGlyph(parts, mapped, glyphWidth, capHeight, level);
                    break;
                case SignStyle.Painted:
                    BuildPaintedGlyph(parts, mapped, glyphWidth, capHeight, level, advance);
                    break;
            }

            return parts;
        }

        private static List<List<PointD>> MapContours(List<List<PointD>> contours, double originX, double scale)
        {
            var result = new List<List<PointD>>(contours.Count);
            for (var c = 0; c < contours.Count; c++)
            {
                var contour = contours[c];
                if (contour == null || contour.Count < 3)
                {
                    continue;
                }

                var mapped = new List<PointD>(contour.Count);
                for (var i = 0; i < contour.Count; i++)
                {
                    mapped.Add(new PointD((contour[i].X - originX) * scale, contour[i].Y * scale));
                }

                result.Add(mapped);
            }

            return result;
        }

        // ------------------------------------------------------------------ style 1: rooftop scaffold

        private static void BuildRooftopGlyph(GlyphParts parts, List<List<PointD>> contours, double glyphWidth,
            double h, WordLodLevel level, double leftInCell)
        {
            var zFace = RooftopFaceZ * h;
            var zBoardFront = RooftopBoardFrontZ * h;

            // Solid painted letter: tinted face and returns down to the word board in the lit mesh.
            // 1.161.1: one proper bordered board per word carries all letters; the letters no
            // longer each sit on their own small plate.
            AppendGlyphFront(parts.Lit, contours, zFace, ColorRGBA.White);
            AppendGlyphReturns(parts.Lit, contours, zFace, zBoardFront, ColorRGBA.White);
        }

        private static void BuildRooftopFrame(SignBuildResult r, double x0, double x1, double y0, double y1,
            double h, WordLodLevel level)
        {
            var w = x1 - x0;
            var legCount = w >= 1.20 * h ? 4 : 2;
            var legWidth = 0.055 * h;
            var legZ0 = 0.065 * h;
            var legZ1 = 0.120 * h;
            // 1.158.0: thicker foot plates at Close and Mid (Far keeps the old thin foot).
            var footTop = (level == WordLodLevel.Far ? 0.022 : 0.032) * h;
            var footBack = 0.0;
            var footFront = (level == WordLodLevel.Far ? 0.180 : 0.205) * h;
            var topRailTop = y1 - 0.010 * h;
            var topRailBottom = topRailTop - 0.045 * h;
            var bottomRailBottom = y0 + 0.085 * h;
            var bottomRailTop = bottomRailBottom + 0.050 * h;
            // 1.161.1: lower open truss braces sit between the bottom rail and the word board
            // so they show from the front below the letters.
            var braceZ0 = 0.122 * h;
            var braceZ1 = 0.152 * h;
            var sideInset = Math.Min(0.118 * h, w * 0.20);
            var boardLeft = x0 + sideInset;
            var boardRight = x1 - sideInset;
            var boardBottom = y0 + 0.270 * h;
            var boardTop = y1 - 0.045 * h;

            double[] legCentres;
            if (legCount == 4)
            {
                legCentres = new[]
                {
                    x0 + 0.085 * h, x0 + w * 0.36, x0 + w * 0.64, x1 - 0.085 * h
                };
            }
            else
            {
                legCentres = new[] { x0 + 0.085 * h, x1 - 0.085 * h };
            }

            // Legs, feet and foot bolts. Feet are rusty steel plates that touch the wall and the box bottom.
            for (var i = 0; i < legCentres.Length; i++)
            {
                var cx = legCentres[i];
                AppendBox(r.Metal, cx - legWidth * 0.5, cx + legWidth * 0.5, footTop, topRailTop,
                    legZ0, legZ1, ColorRGBA.White);
                // Base plate under each post, sitting flat on the floor line y0 and kept inside
                // the shared placement box width.
                AppendBox(r.Detail, cx - 0.085 * h, cx + 0.085 * h, y0, footTop, footBack, footFront,
                    ColorRGBA.White);
                AppendBolt(r.Metal, cx - 0.055 * h, y0 + 0.020 * h, footFront, 0.011 * h, 0.018 * h);
                AppendBolt(r.Metal, cx + 0.055 * h, y0 + 0.020 * h, footFront, 0.011 * h, 0.018 * h);
                r.Bolts += 2;

                // 1.158.0: hex washers under the foot bolts, and a raised weld bead at the
                // leg-to-foot and leg-to-top-rail joints (Close and Mid only).
                if (level != WordLodLevel.Far)
                {
                    AppendBolt(r.Metal, cx - 0.055 * h, y0 + 0.020 * h, footFront, 0.018 * h, 0.006 * h);
                    AppendBolt(r.Metal, cx + 0.055 * h, y0 + 0.020 * h, footFront, 0.018 * h, 0.006 * h);
                    r.Washers += 2;
                    AppendWeldBead(r.Metal, cx - legWidth * 0.62, cx + legWidth * 0.62, footTop,
                        0.012 * h, 0.009 * h, 6);
                    AppendWeldBead(r.Metal, cx - legWidth * 0.62, cx + legWidth * 0.62, topRailBottom + 0.006 * h,
                        legZ1 - 0.002 * h, 0.009 * h, 6);
                    r.WeldBeads += 2;
                }

                // Gusset plate and bolts at the top rail joint.
                if (level != WordLodLevel.Far)
                {
                    AppendBox(r.Paint, cx - 0.075 * h, cx + 0.075 * h, topRailBottom, topRailTop,
                        0.120 * h, 0.132 * h, ColorRGBA.White);
                    AppendBolt(r.Metal, cx - 0.040 * h, (topRailBottom + topRailTop) * 0.5, 0.132 * h,
                        0.011 * h, 0.014 * h);
                    AppendBolt(r.Metal, cx + 0.040 * h, (topRailBottom + topRailTop) * 0.5, 0.132 * h,
                        0.011 * h, 0.014 * h);
                    r.Bolts += 2;
                }
            }

            // Horizontal rails between the box edges.
            AppendBox(r.Metal, x0, x1, topRailBottom, topRailTop, legZ0, legZ1, ColorRGBA.White);
            AppendBox(r.Metal, x0, x1, bottomRailBottom, bottomRailTop, legZ0, legZ1, ColorRGBA.White);

            // One proper word board inside the frame, with real depth (back to front), a steel
            // border around all four edges and small fixing bolts. Outer posts stay visible
            // outside the board edges.
            var boardFront = RooftopBoardFrontZ * h;
            var borderFront = RooftopBoardBorderFrontZ * h;
            if (boardRight > boardLeft + 0.08 * h && boardTop > boardBottom + 0.08 * h)
            {
                AppendBox(r.Paint, boardLeft, boardRight, boardBottom, boardTop,
                    RooftopBoardBackZ * h, boardFront, ColorRGBA.White);
                r.Boards += 1;

                var border = Math.Max(0.014 * h, Math.Min(0.030 * h,
                    Math.Min((boardRight - boardLeft) * 0.14, (boardTop - boardBottom) * 0.12)));
                AppendBox(r.Metal, boardLeft, boardRight, boardTop - border, boardTop,
                    boardFront, borderFront, ColorRGBA.White);
                AppendBox(r.Metal, boardLeft, boardRight, boardBottom, boardBottom + border,
                    boardFront, borderFront, ColorRGBA.White);
                AppendBox(r.Metal, boardLeft, boardLeft + border, boardBottom + border, boardTop - border,
                    boardFront, borderFront, ColorRGBA.White);
                AppendBox(r.Metal, boardRight - border, boardRight, boardBottom + border, boardTop - border,
                    boardFront, borderFront, ColorRGBA.White);
                r.EdgeStrips += 4;

                // Thin worn steel edge strips inside the top and bottom of the border give the
                // board edge a little more depth without adding clutter.
                if (level != WordLodLevel.Far)
                {
                    var stripH = 0.008 * h;
                    AppendBox(r.Detail, boardLeft + border, boardRight - border,
                        boardTop - border - stripH, boardTop - border, boardFront + 0.002 * h,
                        boardFront + 0.012 * h, ColorRGBA.White);
                    AppendBox(r.Detail, boardLeft + border, boardRight - border,
                        boardBottom + border, boardBottom + border + stripH, boardFront + 0.002 * h,
                        boardFront + 0.012 * h, ColorRGBA.White);
                }

                // Small bolts at the four board corners, with hex washers at Close and Mid.
                var bInset = border * 0.5;
                var boltR = 0.013 * h;
                var boltP = 0.014 * h;
                double[] bx = { boardLeft + bInset, boardRight - bInset };
                double[] by = { boardBottom + bInset, boardTop - bInset };
                for (var iy = 0; iy < 2; iy++)
                {
                    for (var ix = 0; ix < 2; ix++)
                    {
                        AppendBolt(r.Metal, bx[ix], by[iy], borderFront, boltR, boltP);
                        r.Bolts++;
                        if (level != WordLodLevel.Far)
                        {
                            AppendBolt(r.Metal, bx[ix], by[iy], borderFront, boltR * 1.55, boltP * 0.32);
                            r.Washers++;
                        }
                    }
                }

                // A couple of extra small fixing bolts along the top and bottom border on a
                // wide board. Short words keep just the four corner bolts.
                var span = boardRight - boardLeft;
                var extras = span > 1.30 * h
                    ? Math.Min(4, Math.Max(1, (int)Math.Round(span / (0.72 * h)) - 1))
                    : 0;
                for (var i = 1; i <= extras; i++)
                {
                    var fx = boardLeft + span * i / (extras + 1);
                    AppendBolt(r.Metal, fx, boardTop - bInset, borderFront, 0.0105 * h, 0.012 * h);
                    AppendBolt(r.Metal, fx, boardBottom + bInset, borderFront, 0.0105 * h, 0.012 * h);
                    r.Bolts += 2;
                }

                // A small sign maker's plate tucked on the lower left of the board.
                if (level != WordLodLevel.Far)
                {
                    var tagL = boardLeft + border + 0.018 * h;
                    var tagR = Math.Min(boardRight - border - 0.018 * h, tagL + 0.170 * h);
                    var tagY = boardBottom - border * 0.20;
                    var tagH = Math.Min(0.048 * h, Math.Max(0.026 * h, boardBottom * 0.14 + 0.025 * h));
                    if (tagR > tagL + 0.08 * h)
                    {
                        AppendBox(r.Paint, tagL, tagR, tagY, tagY + tagH, boardFront,
                            boardFront + 0.012 * h, ColorRGBA.White);
                        AppendBolt(r.Metal, tagL + 0.026 * h, tagY + tagH * 0.5f, boardFront + 0.012 * h,
                            0.009 * h, 0.010 * h);
                        AppendBolt(r.Metal, tagR - 0.026 * h, tagY + tagH * 0.5f, boardFront + 0.012 * h,
                            0.009 * h, 0.010 * h);
                        r.Bolts += 2;
                    }
                }
            }

            // Cross-braces: an X across every lower bay, rusty steel square tube. They sit in
            // the open band below the board so they read clearly from the front. Two z layers
            // keep the two diagonals apart.
            var braceFrom = bottomRailTop + 0.004 * h;
            var braceTo = boardBottom - 0.004 * h;
            var bays = legCentres.Length - 1;
            if (braceTo > braceFrom + 0.02 * h)
            {
                for (var b = 0; b < bays; b++)
                {
                    var left = legCentres[b] + legWidth * 0.5;
                    var right = legCentres[b + 1] - legWidth * 0.5;
                    if (right <= left)
                    {
                        continue;
                    }

                    AppendBeam(r.Detail, new Point3D(left, braceFrom, braceZ0),
                        new Point3D(right, braceTo, braceZ0), 0.030 * h, 0.028 * h, ColorRGBA.White);
                    AppendBeam(r.Detail, new Point3D(left, braceTo, braceZ1),
                        new Point3D(right, braceFrom, braceZ1), 0.030 * h, 0.028 * h, ColorRGBA.White);
                    r.Braces += 2;
                }
            }

            // Soft wall shadow behind the frame.
            AppendShadowQuad(r.Shadow, x0, y0, x1, y1, 0.0008 * h, 0.16f);
        }

        // ------------------------------------------------------------------ style 2: industrial channel letters

        private static void BuildIndustrialGlyph(GlyphParts parts, List<List<PointD>> contours, double glyphWidth,
            double h, WordLodLevel level)
        {
            var zBack = IndustrialBackplateFrontZ * h;
            var zLip = IndustrialLipFrontZ * h;
            var zAcrylic = IndustrialAcrylicZ * h;
            var zTube = IndustrialTubeZ * h;

            if (level == WordLodLevel.Far)
            {
                // Far: deep returns and the tinted face, no small parts.
                var face = InsetContours(contours, 0.050 * h);
                AppendGlyphReturns(parts.Paint, contours, zLip, zBack, ColorRGBA.White);
                AppendGlyphFront(parts.Lit, face, zLip, ColorRGBA.White);
                return;
            }

            var lip = InsetContours(contours, 0.040 * h);
            var tubePath = InsetContours(contours, 0.066 * h);

            // Deep painted steel returns from the backplate to the front lip.
            AppendGlyphReturns(parts.Paint, contours, 0.285 * h, zBack, ColorRGBA.White);

            // Steel trim lip: outer wall, front ring and the inner rebate wall.
            AppendGlyphReturns(parts.Metal, contours, zLip, 0.285 * h, ColorRGBA.White);
            AppendRing(parts.Metal, contours, lip, zLip, ColorRGBA.White);
            AppendGlyphReturnsReverse(parts.Metal, lip, zLip, zAcrylic - 0.001 * h, ColorRGBA.White);

            // Dark ribbed acrylic face set back inside the channel.
            AppendGlyphFront(parts.Detail, lip, zAcrylic, ColorRGBA.White);

            // Neon tube bent along the glyph, inside the channel in front of the acrylic.
            var sides = level == WordLodLevel.Close ? 4 : 3;
            var radius = 0.016 * h;
            var tube = FontMeshBuilder.BuildNeon(tubePath, radius, sides, ColorRGBA.White, false, 1);
            SimpleMesh glass;
            SimpleMesh gas;
            int glassCount;
            int gasCount;
            NeonSignLook.SplitParts(tube, out glass, out gas, out glassCount, out gasCount);
            if (gas.Positions.Count > 0)
            {
                // BuildNeon winds its tubes against its own normals; flip them so the lit
                // tube faces out like every other part of the sign.
                FlipWinding(gas);
                FontMeshBuilder.Append(parts.Lit, gas, 0.0, 0.0, zTube, 1.0);
            }

            // Two small electrode clips at the bottom of the tube on the close level.
            if (level == WordLodLevel.Close)
            {
                AppendBox(parts.Metal, glyphWidth * 0.5 - 0.030 * h, glyphWidth * 0.5 + 0.030 * h,
                    -0.030 * h, 0.010 * h, zTube - 0.020 * h, zTube + 0.020 * h, ColorRGBA.White);
            }

            // 1.158.0: tube sockets. Three round standoff cans behind the inner tube keep it
            // off the acrylic: bottom, top and right side of the tube path (Close and Mid).
            if (level != WordLodLevel.Far && tubePath.Count > 0)
            {
                double midY = 0.0;
                var pts = 0;
                for (var c = 0; c < tubePath.Count; c++)
                {
                    for (var p = 0; p < tubePath[c].Count; p++)
                    {
                        midY += tubePath[c][p].Y;
                        pts++;
                    }
                }

                midY = pts > 0 ? midY / pts : 0.0;
                var anchors = new[]
                {
                    new PointD(glyphWidth * 0.50, parts.YMin + (parts.YMax - parts.YMin) * 0.16),
                    new PointD(glyphWidth * 0.50, parts.YMax - (parts.YMax - parts.YMin) * 0.16),
                    new PointD(glyphWidth * 0.80, midY)
                };
                for (var a = 0; a < anchors.Length; a++)
                {
                    PointD best;
                    if (!NearestContourPoint(tubePath, anchors[a].X, anchors[a].Y, glyphWidth, parts.YMin - 0.06 * h, parts.YMax + 0.06 * h, out best))
                    {
                        continue;
                    }

                    AppendTubeSocket(parts.Metal, best.X, best.Y, zAcrylic + 0.001 * h, zTube - 0.012 * h,
                        0.022 * h, level == WordLodLevel.Close ? 6 : 5);
                    parts.Sockets++;
                }
            }

            // 1.158.0: rivets where the trim lip meets the returns (Close only).
            if (level == WordLodLevel.Close)
            {
                AppendBolt(parts.Metal, 0.032 * h, parts.YMin + 0.045 * h, zLip, 0.010 * h, 0.010 * h);
                AppendBolt(parts.Metal, glyphWidth - 0.032 * h, parts.YMin + 0.045 * h, zLip, 0.010 * h, 0.010 * h);
                parts.Rivets += 2;
            }
        }

        private static void BuildIndustrialFrame(SignBuildResult r, double x0, double x1, double y0, double y1,
            double h, WordLodLevel level)
        {
            var backZ0 = IndustrialBackplateBackZ * h;
            var backZ1 = IndustrialBackplateFrontZ * h;

            // Painted steel backplate behind the letters. It starts above the raceway.
            AppendBox(r.Paint, x0 + 0.012 * h, x1 - 0.012 * h, y0 + 0.070 * h, y1 - 0.018 * h,
                backZ0, backZ1, ColorRGBA.White);

            // Wall raceway under the backplate: a steel box on the wall with four cover screws.
            var raceL = x0 + 0.060 * h;
            var raceR = x1 - 0.060 * h;
            if (raceR > raceL + 0.10 * h)
            {
                var raceY0 = y0 + 0.012 * h;
                var raceY1 = y0 + 0.068 * h;
                AppendBox(r.Metal, raceL, raceR, raceY0, raceY1, 0.010 * h, 0.0645 * h, ColorRGBA.White);
                if (level == WordLodLevel.Close)
                {
                    var n = Math.Max(2, (int)Math.Round((raceR - raceL) / (0.60 * h)));
                    for (var i = 0; i < n; i++)
                    {
                        var t = n == 1 ? 0.5 : (double)i / (n - 1);
                        var sx = raceL + 0.070 * h + (raceR - raceL - 0.140 * h) * t;
                        AppendBolt(r.Metal, sx, y0 + 0.038 * h, 0.0645 * h, 0.011 * h, 0.011 * h);
                    }
                }
            }

            // Standoff mounts from the wall to the backplate, with round wall flanges.
            var standoffs = 4;
            for (var i = 0; i < standoffs; i++)
            {
                var t = (i + 0.5) / standoffs;
                var sx = x0 + (x1 - x0) * t;
                var sy = y0 + 0.150 * h;
                AppendCylinder(r.Metal, new Point3D(sx, sy, 0.0), new Point3D(sx, sy, backZ0 + 0.002 * h),
                    0.026 * h, level == WordLodLevel.Far ? 5 : 8, ColorRGBA.White, false, false);
                AppendCylinder(r.Metal, new Point3D(sx, sy, 0.0), new Point3D(sx, sy, 0.010 * h),
                    0.055 * h, level == WordLodLevel.Far ? 6 : 10, ColorRGBA.White, false, true);
                r.Bolts++;
            }

            // Backplate corner bolts.
            if (level != WordLodLevel.Far)
            {
                var inset = 0.040 * h;
                AppendBolt(r.Metal, x0 + inset, y1 - inset, backZ1, 0.014 * h, 0.014 * h);
                AppendBolt(r.Metal, x1 - inset, y1 - inset, backZ1, 0.014 * h, 0.014 * h);
                AppendBolt(r.Metal, x0 + inset, y0 + 0.105 * h, backZ1, 0.014 * h, 0.014 * h);
                AppendBolt(r.Metal, x1 - inset, y0 + 0.105 * h, backZ1, 0.014 * h, 0.014 * h);
                r.Bolts += 4;

                // 1.158.0: a row of small rivets along the top and bottom edges of the
                // backplate (Close and Mid; Far keeps the plain edge).
                var step = level == WordLodLevel.Close ? 0.62 * h : 1.00 * h;
                var span = (x1 - x0) - 0.240 * h;
                var count = Math.Max(2, (int)Math.Floor(span / step) + 1);
                for (var i = 0; i < count; i++)
                {
                    var t = count == 1 ? 0.5 : (double)i / (count - 1);
                    var rx = x0 + 0.120 * h + span * t;
                    AppendBolt(r.Metal, rx, y1 - 0.028 * h, backZ1, 0.0085 * h, 0.009 * h);
                    AppendBolt(r.Metal, rx, y0 + 0.094 * h, backZ1, 0.0085 * h, 0.009 * h);
                    r.Rivets += 2;
                }

                // 1.161.1: steel edge trims along the top and bottom of the backplate, and
                // small side mounting brackets with a fixing bolt. Subtle, static detail at
                // Close and Mid only; Far stays unchanged.
                if (level == WordLodLevel.Close)
                {
                    AppendBox(r.Metal, x0 + 0.070 * h, x1 - 0.070 * h, y1 - 0.040 * h, y1 - 0.027 * h,
                        backZ1, backZ1 + 0.008 * h, ColorRGBA.White);
                    AppendBox(r.Metal, x0 + 0.070 * h, x1 - 0.070 * h, y0 + 0.078 * h, y0 + 0.091 * h,
                        backZ1, backZ1 + 0.008 * h, ColorRGBA.White);
                    r.EdgeStrips += 2;
                    double[] brackets = { x0 + 0.042 * h, x1 - 0.042 * h };
                    for (var i = 0; i < brackets.Length; i++)
                    {
                        var bx = brackets[i];
                        AppendBox(r.Metal, bx - 0.020 * h, bx + 0.020 * h, y0 + 0.140 * h, y0 + 0.236 * h,
                            backZ1, backZ1 + 0.010 * h, ColorRGBA.White);
                        AppendBolt(r.Metal, bx, y0 + 0.188 * h, backZ1 + 0.010 * h, 0.009 * h, 0.010 * h);
                        r.Bolts++;
                    }
                }
            }

            AppendShadowQuad(r.Shadow, x0, y0, x1, y1, 0.0008 * h, 0.14f);
        }

        // ------------------------------------------------------------------ style 3: vintage bulb marquee

        private static void BuildMarqueeGlyph(GlyphParts parts, List<List<PointD>> contours, double glyphWidth,
            double h, WordLodLevel level)
        {
            var zFace = MarqueeBoardFrontZ * h;
            var zBack = MarqueeCanFrontZ * h;

            // Raised painted letter board with chipped enamel paint on the can face.
            AppendGlyphReturns(parts.Paint, contours, zFace, zBack, ColorRGBA.White);
            AppendGlyphFront(parts.Paint, contours, zFace, ColorRGBA.White);

            // Rows of bulbs inside the letter outline, on a regular grid.
            var spacing = 0.092 * h;
            var radius = MarqueeGlyphBulbRadius * h;
            // 1.160.0: the margin stays at the old 0.038 h so the bulb grid, the bulb count and
            // the triangle count do not change; only the bulb size grows.
            var margin = 0.038 * h;
            var sides = level == WordLodLevel.Close ? 5 : 4;
            var rings = level == WordLodLevel.Close ? 2 : 1;
            var withSocket = level != WordLodLevel.Far;

            var cols = (int)Math.Floor(glyphWidth / spacing);
            var minY = parts.YMin;
            var maxY = parts.YMax;
            var rows = (int)Math.Floor((maxY - minY) / spacing);
            var startX = (glyphWidth - cols * spacing) * 0.5 + spacing * 0.5;
            var startY = minY + ((maxY - minY) - rows * spacing) * 0.5 + spacing * 0.5;
            for (var ci = 0; ci < cols; ci++)
            {
                var bx = startX + ci * spacing;
                for (var ri = 0; ri < rows; ri++)
                {
                    var by = startY + ri * spacing;
                    if (!PointInContours(contours, bx, by))
                    {
                        continue;
                    }

                    if (DistanceToContours(contours, bx, by) < margin)
                    {
                        continue;
                    }

                    var withCup = level == WordLodLevel.Close;
                    AppendBulb(parts.Lit, withSocket ? parts.Metal : null, new Point3D(bx, by, zFace), radius,
                        sides, rings, ColorRGBA.White, withSocket, zFace, 0.016 * h, withCup);
                    parts.Bulbs++;
                    if (withCup)
                    {
                        parts.Sockets++;
                    }
                }
            }
        }

        private static void BuildMarqueeCan(SignBuildResult r, double x0, double x1, double y0, double y1,
            double h, WordLodLevel level)
        {
            var w = x1 - x0;
            // Painted metal can, set 12 mm off the wall line, with a steel rim around the face.
            AppendBox(r.Paint, x0 + 0.010 * h, x1 - 0.010 * h, y0 + 0.010 * h, y1 - 0.010 * h,
                0.020 * h, MarqueeCanFrontZ * h, ColorRGBA.White);
            var rim = 0.055 * h;
            var rimZ0 = 0.012 * h;
            var rimZ1 = MarqueeRimFrontZ * h;
            AppendBox(r.Metal, x0, x1, y1 - rim, y1, rimZ0, rimZ1, ColorRGBA.White);
            AppendBox(r.Metal, x0, x1, y0, y0 + rim, rimZ0, rimZ1, ColorRGBA.White);
            AppendBox(r.Metal, x0, x0 + rim, y0 + rim, y1 - rim, rimZ0, rimZ1, ColorRGBA.White);
            AppendBox(r.Metal, x1 - rim, x1, y0 + rim, y1 - rim, rimZ0, rimZ1, ColorRGBA.White);

            // Corner rivets on the rim (close level only).
            if (level == WordLodLevel.Close)
            {
                var s = 0.026 * h;
                AppendBolt(r.Metal, x0 + s, y0 + s, rimZ1, 0.012 * h, 0.010 * h);
                AppendBolt(r.Metal, x1 - s, y0 + s, rimZ1, 0.012 * h, 0.010 * h);
                AppendBolt(r.Metal, x0 + s, y1 - s, rimZ1, 0.012 * h, 0.010 * h);
                AppendBolt(r.Metal, x1 - s, y1 - s, rimZ1, 0.012 * h, 0.010 * h);
                r.Rivets += 4;

                // 1.158.0: chipped paint edge ribbon. Thin bare rusty steel strips run along
                // the inner edge of the top and bottom rim, where the paint has worn off.
                var stripH = 0.012 * h;
                var stripZ0 = MarqueeCanFrontZ * h;
                var stripZ1 = stripZ0 + 0.004 * h;
                AppendBox(r.Detail, x0 + rim, x1 - rim, y1 - rim - stripH, y1 - rim, stripZ0, stripZ1,
                    ColorRGBA.White);
                AppendBox(r.Detail, x0 + rim, x1 - rim, y0 + rim, y0 + rim + stripH, stripZ0, stripZ1,
                    ColorRGBA.White);
                r.EdgeStrips += 2;

                // 1.158.0: rim screws along the top and bottom steel rim.
                var screwStep = 0.34 * h;
                var screwSpan = w - 0.260 * h;
                var screws = Math.Max(2, (int)Math.Floor(screwSpan / screwStep) + 1);
                for (var i = 0; i < screws; i++)
                {
                    var t = screws == 1 ? 0.5 : (double)i / (screws - 1);
                    var sx = x0 + 0.130 * h + screwSpan * t;
                    AppendBolt(r.Metal, sx, y1 - rim * 0.5, rimZ1, 0.010 * h, 0.010 * h);
                    AppendBolt(r.Metal, sx, y0 + rim * 0.5, rimZ1, 0.010 * h, 0.010 * h);
                    r.Screws += 2;
                }
            }

            // Border bulbs: one row along the top rim and one along the bottom rim.
            var step = 0.150 * h;
            var bulbRadius = MarqueeBorderBulbRadius * h;
            var sides = level == WordLodLevel.Close ? 5 : 4;
            var rings = level == WordLodLevel.Close ? 2 : 1;
            var withSocket = level != WordLodLevel.Far;
            var inner = 0.085 * h;
            var span = w - inner * 2.0;
            // Long lines keep the same bulb size but do not add bulbs forever: the step opens
            // up so a long marquee stays inside the small sign budget.
            var count = span > 0.0
                ? Math.Max(2, Math.Min(22, (int)Math.Round(span / step) + 1))
                : 2;
            for (var i = 0; i < count; i++)
            {
                var t = count == 1 ? 0.5 : (double)i / (count - 1);
                var bx = x0 + inner + span * t;
                if (span <= 0.0)
                {
                    bx = x0 + (i == 0 ? 0.10 * h : w - 0.10 * h);
                }

                var withCup = level == WordLodLevel.Close;
                // 1.160.0: the bulb centre sits a little further in (rim * 1.02, was rim * 0.90) so
                // the bigger base cup stays inside the rim and the sign box.
                AppendBulb(r.Lit, withSocket ? r.Metal : null,
                    new Point3D(bx, y0 + rim * 1.02, rimZ1), bulbRadius, sides, rings, ColorRGBA.White,
                    withSocket, rimZ1, 0.018 * h, withCup);
                AppendBulb(r.Lit, withSocket ? r.Metal : null,
                    new Point3D(bx, y1 - rim * 1.02, rimZ1), bulbRadius, sides, rings, ColorRGBA.White,
                    withSocket, rimZ1, 0.018 * h, withCup);
                r.Bulbs += 2;
                if (withCup)
                {
                    r.Sockets += 2;
                }
            }

            AppendShadowQuad(r.Shadow, x0, y0, x1, y1, 0.0008 * h, 0.18f);
        }

        // ------------------------------------------------------------------ style 4: neon tube on a wall bracket

        private static void BuildBracketGlyph(GlyphParts parts, List<List<PointD>> contours, double glyphWidth,
            double h, WordLodLevel level)
        {
            var radius = 0.040 * h;
            var sides = level == WordLodLevel.Close ? 5 : (level == WordLodLevel.Mid ? 4 : 3);
            var tubeZ = BracketTubeZ * h;
            // Mitred tube bends: one ring per outline point, every ring keeps the same frame,
            // so every triangle faces out and the cost stays low on the long glass runs.
            var tube = FontMeshBuilder.BuildNeon(contours, radius, sides, ColorRGBA.White, false, 1);
            SimpleMesh glass;
            SimpleMesh gas;
            int glassCount;
            int gasCount;
            NeonSignLook.SplitParts(tube, out glass, out gas, out glassCount, out gasCount);
            FlipWinding(gas);
            FlipWinding(glass);
            FontMeshBuilder.Append(parts.Lit, gas, 0.0, 0.0, tubeZ, 1.0);
            FontMeshBuilder.Append(parts.Glass, glass, 0.0, 0.0, tubeZ, 1.0);

            // Soft halo: two grown silhouette discs on close, one on the other levels. It is
            // clamped to the glyph's own cell so the glow never spills outside the sign box.
            var silhouette = NeonSignLook.BuildSilhouette(contours);
            var layers = level == WordLodLevel.Close ? 2 : 1;
            var haloZ = tubeZ + radius + 0.0012 * h;
            for (var layer = 0; layer < layers; layer++)
            {
                var grow = 1.08 + layer * 0.10;
                var alpha = (float)(0.24 / (layer + 1));
                AppendGrownSilhouette(parts.Halo, silhouette, 0.0, 0.0, haloZ, 1.0, grow,
                    new ColorRGBA(1f, 1f, 1f, alpha), 0.0, glyphWidth);
            }

            // Electrode end caps at the start of every tube path.
            if (level != WordLodLevel.Far)
            {
                var capRadius = radius * 1.32;
                for (var c = 0; c < contours.Count; c++)
                {
                    var contour = contours[c];
                    if (contour == null || contour.Count < 3)
                    {
                        continue;
                    }

                    var ex = contour[0].X;
                    var ey = contour[0].Y;
                    // Keep the cap inside the glyph cell and the sign box.
                    if (ex < 0.0 || ex > glyphWidth)
                    {
                        continue;
                    }

                    AppendCylinder(parts.Metal, new Point3D(ex, ey, tubeZ - radius * 1.1),
                        new Point3D(ex, ey, tubeZ + radius * 1.3), capRadius, 7, ColorRGBA.White, true, true);

                    // 1.158.0: thick glass collar at each tube end (Close only). It shows the
                    // glass wall thickness around the end cap.
                    if (level == WordLodLevel.Close)
                    {
                        AppendCylinder(parts.Glass, new Point3D(ex, ey, tubeZ - radius * 0.62),
                            new Point3D(ex, ey, tubeZ + radius * 0.62), capRadius * 0.92, 7, ColorRGBA.White,
                            false, true);
                        parts.GlassCollars++;
                    }
                }
            }

            // 1.161.1: small steel standoff sockets behind each tube so the glass no longer
            // looks like it floats unsupported. One at Mid, two at Close; Far stays plain.
            if (level != WordLodLevel.Far)
            {
                var socketBack = 0.030 * h;
                var socketFront = Math.Max(socketBack + 0.010 * h, tubeZ - radius * 0.82);
                var socketSides = level == WordLodLevel.Close ? 6 : 5;
                PointD anchor;
                if (NearestContourPoint(contours, glyphWidth * 0.5, parts.YMin + 0.055 * h,
                        glyphWidth, parts.YMin - 0.02 * h, parts.YMax, out anchor))
                {
                    AppendTubeSocket(parts.Metal, anchor.X, anchor.Y, socketBack, socketFront,
                        0.023 * h, socketSides);
                    parts.Sockets++;
                }

                if (level == WordLodLevel.Close &&
                    NearestContourPoint(contours, glyphWidth * 0.5, parts.YMax - 0.055 * h,
                        glyphWidth, parts.YMin - 0.02 * h, parts.YMax, out anchor))
                {
                    AppendTubeSocket(parts.Metal, anchor.X, anchor.Y, socketBack, socketFront,
                        0.023 * h, socketSides);
                    parts.Sockets++;
                }
            }
        }


        // ------------------------------------------------------------------ style 5: painted letter

        /// <summary>
        /// 1.159.0 Painted, 1.161.0 outward rim: one thick extruded metal letter, like the
        /// user's Blender reference. The painted shell (WornBlue chipped blue paint) is the
        /// glyph contour offset OUTWARD by PaintedRimOffsetShare, with a small chamfer, a flat
        /// raised rim and the inner rim wall. The clean off-white plastic face is the ORIGINAL
        /// glyph contour, recessed below the rim, in the Lit mesh so colour and emphasis tint
        /// it. Proportions are shares of the letter height: depth 0.18, shell offset 0.045,
        /// face recess 0.054, chamfer 0.014.
        /// </summary>
        private static void BuildPaintedGlyph(GlyphParts parts, List<List<PointD>> contours, double glyphWidth,
            double h, WordLodLevel level, double advance)
        {
            var lh = h * PaintedLetterShare;
            var zBack = PaintedBackZ * lh;
            var zWallTop = PaintedWallTopZ * lh;
            var zRim = PaintedRimZ * lh;
            var zFace = PaintedFaceZ * lh;
            var offset = PaintedRimOffsetShare * lh;
            var chamfer = PaintedChamferInset * lh;
            // Keep the rim inside the letter's own advance cell on the sides. Small
            // punctuation has narrow side margins and sharp corners grow further than the
            // offset itself, so shrink the offset until the real shell fits the cell.
            var leftRoom = parts.LeftInCell;
            var rightRoom = advance - parts.LeftInCell - glyphWidth;
            var shell = OffsetContoursOutward(contours, offset);
            for (var attempt = 0; attempt < 4 && shell != null && shell.Count == contours.Count &&
                                offset > 1e-9; attempt++)
            {
                var loX = double.MaxValue;
                var hiX = double.MinValue;
                for (var c = 0; c < shell.Count; c++)
                {
                    var contour = shell[c];
                    if (contour == null)
                    {
                        continue;
                    }

                    for (var i = 0; i < contour.Count; i++)
                    {
                        if (contour[i].X < loX) loX = contour[i].X;
                        if (contour[i].X > hiX) hiX = contour[i].X;
                    }
                }

                if (loX >= -leftRoom - 1e-9 && hiX <= glyphWidth + rightRoom + 1e-9)
                {
                    break;
                }

                var scale = 1.0;
                if (loX < -leftRoom)
                {
                    scale = Math.Min(scale, leftRoom / Math.Max(1e-12, -loX));
                }

                if (hiX > glyphWidth + rightRoom)
                {
                    scale = Math.Min(scale, rightRoom / Math.Max(1e-12, hiX - glyphWidth));
                }

                offset *= Math.Max(0.0, Math.Min(1.0, scale * 0.96));
                shell = OffsetContoursOutward(contours, offset);
            }

            // 1.161.0: the painted shell is the glyph grown outward and the plastic face is the
            // original glyph, the same way the reference model offsets the curve, extrudes the
            // offset shape to the full height and extrudes the original letter a little less.
            // The rim keeps its full width on every letter: ascenders and descenders sit past
            // the word box (the letters are centred in it), as they do in the outline styles.
            if (shell == null || shell.Count != contours.Count)
            {
                return;
            }

            // 1.161.16: WornBlue was drawn for the reference S. Fit one texture tile to
            // each actual glyph shell instead of one world-scale sheet shared by all letters.
            var uv = PaintedUvMap.For(shell, zBack, zRim);

            // Closed back face of the extrusion, on the wall side, facing the wall.
            AppendGlyphBack(parts.Paint, shell, zBack, ColorRGBA.White, uv);

            if (level == WordLodLevel.Far)
            {
                // Far: outer wall, flat rim ring and the plastic face at rim height. Still a
                // closed solid, with the coarsest outline the budget allows.
                AppendGlyphReturns(parts.Paint, shell, zRim, zBack, ColorRGBA.White, uv);
                AppendZipperRing(parts.Paint, shell, contours, zRim, ColorRGBA.White, uv);
                AppendGlyphFront(parts.Lit, contours, zRim, ColorRGBA.White);
                StripDegenerate(parts.Paint);
                StripDegenerate(parts.Lit);
                return;
            }

            List<List<PointD>> rimOuter;
            if (level == WordLodLevel.Mid)
            {
                // Mid: no chamfer; one outer wall run from the back to rim height.
                AppendGlyphReturns(parts.Paint, shell, zRim, zBack, ColorRGBA.White, uv);
                rimOuter = shell;
            }
            else
            {
                // Close: outer wall to the chamfer start, then a small inward-and-up chamfer
                // from the shell edge up to the raised rim.
                AppendGlyphReturns(parts.Paint, shell, zWallTop, zBack, ColorRGBA.White, uv);
                List<List<PointD>> bevel = null;
                var tryChamfer = chamfer;
                for (var attempt = 0; attempt < 5; attempt++)
                {
                    var candidate = RawInsetContours(shell, tryChamfer);
                    if (candidate != null && candidate.Count == shell.Count && IsValidOffset(shell, candidate, false))
                    {
                        bevel = candidate;
                        break;
                    }

                    tryChamfer *= 0.6;
                }

                rimOuter = bevel != null ? bevel : shell;
                if (bevel != null)
                {
                    AppendInsetBevel(parts.Paint, shell, bevel, zWallTop, zRim, ColorRGBA.White, uv);
                }
            }

            // Flat painted rim from the shell edge inward to the original letter, then the
            // inner rim wall that drops down to the plastic face.
            AppendZipperRing(parts.Paint, rimOuter, contours, zRim, ColorRGBA.White, uv);
            AppendGlyphReturnsReverse(parts.Paint, contours, zRim, zFace, ColorRGBA.White, uv);

            // Smooth off-white plastic face: the original letter outline, recessed below the rim.
            AppendGlyphFront(parts.Lit, contours, zFace, ColorRGBA.White);
            StripDegenerate(parts.Paint);
            StripDegenerate(parts.Lit);
        }

        /// <summary>Drop zero-area triangles that a tight inset corner can collapse into.</summary>
        private static void StripDegenerate(SimpleMesh mesh)
        {
            if (mesh == null || mesh.Triangles.Count == 0)
            {
                return;
            }

            var kept = new List<int>(mesh.Triangles.Count);
            var pos = mesh.Positions;
            for (var i = 0; i + 2 < mesh.Triangles.Count; i += 3)
            {
                var ia = mesh.Triangles[i];
                var ib = mesh.Triangles[i + 1];
                var ic = mesh.Triangles[i + 2];
                if (ia < 0 || ib < 0 || ic < 0 || ia >= pos.Count || ib >= pos.Count || ic >= pos.Count)
                {
                    continue;
                }

                var a = pos[ia];
                var b = pos[ib];
                var c = pos[ic];
                var ux = b.X - a.X;
                var uy = b.Y - a.Y;
                var uz = b.Z - a.Z;
                var vx = c.X - a.X;
                var vy = c.Y - a.Y;
                var vz = c.Z - a.Z;
                var nx = uy * vz - uz * vy;
                var ny = uz * vx - ux * vz;
                var nz = ux * vy - uy * vx;
                if (nx * nx + ny * ny + nz * nz < 4e-24)
                {
                    continue;
                }

                kept.Add(ia);
                kept.Add(ib);
                kept.Add(ic);
            }

            mesh.Triangles.Clear();
            mesh.Triangles.AddRange(kept);
        }

        /// <summary>
        /// 1.161.1 Painted chamfer: explicit arc-length and slope texture coordinates so the
        /// chipped blue paint keeps the same world texel density on the bevel as on the face
        /// and walls. The old projected AddQuad mapping could change scale on tall or wide
        /// letters; U follows the outer contour arc and V follows the real 3D bevel width.
        /// </summary>
        private static void AppendInsetBevel(SimpleMesh mesh, List<List<PointD>> outer, List<List<PointD>> inner,
            double zOuter, double zInner, ColorRGBA colour, PaintedUvMap uv = null)
        {
            var s = OuterSign(outer);
            var dz = zInner - zOuter;
            for (var c = 0; c < outer.Count && c < inner.Count; c++)
            {
                var o = outer[c];
                var n = inner[c];
                if (o == null || n == null || o.Count != n.Count || o.Count < 3)
                {
                    continue;
                }

                var count = o.Count;
                var arc = 0.0;
                var fractions = uv != null ? ArcFractions(o) : null;
                for (var i = 0; i < count; i++)
                {
                    var next = (i + 1) % count;
                    var ox = o[next].X - o[i].X;
                    var oy = o[next].Y - o[i].Y;
                    var len = Math.Sqrt(ox * ox + oy * oy);
                    if (len < 1e-12)
                    {
                        continue;
                    }

                    double u0;
                    double u1;
                    double v0;
                    double vA;
                    double vB;
                    if (uv != null)
                    {
                        u0 = fractions[i];
                        u1 = next == 0 ? 1.0 : fractions[next];
                        v0 = uv.Depth(zOuter);
                        vA = uv.Depth(zInner);
                        vB = vA;
                    }
                    else
                    {
                        u0 = arc / Tile;
                        u1 = (arc + len) / Tile;
                        var slopeA = Math.Sqrt((n[i].X - o[i].X) * (n[i].X - o[i].X) +
                                               (n[i].Y - o[i].Y) * (n[i].Y - o[i].Y) + dz * dz);
                        var slopeB = Math.Sqrt((n[next].X - o[next].X) * (n[next].X - o[next].X) +
                                               (n[next].Y - o[next].Y) * (n[next].Y - o[next].Y) + dz * dz);
                        v0 = zOuter / Tile;
                        vA = (zOuter + slopeA) / Tile;
                        vB = (zOuter + slopeB) / Tile;
                    }

                    var a = new Point3D(o[i].X, o[i].Y, zOuter);
                    var b = new Point3D(o[next].X, o[next].Y, zOuter);
                    var cc = new Point3D(n[next].X, n[next].Y, zInner);
                    var d = new Point3D(n[i].X, n[i].Y, zInner);
                    var ua = new PointD(u0, v0);
                    var ub = new PointD(u1, v0);
                    var uc = new PointD(u1, vB);
                    var ud = new PointD(u0, vA);
                    if (s > 0)
                    {
                        AddUvQuad(mesh, a, b, cc, d, ua, ub, uc, ud, colour);
                    }
                    else
                    {
                        AddUvQuad(mesh, a, d, cc, b, ua, ud, uc, ub, colour);
                    }

                    arc += len;
                }
            }
        }

        /// <summary>One textured quad with its normal from the vertex winding and explicit UVs.</summary>
        private static void AddUvQuad(SimpleMesh mesh, Point3D a, Point3D b, Point3D c, Point3D d,
            PointD ua, PointD ub, PointD uc, PointD ud, ColorRGBA colour)
        {
            var nx = (b.Y - a.Y) * (c.Z - a.Z) - (b.Z - a.Z) * (c.Y - a.Y);
            var ny = (b.Z - a.Z) * (c.X - a.X) - (b.X - a.X) * (c.Z - a.Z);
            var nz = (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);
            var len = Math.Sqrt(nx * nx + ny * ny + nz * nz);
            if (len < 1e-12)
            {
                return;
            }

            var normal = new Point3D(nx / len, ny / len, nz / len);
            var start = mesh.Positions.Count;
            mesh.Add(a, normal, ua, colour);
            mesh.Add(b, normal, ub, colour);
            mesh.Add(c, normal, uc, colour);
            mesh.Add(d, normal, ud, colour);
            mesh.AddTriangle(start, start + 1, start + 2);
            mesh.AddTriangle(start, start + 2, start + 3);
        }

        /// <summary>Flat closed face that faces the wall (normal -Z), the back of the extrusion.</summary>
        private static void AppendGlyphBack(SimpleMesh mesh, List<List<PointD>> contours, double z, ColorRGBA colour,
            PaintedUvMap uv = null)
        {
            if (contours == null || contours.Count == 0)
            {
                return;
            }

            var tris = OutlineTriangulator.TriangulateGlyph(contours);
            var normal = new Point3D(0, 0, -1);
            for (var p = 0; p < tris.Count; p++)
            {
                var poly = tris[p];
                var baseIndex = mesh.Positions.Count;
                for (var v = 0; v < poly.Vertices.Count; v++)
                {
                    var point = poly.Vertices[v];
                    var tex = uv != null
                        ? uv.Planar(point.X, point.Y)
                        : new PointD(point.X / Tile, point.Y / Tile);
                    mesh.Add(new Point3D(point.X, point.Y, z), normal, tex, colour);
                }

                for (var t = 0; t + 2 < poly.Triangles.Count; t += 3)
                {
                    var i0 = poly.Triangles[t];
                    var i1 = poly.Triangles[t + 1];
                    var i2 = poly.Triangles[t + 2];
                    var pa = poly.Vertices[i0];
                    var pb = poly.Vertices[i1];
                    var pc = poly.Vertices[i2];
                    var crossZ = (pb.X - pa.X) * (pc.Y - pa.Y) - (pb.Y - pa.Y) * (pc.X - pa.X);
                    if (crossZ > 0.0)
                    {
                        var swap = i1;
                        i1 = i2;
                        i2 = swap;
                    }

                    mesh.AddTriangle(baseIndex + i0, baseIndex + i1, baseIndex + i2);
                }
            }
        }

        private static void BuildBracketHardware(SignBuildResult r, double x0, double x1, double y0, double y1,
            double h, WordLodLevel level)
        {
            var w = x1 - x0;
            var armY0 = y0 + 0.025 * h;
            var armY1 = armY0 + 0.050 * h;
            var armZ0 = BracketArmBackZ * h;
            var armZ1 = BracketArmFrontZ * h;
            var braceInset = 0.040 * h;

            // Horizontal steel arm under the tubes, spanning the whole box.
            AppendBox(r.Metal, x0, x1, armY0, armY1, armZ0, armZ1, ColorRGBA.White);

            // Two wall brackets: wall plate, standoff post, four wall bolts.
            var brackets = new[] { x0 + braceInset + 0.13 * h, x1 - braceInset - 0.13 * h };
            for (var i = 0; i < brackets.Length; i++)
            {
                var bx = brackets[i];
                var plateW = 0.200 * h;
                AppendBox(r.Metal, bx - plateW * 0.5, bx + plateW * 0.5, y0 + 0.012 * h, y0 + 0.210 * h,
                    0.0, 0.022 * h, ColorRGBA.White);
                AppendBox(r.Metal, bx - 0.026 * h, bx + 0.026 * h, armY0 + 0.004 * h, armY1 - 0.004 * h,
                    0.022 * h, armZ0 + 0.004 * h, ColorRGBA.White);
                AppendBolt(r.Metal, bx - 0.065 * h, y0 + 0.048 * h, 0.022 * h, 0.015 * h, 0.016 * h);
                AppendBolt(r.Metal, bx + 0.065 * h, y0 + 0.048 * h, 0.022 * h, 0.015 * h, 0.016 * h);
                AppendBolt(r.Metal, bx - 0.065 * h, y0 + 0.174 * h, 0.022 * h, 0.015 * h, 0.016 * h);
                AppendBolt(r.Metal, bx + 0.065 * h, y0 + 0.174 * h, 0.022 * h, 0.015 * h, 0.016 * h);
                r.Bolts += 4;

                // 1.158.0: two extra crew screws on each wall plate, and a raised weld bead
                // where the arm meets the wall plate (Close and Mid only).
                if (level != WordLodLevel.Far)
                {
                    AppendBolt(r.Metal, bx, y0 + 0.111 * h, 0.022 * h, 0.011 * h, 0.012 * h);
                    AppendBolt(r.Metal, bx - 0.130 * h, y0 + 0.111 * h, 0.022 * h, 0.009 * h, 0.010 * h);
                    AppendBolt(r.Metal, bx + 0.130 * h, y0 + 0.111 * h, 0.022 * h, 0.009 * h, 0.010 * h);
                    r.Rivets += 3;
                    AppendWeldBead(r.Metal, bx - 0.052 * h, bx + 0.052 * h, armY1 - 0.002 * h,
                        armZ0 + 0.001 * h, 0.007 * h, 6);
                    r.WeldBeads++;
                }
            }

            // Tube clips along the arm: small steel saddles on top of the arm.
            var clipCount = Math.Max(2, (int)Math.Round(w / (0.42 * h)));
            for (var i = 0; i < clipCount; i++)
            {
                var t = (i + 0.5) / clipCount;
                var cx = x0 + braceInset + (w - braceInset * 2.0) * t;
                AppendBox(r.Metal, cx - 0.030 * h, cx + 0.030 * h, armY0 - 0.012 * h, armY1 + 0.030 * h,
                    armZ0 - 0.004 * h, armZ1 + 0.010 * h, ColorRGBA.White);
            }

            // Transformer can on the arm at the left, with cooling fins and a cable run to the tubes.
            var canL = x0 + 0.10 * h;
            var canR = Math.Min(x1 - 0.10 * h, canL + 0.42 * h);
            var canY0 = armY1;
            var canY1 = canY0 + 0.105 * h;
            if (canR > canL + 0.12 * h && canY1 < y1)
            {
                AppendBox(r.Paint, canL, canR, canY0, canY1, 0.080 * h, armZ1 + 0.030 * h, ColorRGBA.White);
                if (level != WordLodLevel.Far)
                {
                    var fins = 3;
                    for (var i = 0; i < fins; i++)
                    {
                        var fx = canL + 0.075 * h + i * 0.095 * h;
                        if (fx + 0.030 * h > canR)
                        {
                            break;
                        }

                        AppendBox(r.Metal, fx, fx + 0.030 * h, canY1, canY1 + 0.018 * h,
                            armZ1 + 0.004 * h, armZ1 + 0.022 * h, ColorRGBA.White);
                    }

                    // Cable: round segments from the can up toward the first tube electrode.
                    var cableZ = armZ1 + 0.016 * h;
                    var cableFrom = new Point3D(canL + 0.060 * h, canY1, cableZ);
                    var cableMid = new Point3D(canL + 0.020 * h, canY1 + 0.045 * h, cableZ);
                    var cableTo = new Point3D(canL - 0.020 * h, canY1 + 0.030 * h, BracketTubeZ * h - 0.020 * h);
                    if (level == WordLodLevel.Far)
                    {
                        AppendCylinder(r.Metal, cableFrom, cableMid, 0.011 * h, 6, ColorRGBA.White, false, false);
                        AppendCylinder(r.Metal, cableMid, cableTo, 0.011 * h, 6, ColorRGBA.White, false, false);
                        r.CableSegments = 2;
                    }
                    else
                    {
                        // 1.158.0: the cable sags in a smooth curve between the can and the tube.
                        // A quadratic curve pulls the middle down below the straight line.
                        var segments = level == WordLodLevel.Close ? 6 : 4;
                        var sag = 0.050 * h;
                        var control = new Point3D((cableFrom.X + cableTo.X) * 0.5 + 0.012 * h,
                            (cableFrom.Y + cableTo.Y) * 0.5 - sag, cableZ);
                        var prev = cableFrom;
                        for (var s = 1; s <= segments; s++)
                        {
                            var t = (double)s / segments;
                            var u = 1.0 - t;
                            var next = new Point3D(
                                u * u * cableFrom.X + 2.0 * u * t * control.X + t * t * cableTo.X,
                                u * u * cableFrom.Y + 2.0 * u * t * control.Y + t * t * cableTo.Y,
                                u * u * cableFrom.Z + 2.0 * u * t * control.Z + t * t * cableTo.Z);
                            AppendCylinder(r.Metal, prev, next, 0.011 * h, 6, ColorRGBA.White, false, false);
                            prev = next;
                        }

                        r.CableSegments = segments;
                        // Deepest point of the curve below the straight chord, as a share of h.
                        r.CableSag = sag * 0.5 / h;
                    }
                }
            }

            // 1.161.1: slim steel edge trims on the arm front (Close and Mid only) so the
            // bracket reads as finished hardware rather than a bare bar.
            if (level != WordLodLevel.Far && x1 - x0 > 0.24 * h)
            {
                AppendBox(r.Detail, x0 + 0.050 * h, x1 - 0.050 * h, armY1 - 0.014 * h, armY1 - 0.003 * h,
                    armZ1, armZ1 + 0.008 * h, ColorRGBA.White);
                AppendBox(r.Detail, x0 + 0.050 * h, x1 - 0.050 * h, armY0 + 0.003 * h, armY0 + 0.014 * h,
                    armZ1, armZ1 + 0.008 * h, ColorRGBA.White);
                r.EdgeStrips += 2;
            }

            // Soft wall shadow of the whole bracket sign.
            AppendShadowQuad(r.Shadow, x0, y0, x1, y1, 0.0008 * h, 0.16f);
        }

        // ------------------------------------------------------------------ shared glyph helpers

        private static void AppendGlyphFront(SimpleMesh mesh, List<List<PointD>> contours, double z,
            ColorRGBA colour)
        {
            if (contours == null || contours.Count == 0)
            {
                return;
            }

            var tris = OutlineTriangulator.TriangulateGlyph(contours);
            var normal = new Point3D(0, 0, 1);
            for (var p = 0; p < tris.Count; p++)
            {
                var poly = tris[p];
                var baseIndex = mesh.Positions.Count;
                for (var v = 0; v < poly.Vertices.Count; v++)
                {
                    var point = poly.Vertices[v];
                    mesh.Add(new Point3D(point.X, point.Y, z), normal,
                        new PointD(point.X / Tile, point.Y / Tile), colour);
                }

                for (var t = 0; t + 2 < poly.Triangles.Count; t += 3)
                {
                    var i0 = poly.Triangles[t];
                    var i1 = poly.Triangles[t + 1];
                    var i2 = poly.Triangles[t + 2];
                    var pa = poly.Vertices[i0];
                    var pb = poly.Vertices[i1];
                    var pc = poly.Vertices[i2];
                    var crossZ = (pb.X - pa.X) * (pc.Y - pa.Y) - (pb.Y - pa.Y) * (pc.X - pa.X);
                    if (crossZ < 0.0)
                    {
                        var swap = i1;
                        i1 = i2;
                        i2 = swap;
                    }

                    mesh.AddTriangle(baseIndex + i0, baseIndex + i1, baseIndex + i2);
                }
            }
        }

        private static void AppendGlyphReturns(SimpleMesh mesh, List<List<PointD>> contours, double zFront,
            double zBack, ColorRGBA colour, PaintedUvMap uv = null)
        {
            if (contours == null || contours.Count == 0 || zFront <= zBack)
            {
                return;
            }

            var s = OuterSign(contours);
            for (var c = 0; c < contours.Count; c++)
            {
                var contour = contours[c];
                if (contour == null || contour.Count < 3)
                {
                    continue;
                }

                var n = contour.Count;
                var arc = 0.0;
                var fractions = uv != null ? ArcFractions(contour) : null;
                for (var i = 0; i < n; i++)
                {
                    var next = (i + 1) % n;
                    var a = contour[i];
                    var b = contour[next];
                    var dx = b.X - a.X;
                    var dy = b.Y - a.Y;
                    var len = Math.Sqrt(dx * dx + dy * dy);
                    if (len < 1e-9)
                    {
                        continue;
                    }

                    var nx = s * dy / len;
                    var ny = -s * dx / len;
                    var normal = new Point3D(nx, ny, 0);
                    double u0;
                    double u1;
                    double v0;
                    double v1;
                    if (uv != null)
                    {
                        u0 = fractions[i];
                        u1 = next == 0 ? 1.0 : fractions[next];
                        v0 = uv.Depth(zFront);
                        v1 = uv.Depth(zBack);
                    }
                    else
                    {
                        u0 = arc / Tile;
                        u1 = (arc + len) / Tile;
                        v0 = zFront / Tile;
                        v1 = zBack / Tile;
                    }

                    var start = mesh.Positions.Count;
                    mesh.Add(new Point3D(a.X, a.Y, zFront), normal, new PointD(u0, v0), colour);
                    mesh.Add(new Point3D(a.X, a.Y, zBack), normal, new PointD(u0, v1), colour);
                    mesh.Add(new Point3D(b.X, b.Y, zFront), normal, new PointD(u1, v0), colour);
                    mesh.Add(new Point3D(b.X, b.Y, zBack), normal, new PointD(u1, v1), colour);
                    if (s > 0)
                    {
                        mesh.AddTriangle(start, start + 1, start + 2);
                        mesh.AddTriangle(start + 2, start + 1, start + 3);
                    }
                    else
                    {
                        mesh.AddTriangle(start, start + 2, start + 1);
                        mesh.AddTriangle(start + 2, start + 3, start + 1);
                    }

                    arc += len;
                }
            }
        }

        /// <summary>Side walls of an inset contour, facing back into the opening (reversed).</summary>
        private static void AppendGlyphReturnsReverse(SimpleMesh mesh, List<List<PointD>> contours, double zFront,
            double zBack, ColorRGBA colour, PaintedUvMap uv = null)
        {
            if (contours == null || contours.Count == 0 || zFront <= zBack)
            {
                return;
            }

            var s = -OuterSign(contours);
            for (var c = 0; c < contours.Count; c++)
            {
                var contour = contours[c];
                if (contour == null || contour.Count < 3)
                {
                    continue;
                }

                var n = contour.Count;
                var arc = 0.0;
                var fractions = uv != null ? ArcFractions(contour) : null;
                for (var i = 0; i < n; i++)
                {
                    var next = (i + 1) % n;
                    var a = contour[i];
                    var b = contour[next];
                    var dx = b.X - a.X;
                    var dy = b.Y - a.Y;
                    var len = Math.Sqrt(dx * dx + dy * dy);
                    if (len < 1e-9)
                    {
                        continue;
                    }

                    var nx = s * dy / len;
                    var ny = -s * dx / len;
                    var normal = new Point3D(nx, ny, 0);
                    double u0;
                    double u1;
                    double v0;
                    double v1;
                    if (uv != null)
                    {
                        u0 = fractions[i];
                        u1 = next == 0 ? 1.0 : fractions[next];
                        v0 = uv.Depth(zFront);
                        v1 = uv.Depth(zBack);
                    }
                    else
                    {
                        u0 = arc / Tile;
                        u1 = (arc + len) / Tile;
                        v0 = zFront / Tile;
                        v1 = zBack / Tile;
                    }

                    var start = mesh.Positions.Count;
                    mesh.Add(new Point3D(a.X, a.Y, zFront), normal, new PointD(u0, v0), colour);
                    mesh.Add(new Point3D(a.X, a.Y, zBack), normal, new PointD(u0, v1), colour);
                    mesh.Add(new Point3D(b.X, b.Y, zFront), normal, new PointD(u1, v0), colour);
                    mesh.Add(new Point3D(b.X, b.Y, zBack), normal, new PointD(u1, v1), colour);
                    if (s > 0)
                    {
                        mesh.AddTriangle(start, start + 1, start + 2);
                        mesh.AddTriangle(start + 2, start + 1, start + 3);
                    }
                    else
                    {
                        mesh.AddTriangle(start, start + 2, start + 1);
                        mesh.AddTriangle(start + 2, start + 3, start + 1);
                    }

                    arc += len;
                }
            }
        }

        /// <summary>
        /// 1.161.0: flat painted rim band between the outer contour (whose point count can change
        /// after loop cleanup) and the inner glyph contour. Both loops run the same way round;
        /// a zipper walk by arc length joins them with real triangles that all face the player,
        /// so a rim never twists and never turns a triangle face down.
        /// </summary>
        private static void AppendZipperRing(SimpleMesh mesh, List<List<PointD>> outer, List<List<PointD>> inner,
            double z, ColorRGBA colour, PaintedUvMap uv = null)
        {
            for (var c = 0; c < outer.Count && c < inner.Count; c++)
            {
                var o = outer[c];
                var n = inner[c];
                if (o == null || n == null || o.Count < 3 || n.Count < 3)
                {
                    continue;
                }

                var on = o.Count;
                var nn = n.Count;
                var oT = ArcFractions(o);
                var nT = ArcFractions(n);
                var normal = new Point3D(0, 0, 1);
                var i = 0;
                var j = 0;
                while (i < on || j < nn)
                {
                    bool advanceOuter;
                    if (i >= on)
                    {
                        advanceOuter = false;
                    }
                    else if (j >= nn)
                    {
                        advanceOuter = true;
                    }
                    else
                    {
                        var to = i + 1 < on ? oT[i + 1] : 1.0;
                        var tn = j + 1 < nn ? nT[j + 1] : 1.0;
                        advanceOuter = to <= tn;
                    }

                    if (advanceOuter)
                    {
                        var a = o[i % on];
                        var b = o[(i + 1) % on];
                        var cc2 = n[j % nn];
                        AddFlatTriZ(mesh, new Point3D(a.X, a.Y, z), new Point3D(b.X, b.Y, z),
                            new Point3D(cc2.X, cc2.Y, z), normal, colour, uv);
                        i++;
                    }
                    else
                    {
                        var a = o[i % on];
                        var b = n[j % nn];
                        var cc2 = n[(j + 1) % nn];
                        AddFlatTriZ(mesh, new Point3D(a.X, a.Y, z), new Point3D(b.X, b.Y, z),
                            new Point3D(cc2.X, cc2.Y, z), normal, colour, uv);
                        j++;
                    }
                }
            }
        }

        /// <summary>Normalised arc-length fraction of every vertex of a closed contour.</summary>
        private static double[] ArcFractions(List<PointD> contour)
        {
            var count = contour.Count;
            var result = new double[count];
            var total = 0.0;
            for (var i = 0; i < count; i++)
            {
                var a = contour[i];
                var b = contour[(i + 1) % count];
                total += Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Y - a.Y) * (b.Y - a.Y));
            }

            if (total <= 1e-12)
            {
                return result;
            }

            var acc = 0.0;
            for (var i = 0; i < count; i++)
            {
                result[i] = acc / total;
                var a = contour[i];
                var b = contour[(i + 1) % count];
                acc += Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Y - a.Y) * (b.Y - a.Y));
            }

            return result;
        }

        private static void AppendRing(SimpleMesh mesh, List<List<PointD>> outer, List<List<PointD>> inner,
            double z, ColorRGBA colour)
        {
            for (var c = 0; c < outer.Count && c < inner.Count; c++)
            {
                var o = outer[c];
                var n = inner[c];
                if (o == null || n == null || o.Count != n.Count || o.Count < 3)
                {
                    continue;
                }

                var normal = new Point3D(0, 0, 1);
                var count = o.Count;
                for (var i = 0; i < count; i++)
                {
                    var next = (i + 1) % count;
                    AddQuadZ(mesh, new Point3D(o[i].X, o[i].Y, z), new Point3D(o[next].X, o[next].Y, z),
                        new Point3D(n[next].X, n[next].Y, z), new Point3D(n[i].X, n[i].Y, z), normal, colour);
                }
            }
        }

        private static void AddQuadZ(SimpleMesh mesh, Point3D a, Point3D b, Point3D c, Point3D d,
            Point3D normal, ColorRGBA colour, PaintedUvMap uv = null)
        {
            // 1.161.0: add the two flat triangles one at a time and orient each to the wanted
            // normal, so a rim quad with uneven corners never turns a triangle face down.
            AddFlatTriZ(mesh, a, b, c, normal, colour, uv);
            AddFlatTriZ(mesh, a, c, d, normal, colour, uv);
        }

        private static void AddFlatTriZ(SimpleMesh mesh, Point3D a, Point3D b, Point3D c,
            Point3D normal, ColorRGBA colour, PaintedUvMap uv = null)
        {
            var crossZ = (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);
            var want = normal.Z >= 0.0 ? 1.0 : -1.0;
            if (crossZ * want < 0.0)
            {
                var temp = b;
                b = c;
                c = temp;
            }

            var start = mesh.Positions.Count;
            var ua = uv != null ? uv.Planar(a.X, a.Y) : new PointD(a.X / Tile, a.Y / Tile);
            var ub = uv != null ? uv.Planar(b.X, b.Y) : new PointD(b.X / Tile, b.Y / Tile);
            var uc = uv != null ? uv.Planar(c.X, c.Y) : new PointD(c.X / Tile, c.Y / Tile);
            mesh.Add(new Point3D(a.X, a.Y, a.Z), normal, ua, colour);
            mesh.Add(new Point3D(b.X, b.Y, b.Z), normal, ub, colour);
            mesh.Add(new Point3D(c.X, c.Y, c.Z), normal, uc, colour);
            mesh.AddTriangle(start, start + 1, start + 2);
        }

        /// <summary>
        /// 1.161.16 Painted UV map: one texture tile fitted to one actual glyph shell.
        /// Flat faces use the shell's X/Y bounds; walls and chamfers use contour arc and
        /// shell depth, so narrow and wide letters all show the whole WornBlue paint.
        /// </summary>
        private sealed class PaintedUvMap
        {
            private readonly double _minX;
            private readonly double _minY;
            private readonly double _invWidth;
            private readonly double _invHeight;
            private readonly double _minZ;
            private readonly double _invDepth;

            private PaintedUvMap(double minX, double maxX, double minY, double maxY,
                double minZ, double maxZ)
            {
                _minX = minX;
                _minY = minY;
                var width = maxX - minX;
                var height = maxY - minY;
                var depth = maxZ - minZ;
                _invWidth = width > 1e-12 ? 1.0 / width : 0.0;
                _invHeight = height > 1e-12 ? 1.0 / height : 0.0;
                _minZ = minZ;
                _invDepth = depth > 1e-12 ? 1.0 / depth : 0.0;
            }

            public static PaintedUvMap For(List<List<PointD>> contours, double minZ, double maxZ)
            {
                var minX = double.MaxValue;
                var maxX = double.MinValue;
                var minY = double.MaxValue;
                var maxY = double.MinValue;
                if (contours != null)
                {
                    for (var c = 0; c < contours.Count; c++)
                    {
                        var contour = contours[c];
                        if (contour == null)
                        {
                            continue;
                        }

                        for (var i = 0; i < contour.Count; i++)
                        {
                            var p = contour[i];
                            if (p.X < minX) minX = p.X;
                            if (p.X > maxX) maxX = p.X;
                            if (p.Y < minY) minY = p.Y;
                            if (p.Y > maxY) maxY = p.Y;
                        }
                    }
                }

                if (minX == double.MaxValue || maxX <= minX || maxY <= minY)
                {
                    return new PaintedUvMap(0.0, 1.0, 0.0, 1.0, minZ, maxZ);
                }

                return new PaintedUvMap(minX, maxX, minY, maxY, minZ, maxZ);
            }

            public PointD Planar(double x, double y)
            {
                return new PointD((x - _minX) * _invWidth, (y - _minY) * _invHeight);
            }

            public double Depth(double z)
            {
                return (z - _minZ) * _invDepth;
            }
        }

        /// <summary>Sign of the outer contour winding: +1 for counter-clockwise, -1 for clockwise.</summary>
        private static int OuterSign(List<List<PointD>> contours)
        {
            var largest = 0.0;
            for (var c = 0; c < contours.Count; c++)
            {
                var contour = contours[c];
                if (contour == null || contour.Count < 3)
                {
                    continue;
                }

                var area = PolygonArea(contour);
                if (Math.Abs(area) > Math.Abs(largest))
                {
                    largest = area;
                }
            }

            return largest >= 0.0 ? 1 : -1;
        }

        private static double PolygonArea(IList<PointD> contour)
        {
            var sum = 0.0;
            var n = contour.Count;
            for (var i = 0; i < n; i++)
            {
                var a = contour[i];
                var b = contour[(i + 1) % n];
                sum += a.X * b.Y - b.X * a.Y;
            }

            return sum * 0.5;
        }

        /// <summary>Move every contour edge into the material by the given amount.</summary>
        public static List<List<PointD>> InsetContours(List<List<PointD>> contours, double amount)
        {
            var result = new List<List<PointD>>(contours != null ? contours.Count : 0);
            if (contours == null)
            {
                return result;
            }

            var s = OuterSign(contours);
            for (var c = 0; c < contours.Count; c++)
            {
                var contour = contours[c];
                if (contour == null || contour.Count < 3)
                {
                    result.Add(contour == null ? null : new List<PointD>(contour));
                    continue;
                }

                result.Add(OffsetOneContour(contour, s, amount));
            }

            return result;
        }

        /// <summary>
        /// 1.161.0 Painted chamfer: inward offset of every contour by a fixed amount, with a
        /// miter limit and no clamp to the shortest edge, so the bevel keeps its real width on
        /// every glyph. The shared inset clamps to the shortest edge, which nearly removes the
        /// chamfer on letters that get tiny edges from the outward offset.
        /// </summary>
        private static List<List<PointD>> RawInsetContours(List<List<PointD>> contours, double amount)
        {
            var result = new List<List<PointD>>(contours != null ? contours.Count : 0);
            if (contours == null)
            {
                return result;
            }

            var s = OuterSign(contours);
            for (var c = 0; c < contours.Count; c++)
            {
                var contour = contours[c];
                if (contour == null || contour.Count < 3)
                {
                    result.Add(contour == null ? null : new List<PointD>(contour));
                    continue;
                }

                result.Add(OffsetOneContourRaw(contour, s, amount));
            }

            return result;
        }

        private static List<PointD> OffsetOneContourRaw(List<PointD> contour, int s, double amount)
        {
            var n = contour.Count;
            var inset = new List<PointD>(n);
            for (var i = 0; i < n; i++)
            {
                var cur = contour[i];
                var prev = contour[(i + n - 1) % n];
                var next = contour[(i + 1) % n];
                var ax = cur.X - prev.X;
                var ay = cur.Y - prev.Y;
                var bx = next.X - cur.X;
                var by = next.Y - cur.Y;
                var al = Math.Sqrt(ax * ax + ay * ay);
                var bl = Math.Sqrt(bx * bx + by * by);
                double inx = 0.0;
                double iny = 0.0;
                if (al > 1e-12)
                {
                    inx += -ay / al;
                    iny += ax / al;
                }

                if (bl > 1e-12)
                {
                    inx += -by / bl;
                    iny += bx / bl;
                }

                var il = Math.Sqrt(inx * inx + iny * iny);
                if (il < 1e-12)
                {
                    inset.Add(new PointD(cur.X, cur.Y));
                    continue;
                }

                inx /= il;
                iny /= il;
                var ux = al > 1e-12 ? -ay / al : -by / bl;
                var uy = al > 1e-12 ? ax / al : bx / bl;
                var cosHalf = Math.Max(0.45, inx * ux + iny * uy);
                var miter = Math.Min(1.65, 1.0 / cosHalf);
                inset.Add(new PointD(cur.X + s * inx * amount * miter, cur.Y + s * iny * amount * miter));
            }

            return inset;
        }

        /// <summary>Move the edges of one contour along the global material side s by the given amount.</summary>
        private static List<PointD> OffsetOneContour(List<PointD> contour, int s, double amount)
        {
            var n = contour.Count;
            double minEdge = double.MaxValue;
            for (var i = 0; i < n; i++)
            {
                var a = contour[i];
                var b = contour[(i + 1) % n];
                var len = Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Y - a.Y) * (b.Y - a.Y));
                if (len > 1e-9 && len < minEdge) minEdge = len;
            }

            var d = minEdge == double.MaxValue ? 0.0 : Math.Min(amount, minEdge * 0.32);
            var inset = new List<PointD>(n);
            for (var i = 0; i < n; i++)
            {
                var cur = contour[i];
                var prev = contour[(i + n - 1) % n];
                var next = contour[(i + 1) % n];
                var ax = cur.X - prev.X;
                var ay = cur.Y - prev.Y;
                var bx = next.X - cur.X;
                var by = next.Y - cur.Y;
                var al = Math.Sqrt(ax * ax + ay * ay);
                var bl = Math.Sqrt(bx * bx + by * by);
                double inx = 0.0;
                double iny = 0.0;
                if (al > 1e-12)
                {
                    inx += -ay / al;
                    iny += ax / al;
                }

                if (bl > 1e-12)
                {
                    inx += -by / bl;
                    iny += bx / bl;
                }

                var il = Math.Sqrt(inx * inx + iny * iny);
                if (il < 1e-12)
                {
                    inset.Add(new PointD(cur.X, cur.Y));
                    continue;
                }

                inx /= il;
                iny /= il;
                var ux = al > 1e-12 ? -ay / al : -by / bl;
                var uy = al > 1e-12 ? ax / al : bx / bl;
                var cosHalf = Math.Max(0.45, inx * ux + iny * uy);
                var miter = Math.Min(1.65, 1.0 / cosHalf);
                inset.Add(new PointD(cur.X + s * inx * d * miter, cur.Y + s * iny * d * miter));
            }

            return inset;
        }

        /// <summary>
        /// 1.161.0: grow the glyph contours outward by the given amount, like the curve offset
        /// in the reference model, so the painted shell is a rim around the original letter.
        /// Tries the full amount first and steps down when a thin gap or a small hole would
        /// close, when a contour would cross itself or another contour, or when the outline
        /// would stop growing. Falls back to the original contours only if no safe offset
        /// exists for that glyph.
        /// </summary>
        public static List<List<PointD>> OffsetContoursOutward(List<List<PointD>> contours, double amount)
        {
            if (contours == null || contours.Count == 0)
            {
                return null;
            }

            if (amount <= 0.0)
            {
                return CopyContours(contours);
            }

            var outerSign = OuterSign(contours);
            double[] fractions = { 1.0, 0.85, 0.7, 0.55, 0.4, 0.3, 0.2, 0.1 };
            for (var f = 0; f < fractions.Length; f++)
            {
                var candidate = new List<List<PointD>>(contours.Count);
                var usable = true;
                for (var c = 0; c < contours.Count; c++)
                {
                    var o = contours[c];
                    if (o == null || o.Count < 3)
                    {
                        usable = false;
                        break;
                    }

                    var ao = PolygonArea(o);
                    var contourSign = Math.Sign(ao);
                    var isOuter = contourSign == outerSign;
                    var d = amount * fractions[f];
                    if (!isOuter)
                    {
                        // Holes keep a real opening: shrink a hole by at most a share of its
                        // inradius so the rim lip inside the hole never closes it.
                        var perim = 0.0;
                        for (var i = 0; i < o.Count; i++)
                        {
                            var a = o[i];
                            var b = o[(i + 1) % o.Count];
                            perim += Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Y - a.Y) * (b.Y - a.Y));
                        }

                        var inradius = perim > 1e-12 ? 2.0 * Math.Abs(ao) / perim : 0.0;
                        d = Math.Min(d, inradius * 0.30);
                    }

                    var r = OffsetOneContour(o, outerSign, -d);
                    var cleaned = RemoveOffsetLoops(r, contourSign);
                    if (cleaned == null || cleaned.Count < 3 || Math.Sign(PolygonArea(cleaned)) != contourSign ||
                        (isOuter && Math.Abs(PolygonArea(cleaned)) <= Math.Abs(ao) * (1.0 + 1e-5)))
                    {
                        if (isOuter)
                        {
                            // A grown outer outline must stay a simple closed contour.
                            usable = false;
                            break;
                        }

                        // A hole that would close or cross itself keeps its original outline, so
                        // the rim overhangs it by the full offset instead of closing the hole.
                        candidate.Add(new List<PointD>(o));
                        continue;
                    }

                    // Start the cleaned shell contour at the point nearest the first glyph
                    // vertex, so the rim zipper pairs nearby points and never spans the letter.
                    candidate.Add(RotateToNearest(cleaned, o[0]));
                }

                if (usable && IsValidOffset(contours, candidate, true))
                {
                    return candidate;
                }
            }

            return CopyContours(contours);
        }

        /// <summary>
        /// 1.161.0: removes the small loops that a raw offset makes where a narrow notch or gap
        /// closes. Finds two edges that cross, splits the contour at the crossing point into two
        /// loops and keeps the loop that keeps the contour winding (large enough); repeats.
        /// Returns the cleaned simple contour, or null if it cannot be cleaned.
        /// </summary>
        private static List<PointD> RemoveOffsetLoops(List<PointD> poly, int sign)
        {
            var points = new List<PointD>(poly);
            for (var pass = 0; pass < 64; pass++)
            {
                var count = points.Count;
                if (count < 3)
                {
                    return null;
                }

                var found = false;
                var ci = 0;
                var cj = 0;
                var hit = new PointD(0.0, 0.0);
                for (var i = 0; i < count && !found; i++)
                {
                    var a = points[i];
                    var b = points[(i + 1) % count];
                    for (var j = i + 2; j < count; j++)
                    {
                        if (i == 0 && j == count - 1)
                        {
                            continue;
                        }

                        var c = points[j];
                        var d = points[(j + 1) % count];
                        if (CrossPoint(a, b, c, d, out hit))
                        {
                            ci = i;
                            cj = j;
                            found = true;
                            break;
                        }
                    }
                }

                if (!found)
                {
                    return points;
                }

                var loopA = new List<PointD> { hit };
                for (var k = ci + 1; k <= cj; k++)
                {
                    loopA.Add(points[k]);
                }

                var loopB = new List<PointD> { hit };
                for (var k = cj + 1; k < count; k++)
                {
                    loopB.Add(points[k]);
                }

                for (var k = 0; k <= ci; k++)
                {
                    loopB.Add(points[k]);
                }

                if (loopA.Count < 3 && loopB.Count < 3)
                {
                    return null;
                }

                if (loopA.Count < 3)
                {
                    points = loopB;
                    continue;
                }

                if (loopB.Count < 3)
                {
                    points = loopA;
                    continue;
                }

                var areaA = PolygonArea(loopA);
                var areaB = PolygonArea(loopB);
                var signA = Math.Sign(areaA);
                var signB = Math.Sign(areaB);
                bool keepA;
                if (signA == sign && signB != sign)
                {
                    keepA = true;
                }
                else if (signA != sign && signB == sign)
                {
                    keepA = false;
                }
                else if (signA != sign && signB != sign)
                {
                    return null;
                }
                else
                {
                    keepA = Math.Abs(areaA) >= Math.Abs(areaB);
                }

                points = keepA ? loopA : loopB;
            }

            return null;
        }

        /// <summary>Crossing point of two segments when they cross strictly inside both.</summary>
        private static bool CrossPoint(PointD a, PointD b, PointD c, PointD d, out PointD hit)
        {
            hit = new PointD(0.0, 0.0);
            var abx = b.X - a.X;
            var aby = b.Y - a.Y;
            var cdx = d.X - c.X;
            var cdy = d.Y - c.Y;
            var den = abx * cdy - aby * cdx;
            if (Math.Abs(den) < 1e-14)
            {
                return false;
            }

            var acx = c.X - a.X;
            var acy = c.Y - a.Y;
            var t = (acx * cdy - acy * cdx) / den;
            var u = (acx * aby - acy * abx) / den;
            if (t <= 1e-7 || t >= 1.0 - 1e-7 || u <= 1e-7 || u >= 1.0 - 1e-7)
            {
                return false;
            }

            hit = new PointD(a.X + abx * t, a.Y + aby * t);
            return true;
        }

        /// <summary>1.161.0: rotate a closed contour so it starts at the point nearest a start point.</summary>
        private static List<PointD> RotateToNearest(List<PointD> contour, PointD start)
        {
            var count = contour.Count;
            if (count < 3)
            {
                return contour;
            }

            var best = 0;
            var bestD = double.MaxValue;
            for (var i = 0; i < count; i++)
            {
                var dx = contour[i].X - start.X;
                var dy = contour[i].Y - start.Y;
                var d = dx * dx + dy * dy;
                if (d < bestD)
                {
                    bestD = d;
                    best = i;
                }
            }

            if (best == 0)
            {
                return contour;
            }

            var rotated = new List<PointD>(count);
            for (var i = 0; i < count; i++)
            {
                rotated.Add(contour[(best + i) % count]);
            }

            return rotated;
        }

        private static List<List<PointD>> CopyContours(List<List<PointD>> contours)
        {
            var copy = new List<List<PointD>>(contours.Count);
            for (var c = 0; c < contours.Count; c++)
            {
                copy.Add(contours[c] == null ? null : new List<PointD>(contours[c]));
            }

            return copy;
        }

        /// <summary>True when crossing segments cross strictly inside both of them.</summary>
        private static bool StrictCross(PointD a, PointD b, PointD c, PointD d)
        {
            var abx = b.X - a.X;
            var aby = b.Y - a.Y;
            var cdx = d.X - c.X;
            var cdy = d.Y - c.Y;
            var den = abx * cdy - aby * cdx;
            if (Math.Abs(den) < 1e-14)
            {
                return false;
            }

            var acx = c.X - a.X;
            var acy = c.Y - a.Y;
            var t = (acx * cdy - acy * cdx) / den;
            var u = (acx * aby - acy * abx) / den;
            return t > 1e-7 && t < 1.0 - 1e-7 && u > 1e-7 && u < 1.0 - 1e-7;
        }

        /// <summary>
        /// Checks an offset contour set before it is used: same contours and point counts, same
        /// winding, outer contours grow (or shrink a little for a chamfer), holes shrink without
        /// closing (or grow a little for a chamfer), no zero edges and no crossing segments.
        /// </summary>
        private static bool IsValidOffset(List<List<PointD>> original, List<List<PointD>> candidate, bool expanding)
        {
            if (original == null || candidate == null || original.Count == 0 || original.Count != candidate.Count)
            {
                return false;
            }

            var outerSign = OuterSign(original);
            for (var c = 0; c < original.Count; c++)
            {
                var o = original[c];
                var n = candidate[c];
                if (o == null || n == null || o.Count < 3 || n.Count < 3)
                {
                    return false;
                }

                var ao = PolygonArea(o);
                var an = PolygonArea(n);
                if (Math.Sign(ao) != Math.Sign(an) || Math.Abs(an) < 1e-12)
                {
                    return false;
                }

                var outer = Math.Sign(ao) == outerSign;
                if (expanding)
                {
                    if (outer)
                    {
                        if (Math.Abs(an) <= Math.Abs(ao) * (1.0 + 1e-5))
                        {
                            return false;
                        }
                    }
                    else if (Math.Abs(an) > Math.Abs(ao) * (1.0 + 1e-9) || Math.Abs(an) < Math.Abs(ao) * 0.20)
                    {
                        return false;
                    }
                }
                else
                {
                    if (outer)
                    {
                        if (Math.Abs(an) >= Math.Abs(ao) || Math.Abs(an) < Math.Abs(ao) * 0.5)
                        {
                            return false;
                        }
                    }
                    else if (Math.Abs(an) <= Math.Abs(ao) || Math.Abs(an) > Math.Abs(ao) * 3.0)
                    {
                        return false;
                    }
                }

                for (var i = 0; i < n.Count; i++)
                {
                    var a = n[i];
                    var b = n[(i + 1) % n.Count];
                    if (Math.Abs(b.X - a.X) + Math.Abs(b.Y - a.Y) < 1e-9)
                    {
                        return false;
                    }
                }
            }

            for (var c1 = 0; c1 < candidate.Count; c1++)
            {
                var p1 = candidate[c1];
                for (var c2 = c1; c2 < candidate.Count; c2++)
                {
                    var p2 = candidate[c2];
                    for (var i = 0; i < p1.Count; i++)
                    {
                        var jStart = c1 == c2 ? i + 1 : 0;
                        for (var j = jStart; j < p2.Count; j++)
                        {
                            if (c1 == c2 && (j == i + 1 || (i == 0 && j == p1.Count - 1)))
                            {
                                continue;
                            }

                            if (StrictCross(p1[i], p1[(i + 1) % p1.Count], p2[j], p2[(j + 1) % p2.Count]))
                            {
                                return false;
                            }
                        }
                    }
                }
            }

            return true;
        }

        // ------------------------------------------------------------------ box, beam, cylinder, bulb

        private static void AddQuad(SimpleMesh mesh, Point3D a, Point3D b, Point3D c, Point3D d, ColorRGBA colour)
        {
            var nx = (b.Y - a.Y) * (c.Z - a.Z) - (b.Z - a.Z) * (c.Y - a.Y);
            var ny = (b.Z - a.Z) * (c.X - a.X) - (b.X - a.X) * (c.Z - a.Z);
            var nz = (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);
            var len = Math.Sqrt(nx * nx + ny * ny + nz * nz);
            if (len < 1e-12)
            {
                return;
            }

            nx /= len;
            ny /= len;
            nz /= len;
            var normal = new Point3D(nx, ny, nz);
            var ax = Math.Abs(nx);
            var ay = Math.Abs(ny);
            var az = Math.Abs(nz);
            var start = mesh.Positions.Count;
            mesh.Add(a, normal, ProjectUv(a, ax, ay, az), colour);
            mesh.Add(b, normal, ProjectUv(b, ax, ay, az), colour);
            mesh.Add(c, normal, ProjectUv(c, ax, ay, az), colour);
            mesh.Add(d, normal, ProjectUv(d, ax, ay, az), colour);
            mesh.AddTriangle(start, start + 1, start + 2);
            mesh.AddTriangle(start, start + 2, start + 3);
        }

        private static PointD ProjectUv(Point3D p, double ax, double ay, double az)
        {
            if (az >= ax && az >= ay)
            {
                return new PointD(p.X / Tile, p.Y / Tile);
            }

            if (ax >= ay)
            {
                return new PointD(p.Z / Tile, p.Y / Tile);
            }

            return new PointD(p.X / Tile, p.Z / Tile);
        }

        public static void AppendBox(SimpleMesh mesh, double x0, double x1, double y0, double y1, double z0,
            double z1, ColorRGBA colour)
        {
            if (mesh == null || x1 <= x0 || y1 <= y0 || z1 <= z0)
            {
                return;
            }

            // +Z front
            AddQuad(mesh, new Point3D(x0, y0, z1), new Point3D(x1, y0, z1), new Point3D(x1, y1, z1),
                new Point3D(x0, y1, z1), colour);
            // -Z back
            AddQuad(mesh, new Point3D(x1, y0, z0), new Point3D(x0, y0, z0), new Point3D(x0, y1, z0),
                new Point3D(x1, y1, z0), colour);
            // +X right
            AddQuad(mesh, new Point3D(x1, y0, z0), new Point3D(x1, y1, z0), new Point3D(x1, y1, z1),
                new Point3D(x1, y0, z1), colour);
            // -X left
            AddQuad(mesh, new Point3D(x0, y0, z0), new Point3D(x0, y0, z1), new Point3D(x0, y1, z1),
                new Point3D(x0, y1, z0), colour);
            // +Y top
            AddQuad(mesh, new Point3D(x0, y1, z0), new Point3D(x0, y1, z1), new Point3D(x1, y1, z1),
                new Point3D(x1, y1, z0), colour);
            // -Y bottom
            AddQuad(mesh, new Point3D(x0, y0, z0), new Point3D(x1, y0, z0), new Point3D(x1, y0, z1),
                new Point3D(x0, y0, z1), colour);
        }

        /// <summary>Square steel tube between two points, for diagonal lattice braces.</summary>
        public static void AppendBeam(SimpleMesh mesh, Point3D a, Point3D b, double halfWidth, double halfHeight,
            ColorRGBA colour)
        {
            var dx = b.X - a.X;
            var dy = b.Y - a.Y;
            var dz = b.Z - a.Z;
            var len = Math.Sqrt(dx * dx + dy * dy + dz * dz);
            if (mesh == null || len < 1e-9 || halfWidth <= 0.0 || halfHeight <= 0.0)
            {
                return;
            }

            var ux = dx / len;
            var uy = dy / len;
            var uz = dz / len;
            // Side axis: horizontal in the sign plane, perpendicular to the beam.
            var sx = -uy;
            var sy = ux;
            var sl = Math.Sqrt(sx * sx + sy * sy);
            if (sl < 1e-9)
            {
                sx = 1.0;
                sy = 0.0;
                sl = 1.0;
            }

            sx = sx / sl * halfWidth;
            sy = sy / sl * halfWidth;
            // Depth axis is straight out of the wall (±Z).
            var hz = halfHeight;

            Point3D P(int end, int side, int front)
            {
                return new Point3D(
                    (end == 0 ? a.X : b.X) + (side == 0 ? -sx : sx),
                    (end == 0 ? a.Y : b.Y) + (side == 0 ? -sy : sy),
                    (end == 0 ? a.Z : b.Z) + (front == 0 ? -hz : hz));
            }

            // Front face (+Z)
            AddQuad(mesh, P(0, 0, 1), P(0, 1, 1), P(1, 1, 1), P(1, 0, 1), colour);
            // Back face (-Z)
            AddQuad(mesh, P(1, 0, 0), P(1, 1, 0), P(0, 1, 0), P(0, 0, 0), colour);
            // Side +S
            AddQuad(mesh, P(0, 1, 0), P(1, 1, 0), P(1, 1, 1), P(0, 1, 1), colour);
            // Side -S
            AddQuad(mesh, P(0, 0, 0), P(0, 0, 1), P(1, 0, 1), P(1, 0, 0), colour);
            // End at a
            AddQuad(mesh, P(0, 0, 0), P(0, 1, 0), P(0, 1, 1), P(0, 0, 1), colour);
            // End at b
            AddQuad(mesh, P(1, 0, 0), P(1, 0, 1), P(1, 1, 1), P(1, 1, 0), colour);
        }

        /// <summary>Round cylinder from a to b with optional end caps.</summary>
        public static void AppendCylinder(SimpleMesh mesh, Point3D a, Point3D b, double radius, int sides,
            ColorRGBA colour, bool capA, bool capB)
        {
            if (mesh == null || radius <= 0.0 || sides < 3)
            {
                return;
            }

            var dx = b.X - a.X;
            var dy = b.Y - a.Y;
            var dz = b.Z - a.Z;
            var len = Math.Sqrt(dx * dx + dy * dy + dz * dz);
            if (len < 1e-12)
            {
                return;
            }

            var dir = new Point3D(dx / len, dy / len, dz / len);
            // Orthonormal basis around dir.
            Point3D helper;
            if (Math.Abs(dir.Z) < 0.9)
            {
                helper = new Point3D(0, 0, 1);
            }
            else
            {
                helper = new Point3D(1, 0, 0);
            }

            var u = Normalize(Cross(dir, helper));
            var v = Cross(dir, u);
            var start = mesh.Positions.Count;
            for (var i = 0; i < sides; i++)
            {
                var angle = 2.0 * Math.PI * i / sides;
                var c = Math.Cos(angle);
                var s = Math.Sin(angle);
                var nx = u.X * c + v.X * s;
                var ny = u.Y * c + v.Y * s;
                var nz = u.Z * c + v.Z * s;
                var normal = new Point3D(nx, ny, nz);
                var pa = new Point3D(a.X + nx * radius, a.Y + ny * radius, a.Z + nz * radius);
                var pb = new Point3D(b.X + nx * radius, b.Y + ny * radius, b.Z + nz * radius);
                mesh.Add(pa, normal, new PointD((double)i / sides, 0.0), colour);
                mesh.Add(pb, normal, new PointD((double)i / sides, len / Tile), colour);
            }

            for (var i = 0; i < sides; i++)
            {
                var next = (i + 1) % sides;
                var a0 = start + i * 2;
                var b0 = a0 + 1;
                var a1 = start + next * 2;
                var b1 = a1 + 1;
                mesh.AddTriangle(a0, a1, b1);
                mesh.AddTriangle(a0, b1, b0);
            }

            if (capB)
            {
                AddCylinderCap(mesh, b, dir, u, v, radius, sides, colour, true);
            }

            if (capA)
            {
                AddCylinderCap(mesh, a, dir, u, v, radius, sides, colour, false);
            }
        }

        private static void AddCylinderCap(SimpleMesh mesh, Point3D centre, Point3D dir, Point3D u, Point3D v,
            double radius, int sides, ColorRGBA colour, bool alongDir)
        {
            var normal = alongDir ? dir : new Point3D(-dir.X, -dir.Y, -dir.Z);
            var start = mesh.Positions.Count;
            mesh.Add(centre, normal, new PointD(centre.X / Tile, centre.Y / Tile), colour);
            for (var i = 0; i < sides; i++)
            {
                var angle = 2.0 * Math.PI * i / sides;
                var c = Math.Cos(angle);
                var s = Math.Sin(angle);
                var p = new Point3D(centre.X + (u.X * c + v.X * s) * radius,
                    centre.Y + (u.Y * c + v.Y * s) * radius, centre.Z + (u.Z * c + v.Z * s) * radius);
                mesh.Add(p, normal, new PointD(p.X / Tile, p.Y / Tile), colour);
            }

            for (var i = 0; i < sides; i++)
            {
                var i1 = start + 1 + i;
                var i2 = start + 1 + (i + 1) % sides;
                if (alongDir)
                {
                    mesh.AddTriangle(start, i1, i2);
                }
                else
                {
                    mesh.AddTriangle(start, i2, i1);
                }
            }
        }

        /// <summary>Hex bolt head pointing out of the wall (+Z) from zBase.</summary>
        public static void AppendBolt(SimpleMesh mesh, double x, double y, double zBase, double radius,
            double height)
        {
            if (mesh == null || radius <= 0.0 || height <= 0.0)
            {
                return;
            }

            AppendCylinder(mesh, new Point3D(x, y, zBase), new Point3D(x, y, zBase + height), radius, 6,
                ColorRGBA.White, false, true);
        }

        /// <summary>A raised round weld bead along X at height y on the front plane z.</summary>
        private static void AppendWeldBead(SimpleMesh mesh, double x0, double x1, double y, double z, double radius,
            int sides)
        {
            if (mesh == null || x1 <= x0 || radius <= 0.0 || sides < 3)
            {
                return;
            }

            AppendCylinder(mesh, new Point3D(x0, y, z), new Point3D(x1, y, z), radius, sides, ColorRGBA.White, true, true);
        }

        /// <summary>A round tube socket can: open at the back, with a visible front lip ring.</summary>
        private static void AppendTubeSocket(SimpleMesh mesh, double x, double y, double zBack, double zFront,
            double radius, int sides)
        {
            if (mesh == null || radius <= 0.0 || zFront <= zBack)
            {
                return;
            }

            AppendCylinder(mesh, new Point3D(x, y, zBack), new Point3D(x, y, zFront), radius, sides, ColorRGBA.White,
                false, true);
        }

        /// <summary>Contour point nearest to (x, y), or null when it is outside the given X and Y range.</summary>
        private static bool NearestContourPoint(List<List<PointD>> contours, double x, double y, double minX, double minY,
            double maxY, out PointD best)
        {
            best = new PointD(0.0, 0.0);
            var found = false;
            var bestD = double.MaxValue;
            for (var c = 0; c < contours.Count; c++)
            {
                var contour = contours[c];
                if (contour == null)
                {
                    continue;
                }

                for (var p = 0; p < contour.Count; p++)
                {
                    var pt = contour[p];
                    if (pt.X < 0.0 || pt.X > minX || pt.Y < minY || pt.Y > maxY)
                    {
                        continue;
                    }

                    var dx = pt.X - x;
                    var dy = pt.Y - y;
                    var d = dx * dx + dy * dy;
                    if (d < bestD)
                    {
                        bestD = d;
                        best = pt;
                        found = true;
                    }
                }
            }

            return found;
        }

        private static void AppendBulb(SimpleMesh lit, SimpleMesh socket, Point3D baseCentre, double radius,
            int sides, int rings, ColorRGBA colour, bool withSocket, double zBase, double socketDepth,
            bool withCup = false)
        {
            if (lit == null || radius <= 0.0 || sides < 3 || rings < 1)
            {
                return;
            }

            if (withSocket && socket != null)
            {
                AppendCylinder(socket, new Point3D(baseCentre.X, baseCentre.Y, zBase - socketDepth),
                    new Point3D(baseCentre.X, baseCentre.Y, zBase + 0.006 * socketDepth * 15.0),
                    radius * 1.14, sides, ColorRGBA.White, false, false);

                // 1.158.0: a wider base cup under the socket barrel, with a front lip ring.
                if (withCup)
                {
                    AppendCylinder(socket, new Point3D(baseCentre.X, baseCentre.Y, zBase - socketDepth * 1.25),
                        new Point3D(baseCentre.X, baseCentre.Y, zBase - socketDepth * 0.85), radius * 1.46, sides,
                        ColorRGBA.White, false, true);
                }
            }

            var start = lit.Positions.Count;
            var dome = radius * MarqueeBulbDomeShare;
            for (var ring = 0; ring < rings; ring++)
            {
                var theta = (double)ring / rings * (Math.PI * 0.5);
                var ringRadius = radius * Math.Cos(theta) * (ring == 0 ? 1.0 : 1.0);
                var z = baseCentre.Z + dome * Math.Sin(theta);
                var normal = new Point3D(0, 0, 1);
                for (var i = 0; i < sides; i++)
                {
                    var angle = 2.0 * Math.PI * i / sides;
                    var c = Math.Cos(angle);
                    var s = Math.Sin(angle);
                    AddVertex(lit, baseCentre.X + c * ringRadius, baseCentre.Y + s * ringRadius, z,
                        new Point3D(c * Math.Cos(theta), s * Math.Cos(theta), Math.Sin(theta)),
                        new PointD((double)i / sides, (double)ring / (rings + 1)), colour);
                }
            }

            // Tip vertex on the +Z axis.
            var tipIndex = lit.Positions.Count;
            lit.Add(new Point3D(baseCentre.X, baseCentre.Y, baseCentre.Z + dome), new Point3D(0, 0, 1),
                new PointD(0.5, 1.0), colour);

            for (var ring = 0; ring < rings; ring++)
            {
                for (var i = 0; i < sides; i++)
                {
                    var next = (i + 1) % sides;
                    var i0 = start + ring * sides + i;
                    var i1 = start + ring * sides + next;
                    if (ring + 1 < rings)
                    {
                        var j0 = start + (ring + 1) * sides + i;
                        var j1 = start + (ring + 1) * sides + next;
                        lit.AddTriangle(i0, i1, j1);
                        lit.AddTriangle(i0, j1, j0);
                    }
                    else
                    {
                        lit.AddTriangle(i0, i1, tipIndex);
                    }
                }
            }
        }

        private static void AddVertex(SimpleMesh mesh, double x, double y, double z, Point3D normal, PointD uv,
            ColorRGBA colour)
        {
            mesh.Add(new Point3D(x, y, z), Normalize(normal), uv, colour);
        }

        private static void AppendGrownSilhouette(SimpleMesh target, SimpleMesh source, double x, double y,
            double z, double scale, double grow, ColorRGBA colour, double clampMinX, double clampMaxX)
        {
            if (target == null || source == null || source.Positions.Count == 0)
            {
                return;
            }

            var minX = double.MaxValue;
            var minY = double.MaxValue;
            var maxX = double.MinValue;
            var maxY = double.MinValue;
            for (var i = 0; i < source.Positions.Count; i++)
            {
                var p = source.Positions[i];
                if (p.X < minX) minX = p.X;
                if (p.X > maxX) maxX = p.X;
                if (p.Y < minY) minY = p.Y;
                if (p.Y > maxY) maxY = p.Y;
            }

            var cx = (minX + maxX) * 0.5;
            var cy = (minY + maxY) * 0.5;
            var ox = x + cx * (1.0 - grow) * scale;
            var oy = y + cy * (1.0 - grow) * scale;
            var baseIndex = target.Positions.Count;
            var s = scale * grow;
            var clampedX = new double[source.Positions.Count];
            for (var i = 0; i < source.Positions.Count; i++)
            {
                var p = source.Positions[i];
                var px = ox + p.X * s;
                if (px < clampMinX) px = clampMinX;
                if (px > clampMaxX) px = clampMaxX;
                clampedX[i] = px;
                var n = i < source.Normals.Count ? source.Normals[i] : new Point3D(0, 0, 1);
                var uv = i < source.UVs.Count ? source.UVs[i] : new PointD(0, 0);
                target.Add(new Point3D(px, oy + p.Y * s, z + p.Z * s), n, uv, colour);
            }

            // Clamping a vertex onto the cell edge can flatten a triangle; drop those so no
            // degenerate triangle ever reaches a mesh.
            for (var i = 0; i + 2 < source.Triangles.Count; i += 3)
            {
                var a = source.Triangles[i];
                var b = source.Triangles[i + 1];
                var c = source.Triangles[i + 2];
                var ax = clampedX[a];
                var bx = clampedX[b];
                var cx2 = clampedX[c];
                var ay = source.Positions[a].Y;
                var by = source.Positions[b].Y;
                var cy2 = source.Positions[c].Y;
                double cross = (bx - ax) * (cy2 - ay) - (by - ay) * (cx2 - ax);
                if (Math.Abs(cross) < 1e-12)
                {
                    continue;
                }

                // Clamping can flip a triangle that hangs over the cell edge; swap it back so
                // every halo triangle still faces the viewer.
                if (cross > 0.0)
                {
                    target.Triangles.Add(baseIndex + a);
                    target.Triangles.Add(baseIndex + b);
                    target.Triangles.Add(baseIndex + c);
                }
                else
                {
                    target.Triangles.Add(baseIndex + a);
                    target.Triangles.Add(baseIndex + c);
                    target.Triangles.Add(baseIndex + b);
                }
            }
        }

        private static void AppendShadowQuad(SimpleMesh shadow, double x0, double y0, double x1, double y1,
            double z, float alpha)
        {
            if (shadow == null)
            {
                return;
            }

            FontMeshBuilder.AppendQuad(shadow, x0, y0, x1, y1, z, new ColorRGBA(0f, 0f, 0f, alpha));
        }

        private static Point3D Cross(Point3D a, Point3D b)
        {
            return new Point3D(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);
        }

        private static Point3D Normalize(Point3D v)
        {
            var len = Math.Sqrt(v.X * v.X + v.Y * v.Y + v.Z * v.Z);
            return len < 1e-12 ? new Point3D(0, 0, 1) : new Point3D(v.X / len, v.Y / len, v.Z / len);
        }

        // ------------------------------------------------------------------ 2D tests for bulb letters

        public static bool PointInContours(List<List<PointD>> contours, double x, double y)
        {
            if (contours == null)
            {
                return false;
            }

            var winding = 0;
            for (var c = 0; c < contours.Count; c++)
            {
                var contour = contours[c];
                if (contour == null || contour.Count < 3)
                {
                    continue;
                }

                var n = contour.Count;
                for (var i = 0; i < n; i++)
                {
                    var a = contour[i];
                    var b = contour[(i + 1) % n];
                    if (a.Y <= y)
                    {
                        if (b.Y > y && (b.X - a.X) * (y - a.Y) - (x - a.X) * (b.Y - a.Y) > 0.0)
                        {
                            winding++;
                        }
                    }
                    else if (b.Y <= y && (b.X - a.X) * (y - a.Y) - (x - a.X) * (b.Y - a.Y) < 0.0)
                    {
                        winding--;
                    }
                }
            }

            return winding != 0;
        }

        public static double DistanceToContours(List<List<PointD>> contours, double x, double y)
        {
            var best = double.MaxValue;
            if (contours == null)
            {
                return best;
            }

            for (var c = 0; c < contours.Count; c++)
            {
                var contour = contours[c];
                if (contour == null || contour.Count < 2)
                {
                    continue;
                }

                var n = contour.Count;
                for (var i = 0; i < n; i++)
                {
                    var a = contour[i];
                    var b = contour[(i + 1) % n];
                    var dx = b.X - a.X;
                    var dy = b.Y - a.Y;
                    var len2 = dx * dx + dy * dy;
                    double t = len2 < 1e-18 ? 0.0 : ((x - a.X) * dx + (y - a.Y) * dy) / len2;
                    if (t < 0.0) t = 0.0;
                    if (t > 1.0) t = 1.0;
                    var px = a.X + dx * t;
                    var py = a.Y + dy * t;
                    var d = Math.Sqrt((x - px) * (x - px) + (y - py) * (y - py));
                    if (d < best) best = d;
                }
            }

            return best;
        }
    }
}
