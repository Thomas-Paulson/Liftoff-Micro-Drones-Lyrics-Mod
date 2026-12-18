using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.95.0 one-hour soak: 30 songs (about one hour) of the real placement, fade, retire
    /// and HUD code at 90 fps. Warmup is excluded, then it measures managed allocation,
    /// final list sizes, frame cost and the bounded history caps.
    /// </summary>
    internal static class HourSoakCheck
    {
        private const int Songs = 30;
        private const long MaxAllocationBytes = 64L * 1024L * 1024L;
        private const long MaxRetainedBytes = 8L * 1024L * 1024L;

        public static void Run()
        {
            Program.Section("one-hour soak 1.95: 30 songs, managed allocation and steady frame cost");

            var font = TrueTypeFont.Load(Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            Program.Check(font != null, "the real font loads for the one-hour soak");
            if (font == null)
            {
                return;
            }

            // Warmup runs every path once and is not part of the measured allocation delta.
            var warm = SongSoak.RunHourSong(font);
            Program.Check(warm.Phrases > 0 && warm.PhrasesPlaced == warm.Phrases,
                "the warmup hour-soak song places all of its phrases (" +
                warm.PhrasesPlaced + " / " + warm.Phrases + ")");

            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            var heapBefore = GC.GetTotalMemory(true);
            SongSoak.AllocationProbe = GC.GetAllocatedBytesForCurrentThread;
            var allocStart = GC.GetAllocatedBytesForCurrentThread();

            var totalSeconds = 0.0;
            var totalFrames = 0;
            var totalPhrases = 0;
            var totalPlaced = 0;
            var songFailures = 0;
            var timingOkSongs = 0;
            var firstBlockBytes = 0L;
            var lastBlockBytes = 0L;
            var frameAllocBytes = 0L;
            var placeAllocBytes = 0L;
            var searchAllocBytes = 0L;
            var fallbackAllocBytes = 0L;
            var candidateSpots = 0;
            var worstFrameMs = 0.0;
            var firstQuarterSum = 0.0;
            var lastQuarterSum = 0.0;
            var earlySongMs = 0.0;
            var lateSongMs = 0.0;
            var maxLiveAtOnce = 0;
            var maxLive = 0;
            var maxTaken = 0;
            var maxPatches = 0;
            var maxCached = 0;
            var maxHudBoxes = 0;
            var maxHudItems = 0;
            var maxTimers = 0;
            SongSoakResult last = null;

            for (var song = 0; song < Songs; song++)
            {
                var songStart = GC.GetAllocatedBytesForCurrentThread();
                var result = SongSoak.RunHourSong(font);
                var songBytes = GC.GetAllocatedBytesForCurrentThread() - songStart;
                if (song < 10)
                {
                    firstBlockBytes += songBytes;
                }

                if (song >= Songs - 10)
                {
                    lastBlockBytes += songBytes;
                }

                last = result;
                frameAllocBytes += result.FrameAllocBytes;
                placeAllocBytes += result.PlaceAllocBytes;
                searchAllocBytes += result.SearchAllocBytes;
                fallbackAllocBytes += result.FallbackAllocBytes;
                candidateSpots += result.CandidateSpots;
                totalSeconds += result.Seconds;
                totalFrames += result.Frames;
                totalPhrases += result.Phrases;
                totalPlaced += result.PhrasesPlaced;
                if (result.WorstFrameMs > worstFrameMs)
                {
                    worstFrameMs = result.WorstFrameMs;
                }

                firstQuarterSum += result.FirstQuarterMeanMs;
                lastQuarterSum += result.LastQuarterMeanMs;
                var meanMs = (result.FirstQuarterMeanMs + result.LastQuarterMeanMs) * 0.5;
                if (song < 5)
                {
                    earlySongMs += meanMs;
                }

                if (song >= Songs - 5)
                {
                    lateSongMs += meanMs;
                }

                if (result.TimingOk)
                {
                    timingOkSongs++;
                }

                if (result.MaxLiveAtOnce > maxLiveAtOnce) maxLiveAtOnce = result.MaxLiveAtOnce;
                if (result.MaxLive > maxLive) maxLive = result.MaxLive;
                if (result.MaxTaken > maxTaken) maxTaken = result.MaxTaken;
                if (result.MaxPatches > maxPatches) maxPatches = result.MaxPatches;
                if (result.MaxCached > maxCached) maxCached = result.MaxCached;
                if (result.MaxHudBoxes > maxHudBoxes) maxHudBoxes = result.MaxHudBoxes;
                if (result.MaxHudItems > maxHudItems) maxHudItems = result.MaxHudItems;
                if (result.MaxTimers > maxTimers) maxTimers = result.MaxTimers;

                if (!CorrectSong(result))
                {
                    songFailures++;
                }
            }

            var allocDelta = GC.GetAllocatedBytesForCurrentThread() - allocStart;
            SongSoak.AllocationProbe = null;
            var heapAfter = GC.GetTotalMemory(true);
            var retainedDelta = heapAfter - heapBefore;
            var activeZero = ActiveZero(last.After);
            var firstMeanMs = firstQuarterSum / Songs;
            var lastMeanMs = lastQuarterSum / Songs;
            var earlyMeanMs = earlySongMs / 5.0;
            var lateMeanMs = lateSongMs / 5.0;
            var minutes = totalSeconds / 60.0;
            var inv = CultureInfo.InvariantCulture;

            // Bounded history and reusable buffers.
            var queue = new WordQueue();
            var version0 = queue.Version;
            var versionTrack = LyricFormat.Parse("[00:01.00]one two\n[00:05.00]three four",
                "hour-soak.lrc", 3.4).Finish();
            queue.Reset(versionTrack.BuildWindow(0, 1));
            var version1 = queue.Version;
            queue.Advance(1);
            Program.Check(version1 != version0 && queue.Version != version1,
                "1.95.0: WordQueue changes its version on reset and advance so the front phrase cache invalidates");

            var cachedPlan = new PhrasePlan
            {
                Words = new[] { "one", "two", "three" },
                RowWords = new[] { 2, 1 },
                TotalWords = 3
            };
            var fullText = cachedPlan.TextAt(3);
            var fullTextAgain = cachedPlan.TextAt(3);
            var partialText = cachedPlan.TextAtChars(5);
            var partialAgain = cachedPlan.TextAtChars(5);
            var fullChars = cachedPlan.TextAtChars(100);
            Program.Check(ReferenceEquals(fullText, fullTextAgain) &&
                          ReferenceEquals(partialText, partialAgain) &&
                          ReferenceEquals(fullText, fullChars) &&
                          partialText == "one t",
                "1.95.0: PhrasePlan caches its full text and last partial text instead of rebuilding them");

            var hudItems = new List<HudLineItem>();
            for (var i = 0; i < 8; i++)
            {
                hudItems.Add(new HudLineItem
                {
                    Text = "word" + i,
                    WidthPerCap = 1.6 + i * 0.03,
                    WordCount = 1
                });
            }

            var reusePlan = new HudLinePlan();
            HudLineLayout.PlanGroups(hudItems, 1.0, 16.0 / 9.0, reusePlan);
            var hudBefore = GC.GetAllocatedBytesForCurrentThread();
            for (var i = 0; i < 100; i++)
            {
                HudLineLayout.PlanGroups(hudItems, 1.0, 16.0 / 9.0, reusePlan);
            }

            var hudAlloc = GC.GetAllocatedBytesForCurrentThread() - hudBefore;
            Program.Check(hudAlloc == 0 && reusePlan.Count == hudItems.Count && reusePlan.Valid,
                "1.95.0: reused HUD layout allocates zero bytes over 100 plans (" +
                hudAlloc + " bytes, " + reusePlan.Count + " items)");

            var gate = new LineGate();
            for (var i = 0; i < 400; i++)
            {
                gate.Enqueue(i, 0.0, 0.0);
            }

            Program.Check(gate.Count == LineGate.MaxPending && gate.Dropped == 400 - LineGate.MaxPending,
                "1.95.0: LineGate pending history stays capped at " + LineGate.MaxPending +
                " (" + gate.Count + " waiting, " + gate.Dropped + " dropped)");

            var conductor = new LyricConductor();
            for (var i = 0; i < 400; i++)
            {
                conductor.MarkMissing("Artist", "Song" + i);
            }

            Program.Check(conductor.RememberedSongs == LyricConductor.MaxRememberedSongs &&
                          conductor.WasMissing("Artist", "Song399") &&
                          !conductor.WasMissing("Artist", "Song0"),
                "1.95.0: lookup history stays capped at " + LyricConductor.MaxRememberedSongs +
                " (remembered " + conductor.RememberedSongs + ")");

            var painter = Read("src", "LiftoffLyrics", "SurfacePainter.cs");
            var cueing = Read("src", "LiftoffLyrics.Core", "Cueing.cs");
            var hud = Read("src", "LiftoffLyrics.Core", "HudLineLayout.cs");
            var smooth = Read("src", "LiftoffLyrics.Core", "SmoothArrival.cs");
            var soak = Read("src", "LiftoffLyrics.Core", "SongSoak.cs");
            Program.Check(painter.Contains("_frontVersion") &&
                          painter.Contains("HudLineLayout.PlanGroups(_hudLineItems, viewHeight, aspect, _hudPlan)") &&
                          painter.Contains("_gradeRequestedAt") &&
                          painter.Contains("FitScales") &&
                          painter.Contains("DockCompare") &&
                          cueing.Contains("_cachedFullText") && cueing.Contains("_cachedCharsText") &&
                          hud.Contains("LayoutScratch") && hud.Contains("Quads") &&
                          smooth.Contains("MaxPending") &&
                          soak.Contains("_frameCounts") && soak.Contains("_dockOrder"),
                "1.95.0: the hot path uses the front phrase cache, reusable HUD plan, gated grades, static fit scales and bounded histories");

            Program.Check(totalPhrases == Songs * SongSoak.HourLineCount * SongSoak.PhrasesPerLine &&
                          totalPlaced == totalPhrases && songFailures == 0,
                "all " + Songs + " songs are clean and place every phrase (" + totalPlaced + " / " +
                totalPhrases + " placed, " + songFailures + " song failures)");
            Program.Check(activeZero && last != null && last.After.Cached <= SongSoak.MaxCachedLimit,
                "all active list counts return to zero after the last phrase (" +
                last.After.Describe() + ")");
            Program.Check(maxLiveAtOnce <= SongSoak.MaxPatchesLimit &&
                          maxLive <= SongSoak.MaxLiveLimit &&
                          maxTaken <= SongSoak.MaxPatchesLimit &&
                          maxPatches <= SongSoak.MaxPatchesLimit &&
                          maxCached <= SongSoak.MaxCachedLimit &&
                          maxHudBoxes <= SongSoak.MaxHudBoxesLimit &&
                          maxHudItems <= SongSoak.MaxPatchesLimit &&
                          maxTimers <= SongSoak.MaxTimersLimit,
                "peak lists stay under their caps (live+fading " + maxLiveAtOnce + ", live " + maxLive +
                ", taken " + maxTaken + ", patches " + maxPatches + ", cached " + maxCached +
                ", HUD boxes " + maxHudBoxes + ", HUD items " + maxHudItems + ", timers " + maxTimers + ")");
            Program.Check(allocDelta >= 0 && allocDelta <= MaxAllocationBytes,
                "managed allocation after warmup stays bounded (" + allocDelta +
                " bytes, " + (allocDelta / (1024.0 * 1024.0)).ToString("0.00", inv) + " MiB)");
            Program.Check(retainedDelta <= MaxRetainedBytes,
                "managed heap after collection does not keep growing (" + retainedDelta +
                " bytes retained, heap " + heapBefore + " -> " + heapAfter + ")");
            Program.Check(lastBlockBytes <= firstBlockBytes * 2 + 4L * 1024L * 1024L,
                "allocation does not grow between the first and last ten songs (" +
                firstBlockBytes + " -> " + lastBlockBytes + " bytes)");
            Program.Check(lastMeanMs <= firstMeanMs * 2.0 + 0.005 &&
                          lateMeanMs <= earlyMeanMs * 2.0 + 0.01,
                "frame cost does not creep up over the hour (whole song first/last " +
                firstMeanMs.ToString("0.0000", inv) + "/" + lastMeanMs.ToString("0.0000", inv) +
                " ms, first five / last five songs " + earlyMeanMs.ToString("0.0000", inv) + "/" +
                lateMeanMs.ToString("0.0000", inv) + " ms)");

            var pass = songFailures == 0 && activeZero && allocDelta <= MaxAllocationBytes &&
                       retainedDelta <= MaxRetainedBytes &&
                       lastBlockBytes <= firstBlockBytes * 2 + 4L * 1024L * 1024L &&
                       lastMeanMs <= firstMeanMs * 2.0 + 0.005;
            var report = new System.Text.StringBuilder();
            report.AppendLine("Liftoff Lyrics 1.106.0 one-hour soak");
            report.AppendLine("Session: " + Songs + " songs x " + SongSoak.HourLineCount +
                              " lines x " + SongSoak.PhrasesPerLine + " phrases = " + totalPhrases +
                              " phrases, " + SongSoak.FramesPerSecond + " fps");
            report.AppendLine("Simulated time: " + totalSeconds.ToString("0.0", inv) + " s (" +
                              minutes.ToString("0.0", inv) + " min), " + totalFrames + " frames");
            report.AppendLine("Warmup: 1 song, not counted in the allocation delta");
            report.AppendLine("Managed allocation delta after warmup: " + allocDelta + " bytes (" +
                              (allocDelta / (1024.0 * 1024.0)).ToString("0.00", inv) + " MiB), " +
                              (allocDelta / (double)Songs).ToString("0", inv) + " bytes/song");
            report.AppendLine("Allocation blocks: first 10 songs " + firstBlockBytes +
                              " bytes, last 10 songs " + lastBlockBytes + " bytes");
            report.AppendLine("Allocation split: frame updates " + frameAllocBytes +
                              " bytes, placement " + placeAllocBytes + " bytes, song setup/other " +
                              (allocDelta - frameAllocBytes - placeAllocBytes) + " bytes");
            report.AppendLine("Managed heap after GC: " + heapBefore + " -> " + heapAfter +
                              " bytes (retained delta " + retainedDelta + " bytes)");
            report.AppendLine("Active list sizes at end: live " + last.After.Live +
                              ", fading " + last.After.Fading +
                              ", taken " + last.After.Taken +
                              ", patches " + last.After.Patches +
                              ", HUD boxes " + last.After.HudBoxes +
                              ", HUD items " + last.After.HudItems +
                              ", docked " + last.After.Docked +
                              ", timers " + last.After.Timers);
            report.AppendLine("Reusable cached patch pool at end: " + last.After.Cached +
                              " (limit " + SongSoak.MaxCachedLimit + ")");
            report.AppendLine("All active counts return to zero: " + (activeZero ? "yes" : "no"));
            report.AppendLine("Peak lists: live " + maxLive + ", live+fading " + maxLiveAtOnce +
                              ", taken " + maxTaken + ", patches " + maxPatches +
                              ", cached " + maxCached + ", HUD boxes " + maxHudBoxes +
                              ", HUD items " + maxHudItems + ", timers " + maxTimers);
            report.AppendLine("Worst frame time: " + worstFrameMs.ToString("0.0000", inv) + " ms");
            report.AppendLine("Quarter mean frame time: first " +
                              firstMeanMs.ToString("0.0000", inv) + " ms, last " +
                              lastMeanMs.ToString("0.0000", inv) + " ms");
            report.AppendLine("Song means: first five " + earlyMeanMs.ToString("0.0000", inv) +
                              " ms, last five " + lateMeanMs.ToString("0.0000", inv) + " ms");
            report.AppendLine("Timing limits met per song: " + timingOkSongs + " / " + Songs);
            report.AppendLine("Songs clean: " + (Songs - songFailures) + " / " + Songs);
            report.AppendLine("Result: " + (pass ? "PASS" : "FAIL"));

            Directory.CreateDirectory("testout");
            var reportPath = Path.Combine("testout", "hour-soak.txt");
            File.WriteAllText(reportPath, report.ToString());
            var text = report.ToString();
            Program.Check(File.Exists(reportPath) &&
                          text.Contains("Liftoff Lyrics 1.106.0 one-hour soak") &&
                          text.Contains("Managed allocation delta after warmup:") &&
                          text.Contains("Active list sizes at end:") &&
                          text.Contains("Worst frame time:") &&
                          text.Contains("Result: PASS"),
                "the one-hour soak report is written to testout/hour-soak.txt with allocation delta, final list sizes and worst frame time");

            Program.Note("one-hour soak: " + Songs + " songs, " + minutes.ToString("0.0", inv) +
                         " min, allocation delta " + (allocDelta / (1024.0 * 1024.0)).ToString("0.00", inv) +
                         " MiB (frame " + frameAllocBytes + ", placement " + placeAllocBytes +
                         ", search " + searchAllocBytes + ", fallback " + fallbackAllocBytes +
                         ", spots " + candidateSpots +
                         "), worst frame " + worstFrameMs.ToString("0.000", inv) +
                         " ms, active counts zero " + (activeZero ? "yes" : "no"));
        }

        private static bool ActiveZero(SongSoakCounts counts)
        {
            return counts != null &&
                   counts.Live == 0 && counts.Fading == 0 && counts.Taken == 0 &&
                   counts.Patches == 0 && counts.HudBoxes == 0 && counts.HudItems == 0 &&
                   counts.Docked == 0 && counts.Timers == 0;
        }

        private static bool CorrectSong(SongSoakResult result)
        {
            return result != null &&
                   result.Phrases == result.ExpectedPhrases &&
                   result.ThreeWordPhrases == result.ExpectedPhrases &&
                   result.PhrasesPlaced == result.ExpectedPhrases &&
                   result.Skipped == 0 && result.Duplicates == 0 &&
                   result.CueMisses == 0 && result.AppearMisses == 0 &&
                   result.MaxLive <= SongSoak.MaxLiveLimit &&
                   result.MaxLiveAtOnce <= SongSoak.MaxPatchesLimit &&
                   result.MaxPatches <= SongSoak.MaxPatchesLimit &&
                   result.MaxTaken <= SongSoak.MaxPatchesLimit &&
                   result.MaxCached <= SongSoak.MaxCachedLimit &&
                   result.MaxHudBoxes <= SongSoak.MaxHudBoxesLimit &&
                   result.MaxHudItems <= SongSoak.MaxPatchesLimit &&
                   result.MaxTimers <= SongSoak.MaxTimersLimit &&
                   ActiveZero(result.After);
        }

        private static string Read(params string[] parts)
        {
            var path = Path.Combine(parts);
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }
    }
}
