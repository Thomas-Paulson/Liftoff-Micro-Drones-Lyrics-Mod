using System;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    internal static class WordLodCheck
    {
        public static void Run()
        {
            Program.Section("word detail by distance");

            Program.Check(WordLod.Choose(6.0, 0.025, WordLodLevel.Close) == WordLodLevel.Close,
                "close word uses the full level: 6 m, 2.5% of view height");
            Program.Check(WordLod.Choose(15.0, 0.080, WordLodLevel.Mid) == WordLodLevel.Close,
                "large word keeps full detail: 15 m, 8% of view height");
            Program.Check(WordLod.Choose(15.0, 0.044, WordLodLevel.Close) == WordLodLevel.Mid,
                "mid word uses fewer tube segments: 15 m, 4.4% of view height");
            Program.Check(WordLod.Choose(30.0, 0.030, WordLodLevel.Mid) == WordLodLevel.Far,
                "far small word uses the flat level: 30 m, 3% of view height");
            Program.Check(WordLod.Choose(30.0, 0.070, WordLodLevel.Mid) == WordLodLevel.Close,
                "large word keeps full detail far away: 30 m, 7% of view height");

            var looseBudget = new WordLodBudget(100);
            var nearJitter = new WordLodTracker();
            nearJitter.Reset(WordLodLevel.Close);
            double[] nearDistances = new double[] { 10.8, 11.4, 10.2, 11.6, 11.2, 10.9, 11.5, 11.1, 11.3, 11.6, 10.4 };
            int nearMoves = 0;
            for (int i = 0; i < nearDistances.Length; i++)
            {
                if (nearJitter.Update(nearDistances[i], 0.044, looseBudget))
                {
                    nearMoves++;
                }
            }

            Program.Check(nearMoves == 1 && nearJitter.Level == WordLodLevel.Mid && nearJitter.Rebuilds == 1,
                "jitter around 11.5 m flips close to mid once and holds: rebuilds=" + nearJitter.Rebuilds);

            int beforeSame = nearJitter.Rebuilds;
            for (int i = 0; i < 12; i++)
            {
                nearJitter.Update(12.0 + (i % 3) * 0.2, 0.044, looseBudget);
            }

            Program.Check(nearJitter.Rebuilds == beforeSame && nearJitter.Level == WordLodLevel.Mid,
                "same level across 12 frames rebuilds nothing: rebuilds=" + nearJitter.Rebuilds);
            Program.Check(nearJitter.Update(8.0, 0.044, looseBudget) && nearJitter.Level == WordLodLevel.Close,
                "mid returns to close only inside 8.5 m");

            var farJitter = new WordLodTracker();
            farJitter.Reset(WordLodLevel.Mid);
            double[] farDistances = new double[] { 21.8, 22.5, 23.6, 22.8, 21.5, 23.1, 22.0, 23.4 };
            int farMoves = 0;
            for (int i = 0; i < farDistances.Length; i++)
            {
                if (farJitter.Update(farDistances[i], 0.044, looseBudget))
                {
                    farMoves++;
                }
            }

            Program.Check(farMoves == 1 && farJitter.Level == WordLodLevel.Far && farJitter.Rebuilds == 1,
                "jitter around 22 m flips mid to far once and holds: rebuilds=" + farJitter.Rebuilds);
            Program.Check(farJitter.Update(20.0, 0.044, looseBudget) && farJitter.Level == WordLodLevel.Mid,
                "far returns to mid only inside 20.5 m");

            var budget = new WordLodBudget(2);
            budget.BeginFrame(1);
            bool twoOk = budget.TryReserve(1) && budget.TryReserve(1);
            bool thirdRefused = !budget.TryReserve(1);
            Program.Check(twoOk && thirdRefused && budget.Reserved == 2 && budget.Remaining == 0 &&
                          budget.Refused == 1,
                "two level builds pass in one frame; the third is refused: reserved=" + budget.Reserved +
                ", refused=" + budget.Refused);
            budget.BeginFrame(2);
            Program.Check(budget.Remaining == 2 && budget.TryReserve(1),
                "the next frame starts with a fresh budget of two");

            budget = new WordLodBudget(2);
            budget.BeginFrame(1);
            var trackers = new WordLodTracker[]
            {
                new WordLodTracker(), new WordLodTracker(), new WordLodTracker()
            };
            int built = 0;
            for (int i = 0; i < trackers.Length; i++)
            {
                trackers[i].Reset(WordLodLevel.Mid);
                if (trackers[i].Update(30.0, 0.030, budget))
                {
                    built++;
                }
            }

            Program.Check(built == 2 && trackers[2].Level == WordLodLevel.Mid &&
                          trackers[2].Rebuilds == 0 && budget.Refused == 1,
                "three new far words build two levels in one frame; the third waits: built=" + built +
                ", refused=" + budget.Refused);
            budget.BeginFrame(2);
            bool thirdNext = trackers[2].Update(30.0, 0.030, budget);
            Program.Check(thirdNext && trackers[2].Level == WordLodLevel.Far && trackers[2].Rebuilds == 1,
                "the third word builds on the next frame");

            string fontPath = Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf");
            if (!File.Exists(fontPath))
            {
                Program.Check(false, "font file missing: " + fontPath);
                return;
            }

            var font = TrueTypeFont.Load(fontPath);
            WorldStyle[] styles = new WorldStyle[]
            {
                WorldStyle.Neon, WorldStyle.Channel, WorldStyle.Block, WorldStyle.Led
            };
            for (int s = 0; s < styles.Length; s++)
            {
                var style = styles[s];
                var close = FontWordBuilder.Build(font, "NOTE", style, 100.0, WordLodLevel.Close);
                var mid = FontWordBuilder.Build(font, "NOTE", style, 100.0, WordLodLevel.Mid);
                var far = FontWordBuilder.Build(font, "NOTE", style, 100.0, WordLodLevel.Far);
                bool sameLayout = Same(close.Width, mid.Width) && Same(close.Width, far.Width) &&
                                  Same(close.Height, mid.Height) && Same(close.Height, far.Height) &&
                                  Same(close.MinX, mid.MinX) && Same(close.MinX, far.MinX) &&
                                  Same(close.MaxX, mid.MaxX) && Same(close.MaxX, far.MaxX) &&
                                  Same(close.MinY, mid.MinY) && Same(close.MinY, far.MinY) &&
                                  Same(close.MaxY, mid.MaxY) && Same(close.MaxY, far.MaxY);
                bool sameOutline = close.OutlinePoints > 0 && close.OutlineFlatness > 0.0 &&
                                   close.OutlinePoints == mid.OutlinePoints &&
                                   close.OutlinePoints == far.OutlinePoints &&
                                   Same(close.OutlineFlatness, mid.OutlineFlatness) &&
                                   Same(close.OutlineFlatness, far.OutlineFlatness);
                bool sameLetters = close.Letters.Count == mid.Letters.Count &&
                                   close.Letters.Count == far.Letters.Count &&
                                   close.Letters.Count == 4;
                for (int l = 0; sameLetters && l < close.Letters.Count; l++)
                {
                    if (close.Letters[l].Character != mid.Letters[l].Character ||
                        close.Letters[l].Character != far.Letters[l].Character)
                    {
                        sameLetters = false;
                    }
                }

                Program.Check(sameLayout && sameOutline && sameLetters &&
                              close.MaterialCount == 1 && mid.MaterialCount == 1 && far.MaterialCount == 1,
                    style + ": same outline and layout at every level: points=" + close.OutlinePoints +
                    ", flatness=" + close.OutlineFlatness.ToString("0.00"));
                // LED keeps the full dot grid at every distance so no dots go missing.
                bool lodDrop = style == WorldStyle.Led
                    ? mid.Triangles == close.Triangles && far.Triangles == mid.Triangles && close.Triangles > 0
                    : mid.Triangles <= close.Triangles && far.Triangles < mid.Triangles;
                Program.Check(lodDrop,
                    style + (style == WorldStyle.Led ? ": full dot grid at every level: close=" : ": far uses fewer triangles: close=") +
                    close.Triangles + ", mid=" + mid.Triangles + ", far=" + far.Triangles);
                Console.WriteLine("  word LOD " + style + ": close=" + close.Triangles +
                                  " tris, mid=" + mid.Triangles + " tris, far=" + far.Triangles + " tris");
            }

            FontWordBuilder.ClearCache();
            var cachedClose = FontWordBuilder.Build(font, "NOTE", WorldStyle.Neon, 100.0, WordLodLevel.Close);
            int afterClose = FontWordBuilder.CachedGlyphs;
            var cachedMid = FontWordBuilder.Build(font, "NOTE", WorldStyle.Neon, 100.0, WordLodLevel.Mid);
            int afterMid = FontWordBuilder.CachedGlyphs;
            var cachedFar = FontWordBuilder.Build(font, "NOTE", WorldStyle.Neon, 100.0, WordLodLevel.Far);
            int afterFar = FontWordBuilder.CachedGlyphs;
            var againClose = FontWordBuilder.Build(font, "NOTE", WorldStyle.Neon, 100.0, WordLodLevel.Close);
            Program.Check(afterClose > 0 && afterMid > afterClose && afterFar > afterMid &&
                          FontWordBuilder.CachedGlyphs == afterFar && ReferenceEquals(cachedClose, againClose) &&
                          !ReferenceEquals(cachedClose, cachedMid) && !ReferenceEquals(cachedMid, cachedFar),
                "each level is cached per character and style; switching back reuses the same word: glyphs=" +
                afterFar);

            var wordBuilder = Read("src/LiftoffLyrics.Core/FontWordBuilder.cs");
            var meshBuilder = Read("src/LiftoffLyrics.Core/FontMeshBuilder.cs");
            var painter = Read("src/LiftoffLyrics/SurfacePainter.cs");
            var patch = Read("src/LiftoffLyrics/PaintPatch.cs");
            var workshop = Read("src/LiftoffLyrics/NeonWorkshop.cs");
            Program.Check(wordBuilder.Contains("WordLodLevel") &&
                          wordBuilder.Contains("OutlineFlatness") &&
                          meshBuilder.Contains("BuildFlatReturn"),
                "the word builder uses one outline and has a far flat-return mesh");
            Program.Check(workshop.Contains("WordLodLevel") &&
                          patch.Contains("TryUpdateLod") &&
                          patch.Contains("Lod.Update") &&
                          patch.Contains("MeshOwned(Text, CapHeight, false, Style, LodLevel)") &&
                          painter.Contains("new WordLodBudget") &&
                          painter.Contains("UpdateWordLod") &&
                          painter.Contains("_lodBudget.TryReserve(2)") &&
                          painter.Contains("_lodBudget.TryReserve(1)"),
                "the runtime chooses levels, rebuilds only on a change and caps builds per frame");

            Console.WriteLine("  word LOD thresholds: close " +
                              WordLod.CloseDistance.ToString("0.0") + " m or " +
                              (WordLod.CloseScreenShare * 100.0).ToString("0.0") +
                              "% of view height; far " +
                              WordLod.FarDistance.ToString("0.0") + " m and " +
                              (WordLod.FarScreenShare * 100.0).ToString("0.0") +
                              "% or less; cap " + new WordLodBudget().PerFrame + " builds per frame");
        }

        private static bool Same(double a, double b)
        {
            return Math.Abs(a - b) <= 1e-9;
        }

        private static string Read(string path)
        {
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }
    }
}
