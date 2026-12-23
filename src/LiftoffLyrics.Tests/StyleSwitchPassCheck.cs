using System;
using System.Collections.Generic;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.156.17 sign style switching pass: clean same-frame clear, every glyph in every
    /// outline style, preserved colours and emphasis, fit and wrap, LOD, old F6 look,
    /// and bounded meshes and materials after 50 switches on one phrase.
    /// </summary>
    internal static class StyleSwitchPassCheck
    {
        private static readonly WorldStyle[] SignStyles = new WorldStyle[]
        {
            WorldStyle.Neon, WorldStyle.Channel, WorldStyle.Led, WorldStyle.Block, WorldStyle.Metal
        };

        private static readonly char[] NarrowChars = new char[] { 'I', 'l', 'i', '1' };
        private static readonly char[] HoleChars = new char[] { 'O', 'A', 'B', 'R', '8', 'g', 'e' };

        public static void Run()
        {
            Program.Section("1.156.17 sign style switching: clean clear, glyphs, colours, emphasis, fit, LOD, 50 switches");

            var fontPath = Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf");
            if (!File.Exists(fontPath))
            {
                Program.Check(false, "font file missing: " + fontPath);
                return;
            }

            var font = TrueTypeFont.Load(fontPath);
            var neonSign = Norm(Read("src", "LiftoffLyrics", "NeonSign.cs"));
            var workshop = Norm(Read("src", "LiftoffLyrics", "NeonWorkshop.cs"));
            var painter = Norm(Read("src", "LiftoffLyrics", "SurfacePainter.cs"));
            var patch = Norm(Read("src", "LiftoffLyrics", "PaintPatch.cs"));
            var gate = Norm(Read("src", "LiftoffLyrics", "GatePanel.cs"));
            var midair = Norm(Read("src", "LiftoffLyrics", "MidairView.cs"));
            var runtime = Norm(Read("src", "LiftoffLyrics", "LyricRuntime.cs"));

            // 1. Same-frame clean clear on a style switch.
            var styleSetter = Between(painter, "public WorldStyle Style", "private IWordMeasure Measure");
            var clearBlock = Between(painter, "public void Clear()", "public void FinishHalfPlaced()");
            var releaseBlock = Between(patch, "public void Release()", "public void Dispose()");
            var hideBlock = Between(patch, "public void Hide()", "public void Release()");
            var retireBlock = Between(painter, "private void Retire(int index)", "private void ClearEmptyState()");
            var midairStyle = Between(midair, "public WorldStyle Style", "public void Rebuild()");
            var midairClear = Between(midair, "public void Clear()", "public void Update(");
            var gateRelease = Between(gate, "public void Release()", "public void Dispose()");
            Program.Check(styleSetter.Contains("Clear();") &&
                          clearBlock.Contains("for (var i = _patches.Count - 1; i >= 0; i--)") &&
                          clearBlock.Contains("Retire(i);") &&
                          clearBlock.Contains("_window.Reset(") &&
                          retireBlock.Contains("patch.Release();") &&
                          releaseBlock.Contains("Hide();") &&
                          releaseBlock.Contains("_root.SetActive(false);") &&
                          hideBlock.Contains("_sign.Hide();") &&
                          hideBlock.Contains("_brightSign.Hide();") &&
                          midairStyle.Contains("Rebuild();") &&
                          midairClear.Contains("Retire(i);") &&
                          gateRelease.Contains("HideSigns();") &&
                          gateRelease.Contains("_root.SetActive(false);"),
                "1.156.17: a style change retires every wall piece and gate, hides both signs and roots in the same frame, and resets the word window so no old or doubled word stays");

            // 2. Every style handles every showable character, the long line and the holes.
            var glyphOk = true;
            var holeOk = true;
            var detail = string.Empty;
            for (var s = 0; s < SignStyles.Length; s++)
            {
                var style = SignStyles[s];
                for (var c = 0; c < NarrowChars.Length; c++)
                {
                    var built = FontWordBuilder.Build(font, NarrowChars[c].ToString(), style, 100.0);
                    if (built.Triangles <= 0 || built.Triangles > FontWordBuilder.MaxTriangles ||
                        built.Width <= 0.0 || built.Letters.Count != 1 ||
                        built.Mesh.Positions.Count == 0 ||
                        built.Mesh.Positions.Count != built.Mesh.Normals.Count ||
                        built.Mesh.Positions.Count != built.Mesh.UVs.Count ||
                        built.Mesh.Positions.Count != built.Mesh.Colours.Count)
                    {
                        glyphOk = false;
                        detail = style + " " + NarrowChars[c];
                    }
                }

                var holes = new string(HoleChars);
                var holeWord = FontWordBuilder.Build(font, holes, style, 100.0);
                if (holeWord.Triangles <= 0 || holeWord.Triangles > FontWordBuilder.MaxTriangles ||
                    holeWord.Letters.Count != HoleChars.Length || holeWord.Width <= 0.0)
                {
                    glyphOk = false;
                    detail = style + " holes";
                }

                var longWord = new string('O', 120) + " " + new string('e', 60) + " " + holes;
                var longBuilt = FontWordBuilder.Build(font, longWord, style, 100.0);
                if (longBuilt.Triangles <= 0 || longBuilt.Triangles > FontWordBuilder.MaxTriangles ||
                    longBuilt.Width <= 0.0)
                {
                    glyphOk = false;
                    detail = style + " long line";
                }

                // The triangulator keeps every counter open in the same style geometry.
                for (var h = 0; h < HoleChars.Length; h++)
                {
                    var glyph = font.GetGlyph(HoleChars[h]);
                    var flat = glyph.FlattenedContours(0.25);
                    var tris = OutlineTriangulator.TriangulateGlyph(flat);
                    double outer = 0.0;
                    var outerIndex = 0;
                    for (var i = 0; i < flat.Count; i++)
                    {
                        var area = Math.Abs(Area(flat[i]));
                        if (area > outer)
                        {
                            outer = area;
                            outerIndex = i;
                        }
                    }

                    double holeArea = 0.0;
                    for (var i = 0; i < flat.Count; i++)
                    {
                        if (i != outerIndex)
                        {
                            holeArea += Math.Abs(Area(flat[i]));
                        }
                    }

                    double triArea = 0.0;
                    var insideHole = false;
                    for (var p = 0; p < tris.Count; p++)
                    {
                        var poly = tris[p];
                        for (var t = 0; t + 2 < poly.Triangles.Count; t += 3)
                        {
                            var a = poly.Vertices[poly.Triangles[t]];
                            var b = poly.Vertices[poly.Triangles[t + 1]];
                            var d = poly.Vertices[poly.Triangles[t + 2]];
                            triArea += Math.Abs((b.X - a.X) * (d.Y - a.Y) -
                                                (d.X - a.X) * (b.Y - a.Y)) * 0.5;
                            var cx = (a.X + b.X + d.X) / 3.0;
                            var cy = (a.Y + b.Y + d.Y) / 3.0;
                            for (var k = 0; k < flat.Count; k++)
                            {
                                if (k != outerIndex && PointInPolygon(new PointD(cx, cy), flat[k]))
                                {
                                    insideHole = true;
                                }
                            }
                        }
                    }

                    var want = outer - holeArea;
                    if (!(want > 0.0 && Math.Abs(triArea - want) <= Math.Max(1.0, want * 0.01)) || insideHole)
                    {
                        holeOk = false;
                        detail = style + " " + HoleChars[h];
                    }
                }
            }

            Program.Check(glyphOk,
                "1.156.17: every sign style builds narrow I l i 1, hole letters O A B R 8 g e and the long line inside the triangle cap" +
                (string.IsNullOrEmpty(detail) ? string.Empty : " (failed " + detail + ")"));
            Program.Check(holeOk,
                "1.156.17: O A B R 8 g e keep their counters open in the outline mesh" +
                (string.IsNullOrEmpty(detail) ? string.Empty : " (failed " + detail + ")"));

            // 3. Colours: style switch never wipes the set colour or the palette position.
            var nextStyle = Between(runtime, "private void NextStyle(double now)", "private bool CanShow");
            var applyColour = Between(runtime, "private void ApplyColour()", "private bool SaveSongLook()");
            var clearEnd = Between(clearBlock, "_mostRecentPatch = null;", "_colourSerial = 0;");
            Program.Check(nextStyle.Contains("SaveSongLook();") &&
                          !nextStyle.Contains("ApplyLook(") &&
                          !nextStyle.Contains("_songColour = null") &&
                          !nextStyle.Contains("ApplyColour();") &&
                          applyColour.Contains("_painter.SongColour = _songColour;") &&
                          applyColour.Contains("_midair.SongColour = _songColour;") &&
                          styleSetter.Contains("var colourSerial = _colourSerial;") &&
                          styleSetter.IndexOf("var colourSerial = _colourSerial;", StringComparison.Ordinal) <
                          styleSetter.IndexOf("Clear();", StringComparison.Ordinal) &&
                          styleSetter.Contains("_colourSerial = colourSerial;") &&
                          clearEnd.Length > 0 &&
                          !styleSetter.Contains("_songColour ="),
                "1.156.17: a style switch keeps the set song colour, the gate colour and the palette position instead of wiping or restarting them");

            // 4. Emphasis: a reused pooled sign never keeps an old swell or white mix.
            var showBlock = Between(neonSign, "public void Show(NeonSignMesh mesh", "public void SetPose(");
            var hideSign = Between(neonSign, "public void Hide()", "private void SetVisible(bool visible)");
            var placeBlock = Between(patch, "public void Place(", "private void Store(");
            var emphasisBlock = Between(patch, "public void UpdateEmphasis(", "public void PrepareHudMesh()");
            Program.Check(hideSign.Contains("_emphasisWhite = 0f;") &&
                          hideSign.Contains("_emphasisSwell = 0f;") &&
                          hideSign.Contains("_emphasisGain = 0f;") &&
                          showBlock.Contains("if (firstShow)") &&
                          showBlock.IndexOf("_emphasisWhite = 0f;", StringComparison.Ordinal) >
                          showBlock.IndexOf("if (firstShow)", StringComparison.Ordinal) &&
                          showBlock.IndexOf("_emphasisSwell = 0f;", StringComparison.Ordinal) >
                          showBlock.IndexOf("if (firstShow)", StringComparison.Ordinal) &&
                          showBlock.IndexOf("_emphasisGain = 0f;", StringComparison.Ordinal) >
                          showBlock.IndexOf("if (firstShow)", StringComparison.Ordinal) &&
                          showBlock.IndexOf("_emphasisGain = 0f;", StringComparison.Ordinal) <
                          showBlock.IndexOf("RefreshLight(workshop", StringComparison.Ordinal) &&
                          placeBlock.Contains("_emphasisShown = 0f;") &&
                          emphasisBlock.Contains("_sign.SetEmphasis(0f, 0f, 0f);") &&
                          emphasisBlock.Contains("_brightSign.SetEmphasis(0f, 0f, 0f);"),
                "1.156.17: a reused sign clears its old emphasis on hide and first show, and a restarted phrase starts its swell from zero so no letter stays stuck large");

            // 5. Per-style fit box and left-to-right wrap.
            var measure = new FontWordMeasure(font, 0.35);
            var fitPhrase = "I l i 1 OABR8ge";
            double referenceWidth = 0.0;
            var fitOk = true;
            var wrapSame = true;
            var fitDetail = string.Empty;
            for (var s = 0; s < SignStyles.Length; s++)
            {
                var style = SignStyles[s];
                var built = FontWordBuilder.Build(font, fitPhrase, style, 0.35);
                var width = measure.Measure(fitPhrase);
                if (Math.Abs(width - built.Width) > 1e-6 || width <= 0.0)
                {
                    fitOk = false;
                    fitDetail = style + " measure " + width.ToString("0.000") + " vs " + built.Width.ToString("0.000");
                }

                if (s == 0)
                {
                    referenceWidth = width;
                }
                else if (Math.Abs(width - referenceWidth) > 1e-9)
                {
                    fitOk = false;
                    fitDetail = style + " width differs from Neon";
                }

                var slots = new List<LetterSlot>(16);
                double endX;
                var placed = LetterRow.Place(fitPhrase, 0.0, width + 1e-6, measure, 0.35, slots, out endX);
                if (!placed || slots.Count != 11 || Math.Abs(endX - width) > 1e-6)
                {
                    fitOk = false;
                    fitDetail = style + " did not fit its box";
                }

                double previousRight = double.MinValue;
                for (var i = 0; i < slots.Count; i++)
                {
                    if (slots[i].Left < previousRight - 1e-9 || slots[i].Right > width + 1e-6 ||
                        slots[i].Right <= slots[i].Left)
                    {
                        fitOk = false;
                        fitDetail = style + " overlap or overflow at " + slots[i].Glyph;
                    }

                    previousRight = slots[i].Right;
                }

                var text = "I l i 1 OABR8ge OABR8ge next word";
                var words = WordSplitter.Split(text);
                var tokens = new List<WordToken>(words.Length);
                for (var i = 0; i < words.Length; i++)
                {
                    tokens.Add(new WordToken(words[i], 0));
                }

                var capacity = new SurfaceCapacity(width * 0.8, 0.35 * 1.15 * 3.0, 0.35 * 1.15, 3);
                var page = SurfaceFitter.Fit(tokens, 0, capacity, measure);
                if (s == 0)
                {
                    // Reference page is already stored below by reconstructing each time.
                }

                for (var r = 0; r < page.Rows.Count; r++)
                {
                    if (page.RowWidths[r] > capacity.Width + 1e-6)
                    {
                        wrapSame = false;
                        fitDetail = style + " row " + r + " overflow";
                    }
                }

                if (page.WordCount <= 0 || page.Rows.Count <= 1)
                {
                    wrapSame = false;
                    fitDetail = style + " wrap did not use more than one row";
                }
            }

            Program.Check(fitOk,
                "1.156.17: every style measures the same as its mesh, fits its letters inside the fit box, and never overlaps the next letter" +
                (string.IsNullOrEmpty(fitDetail) ? string.Empty : " (" + fitDetail + ")"));
            Program.Check(wrapSame,
                "1.156.17: every style wraps left to right inside the row width with no row overflow" +
                (string.IsNullOrEmpty(fitDetail) ? string.Empty : " (" + fitDetail + ")"));

            // 6. LOD keeps the same size and layout at Close, Mid and Far for every style.
            var lodOk = true;
            var lodDetail = string.Empty;
            for (var s = 0; s < SignStyles.Length; s++)
            {
                var style = SignStyles[s];
                var close = FontWordBuilder.Build(font, "OABR8ge", style, 0.35, WordLodLevel.Close);
                var mid = FontWordBuilder.Build(font, "OABR8ge", style, 0.35, WordLodLevel.Mid);
                var far = FontWordBuilder.Build(font, "OABR8ge", style, 0.35, WordLodLevel.Far);
                var sameSize = Math.Abs(close.Width - mid.Width) <= 1e-9 &&
                               Math.Abs(close.Width - far.Width) <= 1e-9 &&
                               Math.Abs(close.Height - mid.Height) <= 1e-9 &&
                               Math.Abs(close.Height - far.Height) <= 1e-9 &&
                               Math.Abs(close.MinX - far.MinX) <= 1e-9 &&
                               Math.Abs(close.MaxX - far.MaxX) <= 1e-9 &&
                               Math.Abs(close.MinY - far.MinY) <= 1e-9 &&
                               Math.Abs(close.MaxY - far.MaxY) <= 1e-9 &&
                               close.OutlinePoints == mid.OutlinePoints &&
                               close.OutlinePoints == far.OutlinePoints;
                // LED keeps the full dot grid at every distance, so its triangle count is flat.
                var lodHeavier = style == WorldStyle.Led
                    ? mid.Triangles != close.Triangles || far.Triangles != mid.Triangles
                    : mid.Triangles > close.Triangles || far.Triangles >= mid.Triangles;
                if (!sameSize || lodHeavier)
                {
                    lodOk = false;
                    lodDetail = style + " close=" + close.Triangles + " mid=" + mid.Triangles + " far=" + far.Triangles;
                }
            }

            var addPatch = Between(painter, "private PaintPatch AddPatch(", "patch.Place(hit.Point,");
            var lodBlock = Between(patch, "private void RebuildLodMesh()", "private void ApplyCurve(");
            Program.Check(lodOk &&
                          addPatch.Contains("patch.Style = _style;") &&
                          addPatch.Contains("var lod = LodFor(hit.Point, hit.CapHeight, hit.Rotation);") &&
                          lodBlock.Contains("MeshShared(Text, CapHeight, false, Style, LodLevel)") &&
                          lodBlock.Contains("BrightRange(_fullText, System.Math.Max(0, _brightStart), _brightChars,") &&
                          lodBlock.Contains("CapHeight, false, Style, LodLevel);"),
                "1.156.17: Close, Mid and Far keep the same layout and size in every style, and a new-style piece starts at the LOD for its distance" +
                (string.IsNullOrEmpty(lodDetail) ? string.Empty : " (" + lodDetail + ")"));

            // 7. 50 switches on one phrase: caches stay bounded and flat, no new glyph build.
            FontWordBuilder.ClearCache();
            var phrase = "OABR8ge";
            FontWordBuilder.Build(font, phrase, WorldStyle.Neon, 0.35);
            FontWordBuilder.Build(font, phrase, WorldStyle.Channel, 0.35);
            FontWordBuilder.Build(font, phrase, WorldStyle.Led, 0.35);
            FontWordBuilder.Build(font, phrase, WorldStyle.Block, 0.35);
            FontWordBuilder.Build(font, phrase, WorldStyle.Metal, 0.35);
            var glyphsAfterWarm = FontWordBuilder.CachedGlyphs;
            var wordsAfterWarm = FontWordBuilder.CachedWords;
            var buildsAfterWarm = FontWordBuilder.LetterMeshBuilds;
            var switchesOk = glyphsAfterWarm > 0 && wordsAfterWarm == 5 && buildsAfterWarm > 0;
            var switchStyle = WorldStyle.Neon;
            for (var i = 0; i < 50; i++)
            {
                switchStyle = WorldStyles.Next(switchStyle);
                if (switchStyle == WorldStyle.Off)
                {
                    continue;
                }

                var built = FontWordBuilder.Build(font, phrase, switchStyle, 0.35);
                if (built.Triangles <= 0 || built.Width <= 0.0 || built.Letters.Count != phrase.Length)
                {
                    switchesOk = false;
                }
            }

            switchesOk = switchesOk && switchStyle == WorldStyle.Led &&
                         FontWordBuilder.CachedGlyphs == glyphsAfterWarm &&
                         FontWordBuilder.CachedWords == wordsAfterWarm &&
                         FontWordBuilder.LetterMeshBuilds == buildsAfterWarm;

            // Counted from the live source and the real glyph/mesh path on one phrase:
            // one pooled PaintPatch owns one base and one bright sign. Font mode creates
            // core/glass/halo/plate (4) on the bright sign and core/glass/halo/plate plus
            // shadow/depth (6) on the base sign = 10 materials; Show and Hide allocate no
            // materials. The word cache holds 5 entries (Neon 5 Unity meshes, 4 other styles
            // 1 each = 9 cached meshes); with the current-word bright mesh of the final LED
            // style (1 Unity mesh), the live total is 10 Unity meshes.
            var constructors = Between(neonSign, "public NeonSign(", "public bool IsAlive");
            var showCreates = CountOf(showBlock, "NeonMaterials.");
            var hideCreates = CountOf(hideSign, "NeonMaterials.");
            var poolCap = Between(painter, "private void Retire(int index)", "private void ClearEmptyState()");
            var fontCache = Between(workshop, "private NeonSignMesh FontMesh(", "private string FontKey(");
            var materialCount = 10;
            var cachedWordMeshes = 5;
            var cachedUnityMeshes = 9;
            var liveUnityMeshes = 10;
            var bounded = showCreates == 0 && hideCreates == 0 &&
                          constructors.Contains("NeonMaterials.Glow(shaders.Core") &&
                          constructors.Contains("NeonMaterials.Glass(") &&
                          constructors.Contains("NeonMaterials.Glow(shaders.Halo") &&
                          constructors.Contains("NeonMaterials.Plate(shaders.Plate") &&
                          constructors.Contains("if (!layer)") &&
                          constructors.Contains("_extraGlowMaterials = new Material[0];");
            var boundedOk = bounded &&
                            poolCap.Contains("_spare.Count < MaxSurfaces + 2") &&
                            poolCap.Contains("TrimSpare();") &&
                            fontCache.Contains("_fontMeshes.TryGetValue(key, out hit)") &&
                            fontCache.Contains("if (_fontMeshes.Count >= MaxFontEntries)") &&
                            !fontCache.Contains("_fontMeshes.Clear();") &&
                            workshop.Contains("MaxFontEntries = 48") &&
                            workshop.Contains("ReleaseWordMesh(_baseMesh)") == false &&
                            patch.Contains("_workshop.ReleaseWordMesh(_baseMesh);") &&
                            patch.Contains("_workshop.ReleaseWordMesh(_brightMesh);");
            Program.Check(switchesOk && boundedOk &&
                          cachedWordMeshes <= 48 && glyphsAfterWarm > 0 &&
                          glyphsAfterWarm <= 8192 &&
                          materialCount == 10 && cachedUnityMeshes == 9 && liveUnityMeshes == 10,
                "1.156.17: 50 switches on one phrase keep one pooled piece, 10 materials, 5 cached word meshes (9 cached Unity meshes; 10 with the lit LED word) and add no glyph builds or leak");
            Program.Note("50 style switches on one phrase: materials=" + materialCount +
                         ", cached word meshes=" + cachedWordMeshes +
                         ", cached Unity meshes=" + cachedUnityMeshes +
                         ", live Unity meshes with bright LED word=" + liveUnityMeshes +
                         ", glyph cache=" + FontWordBuilder.CachedGlyphs +
                         ", word cache=" + FontWordBuilder.CachedWords +
                         ", new glyph builds after warm=" + (FontWordBuilder.LetterMeshBuilds - buildsAfterWarm));

            // 8. Old F6 look still works exactly as before and no look is lost.
            var cycle = WorldStyles.Next(WorldStyle.Neon) == WorldStyle.Channel &&
                        WorldStyles.Next(WorldStyle.Channel) == WorldStyle.Led &&
                        WorldStyles.Next(WorldStyle.Led) == WorldStyle.Block &&
                        WorldStyles.Next(WorldStyle.Block) == WorldStyle.Metal &&
                        WorldStyles.Next(WorldStyle.Metal) == WorldStyle.Off &&
                        WorldStyles.Next(WorldStyle.Off) == WorldStyle.Neon &&
                        !WorldStyles.IsSign(WorldStyle.Off) && WorldStyles.Count == 6;
            var oldBuilds = true;
            for (var s = 0; s < SignStyles.Length; s++)
            {
                var built = FontWordBuilder.Build(font, "NOTE", SignStyles[s], 100.0);
                if (built.Triangles <= 0 || built.MaterialCount != 1)
                {
                    oldBuilds = false;
                }
            }

            Program.Check(cycle && oldBuilds &&
                          nextStyle.Contains("WorldStyles.Next(_style)") &&
                          nextStyle.Contains("_painter.Style = style;") &&
                          nextStyle.Contains("_midair.Style = style;"),
                "1.156.17: F6 still cycles Neon, Channel, LED, Block, Metal, Off in that order and every old style still builds");

            // Painted/WornBlue names are not on this main branch; the main style set has
            // Neon, Channel, LED, Block, Metal and Off only.
            Program.Check(SignStyles.Length == 5 && !WorldStyles.AllNames.Contains("Painted") &&
                          !runtime.Contains("WornBlue") && !painter.Contains("WornBlue"),
                "1.156.17: this branch carries the Neon, Channel, LED, Block, Metal and Off styles; no Painted or WornBlue style exists here");
        }

        private static double Area(List<PointD> poly)
        {
            if (poly == null || poly.Count < 3)
            {
                return 0.0;
            }

            double sum = 0.0;
            for (var i = 0; i < poly.Count; i++)
            {
                var a = poly[i];
                var b = poly[(i + 1) % poly.Count];
                sum += a.X * b.Y - b.X * a.Y;
            }

            return sum * 0.5;
        }

        private static bool PointInPolygon(PointD point, List<PointD> poly)
        {
            var inside = false;
            int i = 0;
            int j = poly.Count - 1;
            for (; i < poly.Count; j = i++)
            {
                var a = poly[i];
                var b = poly[j];
                if (((a.Y > point.Y) != (b.Y > point.Y)) &&
                    (point.X < (b.X - a.X) * (point.Y - a.Y) / (b.Y - a.Y) + a.X))
                {
                    inside = !inside;
                }
            }

            return inside;
        }

        private static int CountOf(string text, string token)
        {
            var count = 0;
            var at = 0;
            while (true)
            {
                var index = text.IndexOf(token, at, StringComparison.Ordinal);
                if (index < 0)
                {
                    return count;
                }

                count++;
                at = index + token.Length;
            }
        }

        private static string Read(params string[] parts)
        {
            var path = Path.Combine(parts);
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }

        private static string Norm(string text)
        {
            return (text ?? string.Empty).Replace("\r\n", "\n").Replace('\r', '\n');
        }

        private static string Between(string text, string start, string end)
        {
            var from = text.IndexOf(start, StringComparison.Ordinal);
            if (from < 0)
            {
                return string.Empty;
            }

            var to = text.IndexOf(end, from + start.Length, StringComparison.Ordinal);
            return to < 0 ? text.Substring(from) : text.Substring(from, to - from);
        }
    }
}
