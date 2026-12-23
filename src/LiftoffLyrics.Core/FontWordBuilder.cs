using System;
using System.Collections.Generic;
using System.Globalization;

namespace LiftoffLyrics.Core
{
    public sealed class LetterMeshInfo
    {
        public char Character;
        public int Vertices;
        public int Triangles;
    }

    public sealed class WordBuildResult
    {
        public SimpleMesh Mesh = new SimpleMesh();

        /// <summary>The outer glass tube and the bright gas tube of the new neon look.</summary>
        public SimpleMesh GlassMesh = new SimpleMesh();
        public SimpleMesh GasMesh = new SimpleMesh();

        /// <summary>The dark backing plate and standoffs, the soft wall shadow and the glow plane.</summary>
        public SimpleMesh PlateMesh = new SimpleMesh();
        public SimpleMesh ShadowMesh = new SimpleMesh();
        public SimpleMesh GlowMesh = new SimpleMesh();

        /// <summary>Letter-shaped glow used for drawing: silhouettes of each letter, never a rectangle.</summary>
        public SimpleMesh LetterGlowMesh = new SimpleMesh();

        /// <summary>Letter-shaped wall shadow used for drawing: again no whole-word rectangle.</summary>
        public SimpleMesh LetterShadowMesh = new SimpleMesh();

        public readonly List<LetterMeshInfo> Letters = new List<LetterMeshInfo>(8);
        public int MaterialCount = 1;

        /// <summary>Width of the laid-out text in metres, left edge at x = 0.</summary>
        public double Width;

        /// <summary>Height from the lowest descender to the highest cap, in metres.</summary>
        public double Height;

        public double MinX;
        public double MinY;
        public double MaxX;
        public double MaxY;

        /// <summary>The outline flattening used by every level, in font units.</summary>
        public double OutlineFlatness;

        /// <summary>Number of flattened contour points in the visible letters.</summary>
        public int OutlinePoints;

        /// <summary>New neon look numbers, printed by the checks and the report.</summary>
        public int GlassVertices;
        public int GasVertices;
        public int TubeSides;
        public double TubeRadius;
        public bool PlateIncluded;
        public bool ShadowIncluded;
        public int StandoffCount;
        public int GlowLayers;
        public double GlowStrength;
        public double PlateBackZ;
        public double PlateFrontZ;

        public int Triangles
        {
            get
            {
                if (GlassMesh != null && GasMesh != null && ReferenceEquals(Mesh, GlassMesh))
                {
                    return GlassMesh.TriangleCount + GasMesh.TriangleCount;
                }

                return Mesh.Triangles.Count / 3;
            }
        }
    }

    /// <summary>
    /// Builds one word from the font outlines. A glyph is built once per style, level and
    /// quality and cached in font units, so every word that uses the letter reuses it. All
    /// levels use the same flattened outline, so a level change keeps the word's shape. The
    /// word is one mesh with one material; the shadow, the depth copy and the halo are vertex
    /// coloured parts of that same mesh, so a word costs one draw call per layer.
    /// </summary>
    public static class FontWordBuilder
    {
        // 1.143.2: raised from 4000 because a single 9-13 letter Neon word needs about 5-7k
        // triangles with its two tubes; the old cap trimmed its last letters off.
        public const int MaxTriangles = 12000;
        /// <summary>Neon words keep a lower triangle target so the new look stays inside the frame budget.</summary>
        public const int NeonTrianglesBudget = 2600;
        public const double DefaultLineSpacing = 1.15;
        public const double TrackingShare = 0.04;
        public const double OutlineFlatness = 0.75;

        private const int MaxWordEntries = 128;
        private const int MaxGlyphEntries = 8192;

        private sealed class GlyphParts
        {
            public SimpleMesh Core;
            public SimpleMesh Glass;
            public SimpleMesh Gas;
            public SimpleMesh Silhouette;
            public SimpleMesh Glow;
            public double OutlineFlatness;
            public int OutlinePoints;
        }

        private static readonly object Gate = new object();
        private struct AdvanceKey : IEquatable<AdvanceKey>
        {
            public TrueTypeFont Font;
            public double Size;
            public char Character;

            public bool Equals(AdvanceKey other)
            {
                return ReferenceEquals(Font, other.Font) && Size == other.Size &&
                       Character == other.Character;
            }

            public override bool Equals(object obj)
            {
                return obj is AdvanceKey && Equals((AdvanceKey)obj);
            }

            public override int GetHashCode()
            {
                unchecked
                {
                    var hash = Font != null ? Font.GetHashCode() : 0;
                    hash = hash * 397 ^ Size.GetHashCode();
                    return hash * 397 ^ Character.GetHashCode();
                }
            }
        }

        private static readonly Dictionary<string, GlyphParts> Glyphs =
            new Dictionary<string, GlyphParts>(512);
        private static readonly Queue<string> GlyphOrder = new Queue<string>(512);
        private static readonly Dictionary<string, WordBuildResult> Words =
            new Dictionary<string, WordBuildResult>(128);
        private static readonly Queue<string> WordOrder = new Queue<string>(128);
        private static readonly Dictionary<string, int> WordQualities =
            new Dictionary<string, int>(128);
        private static readonly Queue<string> QualityOrder = new Queue<string>(128);
        private static readonly Dictionary<string, int> PointCounts = new Dictionary<string, int>(256);
        private static readonly Dictionary<AdvanceKey, double> Advances =
            new Dictionary<AdvanceKey, double>(256);
        private static readonly Queue<AdvanceKey> AdvanceOrder = new Queue<AdvanceKey>(256);
        private const int MaxAdvanceEntries = 2048;

        // 1.153.0: a small per-thread direct-mapped width cache. Candidate spots have
        // slightly different cap heights, so the shared dictionary missed and evicted on
        // almost every letter while holding its lock. Uncontended misses now reuse the
        // cached font-unit advance and only do a multiply; repeated sizes still hit.
        private const int FastAdvanceCount = 256;
        [ThreadStatic] private static AdvanceKey[] _fastAdvanceKeys;
        [ThreadStatic] private static double[] _fastAdvanceValues;
        [ThreadStatic] private static bool[] _fastAdvanceUsed;
        private static long _letterMeshBuilds;
        private static long _letterMeshReuses;
        private static long _widthHits;
        private static long _widthMisses;

        public static WordBuildResult Build(TrueTypeFont font, string text, WorldStyle style, double capHeight)
        {
            return Build(font, text, style, capHeight, DefaultLineSpacing, WordLodLevel.Close);
        }

        public static WordBuildResult Build(TrueTypeFont font, string text, WorldStyle style, double capHeight,
            double lineSpacing)
        {
            return Build(font, text, style, capHeight, lineSpacing, WordLodLevel.Close);
        }

        public static WordBuildResult Build(TrueTypeFont font, string text, WorldStyle style, double capHeight,
            WordLodLevel level)
        {
            return Build(font, text, style, capHeight, DefaultLineSpacing, level);
        }

        public static WordBuildResult Build(TrueTypeFont font, string text, WorldStyle style, double capHeight,
            double lineSpacing, WordLodLevel level)
        {
            return BuildVisible(font, text, int.MaxValue, style, capHeight, lineSpacing, level);
        }

        public static WordBuildResult BuildVisible(TrueTypeFont font, string text, int visibleChars,
            WorldStyle style, double capHeight)
        {
            return BuildVisible(font, text, visibleChars, style, capHeight, DefaultLineSpacing,
                WordLodLevel.Close);
        }

        public static WordBuildResult BuildVisible(TrueTypeFont font, string text, int visibleChars,
            WorldStyle style, double capHeight, double lineSpacing)
        {
            return BuildVisible(font, text, visibleChars, style, capHeight, lineSpacing, WordLodLevel.Close);
        }

        /// <summary>
        /// Build the first <paramref name="visibleChars"/> characters of <paramref name="text"/>.
        /// The hidden characters still take their place in the layout, so a bright prefix sits
        /// exactly over the same letters of the dim base.
        /// </summary>
        public static WordBuildResult BuildVisible(TrueTypeFont font, string text, int visibleChars,
            WorldStyle style, double capHeight, double lineSpacing, WordLodLevel level)
        {
            return BuildVisible(font, text, visibleChars, style, capHeight, lineSpacing, level,
                NeonLookSettings.Default);
        }

        /// <summary>The same build with the neon look settings (tube, glow, plate, shadow, quality).</summary>
        public static WordBuildResult BuildVisible(TrueTypeFont font, string text, int visibleChars,
            WorldStyle style, double capHeight, double lineSpacing, WordLodLevel level,
            NeonLookSettings look)
        {
            return BuildRange(font, text, 0, visibleChars, style, capHeight, lineSpacing, level, look);
        }

        /// <summary>
        /// 1.60.0: build only the characters in [fromChar, visibleChars) while the full text
        /// still takes its layout space. Used for the current-word bright layer.
        /// </summary>
        public static WordBuildResult BuildRange(TrueTypeFont font, string text, int fromChar, int visibleChars,
            WorldStyle style, double capHeight, double lineSpacing, WordLodLevel level,
            NeonLookSettings look)
        {
            if (font == null || string.IsNullOrEmpty(text) || capHeight <= 0.0 || style == WorldStyle.Off)
            {
                return new WordBuildResult();
            }

            if (lineSpacing <= 0.0)
            {
                lineSpacing = DefaultLineSpacing;
            }

            if (fromChar < 0)
            {
                fromChar = 0;
            }

            if (visibleChars < 0)
            {
                visibleChars = 0;
            }

            if (visibleChars > text.Length)
            {
                visibleChars = text.Length;
            }

            if (fromChar > text.Length)
            {
                fromChar = text.Length;
            }

            string key = Key(font, text, style, capHeight, lineSpacing, fromChar, visibleChars, level, look);
            lock (Gate)
            {
                WordBuildResult cached;
                if (Words.TryGetValue(key, out cached))
                {
                    return cached;
                }

                // One outline quality for every level and every word, so a level change or
                // a long word never changes the shape of a letter. Neon picks the quality
                // from a cheap point count, not a second mesh build. 1.142.0: the other
                // styles reuse the Close probe as the word when that is the level asked for.
                int quality;
                WordBuildResult result;
                if (style == WorldStyle.Neon)
                {
                    quality = NeonQualityFor(font, text, fromChar, visibleChars, capHeight, lineSpacing, look);
                    // 1.143.2: pick the level that fits the triangle cap before the build, so a
                    // long word keeps all its letters without building the mesh again and again.
                    var neonLevel = NeonLevelFor(font, text, fromChar, visibleChars, quality, level, look);
                    result = BuildOnce(font, text, fromChar, visibleChars, style, capHeight,
                        lineSpacing, quality, neonLevel, look);
                }
                else
                {
                    result = BuildMeasured(font, text, fromChar, visibleChars, style, capHeight,
                        lineSpacing, level, look, out quality);
                }

                // LED: keep the full dot grid at every distance. Stepping the grid down at
                // Mid or Far (or on a long line) drops dots off thin strokes, which reads as
                // missing parts. Only a word over the triangle cap steps the whole grid down,
                // so every letter stays whole and the grid stays even across the word.
                if (style == WorldStyle.Led)
                {
                    for (int d = 1; d >= 0 && result.Triangles > MaxTriangles; d--)
                    {
                        var coarse = BuildOnce(font, text, fromChar, visibleChars, style, capHeight,
                            lineSpacing, quality, level, look, d);
                        if (coarse.Triangles > 0 && coarse.Triangles < result.Triangles)
                        {
                            result = coarse;
                        }
                    }
                }

                // 1.143.2: long phrases often pass the triangle target at the Close level, and
                // trimming the mesh drops the last letters of the line. Retry the same letters
                // with a coarser level first (fewer tube sides, or a flat return for the box
                // styles), so every letter stays until the trim is really needed.
                if (style != WorldStyle.Led && result.Triangles > MaxTriangles && level != WordLodLevel.Far)
                {
                    var retryLevels = level == WordLodLevel.Close
                        ? new[] { WordLodLevel.Mid, WordLodLevel.Far }
                        : new[] { WordLodLevel.Far };
                    for (int r = 0; r < retryLevels.Length; r++)
                    {
                        var coarse = BuildOnce(font, text, fromChar, visibleChars, style, capHeight,
                            lineSpacing, quality, retryLevels[r], look);
                        if (coarse.Triangles > 0 && coarse.Triangles < result.Triangles)
                        {
                            result = coarse;
                        }

                        if (result.Triangles <= MaxTriangles)
                        {
                            break;
                        }
                    }
                }

                // A hard cap: even a pathological word can never exceed the budget.
                if (result.Triangles > MaxTriangles)
                {
                    if (style == WorldStyle.Neon && result.GlassMesh != null && result.GasMesh != null &&
                        ReferenceEquals(result.Mesh, result.GlassMesh))
                    {
                        int glassTris = result.GlassMesh.TriangleCount;
                        int gasTris = result.GasMesh.TriangleCount;
                        int total = glassTris + gasTris;
                        int keepGlass = total > 0 ? (int)((long)MaxTriangles * glassTris / total) : 0;
                        TrimTriangles(result.GlassMesh, keepGlass);
                        TrimTriangles(result.GasMesh, MaxTriangles - keepGlass);
                    }
                    else
                    {
                        TrimTriangles(result.Mesh, MaxTriangles);
                    }
                }

                if (style == WorldStyle.Neon)
                {
                    // Glass and gas were assembled from the cached split glyph meshes. Only a
                    // capped word needs a new split of the trimmed combined mesh.
                    if (result.GlassMesh == null || result.GlassMesh.Positions.Count == 0 ||
                        result.GasMesh == null || result.GasMesh.Positions.Count == 0 ||
                        result.GlassMesh.TriangleCount + result.GasMesh.TriangleCount != result.Triangles)
                    {
                        SimpleMesh glassMesh;
                        SimpleMesh gasMesh;
                        int glassCount;
                        int gasCount;
                        NeonSignLook.SplitParts(result.Mesh, out glassMesh, out gasMesh,
                            out glassCount, out gasCount);
                        result.GlassMesh = glassMesh;
                        result.GasMesh = gasMesh;
                    }

                    result.GlassVertices = result.GlassMesh.Positions.Count;
                    result.GasVertices = result.GasMesh.Positions.Count;
                }

                Words[key] = result;
                WordOrder.Enqueue(key);
                while (WordOrder.Count > MaxWordEntries)
                {
                    var old = WordOrder.Dequeue();
                    Words.Remove(old);
                }

                return result;
            }
        }

        /// <summary>Width of one line of a word in metres, matching the word builder's layout.</summary>
        public static double Measure(TrueTypeFont font, string word, double capHeight)
        {
            if (font == null || string.IsNullOrEmpty(word) || capHeight <= 0.0)
            {
                return 0.0;
            }

            double tracking = capHeight * TrackingShare;
            double width = 0.0;
            for (int i = 0; i < word.Length; i++)
            {
                char c = word[i];
                if (c == ' ')
                {
                    width += SpaceWidth(font, capHeight);
                    continue;
                }

                width += AdvanceWidth(font, c, capHeight);
            }

            // The builder adds tracking after every character and drops the last one, so a
            // space carries tracking too. The fitter must see the same width.
            if (word.Length > 1)
            {
                width += tracking * (word.Length - 1);
            }

            return width;
        }

        public static double SpaceWidth(TrueTypeFont font, double capHeight)
        {
            if (font == null || capHeight <= 0.0)
            {
                return 0.0;
            }

            return Math.Max(AdvanceWidth(font, ' ', capHeight), capHeight * 0.35);
        }

        /// <summary>One character's advance width, cached per font, size and character.</summary>
        private static double AdvanceWidth(TrueTypeFont font, char character, double capHeight)
        {
            var size = Math.Max(0.0001, capHeight);
            var key = new AdvanceKey { Font = font, Size = size, Character = character };
            var hash = unchecked((character * 397) ^ size.GetHashCode());
            if (font != null)
            {
                hash = unchecked(hash * 397 ^ font.GetHashCode());
            }

            var slot = hash & (FastAdvanceCount - 1);
            var keys = _fastAdvanceKeys;
            if (keys == null)
            {
                keys = new AdvanceKey[FastAdvanceCount];
                _fastAdvanceKeys = keys;
                _fastAdvanceValues = new double[FastAdvanceCount];
                _fastAdvanceUsed = new bool[FastAdvanceCount];
            }

            if (_fastAdvanceUsed[slot] && keys[slot].Equals(key))
            {
                System.Threading.Interlocked.Increment(ref _widthHits);
                return _fastAdvanceValues[slot];
            }

            var scale = size / Math.Max(1.0, font.CapHeightUnits);
            var width = font.AdvanceUnits(character) * scale;
            System.Threading.Interlocked.Increment(ref _widthMisses);
            keys[slot] = key;
            _fastAdvanceValues[slot] = width;
            _fastAdvanceUsed[slot] = true;
            return width;
        }

        /// <summary>
        /// Build every printable ASCII glyph for one style on a worker thread.
        /// With <paramref name="allQualities"/> the four outline qualities are warmed too,
        /// so a long word never builds its glyphs on the game frame.
        /// </summary>
        public static int Warm(TrueTypeFont font, WorldStyle style)
        {
            return Warm(font, style, false);
        }

        public static int Warm(TrueTypeFont font, WorldStyle style, bool allQualities)
        {
            if (font == null || style == WorldStyle.Off)
            {
                return 0;
            }

            int before;
            lock (Gate)
            {
                before = Glyphs.Count;
            }

            var lastQuality = allQualities ? 3 : 0;
            for (int code = 32; code <= 126; code++)
            {
                if (code == ' ')
                {
                    continue;
                }

                lock (Gate)
                {
                    for (int q = 0; q <= lastQuality; q++)
                    {
                        GetGlyph(font, (char)code, style, WordLodLevel.Close, q, NeonLookSettings.Default);
                        if (q == 0)
                        {
                            // 1.143.0: only the default quality warms every level. The other
                            // outline qualities are built on demand, so the warm-up stays small.
                            GetGlyph(font, (char)code, style, WordLodLevel.Mid, q, NeonLookSettings.Default);
                            GetGlyph(font, (char)code, style, WordLodLevel.Far, q, NeonLookSettings.Default);
                        }
                    }
                }
            }

            lock (Gate)
            {
                return Glyphs.Count - before;
            }
        }

        /// <summary>
        /// Warm the neon glyph cache for every outline quality, so a timing check measures
        /// word assembly and not first-time glyph construction.
        /// </summary>
        public static int WarmNeon(TrueTypeFont font, string text, double capHeight, double lineSpacing,
            NeonLookSettings look)
        {
            if (font == null || string.IsNullOrEmpty(text) || capHeight <= 0.0)
            {
                return 0;
            }

            var before = 0;
            lock (Gate)
            {
                before = Glyphs.Count;
                for (int i = 0; i < text.Length; i++)
                {
                    char c = text[i];
                    if (c == '\n' || c == '\r' || char.IsWhiteSpace(c))
                    {
                        continue;
                    }

                    for (int q = 0; q <= 3; q++)
                    {
                        GetGlyph(font, c, WorldStyle.Neon, WordLodLevel.Close, q, look);
                    }
                }

                return Glyphs.Count - before;
            }
        }

        /// <summary>Drop only built words, keeping the warm glyph cache for repeat timings.</summary>
        public static void ClearWordCache()
        {
            lock (Gate)
            {
                Words.Clear();
                WordOrder.Clear();
                WordQualities.Clear();
                QualityOrder.Clear();
                PointCounts.Clear();
            }
        }

        public static void ClearCache()
        {
            lock (Gate)
            {
                Glyphs.Clear();
                GlyphOrder.Clear();
                Words.Clear();
                WordOrder.Clear();
                WordQualities.Clear();
                QualityOrder.Clear();
                PointCounts.Clear();
                Advances.Clear();
                AdvanceOrder.Clear();
                _fastAdvanceKeys = null;
                _fastAdvanceValues = null;
                _fastAdvanceUsed = null;
                _letterMeshBuilds = 0;
                _letterMeshReuses = 0;
                _widthHits = 0;
                _widthMisses = 0;
            }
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

        /// <summary>One mesh is built per unique letter and style/level/quality, then reused.</summary>
        public static long LetterMeshBuilds
        {
            get { lock (Gate) { return _letterMeshBuilds; } }
        }

        public static long LetterMeshReuses
        {
            get { lock (Gate) { return _letterMeshReuses; } }
        }

        public static int LetterMeshes
        {
            get { lock (Gate) { return Glyphs.Count; } }
        }

        /// <summary>Letter advance widths read from the per-font-size cache.</summary>
        public static long WidthCacheHits
        {
            get { lock (Gate) { return _widthHits; } }
        }

        public static long WidthCacheMisses
        {
            get { lock (Gate) { return _widthMisses; } }
        }

        public static void ResetPerfCounters()
        {
            lock (Gate)
            {
                _fastAdvanceKeys = null;
                _fastAdvanceValues = null;
                _fastAdvanceUsed = null;
                _letterMeshBuilds = 0;
                _letterMeshReuses = 0;
                _widthHits = 0;
                _widthMisses = 0;
            }
        }

        public static int CachedWords
        {
            get
            {
                lock (Gate)
                {
                    return Words.Count;
                }
            }
        }

        /// <summary>
        /// Pick one outline quality for the word from the Close level, which has the most
        /// triangles. Mid and Far then use the same outline, so a level change never changes
        /// the shape of a letter.
        /// </summary>
        private static int NeonQualityFor(TrueTypeFont font, string text, int fromChar, int visibleChars,
            double capHeight, double lineSpacing, NeonLookSettings look)
        {
            string key = "neon|" + FontKey(font) + "|" + capHeight.ToString("0.000") + "|" +
                         lineSpacing.ToString("0.000") + "|" + fromChar + "-" + visibleChars + "|" + look.Key +
                         "|" + text;
            int cached;
            if (WordQualities.TryGetValue(key, out cached))
            {
                return cached;
            }

            var profile = look.Profile;
            var chosen = 3;
            var shown = Math.Min(text.Length, Math.Max(0, visibleChars));
            for (var q = 0; q <= 3; q++)
            {
                var flatness = q == 0 ? OutlineFlatness : Flatness(q);
                var points = 0;
                for (var c = Math.Max(0, fromChar); c < shown; c++)
                {
                    var ch = text[c];
                    if (ch == '\n' || ch == '\r' || char.IsWhiteSpace(ch))
                    {
                        continue;
                    }

                    var countKey = FontKey(font) + "|" + (int)ch + "|" + q;
                    int count;
                    if (!PointCounts.TryGetValue(countKey, out count))
                    {
                        GlyphOutline counted;
                        count = font.TryGetGlyph(ch, out counted)
                            ? CountPoints(counted.FlattenedContours(flatness)) : 0;
                        if (PointCounts.Count > 4096)
                        {
                            PointCounts.Clear();
                        }

                        PointCounts[countKey] = count;
                    }

                    points += count;
                }

                // Both tubes (glass and gas), two triangles per segment, and the rounded
                // corner points at the Close level decide the triangle count.
                var estimate = 4 * profile.TubeSides * (profile.JointSteps + 1) * points;
                if (estimate <= NeonTrianglesBudget)
                {
                    chosen = q;
                    break;
                }
            }

            WordQualities[key] = chosen;
            QualityOrder.Enqueue(key);
            while (QualityOrder.Count > MaxWordEntries)
            {
                var old = QualityOrder.Dequeue();
                WordQualities.Remove(old);
            }

            return chosen;
        }

        /// <summary>
        /// Pick the outline quality for a non-Neon word. The Close probe of the chosen
        /// quality is returned as the word itself, so a cold word is built once and not twice.
        /// </summary>
        private static WordBuildResult BuildMeasured(TrueTypeFont font, string text, int fromChar,
            int visibleChars, WorldStyle style, double capHeight, double lineSpacing, WordLodLevel level,
            NeonLookSettings look, out int quality)
        {
            string key = FontKey(font) + "|" + (int)style + "|" + capHeight.ToString("0.000") + "|" +
                         lineSpacing.ToString("0.000") + "|" + fromChar + "-" + visibleChars + "|" +
                         (style == WorldStyle.Neon ? look.Key : "old") + "|" + text;
            if (style == WorldStyle.Led)
            {
                // LED dots sample the glyph fill at cell centres. A coarser outline moves
                // those centres off the curves and drops corner dots, so every LED word and
                // bright prefix uses the same full outline, whatever its length or level.
                quality = 0;
            }
            else if (!WordQualities.TryGetValue(key, out quality))
            {
                // 1.143.0: choose the quality from the outline point count instead of
                // building whole probe words. A cold word is now built once, not up to five
                // times, so a new word no longer stalls the frame.
                quality = 3;
                for (int q = 0; q <= 3; q++)
                {
                    if (EstimateTriangles(font, text, fromChar, visibleChars, q) <= MaxTriangles || q == 3)
                    {
                        quality = q;
                        break;
                    }
                }

                WordQualities[key] = quality;
                QualityOrder.Enqueue(key);
                while (QualityOrder.Count > MaxWordEntries)
                {
                    WordQualities.Remove(QualityOrder.Dequeue());
                }
            }

            var result = BuildOnce(font, text, fromChar, visibleChars, style, capHeight, lineSpacing,
                quality, level, look);
            // 1.143.1: the estimate is conservative, but if a word still lands over the
            // budget, step down the outline quality instead of cutting the last letters off
            // the mesh. Trimming is only the final hard cap for a pathological word.
            if (style != WorldStyle.Led && result.Triangles > MaxTriangles && quality < 3)
            {
                for (int q = quality + 1; q <= 3; q++)
                {
                    var next = BuildOnce(font, text, fromChar, visibleChars, style, capHeight,
                        lineSpacing, q, level, look);
                    if (next.Triangles <= MaxTriangles || q == 3)
                    {
                        quality = q;
                        result = next;
                        WordQualities[key] = quality;
                        break;
                    }
                }
            }

            return result;
        }

        /// <summary>
        /// 1.143.2: the detail level a Neon word needs to stay under the triangle cap. The
        /// tube count is about eight triangles per outline point per tube side, so a quick
        /// point count picks Close, Mid or Far without building the mesh first.
        /// </summary>
        private static WordLodLevel NeonLevelFor(TrueTypeFont font, string text, int fromChar,
            int visibleChars, int quality, WordLodLevel level, NeonLookSettings look)
        {
            if (level == WordLodLevel.Far)
            {
                return level;
            }

            var profile = look.Profile;
            int sidesClose = Math.Max(3, profile.TubeSides);
            int sidesMid = Math.Max(3, profile.TubeSides - 1);
            if (level == WordLodLevel.Mid && sidesMid == sidesClose)
            {
                return level;
            }

            double flatness = quality == 0 ? OutlineFlatness : Flatness(quality);
            int points = 0;
            int end = Math.Min(text.Length, Math.Max(fromChar, visibleChars));
            for (int i = Math.Max(0, fromChar); i < end; i++)
            {
                char c = text[i];
                if (c == '\n' || c == '\r' || c == ' ')
                {
                    continue;
                }

                GlyphOutline outlineGlyph;
                if (font.TryGetGlyph(c, out outlineGlyph))
                {
                    points += CountPoints(outlineGlyph.FlattenedContours(flatness));
                }
            }

            if (level == WordLodLevel.Close && (long)points * 8 * sidesClose <= MaxTriangles)
            {
                return WordLodLevel.Close;
            }

            if ((long)points * 8 * sidesMid <= MaxTriangles)
            {
                return WordLodLevel.Mid;
            }

            return WordLodLevel.Far;
        }

        /// <summary>Cheap triangle guess for one quality, from the flattened outline points.</summary>
        private static int EstimateTriangles(TrueTypeFont font, string text, int fromChar, int visibleChars,
            int quality)
        {
            double flatness = quality == 0 ? OutlineFlatness : Flatness(quality);
            int points = 0;
            int rows = 1;
            int end = Math.Min(text.Length, Math.Max(fromChar, visibleChars));
            for (int i = Math.Max(0, fromChar); i < end; i++)
            {
                char c = text[i];
                if (c == '\n')
                {
                    rows++;
                    continue;
                }

                if (c == ' ' || c == '\r')
                {
                    continue;
                }

                GlyphOutline outlineGlyph;
                if (font.TryGetGlyph(c, out outlineGlyph))
                {
                    points += CountPoints(outlineGlyph.FlattenedContours(flatness));
                }
            }

            // Every non-Neon glyph is appended three times: two dark shadow copies and the
            // main copy. 1.143.4: each letter now has a chamfer ring and a trim ring too, so
            // the box styles cost more triangles per outline point. Channel adds a back
            // plate, rails and tabs for each row. A conservative guess keeps long phrases
            // inside the cap so the last letters are never cut off.
            return points * 22 + rows * 100;
        }

        private static WordBuildResult BuildOnce(TrueTypeFont font, string text, int fromChar, int visibleChars,
            WorldStyle style, double capHeight, double lineSpacing, int quality, WordLodLevel level,
            NeonLookSettings look, int ledDetail = -1)
        {
            var result = new WordBuildResult();
            double capUnits = Math.Max(1.0, font.CapHeightUnits);
            double scale = capHeight / capUnits;
            double tracking = capHeight * TrackingShare;
            double space = SpaceWidth(font, capHeight);
            // 1.156.21: a wrapped row always keeps a real gap under the row above, even
            // at the lowest row-spacing setting.
            double rowStep = capHeight * Math.Max(lineSpacing, LetterRow.MinRowSpacing);
            var profile = look.Profile;
            var neonWallZ = Math.Max(0.0005, capHeight * 0.0020);
            var shadowFront = style == WorldStyle.Neon && look.Shadow ? new SimpleMesh() : null;
            var letterShadow = style == WorldStyle.Neon && look.Shadow ? new SimpleMesh() : null;
            var letterGlow = style == WorldStyle.Neon && look.CleanGlow > 0.0 ? new SimpleMesh() : null;
            var tubeRadiusMetres = look.CleanThickness * capHeight;
            var neonTubeZ = style == WorldStyle.Neon
                ? (look.Plate
                    ? NeonPlateRules.TubeCenterZ(capHeight, tubeRadiusMetres)
                    : tubeRadiusMetres)
                : 0.0;
            // Letter shadow sits on the plate face (or the wall when there is no plate);
            // the letter glow sits just in front of the tubes so it reads as a halo.
            var letterShadowZ = look.Plate
                ? NeonPlateRules.StandoffDepth(capHeight) + NeonPlateRules.PlateDepth(capHeight) + 0.0003
                : neonWallZ + 0.0002;
            var letterGlowZ = neonTubeZ + tubeRadiusMetres + 0.0006;

            var back = new SimpleMesh();
            var front = new SimpleMesh();
            var glassFront = style == WorldStyle.Neon ? new SimpleMesh() : null;
            var gasFront = style == WorldStyle.Neon ? new SimpleMesh() : null;
            var rowMin = new List<double>(4);
            var rowMax = new List<double>(4);
            var rowBaseline = new List<double>(4);
            double xCursor = 0.0;
            double yCursor = 0.0;
            double minX = double.MaxValue;
            double maxX = double.MinValue;
            double minY = double.MaxValue;
            double maxY = double.MinValue;
            double layoutWidth = 0.0;
            int visibleLetters = 0;
            int outlinePoints = 0;
            double outlineFlatness = 0.0;
            int row = 0;
            EnsureRow(rowMin, rowMax, rowBaseline, row, yCursor);

            // 1.156.38: reserve the final word mesh size once before the glyph loop. Append
            // otherwise grows every list again for each letter, which copies the earlier
            // vertices and allocates several times the final mesh as garbage.
            if (style == WorldStyle.Neon)
            {
                int glassVertices = 0, glassTriangles = 0;
                int gasVertices = 0, gasTriangles = 0;
                int coreVertices = 0, coreTriangles = 0;
                int silhouetteVertices = 0, silhouetteTriangles = 0;
                int glowVertices = 0, glowTriangles = 0;
                int copies = Math.Max(1, profile.ShadowCopies);
                int reserveEnd = Math.Min(text.Length, Math.Max(fromChar, visibleChars));
                for (int i = Math.Max(0, fromChar); i < reserveEnd; i++)
                {
                    char c = text[i];
                    if (c == '\n' || c == ' ')
                    {
                        continue;
                    }

                    GlyphOutline reserveGlyph;
                    if (!font.TryGetGlyph(c, out reserveGlyph))
                    {
                        continue;
                    }

                    var parts = GetGlyph(font, c, style, level, quality, look, ledDetail);
                    if (parts.Glass != null && parts.Gas != null)
                    {
                        glassVertices += parts.Glass.Positions.Count;
                        glassTriangles += parts.Glass.TriangleCount;
                        gasVertices += parts.Gas.Positions.Count;
                        gasTriangles += parts.Gas.TriangleCount;
                    }
                    else if (parts.Core != null)
                    {
                        coreVertices += parts.Core.Positions.Count;
                        coreTriangles += parts.Core.TriangleCount;
                    }

                    if (look.Shadow && parts.Silhouette != null && parts.Silhouette.Positions.Count > 0)
                    {
                        silhouetteVertices += parts.Silhouette.Positions.Count * copies;
                        silhouetteTriangles += parts.Silhouette.TriangleCount * copies;
                    }

                    if (letterGlow != null && parts.Glow != null && parts.Glow.Positions.Count > 0)
                    {
                        glowVertices += parts.Glow.Positions.Count;
                        glowTriangles += parts.Glow.TriangleCount;
                    }
                }

                if (glassFront != null) glassFront.Reserve(glassVertices, glassTriangles);
                if (gasFront != null) gasFront.Reserve(gasVertices, gasTriangles);
                front.Reserve(coreVertices, coreTriangles);
                if (shadowFront != null)
                {
                    shadowFront.Reserve(silhouetteVertices + copies * 4, silhouetteTriangles + copies * 2);
                }
                if (letterShadow != null) letterShadow.Reserve(silhouetteVertices, silhouetteTriangles);
                if (letterGlow != null) letterGlow.Reserve(glowVertices, glowTriangles);
            }

            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c == '\n')
                {
                    layoutWidth = Math.Max(layoutWidth, xCursor);
                    row++;
                    xCursor = 0.0;
                    yCursor -= rowStep;
                    EnsureRow(rowMin, rowMax, rowBaseline, row, yCursor);
                    continue;
                }

                if (c == ' ')
                {
                    xCursor += space + tracking;
                    continue;
                }

                GlyphOutline glyph;
                double advance = font.AdvanceUnits(c) * scale;
                if (!font.TryGetGlyph(c, out glyph))
                {
                    xCursor += advance + tracking;
                    continue;
                }

                if (i >= fromChar && i < visibleChars)
                {
                    var parts = GetGlyph(font, c, style, level, quality, look, ledDetail);
                    outlineFlatness = parts.OutlineFlatness;
                    outlinePoints += parts.OutlinePoints;
                    double x = xCursor - glyph.XMin * scale;
                    double y = yCursor;

                    if (style == WorldStyle.Neon)
                    {
                        // Glass tube and bright gas tube only: the shadow, glow, plate and
                        // standoffs are separate meshes from the same word bounds.
                        // Split glyph meshes are cached, so a word only copies each vertex once.
                        if (parts.Glass != null && parts.Gas != null)
                        {
                            FontMeshBuilder.Append(glassFront, parts.Glass, x, y, neonTubeZ, scale);
                            FontMeshBuilder.Append(gasFront, parts.Gas, x, y, neonTubeZ, scale);
                        }
                        else
                        {
                            FontMeshBuilder.Append(front, parts.Core, x, y, neonTubeZ, scale);
                        }
                        if (look.Shadow && parts.Silhouette != null && parts.Silhouette.Positions.Count > 0)
                        {
                            var copies = Math.Max(1, profile.ShadowCopies);
                            for (var copy = 0; copy < copies; copy++)
                            {
                                var dx = capHeight * (0.008 + copy * 0.006);
                                var dy = -capHeight * (0.010 + copy * 0.005);
                                var alpha = (float)(0.24 / (copy + 1));
                                FontMeshBuilder.Append(shadowFront, parts.Silhouette, x + dx, y + dy,
                                    neonWallZ + 0.0002, scale, new ColorRGBA(0.0f, 0.0f, 0.0f, alpha));
                                if (letterShadow != null)
                                {
                                    FontMeshBuilder.Append(letterShadow, parts.Silhouette, x + dx, y + dy,
                                        letterShadowZ, scale, new ColorRGBA(0.0f, 0.0f, 0.0f, alpha));
                                }
                            }
                        }

                        if (letterGlow != null && parts.Glow != null && parts.Glow.Positions.Count > 0)
                        {
                            // 1.156.23: the glow is a soft band around the tube, with zero alpha at
                            // its outer edge, so it has no hard or square edge at any size.
                            FontMeshBuilder.Append(letterGlow, parts.Glow, x, y, letterGlowZ, scale);
                        }
                    }
                    else
                    {
                        // 1.156.24: shadow copies drop with distance (2/1/0), and LED dot
                        // modules carry their own dark returns with no offset shadow copy.
                        if (style != WorldStyle.Led && (quality < 2 || text.Length <= 32))
                        {
                            if (level == WordLodLevel.Close)
                            {
                                FontMeshBuilder.Append(front, parts.Core, x + 0.02 * capHeight,
                                    y - 0.02 * capHeight, -0.01 * capHeight, scale,
                                    new ColorRGBA(0.04f, 0.05f, 0.06f, 0.35f));
                                FontMeshBuilder.Append(front, parts.Core, x, y, -0.014 * capHeight, scale,
                                    new ColorRGBA(0.02f, 0.02f, 0.03f, 0.48f));
                            }
                            else if (level == WordLodLevel.Mid)
                            {
                                FontMeshBuilder.Append(front, parts.Core, x + 0.02 * capHeight,
                                    y - 0.02 * capHeight, -0.01 * capHeight, scale,
                                    new ColorRGBA(0.04f, 0.05f, 0.06f, 0.35f));
                            }
                        }

                        FontMeshBuilder.Append(front, parts.Core, x, y, 0.0, scale);
                    }

                    result.Letters.Add(new LetterMeshInfo
                    {
                        Character = c,
                        Vertices = parts.Core.VertexCount,
                        Triangles = parts.Core.TriangleCount
                    });
                    visibleLetters++;

                    double left = xCursor;
                    double right = xCursor + advance;
                    double top = yCursor + glyph.YMax * scale;
                    double bottom = yCursor + glyph.YMin * scale;
                    if (left < minX) minX = left;
                    if (right > maxX) maxX = right;
                    if (top > maxY) maxY = top;
                    if (bottom < minY) minY = bottom;
                    if (right > rowMax[row]) rowMax[row] = right;
                    if (left < rowMin[row]) rowMin[row] = left;
                }

                xCursor += advance + tracking;
            }

            layoutWidth = Math.Max(layoutWidth, xCursor > 0.0 ? xCursor - tracking : 0.0);

            if (style == WorldStyle.Channel && level != WordLodLevel.Far &&
                layoutWidth > 0.0 && visibleLetters > 0)
            {
                AddChannelBack(back, rowMin, rowMax, rowBaseline, capHeight);
            }

            if (style == WorldStyle.Neon && back.Positions.Count == 0)
            {
                if (glassFront != null && glassFront.Positions.Count > 0 &&
                    gasFront != null && gasFront.Positions.Count > 0)
                {
                    result.GlassMesh = glassFront;
                    result.GasMesh = gasFront;
                    // The renderer binds the glass and gas meshes directly. Mesh points at the
                    // glass part so a word does not copy every vertex a second time.
                    result.Mesh = glassFront;
                }
                else
                {
                    result.Mesh = front;
                }
            }
            else
            {
                var mesh = new SimpleMesh();
                FontMeshBuilder.Append(mesh, back, 0, 0, 0, 1.0);
                FontMeshBuilder.Append(mesh, front, 0, 0, 0, 1.0);
                result.Mesh = mesh;
            }
            result.Width = layoutWidth;
            result.MinX = minX == double.MaxValue ? 0.0 : minX;
            result.MaxX = maxX == double.MinValue ? layoutWidth : maxX;
            result.MinY = minY == double.MaxValue ? 0.0 : minY;
            result.MaxY = maxY == double.MinValue ? 0.0 : maxY;
            result.Height = result.MaxY - result.MinY;
            result.OutlineFlatness = outlineFlatness;
            result.OutlinePoints = outlinePoints;
            if (style == WorldStyle.Neon)
            {
                result.LetterGlowMesh = letterGlow ?? new SimpleMesh();
                result.LetterShadowMesh = letterShadow ?? new SimpleMesh();
                result.TubeRadius = tubeRadiusMetres;
                result.TubeSides = level == WordLodLevel.Close
                    ? profile.TubeSides
                    : (level == WordLodLevel.Mid ? Math.Max(3, profile.TubeSides - 1) : 3);
                result.GlowLayers = profile.GlowLayers;
                result.GlowStrength = look.CleanGlow;
                if (look.Plate)
                {
                    int standoffs;
                    double wallZ;
                    double backZ;
                    double frontZ;
                    result.PlateMesh = NeonSignLook.BuildHardware(result.MinX, result.MinY, result.MaxX,
                        result.MaxY, capHeight, profile, out standoffs, out wallZ, out backZ, out frontZ);
                    result.StandoffCount = standoffs;
                    result.PlateIncluded = result.PlateMesh.Positions.Count > 0;
                    result.PlateBackZ = backZ;
                    result.PlateFrontZ = frontZ;
                }

                if (look.Shadow && shadowFront != null)
                {
                    var copies = Math.Max(1, profile.ShadowCopies);
                    var margin = NeonPlateRules.PlateMargin(capHeight);
                    for (var copy = 0; copy < copies; copy++)
                    {
                        var grow = copy * capHeight * 0.012;
                        var dx = capHeight * (0.008 + copy * 0.006);
                        var dy = -capHeight * (0.010 + copy * 0.005);
                        var alpha = (float)(0.24 / (copy + 1));
                        FontMeshBuilder.AppendQuad(shadowFront, result.MinX - margin - grow + dx,
                            result.MinY - margin - grow + dy, result.MaxX + margin + grow + dx,
                            result.MaxY + margin + grow + dy, neonWallZ,
                            new ColorRGBA(0.0f, 0.0f, 0.0f, alpha));
                    }

                    result.ShadowMesh = shadowFront;
                    result.ShadowIncluded = result.ShadowMesh.Positions.Count > 0;
                }

                if (look.CleanGlow > 0.0)
                {
                    result.GlowMesh = NeonSignLook.BuildGlow(result.MinX, result.MinY, result.MaxX,
                        result.MaxY, capHeight, profile, look.CleanGlow);
                }
            }

            return result;
        }

        private static void AppendGrown(SimpleMesh target, SimpleMesh source, double x, double y, double z,
            double scale, double grow, ColorRGBA colour)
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
            FontMeshBuilder.Append(target, source, ox, oy, z, scale * grow, colour);
        }

        private static void AddChannelBack(SimpleMesh back, List<double> rowMin, List<double> rowMax,
            List<double> rowBaseline, double capHeight)
        {
            double depth = 0.06 * capHeight;
            double standOff = 0.03 * capHeight;
            double zBack = -(depth + standOff);
            double zFront = zBack - 0.01 * capHeight;

            // The inner back plate sits behind the rails and the letters. Each depth has its
            // own z, so the face, the return and the plate never share a face and never flicker.
            double zPlateFront = zBack - 0.020 * capHeight;
            double zPlateBack = zBack - 0.030 * capHeight;
            double railHeight = 0.04 * capHeight;
            double tabWidth = 0.07 * capHeight;
            double tabPad = 0.02 * capHeight;
            double zTabFront = zBack + 0.030 * capHeight;
            double zTabBack = zBack + 0.005 * capHeight;

            for (int r = 0; r < rowMin.Count; r++)
            {
                if (rowMax[r] <= rowMin[r])
                {
                    continue;
                }

                double left = rowMin[r] - 0.05 * capHeight;
                double right = rowMax[r] + 0.05 * capHeight;
                double baseline = rowBaseline[r];

                // A soft wall halo: three flat layers, fainter as they grow. One set per row,
                // not one mesh or one quad per letter.
                double[] pad = new double[] { 0.15, 0.30, 0.45 };
                float[] alpha = new float[] { 0.10f, 0.06f, 0.03f };
                for (int i = 0; i < pad.Length; i++)
                {
                    double grow = pad[i] * capHeight;
                    FontMeshBuilder.AppendQuad(back, left - grow, baseline - grow,
                        right + grow, baseline + capHeight + grow, zFront - 0.001 * capHeight * (i + 1),
                        new ColorRGBA(1f, 1f, 1f, alpha[i]));
                }

                // The inner back plate: a dark board behind the returns.
                FontMeshBuilder.AppendBox(back, left, baseline, right, baseline + capHeight,
                    zPlateFront, zPlateBack, new ColorRGBA(0.13f, 0.15f, 0.19f, 1f));

                // Two rails behind the row, as a channel sign is mounted.
                FontMeshBuilder.AppendBox(back, left, baseline + 0.20 * capHeight,
                    right, baseline + 0.20 * capHeight + railHeight, zBack, zFront,
                    new ColorRGBA(0.16f, 0.16f, 0.18f, 1f));
                FontMeshBuilder.AppendBox(back, left, baseline + 0.76 * capHeight,
                    right, baseline + 0.76 * capHeight + railHeight, zBack, zFront,
                    new ColorRGBA(0.16f, 0.16f, 0.18f, 1f));

                // Mounting tabs on both rails, at the two ends of the row.
                for (int rail = 0; rail < 2; rail++)
                {
                    double railY = baseline + (rail == 0 ? 0.20 : 0.76) * capHeight;
                    for (int tab = 0; tab < 2; tab++)
                    {
                        double tabX = tab == 0 ? left : right - tabWidth;
                        FontMeshBuilder.AppendBox(back, tabX, railY - tabPad,
                            tabX + tabWidth, railY + railHeight + tabPad, zTabFront, zTabBack,
                            new ColorRGBA(0.52f, 0.54f, 0.58f, 1f));
                    }
                }
            }
        }

        private static void EnsureRow(List<double> min, List<double> max, List<double> baseline, int row,
            double y)
        {
            while (min.Count <= row)
            {
                min.Add(double.MaxValue);
                max.Add(double.MinValue);
                baseline.Add(y);
            }
        }

        private static GlyphParts GetGlyph(TrueTypeFont font, char character, WorldStyle style,
            WordLodLevel level, int quality, NeonLookSettings look, int ledDetail = -1)
        {
            string lookKey = style == WorldStyle.Neon ? look.Key : "old";
            var keyLevel = style == WorldStyle.Led ? WordLodLevel.Close : level;
            string key = FontKey(font) + "|" + (int)style + "|" + (int)character + "|" +
                         (int)keyLevel + "|" + quality + "|" + lookKey + "|" +
                         (style == WorldStyle.Led ? ledDetail : 0);
            GlyphParts parts;
            if (Glyphs.TryGetValue(key, out parts))
            {
                _letterMeshReuses++;
                return parts;
            }

            double capUnits = Math.Max(1.0, font.CapHeightUnits);
            double flatness = quality == 0 ? OutlineFlatness : Flatness(quality);
            var profile = look.Profile;
            int segments = style == WorldStyle.Neon
                ? (level == WordLodLevel.Close ? profile.TubeSides
                    : (level == WordLodLevel.Mid ? Math.Max(3, profile.TubeSides - 1) : 3))
                : (level == WordLodLevel.Close ? 5 : 3);
            var glyph = font.GetGlyph(character);
            var flat = glyph.FlattenedContours(flatness);
            if (quality >= 2 && style != WorldStyle.Neon && style != WorldStyle.Led)
            {
                // Very long lines use the coarsest outline quality. Drop nearly straight
                // points too, so every one of the 187 letters fits the triangle cap whole.
                double size = Math.Min(glyph.XMax - glyph.XMin, glyph.YMax - glyph.YMin);
                flat = SimplifyContours(flat, Math.Max(0.5, 0.04 * size));
            }

            parts = new GlyphParts();
            parts.OutlineFlatness = flatness;
            parts.OutlinePoints = CountPoints(flat);
            switch (style)
            {
                case WorldStyle.Neon:
                {
                    // Round tube at every level, with the same tube size across the word.
                    // The old flat radius was BuildNeon(flat, 0.05 * capUnits, segments); the
                    // new look uses the configured tube thickness and round joints.
                    var radius = Math.Max(0.004, look.CleanThickness) * capUnits;
                    var jointSteps = level == WordLodLevel.Far ? 1 : profile.JointSteps;
                    parts.Core = FontMeshBuilder.BuildNeon(flat, radius, segments, ColorRGBA.White, true,
                        jointSteps);
                    int splitGlass;
                    int splitGas;
                    NeonSignLook.SplitParts(parts.Core, out parts.Glass, out parts.Gas,
                        out splitGlass, out splitGas);
                    parts.Silhouette = NeonSignLook.BuildSilhouette(flat);
                    parts.Glow = new SimpleMesh();
                    if (look.CleanGlow > 0.0)
                    {
                        var layers = Math.Max(1, profile.GlowLayers);
                        for (var layer = 0; layer < layers; layer++)
                        {
                            // 1.155.0: glow strength is applied once, by the halo material in
                            // NeonSign.ApplyColours. Baking it here as well squared the setting
                            // in font mode (0.5 gave 0.25x glow, 2.0 gave 4x).
                            var alpha = (float)(0.26 / (layer + 1));
                            var reach = (NeonSignLook.SoftGlowWidth +
                                         layer * NeonSignLook.SoftGlowWidthStep) * capUnits;
                            NeonSignLook.AppendSoftGlow(parts.Glow, flat, radius, reach, alpha);
                        }
                    }
                    break;
                }
                case WorldStyle.Channel:
                    if (level == WordLodLevel.Far || quality >= 2)
                    {
                        parts.Core = FontMeshBuilder.BuildFlatReturn(flat, 0.06 * capUnits,
                            new ColorRGBA(0.98f, 0.99f, 1f, 1f),
                            new ColorRGBA(0.16f, 0.18f, 0.23f, 1f));
                    }
                    else
                    {
                        parts.Core = FontMeshBuilder.BuildChannel(flat, 0.06 * capUnits, segments,
                            level == WordLodLevel.Close);
                    }
                    break;
                case WorldStyle.Block:
                    if (level == WordLodLevel.Far || quality >= 2)
                    {
                        parts.Core = FontMeshBuilder.BuildFlatReturn(flat, 0.08 * capUnits,
                            ColorRGBA.White, new ColorRGBA(0.76f, 0.79f, 0.84f, 1f));
                    }
                    else
                    {
                        parts.Core = FontMeshBuilder.BuildBlock(flat, 0.08 * capUnits, segments,
                            level == WordLodLevel.Close);
                    }
                    break;
                case WorldStyle.Led:
                {
                    // The full dot grid at every distance and outline quality. A coarser grid
                    // skips thin strokes and makes letters look like they lost parts; the
                    // word-level fallback only lowers this when the triangle cap needs it.
                    var dotDetail = ledDetail >= 0 ? ledDetail : 2;
                    parts.Core = FontMeshBuilder.BuildLed(flat, 0.03 * capUnits, segments, capUnits,
                        dotDetail);
                    break;
                }
                case WorldStyle.Metal:
                    if (level == WordLodLevel.Far || quality >= 2)
                    {
                        parts.Core = FontMeshBuilder.BuildFlatReturn(flat, 0.22 * capUnits,
                            new ColorRGBA(0.86f, 0.89f, 0.94f, 1f),
                            new ColorRGBA(0.42f, 0.46f, 0.54f, 1f));
                    }
                    else
                    {
                        parts.Core = FontMeshBuilder.BuildMetal(flat, 0.22 * capUnits, segments,
                            level == WordLodLevel.Close);
                    }
                    break;
                default:
                    parts.Core = new SimpleMesh();
                    break;
            }

            Glyphs[key] = parts;
            _letterMeshBuilds++;
            GlyphOrder.Enqueue(key);
            while (GlyphOrder.Count > MaxGlyphEntries)
            {
                Glyphs.Remove(GlyphOrder.Dequeue());
            }

            return parts;
        }

        private static void TrimTriangles(SimpleMesh mesh, int keepTriangles)
        {
            int keep = Math.Max(0, keepTriangles) * 3;
            if (mesh.Triangles.Count > keep)
            {
                mesh.Triangles.RemoveRange(keep, mesh.Triangles.Count - keep);
            }
        }

        private static List<List<PointD>> SimplifyContours(List<List<PointD>> contours, double tolerance)
        {
            var result = new List<List<PointD>>(contours.Count);
            for (int c = 0; c < contours.Count; c++)
            {
                var contour = contours[c];
                if (contour == null || contour.Count < 4)
                {
                    if (contour != null)
                    {
                        result.Add(contour);
                    }

                    continue;
                }

                var points = new List<PointD>(contour);
                for (int pass = 0; pass < 8 && points.Count > 4; pass++)
                {
                    var kept = new List<PointD>(points.Count);
                    int n = points.Count;
                    for (int i = 0; i < n; i++)
                    {
                        var prev = points[(i + n - 1) % n];
                        var cur = points[i];
                        var next = points[(i + 1) % n];
                        double dx = next.X - prev.X;
                        double dy = next.Y - prev.Y;
                        double len = Math.Sqrt(dx * dx + dy * dy);
                        double dist = len < 1e-12
                            ? Math.Sqrt((cur.X - prev.X) * (cur.X - prev.X) + (cur.Y - prev.Y) * (cur.Y - prev.Y))
                            : Math.Abs((cur.X - prev.X) * dy - (cur.Y - prev.Y) * dx) / len;
                        if (dist > tolerance)
                        {
                            kept.Add(cur);
                        }
                    }

                    if (kept.Count < 3 || kept.Count == points.Count)
                    {
                        break;
                    }

                    points = kept;
                }

                result.Add(points);
            }

            return result;
        }

        private static int CountPoints(List<List<PointD>> contours)
        {
            int count = 0;
            if (contours == null)
            {
                return count;
            }

            for (int i = 0; i < contours.Count; i++)
            {
                if (contours[i] != null)
                {
                    count += contours[i].Count;
                }
            }

            return count;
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
                default:
                    return OutlineFlatness;
            }
        }

        private static string FontKey(TrueTypeFont font)
        {
            return (font.Path ?? string.Empty) + "|" + font.UnitsPerEm + "|" + font.NumGlyphs;
        }

        private static string Key(TrueTypeFont font, string text, WorldStyle style, double capHeight,
            double lineSpacing, int fromChar, int visibleChars, WordLodLevel level, NeonLookSettings look)
        {
            return FontKey(font) + "|" + (int)style + "|" + capHeight.ToString("0.000") + "|" +
                   lineSpacing.ToString("0.000") + "|" + fromChar + "-" + visibleChars + "|" + (int)level + "|" +
                   (style == WorldStyle.Neon ? look.Key : "old") + "|" + text;
        }
    }

    /// <summary>
    /// Word width as the outline font lays it out, in metres. The surface fitter uses this so
    /// the room left for a word matches the mesh that will be drawn on the wall.
    /// </summary>
    public sealed class FontWordMeasure : IWordMeasure, IRowMeasure
    {
        private readonly TrueTypeFont _font;
        private readonly double _capHeight;

        public FontWordMeasure(TrueTypeFont font, double capHeight)
        {
            _font = font;
            _capHeight = Math.Max(0.001, capHeight);
        }

        public double SpaceWidth
        {
            get { return FontWordBuilder.SpaceWidth(_font, _capHeight); }
        }

        public double Measure(string word)
        {
            return FontWordBuilder.Measure(_font, word, _capHeight);
        }

        public double RowWidth(string row)
        {
            return FontWordBuilder.Measure(_font, row, _capHeight);
        }
    }
}
