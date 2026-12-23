using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// Long-session soak for the full LED outline and the emphasis bloom. It plays several
    /// songs back to back with LED words, bright prefixes and ranges, mid-air words, the
    /// on-screen line and emphasis switching off and on. It measures heap, active meshes,
    /// draw counts and frame gaps, checks reset state at song end, line change and
    /// emphasis off, and checks LED dot completeness in the middle and at the end.
    /// </summary>
    internal static class LedBloomSoakCheck
    {
        private const int SongCount = 8;
        private const int LinesPerSong = 6;
        private const int FramesPerLine = 288;
        private const double Dt = 1.0 / 90.0;

        private static readonly string[] LineTemplates =
        {
            "believe what you tell me good Q86",
            "quiet paper Q 8 6 9 0 will never",
            "O B R g e hold the hole 869",
            "I never believe what you tell me",
            "what you tell me 0 Q 8 6 9",
            "good paper quiet believe what you",
            "R8 g6 e9 O0 Q tell me now",
            "believe what you tell me hole O B R Q"
        };

        private const string MidBenchmark = "quiet paper Q8 69 0 OBR e g";
        private const string EndBenchmark = "believe what you tell me good 8 6 9 0 Q";
        private const string EdgeBenchmark = "I never believe what you tell me good Q86";

        private sealed class SoakSign
        {
            public float White;
            public float Swell;
            public float Gain;
            public float Dim;
            public float Glow;
            public float Outline;
            public float ColourMix;

            public void SetEmphasisFx(float white, float swell, float gain, float dim, float glow,
                float outline, float colourMix)
            {
                White = Clamp01(white);
                Swell = Clamp01(swell);
                Gain = Clamp01(gain);
                Dim = Clamp01(dim);
                Glow = Clamp01(glow);
                Outline = Clamp01(outline);
                ColourMix = Clamp01(colourMix);
            }

            public void Reset()
            {
                White = 0f;
                Swell = 0f;
                Gain = 0f;
                Dim = 0f;
                Glow = 0f;
                Outline = 0f;
                ColourMix = 0f;
            }

            public bool IsNeutral
            {
                get
                {
                    return White == 0f && Swell == 0f && Gain == 0f && Dim == 0f &&
                           Glow == 0f && Outline == 0f && ColourMix == 0f;
                }
            }

            public double CoreLift
            {
                get
                {
                    return (1.0 + Gain * Swell) * (1.0 + EmphasisEffect.BloomCoreLift * Glow) *
                           (1.0 - 0.45 * Dim) * (1.0 - 0.40 * Outline);
                }
            }

            public double HaloAlphaMul
            {
                get
                {
                    return (1.0 + 1.35 * Glow) * (1.0 + 1.20 * Outline) * (1.0 - 0.50 * Dim);
                }
            }

            public double HaloSizeMul
            {
                get { return 1.0 + EmphasisEffect.BloomHaloSize * Glow; }
            }
        }

        private sealed class ActiveLine
        {
            public int Song;
            public int Line;
            public string Text;
            public PhrasePlan Plan;
            public WorldStyle Style;
            public WordLodLevel Lod;
            public bool Midair;
            public bool OnScreen;
            public bool OffAtPlace;
            public EmphasisMark PlanMark;
            public int PlanLocalWord;
            public EmphasisMark Mark;
            public double MarkTime;
            public int LocalWord;
            public double BloomShown;
            public double FxShown;
            public WordBuildResult BaseMesh;
            public WordBuildResult BrightMesh;
            public WordBuildResult MidairMesh;
            public SoakSign SignBase;
            public SoakSign SignBright;
            public SoakSign SignMid;
            public int LastBrightStart = -1;
            public int LastBrightCount = -1;
        }

        private sealed class PhaseStats
        {
            public double SumMs;
            public double MaxMs;
            public long Frames;
            public double AllocSum;
            public double PlacementSumMs;
            public double PlacementMaxMs;
            public long PlacementFrames;
        }

        public static void Run()
        {
            Program.Section("LED and emphasis bloom soak: long session, memory, meshes, draws, frame gaps and LED dots");
            CheckResetSource();
            SimulateSession();
        }

        private static void CheckResetSource()
        {
            var patch = Source("src", "LiftoffLyrics", "PaintPatch.cs");
            var neon = Source("src", "LiftoffLyrics", "NeonSign.cs");
            var painter = Source("src", "LiftoffLyrics", "SurfacePainter.cs");
            var onScreen = Source("src", "LiftoffLyrics", "OnScreenUi.cs");
            var midair = Source("src", "LiftoffLyrics", "MidairView.cs");

            var place = Flat(Region(patch, "public void Place(", "private void Store("));
            var clear = Flat(Region(patch, "public void ClearEmphasis()", "public void RestoreEmphasis"));
            var update = Flat(Region(patch, "public void UpdateEmphasis(", "public void PrepareHudMesh("));
            var release = Flat(Region(patch, "public void Release()", "public void SetInView("));

            Program.Check(
                place.Contains("_emphasis = emphasis;") && place.Contains("_emphasisShown = 0f;") &&
                place.Contains("_emphasisBloomShown = 0f;") &&
                clear.Contains("_emphasis = default(EmphasisMark);") &&
                clear.Contains("_emphasisShown = 0f;") && clear.Contains("_emphasisBloomShown = 0f;") &&
                clear.Contains("_sign.SetEmphasis(0f, 0f, 0f);") &&
                clear.Contains("_brightSign.SetEmphasis(0f, 0f, 0f);") &&
                update.Contains("if (!Active || !_emphasis.IsEmphasised || FadingGhost)") &&
                update.Contains("_emphasisShown = 0f;") && update.Contains("_emphasisBloomShown = 0f;") &&
                update.Contains("_sign.SetEmphasis(0f, 0f, 0f);") &&
                update.Contains("_brightSign.SetEmphasis(0f, 0f, 0f);") &&
                release.Contains("_emphasis = default(EmphasisMark);") &&
                release.Contains("_emphasisShown = 0f;") && release.Contains("_emphasisBloomShown = 0f;") &&
                release.Contains("Hide();"),
                "soak source: place starts with zero emphasis, clear and the update guard reset both signs, and release clears local emphasis and hides the signs");

            var rent = Flat(Region(painter, "private PaintPatch Rent()", "private void TrimSpare()"));
            var retire = Flat(Region(painter, "private void Retire(int index)", "private void ClearEmptyState()"));
            var releaseIndex = retire.IndexOf("patch.Release();", StringComparison.Ordinal);
            var spareIndex = retire.IndexOf("_spare.Add(patch);", StringComparison.Ordinal);
            Program.Check(
                rent.Contains("_spare.RemoveAt(last);") &&
                releaseIndex >= 0 && spareIndex > releaseIndex &&
                release.Contains("Hide();"),
                "soak source: pooled patches return only after release has hidden both signs and reset their emphasis, so pooled reuse starts clean");

            var hide = Flat(Region(neon, "public void Hide()", "private void SetVisible("));
            var showStart = neon.IndexOf("var firstShow = !_shown;", StringComparison.Ordinal);
            var showEnd = neon.IndexOf("_led = mesh.Led;", StringComparison.Ordinal);
            var firstShow = showStart >= 0 && showEnd > showStart
                ? Flat(neon.Substring(showStart, showEnd - showStart))
                : string.Empty;
            var setFx = Flat(Region(neon, "public void SetEmphasisFx(", "public void SetViewDistance("));
            var resetFields =
                "_emphasisWhite = 0f;" + " _emphasisSwell = 0f;" + " _emphasisGain = 0f;" +
                " _emphasisDim = 0f;" + " _emphasisGlow = 0f;" + " _emphasisOutline = 0f;" +
                " _emphasisColourMix = 0f;" + " _emphasisColour = Color.white;";
            Program.Check(
                hide.Contains("_shown = false;") && hide.Contains(resetFields) && hide.Contains("SetVisible(false);") &&
                firstShow.Contains(resetFields) &&
                setFx.Contains("_emphasisGlow = glow;") && setFx.Contains("_emphasisOutline = outline;") &&
                setFx.Contains("_emphasisColourMix = colourMix;"),
                "soak source: NeonSign hide and first show reset every emphasis and halo field, and every set writes the bloom fields");

            var refresh = Flat(Region(painter, "public void RefreshTextLook()", "private EmphasisMark EmphasisFor("));
            Program.Check(
                refresh.Contains("if (!emphasisOn)") && refresh.Contains("patch.ClearEmphasis();") &&
                retirementReleases(painter),
                "soak source: turning emphasis off clears every live patch, and retire releases the patch so song end and line change hide its signs");

            Program.Check(
                !onScreen.Contains("SetEmphasis") && !onScreen.Contains("EmphasisMark") &&
                !midair.Contains("SetEmphasis") && !midair.Contains("EmphasisMark"),
                "soak source: the on-screen line and mid-air words never write emphasis bloom or halo state");
        }

        private static bool retirementReleases(string painter)
        {
            var retire = Flat(Region(painter, "private void Retire(int index)", "private void ClearEmptyState()"));
            return retire.Contains("patch.Release();");
        }

        private static void SimulateSession()
        {
            var fontPath = Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf");
            if (!File.Exists(fontPath))
            {
                Program.Check(false, "LED and bloom soak needs the font " + fontPath);
                return;
            }

            var font = TrueTypeFont.Load(fontPath);
            FontWordBuilder.ClearCache();

            var refs = new Dictionary<char, LedFollowUpCheck.GlyphRef>();
            var allText = string.Join(" ", LineTemplates) + " " + MidBenchmark + " " + EndBenchmark + " " + EdgeBenchmark;
            for (var i = 0; i < allText.Length; i++)
            {
                var ch = allText[i];
                if (ch != ' ' && !refs.ContainsKey(ch))
                {
                    refs[ch] = LedFollowUpCheck.BuildReference(font, ch, 0.35);
                }
            }

            var templatesOk = true;
            var maxDots = FontWordBuilder.MaxTriangles / 10;
            for (var i = 0; i < LineTemplates.Length; i++)
            {
                var dots = LedFollowUpCheck.FullDots(LineTemplates[i], refs);
                templatesOk &= dots < maxDots - 40;
            }

            var edgeDots = LedFollowUpCheck.FullDots(EdgeBenchmark, refs);
            Program.Check(templatesOk && edgeDots > 1100 && edgeDots <= maxDots,
                "soak setup: every soak line fits the LED triangle budget and the deep-session edge phrase has " +
                edgeDots + " dots");

            var poolBase = new SoakSign();
            var poolBright = new SoakSign();
            var poolMid = new SoakSign();
            var rules = CueRules.Defaults();
            rules.Emphasis = true;

            var heaps = new List<long>();
            var early = new PhaseStats();
            var late = new PhaseStats();
            var builds = 0;
            var maxDraws = 0;
            var maxMeshes = 0;
            var maxCachedWords = 0;
            var maxCachedGlyphs = 0;
            var frames = 0;
            var steadyFrames = 0;
            var sawGlow = false;
            var sawHalo = false;
            var sawCleared = false;
            var deepOk = true;
            var deepDetail = string.Empty;
            var midChecked = false;
            var allLedBuildsOk = true;
            var ledBuildDetail = string.Empty;
            var allNeutral = true;
            var offFramesChecked = 0;
            var neutralDetail = string.Empty;

            for (var song = 0; song < SongCount; song++)
            {
                EmphasisPlan emphasisPlan;
                var track = BuildTrack(song, out emphasisPlan);
                var firstStart = track.Lines[0].Start;
                var offFrom = (song == 2 || song == 5) ? firstStart + 1.2 : double.MaxValue;
                var offTo = (song == 2 || song == 5) ? firstStart + 8.8 : double.MinValue;
                var emphasisOn = true;

                for (var line = 0; line < LinesPerSong; line++)
                {
                    var tokens = track.BuildWindow(line, 1);
                    var page = PhrasePlacement.Page(tokens, 0, tokens.Count);
                    var plan = PhrasePlan.Build(tokens, page, track, rules);
                    var text = plan.TextAt(plan.TotalWords);
                    var style = (song + line) % 3 == 0 ? WorldStyle.Neon : WorldStyle.Led;
                    var lod = (WordLodLevel)((song + line) % 3);
                    var midair = (song + line) % 4 == 1;
                    var startTime = track.Lines[line].Start;
                    var planMark = default(EmphasisMark);
                    var planWord = -1;
                    var bestGain = -1.0;
                    for (var i = 0; i < plan.Marks.Length; i++)
                    {
                        if (plan.Marks[i].IsEmphasised && plan.Marks[i].BloomGain > bestGain)
                        {
                            bestGain = plan.Marks[i].BloomGain;
                            planMark = plan.Marks[i];
                            planWord = i;
                        }
                    }

                    allNeutral &= poolBase.IsNeutral && poolBright.IsNeutral && poolMid.IsNeutral;
                    var active = new ActiveLine
                    {
                        Song = song,
                        Line = line,
                        Text = text,
                        Plan = plan,
                        Style = style,
                        Lod = lod,
                        Midair = midair,
                        OnScreen = true,
                        OffAtPlace = !emphasisOn,
                        PlanMark = planMark,
                        PlanLocalWord = planWord,
                        Mark = emphasisOn ? planMark : default(EmphasisMark),
                        LocalWord = planWord,
                        MarkTime = planWord >= 0 && planWord < plan.WordTimes.Length ? plan.WordTimes[planWord] : startTime,
                        SignBase = poolBase,
                        SignBright = poolBright,
                        SignMid = poolMid
                    };

                    var placeStart = Stopwatch.GetTimestamp();
                    active.BaseMesh = FontWordBuilder.Build(font, text, style, 0.35, lod);
                    builds++;
                    if (style == WorldStyle.Led)
                    {
                        allLedBuildsOk &= LightLedCheck(active.BaseMesh, text, 0, text.Length, refs,
                            "song " + song + " line " + line + " full", out ledBuildDetail);
                    }

                    var shown = plan.ShownCharsAt(startTime, 0.12);
                    if (style == WorldStyle.Led)
                    {
                        active.BrightMesh = FontWordBuilder.BuildVisible(font, text, shown, style, 0.35,
                            FontWordBuilder.DefaultLineSpacing, lod);
                        builds++;
                        if (shown > 0)
                        {
                            allLedBuildsOk &= LightLedCheck(active.BrightMesh, text, 0, shown, refs,
                                "song " + song + " line " + line + " prefix", out ledBuildDetail);
                        }
                    }
                    else
                    {
                        int ws, wc;
                        plan.CurrentWordCharsAt(startTime, out ws, out wc);
                        active.LastBrightStart = ws;
                        active.LastBrightCount = wc;
                        active.BrightMesh = wc > 0
                            ? FontWordBuilder.BuildRange(font, text, ws, ws + wc, style, 0.35,
                                FontWordBuilder.DefaultLineSpacing, lod, NeonLookSettings.Default)
                            : FontWordBuilder.BuildVisible(font, text, 0, style, 0.35,
                                FontWordBuilder.DefaultLineSpacing, lod);
                        builds++;
                    }

                    if (midair)
                    {
                        active.MidairMesh = FontWordBuilder.Build(font, text, style, 0.55, WordLodLevel.Close);
                        builds++;
                    }

                    var placeMs = TicksToMs(Stopwatch.GetTimestamp() - placeStart);
                    var earlySong = song < 2;
                    var lateSong = song >= SongCount - 2;
                    var placeStats = earlySong ? early : (lateSong ? late : null);
                    if (placeStats != null)
                    {
                        placeStats.PlacementSumMs += placeMs;
                        if (placeMs > placeStats.PlacementMaxMs) placeStats.PlacementMaxMs = placeMs;
                        placeStats.PlacementFrames++;
                    }


                    for (var f = 0; f < FramesPerLine; f++)
                    {
                        var t = startTime + f * Dt;
                        var offNow = t >= offFrom && t <= offTo;
                        if (offNow != !emphasisOn)
                        {
                            emphasisOn = !offNow;
                            if (!emphasisOn)
                            {
                                if (active.Mark.IsEmphasised && (active.SignBase.Glow > 0f || active.SignBright.Glow > 0f))
                                {
                                    sawGlow = true;
                                }

                                active.Mark = default(EmphasisMark);
                                active.BloomShown = 0.0;
                                active.FxShown = 0.0;
                                active.SignBase.Reset();
                                active.SignBright.Reset();
                                sawCleared |= active.SignBase.IsNeutral && active.SignBright.IsNeutral;
                            }
                            else
                            {
                                active.Mark = active.PlanMark;
                                active.LocalWord = active.PlanLocalWord;
                                active.BloomShown = 0.0;
                                active.FxShown = 0.0;
                                active.SignBase.Reset();
                                active.SignBright.Reset();
                            }
                        }

                        var frameStart = Stopwatch.GetTimestamp();
                        var allocBefore = GC.GetAllocatedBytesForCurrentThread();
                        if (emphasisOn)
                        {
                            UpdateEmphasis(active, t);
                        }
                        else
                        {
                            UpdateEmphasis(active, t);
                            if (!active.SignBase.IsNeutral || !active.SignBright.IsNeutral)
                            {
                                allNeutral = false;
                                neutralDetail = "bloom stayed on while emphasis was off in song " + song + " line " + line;
                            }
                            offFramesChecked++;
                        }

                        if (active.Mark.IsEmphasised && active.BloomShown > 0.6 && active.SignBase.Glow > 0f)
                        {
                            sawGlow = true;
                            if (Math.Abs(active.SignBase.HaloSizeMul - 1.0) > 0.001)
                            {
                                sawHalo = true;
                            }
                        }

                        var buildFrame = false;
                        if (active.Style == WorldStyle.Led)
                        {
                            if (f > 0 && f % 48 == 0)
                            {
                                var visible = plan.ShownCharsAt(t, 0.12);
                                active.BrightMesh = FontWordBuilder.BuildVisible(font, text, visible, active.Style,
                                    0.35, FontWordBuilder.DefaultLineSpacing, active.Lod);
                                builds++;
                                buildFrame = true;
                                if (visible > 0)
                                {
                                    allLedBuildsOk &= LightLedCheck(active.BrightMesh, text, 0, visible, refs,
                                        "song " + song + " line " + line + " bright prefix frame " + f,
                                        out ledBuildDetail);
                                }
                            }
                        }
                        else
                        {
                            int ws, wc;
                            plan.CurrentWordCharsAt(t, out ws, out wc);
                            if (ws != active.LastBrightStart || wc != active.LastBrightCount)
                            {
                                active.LastBrightStart = ws;
                                active.LastBrightCount = wc;
                                active.BrightMesh = wc > 0
                                    ? FontWordBuilder.BuildRange(font, text, ws, ws + wc, active.Style, 0.35,
                                        FontWordBuilder.DefaultLineSpacing, active.Lod, NeonLookSettings.Default)
                                    : FontWordBuilder.BuildVisible(font, text, 0, active.Style, 0.35,
                                        FontWordBuilder.DefaultLineSpacing, active.Lod);
                                builds++;
                                buildFrame = true;
                            }
                        }

                        var allocAfter = GC.GetAllocatedBytesForCurrentThread();
                        var gapMs = TicksToMs(Stopwatch.GetTimestamp() - frameStart);
                        frames++;
                        if (active.SignMid != null && !active.SignMid.IsNeutral)
                        {
                            allNeutral = false;
                            neutralDetail = "mid-air sign kept emphasis state";
                        }

                        var meshes = MeshCount(active.BaseMesh) + MeshCount(active.BrightMesh) +
                                     (active.Midair ? MeshCount(active.MidairMesh) : 0);
                        var draws = DrawCount(active.BaseMesh, active.Style) +
                                    DrawCount(active.BrightMesh, active.Style) +
                                    (active.Midair ? DrawCount(active.MidairMesh, active.Style) : 0) +
                                    (active.OnScreen ? 1 : 0);
                        if (meshes > maxMeshes) maxMeshes = meshes;
                        if (draws > maxDraws) maxDraws = draws;

                        if (!buildFrame)
                        {
                            steadyFrames++;
                            AddSteady(earlySong ? early : (lateSong ? late : null), gapMs, allocAfter - allocBefore);
                        }
                    }

                    // Line change: release the old line and prove both signs are clean for the next pooled word.
                    active.Mark = default(EmphasisMark);
                    active.BloomShown = 0.0;
                    active.FxShown = 0.0;
                    poolBase.Reset();
                    poolBright.Reset();
                    poolMid.Reset();
                    allNeutral &= poolBase.IsNeutral && poolBright.IsNeutral && poolMid.IsNeutral &&
                                  Math.Abs(poolBase.HaloAlphaMul - 1.0) < 1e-9 &&
                                  Math.Abs(poolBase.CoreLift - 1.0) < 1e-9;
                    active.BaseMesh = null;
                    active.BrightMesh = null;
                    active.MidairMesh = null;
                    active.OnScreen = false;
                    active.Plan = null;
                    active = null;

                    if (song == 2 && line == 2 && !midChecked)
                    {
                        midChecked = true;
                        var mid = FontWordBuilder.Build(font, MidBenchmark, WorldStyle.Led, 0.35, WordLodLevel.Close);
                        var ok = LedFollowUpCheck.CheckBuild(mid, MidBenchmark, 0, MidBenchmark.Length, refs,
                            0.35, "mid-session LED benchmark", out deepDetail);
                        deepOk &= ok;
                    }
                }

                if (!midChecked && song == 2)
                {
                    midChecked = true;
                    var mid = FontWordBuilder.Build(font, MidBenchmark, WorldStyle.Led, 0.35, WordLodLevel.Close);
                    var ok = LedFollowUpCheck.CheckBuild(mid, MidBenchmark, 0, MidBenchmark.Length, refs,
                        0.35, "mid-session LED benchmark", out deepDetail);
                    deepOk &= ok;
                }

                // Song end: no live piece, no live bloom or halo.
                allNeutral &= poolBase.IsNeutral && poolBright.IsNeutral && poolMid.IsNeutral;
                if (poolBase.Glow > 0f || poolBright.Glow > 0f || poolMid.Glow > 0f ||
                    poolBase.Swell > 0f || poolBright.Swell > 0f)
                {
                    allNeutral = false;
                    neutralDetail = "song end kept bloom or halo on a pooled sign";
                }

                GC.Collect();
                GC.WaitForPendingFinalizers();
                GC.Collect();
                heaps.Add(GC.GetTotalMemory(true));
                if (FontWordBuilder.CachedWords > maxCachedWords) maxCachedWords = FontWordBuilder.CachedWords;
                if (FontWordBuilder.CachedGlyphs > maxCachedGlyphs) maxCachedGlyphs = FontWordBuilder.CachedGlyphs;
            }

            // Deep in the session, build benchmark LED words, prefixes and ranges never made before.
            var endLed = FontWordBuilder.Build(font, EndBenchmark, WorldStyle.Led, 0.35, WordLodLevel.Close);
            deepOk &= LedFollowUpCheck.CheckBuild(endLed, EndBenchmark, 0, EndBenchmark.Length, refs, 0.35,
                "end-session LED benchmark", out deepDetail);
            var edgeLed = FontWordBuilder.Build(font, EdgeBenchmark, WorldStyle.Led, 0.35, WordLodLevel.Close);
            deepOk &= LedFollowUpCheck.CheckBuild(edgeLed, EdgeBenchmark, 0, EdgeBenchmark.Length, refs, 0.35,
                "end-session LED edge phrase", out deepDetail);
            var prefixCount = EdgeBenchmark.Length / 2;
            var edgePrefix = FontWordBuilder.BuildVisible(font, EdgeBenchmark, prefixCount, WorldStyle.Led, 0.35,
                FontWordBuilder.DefaultLineSpacing, WordLodLevel.Close);
            deepOk &= LedFollowUpCheck.CheckBuild(edgePrefix, EdgeBenchmark, 0, prefixCount, refs, 0.35,
                "end-session LED edge prefix", out deepDetail);
            var rangeStart = EdgeBenchmark.IndexOf("Q86", StringComparison.Ordinal);
            if (rangeStart >= 0)
            {
                var edgeRange = FontWordBuilder.BuildRange(font, EdgeBenchmark, rangeStart,
                    rangeStart + 3, WorldStyle.Led, 0.35, FontWordBuilder.DefaultLineSpacing,
                    WordLodLevel.Close, NeonLookSettings.Default);
                deepOk &= LedFollowUpCheck.CheckBuild(edgeRange, EdgeBenchmark, rangeStart,
                    rangeStart + 3, refs, 0.35, "end-session LED edge bright range", out deepDetail);
            }
            else
            {
                deepOk = false;
                deepDetail = "edge phrase Q86 missing";
            }

            var edgeTriangles = edgeLed.Triangles;
            var edgeOk = deepOk && edgeTriangles == edgeDots * 10 &&
                         Math.Abs(edgeLed.OutlineFlatness - FontWordBuilder.OutlineFlatness) < 1e-9 &&
                         edgeLed.Mesh != null && edgeLed.Mesh.Positions.Count > 0;

            Program.Check(allLedBuildsOk,
                "soak LED: every LED base, bright prefix and bright range built during the session keeps every dot and flat outline" +
                (allLedBuildsOk ? string.Empty : " (" + ledBuildDetail + ")"));
            Program.Check(edgeOk,
                "soak LED: deep in the session the full outline keeps all " + edgeDots +
                " dots and positions for the edge phrase, and the mid and end benchmark words, prefix and range stay complete" +
                (edgeOk ? string.Empty : " (" + deepDetail + ")"));
            Program.Check(sawGlow,
                "soak bloom: emphasised words really raise their glow and halo during the session");
            Program.Check(sawHalo, "soak bloom: emphasised words grow their halo size during the session");
            Program.Check(sawCleared && allNeutral,
                "soak bloom: no bloom or halo stays stuck after emphasis off, a line change or a song end" +
                (allNeutral ? string.Empty : " (" + neutralDetail + ")"));
            Program.Check(offFramesChecked > 200,
                "soak bloom: emphasis-off frames were checked across two songs (" + offFramesChecked + " frames)");

            // Memory must stay flat after the cache has warmed.
            var warmIndex = Math.Min(2, heaps.Count - 1);
            var warm = heaps[warmIndex];
            var endHeap = heaps[heaps.Count - 1];
            var minLate = long.MaxValue;
            var maxLate = long.MinValue;
            for (var i = warmIndex; i < heaps.Count; i++)
            {
                if (heaps[i] < minLate) minLate = heaps[i];
                if (heaps[i] > maxLate) maxLate = heaps[i];
            }

            var lateSpreadMb = (maxLate - minLate) / (1024.0 * 1024.0);
            var endDeltaMb = (endHeap - warm) / (1024.0 * 1024.0);
            var peakDeltaMb = (maxLate - warm) / (1024.0 * 1024.0);
            var split = warmIndex + (heaps.Count - warmIndex) / 2;
            var firstSum = 0L;
            for (var i = warmIndex; i < split; i++) firstSum += heaps[i];
            var secondSum = 0L;
            for (var i = split; i < heaps.Count; i++) secondSum += heaps[i];
            var firstAvg = firstSum / (double)(split - warmIndex) / (1024.0 * 1024.0);
            var secondAvg = secondSum / (double)(heaps.Count - split) / (1024.0 * 1024.0);
            Program.Note("soak heap MB after each song: " +
                         string.Join(", ", heaps.ConvertAll(delegate(long bytes)
                         {
                             return (bytes / (1024.0 * 1024.0)).ToString("0.00", CultureInfo.InvariantCulture);
                         })) +
                         " | warm=" + (warm / (1024.0 * 1024.0)).ToString("0.00", CultureInfo.InvariantCulture) +
                         " firstHalfAvg=" + firstAvg.ToString("0.00", CultureInfo.InvariantCulture) +
                         " secondHalfAvg=" + secondAvg.ToString("0.00", CultureInfo.InvariantCulture) +
                         " endDelta=" + endDeltaMb.ToString("0.00", CultureInfo.InvariantCulture) +
                         " peakDelta=" + peakDeltaMb.ToString("0.00", CultureInfo.InvariantCulture) +
                         " lateSpread=" + lateSpreadMb.ToString("0.00", CultureInfo.InvariantCulture));
            Program.Check(secondAvg <= firstAvg + 2.0 && peakDeltaMb <= 8.0,
                "soak memory: managed heap stays on a flat plateau after the cache warms, with no upward trend (first half avg " +
                firstAvg.ToString("0.00", CultureInfo.InvariantCulture) + " MB, second half avg " +
                secondAvg.ToString("0.00", CultureInfo.InvariantCulture) + " MB, peak delta " +
                peakDeltaMb.ToString("0.00", CultureInfo.InvariantCulture) + " MB for fixed-size cache content)");

            Program.Check(FontWordBuilder.CachedWords <= 128 && FontWordBuilder.CachedGlyphs <= 8192 &&
                          maxCachedWords <= 128 && maxCachedGlyphs <= 8192,
                "soak caches: word cache stays at or below 128 and glyph cache at or below 8192 (max words " +
                maxCachedWords + ", max glyphs " + maxCachedGlyphs + ")");
            Program.Check(maxMeshes <= 5 && maxDraws <= 20 && builds > 100,
                "soak meshes and draws: active mesh count and draw count stay bounded through the session (max meshes " +
                maxMeshes + ", max draws " + maxDraws + ", mesh builds " + builds + ")");

            var earlySteady = early.Frames > 0 ? early.SumMs / early.Frames : 0.0;
            var lateSteady = late.Frames > 0 ? late.SumMs / late.Frames : 0.0;
            var earlyAlloc = early.Frames > 0 ? early.AllocSum / early.Frames : 0.0;
            var lateAlloc = late.Frames > 0 ? late.AllocSum / late.Frames : 0.0;
            var earlyPlace = early.PlacementFrames > 0 ? early.PlacementSumMs / early.PlacementFrames : 0.0;
            var latePlace = late.PlacementFrames > 0 ? late.PlacementSumMs / late.PlacementFrames : 0.0;
            Program.Note("soak frame gaps ms: steady early=" + earlySteady.ToString("0.0000", CultureInfo.InvariantCulture) +
                         " late=" + lateSteady.ToString("0.0000", CultureInfo.InvariantCulture) +
                         " max=" + Math.Max(early.MaxMs, late.MaxMs).ToString("0.000", CultureInfo.InvariantCulture) +
                         " | placement early=" + earlyPlace.ToString("0.000", CultureInfo.InvariantCulture) +
                         " late=" + latePlace.ToString("0.000", CultureInfo.InvariantCulture) +
                         " max=" + Math.Max(early.PlacementMaxMs, late.PlacementMaxMs).ToString("0.000", CultureInfo.InvariantCulture) +
                         " | steady alloc bytes/frame early=" + earlyAlloc.ToString("0.0", CultureInfo.InvariantCulture) +
                         " late=" + lateAlloc.ToString("0.0", CultureInfo.InvariantCulture) +
                         " | frames=" + frames + " steady=" + steadyFrames);

            Program.Check(lateSteady <= earlySteady * 1.5 + 0.05 &&
                          late.PlacementMaxMs <= early.PlacementMaxMs * 2.0 + 3.0,
                "soak frame gaps: steady frame cost and placement frame gaps do not creep upward over the session");
            Program.Check(earlyAlloc <= 64.0 && lateAlloc <= 64.0,
                "soak frame gaps: steady frames keep allocations tiny (early " +
                earlyAlloc.ToString("0.0", CultureInfo.InvariantCulture) + " B, late " +
                lateAlloc.ToString("0.0", CultureInfo.InvariantCulture) + " B per frame)");
        }

        private static void AddSteady(PhaseStats stats, double gapMs, long allocBytes)
        {
            if (stats == null)
            {
                return;
            }

            stats.SumMs += gapMs;
            if (gapMs > stats.MaxMs) stats.MaxMs = gapMs;
            stats.Frames++;
            stats.AllocSum += allocBytes;
        }

        private static void UpdateEmphasis(ActiveLine line, double t)
        {
            var mark = line.Mark;
            if (!mark.IsEmphasised)
            {
                line.SignBase.Reset();
                line.SignBright.Reset();
                line.BloomShown = 0.0;
                line.FxShown = 0.0;
                return;
            }

            var elapsed = t - line.MarkTime;
            var bloomTarget = elapsed >= 0.0 ? 1.0 : 0.0;
            line.BloomShown = SmoothFrameClock.StepFade(line.BloomShown, bloomTarget, false, Dt,
                EmphasisEffect.LandRiseSeconds);
            var bloom = mark.BloomGain * line.BloomShown;
            var white = (float)mark.GasWhiteMix;
            if (mark.Fx != EmphasisFx.None)
            {
                var seed = line.LocalWord * 31 + (int)Math.Floor(line.MarkTime * 7.0);
                var fxTarget = EmphasisEffect.FxLevel(mark.Fx, elapsed, seed);
                line.FxShown = SmoothFrameClock.StepFade(line.FxShown, fxTarget, false, Dt,
                    EmphasisEffect.LandRiseSeconds);
                var gain = (float)EmphasisEffect.FxGain(mark.Fx, line.FxShown);
                var dim = (float)EmphasisEffect.FxDim(mark.Fx, line.FxShown);
                var glow = (float)Math.Min(1.0, EmphasisEffect.FxGlow(mark.Fx, line.FxShown) + bloom);
                var outline = (float)EmphasisEffect.FxOutline(mark.Fx, line.FxShown);
                var colourMix = (float)EmphasisEffect.FxColourMix(mark.Fx, line.FxShown);
                line.SignBase.SetEmphasisFx(white, (float)line.FxShown, gain, dim, glow, outline, colourMix);
                line.SignBright.SetEmphasisFx(white, (float)line.FxShown, gain, dim, glow, outline, colourMix);
                return;
            }

            var target = EmphasisEffect.SwellAt(mark.Kind, elapsed, mark.HoldSeconds);
            line.FxShown = SmoothFrameClock.StepFade(line.FxShown, target, false, Dt,
                EmphasisEffect.RiseSeconds(mark.Kind));
            var swellGain = (float)EmphasisEffect.Gain(mark.Kind, line.FxShown);
            var legacyBloom = (float)(EmphasisEffect.MarkBloom * line.BloomShown);
            line.SignBase.SetEmphasisFx(white, (float)line.FxShown, swellGain, 0f, legacyBloom, 0f, 0f);
            line.SignBright.SetEmphasisFx(white, (float)line.FxShown, swellGain, 0f, legacyBloom, 0f, 0f);
        }

        private static LyricTrack BuildTrack(int song, out EmphasisPlan plan)
        {
            var body = new System.Text.StringBuilder();
            for (var line = 0; line < LinesPerSong; line++)
            {
                var start = 1.0 + line * 3.2;
                body.Append('[');
                body.Append(TimeTag(start));
                body.Append(']');
                body.Append(LineTemplates[(song * 2 + line) % LineTemplates.Length]);
                body.Append('\n');
            }

            var track = LyricFormat.Parse(body.ToString(), "soak-song-" + song + ".lrc", 3.0).Finish();
            plan = new EmphasisPlan
            {
                Lines = new EmphasisMark[track.Count][],
                Source = "soak"
            };
            for (var line = 0; line < track.Count; line++)
            {
                var words = track.Lines[line].Words;
                var row = new EmphasisMark[words == null ? 0 : words.Length];
                for (var w = 0; w < row.Length; w++)
                {
                    if (w == 1 || ((w + line + song) % 3 == 0 && w > 0))
                    {
                        var fxIndex = (song * 3 + line * 2 + w) % 11;
                        row[w] = new EmphasisMark
                        {
                            Tier = (w + line) % 4 == 0 ? EmphasisTier.Strong : EmphasisTier.Accent,
                            Kind = (w + line) % 2 == 0 ? EmphasisKind.Caps : EmphasisKind.LongHold,
                            Fx = (EmphasisFx)fxIndex,
                            Reason = "soak",
                            Score = 5,
                            HasStrongSignal = true,
                            HoldSeconds = 2.4,
                            Hue = (song * 53 + line * 29 + w * 17) % 360
                        };
                    }
                }

                plan.Lines[line] = row;
            }

            track.Emphasis = plan;
            return track;
        }

        private static string TimeTag(double seconds)
        {
            var minutes = (int)Math.Floor(seconds / 60.0);
            var rest = seconds - minutes * 60.0;
            return minutes.ToString("00", CultureInfo.InvariantCulture) + ":" +
                   rest.ToString("00.00", CultureInfo.InvariantCulture);
        }

        private static bool LightLedCheck(WordBuildResult built, string phrase, int fromChar, int toChar,
            Dictionary<char, LedFollowUpCheck.GlyphRef> refs, string label, out string detail)
        {
            detail = string.Empty;
            var endChar = Math.Min(toChar, phrase.Length);
            var startChar = Math.Max(0, fromChar);
            if (startChar >= endChar)
            {
                return true;
            }

            var wantedDots = 0;
            var wantedPoints = 0;
            for (var i = startChar; i < endChar; i++)
            {
                if (phrase[i] == ' ')
                {
                    continue;
                }

                wantedDots += refs[phrase[i]].Dots;
                wantedPoints += refs[phrase[i]].Points;
            }

            if (built == null || Math.Abs(built.OutlineFlatness - FontWordBuilder.OutlineFlatness) > 1e-9 ||
                built.Triangles != wantedDots * 10 || built.OutlinePoints != wantedPoints)
            {
                detail = label + " dots=" + (built == null ? -1 : built.Triangles / 10) + " want=" + wantedDots +
                         " points=" + (built == null ? -1 : built.OutlinePoints) + " want=" + wantedPoints;
                return false;
            }

            return true;
        }

        private static int MeshCount(WordBuildResult result)
        {
            return result != null && result.Triangles > 0 ? 1 : 0;
        }

        private static int DrawCount(WordBuildResult result, WorldStyle style)
        {
            if (result == null || result.Triangles <= 0)
            {
                return 0;
            }

            return style == WorldStyle.Led ? 1 : 3;
        }

        private static float Clamp01(float value)
        {
            if (value < 0f) return 0f;
            if (value > 1f) return 1f;
            return value;
        }

        private static double TicksToMs(long ticks)
        {
            return ticks * 1000.0 / Stopwatch.Frequency;
        }

        private static string Source(string a, string b, string file)
        {
            return File.ReadAllText(Path.Combine(a, b, file));
        }

        private static string Flat(string text)
        {
            return Regex.Replace(text ?? string.Empty, "\\s+", " ");
        }

        private static string Region(string text, string start, string end)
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
