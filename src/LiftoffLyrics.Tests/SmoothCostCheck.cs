using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.71.0 smooth spawn cost checks: the occlusion grid, the HUD gap-fill check and the
    /// control bridge. Each budget is a target on the cloud test machine, not a guess about
    /// the player's PC. All checks are offline; no game or Windows is needed.
    /// </summary>
    internal static class SmoothCostCheck
    {
        // Targets measured on the cloud test machine. They are labeled as targets, not as a
        // promise about another PC. 1.71.0.
        internal const double OcclusionBudgetMs = 0.30;
        internal const double GapFillBudgetMs = 0.05;
        internal const double PollBudgetMs = 0.05;
        internal const double FormatBudgetMs = 0.05;
        internal const double StatusTickMedianBudgetMs = 0.05;
        internal const double StatusTickP99BudgetMs = 0.30;
        internal const long PollAllocBudgetBytes = 2048;
        internal const long FormatAllocBudgetBytes = 2048;
        internal const long StatusTickAllocBudgetBytes = 4096;
        internal const double ReportBudgetMs = 0.05;
        internal const long ReportAllocBudgetBytes = 4096;
        internal const double PickerBudgetMs = 0.05;
        internal const long PickerAllocBudgetBytes = 2048;

        private sealed class CountingWorld : IHudOcclusion
        {
            public int Calls;

            public bool Blocked(Vec3 from, Vec3 direction, double maxDistance)
            {
                Calls++;
                return direction.X * 1.3 + direction.Y * 2.1 + from.Z * 0.07 +
                       maxDistance * 0.01 > 1.2;
            }
        }

        private sealed class BridgeStatusBuilder
        {
            private int _counter;

            public ControlStatus Build()
            {
                _counter++;
                return new ControlStatus
                {
                    Version = "1.71.0",
                    UpdatedUnix = 1000.0 + _counter * 0.25,
                    Song = "An Artist - A Song",
                    Source = "YouTube",
                    SourceDetail = "Chrome | listening",
                    HasPosition = true,
                    Position = 12.34 + _counter * 0.25,
                    Duration = 200.0,
                    Playing = true,
                    LyricLine = "We can burn brighter than the sun",
                    WatcherRunning = true,
                    Listening = true,
                    WordHeight = 0.35,
                    MaxVisibleWords = 12,
                    MaxDistance = 200.0,
                    FadeOut = 1.2,
                    TubeThickness = 0.032,
                    GlowStrength = 1.0,
                    LookQuality = "Normal",
                    Preset = "Medium",
                    OffsetLabel = "+0.0 s",
                    Colour = "#ffffff",
                    LastError = "numpad 1: no lyrics found for this song",
                    StatusMessage = "lyrics ready"
                };
            }

            public double UpdatedUnix
            {
                get { return 1000.0 + _counter * 0.25; }
            }
        }

        public static void Run()
        {
            Program.Section("smooth spawn costs: occlusion, HUD gaps, control bridge");
            var inv = System.Globalization.CultureInfo.InvariantCulture;

            // 1. The production occlusion grid must match a slow full 6 by 4 reference.
            var world = new CountingWorld();
            var rng = new Lcg(28);
            var sameOcclusion = true;
            var sameDecision = true;
            for (var i = 0; i < 600 && sameOcclusion && sameDecision; i++)
            {
                var cam = new Vec3(NextRange(rng, -3, 3), NextRange(rng, 0.5, 3), NextRange(rng, -3, 3));
                var centre = new Vec3(NextRange(rng, -3, 3), NextRange(rng, 0.5, 4), NextRange(rng, 4, 24));
                var right = new Vec3(NextRange(rng, -1, 1), NextRange(rng, -0.5, 0.5), NextRange(rng, -1, 1));
                var up = new Vec3(NextRange(rng, -0.5, 0.5), NextRange(rng, 0.2, 1), NextRange(rng, -0.5, 0.5));
                var width = NextRange(rng, 0.2, 3.0);
                var height = NextRange(rng, 0.1, 1.2);
                int blocked;
                int total;
                var decision = HudOcclusion.TooOccluded(cam, centre, right, up, width, height, world,
                    out blocked, out total);
                var slowBlocked = ReferenceBlocked(cam, centre, right, up, width, height, world);
                var slowDecision = HudDockRules.TooOccluded(slowBlocked, HudOcclusion.SampleCount);
                if (blocked != slowBlocked || total != HudOcclusion.SampleCount)
                {
                    sameOcclusion = false;
                }

                if (decision != slowDecision)
                {
                    sameDecision = false;
                }
            }

            Program.Check(HudOcclusion.Columns == 6 && HudOcclusion.SampleRows == 4 &&
                          HudOcclusion.SampleCount == 24 && sameOcclusion && sameDecision,
                "the occlusion grid matches the slow full 6 by 4 reference on 600 cases");

            // 2. Occlusion cost when the 0.15 s check runs: worst case 12 undecided words.
            double occMedian = 0;
            double occP99 = 0;
            var occOk = false;
            var occCal = PerfCalibration.Measure();
            for (var attempt = 0; attempt < 4 && !occOk; attempt++)
            {
                MeasureOcclusion(out occMedian, out occP99);
                occOk = occCal.PassTiming(occP99, OcclusionBudgetMs);
            }

            Program.Note("occlusion (12 undecided words x 24 rays, target " +
                         OcclusionBudgetMs.ToString("0.00", inv) + " ms p99): median " +
                         occMedian.ToString("0.0000", inv) + " ms, p99 " +
                         occP99.ToString("0.0000", inv) + " ms");
            occCal.Check(true, occOk,
                "occlusion check stays under the " + OcclusionBudgetMs.ToString("0.00", inv) +
                " ms target: p99 " + occP99.ToString("0.0000", inv) + " ms" +
                occCal.Suffix(OcclusionBudgetMs));

            // 3. The production gap fill must match a slow reference on varied item sets.
            var sameGaps = true;
            for (var c = 0; c < 300 && sameGaps; c++)
            {
                var items = new List<HudDockItem>();
                var count = (int)NextRange(rng, 0, 13);
                var line = (int)NextRange(rng, 0, 4);
                for (var i = 0; i < count; i++)
                {
                    var start = (int)NextRange(rng, 0, 12);
                    items.Add(new HudDockItem
                    {
                        Line = (int)NextRange(rng, 0, 3),
                        WordStart = start,
                        WordEnd = start + (int)NextRange(rng, 0, 2),
                        FirstWord = (int)NextRange(rng, 0, 5),
                        Active = NextRange(rng, 0, 1) > 0.15,
                        Fading = NextRange(rng, 0, 1) > 0.85,
                        Docked = NextRange(rng, 0, 1) > 0.6,
                        ShowAt = NextRange(rng, 0, 20),
                        Tag = i
                    });
                }

                var fastItems = Clone(items);
                var slowItems = Clone(items);
                var fastInto = new List<HudDockItem>();
                var slowInto = new List<HudDockItem>();
                var fast = HudDockBoard.FillGaps(fastItems, line, fastInto);
                var slow = ReferenceFillGaps(slowItems, line, slowInto);
                if (fast != slow || fastInto.Count != slowInto.Count)
                {
                    sameGaps = false;
                    break;
                }

                for (var i = 0; i < fastInto.Count; i++)
                {
                    if ((int)fastInto[i].Tag != (int)slowInto[i].Tag)
                    {
                        sameGaps = false;
                    }
                }

                for (var i = 0; i < fastItems.Count; i++)
                {
                    if (fastItems[i].Docked != slowItems[i].Docked)
                    {
                        sameGaps = false;
                    }
                }
            }

            Program.Check(sameGaps, "the HUD gap fill matches the slow reference on 300 item sets");
            Program.Check(HudDockBoard.IsGapFree(new List<HudDockItem>
                {
                    new HudDockItem { Line = 1, WordStart = 0, WordEnd = 0, Active = true, Docked = true },
                    new HudDockItem { Line = 1, WordStart = 7, WordEnd = 7, Active = true, Docked = true }
                }, 1),
                "the HUD span stays gap free after the reference check");

            // 4. Gap fill cost on the worst frame: a 12-word line with the first and last on HUD.
            double gapMedian = 0;
            double gapP99 = 0;
            var gapOk = false;
            var gapCal = PerfCalibration.Measure();
            for (var attempt = 0; attempt < 4 && !gapOk; attempt++)
            {
                MeasureGapFill(out gapMedian, out gapP99);
                gapOk = gapCal.PassTiming(gapP99, GapFillBudgetMs);
            }

            Program.Note("HUD gap fill (12 words, gap present, target " +
                         GapFillBudgetMs.ToString("0.00", inv) + " ms p99): median " +
                         gapMedian.ToString("0.0000", inv) + " ms, p99 " +
                         gapP99.ToString("0.0000", inv) + " ms");
            gapCal.Check(true, gapOk,
                "HUD gap-fill check stays under the " + GapFillBudgetMs.ToString("0.00", inv) +
                " ms target: p99 " + gapP99.ToString("0.0000", inv) + " ms" +
                gapCal.Suffix(GapFillBudgetMs));

            // 5. Status formatting: the reusable builder must be byte for byte the same.
            var sample = BuildStatus(0);
            var oldText = ControlProtocol.FormatStatus(sample);
            var sb = new StringBuilder(1024);
            ControlProtocol.FormatStatus(sample, sb);
            var builderText = sb.ToString();
            var tricky = BuildStatus(1);
            tricky.Song = "  one\r\n two\tthree  ";
            tricky.LyricLine = new string('x', 320);
            tricky.LastError = " ";
            var oldTricky = ControlProtocol.FormatStatus(tricky);
            ControlProtocol.FormatStatus(tricky, sb);
            var newTricky = sb.ToString();
            ControlStatus parsed;
            string problem;
            Program.Check(oldText == builderText && oldTricky == newTricky &&
                          ControlProtocol.TryParseStatus(builderText, out parsed, out problem) &&
                          parsed.StatusMessage == "lyrics ready" &&
                          parsed.LastError == "numpad 1: no lyrics found for this song" &&
                          oldText.IndexOf("status_message=lyrics ready", StringComparison.Ordinal) >= 0 &&
                          oldText.IndexOf("last_error=numpad 1: no lyrics found for this song",
                              StringComparison.Ordinal) >= 0,
                "the reusable status builder gives the same status text and keys");
            Program.Check(newTricky.IndexOf("song=one   two three\n", StringComparison.Ordinal) >= 0 &&
                          newTricky.IndexOf("lyric_line=" + new string('x', 300) + "\n",
                              StringComparison.Ordinal) >= 0 &&
                          newTricky.IndexOf("lyric_line=" + new string('x', 301),
                              StringComparison.Ordinal) < 0 &&
                          newTricky.IndexOf("last_error=\n", StringComparison.Ordinal) >= 0 &&
                          ControlProtocol.FormatStatus(null) == string.Empty,
                "the status cleaner keeps the old whitespace, empty and 300-character rules");

            double formatMedian = 0;
            double formatP99 = 0;
            long formatAlloc = 0;
            var formatOk = false;
            var formatCal = PerfCalibration.Measure();
            for (var attempt = 0; attempt < 4 && !formatOk; attempt++)
            {
                MeasureFormat(sample, out formatMedian, out formatP99, out formatAlloc);
                formatOk = formatCal.PassTiming(formatP99, FormatBudgetMs) &&
                           formatAlloc <= FormatAllocBudgetBytes;
            }

            Program.Note("status format (fresh builder, target " +
                         FormatBudgetMs.ToString("0.00", inv) + " ms p99 and " +
                         FormatAllocBudgetBytes.ToString(inv) + " B): median " +
                         formatMedian.ToString("0.0000", inv) + " ms, p99 " +
                         formatP99.ToString("0.0000", inv) + " ms, alloc p99 " +
                         formatAlloc.ToString(inv) + " B");
            formatCal.Check(formatAlloc <= FormatAllocBudgetBytes,
                formatCal.PassTiming(formatP99, FormatBudgetMs),
                "status formatting stays under its target: p99 " +
                formatP99.ToString("0.0000", inv) + " ms, alloc " + formatAlloc.ToString(inv) + " B" +
                formatCal.Suffix(FormatBudgetMs));

            // 6. Bridge command poll cost with no commands and no status file work.
            var root = Path.Combine("testout", "smooth-cost-bridge");
            if (Directory.Exists(root))
            {
                Directory.Delete(root, true);
            }

            var bridge = new ControlBridge(root);
            Func<ControlCommand, bool> apply = delegate(ControlCommand cmd) { return true; };
            Action<string> note = delegate(string message) { };
            bridge.Tick(900.0, null, apply, note);
            // The poll is mostly two folder lookups and a presence check. A folder listing is
            // a system call whose cost is much higher on Windows than on the Linux reference
            // machine, so measure that same empty-folder lookup here and use the larger of
            // the 0.05 ms target and 1.5x the OS lookup p99 as this machine's limit. The
            // Linux reference keeps the 0.05 ms target unchanged. The poll may not add real
            // work over the operating system call it must make.
            var pollCommandsFolder = Path.Combine(root, "control", ControlProtocol.CommandsFolderName);
            var pollPresencePath = Path.Combine(root, "control", ControlProtocol.PresenceFileName);
            double lookupMedian = 0;
            double lookupP99 = 0;
            MeasureEmptyFolderLookup(pollCommandsFolder, pollPresencePath, out lookupMedian, out lookupP99);
            var pollLimit = Math.Max(PollBudgetMs, lookupP99 * 1.5);
            var clock = 2000.0;
            double pollMedian = 0;
            double pollP99 = 0;
            long pollAlloc = 0;
            var pollOk = false;
            var pollCal = PerfCalibration.Measure();
            for (var attempt = 0; attempt < 5 && !pollOk; attempt++)
            {
                MeasurePoll(bridge, apply, note, ref clock, out pollMedian, out pollP99, out pollAlloc);
                pollOk = pollCal.PassTiming(pollP99, pollLimit) &&
                         pollAlloc <= PollAllocBudgetBytes;
            }

            Program.Note("bridge command poll (4 Hz, empty commands folder, target " +
                         PollBudgetMs.ToString("0.00", inv) + " ms p99, this machine limit " +
                         pollLimit.ToString("0.0000", inv) + " ms, empty folder lookup p99 " +
                         lookupP99.ToString("0.0000", inv) + " ms, " +
                         PollAllocBudgetBytes.ToString(inv) + " B): median " +
                         pollMedian.ToString("0.0000", inv) + " ms, p99 " +
                         pollP99.ToString("0.0000", inv) + " ms, alloc p99 " +
                         pollAlloc.ToString(inv) + " B");
            pollCal.Check(pollAlloc <= PollAllocBudgetBytes,
                pollCal.PassTiming(pollP99, pollLimit),
                "the bridge command poll stays under its target: p99 " +
                pollP99.ToString("0.0000", inv) + " ms, alloc " + pollAlloc.ToString(inv) + " B" +
                pollCal.Suffix(pollLimit));

            // 7. Full status tick on the game thread: poll + build + format + hand to writer.
            var statusBuilder = new BridgeStatusBuilder();
            Func<ControlStatus> buildStatus = delegate { return statusBuilder.Build(); };
            double tickMedian = 0;
            double tickP99 = 0;
            long tickAlloc = 0;
            var tickOk = false;
            var tickCal = PerfCalibration.Measure();
            for (var attempt = 0; attempt < 4 && !tickOk; attempt++)
            {
                MeasureStatusTick(bridge, buildStatus, apply, note, ref clock,
                    out tickMedian, out tickP99, out tickAlloc);
                tickOk = tickCal.PassTiming(tickMedian, StatusTickMedianBudgetMs) &&
                         tickCal.PassTiming(tickP99, StatusTickP99BudgetMs) &&
                         tickAlloc <= StatusTickAllocBudgetBytes;
            }

            Program.Note("bridge status tick (fresh status + format + queue, target " +
                         StatusTickMedianBudgetMs.ToString("0.00", inv) + " ms median, " +
                         StatusTickP99BudgetMs.ToString("0.00", inv) + " ms p99, " +
                         StatusTickAllocBudgetBytes.ToString(inv) + " B): median " +
                         tickMedian.ToString("0.0000", inv) + " ms, p99 " +
                         tickP99.ToString("0.0000", inv) + " ms, alloc p99 " +
                         tickAlloc.ToString(inv) + " B");
            tickCal.Check(tickAlloc <= StatusTickAllocBudgetBytes,
                tickCal.PassTiming(tickMedian, StatusTickMedianBudgetMs) &&
                tickCal.PassTiming(tickP99, StatusTickP99BudgetMs),
                "the bridge status tick stays under its targets: median " +
                tickMedian.ToString("0.0000", inv) + " ms, p99 " +
                tickP99.ToString("0.0000", inv) + " ms, alloc " + tickAlloc.ToString(inv) + " B" +
                tickCal.Suffix(StatusTickMedianBudgetMs));

            // 8. The background writer still writes the whole file, parseable and latest.
            WaitForStatus(root, statusBuilder.UpdatedUnix, 2000);
            var statusPath = Path.Combine(root, "control", ControlProtocol.StatusFileName);
            var fileText = File.Exists(statusPath) ? File.ReadAllText(statusPath) : string.Empty;
            ControlStatus bridgeRead;
            string bridgeProblem;
            Program.Check(ControlProtocol.TryParseStatus(fileText, out bridgeRead, out bridgeProblem) &&
                          Math.Abs(bridgeRead.UpdatedUnix - statusBuilder.UpdatedUnix) < 0.01 &&
                          bridgeRead.LastError == "numpad 1: no lyrics found for this song" &&
                          bridgeRead.StatusMessage == "lyrics ready",
                "the background status writer keeps the latest full status file");

            // 9. A command file still applies once and is deleted, with the same protocol.
            var commandsFolder = Path.Combine(root, "control", ControlProtocol.CommandsFolderName);
            var command = new ControlCommand { Action = ControlProtocol.NextSong };
            var commandPath = Path.Combine(commandsFolder, "smooth-cost-test.cmd");
            File.WriteAllText(commandPath, ControlProtocol.FormatCommand(command));
            var applied = 0;
            Func<ControlCommand, bool> countApply = delegate(ControlCommand cmd)
            {
                if (cmd.Action == ControlProtocol.NextSong)
                {
                    applied++;
                }

                return true;
            };

            clock += 0.5;
            bridge.Tick(clock, null, countApply, note);
            clock += 0.25;
            bridge.Tick(clock, null, countApply, note);
            Program.Check(applied == 1 && !File.Exists(commandPath),
                "the bridge still applies a command once and deletes its file");

            // 10. Diagnostics report text: only built on F10, Numpad Enter or an app request.
            var reportResult = BuildReportResult();
            var reportWhen = new DateTime(2026, 12, 17, 12, 34, 56);
            var reportText = DiagnosticsReportFile.BuildText(reportResult, "1.106.0",
                "An Artist - A Song", "YouTube (Chrome) - media session, position live",
                "numpad 1: no lyrics found for this song", reportWhen);
            Program.Check(reportText.Contains("Liftoff Lyrics 1.106.0 - report") &&
                          reportText.Contains("Song: An Artist - A Song") &&
                          reportText.Contains("Source: YouTube (Chrome) - media session, position live") &&
                          reportText.Contains("Last error: numpad 1: no lyrics found for this song") &&
                          reportText.Contains(reportResult.Summary),
                "the diagnostics report text keeps the version, song, source, last error and summary");
            double reportMedian = 0;
            double reportP99 = 0;
            long reportAlloc = 0;
            var reportOk = false;
            var reportCal = PerfCalibration.Measure();
            for (var attempt = 0; attempt < 4 && !reportOk; attempt++)
            {
                MeasureReport(reportResult, reportWhen, out reportMedian, out reportP99, out reportAlloc);
                reportOk = reportCal.PassTiming(reportP99, ReportBudgetMs) &&
                           reportAlloc <= ReportAllocBudgetBytes;
            }

            Program.Note("diagnostics report text (8 rule lines, target " +
                         ReportBudgetMs.ToString("0.00", inv) + " ms p99 and " +
                         ReportAllocBudgetBytes.ToString(inv) + " B): median " +
                         reportMedian.ToString("0.0000", inv) + " ms, p99 " +
                         reportP99.ToString("0.0000", inv) + " ms, alloc p99 " +
                         reportAlloc.ToString(inv) + " B");
            reportCal.Check(reportAlloc <= ReportAllocBudgetBytes,
                reportCal.PassTiming(reportP99, ReportBudgetMs),
                "diagnostics report text stays under its target: p99 " +
                reportP99.ToString("0.0000", inv) + " ms, alloc " + reportAlloc.ToString(inv) + " B" +
                reportCal.Suffix(ReportBudgetMs));

            var reportSame = true;
            var reportCases = new List<KeyValuePair<DiagnosticsResult, string[]>>
            {
                new KeyValuePair<DiagnosticsResult, string[]>(reportResult,
                    new[] { "1.106.0", "An Artist - A Song", "YouTube (Chrome)", "none" }),
                new KeyValuePair<DiagnosticsResult, string[]>(null,
                    new[] { "1.106.0", "Song", "Spotify", "none" }),
                new KeyValuePair<DiagnosticsResult, string[]>(reportResult,
                    new string[] { null, null, null, null }),
                new KeyValuePair<DiagnosticsResult, string[]>(reportResult,
                    new[] { "1.106.0", "  one\r\n two\tthree  ", "  ", "\t" }),
                new KeyValuePair<DiagnosticsResult, string[]>(reportResult,
                    new[] { "1.106.0", new string('x', 320), new string('y', 160) + "  ",
                        new string('z', 159) + " q" }),
                new KeyValuePair<DiagnosticsResult, string[]>(reportResult,
                    new[] { "1.106.0", new string('a', 160) + "b", new string('b', 160),
                        new string('c', 157) + "   " })
            };
            var nullCheck = new DiagnosticsResult();
            nullCheck.Add(null, RuleCheckState.Pass, null);
            reportCases.Add(new KeyValuePair<DiagnosticsResult, string[]>(nullCheck,
                new[] { "1.106.0", "Song", "Source", "Error" }));
            for (var i = 0; i < reportCases.Count && reportSame; i++)
            {
                var pair = reportCases[i];
                var fastText = DiagnosticsReportFile.BuildText(pair.Key, pair.Value[0],
                    pair.Value[1], pair.Value[2], pair.Value[3], reportWhen);
                var slowText = ReferenceReportText(pair.Key, pair.Value[0], pair.Value[1],
                    pair.Value[2], pair.Value[3], reportWhen);
                if (!string.Equals(fastText, slowText, StringComparison.Ordinal))
                {
                    reportSame = false;
                }
            }

            Program.Check(reportSame,
                "the diagnostics report text matches the slow reference on varied inputs");

            // 11. Media session picker: four sessions, two playing, called on the media thread.
            var pickerCandidates = BuildPickerCandidates();
            var picker = new MediaSessionPicker();
            var pickerChoice = picker.Choose(pickerCandidates);
            Program.Check(pickerChoice == 0,
                "the media session picker still chooses the first playing session");
            double pickerMedian = 0;
            double pickerP99 = 0;
            long pickerAlloc = 0;
            var pickerOk = false;
            var pickerCal = PerfCalibration.Measure();
            for (var attempt = 0; attempt < 4 && !pickerOk; attempt++)
            {
                MeasurePicker(pickerCandidates, out pickerMedian, out pickerP99, out pickerAlloc);
                pickerOk = pickerCal.PassTiming(pickerP99, PickerBudgetMs) &&
                           pickerAlloc <= PickerAllocBudgetBytes;
            }

            Program.Note("media session picker (4 sessions, 2 playing, target " +
                         PickerBudgetMs.ToString("0.00", inv) + " ms p99 and " +
                         PickerAllocBudgetBytes.ToString(inv) + " B): median " +
                         pickerMedian.ToString("0.0000", inv) + " ms, p99 " +
                         pickerP99.ToString("0.0000", inv) + " ms, alloc p99 " +
                         pickerAlloc.ToString(inv) + " B");
            pickerCal.Check(pickerAlloc <= PickerAllocBudgetBytes,
                pickerCal.PassTiming(pickerP99, PickerBudgetMs),
                "the media session picker stays under its target: p99 " +
                pickerP99.ToString("0.0000", inv) + " ms, alloc " + pickerAlloc.ToString(inv) + " B" +
                pickerCal.Suffix(PickerBudgetMs));

            var pickerSame = true;
            var pickerRng = new Lcg(77);
            var ids = new[] { "chrome.exe", "Spotify.exe", "MusicBee.exe", "vlc.exe", "", null };
            var titles = new[] { "Get Lucky (Official Video)", "Pumped Up Kicks", "Some Other Song",
                "Another Song", "", null };
            var artists = new[] { "Daft Punk", "Foster The People", "Some Artist", "Another Artist",
                "", null };
            for (var round = 0; round < 300 && pickerSame; round++)
            {
                var fastPicker = new MediaSessionPicker();
                var slowPicker = new ReferencePicker();
                for (var step = 0; step < 8 && pickerSame; step++)
                {
                    var count = (int)NextRange(pickerRng, 0, 5);
                    var list = new List<MediaSessionCandidate>(count);
                    for (var i = 0; i < count; i++)
                    {
                        list.Add(new MediaSessionCandidate
                        {
                            Id = ids[(int)NextRange(pickerRng, 0, ids.Length)],
                            Title = titles[(int)NextRange(pickerRng, 0, titles.Length)],
                            Artist = artists[(int)NextRange(pickerRng, 0, artists.Length)],
                            Playing = NextRange(pickerRng, 0, 1) > 0.4
                        });
                    }

                    var fastChoice = fastPicker.Choose(list);
                    var slowChoice = slowPicker.Choose(list);
                    if (fastChoice != slowChoice ||
                        !string.Equals(fastPicker.LastSessionId, slowPicker.LastSessionId, StringComparison.Ordinal) ||
                        !string.Equals(fastPicker.LastSongKey, slowPicker.LastSongKey, StringComparison.Ordinal))
                    {
                        pickerSame = false;
                    }
                }
            }

            Program.Check(pickerSame,
                "the media session picker matches the slow reference on 300 varied sequences");

            // 10. Source wiring: the bridge uses the reusable builder and a background writer.
            var bridgeSource = File.Exists(Path.Combine("src", "LiftoffLyrics", "ControlBridge.cs"))
                ? File.ReadAllText(Path.Combine("src", "LiftoffLyrics", "ControlBridge.cs"))
                : string.Empty;
            var runtimeSource = File.Exists(Path.Combine("src", "LiftoffLyrics", "SurfacePainter.cs"))
                ? File.ReadAllText(Path.Combine("src", "LiftoffLyrics", "SurfacePainter.cs"))
                : string.Empty;
            var protocolSource = File.Exists(Path.Combine("src", "LiftoffLyrics.Core", "ControlProtocol.cs"))
                ? File.ReadAllText(Path.Combine("src", "LiftoffLyrics.Core", "ControlProtocol.cs"))
                : string.Empty;
            Program.Check(bridgeSource.IndexOf("ControlProtocol.FormatStatus(buildStatus(), _statusBuffer)",
                              StringComparison.Ordinal) >= 0 &&
                          bridgeSource.IndexOf("new Thread(StatusWriterLoop)", StringComparison.Ordinal) >= 0 &&
                          bridgeSource.IndexOf("IsBackground = true", StringComparison.Ordinal) >= 0 &&
                          bridgeSource.IndexOf("Monitor.Wait(_writeLock)", StringComparison.Ordinal) >= 0 &&
                          bridgeSource.IndexOf("Flush(true)", StringComparison.Ordinal) >= 0 &&
                          protocolSource.IndexOf("public static void FormatStatus(ControlStatus status, StringBuilder sb)",
                              StringComparison.Ordinal) >= 0 &&
                          protocolSource.IndexOf("LineClean(sb, \"last_error\", status.LastError)",
                              StringComparison.Ordinal) >= 0 &&
                          runtimeSource.IndexOf("else if (occlusionDocking && patch.IsShowing && now >= patch.NextOcclusionCheck)",
                              StringComparison.Ordinal) >= 0 &&
                          runtimeSource.IndexOf("patch.NextOcclusionCheck = now + 0.15;",
                              StringComparison.Ordinal) >= 0 &&
                          runtimeSource.IndexOf("patch.Occlusion.Consider(TextOccluded(cam, patch))",
                              StringComparison.Ordinal) >= 0 &&
                          runtimeSource.IndexOf("!patch.Occlusion.Decided", StringComparison.Ordinal) < 0,
                "the bridge uses the reusable builder and background writer; docked words skip rays and clear words stay checked");

            try
            {
                if (Directory.Exists(root))
                {
                    Directory.Delete(root, true);
                }
            }
            catch (Exception)
            {
                // Cleanup only.
            }
        }

        private static string ReferenceReportText(DiagnosticsResult result, string version, string song,
            string source, string lastError, DateTime when)
        {
            var text = new StringBuilder(1024);
            text.AppendLine("Liftoff Lyrics " + (version ?? string.Empty) + " - report");
            text.AppendLine("When: " + when.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
            text.AppendLine("Song: " + ReferenceClean(song));
            text.AppendLine("Source: " + ReferenceClean(source));
            text.AppendLine("Last error: " + ReferenceClean(lastError));
            if (result != null)
            {
                for (var i = 0; i < result.Checks.Count; i++)
                {
                    text.AppendLine(result.Checks[i].Line);
                }

                text.AppendLine(result.Summary);
            }
            else
            {
                text.AppendLine("no diagnostics result");
            }

            return text.ToString();
        }

        private static string ReferenceClean(string value)
        {
            var clean = ControlAppText.OneLine(value, 160);
            return clean.Length == 0 ? "none" : clean;
        }

        private sealed class ReferencePicker
        {
            public string LastSessionId = string.Empty;
            public string LastSongKey = string.Empty;

            public int Choose(IList<MediaSessionCandidate> candidates)
            {
                if (candidates == null || candidates.Count == 0)
                {
                    return -1;
                }

                var best = -1;
                var bestRank = -1;
                for (var i = 0; i < candidates.Count; i++)
                {
                    var candidate = candidates[i];
                    var key = candidate.SongKey;
                    var sameSong = key.Length > 0 && LastSongKey.Length > 0 &&
                                   string.Equals(key, LastSongKey, StringComparison.Ordinal);
                    var sameSession = LastSessionId.Length > 0 &&
                                      string.Equals(candidate.Id ?? string.Empty, LastSessionId,
                                          StringComparison.Ordinal);
                    var rank = MediaPlayback.Rank(MediaPlayback.Resolve(candidate.Playing, candidate.PlaybackState));
                    if (sameSong)
                    {
                        rank += 100;
                    }

                    if (sameSession)
                    {
                        rank += 10;
                    }

                    if (candidate.HasRealTitle)
                    {
                        rank += 1;
                    }

                    if (rank > bestRank)
                    {
                        bestRank = rank;
                        best = i;
                    }
                }

                var chosen = candidates[best];
                if (!string.IsNullOrEmpty(chosen.Id))
                {
                    LastSessionId = chosen.Id;
                }

                var chosenKey = chosen.SongKey;
                if (chosen.HasRealTitle && chosenKey.Length > 0)
                {
                    LastSongKey = chosenKey;
                }

                return best;
            }
        }

        private static DiagnosticsResult BuildReportResult()
        {
            var result = new DiagnosticsResult();
            result.Pass(DiagnosticsSelfTest.NameGroups, "4 words cut 3 + 1");
            result.Pass(DiagnosticsSelfTest.NameFixed, "0 spot moves in 30 frames");
            result.Pass(DiagnosticsSelfTest.NameFacing, "2 words face the player and stay upright");
            result.Pass(DiagnosticsSelfTest.NameWallsAir, "2 wall words, 1 air word");
            result.Pass(DiagnosticsSelfTest.NameOcclusion, "8/24 stays, 9/24 docks");
            result.Pass(DiagnosticsSelfTest.NameHudGaps, "middle word docked, 0 gaps");
            result.Pass(DiagnosticsSelfTest.NameTiming, "media session, offset +0.0 s");
            result.Pass(DiagnosticsSelfTest.NameControl, "control\\status.txt read");
            return result;
        }

        private static List<MediaSessionCandidate> BuildPickerCandidates()
        {
            return new List<MediaSessionCandidate>
            {
                new MediaSessionCandidate
                {
                    Id = "chrome.exe", Title = "Get Lucky (Official Video)", Artist = "Daft Punk",
                    Playing = true
                },
                new MediaSessionCandidate
                {
                    Id = "Spotify.exe", Title = "Pumped Up Kicks", Artist = "Foster The People",
                    Playing = true
                },
                new MediaSessionCandidate
                {
                    Id = "MusicBee.exe", Title = "Some Other Song", Artist = "Some Artist",
                    Playing = false
                },
                new MediaSessionCandidate
                {
                    Id = "vlc.exe", Title = "Another Song", Artist = "Another Artist",
                    Playing = false
                }
            };
        }

        private static void MeasureReport(DiagnosticsResult result, DateTime when,
            out double median, out double p99, out long allocP99)
        {
            const int samples = 1200;
            var times = new List<double>(samples);
            var allocs = new List<double>(samples);
            for (var i = 0; i < samples; i++)
            {
                var a0 = GC.GetAllocatedBytesForCurrentThread();
                var started = Stopwatch.GetTimestamp();
                var text = DiagnosticsReportFile.BuildText(result, "1.106.0",
                    "An Artist - A Song", "YouTube (Chrome) - media session, position live",
                    "numpad 1: no lyrics found for this song", when);
                times.Add((Stopwatch.GetTimestamp() - started) * 1000.0 / Stopwatch.Frequency);
                allocs.Add(GC.GetAllocatedBytesForCurrentThread() - a0);
                if (text.Length == 0)
                {
                    throw new InvalidOperationException("empty report text");
                }
            }

            median = Percentile(times, 0.50);
            p99 = Percentile(times, 0.99);
            allocP99 = (long)Percentile(allocs, 0.99);
        }

        private static void MeasurePicker(IList<MediaSessionCandidate> candidates,
            out double median, out double p99, out long allocP99)
        {
            const int samples = 2000;
            var picker = new MediaSessionPicker();
            var times = new List<double>(samples);
            var allocs = new List<double>(samples);
            for (var i = 0; i < samples; i++)
            {
                var a0 = GC.GetAllocatedBytesForCurrentThread();
                var started = Stopwatch.GetTimestamp();
                var choice = picker.Choose(candidates);
                times.Add((Stopwatch.GetTimestamp() - started) * 1000.0 / Stopwatch.Frequency);
                allocs.Add(GC.GetAllocatedBytesForCurrentThread() - a0);
                if (choice < 0)
                {
                    throw new InvalidOperationException("no media session chosen");
                }
            }

            median = Percentile(times, 0.50);
            p99 = Percentile(times, 0.99);
            allocP99 = (long)Percentile(allocs, 0.99);
        }

        private static void MeasureOcclusion(out double median, out double p99)
        {
            const int words = 12;
            const int ticks = 1500;
            var world = new CountingWorld();
            var latches = new HudOcclusionLatch[words];
            for (var i = 0; i < words; i++)
            {
                latches[i] = new HudOcclusionLatch();
            }

            var times = new List<double>(ticks);
            for (var t = 0; t < ticks; t++)
            {
                for (var i = 0; i < words; i++)
                {
                    latches[i].Reset();
                }

                var started = Stopwatch.GetTimestamp();
                for (var i = 0; i < words; i++)
                {
                    int blocked;
                    int total;
                    var docked = HudOcclusion.TooOccluded(new Vec3(0, 1.7, 0),
                        new Vec3(1.0 + i * 0.2, 2.0, 4.0), new Vec3(1, 0, 0),
                        new Vec3(0, 1, 0), 0.8, 0.35, world, out blocked, out total);
                    latches[i].Consider(docked);
                }

                times.Add((Stopwatch.GetTimestamp() - started) * 1000.0 / Stopwatch.Frequency);
            }

            median = Percentile(times, 0.50);
            p99 = Percentile(times, 0.99);
        }

        private static void MeasureGapFill(out double median, out double p99)
        {
            const int ticks = 2500;
            var items = new List<HudDockItem>(12);
            for (var i = 0; i < 12; i++)
            {
                items.Add(new HudDockItem { Tag = i });
            }

            var into = new List<HudDockItem>(4);
            var times = new List<double>(ticks);
            for (var t = 0; t < ticks; t++)
            {
                var started = Stopwatch.GetTimestamp();
                for (var i = 0; i < items.Count; i++)
                {
                    var item = items[i];
                    item.Line = 1;
                    item.WordStart = i;
                    item.WordEnd = i;
                    item.FirstWord = 0;
                    item.ShowAt = i;
                    item.Active = true;
                    item.Fading = false;
                    item.Docked = i == 0 || i == items.Count - 1;
                }

                HudDockBoard.FillGaps(items, 1, into);
                times.Add((Stopwatch.GetTimestamp() - started) * 1000.0 / Stopwatch.Frequency);
            }

            median = Percentile(times, 0.50);
            p99 = Percentile(times, 0.99);
        }

        private static void MeasureFormat(ControlStatus status, out double median, out double p99,
            out long allocP99)
        {
            const int samples = 1200;
            var sb = new StringBuilder(1024);
            var times = new List<double>(samples);
            var allocs = new List<double>(samples);
            for (var i = 0; i < samples; i++)
            {
                var a0 = GC.GetAllocatedBytesForCurrentThread();
                var started = Stopwatch.GetTimestamp();
                ControlProtocol.FormatStatus(status, sb);
                var text = sb.ToString();
                times.Add((Stopwatch.GetTimestamp() - started) * 1000.0 / Stopwatch.Frequency);
                allocs.Add(GC.GetAllocatedBytesForCurrentThread() - a0);
                if (text.Length == 0)
                {
                    throw new InvalidOperationException("empty status text");
                }
            }

            median = Percentile(times, 0.50);
            p99 = Percentile(times, 0.99);
            allocP99 = (long)Percentile(allocs, 0.99);
        }

        private static void MeasureEmptyFolderLookup(string commandsFolder, string presencePath,
            out double median, out double p99)
        {
            const int samples = 500;
            var times = new List<double>(samples);
            for (var i = 0; i < samples; i++)
            {
                var started = Stopwatch.GetTimestamp();
                Directory.GetFiles(commandsFolder, "*.tmp");
                File.Exists(presencePath);
                Directory.GetFiles(commandsFolder, "*.cmd");
                times.Add((Stopwatch.GetTimestamp() - started) * 1000.0 / Stopwatch.Frequency);
            }

            median = Percentile(times, 0.50);
            p99 = Percentile(times, 0.99);
        }

        private static void MeasurePoll(ControlBridge bridge, Func<ControlCommand, bool> apply,
            Action<string> note, ref double clock, out double median, out double p99, out long allocP99)
        {
            const int samples = 500;
            var times = new List<double>(samples);
            var allocs = new List<double>(samples);
            for (var i = 0; i < samples; i++)
            {
                clock += 0.25;
                var a0 = GC.GetAllocatedBytesForCurrentThread();
                var started = Stopwatch.GetTimestamp();
                bridge.Tick(clock, null, apply, note);
                times.Add((Stopwatch.GetTimestamp() - started) * 1000.0 / Stopwatch.Frequency);
                allocs.Add(GC.GetAllocatedBytesForCurrentThread() - a0);
            }

            median = Percentile(times, 0.50);
            p99 = Percentile(times, 0.99);
            allocP99 = (long)Percentile(allocs, 0.99);
        }

        private static void MeasureStatusTick(ControlBridge bridge, Func<ControlStatus> build,
            Func<ControlCommand, bool> apply, Action<string> note, ref double clock,
            out double median, out double p99, out long allocP99)
        {
            const int samples = 300;
            var times = new List<double>(samples);
            var allocs = new List<double>(samples);
            for (var i = 0; i < samples; i++)
            {
                clock += 0.25;
                var a0 = GC.GetAllocatedBytesForCurrentThread();
                var started = Stopwatch.GetTimestamp();
                bridge.Tick(clock, build, apply, note);
                times.Add((Stopwatch.GetTimestamp() - started) * 1000.0 / Stopwatch.Frequency);
                allocs.Add(GC.GetAllocatedBytesForCurrentThread() - a0);
            }

            median = Percentile(times, 0.50);
            p99 = Percentile(times, 0.99);
            allocP99 = (long)Percentile(allocs, 0.99);
        }

        private static void WaitForStatus(string root, double updatedUnix, int timeoutMs)
        {
            var path = Path.Combine(root, "control", ControlProtocol.StatusFileName);
            var watch = Stopwatch.StartNew();
            while (watch.ElapsedMilliseconds < timeoutMs)
            {
                try
                {
                    if (File.Exists(path))
                    {
                        var text = File.ReadAllText(path);
                        ControlStatus status;
                        string problem;
                        if (ControlProtocol.TryParseStatus(text, out status, out problem) &&
                            Math.Abs(status.UpdatedUnix - updatedUnix) < 0.01)
                        {
                            return;
                        }
                    }
                }
                catch (IOException)
                {
                    // The writer is replacing the file; look again.
                }
                catch (UnauthorizedAccessException)
                {
                    // The writer is replacing the file; look again.
                }

                Thread.Sleep(2);
            }
        }

        private static ControlStatus BuildStatus(int offset)
        {
            return new ControlStatus
            {
                Version = "1.71.0",
                UpdatedUnix = 1000.0 + offset,
                Song = "An Artist - A Song",
                Source = "YouTube",
                SourceDetail = "Chrome | listening",
                HasPosition = true,
                Position = 12.34,
                Duration = 200.0,
                Playing = true,
                LyricLine = "We can burn brighter than the sun",
                WatcherRunning = true,
                Listening = true,
                WordHeight = 0.35,
                MaxVisibleWords = 12,
                MaxDistance = 200.0,
                FadeOut = 1.2,
                TubeThickness = 0.032,
                GlowStrength = 1.0,
                LookQuality = "Normal",
                Preset = "Medium",
                OffsetLabel = "+0.0 s",
                Colour = "#ffffff",
                LastError = "numpad 1: no lyrics found for this song",
                StatusMessage = "lyrics ready"
            };
        }

        private static int ReferenceBlocked(Vec3 camPos, Vec3 centre, Vec3 right, Vec3 up,
            double width, double height, IHudOcclusion world)
        {
            var blocked = 0;
            var w = Math.Max(0.05, width);
            var h = Math.Max(0.001, height);
            for (var r = 0; r < 4; r++)
            {
                for (var c = 0; c < 6; c++)
                {
                    var fx = (c + 0.5) / 6.0 - 0.5;
                    var fy = (r + 0.5) / 4.0 - 0.5;
                    var probe = centre + right * (fx * w) + up * (fy * h);
                    var to = probe - camPos;
                    var dist = to.Length;
                    if (dist <= 0.5)
                    {
                        continue;
                    }

                    var direction = to * (1.0 / dist);
                    var maxDistance = dist - 0.25;
                    if (maxDistance > 0.0 && world.Blocked(camPos, direction, maxDistance))
                    {
                        blocked++;
                    }
                }
            }

            return blocked;
        }

        private static bool ReferenceFillGaps(IList<HudDockItem> items, int line,
            IList<HudDockItem> into)
        {
            into.Clear();
            for (var pass = 0; pass < 4; pass++)
            {
                var start = int.MaxValue;
                var end = int.MinValue;
                for (var i = 0; i < items.Count; i++)
                {
                    var item = items[i];
                    if (item == null || !item.Active || !item.Docked || item.Line != line)
                    {
                        continue;
                    }

                    if (item.WordStart < start)
                    {
                        start = item.WordStart;
                    }

                    if (item.WordEnd > end)
                    {
                        end = item.WordEnd;
                    }
                }

                if (start > end)
                {
                    break;
                }

                var before = into.Count;
                for (var i = 0; i < items.Count; i++)
                {
                    var item = items[i];
                    if (item == null || !item.Active || item.Fading || item.Docked ||
                        item.Line != line)
                    {
                        continue;
                    }

                    if (HudDockRules.IntersectsSpan(item.WordStart, item.WordEnd, start, end))
                    {
                        item.Docked = true;
                        into.Add(item);
                    }
                }

                if (into.Count == before)
                {
                    break;
                }
            }

            if (into.Count == 0)
            {
                return false;
            }

            var list = into as List<HudDockItem>;
            if (list != null)
            {
                list.Sort(CompareHud);
            }

            return true;
        }

        private static int CompareHud(HudDockItem a, HudDockItem b)
        {
            var byWord = a.WordStart.CompareTo(b.WordStart);
            if (byWord != 0)
            {
                return byWord;
            }

            var byFirst = a.FirstWord.CompareTo(b.FirstWord);
            return byFirst != 0 ? byFirst : a.ShowAt.CompareTo(b.ShowAt);
        }

        private static List<HudDockItem> Clone(IList<HudDockItem> items)
        {
            var copy = new List<HudDockItem>(items.Count);
            for (var i = 0; i < items.Count; i++)
            {
                var item = items[i];
                copy.Add(new HudDockItem
                {
                    Line = item.Line,
                    WordStart = item.WordStart,
                    WordEnd = item.WordEnd,
                    FirstWord = item.FirstWord,
                    ShowAt = item.ShowAt,
                    Active = item.Active,
                    Fading = item.Fading,
                    Docked = item.Docked,
                    Tag = item.Tag
                });
            }

            return copy;
        }

        private static double NextRange(Lcg rng, double low, double high)
        {
            return low + (high - low) * rng.NextDouble();
        }

        private static double Percentile(List<double> values, double p)
        {
            if (values.Count == 0)
            {
                return 0.0;
            }

            var sorted = new List<double>(values);
            sorted.Sort();
            var index = (int)Math.Ceiling(p * sorted.Count) - 1;
            if (index < 0)
            {
                index = 0;
            }

            if (index >= sorted.Count)
            {
                index = sorted.Count - 1;
            }

            return sorted[index];
        }

        private sealed class Lcg
        {
            private uint _state;

            public Lcg(uint seed)
            {
                _state = seed == 0 ? 1u : seed;
            }

            public double NextDouble()
            {
                _state = _state * 1664525u + 1013904223u;
                return (_state >> 8) / 16777216.0;
            }
        }
    }
}
