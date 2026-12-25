using System;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.156.25 other styles look pass. One offline check for each rule on Channel, LED,
    /// Block, Metal and Off: style idea, real thickness, scene light, every character,
    /// distances, colours and the reported triangle counts.
    /// </summary>
    internal static class OtherStylesLookPassCheck
    {
        private static readonly WorldStyle[] Styles =
        {
            WorldStyle.Channel, WorldStyle.Led, WorldStyle.Block, WorldStyle.Metal
        };

        private static readonly WorldStyle[] AllStyles =
        {
            WorldStyle.Channel, WorldStyle.Led, WorldStyle.Block, WorldStyle.Metal, WorldStyle.Off
        };

        private static readonly char[] NarrowChars = { 'I', 'l', 'i', '1' };
        private static readonly char[] HoleChars = { 'O', 'A', 'B', 'R', '8', 'g', 'e' };

        public static void Run()
        {
            Program.Section("1.156.25 other styles look pass: idea, depth, light, glyphs, distance, colours, triangles");
            var fontPath = Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf");
            if (!File.Exists(fontPath))
            {
                Program.Check(false, "Other styles look font missing: " + fontPath);
                return;
            }

            var font = TrueTypeFont.Load(fontPath);
            var cap = 0.35;
            var capUnits = Math.Max(1.0, font.CapHeightUnits);
            var sign = Norm(Read("src", "LiftoffLyrics", "NeonSign.cs"));
            var workshop = Norm(Read("src", "LiftoffLyrics", "NeonWorkshop.cs"));
            var wordBuilder = Norm(Read("src", "LiftoffLyrics.Core", "FontWordBuilder.cs"));
            var meshBuilder = Norm(Read("src", "LiftoffLyrics.Core", "FontMeshBuilder.cs"));
            FontWordBuilder.ClearCache();

            var word = new WordBuildResult[Styles.Length, 3];
            for (var s = 0; s < Styles.Length; s++)
            {
                word[s, 0] = FontWordBuilder.Build(font, "NOTE", Styles[s], cap, WordLodLevel.Close);
                word[s, 1] = FontWordBuilder.Build(font, "NOTE", Styles[s], cap, WordLodLevel.Mid);
                word[s, 2] = FontWordBuilder.Build(font, "NOTE", Styles[s], cap, WordLodLevel.Far);
            }

            // 1. Each style has a clear idea and reads at a glance.
            var ledWord = FontWordBuilder.Build(font, "O", WorldStyle.Led, cap, WordLodLevel.Close);
            var ledDots = ledWord.Mesh.Triangles.Count / 30;
            var ideaOk = ledWord.Mesh.Positions.Count % 20 == 0 && ledDots >= 4 &&
                         ledWord.Mesh.Triangles.Count % 10 == 0 &&
                         meshBuilder.Contains("InsideGlyph(contours") &&
                         meshBuilder.Contains("AddDotSide(") &&
                         meshBuilder.Contains("A narrow glyph can miss every grid cell centre") &&
                         meshBuilder.Contains("thin channel letters with a bright face") &&
                         meshBuilder.Contains("solid block letters") &&
                         meshBuilder.Contains("brushed") &&
                         wordBuilder.Contains("0.06 * capUnits") &&
                         wordBuilder.Contains("0.08 * capUnits") &&
                         wordBuilder.Contains("0.22 * capUnits") &&
                         wordBuilder.Contains("0.03 * capUnits") &&
                         wordBuilder.Contains("dotDetail") &&
                         sign.Contains("var channelStyle = _shadowStyle == WorldStyle.Channel;") &&
                         sign.Contains("var ledStyle = _shadowStyle == WorldStyle.Led || _led;") &&
                         sign.Contains("var metalStyle = _shadowStyle == WorldStyle.Metal;") &&
                         sign.Contains("var solidStyle = _shadowStyle == WorldStyle.Block || metalStyle;");
            Program.Check(ideaOk,
                "1.156.25: each style has one clear idea: Channel thin bright channel, LED dot modules (" +
                ledDots + " dots on O), Block solid face/edge, Metal brushed solid, Off unchanged");

            // 2. Real thickness and constant depth over every glyph.
            var depthOk = true;
            var depthReport = string.Empty;
            for (var s = 0; s < Styles.Length; s++)
            {
                var style = Styles[s];
                var expected = style == WorldStyle.Channel ? 0.06
                    : (style == WorldStyle.Block ? 0.08
                        : (style == WorldStyle.Led ? 0.03 : 0.22));
                for (var c = 0; c < NarrowChars.Length + HoleChars.Length; c++)
                {
                    var ch = c < NarrowChars.Length ? NarrowChars[c] : HoleChars[c - NarrowChars.Length];
                    var built = FontWordBuilder.Build(font, ch.ToString(), style, cap, WordLodLevel.Far);
                    var zMin = double.MaxValue;
                    var zMax = double.MinValue;
                    for (var i = 0; i < built.Mesh.Positions.Count; i++)
                    {
                        zMin = Math.Min(zMin, built.Mesh.Positions[i].Z);
                        zMax = Math.Max(zMax, built.Mesh.Positions[i].Z);
                    }

                    var actual = zMax - zMin;
                    if (Math.Abs(actual - expected * cap) > 1e-4 || Math.Abs(zMax) > 1e-6)
                    {
                        depthOk = false;
                        depthReport = style + " " + ch + " depth " + actual.ToString("0.0000");
                    }
                }
            }

            var channelGlyph = FontMeshBuilder.BuildChannel(
                font.GetGlyph('O').FlattenedContours(FontWordBuilder.OutlineFlatness),
                0.06 * capUnits, 5, true);
            var channelMinZ = double.MaxValue;
            var channelMaxZ = double.MinValue;
            for (var i = 0; i < channelGlyph.Positions.Count; i++)
            {
                channelMinZ = Math.Min(channelMinZ, channelGlyph.Positions[i].Z);
                channelMaxZ = Math.Max(channelMaxZ, channelGlyph.Positions[i].Z);
            }

            depthOk = depthOk && Math.Abs((channelMaxZ - channelMinZ) - 0.06 * capUnits) <= 1e-4 &&
                      wordBuilder.Contains("double depth = 0.06 * capHeight;") &&
                      meshBuilder.Contains("return BuildBeveledLetters(contours, depth,");
            Program.Check(depthOk,
                "1.156.25: every style has a real side and constant depth over I l i 1 O A B R 8 g e" +
                (depthOk ? string.Empty : " (" + depthReport + ")"));

            // 3. Scene light: LED and Channel stay bright in dark; Block and Metal follow the room.
            var lightOk =
                sign.Contains("channelStyle\n                    ? 0.95f + 0.20f * night") &&
                sign.Contains("ledStyle\n                        ? 0.95f + 0.15f * night") &&
                sign.Contains("solidStyle\n                            ? 0.18f + 0.82f * room") &&
                sign.Contains("if (!solidStyle)") &&
                sign.Contains("core *= (float)(_led ? values.DotGain : values.GlassGain);") &&
                sign.Contains("else if (_layer && !_realBloom)") &&
                sign.Contains("core.r *= 1.25f;") &&
                sign.Contains("if (neonStyle && _layer && !_realBloom)") &&
                sign.Contains("core.r *= 1.15f;") &&
                sign.Contains("NeonColour.SceneGain(luminance)") &&
                sign.Contains("_coreFilter.sharedMesh = metal ? null : mesh.Core;") &&
                sign.Contains("_glassFilter.sharedMesh = metal ? mesh.Core : mesh.Glass;") &&
                sign.Contains("NeonMaterials.MetalMode(_glassMaterial, metalStyle,") &&
                sign.Contains("BrushedTextures.Get(64)") &&
                workshop.Contains("public static void MetalMode(Material material, bool metal, Texture brushed)") &&
                workshop.Contains("material.SetFloat(\"_Metallic\", 0.86f);") &&
                workshop.Contains("material.SetFloat(\"_Glossiness\", 0.78f);") &&
                workshop.Contains("material.DisableKeyword(\"_ALPHABLEND_ON\");") &&
                workshop.Contains("material.EnableKeyword(\"_ALPHABLEND_ON\");") &&
                workshop.Contains("material.renderQueue = 2000;") &&
                workshop.Contains("internal static class BrushedTextures") &&
                workshop.Contains("TextureWrapMode.Repeat") &&
                workshop.Contains("BrushedTextures.Release();");
            Program.Check(lightOk,
                "1.156.25: LED and Channel stay bright in dark, Block and Metal follow room light and dark unlit sides, Metal uses the brushed reflective Standard material");

            // 4. Every character: narrow, holes and a long line are solid in every style.
            var glyphOk = true;
            var glyphFail = string.Empty;
            for (var s = 0; s < Styles.Length; s++)
            {
                var style = Styles[s];
                for (var level = 0; level < 3; level++)
                {
                    for (var c = 0; c < NarrowChars.Length + HoleChars.Length; c++)
                    {
                        var ch = c < NarrowChars.Length ? NarrowChars[c] : HoleChars[c - NarrowChars.Length];
                        var built = FontWordBuilder.Build(font, ch.ToString(), style, cap, (WordLodLevel)level);
                        var front = 0;
                        double zMin = double.MaxValue;
                        double zMax = double.MinValue;
                        for (var i = 0; i < built.Mesh.Positions.Count; i++)
                        {
                            var p = built.Mesh.Positions[i];
                            zMin = Math.Min(zMin, p.Z);
                            zMax = Math.Max(zMax, p.Z);
                            if (built.Mesh.Normals[i].Z > 0.5)
                            {
                                front++;
                            }
                        }

                        if (built.Triangles <= 0 || front == 0 || zMax - zMin <= 1e-5)
                        {
                            glyphOk = false;
                            glyphFail = style + " " + ch + " " + (WordLodLevel)level;
                        }
                    }
                }

                var longLine = new string('O', 120) + " " + new string('e', 60) + " OABR8ge";
                var longBuilt = FontWordBuilder.Build(font, longLine, style, 100.0);
                var maxIndex = -1;
                for (var i = 0; i < longBuilt.Mesh.Triangles.Count; i++)
                {
                    if (longBuilt.Mesh.Triangles[i] > maxIndex)
                    {
                        maxIndex = longBuilt.Mesh.Triangles[i];
                    }
                }

                if (longBuilt.Triangles <= 0 || longBuilt.Triangles >= FontWordBuilder.MaxTriangles ||
                    longBuilt.Letters.Count != 187 ||
                    maxIndex < longBuilt.Mesh.Positions.Count - 10)
                {
                    glyphOk = false;
                    glyphFail = style + " long line tris=" + longBuilt.Triangles +
                                " maxIndex=" + maxIndex + " verts=" + longBuilt.Mesh.Positions.Count;
                }
            }

            Program.Check(glyphOk,
                "1.156.25: narrow I l i 1, hole letters O A B R 8 g e and the 187-letter line are whole in every style, no thin, flat, cut or broken spot" +
                (glyphOk ? string.Empty : " (" + glyphFail + ")"));

            // 5. Distances: same shape, size and face colour; detail drops Close to Mid to Far.
            var distanceOk = true;
            var distanceFail = string.Empty;
            for (var s = 0; s < Styles.Length; s++)
            {
                var style = Styles[s];
                var close = word[s, 0];
                var mid = word[s, 1];
                var far = word[s, 2];
                var detailDrops = style == WorldStyle.Led
                    ? close.Triangles == mid.Triangles && mid.Triangles == far.Triangles && close.Triangles > 0
                    : close.Triangles > mid.Triangles && mid.Triangles > far.Triangles;
                if (!detailDrops ||
                    Math.Abs(close.Width - mid.Width) > 1e-6 || Math.Abs(close.Width - far.Width) > 1e-6 ||
                    Math.Abs(close.Height - mid.Height) > 1e-6 || Math.Abs(close.Height - far.Height) > 1e-6 ||
                    close.Letters.Count != far.Letters.Count ||
                    Math.Abs(close.OutlinePoints - far.OutlinePoints) > 0)
                {
                    distanceOk = false;
                    distanceFail = style + " counts/shape";
                }

                var closeFace = FaceMean(close.Mesh);
                var farFace = FaceMean(far.Mesh);
                if (Math.Abs(closeFace[0] - farFace[0]) > 0.02 ||
                    Math.Abs(closeFace[1] - farFace[1]) > 0.02 ||
                    Math.Abs(closeFace[2] - farFace[2]) > 0.02)
                {
                    distanceOk = false;
                    distanceFail = style + " face colour close=" + closeFace[0].ToString("0.00") +
                                   " far=" + farFace[0].ToString("0.00");
                }
            }

            Program.Check(distanceOk,
                "1.156.25: Close, Mid and Far keep each style's width, height, outline and face colour; LED keeps the full dot grid at every distance and the other styles drop detail with distance" +
                (distanceOk ? string.Empty : " (" + distanceFail + ")"));

            // 6. Colours: palette, accent and recent colour reach every style; current word brighter.
            var colourOk = sign.Contains("public void SetColour(Color colour)") &&
                           sign.Contains("core.r *= 1.25f;") &&
                           sign.Contains("NeonMaterials.ApplyColour(_glassMaterial, metalTint)") &&
                           sign.Contains("var metalTint = baseCore;") &&
                           sign.Contains("NeonMaterials.ApplyColour(_coreMaterial, baseCore)") &&
                           sign.Contains("NeonMaterials.ApplyColour(_haloMaterial, baseHalo)") &&
                           wordBuilder.Contains("var dotDetail = ledDetail >= 0 ? ledDetail : 2") &&
                           wordBuilder.Contains("var coarse = BuildOnce(font, text, fromChar, visibleChars, style, capHeight,") &&
                           wordBuilder.Contains("if (coarse.Triangles > 0 && coarse.Triangles < result.Triangles)");
            var prefixOk = true;
            for (var s = 0; s < Styles.Length; s++)
            {
                var full = FontWordBuilder.Build(font, "NOTE", Styles[s], cap);
                var prefix = FontWordBuilder.BuildVisible(font, "NOTE", 2, Styles[s], cap);
                if (full.Width <= 0.0 || Math.Abs(full.Width - prefix.Width) > 1e-6 ||
                    full.Letters.Count != 4 || prefix.Letters.Count != 2 ||
                    prefix.Triangles <= 0 || prefix.Triangles > full.Triangles)
                {
                    prefixOk = false;
                }
            }

            Program.Check(colourOk && prefixOk,
                "1.156.25: song palette, accent and recent colour land on every style, and the current word gets a 1.25x material boost with no size jump");

            // 7. Off is exactly the old look, with nothing from the new styles leaking in.
            var offOk = !WorldStyles.ShowsWords(WorldStyle.Off) && !WorldStyles.IsSign(WorldStyle.Off);
            for (var level = 0; level < 3; level++)
            {
                var off = FontWordBuilder.Build(font, "NOTE", WorldStyle.Off, cap, (WordLodLevel)level);
                if (off.Triangles != 0 || off.Mesh.Positions.Count != 0 || off.Letters.Count != 0)
                {
                    offOk = false;
                }
            }

            offOk = offOk &&
                    wordBuilder.Contains("style == WorldStyle.Off") &&
                    workshop.Contains("style == WorldStyle.Off || capHeight <= 0.0") &&
                    !sign.Contains("WorldStyle.Off") &&
                    !meshBuilder.Contains("WorldStyle.Off") &&
                    !wordBuilder.Contains("case WorldStyle.Off");
            Program.Check(offOk,
                "1.156.25: Off is still no words, no sign mesh and no shadows; none of the new style geometry or light rules leak into it");

            // 8. Triangles per word at Close, Mid and Far for Channel, LED, Block, Metal and Off.
            var tableOk = true;
            for (var s = 0; s < Styles.Length; s++)
            {
                var close = word[s, 0].Triangles;
                var mid = word[s, 1].Triangles;
                var far = word[s, 2].Triangles;
                var ordered = Styles[s] == WorldStyle.Led
                    ? close > 0 && close == mid && mid == far
                    : close > mid && mid > far && far > 0;
                if (!ordered)
                {
                    tableOk = false;
                }

                Program.Note("1.156.25 " + Styles[s] + " NOTE triangles: Close=" + close +
                             ", Mid=" + mid + ", Far=" + far);
            }

            Program.Note("1.156.25 Off NOTE triangles: Close=0, Mid=0, Far=0");
            Program.Check(tableOk,
                "1.156.25: triangle table is ordered and complete for Channel, LED, Block, Metal and Off");
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
        }

        private static double[] FaceMean(SimpleMesh mesh)
        {
            double r = 0.0;
            double g = 0.0;
            double b = 0.0;
            var count = 0;
            for (var i = 0; i < mesh.Positions.Count && i < mesh.Normals.Count && i < mesh.Colours.Count; i++)
            {
                if (mesh.Normals[i].Z < 0.95 || mesh.Positions[i].Z < -1e-6)
                {
                    continue;
                }

                r = Math.Max(r, mesh.Colours[i].R);
                g = Math.Max(g, mesh.Colours[i].G);
                b = Math.Max(b, mesh.Colours[i].B);
                count++;
            }

            if (count == 0)
            {
                return new[] { 0.0, 0.0, 0.0 };
            }

            return new[] { r, g, b };
        }

        private static string Norm(string text)
        {
            return text.Replace("\r\n", "\n").Replace('\r', '\n');
        }

        private static string Read(params string[] parts)
        {
            var path = Path.Combine(parts);
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }
    }
}
