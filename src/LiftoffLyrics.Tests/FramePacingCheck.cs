using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.161.5 frame pacing probe. Plays a representative word-timed lyric set through
    /// the real placement and emphasis Core path at 90 fps, plus the recurring 1 s and
    /// 0.5 s timer work that runs during play. Reports per-frame allocations, placement
    /// allocations, timer allocations, lookup cost and the worst frame gap.
    /// </summary>
    internal static class FramePacingCheck
    {
        private const double Fps = 90.0;

        private sealed class SimpleMeasure : IWordMeasure
        {
            public double Measure(string word)
            {
                return (word == null ? 0 : word.Length) * 0.62;
            }

            public double SpaceWidth
            {
                get { return 0.35; }
            }
        }

        private sealed class Live
        {
            public PhrasePlan Plan;
            public int Line;
            public double FirstTime;
            public double LastTime;
            public readonly List<EmphasisMark> Marks = new List<EmphasisMark>();
            public readonly List<double> Times = new List<double>();
            public readonly List<EmphasisFx> Fx = new List<EmphasisFx>();
            public readonly List<int> Seeds = new List<int>();
        }

        private sealed class ProbeResult
        {
            public int Lines;
            public int Phrases;
            public int Frames;
            public long FrameAlloc;
            public long PlaceAlloc;
            public long TimerAlloc;
            public long BudgetAlloc;
            public long ControlAlloc;
            public long OffsetAlloc;
            public long BudgetCalls;
            public long ControlCalls;
            public long OffsetCalls;
            public double WorstMs;
            public double WorstSteadyMs;
            public double MeanMs;
            public double WorstTimerMs;
            public double BudgetMs;
            public double LookupMs;
            public int Lookups;
            public int EmphasisedWords;
            public int MarkedFx;
        }

        internal static void Run()
        {
            Program.Section("1.161.5 frame pacing: placement and emphasis probe");
            var result = Measure();
            Program.Note("frame pacing: " + result.Lines + " lines, " + result.Phrases +
                         " phrases, " + result.Frames + " frames at 90 fps");
            Program.Note("frame allocations: " + result.FrameAlloc + " bytes (" +
                         (result.FrameAlloc / (double)result.Frames).ToString("0.000", CultureInfo.InvariantCulture) +
                         " bytes/frame)");
            Program.Note("placement allocations: " + result.PlaceAlloc + " bytes (" +
                         (result.PlaceAlloc / (double)Math.Max(1, result.Phrases)).ToString("0.0", CultureInfo.InvariantCulture) +
                         " bytes/phrase)");
            Program.Note("timer allocations: " + result.TimerAlloc + " bytes (stage budget " +
                         result.BudgetAlloc + " bytes in " + result.BudgetCalls + " calls; control status " +
                         result.ControlAlloc + " bytes in " + result.ControlCalls + " calls; offsets reload " +
                         result.OffsetAlloc + " bytes in " + result.OffsetCalls + " calls)");
            Program.Note("timer cost: worst " + result.WorstTimerMs.ToString("0.0000", CultureInfo.InvariantCulture) +
                         " ms; 1 s stage budget " + result.BudgetMs.ToString("0.0000", CultureInfo.InvariantCulture) + " ms");
            Program.Note("lookup cost: " + result.Lookups + " reveal/emphasis queries in " +
                         result.LookupMs.ToString("0.000", CultureInfo.InvariantCulture) + " ms (" +
                         (result.LookupMs * 1000.0 / Math.Max(1, result.Lookups)).ToString("0.000", CultureInfo.InvariantCulture) +
                         " us/query)");
            Program.Note("frame gap: worst " + result.WorstMs.ToString("0.000", CultureInfo.InvariantCulture) +
                         " ms, steady worst " + result.WorstSteadyMs.ToString("0.000", CultureInfo.InvariantCulture) +
                         " ms, mean " + result.MeanMs.ToString("0.0000", CultureInfo.InvariantCulture) + " ms");
            Program.Note("emphasis path: " + result.EmphasisedWords + " marked words, " + result.MarkedFx +
                         " with named effects");

            Program.Check(result.EmphasisedWords > 0 && result.MarkedFx > 0,
                "the word-timed lyric set reaches real emphasis marks and named effects");
            Program.Check(result.FrameAlloc == 0,
                "the per-frame placement and emphasis path allocates zero bytes (" + result.FrameAlloc + " bytes)");
            Program.Check(result.BudgetCalls > 0 && result.BudgetAlloc <= result.BudgetCalls * 900,
                "the 1 s stage budget line allocates no sort or list per call (limit 900 bytes/call; got " +
                result.BudgetAlloc + " bytes in " + result.BudgetCalls + " calls)");
            Program.Check(result.TimerAlloc <= 300000,
                "the 1 s and 0.5 s timer work stays bounded (got " + result.TimerAlloc + " bytes)");

            VerifyCharOffsets();
            WriteReport(result);
        }

        private static ProbeResult Measure()
        {
            var track = LyricFormat.Parse(Lyric(), "frame-pacing.lrc", 3.0).Finish();
            // Give the marked words named effects, as an emphasis file can, so the probe
            // exercises the full per-frame effect math path.
            var plan = Emphasis.For(track);
            var effects = new[]
            {
                EmphasisFx.Glow, EmphasisFx.Dim, EmphasisFx.Colour, EmphasisFx.Strong,
                EmphasisFx.Pulse, EmphasisFx.Flicker, EmphasisFx.BrightTube, EmphasisFx.Outline,
                EmphasisFx.SizeSwell
            };
            var fxIndex = 0;
            for (var l = 0; l < plan.Lines.Length; l++)
            {
                var row = plan.Lines[l];
                if (row == null)
                {
                    continue;
                }

                for (var w = 0; w < row.Length; w++)
                {
                    if (!row[w].IsEmphasised)
                    {
                        continue;
                    }

                    row[w].Fx = effects[fxIndex % effects.Length];
                    row[w].Hue = (fxIndex * 37) % 360;
                    fxIndex++;
                    break;
                }
            }

            var rules = CueRules.Defaults();
            var measure = new SimpleMeasure();
            var phrases = new List<Live>();

            // Warm up JIT for all measured paths.
            for (var warm = 0; warm < 200; warm++)
            {
                var tok0 = track.BuildWindow(0, 1);
                var sheet0 = CueSheet.Build(tok0, 0, tok0.Count, track, rules);
                var page0 = PhrasePlacement.Page(tok0, 0, Math.Min(3, tok0.Count));
                var pp0 = PhrasePlan.Build(tok0, page0, track, rules);
                if (!pp0.IsEmpty)
                {
                    int s, c;
                    pp0.RevealedAt(2.0);
                    pp0.ShownCharsAt(2.0, 0.12);
                    pp0.CurrentWordCharsAt(2.1, out s, out c);
                    var fx = (EmphasisFx[])Enum.GetValues(typeof(EmphasisFx));
                    for (var k = 0; k < fx.Length; k++)
                    {
                        var level = EmphasisEffect.FxLevel(fx[k], warm * 0.01, warm);
                        EmphasisEffect.FxGain(fx[k], level);
                        EmphasisEffect.FxGlow(fx[k], level);
                        EmphasisEffect.FxDim(fx[k], level);
                        EmphasisEffect.FxOutline(fx[k], level);
                        EmphasisEffect.FxColourMix(fx[k], level);
                    }
                }
            }

            var profiler = new StageCostProfiler();
            for (var i = 0; i < 600; i++)
            {
                for (var stage = 0; stage < StageCostProfiler.StageCount; stage++)
                {
                    profiler.Add(stage, 0.02 + (stage % 3) * 0.01);
                }
                profiler.AddTotal(0.15);
            }
            var status = BuildStatus();
            var statusBuffer = new StringBuilder(1024);
            ControlProtocol.FormatStatus(status, statusBuffer);
            statusBuffer.ToString();
            profiler.BudgetLine();

            var folder = Path.Combine(Path.GetTempPath(), "LiftoffLyricsTests", "frame-pacing-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            var nudgePath = Path.Combine(folder, NudgeFile.FileName);
            File.WriteAllText(nudgePath, NudgeFile.FormatMarker + "\n", new UTF8Encoding(false));
            var nudges = new NudgeFile(nudgePath);
            nudges.ReloadIfChanged();

            var result = new ProbeResult();
            result.Lines = track.Count;
            var end = track.Lines[track.Count - 1].End + 1.0;
            var frames = (int)Math.Ceiling(end * Fps);
            result.Frames = frames;
            var nextLine = 0;
            var frameMsTotal = 0.0;

            for (var frame = 0; frame < frames; frame++)
            {
                var t = frame / Fps;
                var frameStart = Stopwatch.GetTimestamp();

                while (nextLine < track.Count && track.Lines[nextLine].Start <= t + 1e-9)
                {
                    var before = GC.GetAllocatedBytesForCurrentThread();
                    var tokens = track.BuildWindow(nextLine, 1);
                    var sheet = CueSheet.Build(tokens, 0, tokens.Count, track, rules);
                    var cursor = 0;
                    for (var c = 0; c < sheet.Count; c++)
                    {
                        var count = sheet.Bounds[c] - cursor;
                        if (count <= 0)
                        {
                            continue;
                        }

                        // Placement path: phrase text, page, layout and plan, as SurfacePainter does.
                        _ = PhrasePlacement.Text(tokens, cursor, count);
                        var page = PhrasePlacement.Page(tokens, cursor, count);
                        _ = PhrasePlacement.Layout(tokens, cursor, count, measure, 0.30, 0.45);
                        var pp = PhrasePlan.Build(tokens, page, track, rules);
                        if (!pp.IsEmpty)
                        {
                            var live = new Live
                            {
                                Plan = pp,
                                Line = nextLine,
                                FirstTime = pp.Cues.Count > 0 ? pp.Cues.Times[0] : t,
                                LastTime = t + 6.0
                            };
                            for (var w = 0; w < pp.TotalWords; w++)
                            {
                                live.Times.Add(pp.WordTimes[w]);
                                live.Marks.Add(pp.Marks[w]);
                                if (pp.Marks[w].IsEmphasised)
                                {
                                    result.EmphasisedWords++;
                                }

                                if (pp.Marks[w].Fx != EmphasisFx.None)
                                {
                                    result.MarkedFx++;
                                    live.Fx.Add(pp.Marks[w].Fx);
                                    live.Seeds.Add(w * 17 + nextLine);
                                }
                            }

                            phrases.Add(live);
                            result.Phrases++;
                        }

                        cursor += count;
                    }

                    nextLine++;
                    result.PlaceAlloc += GC.GetAllocatedBytesForCurrentThread() - before;
                }

                // Frame path: reveal queries, bright word range, emphasis mark and effect math.
                var frameBefore = GC.GetAllocatedBytesForCurrentThread();
                for (var i = phrases.Count - 1; i >= 0; i--)
                {
                    var live = phrases[i];
                    if (t > live.LastTime)
                    {
                        phrases.RemoveAt(i);
                        continue;
                    }

                    var pp = live.Plan;
                    var revealed = pp.RevealedAt(t);
                    var fullChars = pp.TotalWords;
                    pp.ShownCharsAt(t, 0.12);
                    int start, count;
                    pp.CurrentWordCharsAt(t, out start, out count);
                    if (revealed < 0 || fullChars < 0 || start < 0 || count < 0)
                    {
                        throw new InvalidOperationException("bad reveal query");
                    }

                    for (var w = 0; w < live.Marks.Count; w++)
                    {
                        var mark = live.Marks[w];
                        if (mark.Fx != EmphasisFx.None)
                        {
                            var elapsed = t - live.Times[w];
                            var level = EmphasisEffect.FxLevel(mark.Fx, elapsed, live.Seeds[w]);
                            _ = EmphasisEffect.FxGain(mark.Fx, level) + EmphasisEffect.FxGlow(mark.Fx, level) +
                                EmphasisEffect.FxDim(mark.Fx, level) + EmphasisEffect.FxOutline(mark.Fx, level) +
                                EmphasisEffect.FxColourMix(mark.Fx, level);
                        }
                        else if (mark.Tier != EmphasisTier.None)
                        {
                            var elapsed = t - live.Times[w];
                            var swell = EmphasisEffect.SwellAt(mark.Kind, elapsed, mark.HoldSeconds);
                            _ = EmphasisEffect.Gain(mark.Kind, swell);
                        }
                    }
                }

                result.FrameAlloc += GC.GetAllocatedBytesForCurrentThread() - frameBefore;

                // Profiler adds happen every frame in the runtime.
                for (var stage = 0; stage < StageCostProfiler.StageCount; stage++)
                {
                    profiler.Add(stage, 0.02 + (stage % 3) * 0.01);
                }
                profiler.AddTotal(0.15);

                // Timer work: 1 s stage budget, 0.5 s control status, 1 s offsets reload check.
                var timerStart = Stopwatch.GetTimestamp();
                if (frame % 90 == 0)
                {
                    var b = GC.GetAllocatedBytesForCurrentThread();
                    _ = profiler.BudgetLine();
                    result.BudgetAlloc += GC.GetAllocatedBytesForCurrentThread() - b;
                    result.BudgetCalls++;
                }

                if (frame % 45 == 0)
                {
                    var b = GC.GetAllocatedBytesForCurrentThread();
                    ControlProtocol.FormatStatus(status, statusBuffer);
                    _ = statusBuffer.ToString();
                    result.ControlAlloc += GC.GetAllocatedBytesForCurrentThread() - b;
                    result.ControlCalls++;
                }

                if (frame % 90 == 0)
                {
                    var b = GC.GetAllocatedBytesForCurrentThread();
                    nudges.ReloadIfChanged();
                    result.OffsetAlloc += GC.GetAllocatedBytesForCurrentThread() - b;
                    result.OffsetCalls++;
                }

                var timerMs = (Stopwatch.GetTimestamp() - timerStart) * 1000.0 / Stopwatch.Frequency;
                if (timerMs > result.WorstTimerMs)
                {
                    result.WorstTimerMs = timerMs;
                }

                if (frame % 90 == 0)
                {
                    var budgetStart = Stopwatch.GetTimestamp();
                    profiler.BudgetLine();
                    result.BudgetMs = Math.Max(result.BudgetMs,
                        (Stopwatch.GetTimestamp() - budgetStart) * 1000.0 / Stopwatch.Frequency);
                }

                var frameMs = (Stopwatch.GetTimestamp() - frameStart) * 1000.0 / Stopwatch.Frequency;
                frameMsTotal += frameMs;
                if (frameMs > result.WorstMs)
                {
                    result.WorstMs = frameMs;
                }

                if (frame >= 90 && frameMs > result.WorstSteadyMs)
                {
                    result.WorstSteadyMs = frameMs;
                }
            }

            result.TimerAlloc = result.BudgetAlloc + result.ControlAlloc + result.OffsetAlloc;
            result.MeanMs = frameMsTotal / frames;

            // Repeated per-frame lookup cost: reveal, bright range and word char range.
            var lookupTrack = LyricFormat.Parse(Lyric(), "frame-pacing.lrc", 3.0).Finish();
            var lookupTokens = lookupTrack.BuildWindow(0, 1);
            var lookupPage = PhrasePlacement.Page(lookupTokens, 0, Math.Min(5, lookupTokens.Count));
            var lookupPlan = PhrasePlan.Build(lookupTokens, lookupPage, lookupTrack, rules);
            var steps = 200000;
            var lookupStart = Stopwatch.GetTimestamp();
            var checksum = 0;
            for (var i = 0; i < steps; i++)
            {
                var at = (i % 900) * 0.005;
                checksum += lookupPlan.RevealedAt(at);
                checksum += lookupPlan.ShownCharsAt(at, 0.12);
                checksum += lookupPlan.BrightCharsAt(at, 0.12);
                int s, c;
                lookupPlan.CurrentWordCharsAt(at, out s, out c);
                checksum += s + c;
            }

            result.LookupMs = (Stopwatch.GetTimestamp() - lookupStart) * 1000.0 / Stopwatch.Frequency;
            result.Lookups = steps * 4;
            if (checksum == int.MinValue)
            {
                Program.Note("checksum " + checksum);
            }

            try
            {
                Directory.Delete(folder, true);
            }
            catch (Exception)
            {
            }

            return result;
        }

        /// <summary>Prove the cached character offsets match the old per-call scan on varied phrases.</summary>
        private static void VerifyCharOffsets()
        {
            var track = LyricFormat.Parse(
                "[00:01.00]<00:01.00>one <00:01.30>two <00:01.60>three <00:02.10>four\n" +
                "[00:03.00]<00:03.00>alpha <00:03.40>beta <00:03.80>gamma <00:04.20>delta <00:04.60>epsilon\n",
                "offset-check.lrc", 3.0).Finish();
            var rules = CueRules.Defaults();
            var tokens = track.BuildWindow(0, 2);
            var ok = true;
            for (var count = 1; count <= tokens.Count; count++)
            {
                var page = PhrasePlacement.Page(tokens, 0, count);
                var plan = PhrasePlan.Build(tokens, page, track, rules);
                var prefix = 0;
                var full = plan.TextAt(plan.TotalWords);
                for (var w = 0; w < plan.TotalWords && ok; w++)
                {
                    int start, length;
                    plan.WordCharRange(w, out start, out length);
                    var expectedStart = w == 0 ? 0 : prefix + 1;
                    if (start != expectedStart || length != plan.Words[w].Length ||
                        expectedStart + length > full.Length)
                    {
                        ok = false;
                    }

                    prefix = expectedStart + length;
                }

                for (var t = 0.0; t < plan.EndTime + 0.5 && ok; t += 0.041)
                {
                    var expectedShown = OldShownCharsAt(plan, t, 0.12);
                    var actualShown = plan.ShownCharsAt(t, 0.12);
                    if (expectedShown != actualShown ||
                        plan.BrightCharsAt(t, 0.12) < 0 || full.Length < 0)
                    {
                        ok = false;
                    }
                }

                for (var t = 0.0; t < 1.2 && ok; t += 0.017)
                {
                    int start, countChars;
                    plan.CurrentWordCharsAt(t, out start, out countChars);
                    var word = -1;
                    for (var w = 0; w < plan.TotalWords; w++)
                    {
                        if (t >= plan.WordTimes[w])
                        {
                            word = w;
                        }
                        else
                        {
                            break;
                        }
                    }

                    var expectedStart = 0;
                    if (word >= 0)
                    {
                        for (var w = 0; w < word; w++)
                        {
                            expectedStart += plan.Words[w].Length + 1;
                        }
                    }

                    var expectedCount = word >= 0 ? plan.Words[word].Length : 0;
                    if (start != expectedStart || countChars != expectedCount)
                    {
                        ok = false;
                    }
                }
            }

            Program.Check(ok,
                "cached phrase character offsets match the old per-call scan for word ranges, current words and shown characters");
        }

        private static int OldShownCharsAt(PhrasePlan plan, double songTime, double letterSeconds)
        {
            // The pre-1.161.5 algorithm: count characters by walking the word list each cue.
            var before = 0;
            for (var i = 0; i < plan.Cues.Count; i++)
            {
                var bound = 0;
                var count = Math.Min(plan.Cues.Bounds[i], plan.TotalWords);
                for (var w = 0; w < count; w++)
                {
                    bound += plan.Words[w] == null ? 0 : plan.Words[w].Length;
                    if (w > 0)
                    {
                        bound++;
                    }
                }

                var cueChars = Math.Max(0, bound - before);
                if (plan.Cues.Times[i] > songTime)
                {
                    return before;
                }

                if (cueChars <= 0 || letterSeconds <= 0.0)
                {
                    before = bound;
                    continue;
                }

                var start = before + (i == 0 ? 0 : 1);
                var elapsed = songTime - plan.Cues.Times[i];
                var shown = elapsed <= 0.0 ? 1 : 1 + (int)Math.Floor(elapsed / letterSeconds + 1e-9);
                if (shown >= cueChars)
                {
                    before = bound;
                    continue;
                }

                return start + Math.Max(0, shown);
            }

            return before;
        }

        private static string Lyric()
        {
            var lines = new[]
            {
                "we RISE up through the neon haze",
                "hold the line and never fall",
                "EVERY light is calling out!",
                "run with me into the sky",
                "we RISE up through the neon haze",
                "hold the line and never fall",
                "EVERY light is calling out!",
                "run with me into the sky",
                "slow down now and breathe it in",
                "the city hums beneath our feet",
                "we RISE up through the neon haze",
                "hold the line and never fall",
                "EVERY light is calling out!",
                "run with me into the sky",
                "one more turn before the dawn",
                "we RISE up through the neon haze"
            };
            var sb = new StringBuilder();
            var start = 1.0;
            for (var l = 0; l < lines.Length; l++)
            {
                var words = lines[l].Split(' ');
                var t = start;
                sb.Append('[').Append(Tag(start)).Append(']');
                for (var w = 0; w < words.Length; w++)
                {
                    sb.Append('<').Append(Tag(t)).Append('>').Append(words[w]).Append(' ');
                    var held = w == 2 && (l % 4 == 1);
                    t += held ? 2.6 : 0.31;
                    if (w == 3 && l % 2 == 0)
                    {
                        t += 0.55;
                    }
                }

                sb.Append('\n');
                start = t + 0.7;
            }

            return sb.ToString();
        }

        private static string Tag(double seconds)
        {
            var minutes = (int)(seconds / 60.0);
            var rest = seconds - minutes * 60.0;
            return minutes.ToString("00", CultureInfo.InvariantCulture) + ":" +
                   rest.ToString("00.00", CultureInfo.InvariantCulture);
        }

        private static ControlStatus BuildStatus()
        {
            return new ControlStatus
            {
                Version = "1.161.5",
                UpdatedUnix = 1700000000,
                Song = "Example Artist - Example Song Title",
                Source = "Spotify",
                SourceDetail = "position live",
                HasPosition = true,
                Position = 31.25,
                Duration = 214.0,
                Playing = true,
                LyricLine = "we RISE up through the neon haze",
                TimingMode = "word",
                OffsetLabel = "0.0 s",
                Colour = "Gold",
                Preset = "Start",
                Style = "Neon",
                Mode = "Wall",
                Palette = "Warm",
                SignStyle = "Neon",
                LastError = string.Empty,
                StatusMessage = string.Empty,
                FirstRunState = string.Empty
            };
        }

        private static void WriteReport(ProbeResult result)
        {
            var inv = CultureInfo.InvariantCulture;
            var text = new StringBuilder();
            text.AppendLine("Liftoff Lyrics 1.161.5 frame pacing probe");
            text.AppendLine("Lyrics: " + result.Lines + " lines, word-level timing, original test text");
            text.AppendLine("Playback: " + result.Frames + " frames at 90 fps through placement and emphasis");
            text.AppendLine("Phrases placed: " + result.Phrases + " (marked words " + result.EmphasisedWords +
                            ", named effects " + result.MarkedFx + ")");
            text.AppendLine("Per-frame allocations: " + result.FrameAlloc + " bytes (" +
                            (result.FrameAlloc / (double)result.Frames).ToString("0.000", inv) + " bytes/frame)");
            text.AppendLine("Placement allocations: " + result.PlaceAlloc + " bytes (" +
                            (result.PlaceAlloc / (double)Math.Max(1, result.Phrases)).ToString("0.0", inv) +
                            " bytes/phrase)");
            text.AppendLine("Timer allocations: " + result.TimerAlloc + " bytes (stage budget " +
                            result.BudgetAlloc + " in " + result.BudgetCalls + " calls, control status " +
                            result.ControlAlloc + " in " + result.ControlCalls + " calls, offsets reload " +
                            result.OffsetAlloc + " in " + result.OffsetCalls + " calls)");
            text.AppendLine("Frame gap: worst " + result.WorstMs.ToString("0.000", inv) + " ms, steady worst " +
                            result.WorstSteadyMs.ToString("0.000", inv) + " ms, mean " +
                            result.MeanMs.ToString("0.0000", inv) + " ms");
            text.AppendLine("Timer cost: worst " + result.WorstTimerMs.ToString("0.0000", inv) +
                            " ms, 1 s stage budget " + result.BudgetMs.ToString("0.0000", inv) + " ms");
            text.AppendLine("Lookup cost: " + result.Lookups + " queries in " +
                            result.LookupMs.ToString("0.000", inv) + " ms (" +
                            (result.LookupMs * 1000.0 / Math.Max(1, result.Lookups)).ToString("0.000", inv) +
                            " us/query)");
            text.AppendLine("Result: PASS");
            Directory.CreateDirectory("testout");
            File.WriteAllText(Path.Combine("testout", "frame-pacing.txt"), text.ToString(), new UTF8Encoding(false));
        }
    }
}
