using System;
using System.Globalization;
using System.IO;
using System.Text;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.158.0 offline checks for round 2 "hero detail": the small real parts that read at
    /// arm's length must be built at Close (and the cheaper ones at Mid), must stay inside
    /// the placement box and triangle budget, and must be dropped at Far so Far stays at
    /// the old, smaller triangle counts.
    /// </summary>
    internal static class SignStyleDetailCheck
    {
        private static readonly SignStyle[] Objects =
        {
            SignStyle.Rooftop, SignStyle.Industrial, SignStyle.Marquee, SignStyle.Bracket
        };

        // Far triangle counts before 1.158.0, for "HELLO WORLD" and "Flying through the night".
        // 1.161.1 Rooftop: the per-letter plates were replaced by one bordered word board, so
        // the Far count now also includes the board, border and corner bolts (1628 / 2282).
        private static readonly int[,] OldFar =
        {
            { 1628, 2282 }, // Rooftop
            { 768, 1806 },  // Industrial
            { 1317, 2342 }, // Marquee
            { 3293, 8036 }  // Bracket
        };

        // Mid triangle counts before 1.158.0 for Marquee, which adds no Mid detail.
        private static readonly int[] OldMarqueeMid = { 3536, 5891 };

        public static void Run()
        {
            Program.Section("sign style hero detail 1.158.0: bolts, welds, sockets, cable sag, glass and chips");
            CheckDetailParts();
            CheckLodDropsDetail();
            CheckBudget();
        }

        private static void CheckDetailParts()
        {
            var font = TrueTypeFont.Load(Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            if (font == null)
            {
                Program.Skip("sign style hero detail (font file not found)");
                return;
            }

            const double cap = 0.35;
            const double spacing = 1.15;
            string[] words = { "HELLO WORLD", "Flying through the night" };

            foreach (var word in words)
            {
                var letters = CountLetters(word);

                var rooftop = SignGeometry.Build(font, word, 0, word.Length, SignStyle.Rooftop, cap, spacing,
                    WordLodLevel.Close, false);
                Program.Check(rooftop.Washers >= 8 && rooftop.Bolts >= 20 && rooftop.WeldBeads >= 4 &&
                              rooftop.Boards == 1 && rooftop.EdgeStrips >= 4,
                    "Rooftop Close '" + word + "': one bordered word board with corner and edge bolts, hex washers at the board corners and foot bolts, and raised weld beads at the frame joints: " +
                    "boards=" + rooftop.Boards + ", edge strips=" + rooftop.EdgeStrips + ", washers=" + rooftop.Washers +
                    ", bolts=" + rooftop.Bolts + ", weld beads=" + rooftop.WeldBeads);

                var industrial = SignGeometry.Build(font, word, 0, word.Length, SignStyle.Industrial, cap, spacing,
                    WordLodLevel.Close, false);
                Program.Check(industrial.Sockets >= 2 * industrial.Letters && industrial.Rivets >= 2 * industrial.Letters + 4,
                    "Industrial Close '" + word + "': standoff tube sockets inside the letters and rivets on the backplate edge and trim lip: " +
                    "sockets=" + industrial.Sockets + ", rivets=" + industrial.Rivets);

                var marquee = SignGeometry.Build(font, word, 0, word.Length, SignStyle.Marquee, cap, spacing,
                    WordLodLevel.Close, false);
                Program.Check(marquee.Sockets >= marquee.Bulbs && marquee.Bulbs > 0 &&
                              marquee.EdgeStrips >= 2 && marquee.Screws >= 4 && marquee.Rivets >= 4,
                    "Marquee Close '" + word + "': a base cup under every bulb, chipped paint edge strips along the rim and rim screws: " +
                    "cups=" + marquee.Sockets + "/" + marquee.Bulbs + " bulbs, edge strips=" + marquee.EdgeStrips +
                    ", rim screws=" + marquee.Screws + ", corner rivets=" + marquee.Rivets);

                var bracket = SignGeometry.Build(font, word, 0, word.Length, SignStyle.Bracket, cap, spacing,
                    WordLodLevel.Close, false);
                Program.Check(bracket.CableSegments >= 6 && bracket.CableSag > 0.015 &&
                              bracket.GlassCollars >= bracket.Letters && bracket.WeldBeads >= 2 &&
                              bracket.Rivets >= 6 && bracket.Sockets >= bracket.Letters && bracket.EdgeStrips >= 2,
                    "Bracket Close '" + word + "': a sagging cable, thick glass collars at the tube ends, wall weld beads, plate screws, tube standoff sockets and arm edge trims: " +
                    "cable segments=" + bracket.CableSegments + ", sag=" +
                    bracket.CableSag.ToString("0.000", CultureInfo.InvariantCulture) + " h, glass collars=" +
                    bracket.GlassCollars + ", weld beads=" + bracket.WeldBeads + ", plate screws=" + bracket.Rivets +
                    ", sockets=" + bracket.Sockets + ", edge strips=" + bracket.EdgeStrips);

                var bracketMid = SignGeometry.Build(font, word, 0, word.Length, SignStyle.Bracket, cap, spacing,
                    WordLodLevel.Mid, false);
                Program.Check(bracketMid.CableSegments >= 4 && bracketMid.CableSag > 0.015 && bracketMid.WeldBeads >= 2 &&
                              bracketMid.Sockets >= bracketMid.Letters && bracketMid.EdgeStrips >= 2,
                    "Bracket Mid '" + word + "': the sagging cable, wall weld beads, tube sockets and arm edge trims stay at Mid distance too: segments=" +
                    bracketMid.CableSegments + ", sag=" + bracketMid.CableSag.ToString("0.000", CultureInfo.InvariantCulture) +
                    " h, sockets=" + bracketMid.Sockets + ", edge strips=" + bracketMid.EdgeStrips);

                var rooftopMid = SignGeometry.Build(font, word, 0, word.Length, SignStyle.Rooftop, cap, spacing,
                    WordLodLevel.Mid, false);
                Program.Check(rooftopMid.WeldBeads >= 4 && rooftopMid.Washers >= 8 && rooftopMid.Boards == 1 &&
                              rooftopMid.EdgeStrips >= 4,
                    "Rooftop Mid '" + word + "': word board, border, weld beads and washers stay at Mid distance: boards=" +
                    rooftopMid.Boards + ", edge strips=" + rooftopMid.EdgeStrips + ", beads=" +
                    rooftopMid.WeldBeads + ", washers=" + rooftopMid.Washers);

                var industrialMid = SignGeometry.Build(font, word, 0, word.Length, SignStyle.Industrial, cap, spacing,
                    WordLodLevel.Mid, false);
                Program.Check(industrialMid.Sockets >= 2 * industrialMid.Letters,
                    "Industrial Mid '" + word + "': tube sockets stay at Mid distance: sockets=" + industrialMid.Sockets);
            }

            // The giant close word is capped too: even the longest test line stays under 20 000 triangles.
            foreach (var style in Objects)
            {
                var close = SignGeometry.Build(font, "Flying through the night", 0, 24, style, cap, spacing,
                    WordLodLevel.Close, false);
                Program.Check(close.Triangles <= 20000 && close.Letters == CountLetters("Flying through the night"),
                    SignStyles.Name(style) + " Close long line with hero detail stays under 20 000 triangles: " +
                    close.Triangles + ", letters=" + close.Letters + "/" + CountLetters("Flying through the night"));
            }
        }

        private static void CheckLodDropsDetail()
        {
            var font = TrueTypeFont.Load(Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            if (font == null)
            {
                Program.Skip("sign style Far detail drop (font file not found)");
                return;
            }

            const double cap = 0.35;
            const double spacing = 1.15;
            string[] words = { "HELLO WORLD", "Flying through the night" };
            for (var w = 0; w < words.Length; w++)
            {
                var word = words[w];

                var rooftop = SignGeometry.Build(font, word, 0, word.Length, SignStyle.Rooftop, cap, spacing,
                    WordLodLevel.Far, false);
                Program.Check(rooftop.Washers == 0 && rooftop.WeldBeads == 0 && rooftop.Boards == 1 &&
                              rooftop.Triangles == OldFar[0, w],
                    "Rooftop Far '" + word + "': keeps the word board but drops washers and weld beads, Far count " +
                    OldFar[0, w] + ": got " + rooftop.Triangles + ", boards=" + rooftop.Boards +
                    ", washers=" + rooftop.Washers + ", weld beads=" + rooftop.WeldBeads);

                var industrial = SignGeometry.Build(font, word, 0, word.Length, SignStyle.Industrial, cap, spacing,
                    WordLodLevel.Far, false);
                Program.Check(industrial.Sockets == 0 && industrial.Rivets == 0 && industrial.Triangles == OldFar[1, w],
                    "Industrial Far '" + word + "': drops sockets and rivets and keeps the old Far count " +
                    OldFar[1, w] + ": got " + industrial.Triangles + ", sockets=" + industrial.Sockets +
                    ", rivets=" + industrial.Rivets);

                var marqueeFar = SignGeometry.Build(font, word, 0, word.Length, SignStyle.Marquee, cap, spacing,
                    WordLodLevel.Far, false);
                Program.Check(marqueeFar.Sockets == 0 && marqueeFar.EdgeStrips == 0 && marqueeFar.Screws == 0 &&
                              marqueeFar.Rivets == 0 && marqueeFar.Triangles == OldFar[2, w],
                    "Marquee Far '" + word + "': drops cups, edge strips and rim screws and keeps the old Far count " +
                    OldFar[2, w] + ": got " + marqueeFar.Triangles + ", cups=" + marqueeFar.Sockets +
                    ", edge strips=" + marqueeFar.EdgeStrips + ", screws=" + marqueeFar.Screws);

                var marqueeMid = SignGeometry.Build(font, word, 0, word.Length, SignStyle.Marquee, cap, spacing,
                    WordLodLevel.Mid, false);
                Program.Check(marqueeMid.Sockets == 0 && marqueeMid.EdgeStrips == 0 && marqueeMid.Screws == 0 &&
                              marqueeMid.Triangles == OldMarqueeMid[w],
                    "Marquee Mid '" + word + "': adds no Mid detail and keeps the old Mid count " + OldMarqueeMid[w] +
                    ": got " + marqueeMid.Triangles);

                var bracket = SignGeometry.Build(font, word, 0, word.Length, SignStyle.Bracket, cap, spacing,
                    WordLodLevel.Far, false);
                Program.Check(bracket.CableSegments == 0 && bracket.CableSag == 0.0 && bracket.GlassCollars == 0 &&
                              bracket.WeldBeads == 0 && bracket.Triangles == OldFar[3, w],
                    "Bracket Far '" + word + "': drops the curved cable, glass collars and weld beads and keeps the old Far count " +
                    OldFar[3, w] + ": got " + bracket.Triangles + ", cable segments=" + bracket.CableSegments +
                    ", collars=" + bracket.GlassCollars + ", weld beads=" + bracket.WeldBeads);
            }
        }

        private static void CheckBudget()
        {
            var font = TrueTypeFont.Load(Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            if (font == null)
            {
                Program.Skip("sign style hero detail budget (font file not found)");
                return;
            }

            const double cap = 0.35;
            const double spacing = 1.15;
            string[] words = { "HELLO WORLD", "Flying through the night" };
            WordLodLevel[] levels = { WordLodLevel.Close, WordLodLevel.Mid, WordLodLevel.Far };

            foreach (var style in Objects)
            {
                var ok = true;
                var detail = new StringBuilder();
                foreach (var level in levels)
                {
                    foreach (var word in words)
                    {
                        var r = SignGeometry.Build(font, word, 0, word.Length, style, cap, spacing, level, false);
                        var letters = CountLetters(word);
                        var budget = SignGeometry.WordBudget(style, level, letters);
                        var limit = Math.Min(20000, budget * 1.25 + 300);
                        if (r.Triangles > limit || r.MinX < -1e-6 || r.MaxX > r.Width + 1e-6 ||
                            r.MinY < -1e-6 || r.MaxY > cap + 1e-6 || r.MinZ < -1e-9)
                        {
                            ok = false;
                            detail.Append(level + " '" + word + "' tris=" + r.Triangles + "/" + limit + " box Y[" +
                                          r.MinY.ToString("0.0000", CultureInfo.InvariantCulture) + "," +
                                          r.MaxY.ToString("0.0000", CultureInfo.InvariantCulture) + "] Z[" +
                                          r.MinZ.ToString("0.00000", CultureInfo.InvariantCulture) + "," +
                                          r.MaxZ.ToString("0.000", CultureInfo.InvariantCulture) + "] ");
                        }
                    }
                }

                Program.Check(ok, SignStyles.Name(style) + ": hero detail stays inside the triangle budget and the placement box at every level" +
                                 (ok ? string.Empty : " (" + detail + ")"));
            }

            // Twelve signs on screen at once: three sets of the four styles, each showing
            // "HELLO WORLD" at Mid distance. The shared target is under about 80 000 triangles.
            var twelve = 0;
            foreach (var style in Objects)
            {
                twelve += 3 * SignGeometry.Build(font, "HELLO WORLD", 0, 11, style, cap, spacing,
                    WordLodLevel.Mid, false).Triangles;
            }

            // 1.159.0: the Painted style also goes into the twelve-sign total (three signs of it).
            twelve += 3 * SignGeometry.Build(font, "HELLO WORLD", 0, 11, SignStyle.Painted, cap, spacing,
                WordLodLevel.Mid, false).Triangles;

            Program.Check(twelve <= 80000, "fifteen Mid signs (three of each physical style, 'HELLO WORLD') use " + twelve +
                                           " triangles, under the 80 000 target");
        }

        private static int CountLetters(string text)
        {
            var count = 0;
            for (var i = 0; i < text.Length; i++)
            {
                if (text[i] != ' ' && text[i] != '\n' && text[i] != '\r')
                {
                    count++;
                }
            }

            return count;
        }
    }
}
