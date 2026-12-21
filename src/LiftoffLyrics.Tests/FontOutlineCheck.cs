using System;
using System.Collections.Generic;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    internal static class FontOutlineCheck
    {
        public static void Run()
        {
            Console.WriteLine("== font outlines (ArchivoBlack-Regular.ttf)");

            var path = Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf");
            if (!File.Exists(path))
            {
                Console.WriteLine("  FAIL  font file missing: " + path);
                return;
            }

            var font = TrueTypeFont.Load(path);
            Console.WriteLine("  ok    font loaded, glyphs=" + font.NumGlyphs + ", upem=" + font.UnitsPerEm +
                              ", cap=" + font.CapHeightUnits.ToString("0"));

            char[] samples = new char[] { 'O', 'g', '8', 'A', 'B', 'D', 'P', 'R', '0', '6', '9', 'e' };
            for (int s = 0; s < samples.Length; s++)
            {
                char ch = samples[s];
                var glyph = font.GetGlyph(ch);
                var flat = glyph.FlattenedContours(0.25);
                var tris = OutlineTriangulator.TriangulateGlyph(flat);

                double outerArea = 0;
                double holeArea = 0;
                int outerIndex = 0;
                for (int i = 0; i < flat.Count; i++)
                {
                    double area = Math.Abs(Area(flat[i]));
                    if (area > outerArea)
                    {
                        outerArea = area;
                        outerIndex = i;
                    }
                }

                for (int i = 0; i < flat.Count; i++)
                {
                    if (i != outerIndex)
                    {
                        holeArea += Math.Abs(Area(flat[i]));
                    }
                }

                double triArea = 0;
                int triangles = 0;
                bool insideHole = false;
                for (int p = 0; p < tris.Count; p++)
                {
                    var poly = tris[p];
                    for (int t = 0; t + 2 < poly.Triangles.Count; t += 3)
                    {
                        var a = poly.Vertices[poly.Triangles[t]];
                        var b = poly.Vertices[poly.Triangles[t + 1]];
                        var c = poly.Vertices[poly.Triangles[t + 2]];
                        triArea += Math.Abs((b.X - a.X) * (c.Y - a.Y) - (c.X - a.X) * (b.Y - a.Y)) * 0.5;
                        triangles++;
                        double cx = (a.X + b.X + c.X) / 3.0;
                        double cy = (a.Y + b.Y + c.Y) / 3.0;
                        for (int h = 0; h < flat.Count; h++)
                        {
                            if (h != outerIndex && PointInPolygon(new PointD(cx, cy), flat[h]))
                            {
                                insideHole = true;
                            }
                        }
                    }
                }

                double want = outerArea - holeArea;
                bool areaOk = want > 0 && Math.Abs(triArea - want) <= Math.Max(1.0, want * 0.01);
                bool pass = glyph.Contours.Count >= 2 && areaOk && !insideHole && triangles > 0;
                Program.Check(pass, ch + ": contours=" + glyph.Contours.Count +
                    ", triangles=" + triangles +
                    ", triArea=" + triArea.ToString("0") +
                    ", outer=" + outerArea.ToString("0") +
                    ", holes=" + holeArea.ToString("0"));
            }

            var plain = font.GetGlyph('L');
            var plainFlat = plain.FlattenedContours(0.25);
            var plainTris = OutlineTriangulator.TriangulateGlyph(plainFlat);
            double plainArea = 0;
            for (int p = 0; p < plainTris.Count; p++)
            {
                var poly = plainTris[p];
                for (int t = 0; t + 2 < poly.Triangles.Count; t += 3)
                {
                    var a = poly.Vertices[poly.Triangles[t]];
                    var b = poly.Vertices[poly.Triangles[t + 1]];
                    var c = poly.Vertices[poly.Triangles[t + 2]];
                    plainArea += Math.Abs((b.X - a.X) * (c.Y - a.Y) - (c.X - a.X) * (b.Y - a.Y)) * 0.5;
                }
            }

            double plainOuter = plainFlat.Count > 0 ? Math.Abs(Area(plainFlat[0])) : 0;
            Program.Check(plain.Contours.Count == 1 && Math.Abs(plainArea - plainOuter) <= Math.Max(1.0, plainOuter * 0.01),
                "L has no counter and is filled whole, area " + plainArea.ToString("0") + " of " +
                plainOuter.ToString("0"));

            Console.WriteLine("== style words (NOTE)");
            WorldStyle[] styles = new WorldStyle[] { WorldStyle.Neon, WorldStyle.Channel, WorldStyle.Block, WorldStyle.Led };
            for (int s = 0; s < styles.Length; s++)
            {
                var style = styles[s];
                var built = FontWordBuilder.Build(font, "NOTE", style, 100.0);
                bool ok = built.MaterialCount == 1 && built.Mesh.Triangles.Count > 0 &&
                          built.Width > 0 && built.Height > 0 &&
                          built.Mesh.Positions.Count == built.Mesh.Normals.Count &&
                          built.Mesh.Positions.Count == built.Mesh.UVs.Count &&
                          built.Mesh.Positions.Count == built.Mesh.Colours.Count;
                for (int i = 0; i < built.Letters.Count; i++)
                {
                    var letter = built.Letters[i];
                    if (letter.Triangles <= 0 || letter.Vertices <= 0)
                    {
                        ok = false;
                    }

                    Console.WriteLine("  " + style + " " + letter.Character + ": verts=" + letter.Vertices +
                                      ", tris=" + letter.Triangles);
                }

                Program.Check(ok, style + " total: verts=" + built.Mesh.Positions.Count +
                                  ", tris=" + built.Triangles + ", materials=" + built.MaterialCount +
                                  ", width=" + built.Width.ToString("0.00") +
                                  ", height=" + built.Height.ToString("0.00"));
            }

            Console.WriteLine("== neon glass and channel depth");
            var square = new List<PointD>
            {
                new PointD(0, 0), new PointD(4, 0), new PointD(4, 4), new PointD(0, 4)
            };
            var tube = FontMeshBuilder.BuildNeon(new List<List<PointD>> { square }, 1.0, 4);
            int shellVerts = 0;
            int coreVerts = 0;
            double shellMaxZ = double.MinValue;
            double coreMaxZ = double.MinValue;
            for (int i = 0; i < tube.Positions.Count; i++)
            {
                var colour = tube.Colours[i];
                if (colour.A < 0.99f)
                {
                    shellVerts++;
                    shellMaxZ = Math.Max(shellMaxZ, tube.Positions[i].Z);
                }
                else
                {
                    coreVerts++;
                    coreMaxZ = Math.Max(coreMaxZ, tube.Positions[i].Z);
                }
            }

            Program.Check(tube.VertexCount == 32 && tube.TriangleCount == 64 &&
                          shellVerts == 16 && coreVerts == 16,
                "neon tube has shell and core vertices per stroke: shell=" + shellVerts +
                ", core=" + coreVerts + ", verts=" + tube.VertexCount + ", tris=" + tube.TriangleCount);
            // 1.160.0: the gas core is wider (0.70 of the radius, was 0.60) and sits nearer the front
            // (0.24, was 0.22), so the gap to the 4-side shell front is 0.06 of the radius. The two
            // parts still never share a face.
            Program.Check(shellVerts > 0 && coreVerts > 0 && coreMaxZ < shellMaxZ - 0.04,
                "neon core sits inside the shell with no shared face, core z=" +
                coreMaxZ.ToString("0.00") + ", shell z=" + shellMaxZ.ToString("0.00"));
            double seamRadius = Distance(tube.Positions[0], square[0]);
            double nextRadius = Distance(tube.Positions[4], square[1]);
            Program.Check(seamRadius < nextRadius * 0.95 && seamRadius > nextRadius * 0.50,
                "neon tube has a shallow break at the stroke end: seam=" +
                seamRadius.ToString("0.000") + ", next=" + nextRadius.ToString("0.000"));

            var neonWord = FontWordBuilder.Build(font, "O", WorldStyle.Neon, 100.0);
            Program.Check(neonWord.MaterialCount == 1 && neonWord.Triangles > 0,
                "a neon word has one material, tris=" + neonWord.Triangles);

            var channelWord = FontWordBuilder.Build(font, "O", WorldStyle.Channel, 100.0);
            double minZ = double.MaxValue;
            double maxZ = double.MinValue;
            for (int i = 0; i < channelWord.Mesh.Positions.Count; i++)
            {
                minZ = Math.Min(minZ, channelWord.Mesh.Positions[i].Z);
                maxZ = Math.Max(maxZ, channelWord.Mesh.Positions[i].Z);
            }

            Program.Check(DistinctColours(channelWord.Mesh) >= 5 && minZ <= -8.0 && maxZ >= -0.01,
                "channel face, thin return and inner plate are separate depths in one mesh, colours=" +
                DistinctColours(channelWord.Mesh) + ", z=" + minZ.ToString("0.0") + " to " +
                maxZ.ToString("0.0"));

            Console.WriteLine("== shadow flags per style");
            for (int s = 0; s < styles.Length; s++)
            {
                var style = styles[s];
                Program.Check(SignShadow.Casts(style, true) && SignShadow.Receives(style, true),
                    style + " wall sign casts and receives a shadow");
                Program.Check(!SignShadow.Casts(style, false) && !SignShadow.Receives(style, false),
                    style + " mid-air word neither casts nor receives a shadow");
            }

            Program.Check(!SignShadow.Casts(WorldStyle.Off, true) &&
                          !SignShadow.Receives(WorldStyle.Off, true),
                "Off style turns the shadows off");

            Console.WriteLine("== the word cache and the triangle budget");
            FontWordBuilder.ClearCache();
            var first = FontWordBuilder.Build(font, "NOTE", WorldStyle.Neon, 100.0);
            var again = FontWordBuilder.Build(font, "NOTE", WorldStyle.Neon, 100.0);
            Program.Check(ReferenceEquals(first, again), "the same word is built once and reused");
            int glyphsAfterFirst = FontWordBuilder.CachedGlyphs;
            FontWordBuilder.Build(font, "TONE", WorldStyle.Neon, 100.0);
            Program.Check(FontWordBuilder.CachedGlyphs == glyphsAfterFirst,
                "a second word reuses the cached letters, glyphs=" + FontWordBuilder.CachedGlyphs);

            string longWord = new string('O', 120);
            for (int s = 0; s < styles.Length; s++)
            {
                var built = FontWordBuilder.Build(font, longWord, styles[s], 100.0);
                bool ok = built.Triangles <= FontWordBuilder.MaxTriangles && built.Triangles > 0;
                Program.Check(ok, styles[s] + " 120 letters: tris=" + built.Triangles +
                                  " (budget " + FontWordBuilder.MaxTriangles + ")");
            }

            var full = FontWordBuilder.Build(font, "NOTE", WorldStyle.Block, 100.0);
            var prefix = FontWordBuilder.BuildVisible(font, "NOTE", 2, WorldStyle.Block, 100.0);
            bool prefixOk = prefix.Mesh.Positions.Count > 0 && prefix.Mesh.Positions.Count <= full.Mesh.Positions.Count;
            for (int i = 0; prefixOk && i < prefix.Mesh.Positions.Count; i++)
            {
                var a = prefix.Mesh.Positions[i];
                var b = full.Mesh.Positions[i];
                if (Math.Abs(a.X - b.X) > 1e-9 || Math.Abs(a.Y - b.Y) > 1e-9 ||
                    Math.Abs(a.Z - b.Z) > 1e-9)
                {
                    prefixOk = false;
                }
            }

            Program.Check(prefixOk, "a two-letter prefix keeps the full word's letter positions");

            var none = FontWordBuilder.BuildVisible(font, "NOTE", 0, WorldStyle.Channel, 100.0);
            var one = FontWordBuilder.BuildVisible(font, "NOTE", 1, WorldStyle.Channel, 100.0);
            Program.Check(none.Triangles == 0 && one.Triangles > 0,
                "no sung word means no bright mesh, one sung word means a mesh");

            var measure = new FontWordMeasure(font, 100.0);
            double measured = measure.Measure("NOTE");
            Program.Check(Math.Abs(measured - full.Width) <= 1e-6,
                "the word measure matches the built width, " + measured.ToString("0.000") +
                " vs " + full.Width.ToString("0.000"));

            var spaced = FontWordBuilder.Build(font, "A B", WorldStyle.Block, 100.0);
            double spacedMeasure = measure.Measure("A B");
            Program.Check(Math.Abs(spacedMeasure - spaced.Width) <= 1e-6,
                "a space carries the same tracking in the measure and the mesh, " +
                spacedMeasure.ToString("0.000") + " vs " + spaced.Width.ToString("0.000"));

            Console.WriteLine("== the bright prefix and the game wiring");
            Program.Check(PhrasePlan.VisibleCharsForWords("we can burn", 0) == 0,
                "no word means no bright characters");
            Program.Check(PhrasePlan.VisibleCharsForWords("we can burn", 1) == 3,
                "one word keeps its trailing space, got " + PhrasePlan.VisibleCharsForWords("we can burn", 1));
            Program.Check(PhrasePlan.VisibleCharsForWords("we can burn", 2) == 7,
                "two words keep both spaces, got " + PhrasePlan.VisibleCharsForWords("we can burn", 2));
            Program.Check(PhrasePlan.VisibleCharsForWords("we can burn", 3) == 11,
                "all words means the whole phrase");

            var workshop = Read("src/LiftoffLyrics/NeonWorkshop.cs");
            var sign = Read("src/LiftoffLyrics/NeonSign.cs");
            var patch = Read("src/LiftoffLyrics/PaintPatch.cs");
            var gate = Read("src/LiftoffLyrics/GatePanel.cs");
            var runtime = Read("src/LiftoffLyrics/LyricRuntime.cs");
            var painter = Read("src/LiftoffLyrics/SurfacePainter.cs");
            var midair = Read("src/LiftoffLyrics/MidairView.cs");
            var settings = Read("src/LiftoffLyrics/Settings.cs");
            var meshBuilder = Read("src/LiftoffLyrics.Core/FontMeshBuilder.cs");
            var wordBuilder = Read("src/LiftoffLyrics.Core/FontWordBuilder.cs");
            var csproj = Read("src/LiftoffLyrics/LiftoffLyrics.csproj");
            var install = Read("Install.ps1");

            Program.Check(workshop.Contains("ArchivoBlack-Regular.ttf") &&
                          workshop.Contains("FontWordBuilder.BuildVisible") &&
                          workshop.Contains("PhrasePlan.VisibleCharsForWords"),
                "the workshop loads the outline font and builds words from it");
            Program.Check(!workshop.Contains("BuildFontMesh") && !workshop.Contains("_channelFont"),
                "the old mixed-unit font builder is gone");
            Program.Check(sign.Contains("_fontMode") && sign.Contains("if (_fontMode)"),
                "a sign has a font mode with one material");
            Program.Check(!patch.Contains("TextVisual") && !gate.Contains("TextVisual"),
                "the wall piece and the gate have no text fallback");
            Program.Check(patch.Contains("SignOrigin(0f)"),
                "a written prefix keeps the full phrase's left edge");
            Program.Check(painter.Contains("private WorldStyle _style = WorldStyle.Neon") &&
                          midair.Contains("private WorldStyle _style = WorldStyle.Neon"),
                "Neon is the default style in the wall painter and the gates");
            Program.Check(runtime.Contains("music.Start(_settings.MusicOnStart.Value)"),
                "music follows the saved music setting on load (off by default)");
            Program.Check(runtime.Contains("_finder.OpenPage()") && runtime.Contains("_music.Rescan()"),
                "the menu opens Song Finder and rescans the music folder");
            Program.Check(settings.Contains("KeyMenu = config.Bind(keys, \"The settings menu\", KeyCode.Keypad0"),
                "Numpad 0 opens the settings menu");
            Program.Check(settings.Contains("StyleFallbackKey = KeyCode.F6") &&
                          runtime.Contains("Input.GetKeyDown(Settings.StyleFallbackKey)"),
                "F6 always cycles the style");
            Program.Check(runtime.Contains("CurrentLineFallback") && !runtime.Contains("OnScreenUi.CurrentLine("),
                "HUD lyric text is removed and words only show in the world");
            Program.Check(runtime.Contains("private bool CanShow(WorldStyle style)") &&
                          runtime.Contains("if (!CanShow(style))"),
                "a style that cannot draw falls back to one that can");
            Program.Check(settings.Contains("Word style (Neon, Channel, LED, Block or Metal)") &&
                          settings.Contains("config.Bind(style, \"Word style (Neon, Channel, LED, Block or Metal)\", \"LED\"") &&
                          settings.Contains("CleanStyle") == false,
                "every word style is in the config and LED is the default");
            Program.Check(painter.Contains("LetterRow.Place") && painter.Contains("RegisterLetters"),
                "each word is placed once and its letters keep their slots");
            Program.Check(csproj.Contains("ArchivoBlack-Regular.ttf") && install.Contains("ArchivoBlack-Regular.ttf"),
                "the build and the installer carry the outline font");

            Program.Check(!wordBuilder.Contains("parts.Halo") &&
                          !wordBuilder.Contains("0.11 * capUnits") &&
                          wordBuilder.Contains("BuildNeon(flat, 0.05 * capUnits"),
                "neon glow is vertex colour in the tube, not a second full mesh");
            Program.Check(meshBuilder.Contains("NeonCoreRadius") &&
                          meshBuilder.Contains("NeonCoreForward") &&
                          meshBuilder.Contains("NeonSeamFactor"),
                "neon tube has separate core and shell radii plus a seam break");
            Program.Check(wordBuilder.Contains("Mounting tabs") &&
                          wordBuilder.Contains("zTabFront") &&
                          wordBuilder.Contains("zPlateFront"),
                "channel rails carry mounting tabs and a separate back plate");
            Program.Check(sign.Contains("SignShadow.Casts") && sign.Contains("SignShadow.Receives") &&
                          sign.Contains("ShadowCastingMode.On"),
                "the sign applies the shadow rule to every renderer");
            Program.Check(patch.Contains("Style, true") && gate.Contains("Style, false"),
                "wall signs ask for wall shadows and mid-air words ask for none");
        }

        private static double Distance(Point3D point, PointD centre)
        {
            double dx = point.X - centre.X;
            double dy = point.Y - centre.Y;
            return Math.Sqrt(dx * dx + dy * dy + point.Z * point.Z);
        }

        private static int DistinctColours(SimpleMesh mesh)
        {
            var seen = new List<ColorRGBA>();
            for (int i = 0; i < mesh.Colours.Count; i++)
            {
                var c = mesh.Colours[i];
                bool found = false;
                for (int j = 0; j < seen.Count; j++)
                {
                    var o = seen[j];
                    if (Math.Abs(c.R - o.R) < 1e-4f && Math.Abs(c.G - o.G) < 1e-4f &&
                        Math.Abs(c.B - o.B) < 1e-4f && Math.Abs(c.A - o.A) < 1e-4f)
                    {
                        found = true;
                        break;
                    }
                }

                if (!found)
                {
                    seen.Add(c);
                }
            }

            return seen.Count;
        }

        private static string Read(string path)
        {
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }

        private static double Area(List<PointD> poly)
        {
            double sum = 0;
            for (int i = 0; i < poly.Count; i++)
            {
                var a = poly[i];
                var b = poly[(i + 1) % poly.Count];
                sum += a.X * b.Y - b.X * a.Y;
            }

            return sum * 0.5;
        }

        private static bool PointInPolygon(PointD point, List<PointD> poly)
        {
            bool inside = false;
            for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
            {
                if (((poly[i].Y > point.Y) != (poly[j].Y > point.Y)) &&
                    (point.X < (poly[j].X - poly[i].X) * (point.Y - poly[i].Y) /
                        (poly[j].Y - poly[i].Y) + poly[i].X))
                {
                    inside = !inside;
                }
            }

            return inside;
        }
    }
}
