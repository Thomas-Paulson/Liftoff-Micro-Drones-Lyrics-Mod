using System;
using System.Collections.Generic;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.156.23 Neon look pass. One offline check for each Neon look rule: tube thickness and
    /// wall, gloss, soft glow, scene light, bright word, distances, every character, colours
    /// and the reported triangle counts.
    /// </summary>
    internal static class NeonLookPassCheck
    {
        private static readonly char[] NarrowChars = { 'I', 'l', 'i', '1' };
        private static readonly char[] HoleChars = { 'O', 'A', 'B', 'R', '8', 'g', 'e' };

        public static void Run()
        {
            Program.Section("1.156.23 neon look pass: tube, gloss, soft glow, light, bright word, distance, glyphs, colours");

            var fontPath = Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf");
            if (!File.Exists(fontPath))
            {
                Program.Check(false, "Neon look font missing: " + fontPath);
                return;
            }

            var font = TrueTypeFont.Load(fontPath);
            var look = NeonLookSettings.Default;
            const double cap = 0.35;
            FontWordBuilder.ClearCache();
            var word = FontWordBuilder.BuildVisible(font, "HIO", int.MaxValue, WorldStyle.Neon, cap,
                1.15, WordLodLevel.Close, look);
            var profile = look.Profile;

            // 1. Thick round tube with a real wall, same radius on every contour.
            var ratio = word.TubeRadius / cap;
            var radiusOk = word.GlassVertices > 0 && word.GasVertices > 0 &&
                           word.GlassMesh.TriangleCount > 0 && word.GasMesh.TriangleCount > 0 &&
                           Math.Abs(ratio - look.CleanThickness) <= 1e-9 && ratio >= 0.020 &&
                           FontMeshBuilder.NeonCoreRadius > 0.30 &&
                           FontMeshBuilder.NeonCoreRadius < 1.0 &&
                           FontMeshBuilder.NeonCoreForward > 0.0;
            var worstSpread = 0.0;
            for (var c = 0; c < NarrowChars.Length + HoleChars.Length; c++)
            {
                var ch = c < NarrowChars.Length ? NarrowChars[c] : HoleChars[c - NarrowChars.Length];
                var glyph = font.GetGlyph(ch);
                var flat = glyph.FlattenedContours(FontWordBuilder.OutlineFlatness);
                for (var k = 0; k < flat.Count; k++)
                {
                    var tube = NeonSignLook.BuildRoundedTube(flat[k], ratio,
                        profile.TubeSides, profile.JointSteps);
                    if (tube.Mesh.TriangleCount <= 0 || tube.MinRadius <= 0.0)
                    {
                        radiusOk = false;
                        continue;
                    }

                    if (tube.RadiusSpread > worstSpread) worstSpread = tube.RadiusSpread;
                    if (tube.RadiusSpread > 1e-6 ||
                        Math.Abs(tube.MinRadius - ratio) > 1e-4 ||
                        Math.Abs(tube.MaxRadius - ratio) > 1e-4)
                    {
                        radiusOk = false;
                    }
                }
            }

            Program.Check(radiusOk && worstSpread <= 1e-6,
                "1.156.23: every letter is a thick round tube with a glass wall and gas core; radius " +
                (ratio * 100.0).ToString("0.0") + "% of cap height, worst contour radius spread " +
                worstSpread.ToString("0.0000000"));

            // 2. Baked gloss: bright front highlight line and dark back/side.
            var gas = word.GasMesh;
            var maxShade = 0.0;
            var minShade = 1.0;
            var highCount = 0;
            var lowCount = 0;
            var frontSum = 0.0;
            var frontCount = 0;
            var backSum = 0.0;
            var backCount = 0;
            for (var i = 0; i < gas.VertexCount; i++)
            {
                var shade = gas.Colours[i].R;
                if (shade > maxShade) maxShade = shade;
                if (shade < minShade) minShade = shade;
                if (shade >= 0.85f) highCount++;
                if (shade <= 0.40f) lowCount++;
                var nz = gas.Normals[i].Z;
                if (nz >= 0.70)
                {
                    frontSum += shade;
                    frontCount++;
                }
                else if (nz <= -0.20)
                {
                    backSum += shade;
                    backCount++;
                }
            }

            var meshSource = Read("src", "LiftoffLyrics.Core", "FontMeshBuilder.cs");
            var glossOk = frontCount > 0 && backCount > 0 && highCount > 0 && lowCount > 0 &&
                          maxShade >= 0.90 && minShade <= 0.40 &&
                          frontSum / frontCount >= backSum / backCount + 0.35 &&
                          meshSource.Contains("NeonGlossShade(sin, cos)") &&
                          meshSource.Contains("public const double NeonGlossDark") &&
                          meshSource.Contains("public static double NeonGlossShade") &&
                          !meshSource.Contains("Camera") && !meshSource.Contains("WorldSpaceCameraPos");
            Program.Check(glossOk,
                "1.156.23: each tube has a baked bright highlight line along its length and a dark side, " +
                "front shade " + (frontCount > 0 ? (frontSum / frontCount).ToString("0.00") : "0") +
                " vs back " + (backCount > 0 ? (backSum / backCount).ToString("0.00") : "0") +
                ", range " + minShade.ToString("0.00") + ".." + maxShade.ToString("0.00"));

            // 3. Glow is a soft band with zero alpha at its outer edge, not a hard silhouette or quad.
            var square = new List<PointD>
            {
                new PointD(0, 0), new PointD(4, 0), new PointD(4, 4), new PointD(0, 4)
            };
            var band = new SimpleMesh();
            NeonSignLook.AppendSoftGlow(band, new List<List<PointD>> { square }, 0.25, 0.50, 0.26);
            var bandZero = 0;
            var bandPeak = 0;
            var bandMax = 0.0;
            for (var i = 0; i < band.Colours.Count; i++)
            {
                var a = band.Colours[i].A;
                if (a > bandMax) bandMax = a;
                if (a <= 1e-6f) bandZero++;
                if (Math.Abs(a - 0.26f) <= 1e-6f) bandPeak++;
            }

            var glow = word.LetterGlowMesh;
            var glowZero = 0;
            var glowPeak = 0;
            var glowMax = 0.0;
            var glowMinX = double.MaxValue;
            var glowMaxX = double.MinValue;
            var glowMinY = double.MaxValue;
            var glowMaxY = double.MinValue;
            for (var i = 0; i < glow.Positions.Count; i++)
            {
                var p = glow.Positions[i];
                if (p.X < glowMinX) glowMinX = p.X;
                if (p.X > glowMaxX) glowMaxX = p.X;
                if (p.Y < glowMinY) glowMinY = p.Y;
                if (p.Y > glowMaxY) glowMaxY = p.Y;
                if (i < glow.Colours.Count)
                {
                    var a = glow.Colours[i].A;
                    if (a > glowMax) glowMax = a;
                    if (a <= 1e-6f) glowZero++;
                    if (a >= 0.129f) glowPeak++;
                }
            }

            var glassMinX = double.MaxValue;
            var glassMaxX = double.MinValue;
            var glassMinY = double.MaxValue;
            var glassMaxY = double.MinValue;
            for (var i = 0; i < word.GlassMesh.Positions.Count; i++)
            {
                var p = word.GlassMesh.Positions[i];
                if (p.X < glassMinX) glassMinX = p.X;
                if (p.X > glassMaxX) glassMaxX = p.X;
                if (p.Y < glassMinY) glassMinY = p.Y;
                if (p.Y > glassMaxY) glassMaxY = p.Y;
            }

            var glowReach = Math.Max(Math.Max(glassMinX - glowMinX, glowMaxX - glassMaxX),
                Math.Max(glassMinY - glowMinY, glowMaxY - glassMaxY));
            var glowSource = Read("src", "LiftoffLyrics.Core", "FontWordBuilder.cs");
            var glowOk = band.VertexCount == 12 && band.TriangleCount == 16 &&
                         bandZero == 8 && bandPeak == 4 && Math.Abs(bandMax - 0.26) <= 1e-6 &&
                         glow.TriangleCount > 0 && glowZero > 0 && glowPeak > 0 &&
                         glowMax >= 0.25 && glowMax <= 0.261 && glowReach >= cap * 0.07 &&
                         glowSource.Contains("AppendSoftGlow(parts.Glow") &&
                         !glowSource.Contains("AppendGrown(letterGlow");
            Program.Check(glowOk,
                "1.156.23: glow is a soft band around the tube, zero alpha at the outer edge, reach " +
                glowReach.ToString("0.000") + " m, peak alpha " + glowMax.ToString("0.00") +
                ", no hard or square edge");

            // 4. Scene light lifts the Neon tube, and dark sides stay dark in a dark room.
            var sign = Read("src", "LiftoffLyrics", "NeonSign.cs");
            var darkGain = NeonColour.SceneGain(0.05);
            var brightGain = NeonColour.SceneGain(1.0);
            var darkSide = minShade * darkGain;
            var brightSide = maxShade * brightGain;
            var lightOk = darkGain < 0.65 && brightGain > 0.95 && darkGain < brightGain &&
                          darkSide < brightSide * 0.30 && minShade < maxShade * 0.50 &&
                          sign.Contains("NeonColour.SceneGain(luminance)") &&
                          sign.Contains("var neonStyle = _shadowStyle == WorldStyle.Neon && !_led;");
            Program.Check(lightOk,
                "1.156.23: Neon is lit by scene light (dark gain " + darkGain.ToString("0.00") +
                ", bright gain " + brightGain.ToString("0.00") + ") and unlit sides stay darker: " +
                darkSide.ToString("0.00") + " vs lit " + brightSide.ToString("0.00"));

            // 5. Bright word is brighter and fuller on the same mesh, and emphasis only changes colour.
            var full = FontWordBuilder.BuildVisible(font, "NEON", int.MaxValue, WorldStyle.Neon, cap,
                1.15, WordLodLevel.Close, look);
            var bright = FontWordBuilder.BuildRange(font, "NEON", 0, 2, WorldStyle.Neon, cap,
                1.15, WordLodLevel.Close, look);
            var sameStart = full.GasMesh.Positions.Count > bright.GasMesh.Positions.Count &&
                            bright.GasMesh.Positions.Count > 0 &&
                            Math.Abs(full.GasMesh.Positions[0].X - bright.GasMesh.Positions[0].X) <= 1e-9 &&
                            Math.Abs(full.GasMesh.Positions[0].Y - bright.GasMesh.Positions[0].Y) <= 1e-9 &&
                            Math.Abs(full.GasMesh.Positions[0].Z - bright.GasMesh.Positions[0].Z) <= 1e-9;
            var emphasisStart = sign.IndexOf("public void SetEmphasis(", StringComparison.Ordinal);
            var emphasisEnd = sign.IndexOf("public void SetViewDistance(", emphasisStart,
                StringComparison.Ordinal);
            var setEmphasis = emphasisStart >= 0 && emphasisEnd > emphasisStart
                ? sign.Substring(emphasisStart, emphasisEnd - emphasisStart)
                : string.Empty;
            var brightOk = Math.Abs(full.TubeRadius - bright.TubeRadius) <= 1e-9 && sameStart &&
                           sign.Contains("if (neonStyle && _layer)") &&
                           sign.Contains("core.r *= 1.15f;") &&
                           sign.Contains("baseHalo.a = Mathf.Min(1f, baseHalo.a * 1.30f);") &&
                           sign.Contains("layerScale = neonStyle && _layer ? 1.10f : 1f") &&
                           !setEmphasis.Contains("SetVertices") && !setEmphasis.Contains("SetTriangles") &&
                           !setEmphasis.Contains("new Mesh");
            Program.Check(brightOk,
                "1.156.23: the current word is brighter and fuller (core 1.15x, halo 1.30x alpha and 1.10x size) " +
                "on the same tube mesh and radius, and the emphasis swell changes colour only");

            // 6. Close, Mid and Far keep thickness, gloss and glow; lower detail only drops triangles.
            var close = FontWordBuilder.BuildVisible(font, "NOTE", int.MaxValue, WorldStyle.Neon, cap,
                1.15, WordLodLevel.Close, look);
            var mid = FontWordBuilder.BuildVisible(font, "NOTE", int.MaxValue, WorldStyle.Neon, cap,
                1.15, WordLodLevel.Mid, look);
            var far = FontWordBuilder.BuildVisible(font, "NOTE", int.MaxValue, WorldStyle.Neon, cap,
                1.15, WordLodLevel.Far, look);
            var levels = new[] { close, mid, far };
            var sameLook = true;
            var closeShade = ShadeRange(close);
            var closeGlow = GlowShape(close);
            for (var i = 0; i < levels.Length; i++)
            {
                var level = levels[i];
                var shade = ShadeRange(level);
                var shape = GlowShape(level);
                if (level.GlassVertices <= 0 || level.GasVertices <= 0 || level.GlowLayers != look.Profile.GlowLayers ||
                    Math.Abs(level.TubeRadius - close.TubeRadius) > 1e-9 ||
                    Math.Abs(shade[0] - closeShade[0]) > 1e-4 ||
                    Math.Abs(shade[1] - closeShade[1]) > 1e-4 ||
                    shape[0] != closeGlow[0] || shape[1] != closeGlow[1] ||
                    Math.Abs(shape[2] - closeGlow[2]) > 1e-5)
                {
                    sameLook = false;
                }
            }

            var levelSides = close.TubeSides == look.Profile.TubeSides &&
                             mid.TubeSides == Math.Max(3, look.Profile.TubeSides - 1) &&
                             far.TubeSides == 3;
            var levelsOk = sameLook && levelSides &&
                           close.Triangles > mid.Triangles && mid.Triangles > far.Triangles;
            Program.Check(levelsOk,
                "1.156.23: Close, Mid and Far keep the same tube radius, gloss and soft glow; only tube sides drop: " +
                close.TubeSides + "/" + mid.TubeSides + "/" + far.TubeSides);

            // 7. Narrow letters, hole letters and the long line all get the same tube look.
            var glyphOk = true;
            var glyphDetail = string.Empty;
            for (var c = 0; c < NarrowChars.Length + HoleChars.Length; c++)
            {
                var ch = c < NarrowChars.Length ? NarrowChars[c] : HoleChars[c - NarrowChars.Length];
                var built = FontWordBuilder.BuildVisible(font, ch.ToString(), int.MaxValue,
                    WorldStyle.Neon, cap, 1.15, WordLodLevel.Close, look);
                var shade = ShadeRange(built);
                var shape = GlowShape(built);
                if (built.GlassVertices <= 0 || built.GasVertices <= 0 ||
                    built.LetterGlowMesh.TriangleCount <= 0 ||
                    Math.Abs(built.TubeRadius - close.TubeRadius) > 1e-9 ||
                    shade[0] > 0.40 || shade[1] < 0.90 || shape[0] <= 0 ||
                    shape[1] <= 0)
                {
                    glyphOk = false;
                    glyphDetail = ch.ToString();
                }
            }

            var longLine = new string('O', 120) + " " + new string('e', 60) + " OABR8ge";
            var longBuilt = FontWordBuilder.BuildVisible(font, longLine, int.MaxValue, WorldStyle.Neon,
                cap, 1.15, WordLodLevel.Close, look);
            var longShade = ShadeRange(longBuilt);
            var longShape = GlowShape(longBuilt);
            if (longBuilt.GlassVertices <= 0 || longBuilt.GasVertices <= 0 ||
                longBuilt.LetterGlowMesh.TriangleCount <= 0 ||
                longBuilt.Triangles <= 0 || longBuilt.Triangles > FontWordBuilder.MaxTriangles ||
                longBuilt.Letters.Count != 187 ||
                longShade[0] > 0.40 || longShade[1] < 0.90 ||
                longShape[0] <= 0 || longShape[1] <= 0)
            {
                glyphOk = false;
                glyphDetail = "long line";
            }

            Program.Check(glyphOk,
                "1.156.23: narrow I l i 1, hole letters O A B R 8 g e and the 187-letter line keep the same thick tube, gloss and soft glow" +
                (string.IsNullOrEmpty(glyphDetail) ? string.Empty : " (failed " + glyphDetail + ")"));

            // 8. Palette, accent and recent colour hit tube, gloss and glow; glow keeps its hue.
            var nearWhite = new ColorRGBA(1f, 0.92f, 0.72f, 1f);
            var glowNear = NeonColour.PreserveHue(nearWhite, NeonColour.GlowPeak);
            var glowRed = NeonColour.PreserveHue(new ColorRGBA(1f, 0f, 0f, 1f), NeonColour.GlowPeak);
            var glowMaxChannel = Math.Max(glowNear.R, Math.Max(glowNear.G, glowNear.B));
            var hueKept = glowMaxChannel >= 0.899f && glowMaxChannel <= 0.901f &&
                          glowNear.B < 0.70f &&
                          Math.Abs(glowNear.R / glowNear.B - nearWhite.R / nearWhite.B) <= 0.02 &&
                          Math.Abs(glowRed.R - 0.90f) <= 1e-4 && glowRed.G <= 1e-6f && glowRed.B <= 1e-6f;
            var sky = new ColorRGBA(0.32f, 0.42f, 0.58f, 1f);
            var light = new ColorRGBA(0.72f, 0.74f, 0.80f, 1f);
            var glassRed = NeonColour.Glass(new ColorRGBA(1f, 0f, 0f, 1f), sky, light, 1.0, 0.46);
            var glassBlue = NeonColour.Glass(new ColorRGBA(0f, 0f, 1f, 1f), sky, light, 1.0, 0.46);
            var glassOk = glassRed.R > glassRed.B && glassBlue.B > glassBlue.R &&
                          Math.Abs(glassRed.A - 0.46f) <= 1e-5 &&
                          sign.Contains("NeonColour.PreserveHue(") &&
                          sign.Contains("NeonColour.Glass(") &&
                          sign.Contains("NeonMaterials.ApplyColour(_coreMaterial, baseCore)") &&
                          sign.Contains("NeonMaterials.ApplyColour(_haloMaterial, baseHalo)") &&
                          sign.Contains("NeonMaterials.ApplyColour(_glassMaterial, glassTint)") &&
                          sign.Contains("public void SetColour(Color colour)");
            Program.Check(hueKept && glassOk,
                "1.156.23: palette, accent and recent colour hit gas, outer glass, gloss and glow; the glow keeps its hue at peak " +
                glowMaxChannel.ToString("0.00") + " (blue " + glowNear.B.ToString("0.00") + "), not washed to white");

            // 9. Report triangle counts per word at Close, Mid and Far for the Neon look.
            var reportOk = close.Triangles > 0 && mid.Triangles > 0 && far.Triangles > 0 &&
                           close.Triangles <= FontWordBuilder.NeonTrianglesBudget &&
                           close.Triangles > mid.Triangles && mid.Triangles > far.Triangles &&
                           mid.LetterGlowMesh.TriangleCount > 0 && far.LetterGlowMesh.TriangleCount > 0;
            Program.Check(reportOk,
                "1.156.23: Neon triangle counts per word (NOTE, cap 0.35 m): Close tubes=" + close.Triangles +
                " (plate=" + close.PlateMesh.TriangleCount + ", shadow=" + close.ShadowMesh.TriangleCount +
                ", glow=" + close.LetterGlowMesh.TriangleCount + "), Mid tubes=" + mid.Triangles +
                " (glow=" + mid.LetterGlowMesh.TriangleCount + "), Far tubes=" + far.Triangles +
                " (glow=" + far.LetterGlowMesh.TriangleCount + ")");
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
        }

        private static double[] ShadeRange(WordBuildResult word)
        {
            var min = 1.0;
            var max = 0.0;
            if (word == null || word.GasMesh == null)
            {
                return new[] { min, max };
            }

            for (var i = 0; i < word.GasMesh.Colours.Count; i++)
            {
                var shade = word.GasMesh.Colours[i].R;
                if (shade < min) min = shade;
                if (shade > max) max = shade;
            }

            return new[] { min, max };
        }

        private static double[] GlowShape(WordBuildResult word)
        {
            var zero = 0;
            var peak = 0;
            var max = 0.0;
            if (word == null || word.LetterGlowMesh == null)
            {
                return new[] { (double)zero, (double)peak, max };
            }

            var colours = word.LetterGlowMesh.Colours;
            for (var i = 0; i < colours.Count; i++)
            {
                var a = colours[i].A;
                if (a > max) max = a;
                if (a <= 1e-6f) zero++;
                if (a >= 0.129f) peak++;
            }

            return new[] { (double)zero, (double)peak, max };
        }

        private static string Read(params string[] parts)
        {
            var path = Path.Combine(parts);
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }
    }
}
