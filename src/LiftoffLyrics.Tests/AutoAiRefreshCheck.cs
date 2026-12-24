using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.161.16: offline checks for the automatic AI emphasis option (companion app)
    /// and the automatic song refresh (plugin). No network is used: the Groq call is
    /// replaced by the test hook in EmphasisAi.
    /// </summary>
    internal static class AutoAiRefreshCheck
    {
        private const string LrcOne =
            "[ti:Ai Auto Song]\n[ar:Auto Artist]\n" +
            "[00:01.00]<00:01.00>Shining <00:01.40>lights <00:01.80>above\n" +
            "[00:04.00]<00:04.00>Calling <00:04.50>out <00:05.00>tonight\n" +
            "[00:08.00]<00:08.00>Thunder <00:08.50>rolls <00:09.00>again\n";

        private const string LrcTwo =
            "[ti:Ai Auto Song]\n[ar:Auto Artist]\n" +
            "[00:01.00]<00:01.00>Shining <00:01.40>lights <00:01.80>above\n" +
            "[00:04.00]<00:04.00>Calling <00:04.50>out <00:05.00>tonight\n" +
            "[00:08.00]<00:08.00>Thunder <00:08.50>rolls <00:09.00>again\n" +
            "[00:12.00]<00:12.00>Brighter <00:12.50>now <00:13.00>forever\n";

        public static void Run()
        {
            Program.Section("auto AI emphasis and auto refresh (1.161.16): option on/off, no key, lyric/audio change, no repeat, no frame cost, one log line");
            var root = TempFolder("autoai");
            try
            {
                CheckOptionAndWiring();
                CheckOptionOff(root);
                CheckOptionOnAndNoRepeat(root);
                CheckNoKey(root);
                CheckNetworkAndRejectedAnswer(root);
                CheckLyricChangeWhilePlaying(root);
                CheckEmphasisChangeAndSavedData(root);
                CheckAudioReplaced(root);
                CheckBackgroundWorker(root);
                CheckNoFrameCostAndLogLines(root);
            }
            finally
            {
                DeleteFolder(root);
            }
        }

        // ------------------------------------------------------------ option on / off

        private static void CheckOptionAndWiring()
        {
            var defaultStatus = new ControlStatus();
            var defaultText = ControlProtocol.FormatStatus(defaultStatus);
            ControlStatus parsedDefault;
            string problem;
            var defaultParseOk = ControlProtocol.TryParseStatus(defaultText, out parsedDefault, out problem);
            var onStatus = new ControlStatus { AiEmphasis = true, AiEmphasisAuto = true };
            var onText = ControlProtocol.FormatStatus(onStatus);
            ControlStatus parsedOn;
            var onParseOk = ControlProtocol.TryParseStatus(onText, out parsedOn, out problem);

            var settings = Read("src", "LiftoffLyrics", "Settings.cs");
            var runtime = Read("src", "LiftoffLyrics", "LyricRuntime.cs");
            var protocol = Read("src", "LiftoffLyrics.Core", "ControlProtocol.cs");
            var form = Read("app", "LiftoffLyricsControl", "MainForm.cs");
            var program = Read("app", "LiftoffLyricsControl", "Program.cs");
            var plugin = Read("src", "LiftoffLyrics", "Plugin.cs");
            var headless = Read("app", "LiftoffLyricsControl", "HeadlessProgram.cs");

            var setOnOk = ControlSettings.TryParseSet(ControlSettings.AiEmphasisAutoKey, "on",
                out var setOn, out problem) && setOn != null && setOn.BoolValue;
            var setOffOk = ControlSettings.TryParseSet(ControlSettings.AiEmphasisAutoKey, "off",
                out var setOff, out problem) && setOff != null && !setOff.BoolValue;
            var badOk = !ControlSettings.TryParseSet(ControlSettings.AiEmphasisAutoKey, "loud",
                out var badSet, out problem);

            Program.Check(ControlSettings.AiEmphasisDefault == false &&
                          ControlSettings.AiEmphasisAutoDefault == false &&
                          ControlSettings.AiEmphasisAutoKey == "ai_emphasis_auto" &&
                          defaultStatus.AiEmphasisAuto == false && defaultParseOk && parsedDefault != null &&
                          !parsedDefault.AiEmphasisAuto &&
                          defaultText.IndexOf("ai_emphasis_auto=on", StringComparison.Ordinal) < 0 &&
                          onParseOk && parsedOn != null && parsedOn.AiEmphasisAuto && parsedOn.AiEmphasis &&
                          onText.IndexOf("ai_emphasis_auto=on", StringComparison.Ordinal) >= 0 &&
                          setOnOk && setOffOk && badOk &&
                          settings.Contains("config.Bind(style, \"AI emphasis automatic\", false") &&
                          protocol.Contains("public bool AiEmphasisAuto = ControlSettings.AiEmphasisAutoDefault;"),
                "auto AI is off by default in config, app and status; on round-trips through ai_emphasis_auto=on and off stays the default");

            Program.Check(form.Contains("\"Add AI emphasis automatically (default off)\"") &&
                          form.Contains("ControlSettings.AiEmphasisAutoKey") &&
                          form.Contains("_chkAiAuto.Checked = ControlSettings.AiEmphasisAutoDefault") &&
                          form.Contains("_chkAiAuto.Checked = status.AiEmphasisAuto") &&
                          form.Contains("if (!_lastStatus.AiEmphasis || !_lastStatus.AiEmphasisAuto)") &&
                          form.Contains("SyncAutoMode(status);") && form.Contains("StepAutoAi();") &&
                          form.Contains("AutoAiPlan.LogLine(text)") &&
                          form.Contains("ControlProtocol.Note") &&
                          form.Contains("new Thread(delegate()") && form.Contains("worker.IsBackground = true") &&
                          form.Contains("BeginInvoke(show)") &&
                          form.Contains("AutoAiPlan.RunKeyPath") && form.Contains("StartHiddenMode()") &&
                          form.Contains("ShowInTray();") &&
                          program.Contains("--background") && program.Contains("form.StartHiddenMode();") &&
                          runtime.Contains("case ControlSettings.AiEmphasisAutoKey:") &&
                          runtime.Contains("SafeLogInfo(\"Control: AI emphasis automatic \"") &&
                          runtime.Contains("case ControlProtocol.Note:") &&
                          runtime.Contains("SafeLogInfo(OneLine(command.Value, 180))") &&
                          form.IndexOf("EmphasisAi.MakeMarksFromFile(", StringComparison.Ordinal) ==
                          form.LastIndexOf("EmphasisAi.MakeMarksFromFile(", StringComparison.Ordinal) &&
                          runtime.IndexOf("EmphasisAi", StringComparison.Ordinal) < 0 &&
                          plugin.IndexOf("EmphasisAi", StringComparison.Ordinal) < 0 &&
                          headless.IndexOf("EmphasisAi", StringComparison.Ordinal) < 0 &&
                          plugin.IndexOf("api.groq.com", StringComparison.Ordinal) < 0 &&
                          runtime.IndexOf("api.groq.com", StringComparison.Ordinal) < 0,
                "the companion app has the auto option, runs the single AI call on a background thread and logs one Note; the plugin never calls Groq");
        }

        // ------------------------------------------------------------ option off

        private static void CheckOptionOff(string root)
        {
            var oldPost = EmphasisAi.Post;
            var oldAppData = Environment.GetEnvironmentVariable("APPDATA");
            var calls = 0;
            var logLines = 0;
            try
            {
                Environment.SetEnvironmentVariable("APPDATA", Path.Combine(root, "appdata-none"));
                EmphasisAi.Post = delegate(string url, string key, string body, out string response, out string error)
                {
                    calls++;
                    response = string.Empty;
                    error = "network error";
                    return false;
                };
                var path = Path.Combine(root, "Off Song.lrc");
                File.WriteAllText(path, LrcOne, new UTF8Encoding(false));
                var gate = new AutoAiGate();
                var stamp = AutoRefreshFiles.Stamp(path);
                var autoOff = gate.ShouldRun(path, stamp, true, false, false);
                var aiOff = gate.ShouldRun(path, stamp, false, true, false);
                if (autoOff || aiOff)
                {
                    logLines++;
                    EmphasisAi.MakeMarksFromFile(path, out var unused);
                }

                Program.Check(!autoOff && !aiOff && calls == 0 && logLines == 0 &&
                              !File.Exists(EmphasisExport.JsonPathFor(path)) &&
                              !File.Exists(EmphasisExport.TxtPathFor(path)),
                    "option off (auto off or AI emphasis off): the gate does no work, no Groq call is made, no .emph file is written and no auto log line is made");
            }
            finally
            {
                EmphasisAi.Post = oldPost;
                Environment.SetEnvironmentVariable("APPDATA", oldAppData);
            }
        }

        // ------------------------------------------------------------ option on, same song twice

        private static void CheckOptionOnAndNoRepeat(string root)
        {
            var oldPost = EmphasisAi.Post;
            var oldAppData = Environment.GetEnvironmentVariable("APPDATA");
            var keyFolder = Path.Combine(root, "appdata-key");
            Directory.CreateDirectory(Path.Combine(keyFolder, "LiftoffLyrics"));
            const string keyText = "test-auto-key-abcdef";
            File.WriteAllText(Path.Combine(keyFolder, "LiftoffLyrics", "groq.key"), keyText + "\n");
            var calls = 0;
            var logLines = 0;
            var logText = new StringBuilder();
            try
            {
                Environment.SetEnvironmentVariable("APPDATA", keyFolder);
                var markJson = "{\"marks\":[{\"line\":0,\"word\":0,\"time\":1.0,\"effect\":\"glow\",\"reason\":\"hook\",\"hue\":0}]}";
                var responseBody = "{\"choices\":[{\"message\":{\"content\":" + SimpleJson.Escape(markJson) + "}}]}";
                EmphasisAi.Post = delegate(string url, string key, string body, out string response, out string error)
                {
                    calls++;
                    response = responseBody;
                    error = string.Empty;
                    return true;
                };
                var path = Path.Combine(root, "On Song.lrc");
                File.WriteAllText(path, LrcOne, new UTF8Encoding(false));
                var gate = new AutoAiGate();
                var stamp = AutoRefreshFiles.Stamp(path);
                var savedBefore = EmphasisAi.HasSavedMarks(path);
                var firstRun = gate.ShouldRun(path, stamp, true, true, savedBefore);
                var firstOk = false;
                var firstMessage = string.Empty;
                if (firstRun)
                {
                    logLines++;
                    firstOk = EmphasisAi.MakeMarksFromFile(path, out firstMessage);
                    logText.AppendLine(AutoAiPlan.LogLine(firstMessage));
                }

                var jsonPath = EmphasisExport.JsonPathFor(path);
                var txtPath = EmphasisExport.TxtPathFor(path);
                var jsonAfter = File.Exists(jsonPath) ? File.ReadAllText(jsonPath) : string.Empty;
                var txtAfter = File.Exists(txtPath) ? File.ReadAllText(txtPath) : string.Empty;
                var track = LyricFormat.Parse(LrcOne, path, 3.4);
                track.SourcePath = path;
                var read = EmphasisFile.LoadForTrack(track, path);

                // The same song twice in a row with no change: no new call, no new line, no file write.
                var secondRun = gate.ShouldRun(path, stamp, true, true, EmphasisAi.HasSavedMarks(path));
                if (secondRun)
                {
                    logLines++;
                    EmphasisAi.MakeMarksFromFile(path, out var unused);
                }

                // A fresh app start also skips a song that already has a saved AI file.
                var freshGate = new AutoAiGate();
                var freshRun = freshGate.ShouldRun(path, stamp, true, true, EmphasisAi.HasSavedMarks(path));
                if (freshRun)
                {
                    logLines++;
                    EmphasisAi.MakeMarksFromFile(path, out var unused);
                }

                var line = AutoAiPlan.LogLine(firstMessage);
                Program.Check(firstRun && firstOk && calls == 1 && logLines == 1 &&
                              !savedBefore && EmphasisAi.HasSavedMarks(path) &&
                              read.Found && read.Valid && read.Source == "ai" &&
                              track.Emphasis.At(0, 0).Fx == EmphasisFx.Glow &&
                              File.Exists(jsonPath) && File.Exists(txtPath) &&
                              File.ReadAllText(jsonPath) == jsonAfter && File.ReadAllText(txtPath) == txtAfter &&
                              !secondRun && !freshRun && calls == 1 &&
                              !jsonAfter.Contains(keyText) && !txtAfter.Contains(keyText) &&
                              firstMessage.IndexOf(keyText, StringComparison.Ordinal) < 0 &&
                              PlainLine(line, AutoAiPlan.LogPrefix),
                    "option on: one Groq call adds the AI emphasis, the song loads it, and the same song twice in a row (or a fresh start with the saved file) does no work and adds no log line");
            }
            finally
            {
                EmphasisAi.Post = oldPost;
                Environment.SetEnvironmentVariable("APPDATA", oldAppData);
            }
        }

        // ------------------------------------------------------------ no key

        private static void CheckNoKey(string root)
        {
            var oldPost = EmphasisAi.Post;
            var oldAppData = Environment.GetEnvironmentVariable("APPDATA");
            var calls = 0;
            var logLines = 0;
            try
            {
                Environment.SetEnvironmentVariable("APPDATA", Path.Combine(root, "appdata-empty-auto"));
                EmphasisAi.Post = delegate(string url, string key, string body, out string response, out string error)
                {
                    calls++;
                    response = string.Empty;
                    error = "network error";
                    return false;
                };
                var path = Path.Combine(root, "No Key Auto Song.lrc");
                File.WriteAllText(path, LrcOne, new UTF8Encoding(false));
                var gate = new AutoAiGate();
                var stamp = AutoRefreshFiles.Stamp(path);
                var run = gate.ShouldRun(path, stamp, true, true, false);
                var message = string.Empty;
                var ok = true;
                if (run)
                {
                    logLines++;
                    ok = EmphasisAi.MakeMarksFromFile(path, out message);
                }

                var line = AutoAiPlan.LogLine(message);
                var track = LyricFormat.Parse(LrcOne, path, 3.4);
                track.SourcePath = path;
                var read = EmphasisFile.LoadForTrack(track, path);
                var plan = Emphasis.For(track);
                var repeat = gate.ShouldRun(path, stamp, true, true, EmphasisAi.HasSavedMarks(path));
                if (repeat)
                {
                    logLines++;
                }

                Program.Check(run && !ok && calls == 0 && logLines == 1 && !repeat &&
                              message.IndexOf("No Groq key", StringComparison.Ordinal) >= 0 &&
                              message.IndexOf("rule-based emphasis", StringComparison.Ordinal) >= 0 &&
                              !File.Exists(EmphasisExport.JsonPathFor(path)) &&
                              !File.Exists(EmphasisExport.TxtPathFor(path)) &&
                              !read.Found && plan != null && plan.Source == "rules" &&
                              PlainLine(line, AutoAiPlan.LogPrefix) &&
                              line.IndexOf("No Groq key", StringComparison.Ordinal) >= 0 &&
                              line.Length <= 220,
                    "auto AI with no Groq key: no network call, no .emph file, rule-based emphasis stays, the same song is not retried, and exactly one plain log line is made");
            }
            finally
            {
                EmphasisAi.Post = oldPost;
                Environment.SetEnvironmentVariable("APPDATA", oldAppData);
            }
        }

        // ------------------------------------------------------------ network down / rejected answer

        private static void CheckNetworkAndRejectedAnswer(string root)
        {
            var oldPost = EmphasisAi.Post;
            var oldAppData = Environment.GetEnvironmentVariable("APPDATA");
            var keyFolder = Path.Combine(root, "appdata-key");
            var lines = new List<string>();
            var calls = 0;
            var networkOk = false;
            var rejectedOk = false;
            try
            {
                Environment.SetEnvironmentVariable("APPDATA", keyFolder);
                var networkPath = Path.Combine(root, "Network Down Song.lrc");
                File.WriteAllText(networkPath, LrcOne, new UTF8Encoding(false));
                var networkGate = new AutoAiGate();
                var networkStamp = AutoRefreshFiles.Stamp(networkPath);
                if (networkGate.ShouldRun(networkPath, networkStamp, true, true, false))
                {
                    EmphasisAi.Post = delegate(string url, string key, string body, out string response, out string error)
                    {
                        calls++;
                        response = string.Empty;
                        error = "network error";
                        return false;
                    };
                    var ok = EmphasisAi.MakeMarksFromFile(networkPath, out var message);
                    lines.Add(AutoAiPlan.LogLine(message));
                    var repeat = networkGate.ShouldRun(networkPath, networkStamp, true, true, false);
                    networkOk = !ok && !repeat &&
                                message.IndexOf("rule-based emphasis", StringComparison.Ordinal) >= 0 &&
                                !File.Exists(EmphasisExport.JsonPathFor(networkPath)) &&
                                !File.Exists(EmphasisExport.TxtPathFor(networkPath)) &&
                                PlainLine(lines[lines.Count - 1], AutoAiPlan.LogPrefix);
                }

                var rejectedPath = Path.Combine(root, "Rejected Answer Song.lrc");
                File.WriteAllText(rejectedPath, LrcOne, new UTF8Encoding(false));
                var rejectedGate = new AutoAiGate();
                var rejectedStamp = AutoRefreshFiles.Stamp(rejectedPath);
                if (rejectedGate.ShouldRun(rejectedPath, rejectedStamp, true, true, false))
                {
                    EmphasisAi.Post = delegate(string url, string key, string body, out string response, out string error)
                    {
                        calls++;
                        response = "{\"choices\":[{\"message\":{\"content\":\"{\\\"marks\\\":[]}\"}}]}";
                        error = string.Empty;
                        return true;
                    };
                    var ok = EmphasisAi.MakeMarksFromFile(rejectedPath, out var message);
                    lines.Add(AutoAiPlan.LogLine(message));
                    var repeat = rejectedGate.ShouldRun(rejectedPath, rejectedStamp, true, true, false);
                    rejectedOk = !ok && !repeat &&
                                 message.IndexOf("rule-based emphasis", StringComparison.Ordinal) >= 0 &&
                                 !File.Exists(EmphasisExport.JsonPathFor(rejectedPath)) &&
                                 !File.Exists(EmphasisExport.TxtPathFor(rejectedPath)) &&
                                 PlainLine(lines[lines.Count - 1], AutoAiPlan.LogPrefix);
                }

                Program.Check(calls == 2 && lines.Count == 2 && networkOk && rejectedOk &&
                              !lines[0].Contains("\n") && !lines[1].Contains("\n"),
                    "auto AI with the network down or a rejected (no marks) answer: no .emph file, rule-based emphasis stays, and one plain log line per case");
            }
            finally
            {
                EmphasisAi.Post = oldPost;
                Environment.SetEnvironmentVariable("APPDATA", oldAppData);
            }
        }

        // ------------------------------------------------------------ lyric file changes while it plays

        private static void CheckLyricChangeWhilePlaying(string root)
        {
            var work = Path.Combine(root, "refresh-lyric");
            Directory.CreateDirectory(work);
            var lyricPath = Path.Combine(work, "Auto Refresh - Song.lrc");
            var audioPath = Path.Combine(work, "Auto Refresh - Song.ogg");
            File.WriteAllText(lyricPath, LrcOne, new UTF8Encoding(false));
            File.WriteAllBytes(audioPath, new byte[] { 1, 2, 3, 4 });

            var watcher = new AutoRefreshWatcher(500);
            watcher.SetTarget("auto refresh|song", lyricPath, audioPath, 3.4);
            var baselineOne = watcher.PollOnce();
            var baselineTwo = watcher.PollOnce();
            AutoRefreshResult noResult;
            var quiet = !watcher.TryTake(out noResult) && watcher.ResultsBuilt == 0;

            // The file is written again while the song plays.
            File.WriteAllText(lyricPath, LrcTwo, new UTF8Encoding(false));
            File.SetLastWriteTimeUtc(lyricPath, DateTime.UtcNow.AddSeconds(4));
            var armed = watcher.PollOnce();
            var fired = watcher.PollOnce();
            AutoRefreshResult result;
            var taken = watcher.TryTake(out result);
            var afterOne = watcher.PollOnce();
            AutoRefreshResult again;
            var noRepeat = !watcher.TryTake(out again) && watcher.ResultsBuilt == 1;
            var resultOk = taken && result != null && result.Kind == AutoRefreshKind.Lyric &&
                           result.SongKey == "auto refresh|song" &&
                           string.Equals(result.LyricPath, lyricPath, StringComparison.Ordinal) &&
                           result.Track != null && result.Track.Count >= 4 &&
                           result.Track.Emphasis != null &&
                           PlainLine(result.LogLine, "Auto refresh:") &&
                           result.LogLine.IndexOf("lyric file changed", StringComparison.Ordinal) >= 0 &&
                           result.LogLine.IndexOf("Auto Refresh - Song.lrc", StringComparison.Ordinal) >= 0 &&
                           result.LogLine.IndexOf(work, StringComparison.Ordinal) < 0;

            // The conductor takes the new track for the same song without changing the song key.
            var conductor = new LyricConductor();
            conductor.FindLyrics = delegate(string artist, string title) { return null; };
            conductor.RequestLookup = delegate(string artist, string title) { };
            var snapshot = new NowPlayingSnapshot
            {
                Artist = "Auto Refresh", Title = "Song", Position = 1.0, Duration = 30.0,
                Playing = true, HasPosition = true, UpdatedUnix = 1000.0
            };
            conductor.Poll(snapshot, 1000.0, 1.0, 0.016);
            var firstTrack = LyricFormat.Parse(LrcOne, lyricPath, 3.4);
            firstTrack.SourcePath = lyricPath;
            var firstDeliver = conductor.Deliver("Auto Refresh", "Song", firstTrack);
            var keyBefore = conductor.SongKey;
            var secondDeliver = result != null && result.Track != null &&
                                conductor.Deliver(conductor.Artist, conductor.Title, result.Track);

            Program.Check(!baselineOne && !baselineTwo && quiet && !armed && fired && resultOk &&
                          !afterOne && noRepeat &&
                          firstDeliver && secondDeliver && keyBefore == conductor.SongKey &&
                          ReferenceEquals(conductor.Track, result.Track),
                "lyric file changes while the song plays: the watcher needs two equal reads, builds the new words once with emphasis, the conductor uses them for the same song, and no work repeats");

            watcher.Dispose();
        }

        // ------------------------------------------------------------ emphasis changes + saved data stays

        private static void CheckEmphasisChangeAndSavedData(string root)
        {
            var work = Path.Combine(root, "refresh-emphasis");
            Directory.CreateDirectory(work);
            var lyricPath = Path.Combine(work, "Keep Song.lrc");
            var audioPath = Path.Combine(work, "Keep Song.ogg");
            File.WriteAllText(lyricPath, LrcOne, new UTF8Encoding(false));
            File.WriteAllBytes(audioPath, new byte[] { 5, 6, 7, 8 });
            var spotsPath = Path.Combine(work, "spots.json");
            var lookPath = Path.Combine(work, "look.json");
            const string spotsText = "{\"song\":\"keep\",\"spot\":[1.0,2.0,3.0]}\n";
            const string lookText = "{\"song\":\"keep\",\"style\":\"Neon\"}\n";
            File.WriteAllText(spotsPath, spotsText);
            File.WriteAllText(lookPath, lookText);
            var spotsStamp = AutoRefreshFiles.Stamp(spotsPath);
            var lookStamp = AutoRefreshFiles.Stamp(lookPath);

            var watcher = new AutoRefreshWatcher(500);
            watcher.SetTarget("keep|song", lyricPath, audioPath, 3.4);
            watcher.PollOnce();
            watcher.PollOnce();

            var track = LyricFormat.Parse(LrcOne, lyricPath, 3.4);
            track.SourcePath = lyricPath;
            var entries = new List<EmphasisEntry>
            {
                new EmphasisEntry
                {
                    Line = 0, Word = 0, Time = 1.0, Text = "Shining", Effect = "glow",
                    Fx = EmphasisFx.Glow, Reason = "hook", Hue = 0
                }
            };
            var jsonPath = EmphasisExport.JsonPathFor(lyricPath);
            File.WriteAllText(jsonPath, EmphasisExport.BuildJson("Keep Song", "Auto Artist", "Keep Song",
                "ai", EmphasisAi.Model, entries), new UTF8Encoding(false));
            File.SetLastWriteTimeUtc(jsonPath, DateTime.UtcNow.AddSeconds(4));
            var armed = watcher.PollOnce();
            var fired = watcher.PollOnce();
            AutoRefreshResult result;
            var taken = watcher.TryTake(out result);
            var after = watcher.PollOnce();
            AutoRefreshResult repeat;
            var noRepeat = !watcher.TryTake(out repeat) && watcher.ResultsBuilt == 1;

            var runtime = Read("src", "LiftoffLyrics", "LyricRuntime.cs");
            var stepStart = runtime.IndexOf("private void StepAutoRefresh(double now, bool useLocal)",
                StringComparison.Ordinal);
            var stepEnd = stepStart >= 0
                ? runtime.IndexOf("private void ", stepStart + 10, StringComparison.Ordinal)
                : -1;
            var stepBody = stepStart >= 0 && stepEnd > stepStart
                ? runtime.Substring(stepStart, stepEnd - stepStart)
                : string.Empty;
            var keepOk = File.ReadAllText(spotsPath) == spotsText &&
                         File.ReadAllText(lookPath) == lookText &&
                         AutoRefreshFiles.Same(spotsStamp, AutoRefreshFiles.Stamp(spotsPath)) &&
                         AutoRefreshFiles.Same(lookStamp, AutoRefreshFiles.Stamp(lookPath)) &&
                         stepBody.Length > 0 &&
                         stepBody.IndexOf("_spots", StringComparison.Ordinal) < 0 &&
                         stepBody.IndexOf("_lookMemory", StringComparison.Ordinal) < 0 &&
                         stepBody.IndexOf("_appliedLookKey", StringComparison.Ordinal) < 0 &&
                         stepBody.IndexOf("ResetWordsForNewSong", StringComparison.Ordinal) < 0 &&
                         stepBody.IndexOf("File.Delete", StringComparison.Ordinal) < 0 &&
                         stepBody.IndexOf("ClearWordsForChange();", StringComparison.Ordinal) >= 0;

            Program.Check(taken && result != null && result.Kind == AutoRefreshKind.Emphasis &&
                          result.Track != null && result.Track.Emphasis != null &&
                          result.Track.Emphasis.Source == "file" &&
                          result.Track.Emphasis.At(0, 0).Fx == EmphasisFx.Glow &&
                          PlainLine(result.LogLine, "Auto refresh:") &&
                          result.LogLine.IndexOf("emphasis file changed", StringComparison.Ordinal) >= 0 &&
                          !armed && after == false && noRepeat && keepOk,
                "a new .emph.json (from automatic AI or a manual press) loads into the playing song once, and the refresh keeps the saved spots and looks data untouched");
            watcher.Dispose();
        }

        // ------------------------------------------------------------ audio file replaced

        private static void CheckAudioReplaced(string root)
        {
            var work = Path.Combine(root, "refresh-audio");
            Directory.CreateDirectory(work);
            var lyricPath = Path.Combine(work, "Audio Song.lrc");
            var audioPath = Path.Combine(work, "Audio Song.ogg");
            File.WriteAllText(lyricPath, LrcOne, new UTF8Encoding(false));
            File.WriteAllBytes(audioPath, new byte[] { 1, 2, 3, 4, 5, 6 });

            var watcher = new AutoRefreshWatcher(500);
            watcher.SetTarget("audio|song", lyricPath, audioPath, 3.4);
            watcher.PollOnce();
            watcher.PollOnce();

            // The audio file is replaced with a longer file.
            File.WriteAllBytes(audioPath, new byte[] { 9, 8, 7, 6, 5, 4, 3, 2, 1, 0 });
            File.SetLastWriteTimeUtc(audioPath, DateTime.UtcNow.AddSeconds(5));
            var armed = watcher.PollOnce();
            var fired = watcher.PollOnce();
            AutoRefreshResult result;
            var taken = watcher.TryTake(out result);
            var after = watcher.PollOnce();
            AutoRefreshResult repeat;
            var noRepeat = !watcher.TryTake(out repeat) && watcher.ResultsBuilt == 1;

            var runtime = Read("src", "LiftoffLyrics", "LyricRuntime.cs");
            var music = Read("src", "LiftoffLyrics", "LocalMusic.cs");

            Program.Check(taken && result != null && result.Kind == AutoRefreshKind.Audio &&
                          string.Equals(result.AudioPath, audioPath, StringComparison.Ordinal) &&
                          result.Track == null &&
                          PlainLine(result.LogLine, "Auto refresh:") &&
                          result.LogLine.IndexOf("audio file changed", StringComparison.Ordinal) >= 0 &&
                          result.LogLine.IndexOf("Audio Song.ogg", StringComparison.Ordinal) >= 0 &&
                          result.LogLine.IndexOf(work, StringComparison.Ordinal) < 0 &&
                          !armed && !after && noRepeat &&
                          music.Contains("public bool ReloadCurrent(bool play)") &&
                          music.Contains("LoadPath(path, play);") &&
                          runtime.Contains("_music.ReloadCurrent(wasPlaying)"),
                "audio file replaced: the watcher reports it once, the plugin reloads the same song file and logs one plain line, with no repeat work");
            watcher.Dispose();
        }

        // ------------------------------------------------------------ background worker

        private static void CheckBackgroundWorker(string root)
        {
            var work = Path.Combine(root, "refresh-worker");
            Directory.CreateDirectory(work);
            var lyricPath = Path.Combine(work, "Worker Song.lrc");
            var audioPath = Path.Combine(work, "Worker Song.ogg");
            File.WriteAllText(lyricPath, LrcOne, new UTF8Encoding(false));
            File.WriteAllBytes(audioPath, new byte[] { 1, 2, 3 });

            var watcher = new AutoRefreshWatcher(25);
            var aliveBefore = false;
            var got = false;
            AutoRefreshResult result = null;
            try
            {
                watcher.SetTarget("worker|song", lyricPath, audioPath, 3.4);
                watcher.Start();
                aliveBefore = watcher.WorkerAlive;
                Thread.Sleep(500);
                File.WriteAllText(lyricPath, LrcTwo, new UTF8Encoding(false));
                File.SetLastWriteTimeUtc(lyricPath, DateTime.UtcNow.AddSeconds(4));
                var deadline = Environment.TickCount + 4000;
                while (Environment.TickCount < deadline)
                {
                    if (watcher.TryTake(out result))
                    {
                        got = true;
                        break;
                    }

                    Thread.Sleep(20);
                }
            }
            finally
            {
                watcher.Dispose();
            }

            var aliveAfter = watcher.WorkerAlive;
            AutoRefreshResult none;
            Program.Check(aliveBefore && got && result != null && result.Kind == AutoRefreshKind.Lyric &&
                          result.Track != null && result.Track.Count >= 4 &&
                          PlainLine(result.LogLine, "Auto refresh:") &&
                          !aliveAfter && !watcher.TryTake(out none),
                "the watcher runs on its own background thread, finds a lyric change with no call from the game, and stops cleanly on dispose");
        }

        // ------------------------------------------------------------ no frame cost, one log line each, legacy UI works

        private static void CheckNoFrameCostAndLogLines(string root)
        {
            var runtime = Read("src", "LiftoffLyrics", "LyricRuntime.cs");
            var form = Read("app", "LiftoffLyricsControl", "MainForm.cs");
            var watcherSource = Read("src", "LiftoffLyrics.Core", "AutoRefresh.cs");
            var gateSource = Read("src", "LiftoffLyrics.Core", "AutoAiPlan.cs");

            var updateStart = runtime.IndexOf("private void Update()", StringComparison.Ordinal);
            var updateEnd = updateStart >= 0
                ? runtime.IndexOf("private void ", updateStart + 10, StringComparison.Ordinal)
                : -1;
            var updateBody = updateStart >= 0 && updateEnd > updateStart
                ? runtime.Substring(updateStart, updateEnd - updateStart)
                : string.Empty;
            var pollStart = runtime.IndexOf("private void PollMedia(double now, double unixNow)",
                StringComparison.Ordinal);
            var pollEnd = pollStart >= 0
                ? runtime.IndexOf("private void ", pollStart + 10, StringComparison.Ordinal)
                : -1;
            var pollBody = pollStart >= 0 && pollEnd > pollStart
                ? runtime.Substring(pollStart, pollEnd - pollStart)
                : string.Empty;
            var stepCalls = CountOf(runtime, "StepAutoRefresh(");
            var watcherInRuntime = CountOf(runtime, "_autoRefresh.Start();") == 1 &&
                                   CountOf(runtime, "_autoRefresh.Dispose();") == 1 &&
                                   runtime.Contains("new AutoRefreshWatcher()");

            Program.Check(updateBody.Length > 0 && pollBody.Length > 0 &&
                          updateBody.IndexOf("StepAutoRefresh", StringComparison.Ordinal) < 0 &&
                          updateBody.IndexOf("_autoRefresh", StringComparison.Ordinal) < 0 &&
                          pollBody.IndexOf("StepAutoRefresh(now, useLocal);", StringComparison.Ordinal) >= 0 &&
                          stepCalls == 2 && watcherInRuntime &&
                          watcherSource.Contains("_thread.IsBackground = true;") &&
                          watcherSource.Contains("_thread.Start();") &&
                          watcherSource.Contains("public bool PollOnce()") &&
                          watcherSource.IndexOf("UnityEngine", StringComparison.Ordinal) < 0 &&
                          watcherSource.IndexOf("EmphasisAi", StringComparison.Ordinal) < 0 &&
                          watcherSource.IndexOf("api.groq.com", StringComparison.Ordinal) < 0 &&
                          gateSource.IndexOf("UnityEngine", StringComparison.Ordinal) < 0 &&
                          gateSource.IndexOf("api.groq.com", StringComparison.Ordinal) < 0,
                "no auto refresh or auto AI work runs in the game frame: Update() never touches it, the slow PollMedia only passes the current song and takes a finished result, and all file reads and parsing are on a background thread");

            // Allocation check: a game-frame call with no change allocates nothing.
            var state = new AutoRefreshState();
            var lyricPath = Path.Combine(root, "Cost Song.lrc");
            File.WriteAllText(lyricPath, LrcOne, new UTF8Encoding(false));
            var lyric = AutoRefreshFiles.Stamp(lyricPath);
            var none = new FileStamp();
            for (var i = 0; i < 100; i++)
            {
                state.Observe("cost|song", lyricPath, string.Empty, lyric, none, none);
            }

            var gate = new AutoAiGate();
            var stamp = AutoRefreshFiles.Stamp(lyricPath);
            gate.ShouldRun(lyricPath, stamp, true, true, true);
            var gateBytesStart = GC.GetAllocatedBytesForCurrentThread();
            for (var i = 0; i < 20000; i++)
            {
                state.Observe("cost|song", lyricPath, string.Empty, lyric, none, none);
                gate.ShouldRun(lyricPath, stamp, true, true, true);
            }

            var gateBytes = GC.GetAllocatedBytesForCurrentThread() - gateBytesStart;

            var watcher = new AutoRefreshWatcher(1000);
            watcher.SetTarget("cost|song", lyricPath, string.Empty, 3.4);
            for (var i = 0; i < 100; i++)
            {
                AutoRefreshResult unused;
                watcher.TryTake(out unused);
            }

            var takeBytesStart = GC.GetAllocatedBytesForCurrentThread();
            for (var i = 0; i < 20000; i++)
            {
                AutoRefreshResult unused;
                watcher.TryTake(out unused);
            }

            var takeBytes = GC.GetAllocatedBytesForCurrentThread() - takeBytesStart;
            watcher.Dispose();

            Program.Check(gateBytes == 0 && takeBytes == 0,
                "the per-frame path adds no frame cost: the same-song/no-change check, the auto gate and an empty TryTake allocate 0 bytes over 20000 calls (got " +
                gateBytes + " and " + takeBytes + ")");

            // One plain line per case and the existing manual controls still work.
            var manualStart = form.IndexOf("private void RunMakeAiMarks()", StringComparison.Ordinal);
            var manualEnd = manualStart >= 0 ? form.IndexOf("private void StepAutoAi()", manualStart, StringComparison.Ordinal) : -1;
            var manualBody = manualStart >= 0 && manualEnd > manualStart
                ? form.Substring(manualStart, manualEnd - manualStart)
                : string.Empty;
            var lines = new[]
            {
                AutoAiPlan.LogLine("No Groq key. Put groq.key in %APPDATA%\\LiftoffLyrics; rule-based emphasis is used."),
                AutoAiPlan.LogLine("Make AI marks failed: network error; rule-based emphasis is used."),
                AutoAiPlan.LogLine("AI reply had no valid marks; rule-based emphasis is used."),
                AutoAiPlan.LogLine("AI marks saved: 1 effects. Reload the song to use them."),
                "Auto refresh: lyric file changed (Song.lrc); the words and emphasis are loaded again.",
                "Auto refresh: emphasis file changed (Song.lrc); the emphasis is loaded again.",
                "Auto refresh: audio file changed (Song.ogg); the song file is loaded again."
            };
            var linesOk = true;
            for (var i = 0; i < lines.Length; i++)
            {
                linesOk &= lines[i].IndexOf('\r') < 0 && lines[i].IndexOf('\n') < 0 &&
                           lines[i].Length > 0 && lines[i].Length <= 220;
            }

            var noteCommand = new ControlCommand { Action = ControlProtocol.Note, Value = lines[0] };
            ControlCommand parsedNote;
            string noteProblem;
            var noteParse = ControlProtocol.TryParseCommand(ControlProtocol.FormatCommand(noteCommand),
                out parsedNote, out noteProblem);
            Program.Check(linesOk && noteParse && parsedNote != null &&
                          parsedNote.Action == ControlProtocol.Note &&
                          parsedNote.Value == lines[0] &&
                          !ControlProtocol.TryParseCommand("note|||", out parsedNote, out noteProblem) &&
                          manualBody.Length > 0 &&
                          manualBody.IndexOf("turn on AI emphasis", StringComparison.Ordinal) >= 0 &&
                          manualBody.IndexOf("RunAiMarks(_lastStatus.LyricPath, false);", StringComparison.Ordinal) >= 0 &&
                          form.Contains("private void SaveGroqKey()") &&
                          form.Contains("SendNote(logLine);"),
                "every auto case gives one plain log line (no break, short cap), the note action round-trips, and the manual Make AI marks button and key save still work");

            var runAiStart = form.IndexOf("private void RunAiMarks(string lyricPath, bool automatic)", StringComparison.Ordinal);
            var runAiEnd = runAiStart >= 0 ? form.IndexOf("private void SyncAutoMode(", runAiStart, StringComparison.Ordinal) : -1;
            var runAiBody = runAiStart >= 0 && runAiEnd > runAiStart
                ? form.Substring(runAiStart, runAiEnd - runAiStart)
                : string.Empty;
            var threadAt = runAiBody.IndexOf("new Thread(delegate()", StringComparison.Ordinal);
            var callAt = runAiBody.IndexOf("EmphasisAi.MakeMarksFromFile(", StringComparison.Ordinal);
            Program.Check(manualBody.Contains("if (_autoAiBusy)") &&
                          manualBody.Contains("_autoAiBusy = true;") &&
                          manualBody.IndexOf("EmphasisAi.MakeMarksFromFile(", StringComparison.Ordinal) < 0 &&
                          threadAt >= 0 && callAt > threadAt &&
                          runAiBody.Contains("BeginInvoke(show)") &&
                          runAiBody.Contains("_autoAiBusy = false;"),
                "manual Make AI marks runs on a background thread with a busy guard, so a slow reply never freezes the window or starts a second request");
        }

        // ------------------------------------------------------------ helpers

        private static bool PlainLine(string text, string prefix)
        {
            return !string.IsNullOrEmpty(text) && text.IndexOf('\r') < 0 && text.IndexOf('\n') < 0 &&
                   text.Length <= 220 && text.StartsWith(prefix, StringComparison.Ordinal);
        }

        private static int CountOf(string text, string value)
        {
            var count = 0;
            var index = 0;
            while (text != null && value != null && value.Length > 0)
            {
                var at = text.IndexOf(value, index, StringComparison.Ordinal);
                if (at < 0)
                {
                    break;
                }

                count++;
                index = at + value.Length;
            }

            return count;
        }

        private static string Read(params string[] parts)
        {
            var path = Path.Combine(parts);
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }

        private static string TempFolder(string name)
        {
            var path = Path.Combine(Path.GetTempPath(), "LiftoffLyrics-" + name + "-" +
                                                       Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(path);
            return path;
        }

        private static void DeleteFolder(string path)
        {
            try
            {
                if (Directory.Exists(path))
                {
                    Directory.Delete(path, true);
                }
            }
            catch (Exception)
            {
            }
        }
    }
}
