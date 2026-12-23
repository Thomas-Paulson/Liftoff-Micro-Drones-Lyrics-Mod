using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.161.16 safe-round checks around the newest changes: heavy frame pacing with cached
    /// phrase offsets, stage budget line and offset file reload; the AI marks cache path
    /// rules; and the single MediaWatcher instance, stale temp file and abandoned lock.
    /// No game is used. The MediaWatcher media read needs Windows; on other hosts only
    /// the lock and write helpers are exercised.
    /// </summary>
    internal static class RoundOneOneSixOneSixCheck
    {
        private const double Fps = 90.0;

        private const string SampleLrc =
            "[00:01.00]WOW!! loud now here\n" +
            "[00:04.00]plain words number one here\n" +
            "[00:07.00]plain words number two here\n" +
            "[00:10.00]plain words number three here\n" +
            "[00:13.00]plain words number four here\n" +
            "[00:16.00]plain words number five here\n";

        private const string MarksContent =
            "{\"marks\":[{\"line\":0,\"word\":1,\"time\":1.0,\"effect\":\"strong\",\"reason\":\"test hook\",\"hue\":0}]}";

        private const string FakeKey = "gsk_1616_fake_secret_do_not_leak";

        public static void Run()
        {
            Program.Section("1.161.16 safe round checks: heavy frame pacing, AI cache names, MediaWatcher instance");

            HeavyFramePacing();
            OffsetsAndBudget();
            AiCacheExtra();
            MediaWatcherSingleInstance();

            var report = new StringBuilder();
            report.AppendLine("Liftoff Lyrics 1.161.16 safe round checks.");
            Directory.CreateDirectory("testout");
            File.WriteAllText(Path.Combine("testout", "round-1.161.16.txt"), report.ToString());
        }

        // ------------------------------------------------------------------ heavy frame pacing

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
            public readonly List<double> Times = new List<double>();
            public readonly List<EmphasisMark> Marks = new List<EmphasisMark>();
            public readonly List<int> Seeds = new List<int>();
        }

        private sealed class HeavyResult
        {
            public int Lines;
            public int Words;
            public int AiMarks;
            public int Frames;
            public int MaxLive;
            public int Phrases;
            public int MarkedWords;
            public int MarkedEffects;
            public long FrameAlloc;
            public long PlaceAlloc;
            public long BudgetAlloc;
            public long ControlAlloc;
            public long OffsetAlloc;
            public long BudgetCalls;
            public long ControlCalls;
            public long OffsetCalls;
            public long OffsetEditAlloc;
            public double WorstMs;
            public double WorstSteadyMs;
            public double MeanMs;
            public double WorstTimerMs;
            public double BudgetMs;
            public double LookupMs;
            public int Lookups;
            public int OffsetEditSeen;
        }

        private static void HeavyFramePacing()
        {
            Program.Section("1.161.16 heavy frame pacing: long song, many signs, AI marks, pause, stop, restart");

            var temp = Path.Combine(Path.GetTempPath(), "LiftoffLyrics-1616-pace-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(temp);
            var lyricPath = Path.Combine(temp, "Heavy Artist - Heavy Song.lrc");
            var lyric = HeavyLyric();
            File.WriteAllText(lyricPath, lyric, new UTF8Encoding(false));

            var track = LyricFormat.Parse(lyric, lyricPath, 3.0).Finish();
            var totalWords = EmphasisFile.TotalWords(track);
            var cap = Math.Max(1, EmphasisEffects.SongCapFor(totalWords));
            var entryCount = Math.Min(track.Count, cap);
            var entries = new List<EmphasisEntry>();
            var hookEffects = new[] { "strong", "glow", "colour", "pulse", "flicker", "outline", "size_swell", "bright_tube", "dim", "accent" };
            for (var l = 0; l < entryCount; l++)
            {
                var line = track.Lines[l];
                var text = line == null || line.Words == null || line.Words.Length < 2 ? "RISE" : line.Words[1];
                var effect = hookEffects[l % hookEffects.Length];
                entries.Add(new EmphasisEntry
                {
                    Line = l,
                    Word = 1,
                    Time = line != null ? line.Start : 1.0,
                    Text = text,
                    Effect = effect,
                    Reason = "heavy probe hook",
                    Hue = effect == "colour" ? (l * 37) % 360 : 0
                });
            }

            var json = EmphasisExport.BuildJson("Heavy Artist - Heavy Song", "Heavy Artist", "Heavy Song", "ai",
                EmphasisAi.Model, entries);
            File.WriteAllText(EmphasisExport.JsonPathFor(lyricPath), json, new UTF8Encoding(false));
            File.WriteAllText(EmphasisExport.TxtPathFor(lyricPath),
                EmphasisExport.BuildText("Heavy Artist - Heavy Song", "ai", entries), new UTF8Encoding(false));
            var read = EmphasisFile.LoadForTrack(track, lyricPath);
            var aiSource = track.Emphasis != null && track.Emphasis.Source == "file";

            var rules = CueRules.Defaults();
            var measure = new SimpleMeasure();
            var result = new HeavyResult();
            result.Lines = track.Count;
            result.Words = totalWords;
            result.AiMarks = entries.Count;

            // Warm up the JIT for every path measured below.
            for (var warm = 0; warm < 150; warm++)
            {
                var tok0 = track.BuildWindow(0, 1);
                var page0 = PhrasePlacement.Page(tok0, 0, Math.Min(4, tok0.Count));
                var pp0 = PhrasePlan.Build(tok0, page0, track, rules);
                if (!pp0.IsEmpty)
                {
                    pp0.RevealedAt(2.0);
                    pp0.ShownCharsAt(2.0, 0.12);
                    pp0.BrightCharsAt(2.0, 0.12);
                    int s, c;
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

            var nudgePath = Path.Combine(temp, NudgeFile.FileName);
            var seedNudges = new NudgeFile(nudgePath);
            seedNudges.Set("Heavy Artist", "Heavy Song", 200.0, 0.25);
            var nudges = new NudgeFile(nudgePath);
            nudges.ReloadIfChanged();
            var editSeenAt = -1;

            var phrases = new List<Live>();
            var placed = new bool[track.Count];
            double songT = 0.0;
            var nextLine = 0;
            var frameIndex = 0;
            var frameMsTotal = 0.0;
            var segment = 0;
            var segmentFrame = 0;
            var segmentFrames = 0;
            var segmentsBuilt = false;
            var stopSong = false;
            var paused = false;

            // Segment plan: play 0..55, pause 1.5 s at 55, play to 100, seek to 130 and play to 175,
            // stop 0.5 s, restart the same song at 0 and play 20 s.
            var segSeconds = new[] { 55.0, 1.5, 45.0, 45.0, 0.5, 20.0 };
            segmentFrames = (int)Math.Ceiling(segSeconds[0] * Fps);
            var totalFramesEstimate = 0;
            for (var i = 0; i < segSeconds.Length; i++)
            {
                totalFramesEstimate += (int)Math.Ceiling(segSeconds[i] * Fps);
            }

            result.Frames = totalFramesEstimate;
            var started = Stopwatch.GetTimestamp();
            while (segment < segSeconds.Length)
            {
                var frameStart = Stopwatch.GetTimestamp();
                if (!segmentsBuilt || segmentFrame >= segmentFrames)
                {
                    segment++;
                    if (segment >= segSeconds.Length)
                    {
                        break;
                    }

                    segmentsBuilt = true;
                    segmentFrame = 0;
                    segmentFrames = (int)Math.Ceiling(segSeconds[segment] * Fps);
                    if (segment == 1)
                    {
                        // Pause: the player reports paused at the same place; words hold.
                        paused = true;
                    }
                    else if (segment == 2)
                    {
                        paused = false;
                    }
                    else if (segment == 3)
                    {
                        // Seek forward to 130 s: the game clears the old signs and places new ones.
                        songT = 130.0;
                        phrases.Clear();
                        Array.Clear(placed, 0, placed.Length);
                        nextLine = 0;
                        while (nextLine < track.Count && track.Lines[nextLine].End < songT)
                        {
                            nextLine++;
                        }
                    }
                    else if (segment == 4)
                    {
                        // Mid-song stop: old signs clear and the song ends.
                        stopSong = true;
                        phrases.Clear();
                        Array.Clear(placed, 0, placed.Length);
                        nextLine = track.Count;
                    }
                    else if (segment == 5)
                    {
                        // Restart of the same song from 0.
                        stopSong = false;
                        paused = false;
                        songT = 0.0;
                        phrases.Clear();
                        Array.Clear(placed, 0, placed.Length);
                        nextLine = 0;
                    }
                }

                frameIndex++;
                segmentFrame++;

                // Advance the song place while playing (not in pause, stop or before a fresh seek).
                if (!paused && !stopSong)
                {
                    var isSeekSegmentStart = segment == 3 && segmentFrame == 1;
                    if (!isSeekSegmentStart)
                    {
                        songT += 1.0 / Fps;
                    }
                }

                // Placement path: build signs for the current line and two lines ahead (many
                // visible signs on the walls), as the runtime queue does.
                if (!stopSong)
                {
                    var horizon = songT + 7.0;
                    while (nextLine < track.Count && track.Lines[nextLine].Start <= horizon)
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
                                    FirstTime = pp.Cues.Count > 0 ? pp.Cues.Times[0] : songT,
                                    LastTime = (track.Lines[nextLine].CueEnd > track.Lines[nextLine].Start
                                        ? track.Lines[nextLine].CueEnd
                                        : track.Lines[nextLine].End) + 1.0
                                };
                                for (var w = 0; w < pp.TotalWords; w++)
                                {
                                    live.Times.Add(pp.WordTimes[w]);
                                    live.Marks.Add(pp.Marks[w]);
                                    if (pp.Marks[w].IsEmphasised)
                                    {
                                        result.MarkedWords++;
                                    }

                                    if (pp.Marks[w].Fx != EmphasisFx.None)
                                    {
                                        result.MarkedEffects++;
                                    }
                                }

                                phrases.Add(live);
                                result.Phrases++;
                                if (phrases.Count > result.MaxLive)
                                {
                                    result.MaxLive = phrases.Count;
                                }
                            }

                            cursor += count;
                        }

                        result.PlaceAlloc += GC.GetAllocatedBytesForCurrentThread() - before;
                        placed[nextLine] = true;
                        nextLine++;
                    }
                }

                // Frame path: reveal, bright range and emphasis math for every visible sign.
                var frameBefore = GC.GetAllocatedBytesForCurrentThread();
                for (var i = phrases.Count - 1; i >= 0; i--)
                {
                    var live = phrases[i];
                    if (songT > live.LastTime)
                    {
                        phrases.RemoveAt(i);
                        continue;
                    }

                    var pp = live.Plan;
                    var revealed = pp.RevealedAt(songT);
                    pp.ShownCharsAt(songT, 0.12);
                    pp.BrightCharsAt(songT, 0.12);
                    int start, count;
                    pp.CurrentWordCharsAt(songT, out start, out count);
                    if (revealed < 0 || start < 0 || count < 0)
                    {
                        throw new InvalidOperationException("bad reveal query in heavy probe");
                    }

                    for (var w = 0; w < live.Marks.Count; w++)
                    {
                        var mark = live.Marks[w];
                        if (mark.Fx != EmphasisFx.None)
                        {
                            var elapsed = songT - live.Times[w];
                            var seed = w * 17 + live.Line;
                            var level = EmphasisEffect.FxLevel(mark.Fx, elapsed, seed);
                            _ = EmphasisEffect.FxGain(mark.Fx, level) + EmphasisEffect.FxGlow(mark.Fx, level) +
                                EmphasisEffect.FxDim(mark.Fx, level) + EmphasisEffect.FxOutline(mark.Fx, level) +
                                EmphasisEffect.FxColourMix(mark.Fx, level);
                        }
                        else if (mark.Tier != EmphasisTier.None)
                        {
                            var elapsed = songT - live.Times[w];
                            var swell = EmphasisEffect.SwellAt(mark.Kind, elapsed, mark.HoldSeconds);
                            _ = EmphasisEffect.Gain(mark.Kind, swell);
                        }
                    }
                }

                result.FrameAlloc += GC.GetAllocatedBytesForCurrentThread() - frameBefore;

                for (var stage = 0; stage < StageCostProfiler.StageCount; stage++)
                {
                    profiler.Add(stage, 0.02 + (stage % 3) * 0.01);
                }

                profiler.AddTotal(0.15);

                var timerStart = Stopwatch.GetTimestamp();
                if (frameIndex % 90 == 0)
                {
                    var b = GC.GetAllocatedBytesForCurrentThread();
                    _ = profiler.BudgetLine();
                    result.BudgetAlloc += GC.GetAllocatedBytesForCurrentThread() - b;
                    result.BudgetCalls++;
                }

                if (frameIndex % 45 == 0)
                {
                    var b = GC.GetAllocatedBytesForCurrentThread();
                    ControlProtocol.FormatStatus(status, statusBuffer);
                    _ = statusBuffer.ToString();
                    result.ControlAlloc += GC.GetAllocatedBytesForCurrentThread() - b;
                    result.ControlCalls++;
                }

                if (frameIndex % 90 == 0)
                {
                    if (editSeenAt < 0 && frameIndex > 6 * 90)
                    {
                        // One edit of LyricOffsets.txt while the heavy run is going, as a user would.
                        File.WriteAllText(nudgePath,
                            "# Liftoff Lyrics - your timing shift per recording, in seconds.\n" +
                            NudgeFile.FormatMarker + "\n" +
                            OffsetKey.Recording("Heavy Artist", "Heavy Song", 200.0) + "\t0.60\n",
                            new UTF8Encoding(false));
                        var bEdit = GC.GetAllocatedBytesForCurrentThread();
                        var changed = nudges.ReloadIfChanged();
                        result.OffsetEditAlloc += GC.GetAllocatedBytesForCurrentThread() - bEdit;
                        editSeenAt = changed && Math.Abs(nudges.Get("Heavy Artist", "Heavy Song", 200.0) - 0.60) < 1e-9 ? 1 : 0;
                    }
                    else
                    {
                        var b = GC.GetAllocatedBytesForCurrentThread();
                        nudges.ReloadIfChanged();
                        result.OffsetAlloc += GC.GetAllocatedBytesForCurrentThread() - b;
                        result.OffsetCalls++;
                    }
                }

                var timerMs = (Stopwatch.GetTimestamp() - timerStart) * 1000.0 / Stopwatch.Frequency;
                if (timerMs > result.WorstTimerMs)
                {
                    result.WorstTimerMs = timerMs;
                }

                if (frameIndex % 90 == 0)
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

                if (frameIndex >= 90 && frameMs > result.WorstSteadyMs)
                {
                    result.WorstSteadyMs = frameMs;
                }
            }

            result.Frames = frameIndex;
            result.MeanMs = frameMsTotal / Math.Max(1, frameIndex);
            result.OffsetEditSeen = editSeenAt;

            // Repeated lookup cost on the heavy, AI-marked track.
            var lookupTokens = track.BuildWindow(0, 1);
            var lookupPage = PhrasePlacement.Page(lookupTokens, 0, Math.Min(5, lookupTokens.Count));
            var lookupPlan = PhrasePlan.Build(lookupTokens, lookupPage, track, rules);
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

            Program.Note("heavy frame pacing: " + result.Lines + " lines, " + result.Words +
                         " words, " + result.AiMarks + " AI marks, " + result.Frames +
                         " frames at 90 fps, max visible signs " + result.MaxLive +
                         ", phrases placed " + result.Phrases);
            Program.Note("frame allocations: " + result.FrameAlloc + " bytes (" +
                         (result.FrameAlloc / (double)Math.Max(1, result.Frames)).ToString("0.000", CultureInfo.InvariantCulture) +
                         " bytes/frame); placement " + result.PlaceAlloc + " bytes (" +
                         (result.PlaceAlloc / (double)Math.Max(1, result.Phrases)).ToString("0.0", CultureInfo.InvariantCulture) +
                         " bytes/phrase)");
            Program.Note("timer allocations: stage budget " + result.BudgetAlloc + " bytes in " + result.BudgetCalls +
                         " calls, control status " + result.ControlAlloc + " bytes in " + result.ControlCalls +
                         " calls, offsets reload " + result.OffsetAlloc + " bytes in " + result.OffsetCalls +
                         " calls, one offset edit " + result.OffsetEditAlloc + " bytes");
            Program.Note("timer cost: worst " + result.WorstTimerMs.ToString("0.0000", CultureInfo.InvariantCulture) +
                         " ms; 1 s stage budget " + result.BudgetMs.ToString("0.0000", CultureInfo.InvariantCulture) + " ms");
            Program.Note("lookup cost: " + result.Lookups + " reveal/bright/current queries in " +
                         result.LookupMs.ToString("0.000", CultureInfo.InvariantCulture) + " ms (" +
                         (result.LookupMs * 1000.0 / Math.Max(1, result.Lookups)).ToString("0.000", CultureInfo.InvariantCulture) +
                         " us/query)");
            Program.Note("frame gap: worst " + result.WorstMs.ToString("0.000", CultureInfo.InvariantCulture) +
                         " ms, steady worst " + result.WorstSteadyMs.ToString("0.000", CultureInfo.InvariantCulture) +
                         " ms, mean " + result.MeanMs.ToString("0.0000", CultureInfo.InvariantCulture) + " ms");

            Program.Check(read.Found && read.Valid && aiSource && result.AiMarks > 0 &&
                          result.MarkedWords > 0 && result.MarkedEffects > 0,
                "heavy probe uses real AI marks from a saved file (" + result.AiMarks + " marks, " +
                result.MarkedWords + " marked words, " + result.MarkedEffects + " named effects, source " +
                (track.Emphasis != null ? track.Emphasis.Source : "none") + ", found " + read.Found +
                ", valid " + read.Valid + ", rejected " + read.Rejected + ", message '" + read.Message + "')");
            Program.Check(result.MaxLive >= 3,
                "heavy probe keeps many signs visible at once (max " + result.MaxLive + " live signs)");
            Program.Check(result.FrameAlloc == 0,
                "heavy frame path across pause, seek, stop and restart allocates zero bytes (" +
                result.FrameAlloc + " bytes over " + result.Frames + " frames)");
            Program.Check(result.BudgetCalls > 0 && result.BudgetAlloc <= result.BudgetCalls * 900,
                "the 1 s stage budget line stays bounded under heavy load (" + result.BudgetAlloc +
                " bytes in " + result.BudgetCalls + " calls)");
            Program.Check(result.ControlCalls > 0 && result.ControlAlloc <= result.ControlCalls * 2500,
                "the 0.5 s control status line stays bounded under heavy load (" + result.ControlAlloc +
                " bytes in " + result.ControlCalls + " calls)");
            Program.Check(result.OffsetCalls > 0 && result.OffsetAlloc <= result.OffsetCalls * 200,
                "the 1 s offsets reload check allocates almost nothing while the file is unchanged (" +
                result.OffsetAlloc + " bytes in " + result.OffsetCalls + " calls)");
            Program.Check(result.OffsetEditSeen == 1,
                "an edit to LyricOffsets.txt during the heavy run is seen and the new offset value is read (" +
                result.OffsetEditSeen + ")");

            try
            {
                Directory.Delete(temp, true);
            }
            catch (Exception)
            {
            }
        }

        private static string HeavyLyric()
        {
            var hooks = new[] { "RISE", "NEON", "SKY", "LIGHT", "FIRE", "ECHO" };
            var sb = new StringBuilder();
            var start = 1.0;
            for (var l = 0; l < 48; l++)
            {
                var words = new[] { "we", hooks[l % hooks.Length], "up", "tonight", "again" };
                var t = start;
                sb.Append('[').Append(Tag(start)).Append(']');
                for (var w = 0; w < words.Length; w++)
                {
                    sb.Append('<').Append(Tag(t)).Append('>').Append(words[w]).Append(' ');
                    t += w == 1 && l % 4 == 1 ? 2.2 : 0.31;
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
                Song = "Heavy Artist - Heavy Song",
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

        // ------------------------------------------------------------------ offsets, budget line, conductor

        private static void OffsetsAndBudget()
        {
            Program.Section("1.161.16 offsets, stage budget line and conductor seek/restart/song checks");

            BudgetLineReference();
            NudgeFileReload();
            ConductorOffsetsScenario();
        }

        private static string OldBudgetLine(StageCostProfiler profiler)
        {
            var total = profiler.TotalStats();
            var slow = profiler.SlowStages();
            var totalOver = total.Frames > 0 &&
                            (total.AverageMs > StageCostProfiler.FrameBudgetMs + 1e-9 ||
                             total.WorstMs > StageCostProfiler.WorstBudgetMs + 1e-9);
            var head = "Stage budget: " + ((slow.Count == 0 && !totalOver) ? "PASS" : "FAIL") +
                       " - whole mod avg " + StageCostProfiler.Ms(total.AverageMs) + " (limit " +
                       StageCostProfiler.Ms(StageCostProfiler.FrameBudgetMs) + "), worst " +
                       StageCostProfiler.Ms(total.WorstMs) + " (limit " +
                       StageCostProfiler.Ms(StageCostProfiler.WorstBudgetMs) + "); ";
            if (slow.Count == 0 && !totalOver)
            {
                return head + "over: none";
            }

            var parts = new StringBuilder();
            parts.Append("over budget: ");
            if (slow.Count > 0)
            {
                for (var i = 0; i < slow.Count; i++)
                {
                    if (i > 0)
                    {
                        parts.Append("; ");
                    }

                    var index = StageCostProfiler.StageOf(slow[i]);
                    var stats = profiler.Meter(index).Stats();
                    parts.Append(slow[i]).Append(" (avg ").Append(StageCostProfiler.Ms(stats.AverageMs))
                        .Append(", worst ").Append(StageCostProfiler.Ms(stats.WorstMs)).Append(")");
                }
            }
            else
            {
                parts.Append("whole mod");
            }

            return head + parts;
        }

        private static void BudgetLineReference()
        {
            var ok = true;
            var detail = string.Empty;

            Action<string, StageCostProfiler> compare = delegate(string label, StageCostProfiler profiler)
            {
                var expected = OldBudgetLine(profiler);
                var actual = profiler.BudgetLine();
                if (!string.Equals(expected, actual, StringComparison.Ordinal))
                {
                    ok = false;
                    detail += label + " expected '" + expected + "' got '" + actual + "'; ";
                }
            };

            var empty = new StageCostProfiler();
            compare("empty", empty);

            var pass = new StageCostProfiler();
            for (var i = 0; i < 100; i++)
            {
                for (var s = 0; s < StageCostProfiler.StageCount; s++)
                {
                    pass.Add(s, 0.05);
                }

                pass.AddTotal(0.2);
            }

            compare("pass", pass);

            var stageAvg = new StageCostProfiler();
            for (var i = 0; i < 100; i++)
            {
                stageAvg.Add(0, 0.05);
                stageAvg.Add(2, 0.7);
                stageAvg.AddTotal(0.1);
            }

            compare("stage avg over", stageAvg);

            var stageWorst = new StageCostProfiler();
            for (var i = 0; i < 100; i++)
            {
                stageWorst.Add(0, 0.05);
                stageWorst.Add(5, i == 42 ? 1.2 : 0.05);
                stageWorst.AddTotal(0.1);
            }

            compare("stage worst over", stageWorst);

            var totalOnly = new StageCostProfiler();
            for (var i = 0; i < 100; i++)
            {
                for (var s = 0; s < StageCostProfiler.StageCount; s++)
                {
                    totalOnly.Add(s, 0.05);
                }

                totalOnly.AddTotal(0.8);
            }

            compare("total only over", totalOnly);

            var many = new StageCostProfiler();
            for (var i = 0; i < 100; i++)
            {
                many.Add(0, i == 5 ? 1.4 : 0.1);
                many.Add(3, 0.75);
                many.Add(6, 0.2);
                many.AddTotal(0.3);
            }

            compare("many stages over", many);

            pass.Clear();
            compare("after clear", pass);

            Program.Check(ok,
                "the 1 s stage budget line matches the old stats/sort result in every case: empty, pass, stage avg over, stage worst over, total only over, many stages over and after clear" +
                (ok ? string.Empty : " (" + detail + ")"));
        }

        private static void NudgeFileReload()
        {
            var folder = Path.Combine(Path.GetTempPath(), "LiftoffLyrics-1616-nudge-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                var path = Path.Combine(folder, NudgeFile.FileName);
                var file = new NudgeFile(path);
                var initialMissing = file.UsedDefault && file.Get("Test Artist", "Song A", 60.0) == 0.0;
                var stableMissing = !file.ReloadIfChanged() && !file.ReloadIfChanged();

                file.Set("Test Artist", "Song B", 60.0, -0.25);
                var seeded = new NudgeFile(path);
                var bothSeeded = Math.Abs(seeded.Get("Test Artist", "Song B", 60.0) + 0.25) < 1e-9;

                // External edit with a new value and a new length.
                var keyA = OffsetKey.Recording("Test Artist", "Song A", 60.0);
                var header = "# Liftoff Lyrics - your timing shift per recording, in seconds.\n" +
                             NudgeFile.FormatMarker + "\n";
                File.WriteAllText(path, header + keyA + "\t0.75\n", new UTF8Encoding(false));
                File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddSeconds(2));
                var changedExternal = seeded.ReloadIfChanged();
                var externalValue = seeded.Get("Test Artist", "Song A", 60.0);
                var stableAfterExternal = !seeded.ReloadIfChanged();

                // Same length edit, new write time: the cached FileInfo must refresh.
                File.WriteAllText(path, header + keyA + "\t0.85\n", new UTF8Encoding(false));
                File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddSeconds(4));
                var sameLengthChanged = seeded.ReloadIfChanged();
                var sameLengthValue = seeded.Get("Test Artist", "Song A", 60.0);

                // Save through the store updates the signature, so no spurious reload follows.
                seeded.Set("Test Artist", "Song A", 60.0, 0.30);
                var stableAfterSave = !seeded.ReloadIfChanged() &&
                                      Math.Abs(seeded.Get("Test Artist", "Song A", 60.0) - 0.30) < 1e-9;

                // Delete the file while the game runs: defaults come back.
                File.Delete(path);
                var deleteSeen = seeded.ReloadIfChanged();
                var afterDelete = seeded.UsedDefault && seeded.Get("Test Artist", "Song A", 60.0) == 0.0;

                // Recreate the file: values come back without a restart.
                File.WriteAllText(path, header + keyA + "\t0.60\n", new UTF8Encoding(false));
                File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddSeconds(6));
                var recreateSeen = seeded.ReloadIfChanged();
                var afterRecreate = Math.Abs(seeded.Get("Test Artist", "Song A", 60.0) - 0.60) < 1e-9;

                // Corrupt file: no throw, defaults in use.
                File.WriteAllText(path, "broken line without a tab\n", new UTF8Encoding(false));
                File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddSeconds(8));
                var corruptSeen = seeded.ReloadIfChanged();
                var afterCorrupt = seeded.UsedDefault && seeded.Get("Test Artist", "Song A", 60.0) == 0.0;

                Program.Check(initialMissing && stableMissing && bothSeeded && changedExternal &&
                              Math.Abs(externalValue - 0.75) < 1e-9 && stableAfterExternal &&
                              sameLengthChanged && Math.Abs(sameLengthValue - 0.85) < 1e-9 &&
                              stableAfterSave && deleteSeen && afterDelete && recreateSeen &&
                              afterRecreate && corruptSeen && afterCorrupt,
                    "LyricOffsets.txt edit while running: cached FileInfo sees a new value, a same-length edit with a new write time, a save by the app, a delete, a recreate and a corrupt file; values update or fall back to 0.0 s with no restart (external " +
                    externalValue.ToString("0.00", CultureInfo.InvariantCulture) + ", sameLength " +
                    sameLengthValue.ToString("0.00", CultureInfo.InvariantCulture) + ")");
            }
            finally
            {
                try
                {
                    Directory.Delete(folder, true);
                }
                catch (Exception)
                {
                }
            }
        }

        private static void ConductorOffsetsScenario()
        {
            const string wordLrc =
                "[00:01.00]<00:01.00>one <00:01.40>two <00:01.80>three <00:02.20>four\n" +
                "[00:05.00]<00:05.00>five <00:05.40>six <00:05.80>seven <00:06.20>eight\n" +
                "[00:09.00]<00:09.00>nine <00:09.40>ten <00:09.80>eleven <00:10.20>twelve\n" +
                "[00:13.00]<00:13.00>a1 <00:13.40>a2 <00:13.80>a3 <00:14.20>a4\n" +
                "[00:17.00]<00:17.00>b1 <00:17.40>b2 <00:17.80>b3 <00:18.20>b4\n" +
                "[00:21.00]<00:21.00>c1 <00:21.40>c2 <00:21.80>c3 <00:22.20>c4\n" +
                "[00:25.00]<00:25.00>d1 <00:25.40>d2 <00:25.80>d3 <00:26.20>d4\n" +
                "[00:29.00]<00:29.00>e1 <00:29.40>e2 <00:29.80>e3 <00:30.20>e4\n" +
                "[00:33.00]<00:33.00>f1 <00:33.40>f2 <00:33.80>f3 <00:34.20>f4\n" +
                "[00:37.00]<00:37.00>g1 <00:37.40>g2 <00:37.80>g3 <00:38.20>g4\n" +
                "[00:41.00]<00:41.00>h1 <00:41.40>h2 <00:41.80>h3 <00:42.20>h4\n" +
                "[00:45.00]<00:45.00>i1 <00:45.40>i2 <00:45.80>i3 <00:46.20>i4\n";
            var trackA = LyricFormat.Parse(wordLrc, "song-a.lrc", 3.0).Finish();
            var trackB = LyricFormat.Parse(wordLrc, "song-b.lrc", 3.0).Finish();
            var rules = CueRules.Defaults();

            var folder = Path.Combine(Path.GetTempPath(), "LiftoffLyrics-1616-flow-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                var nudgePath = Path.Combine(folder, NudgeFile.FileName);
                var seed = new NudgeFile(nudgePath);
                seed.Set("Test Artist", "Song A", 60.0, 0.40);
                seed.Set("Test Artist", "Song B", 60.0, -0.25);
                var nudges = new NudgeFile(nudgePath);
                nudges.ReloadIfChanged();

                var flow = new LyricConductor
                {
                    LookaheadLines = 1,
                    LeadSeconds = 0.05,
                    CueRules = PieceRules.Cues(),
                    SeekThreshold = 2.0,
                    Nudges = nudges,
                    FindLyrics = (artist, title) =>
                        string.Equals(title, "Song B", StringComparison.OrdinalIgnoreCase) ? trackB : trackA
                };

                // Start Song A at 10 s: saved offset 0.40 applies.
                var e1 = flow.Poll(Snap("Song A", 10.0, 1.0, 60.0, MediaPlaybackState.Playing, true), 1.0, 1.0, 0.4);
                var startOk = e1 == ConductorEvent.SongChanged && flow.HasSong && flow.Track == trackA &&
                              Math.Abs(flow.Clock.Offset - 0.40) < 1e-9 &&
                              Math.Abs(flow.Clock.Time - 9.60) < 0.01;
                var cacheA1 = VerifyCachedOffsets(trackA, 1, rules);

                // Seek forward to 30 s: offset stays, cached offsets still match the old scan.
                var e2 = flow.Poll(Snap("Song A", 30.0, 2.0, 60.0, MediaPlaybackState.Playing, true), 2.0, 2.0, 0.4);
                var seekForward = e2 == ConductorEvent.Seek && Math.Abs(flow.Clock.Offset - 0.40) < 1e-9 &&
                                  Math.Abs(flow.Clock.Time - 29.60) < 0.01 && flow.HasSong;
                var cacheA2 = VerifyCachedOffsets(trackA, 6, rules);

                // Seek back to 4 s: offset stays.
                var e3 = flow.Poll(Snap("Song A", 4.0, 3.0, 60.0, MediaPlaybackState.Playing, true), 3.0, 3.0, 0.4);
                var seekBack = e3 == ConductorEvent.Seek && Math.Abs(flow.Clock.Offset - 0.40) < 1e-9 &&
                               Math.Abs(flow.Clock.Time - 3.60) < 0.01;

                // Pause at the same place: words hold, offset stays.
                var e4 = flow.Poll(Snap("Song A", 4.0, 4.0, 60.0, MediaPlaybackState.Paused, false), 4.0, 4.0, 0.4);
                var heldTime = flow.Clock.Time;
                var e5 = flow.Poll(Snap("Song A", 4.0, 5.0, 60.0, MediaPlaybackState.Paused, false), 5.0, 5.0, 0.4);
                var pauseOk = e4 == ConductorEvent.Pause && e5 == ConductorEvent.None && flow.Paused &&
                              Math.Abs(flow.Clock.Offset - 0.40) < 1e-9 &&
                              Math.Abs(flow.Clock.Time - 3.60) < 0.01 && Math.Abs(heldTime - 3.60) < 0.01;

                // Resume: offset stays.
                var e6 = flow.Poll(Snap("Song A", 4.0, 6.0, 60.0, MediaPlaybackState.Playing, true), 6.0, 6.0, 0.4);
                var resumeOk = e6 == ConductorEvent.Resume && !flow.Paused &&
                               Math.Abs(flow.Clock.Offset - 0.40) < 1e-9 &&
                               Math.Abs(flow.Clock.Time - 3.60) < 0.01;

                // Stop mid-song: the song ends and no offset or queue survives.
                var e7 = flow.Poll(Snap("Song A", 4.5, 7.0, 60.0, MediaPlaybackState.Stopped, false), 7.0, 7.0, 0.4);
                var stopOk = e7 == ConductorEvent.Ended && !flow.HasSong && flow.Track == null &&
                             flow.LineIndex == -1 && flow.Queue.Remaining == 0 &&
                             Math.Abs(flow.Clock.Offset) < 1e-9;

                // Restart the same song from 0: the saved offset comes back and cached offsets match.
                var e8 = flow.Poll(Snap("Song A", 8.0, 8.0, 60.0, MediaPlaybackState.Playing, true), 8.0, 8.0, 0.4);
                var restartOk = e8 == ConductorEvent.SongChanged && flow.HasSong && flow.Track == trackA &&
                                Math.Abs(flow.Clock.Offset - 0.40) < 1e-9 &&
                                Math.Abs(flow.Clock.Time - 7.60) < 0.01;
                var cacheA3 = VerifyCachedOffsets(trackA, 1, rules);

                // A different song has its own saved offset.
                var e9 = flow.Poll(Snap("Song B", 8.0, 9.0, 60.0, MediaPlaybackState.Playing, true), 9.0, 9.0, 0.4);
                var otherSongOk = e9 == ConductorEvent.SongChanged && flow.Track == trackB &&
                                  Math.Abs(flow.Clock.Offset + 0.25) < 1e-9 &&
                                  Math.Abs(flow.Clock.Time - 8.25) < 0.01;
                var cacheB = VerifyCachedOffsets(trackB, 1, rules);

                // Back to Song A: its own offset is back.
                var e10 = flow.Poll(Snap("Song A", 8.0, 10.0, 60.0, MediaPlaybackState.Playing, true), 10.0, 10.0, 0.4);
                var backOk = e10 == ConductorEvent.SongChanged && flow.Track == trackA &&
                             Math.Abs(flow.Clock.Offset - 0.40) < 1e-9;

                // Edit LyricOffsets.txt while the game runs: the reload picks up 0.75 s and the
                // same apply step as the runtime moves the words by the difference.
                var editor = new NudgeFile(nudgePath);
                editor.Set("Test Artist", "Song A", 60.0, 0.75);
                var reloadSeen = nudges.ReloadIfChanged();
                var noSecondReload = !nudges.ReloadIfChanged();
                var savedNow = RecordingOffsets.Get(nudges, "Test Artist", "Song A", 60.0);
                var applied = flow.Clock.AppliedShift;
                if (Math.Abs(savedNow - applied) >= 0.005)
                {
                    flow.Clock.Nudge(savedNow - applied);
                }

                var liveEditOk = reloadSeen && noSecondReload &&
                                 Math.Abs(savedNow - 0.75) < 1e-9 &&
                                 Math.Abs(flow.Clock.Offset - 0.75) < 1e-9 &&
                                 Math.Abs(flow.Clock.Time - 7.25) < 0.01;

                // Seek after the edit keeps the new offset.
                var e11 = flow.Poll(Snap("Song A", 40.0, 11.0, 60.0, MediaPlaybackState.Playing, true), 11.0, 11.0, 0.4);
                var seekAfterEdit = e11 == ConductorEvent.Seek &&
                                    Math.Abs(flow.Clock.Offset - 0.75) < 1e-9 &&
                                    Math.Abs(flow.Clock.Time - 39.25) < 0.01;

                // Stop and restart again: the new value from the file is used.
                flow.Poll(Snap("Song A", 40.5, 12.0, 60.0, MediaPlaybackState.Stopped, false), 12.0, 12.0, 0.4);
                var e12 = flow.Poll(Snap("Song A", 8.0, 13.0, 60.0, MediaPlaybackState.Playing, true), 13.0, 13.0, 0.4);
                var restartAfterEdit = e12 == ConductorEvent.SongChanged &&
                                       Math.Abs(flow.Clock.Offset - 0.75) < 1e-9 &&
                                       Math.Abs(flow.Clock.Time - 7.25) < 0.01;
                var cacheA4 = VerifyCachedOffsets(trackA, 6, rules);

                Program.Check(startOk && seekForward && seekBack && pauseOk && resumeOk && stopOk &&
                              restartOk && otherSongOk && backOk && liveEditOk && seekAfterEdit &&
                              restartAfterEdit,
                    "conductor offsets: saved offset applies at start, stays through seek, pause, resume and stop/restart, a different song keeps its own offset, and an edit to LyricOffsets.txt while running updates the current song and the next restart (start " +
                    startOk + ", seekF " + seekForward + ", seekB " + seekBack + ", pause " + pauseOk +
                    ", resume " + resumeOk + ", stop " + stopOk + ", restart " + restartOk +
                    ", other " + otherSongOk + ", back " + backOk + ", liveEdit " + liveEditOk +
                    ", seekAfterEdit " + seekAfterEdit + ", restartAfterEdit " + restartAfterEdit + ")");
                Program.Check(cacheA1 && cacheA2 && cacheA3 && cacheB && cacheA4,
                    "cached phrase character offsets match the old per-call scan on the lines in use after start, seek, restart and the different song; word count and positions never change (" +
                    cacheA1 + "/" + cacheA2 + "/" + cacheA3 + "/" + cacheB + "/" + cacheA4 + ")");
            }
            finally
            {
                try
                {
                    Directory.Delete(folder, true);
                }
                catch (Exception)
                {
                }
            }
        }

        private static NowPlayingSnapshot Snap(string title, double position, double unix, double duration,
            MediaPlaybackState state, bool playing)
        {
            return new NowPlayingSnapshot
            {
                Artist = "Test Artist",
                Title = title,
                Source = "Test Player",
                SourceLabel = "Test Player",
                Position = position,
                Duration = duration,
                Playing = playing,
                PlaybackState = state,
                HasPosition = true,
                UpdatedUnix = unix
            };
        }

        // ------------------------------------------------------------------ AI cache names

        private static void AiCacheExtra()
        {
            Program.Section("1.161.16 AI marks cache: emoji in the middle, composed unicode, same cleaned stem, missing and bad cache");

            var oldAppData = Environment.GetEnvironmentVariable("APPDATA");
            var oldPost = EmphasisAi.Post;
            var temp = Path.Combine(Path.GetTempPath(), "LiftoffLyrics-1616-ai-" + Guid.NewGuid().ToString("N"));
            var appData = Path.Combine(temp, "appdata");
            var keyFolder = Path.Combine(appData, "LiftoffLyrics");
            Directory.CreateDirectory(keyFolder);
            File.WriteAllText(Path.Combine(keyFolder, "groq.key"), FakeKey + "\n");
            Environment.SetEnvironmentVariable("APPDATA", appData);
            var calls = 0;
            EmphasisAi.Post = delegate(string url, string key, string body, out string response, out string error)
            {
                calls++;
                response = Reply(MarksContent);
                error = string.Empty;
                return true;
            };

            try
            {
                // 1. Emoji in the middle of the file name.
                var midPath = NewLyric(temp, "mid", "Artist - Mid \U0001F600 Song.lrc");
                var midJson = EmphasisExport.JsonPathFor(midPath);
                var plainNear = EmphasisExport.JsonPathFor(Path.Combine(temp, "mid", "Artist - Mid  Song.lrc"));
                string msg;
                var midFirst = EmphasisAi.MakeMarksFromFile(midPath, out msg);
                var midSecond = EmphasisAi.MakeMarksFromFile(midPath, out msg);
                var midThird = EmphasisAi.MakeMarksFromFile(midPath, out msg);
                var midCalls = calls;
                var midLoad = LoadTrack(SampleLrc, midPath);
                var midRead = EmphasisFile.LoadForTrack(midLoad, midPath);
                var midOk = midFirst && midSecond && midThird && midCalls == 1 &&
                            msg.IndexOf("already saved", StringComparison.Ordinal) >= 0 &&
                            File.Exists(midJson) && midJson.IndexOf('\uFFFD') < 0 &&
                            !SamePath(midJson, plainNear) &&
                            midRead.Found && midRead.Valid &&
                            midLoad.Emphasis != null && midLoad.Emphasis.Source == "file" &&
                            midLoad.Emphasis.At(0, 1).Fx == EmphasisFx.Strong &&
                            EmphasisFile.TotalWords(midLoad) == EmphasisFile.TotalWords(
                                LyricFormat.Parse(SampleLrc, midPath, 3.0).Finish());

                // 2. Composed unicode: NFC and NFD names are different files with different caches.
                var nfcPath = NewLyric(temp, "nfc", "Artist - Caf\u00E9 Song.lrc");
                var nfdPath = NewLyric(temp, "nfd", "Artist - Cafe\u0301 Song.lrc");
                var nfcJson = EmphasisExport.JsonPathFor(nfcPath);
                var nfdJson = EmphasisExport.JsonPathFor(nfdPath);
                var nfcExpectedName = "Artist - Caf\u00E9 Song.emph.json";
                string nfcMsg;
                string nfdMsg;
                var nfcFirst = EmphasisAi.MakeMarksFromFile(nfcPath, out nfcMsg);
                var nfcSecond = EmphasisAi.MakeMarksFromFile(nfcPath, out nfcMsg);
                var callsAfterNfc = calls;
                var nfdFirst = EmphasisAi.MakeMarksFromFile(nfdPath, out nfdMsg);
                var nfdSecond = EmphasisAi.MakeMarksFromFile(nfdPath, out nfdMsg);
                var callsAfterNfd = calls;
                var nfcLoad = LoadTrack(SampleLrc, nfcPath);
                var nfdLoad = LoadTrack(SampleLrc, nfdPath);
                var nfcRead = EmphasisFile.LoadForTrack(nfcLoad, nfcPath);
                var nfdRead = EmphasisFile.LoadForTrack(nfdLoad, nfdPath);
                var unicodeOk = nfcFirst && nfcSecond && callsAfterNfc == midCalls + 1 &&
                                nfdFirst && nfdSecond && callsAfterNfd == callsAfterNfc + 1 &&
                                !SamePath(nfcJson, nfdJson) &&
                                Path.GetFileName(nfcJson) == nfcExpectedName &&
                                nfcRead.Found && nfcRead.Valid && nfdRead.Found && nfdRead.Valid &&
                                nfcLoad.Emphasis.Source == "file" && nfdLoad.Emphasis.Source == "file";

                // 3. Two different names whose cleaned stem is the same must not share a cache.
                // Surrogate pairs are dropped by the stem cleaner on every OS, and unlike ? and *
                // they are valid in a Windows file name, so the files can be created here.
                var qPath = NewLyric(temp, "same", "Artist - Song A\uD83D\uDE00.lrc");
                var starPath = NewLyric(temp, "same", "Artist - Song A\uD83D\uDE01.lrc");
                var qJson = EmphasisExport.JsonPathFor(qPath);
                var starJson = EmphasisExport.JsonPathFor(starPath);
                string qMsg;
                string starMsg;
                var qFirst = EmphasisAi.MakeMarksFromFile(qPath, out qMsg);
                var qSecond = EmphasisAi.MakeMarksFromFile(qPath, out qMsg);
                var callsAfterQ = calls;
                // Before its own first press, the second song must not be treated as cached.
                var starBeforeLoad = LoadTrack(SampleLrc, starPath);
                var starBeforeRead = EmphasisFile.LoadForTrack(starBeforeLoad, starPath);
                var starBeforeRules = !starBeforeRead.Found && starBeforeLoad.Emphasis != null &&
                                      starBeforeLoad.Emphasis.Source == "rules";
                var starFirst = EmphasisAi.MakeMarksFromFile(starPath, out starMsg);
                var starSecond = EmphasisAi.MakeMarksFromFile(starPath, out starMsg);
                var callsAfterStar = calls;
                var qLoad = LoadTrack(SampleLrc, qPath);
                var starLoad = LoadTrack(SampleLrc, starPath);
                var qRead = EmphasisFile.LoadForTrack(qLoad, qPath);
                var starRead = EmphasisFile.LoadForTrack(starLoad, starPath);
                var sameStemOk = qFirst && qSecond && callsAfterQ == callsAfterNfd + 1 &&
                                 starBeforeRules && starFirst && starSecond &&
                                 callsAfterStar == callsAfterQ + 1 &&
                                 !SamePath(qJson, starJson) &&
                                 File.Exists(qJson) && File.Exists(starJson) &&
                                 qRead.Found && qRead.Valid && starRead.Found && starRead.Valid &&
                                 qRead.Entries.Count == 1 && starRead.Entries.Count == 1;

                // A name with a trailing space cleans to the same stem as the plain name; the
                // hash suffix must keep the cache paths apart.
                var plainPath = NewLyric(temp, "trim", "Artist - Song B.lrc");
                var spacePath = NewLyric(temp, "trim", "Artist - Song B .lrc");
                var trimOk = !SamePath(EmphasisExport.JsonPathFor(plainPath), EmphasisExport.JsonPathFor(spacePath));

                Program.Check(midOk,
                    "AI cache: an emoji in the middle of the file name saves once, later presses make no new Groq call, the saved file loads and the cleaned path does not collide with the emoji-free name (calls " +
                    midCalls + ")");
                Program.Check(unicodeOk,
                    "AI cache: composed NFC and decomposed NFD names keep separate cache files, each saves with one Groq call and each later press makes no new call (calls " +
                    callsAfterNfc + " then " + callsAfterNfd + ")");
                Program.Check(sameStemOk && trimOk,
                    "AI cache: two song names that clean to the same stem keep separate cache files, the second song is not treated as cached before its own press, and each press calls Groq once (calls " +
                    callsAfterQ + " then " + callsAfterStar + ")");

                // 4. Missing cache: the song uses plain rule-based emphasis and all words stay.
                var missingPath = NewLyric(temp, "missing", "Artist - Missing Cache.lrc");
                var beforeCalls = calls;
                var missingBefore = LoadTrack(SampleLrc, missingPath);
                var missingBeforeRead = EmphasisFile.LoadForTrack(missingBefore, missingPath);
                var missingWords = EmphasisFile.TotalWords(missingBefore);
                var plainWords = EmphasisFile.TotalWords(LyricFormat.Parse(SampleLrc, missingPath, 3.0).Finish());
                var missingPlain = !missingBeforeRead.Found && !missingBeforeRead.Valid &&
                                   missingBefore.Emphasis != null && missingBefore.Emphasis.Source == "rules" &&
                                   !File.Exists(EmphasisExport.JsonPathFor(missingPath)) &&
                                   missingWords == plainWords && missingWords > 0;
                string missingMsg;
                var missingFirst = EmphasisAi.MakeMarksFromFile(missingPath, out missingMsg);
                var missingSecond = EmphasisAi.MakeMarksFromFile(missingPath, out missingMsg);
                var missingOk = missingPlain && missingFirst && missingSecond && calls == beforeCalls + 1 &&
                                missingMsg.IndexOf("already saved", StringComparison.Ordinal) >= 0;

                // 5. Bad cache file: the song falls back to plain rule-based emphasis with all
                // words in place, and a press replaces the bad file with a good one.
                var badPath = NewLyric(temp, "bad", "Artist - Bad Cache.lrc");
                var badJson = EmphasisExport.JsonPathFor(badPath);
                File.WriteAllText(badJson, "{ this is not json", new UTF8Encoding(false));
                var badBefore = LoadTrack(SampleLrc, badPath);
                var badBeforeRead = EmphasisFile.LoadForTrack(badBefore, badPath);
                var badWords = EmphasisFile.TotalWords(badBefore);
                var badPlain = badBeforeRead.Found && !badBeforeRead.Valid &&
                               badBeforeRead.Message.IndexOf("rule-based", StringComparison.OrdinalIgnoreCase) >= 0 &&
                               badBefore.Emphasis != null && badBefore.Emphasis.Source == "rules" &&
                               badWords == plainWords && badWords > 0;
                var beforeBadCalls = calls;
                string badMsg;
                var badFirst = EmphasisAi.MakeMarksFromFile(badPath, out badMsg);
                var badSecond = EmphasisAi.MakeMarksFromFile(badPath, out badMsg);
                var badAfter = LoadTrack(SampleLrc, badPath);
                var badAfterRead = EmphasisFile.LoadForTrack(badAfter, badPath);
                var badOk = badPlain && badFirst && badSecond && calls == beforeBadCalls + 1 &&
                            badAfterRead.Found && badAfterRead.Valid &&
                            badAfter.Emphasis != null && badAfter.Emphasis.Source == "file" &&
                            badAfter.Emphasis.At(0, 1).Fx == EmphasisFx.Strong;

                // A cache-shaped file with no effects (or a rule-based source) is not an AI cache.
                var emptyPath = NewLyric(temp, "emptycache", "Artist - Empty Cache.lrc");
                var emptyJson = EmphasisExport.JsonPathFor(emptyPath);
                File.WriteAllText(emptyJson,
                    "{\"version\":1,\"source\":\"ai\",\"model\":\"x\",\"song\":\"s\",\"artist\":\"a\",\"title\":\"t\",\"effects\":[]}",
                    new UTF8Encoding(false));
                var emptyBefore = LoadTrack(SampleLrc, emptyPath);
                var emptyRead = EmphasisFile.LoadForTrack(emptyBefore, emptyPath);
                var emptyPlain = emptyBefore.Emphasis != null && emptyBefore.Emphasis.Source == "rules";
                var beforeEmptyCalls = calls;
                string emptyMsg;
                var emptyFirst = EmphasisAi.MakeMarksFromFile(emptyPath, out emptyMsg);
                var emptySecond = EmphasisAi.MakeMarksFromFile(emptyPath, out emptyMsg);
                var emptyOk = emptyRead.Found && !emptyRead.Valid && emptyPlain && emptyFirst &&
                              emptySecond && calls == beforeEmptyCalls + 1;

                Program.Check(missingOk,
                    "AI cache missing: a song with no saved file shows the plain rule-based lyric with all words in place, and the first press calls Groq once and the second press makes no new call");
                Program.Check(badOk && emptyOk,
                    "AI cache bad: a corrupt file or an empty AI effects list falls back to the plain rule-based lyric with no throw and all words in place, and a press replaces it with valid AI marks (calls " +
                    beforeBadCalls + " then " + beforeEmptyCalls + ")");
            }
            finally
            {
                EmphasisAi.Post = oldPost;
                Environment.SetEnvironmentVariable("APPDATA", oldAppData);
                try
                {
                    if (Directory.Exists(temp))
                    {
                        Directory.Delete(temp, true);
                    }
                }
                catch (Exception)
                {
                }
            }
        }

        private static bool SamePath(string a, string b)
        {
            return string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.Ordinal);
        }

        private static string Reply(string content)
        {
            var sb = new StringBuilder();
            sb.Append("{\"choices\":[{\"message\":{\"content\":");
            SimpleJson.AppendString(sb, content);
            sb.Append("}}]}");
            return sb.ToString();
        }

        private static string NewLyric(string root, string folder, string fileName)
        {
            var dir = Path.Combine(root, folder);
            Directory.CreateDirectory(dir);
            var path = Path.Combine(dir, fileName);
            File.WriteAllText(path, SampleLrc, new UTF8Encoding(false));
            return path;
        }

        private static LyricTrack LoadTrack(string text, string path)
        {
            return LyricFormat.Parse(text, path, 3.0).Finish();
        }

        // ------------------------------------------------------------------ MediaWatcher single instance

        private static void MediaWatcherSingleInstance()
        {
            Program.Section("1.161.16 MediaWatcher: two copies, abandoned lock after a crash, stale temp file");

            var scriptPath = Path.Combine("src", "LiftoffLyrics", "MediaWatcher.ps1");
            var script = File.Exists(scriptPath) ? File.ReadAllText(scriptPath) : string.Empty;
            var pwsh = FindPwsh();
            if (string.IsNullOrEmpty(pwsh))
            {
                Program.Skip("1.161.16 MediaWatcher process checks (pwsh not found)");
                return;
            }

            var folder = Path.Combine(Path.GetTempPath(), "LiftoffLyrics-1616-watch-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                var outFile = Path.Combine(folder, "nowplaying.txt");
                var mutexName = WatcherMutexName(outFile);

                // 1. Two copies started together: exactly one gets the lock. On this host the
                // winner then stops at the Windows-only media read; on Windows it stays alive.
                var a = StartPwsh(pwsh, scriptPath, outFile, 1);
                var b = StartPwsh(pwsh, scriptPath, outFile, 1);
                var aDone = a.WaitForExit(2500);
                var bDone = b.WaitForExit(2500);
                var oneAlive = !aDone || !bDone;
                var firstExit = aDone ? a.ExitCode : -1;
                var secondExit = bDone ? b.ExitCode : -1;
                var firstErr = ReadRest(a);
                var secondErr = ReadRest(b);
                var zeroCount = (aDone && firstExit == 0 ? 1 : 0) + (bDone && secondExit == 0 ? 1 : 0);
                var nonZeroCount = (aDone && firstExit != 0 ? 1 : 0) + (bDone && secondExit != 0 ? 1 : 0);
                var winrtStop = (firstErr + " " + secondErr).IndexOf("WindowsRuntime", StringComparison.Ordinal) >= 0 ||
                                (firstErr + " " + secondErr).IndexOf("Add-Type", StringComparison.Ordinal) >= 0;
                var bothOk = oneAlive
                    ? zeroCount == 1
                    : zeroCount == 1 && nonZeroCount == 1 && winrtStop;
                if (!aDone)
                {
                    SafeKill(a);
                }

                if (!bDone)
                {
                    SafeKill(b);
                }

                a.Dispose();
                b.Dispose();

                Program.Check(bothOk,
                    "MediaWatcher two copies started together: one copy takes the lock and the other exits at once with code 0, so two watchers never write the same file (alive beyond start=" +
                    oneAlive + ", zero exits " + zeroCount + ", other exit " + nonZeroCount + ")");

                // 2. A copy is running (a helper holds the same named mutex), a second copy
                // exits, then the running copy is killed hard like a crash. The next copy must
                // take over the abandoned mutex and proceed, with no temp file left behind.
                var holderScript = Path.Combine(folder, "holder.ps1");
                File.WriteAllText(holderScript,
                    "param([string]$Name)\n" +
                    "$m = [System.Threading.Mutex]::new($false, $Name)\n" +
                    "$ok = $m.WaitOne(0)\n" +
                    "if ($ok) { [Console]::Out.WriteLine('LOCKED'); [Console]::Out.Flush(); Start-Sleep -Seconds 60; try { $m.ReleaseMutex() } catch { } }\n" +
                    "else { [Console]::Out.WriteLine('BUSY'); }\n" +
                    "$m.Dispose()\n",
                    new UTF8Encoding(false));
                var holder = StartHolder(pwsh, holderScript, mutexName);
                var locked = holder.WaitForOutput("LOCKED", 4000);
                var secondCopy = StartPwsh(pwsh, scriptPath, outFile, 1);
                var secondCopyDone = secondCopy.WaitForExit(4000);
                var secondCopyExit = secondCopyDone ? secondCopy.ExitCode : -1;
                var secondCopyErr = ReadRest(secondCopy);
                if (!secondCopyDone)
                {
                    SafeKill(secondCopy);
                }

                secondCopy.Dispose();

                // Crash the holder: abandon the mutex without releasing it.
                try
                {
                    holder.Process.Kill();
                    holder.Process.WaitForExit(2000);
                }
                catch (Exception)
                {
                }

                holder.Dispose();

                var afterCrash = StartPwsh(pwsh, scriptPath, outFile, 1);
                var tookOver = afterCrash.WaitForExit(2500);
                var afterCrashExit = tookOver ? afterCrash.ExitCode : -1;
                var afterCrashErr = ReadRest(afterCrash);
                var afterCrashAlive = !tookOver;
                if (!tookOver)
                {
                    SafeKill(afterCrash);
                }

                afterCrash.Dispose();

                var tookOverOk = tookOver
                    ? afterCrashExit != 0 &&
                      (afterCrashErr.IndexOf("WindowsRuntime", StringComparison.Ordinal) >= 0 ||
                       afterCrashErr.IndexOf("Add-Type", StringComparison.Ordinal) >= 0)
                    : true;
                Program.Check(locked && secondCopyDone && secondCopyExit == 0 &&
                              secondCopyErr.Trim().Length == 0 && tookOverOk,
                    "MediaWatcher crash and fast restart: with a copy running the second exits 0 and writes nothing; after the running copy is killed hard the next copy takes over the abandoned lock and proceeds (holder locked=" +
                    locked + ", second exit " + secondCopyExit + ", after crash " +
                    (afterCrashAlive ? "running (Windows)" : afterCrashExit.ToString(CultureInfo.InvariantCulture)) + ")");

                // 3. Stale temp file left by a crash and the real Write-NowPlaying helper:
                // the stale file is overwritten and swapped in, and no .tmp remains after the write.
                var helperOut = Path.Combine(folder, "helper-nowplaying.txt");
                var tempPath = helperOut + ".tmp";
                File.WriteAllText(tempPath, "stale partial write from a crash", new UTF8Encoding(false));
                File.WriteAllText(helperOut, "# liftofflyrics-watcher=old\ntitle=Old Song\n", new UTF8Encoding(false));
                var harness = Path.Combine(folder, "write-harness.ps1");
                File.WriteAllText(harness,
                    "param([string]$ScriptPath, [string]$OutFile)\n" +
                    "$tokens = $null; $errors = $null\n" +
                    "$ast = [System.Management.Automation.Language.Parser]::ParseFile($ScriptPath, [ref]$tokens, [ref]$errors)\n" +
                    "$names = @('Get-SourceLabel', 'Limit-Field', 'Write-NowPlaying')\n" +
                    "foreach ($n in $names) {\n" +
                    "  $f = $ast.FindAll({ param($node) $node -is [System.Management.Automation.Language.FunctionDefinitionAst] -and $node.Name -eq $n }, $true) | Select-Object -First 1\n" +
                    "  if ($null -eq $f) { [Console]::Error.WriteLine('missing ' + $n); exit 2 }\n" +
                    "  Invoke-Expression $f.Extent.Text\n" +
                    "}\n" +
                    "$text = [System.IO.File]::ReadAllText($ScriptPath)\n" +
                    "$m = [regex]::Match($text, '\\$WatcherVersion\\s*=\\s*\"([^\"]+)\"')\n" +
                    "if (-not $m.Success) { [Console]::Error.WriteLine('missing watcher version'); exit 3 }\n" +
                    "Set-Variable -Name WatcherVersion -Value $m.Groups[1].Value -Scope Script\n" +
                    "Set-Variable -Name OutFile -Value ([System.IO.Path]::GetFullPath($OutFile)) -Scope Script\n" +
                    "Write-NowPlaying 'Fresh Song' 'Fresh Artist' 'Fresh Album' 'Spotify' 12.5 200.0 1.0 $true $true 'playing'\n" +
                    "Write-NowPlaying 'Fresh Song' 'Fresh Artist' 'Fresh Album' 'Spotify' 13.0 200.0 1.0 $false $true 'paused'\n",
                    new UTF8Encoding(false));
                var harnessText = File.ReadAllText(harness);
                var harnessErr = string.Empty;
                var harnessExit = -1;
                var harnessInfo = new ProcessStartInfo
                {
                    FileName = pwsh,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true
                };
                harnessInfo.ArgumentList.Add("-NoProfile");
                harnessInfo.ArgumentList.Add("-NonInteractive");
                harnessInfo.ArgumentList.Add("-File");
                harnessInfo.ArgumentList.Add(harness);
                harnessInfo.ArgumentList.Add("-ScriptPath");
                harnessInfo.ArgumentList.Add(Path.GetFullPath(scriptPath));
                harnessInfo.ArgumentList.Add("-OutFile");
                harnessInfo.ArgumentList.Add(helperOut);
                using (var process = Process.Start(harnessInfo))
                {
                    if (process != null)
                    {
                        harnessErr = process.StandardError.ReadToEnd();
                        process.StandardOutput.ReadToEnd();
                        process.WaitForExit(6000);
                        harnessExit = process.HasExited ? process.ExitCode : -1;
                        if (!process.HasExited)
                        {
                            SafeKill(process);
                        }
                    }
                }

                var written = File.Exists(helperOut) ? File.ReadAllText(helperOut) : string.Empty;
                var versionMatch = System.Text.RegularExpressions.Regex.Match(script, "\\$WatcherVersion\\s*=\\s*\"([^\"]+)\"");
                var versionText = versionMatch.Success ? versionMatch.Groups[1].Value : "?";
                var staleOk = tempPath.Length > 0 && !File.Exists(tempPath) &&
                              written.StartsWith("# liftofflyrics-watcher=" + versionText, StringComparison.Ordinal) &&
                              written.IndexOf("title=Fresh Song", StringComparison.Ordinal) >= 0 &&
                              written.IndexOf("state=paused", StringComparison.Ordinal) >= 0 &&
                              written.IndexOf("playing=0", StringComparison.Ordinal) >= 0 &&
                              written.IndexOf("Old Song", StringComparison.Ordinal) < 0;
                var cleanupStatic = script.IndexOf("Directory]::Exists($outDir)", StringComparison.Ordinal) >= 0 &&
                                    script.IndexOf("$OutFile.tmp", StringComparison.Ordinal) >= 0 &&
                                    script.IndexOf("[System.IO.File]::Delete($temp)", StringComparison.Ordinal) >= 0;
                Program.Check(harnessExit == 0 && staleOk && cleanupStatic,
                    "MediaWatcher stale temp file: the real write helper overwrites a crash-left .tmp, swaps it in with the watcher marker and fresh state, leaves no .tmp behind, and the script cleanup deletes any temp file and releases the lock on exit (exit " +
                    harnessExit + ", text '" + ControlAppText.OneLine(harnessErr, 120) + "')");
            }
            finally
            {
                try
                {
                    Directory.Delete(folder, true);
                }
                catch (Exception)
                {
                }
            }
        }

        private sealed class Holder : IDisposable
        {
            public Process Process;
            public string Output = string.Empty;
            public Thread _reader;

            public bool WaitForOutput(string text, int timeoutMs)
            {
                var until = DateTime.UtcNow.AddMilliseconds(timeoutMs);
                while (DateTime.UtcNow < until)
                {
                    if (Output.IndexOf(text, StringComparison.Ordinal) >= 0)
                    {
                        return true;
                    }

                    try
                    {
                        if (Process != null && Process.HasExited)
                        {
                            break;
                        }
                    }
                    catch (Exception)
                    {
                    }

                    Thread.Sleep(50);
                }

                return Output.IndexOf(text, StringComparison.Ordinal) >= 0;
            }

            public void Dispose()
            {
                try
                {
                    if (_reader != null && _reader.IsAlive)
                    {
                        _reader.Join(500);
                    }
                }
                catch (Exception)
                {
                }

                try
                {
                    if (Process != null)
                    {
                        Process.Dispose();
                    }
                }
                catch (Exception)
                {
                }
            }
        }

        private static Holder StartHolder(string pwsh, string scriptPath, string mutexName)
        {
            var holder = new Holder();
            try
            {
                var info = new ProcessStartInfo
                {
                    FileName = pwsh,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true
                };
                info.ArgumentList.Add("-NoProfile");
                info.ArgumentList.Add("-NonInteractive");
                info.ArgumentList.Add("-File");
                info.ArgumentList.Add(scriptPath);
                info.ArgumentList.Add("-Name");
                info.ArgumentList.Add(mutexName);
                var process = Process.Start(info);
                holder.Process = process;
                if (process != null)
                {
                    var sb = new StringBuilder();
                    var reader = new Thread(delegate()
                    {
                        try
                        {
                            var line = process.StandardOutput.ReadLine();
                            while (line != null)
                            {
                                lock (sb)
                                {
                                    sb.AppendLine(line);
                                }

                                holder.Output = sb.ToString();
                                line = process.StandardOutput.ReadLine();
                            }
                        }
                        catch (Exception)
                        {
                        }
                    });
                    reader.IsBackground = true;
                    reader.Start();
                    holder._reader = reader;
                }
            }
            catch (Exception)
            {
            }

            return holder;
        }

        private static string WatcherMutexName(string outFile)
        {
            var full = Path.GetFullPath(outFile).ToUpperInvariant();
            using (var sha = SHA256.Create())
            {
                var bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(full));
                var hex = BitConverter.ToString(bytes).Replace("-", string.Empty);
                return "LiftoffLyricsMediaWatcher-" + hex.Substring(0, 24);
            }
        }

        private static Process StartPwsh(string pwsh, string scriptPath, string outFile, int maxMinutes)
        {
            var info = new ProcessStartInfo
            {
                FileName = pwsh,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };
            info.ArgumentList.Add("-NoProfile");
            info.ArgumentList.Add("-NonInteractive");
            info.ArgumentList.Add("-File");
            info.ArgumentList.Add(scriptPath);
            info.ArgumentList.Add("-OutFile");
            info.ArgumentList.Add(outFile);
            info.ArgumentList.Add("-MaxMinutes");
            info.ArgumentList.Add(maxMinutes.ToString(CultureInfo.InvariantCulture));
            return Process.Start(info);
        }

        private static string ReadRest(Process process)
        {
            if (process == null)
            {
                return string.Empty;
            }

            try
            {
                return process.StandardError.ReadToEnd() ?? string.Empty;
            }
            catch (Exception)
            {
                return string.Empty;
            }
        }

        private static void SafeKill(Process process)
        {
            try
            {
                if (process != null && !process.HasExited)
                {
                    process.Kill();
                    process.WaitForExit(2000);
                }
            }
            catch (Exception)
            {
            }
        }

        private static string FindPwsh()
        {
            var local = Path.Combine(Path.GetTempPath(), "pwsh", "pwsh");
            if (File.Exists(local))
            {
                return local;
            }

            var path = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
            var parts = path.Split(Path.PathSeparator);
            for (var i = 0; i < parts.Length; i++)
            {
                try
                {
                    var candidate = Path.Combine(parts[i], "pwsh");
                    if (File.Exists(candidate))
                    {
                        return candidate;
                    }
                }
                catch (Exception)
                {
                }
            }

            return string.Empty;
        }

        // ------------------------------------------------------------------ reference character offsets

        private static bool VerifyCachedOffsets(LyricTrack track, int lineIndex, CueRules rules)
        {
            if (track == null || lineIndex < 0 || lineIndex >= track.Count)
            {
                return false;
            }

            var tokens = track.BuildWindow(lineIndex, 1);
            var ok = true;
            for (var count = 1; count <= tokens.Count && ok; count++)
            {
                var page = PhrasePlacement.Page(tokens, 0, count);
                var plan = PhrasePlan.Build(tokens, page, track, rules);
                var full = plan.TextAt(plan.TotalWords);
                var prefix = 0;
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
                    if (plan.ShownCharsAt(t, 0.12) != OldShownCharsAt(plan, t, 0.12) ||
                        plan.ShownAt(t, 0.3) != OldShownAt(plan, t, 0.3) ||
                        plan.BrightCharsAt(t, 0.12) != OldBrightCharsAt(plan, t, 0.12) ||
                        plan.WriteCharsAt(t, 0.5) != OldWriteCharsAt(plan, t, 0.5))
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

            return ok;
        }

        private static int OldCharsBefore(PhrasePlan plan, int words)
        {
            var count = Math.Max(0, Math.Min(words, plan.TotalWords));
            var chars = count > 0 ? count - 1 : 0;
            for (var i = 0; i < count; i++)
            {
                chars += plan.Words[i] == null ? 0 : plan.Words[i].Length;
            }

            return chars;
        }

        private static int OldShownCharsAt(PhrasePlan plan, double songTime, double letterSeconds)
        {
            var before = 0;
            for (var i = 0; i < plan.Cues.Count; i++)
            {
                var bound = OldCharsBefore(plan, plan.Cues.Bounds[i]);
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

        private static int OldShownAt(PhrasePlan plan, double songTime, double writeSeconds)
        {
            if (plan.Cues.Count == 0)
            {
                return 0;
            }

            var before = 0;
            for (var i = 0; i < plan.Cues.Count; i++)
            {
                var bound = OldCharsBefore(plan, plan.Cues.Bounds[i]);
                var cueChars = Math.Max(0, bound - before);
                if (plan.Cues.Times[i] > songTime)
                {
                    return before;
                }

                var span = writeSeconds > 0.0 ? writeSeconds : 0.0;
                var fraction = span <= 0.0 ? 1.0 : (songTime - plan.Cues.Times[i]) / span;
                if (fraction >= 1.0)
                {
                    before = bound;
                    continue;
                }

                var part = fraction <= 0.0 ? 0 : (int)Math.Floor(cueChars * fraction + 1e-9);
                if (part < 0)
                {
                    part = 0;
                }

                return before + Math.Min(part, cueChars);
            }

            return before;
        }

        private static int OldWriteCharsAt(PhrasePlan plan, double songTime, double writeSeconds)
        {
            var total = OldCharsBefore(plan, plan.TotalWords);
            if (total <= 0)
            {
                return 0;
            }

            var start = plan.Cues.Count > 0 ? plan.Cues.Times[0] : 0.0;
            if (songTime <= start || writeSeconds <= 0.0)
            {
                return songTime <= start ? 0 : total;
            }

            var t = (songTime - start) / writeSeconds;
            if (t >= 1.0 - 1e-9)
            {
                return total;
            }

            var chars = (int)Math.Floor(total * t);
            return chars < 0 ? 0 : (chars > total ? total : chars);
        }

        private static int OldBrightCharsAt(PhrasePlan plan, double songTime, double letterSeconds)
        {
            var chars = 0;
            for (var i = 0; i < plan.TotalWords && i < plan.Words.Length; i++)
            {
                var start = i == 0 ? 0 : OldCharsBefore(plan, i) + 1;
                var letters = plan.Words[i] == null ? 0 : plan.Words[i].Length;
                if (i >= plan.WordTimes.Length || songTime < plan.WordTimes[i])
                {
                    return chars;
                }

                if (letters <= 0)
                {
                    chars = start;
                    continue;
                }

                var count = letterSeconds <= 0.0
                    ? letters
                    : 1 + (int)Math.Floor(Math.Max(0.0, songTime - plan.WordTimes[i]) / letterSeconds + 1e-9);
                if (count >= letters)
                {
                    chars = start + letters;
                    continue;
                }

                return start + Math.Max(0, count);
            }

            return chars;
        }
    }
}
