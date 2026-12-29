using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Text;
using System.Threading;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// Round 67: the AI emphasis request to Groq when the network is slow, hanging or
    /// drops mid-song. A request that never answers must not be waited on by the game,
    /// must not repeat for the same song state, and a changed state must get one retry.
    /// A late answer for an old song must never touch the new song. Every bad reply must
    /// be refused plainly, keep the existing emphasis file byte-for-byte and never write
    /// bad data. A missing, empty or unreadable key means no request and no key in any
    /// message, log line or file. Auto emphasis off means no request. After every case a
    /// normal request still works.
    /// </summary>
    internal static class RoundSixtySevenAiNetworkCheck
    {
        private const string FakeKey = "gsk_67_fake_secret_do_not_leak";

        private const string LrcA =
            "[ti:Song A]\n[ar:Band]\n" +
            "[00:01.00]<00:01.00>Shining <00:01.40>lights <00:01.80>above\n" +
            "[00:04.00]<00:04.00>Calling <00:04.50>out <00:05.00>tonight\n" +
            "[00:08.00]<00:08.00>Thunder <00:08.50>rolls <00:09.00>again\n";

        private const string LrcB =
            "[ti:Song B]\n[ar:Band]\n" +
            "[00:01.00]<00:01.00>Second <00:01.40>song <00:01.80>words\n" +
            "[00:04.00]<00:04.00>Never <00:04.50>touch <00:05.00>this\n";

        private const string MarksA =
            "{\"marks\":[{\"line\":0,\"word\":0,\"time\":1.0,\"effect\":\"glow\",\"reason\":\"hook\",\"hue\":0}]}";

        private const string MarksB =
            "{\"marks\":[{\"line\":0,\"word\":0,\"time\":1.0,\"effect\":\"strong\",\"reason\":\"hook two\",\"hue\":0}]}";

        private static string _lastHangDetail = string.Empty;

        public static void Run()
        {
            Program.Section("round 67 AI emphasis request: hanging and slow network, song change, bad replies, key files, off");
            var root = Path.Combine(Path.GetTempPath(), "ll-round67-ai-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try
            {
                HangAndRetry(root);
                SongChangeLateAnswer(root);
                BadReplies(root);
                KeyFiles(root);
                AutoOffAndWiring(root);
            }
            finally
            {
                try { Directory.Delete(root, true); } catch { }
            }
        }

        // ------------------------------------------------------------ hanging request

        private static void HangAndRetry(string root)
        {
            var oldPost = EmphasisAi.Post;
            var oldAppData = Environment.GetEnvironmentVariable("APPDATA");
            var appData = KeyFolder(root, "hang-appdata");
            var dirA = Path.Combine(root, "hang-a");
            var dirB = Path.Combine(root, "hang-b");
            var dirC = Path.Combine(root, "hang-c");
            Directory.CreateDirectory(dirA);
            Directory.CreateDirectory(dirB);
            Directory.CreateDirectory(dirC);
            var pathA = WriteLyric(dirA, "Band - Song A.lrc", LrcA);
            var pathB = WriteLyric(dirB, "Band - Song B.lrc", LrcB);
            var pathC = WriteLyric(dirC, "Band - Song C.lrc", LrcB);

            var entered = new ManualResetEvent(false);
            var release = new ManualResetEvent(false);
            var calls = 0;
            string hungMessage = string.Empty;
            var workerReturned = false;
            var quickReturn = false;
            var sameStateBlocked = false;
            var secondAllowedOnce = false;
            var hungRefusedPlain = false;
            var noOldFiles = false;
            long allocBytes = -1;
            string detail = string.Empty;

            try
            {
                Environment.SetEnvironmentVariable("APPDATA", appData);
                EmphasisAi.Post = delegate(string url, string key, string body, out string response, out string error)
                {
                    Interlocked.Increment(ref calls);
                    entered.Set();
                    release.WaitOne(8000);
                    response = string.Empty;
                    error = "network error";
                    return false;
                };

                var gate = new AutoAiGate();
                var stampA = AutoRefreshFiles.Stamp(pathA);
                var first = gate.ShouldRun(pathA, stampA, true, true, false);

                var worker = new Thread(delegate()
                {
                    EmphasisAi.MakeMarksFromFile(pathA, out hungMessage);
                    workerReturned = true;
                });
                worker.IsBackground = true;
                var startWatch = Stopwatch.StartNew();
                worker.Start();
                var hit = entered.WaitOne(2500);
                quickReturn = hit && startWatch.ElapsedMilliseconds < 1000 && !workerReturned;

                // Same song state while the request is still out: no new identical request.
                sameStateBlocked = !gate.ShouldRun(pathA, stampA, true, true, false);

                // Game frame path: the watcher state and the gate for the unchanged song
                // allocate 0 bytes while the request is hung on the other thread.
                var state = new AutoRefreshState();
                var emphasisStamp = AutoRefreshFiles.Stamp(EmphasisExport.JsonPathFor(pathA));
                var audioNone = new FileStamp();
                for (var i = 0; i < 100; i++)
                {
                    state.Observe("band|song a", pathA, string.Empty, stampA, emphasisStamp, audioNone);
                    gate.ShouldRun(pathA, stampA, true, true, false);
                }

                var allocStart = GC.GetAllocatedBytesForCurrentThread();
                for (var i = 0; i < 20000; i++)
                {
                    state.Observe("band|song a", pathA, string.Empty, stampA, emphasisStamp, audioNone);
                    gate.ShouldRun(pathA, stampA, true, true, false);
                }

                allocBytes = GC.GetAllocatedBytesForCurrentThread() - allocStart;

                // A song change while the request is still out is allowed exactly once.
                var stampB = AutoRefreshFiles.Stamp(pathB);
                secondAllowedOnce = gate.ShouldRun(pathB, stampB, true, true, false) &&
                                    !gate.ShouldRun(pathB, stampB, true, true, false);

                release.Set();
                workerReturned = workerReturned || worker.Join(4000);
                hungRefusedPlain = workerReturned && hungMessage.Length > 0 &&
                                   hungMessage.Length <= 160 &&
                                   hungMessage.IndexOf('\n') < 0 && hungMessage.IndexOf('\r') < 0 &&
                                   hungMessage.IndexOf("rule-based emphasis is used", StringComparison.Ordinal) >= 0 &&
                                   hungMessage.IndexOf(FakeKey, StringComparison.Ordinal) < 0;
                var callsAfterHang = calls;
                noOldFiles = !File.Exists(EmphasisExport.JsonPathFor(pathA)) &&
                             !File.Exists(EmphasisExport.TxtPathFor(pathA)) &&
                             !File.Exists(EmphasisExport.JsonPathFor(pathB)) &&
                             !File.Exists(EmphasisExport.TxtPathFor(pathB));

                // A later retry is allowed once for a changed song state, but the same
                // failed state is not requested twice in a row.
                var retryGate = new AutoAiGate();
                var retrySeq = retryGate.ShouldRun(pathA, stampA, true, true, false) &&
                               !retryGate.ShouldRun(pathA, stampA, true, true, false) &&
                               retryGate.ShouldRun(pathB, stampB, true, true, false) &&
                               !retryGate.ShouldRun(pathB, stampB, true, true, false) &&
                               retryGate.ShouldRun(pathA, stampA, true, true, false) &&
                               !retryGate.ShouldRun(pathA, stampA, true, true, false);

                // After the hang a normal request still succeeds and the session works.
                EmphasisAi.Post = delegate(string url, string key, string body, out string response, out string error)
                {
                    Interlocked.Increment(ref calls);
                    response = Reply(MarksB);
                    error = string.Empty;
                    return true;
                };
                var gateC = new AutoAiGate();
                var stampC = AutoRefreshFiles.Stamp(pathC);
                var okMessage = string.Empty;
                var gateCRun = gateC.ShouldRun(pathC, stampC, true, true, false);
                var normalOk = gateCRun && EmphasisAi.MakeMarksFromFile(pathC, out okMessage);
                var trackC = LyricFormat.Parse(LrcB, pathC, 3.4).Finish();
                trackC.SourcePath = pathC;
                var readC = EmphasisFile.LoadForTrack(trackC, pathC);
                var cJson = EmphasisExport.JsonPathFor(pathC);
                var cTxt = EmphasisExport.TxtPathFor(pathC);
                var normalGood = normalOk && readC.Found && readC.Valid && readC.Source == "ai" &&
                                 trackC.Emphasis != null && trackC.Emphasis.At(0, 0).Fx == EmphasisFx.Strong &&
                                 File.Exists(cJson) && File.Exists(cTxt) &&
                                 !File.ReadAllText(cJson).Contains(FakeKey) &&
                                 !File.ReadAllText(cTxt).Contains(FakeKey) &&
                                 okMessage.IndexOf(FakeKey, StringComparison.Ordinal) < 0;

                var form = Read("app", "LiftoffLyricsControl", "MainForm.cs");
                var plugin = Read("src", "LiftoffLyrics", "Plugin.cs");
                var runtime = Read("src", "LiftoffLyrics", "LyricRuntime.cs");
                var headless = Read("app", "LiftoffLyricsControl", "HeadlessProgram.cs");
                var ai = Read("src", "LiftoffLyrics.Core", "EmphasisAi.cs");
                var runBody = Between(form, "private void RunAiMarks(string lyricPath, bool automatic)", "private void SyncAutoMode(");
                var threadAt = runBody.IndexOf("new Thread(delegate()", StringComparison.Ordinal);
                var callAt = runBody.IndexOf("EmphasisAi.MakeMarksFromFile(", StringComparison.Ordinal);
                var appOk = threadAt >= 0 && callAt > threadAt && runBody.IndexOf("worker.IsBackground = true;", StringComparison.Ordinal) > threadAt &&
                            runBody.IndexOf("BeginInvoke(show)", StringComparison.Ordinal) > callAt &&
                            CountOf(form, "EmphasisAi.MakeMarksFromFile(") == 1 &&
                            plugin.IndexOf("EmphasisAi", StringComparison.Ordinal) < 0 &&
                            runtime.IndexOf("EmphasisAi", StringComparison.Ordinal) < 0 &&
                            headless.IndexOf("EmphasisAi", StringComparison.Ordinal) < 0 &&
                            plugin.IndexOf("api.groq.com", StringComparison.Ordinal) < 0 &&
                            runtime.IndexOf("api.groq.com", StringComparison.Ordinal) < 0 &&
                            ai.IndexOf("Thread.Sleep", StringComparison.Ordinal) < 0 &&
                            ai.IndexOf(".WaitOne(", StringComparison.Ordinal) < 0;

                detail = "first " + first + ", hit " + hit + ", quick " + quickReturn + ", blocked " + sameStateBlocked +
                         ", secondOnce " + secondAllowedOnce + ", callsAfterHang " + callsAfterHang + ", refused " + hungRefusedPlain +
                         ", callsAfterHang " + callsAfterHang + ", oldFiles " + noOldFiles + ", retrySeq " + retrySeq + ", normal " + normalGood +
                         ", alloc " + allocBytes + ", app " + appOk + ", msg '" + hungMessage + "'";
                Program.Check(first && hit && quickReturn && sameStateBlocked && secondAllowedOnce &&
                              callsAfterHang == 1 && hungRefusedPlain && noOldFiles && retrySeq && normalGood &&
                              allocBytes == 0 && appOk,
                    "round 67 hanging AI request: the worker call returns at once and the game frame path allocates 0 bytes " +
                    "while the request is out, the same song state is not requested twice, a changed song state is allowed " +
                    "once and one retry comes back to the first song, the failed hang writes no file, and a normal request after " +
                    "it succeeds (" + detail + ")");
            }
            finally
            {
                release.Set();
                EmphasisAi.Post = oldPost;
                Environment.SetEnvironmentVariable("APPDATA", oldAppData);
            }
        }

        // ------------------------------------------------------------ late answer after a song change

        private static void SongChangeLateAnswer(string root)
        {
            var oldPost = EmphasisAi.Post;
            var oldAppData = Environment.GetEnvironmentVariable("APPDATA");
            var appData = KeyFolder(root, "change-appdata");
            var dirA = Path.Combine(root, "change-a");
            var dirB = Path.Combine(root, "change-b");
            Directory.CreateDirectory(dirA);
            Directory.CreateDirectory(dirB);
            var pathA = WriteLyric(dirA, "Band - Old Song.lrc", LrcA);
            var pathB = WriteLyric(dirB, "Band - New Song.lrc", LrcB);

            var entered = new ManualResetEvent(false);
            var release = new ManualResetEvent(false);
            var workerJoined = false;
            var oldOk = false;
            var oldMessage = string.Empty;
            var watcher = new AutoRefreshWatcher(500);
            var detail = string.Empty;
            try
            {
                Environment.SetEnvironmentVariable("APPDATA", appData);
                EmphasisAi.Post = delegate(string url, string key, string body, out string response, out string error)
                {
                    entered.Set();
                    release.WaitOne(8000);
                    response = Reply(MarksA);
                    error = string.Empty;
                    return true;
                };

                // The new song is playing with its own rule-based emphasis and the watcher
                // is watching its lyric and emphasis files.
                var trackBefore = LyricFormat.Parse(LrcB, pathB, 3.4).Finish();
                trackBefore.SourcePath = pathB;
                var readBefore = EmphasisFile.LoadForTrack(trackBefore, pathB);
                var sigBefore = PlanSignature(trackBefore.Emphasis, trackBefore);
                var rulesBefore = readBefore.Found == false && trackBefore.Emphasis != null &&
                                  trackBefore.Emphasis.Source == "rules" && sigBefore.Length > 0;
                watcher.SetTarget("band|new song", pathB, string.Empty, 3.4);
                watcher.PollOnce();
                watcher.PollOnce();

                // The old song's AI request is still out when the song changes.
                var worker = new Thread(delegate()
                {
                    oldOk = EmphasisAi.MakeMarksFromFile(pathA, out oldMessage);
                });
                worker.IsBackground = true;
                worker.Start();
                var hit = entered.WaitOne(2500);

                // The old song's late answer arrives while the new song plays.
                release.Set();
                workerJoined = worker.Join(4000);
                var watcherFired = watcher.PollOnce();
                var pending = false;
                AutoRefreshResult unused;
                var took = watcher.TryTake(out unused);
                pending = took && unused != null;
                var resultsBuilt = watcher.ResultsBuilt;

                var trackAfter = LyricFormat.Parse(LrcB, pathB, 3.4).Finish();
                trackAfter.SourcePath = pathB;
                var readAfter = EmphasisFile.LoadForTrack(trackAfter, pathB);
                var sigAfter = PlanSignature(trackAfter.Emphasis, trackAfter);
                var newUntouched = !File.Exists(EmphasisExport.JsonPathFor(pathB)) &&
                                   !File.Exists(EmphasisExport.TxtPathFor(pathB)) &&
                                   readAfter.Found == false && trackAfter.Emphasis != null &&
                                   trackAfter.Emphasis.Source == "rules" && sigAfter == sigBefore;

                var trackA = LyricFormat.Parse(LrcA, pathA, 3.4).Finish();
                trackA.SourcePath = pathA;
                var readA = EmphasisFile.LoadForTrack(trackA, pathA);
                var oldApplied = oldOk && workerJoined && readA.Found && readA.Valid &&
                                 readA.Source == "ai" && trackA.Emphasis != null &&
                                 trackA.Emphasis.At(0, 0).Fx == EmphasisFx.Glow &&
                                 oldMessage.IndexOf(FakeKey, StringComparison.Ordinal) < 0 &&
                                 !File.ReadAllText(EmphasisExport.JsonPathFor(pathA)).Contains(FakeKey);

                var stampB = AutoRefreshFiles.Stamp(pathB);
                var gate = new AutoAiGate();
                var newAllowedOnce = gate.ShouldRun(pathB, stampB, true, true, false) &&
                                     !gate.ShouldRun(pathB, stampB, true, true, false);

                var runtime = Read("src", "LiftoffLyrics", "LyricRuntime.cs");
                var stepBody = Between(runtime, "private void StepAutoRefresh(double now, bool useLocal)", "private void LogCueLine(");
                var guardsOk = stepBody.IndexOf("if (!string.Equals(result.SongKey, songKey, StringComparison.Ordinal))", StringComparison.Ordinal) >= 0 &&
                               stepBody.IndexOf("if (!string.Equals(result.LyricPath, _lyricPath, StringComparison.OrdinalIgnoreCase))", StringComparison.Ordinal) >= 0;

                detail = "hit " + hit + ", joined " + workerJoined + ", oldApplied " + oldApplied +
                         ", watcherFired " + watcherFired + ", built " + resultsBuilt + ", pending " + pending +
                         ", newUntouched " + newUntouched + ", rulesBefore " + rulesBefore +
                         ", newAllowedOnce " + newAllowedOnce + ", guards " + guardsOk + ", msg '" + oldMessage + "'";
                Program.Check(hit && workerJoined && oldApplied && rulesBefore && newUntouched &&
                              !watcherFired && resultsBuilt == 0 && !pending && newAllowedOnce && guardsOk,
                    "round 67 song change while an AI request is out: the late answer saves only the old song's file and " +
                    "loads only on the old song, the new song gets no .emph file, keeps its rule-based emphasis word for " +
                    "word, the watcher makes no refresh for it, and the new song is still allowed one request (" + detail + ")");
            }
            finally
            {
                release.Set();
                watcher.Dispose();
                EmphasisAi.Post = oldPost;
                Environment.SetEnvironmentVariable("APPDATA", oldAppData);
            }
        }

        // ------------------------------------------------------------ bad replies

        private static void BadReplies(string root)
        {
            var oldPost = EmphasisAi.Post;
            var oldAppData = Environment.GetEnvironmentVariable("APPDATA");
            var appData = KeyFolder(root, "bad-appdata");
            MethodInfo postJson = null;
            try
            {
                postJson = typeof(EmphasisAi).GetMethod("PostJson", BindingFlags.NonPublic | BindingFlags.Static);
            }
            catch (Exception)
            {
            }

            var cases = new List<string[]>();
            cases.Add(new[] { "HTTP 400", "400 Bad Request", "{\"error\":{\"message\":\"bad request secret body\"}}", "-1", "bad request" });
            cases.Add(new[] { "HTTP 429", "429 Too Many Requests", "{\"error\":{\"message\":\"rate limit secret body\"}}", "-1", "rate limit" });
            cases.Add(new[] { "HTTP 500", "500 Internal Server Error", "{\"error\":{\"message\":\"server error secret body\"}}", "-1", "server error" });
            cases.Add(new[] { "cut-off body", "200 OK", "{\"choices\":[{\"message\":{\"content\":\"{\\\"marks\\\":[", "5000", "cut off" });
            cases.Add(new[] { "wrong shape", "200 OK", "{\"choices\":[]}", "-1", "wrong shape" });
            cases.Add(new[] { "empty content", "200 OK", "{\"choices\":[{\"message\":{\"content\":\"\"}}]}", "-1", "empty content" });
            cases.Add(new[] { "empty answer", "200 OK", Reply("{\"marks\":[]}"), "-1", "empty-answer-body" });
            cases.Add(new[] { "no marks list", "200 OK", Reply("{\"other\":1}"), "-1", "no-marks-list-body" });
            cases.Add(new[] { "cut-off content", "200 OK", Reply("{\"marks\":[{\"line\":0,\"word\":0"), "-1", "cut-off-content-body" });
            cases.Add(new[] { "prose answer", "200 OK", Reply("Here are the marks for the song."), "-1", "prose-answer-body" });
            cases.Add(new[] { "too many cue lines", "200 OK", Reply(BuildMarks(new[] { 7, 8, 9, 10, 11, 12 }, new[] { 0, 0, 0, 0, 0, 0 })), "-1", "out of range lines" });
            cases.Add(new[] { "too few cue lines", "200 OK", Reply(BuildMarks(new[] { -1 }, new[] { 0 })), "-1", "negative line" });

            var allOk = true;
            var detail = new StringBuilder();
            var logText = new StringBuilder();
            try
            {
                Environment.SetEnvironmentVariable("APPDATA", appData);
                for (var i = 0; i < cases.Count; i++)
                {
                    var label = cases[i][0];
                    var claim = int.Parse(cases[i][3], CultureInfo.InvariantCulture);
                    var body = cases[i][2];
                    var server = Serve(cases[i][1], body, claim);
                    var dir = Path.Combine(root, "bad-" + i.ToString(CultureInfo.InvariantCulture));
                    Directory.CreateDirectory(dir);
                    var path = WriteLyric(dir, "Band - Refuse Song.lrc", LrcA);
                    var track = LyricFormat.Parse(LrcA, path, 3.4).Finish();
                    track.SourcePath = path;
                    var entry = new EmphasisEntry
                    {
                        Line = 0, Word = 1, Time = EmphasisFile.WordTime(track, 0, 1), Text = "lights",
                        Effect = "glow", Fx = EmphasisFx.Glow, Reason = "keep", Hue = 0
                    };
                    string writeError;
                    var wrote = EmphasisFile.WriteFiles(path, "Band - Refuse Song", "Band", "Refuse Song",
                        "test", string.Empty, new List<EmphasisEntry> { entry }, out writeError);
                    var jsonPath = EmphasisExport.JsonPathFor(path);
                    var txtPath = EmphasisExport.TxtPathFor(path);
                    var jsonBefore = File.Exists(jsonPath) ? File.ReadAllBytes(jsonPath) : new byte[0];
                    var txtBefore = File.Exists(txtPath) ? File.ReadAllBytes(txtPath) : new byte[0];
                    var trackBefore = LyricFormat.Parse(LrcA, path, 3.4).Finish();
                    trackBefore.SourcePath = path;
                    var readBefore = EmphasisFile.LoadForTrack(trackBefore, path);
                    var sigBefore = PlanSignature(trackBefore.Emphasis, trackBefore);

                    var postCalls = 0;
                    var message = string.Empty;
                    var threw = string.Empty;
                    var ok = false;
                    var url = server.Url;
                    EmphasisAi.Post = delegate(string requestUrl, string key, string requestBody, out string response, out string error)
                    {
                        postCalls++;
                        response = string.Empty;
                        error = string.Empty;
                        try
                        {
                            var args = new object[] { url, key, requestBody, null, null };
                            ok = postJson != null && (bool)postJson.Invoke(null, args);
                            response = args[3] as string ?? string.Empty;
                            error = args[4] as string ?? string.Empty;
                        }
                        catch (Exception exception)
                        {
                            error = "network error";
                            threw = exception.GetType().Name;
                            ok = false;
                        }

                        return ok;
                    };
                    var watch = Stopwatch.StartNew();
                    var callOk = true;
                    try
                    {
                        callOk = EmphasisAi.MakeMarksFromFile(path, out message);
                    }
                    catch (Exception exception)
                    {
                        threw = exception.GetType().Name + ": " + exception.Message;
                        callOk = false;
                    }

                    watch.Stop();
                    server.Join(3000);
                    message = message ?? string.Empty;

                    var trackAfter = LyricFormat.Parse(LrcA, path, 3.4).Finish();
                    trackAfter.SourcePath = path;
                    var readAfter = EmphasisFile.LoadForTrack(trackAfter, path);
                    var sigAfter = PlanSignature(trackAfter.Emphasis, trackAfter);
                    var jsonAfter = File.Exists(jsonPath) ? File.ReadAllBytes(jsonPath) : new byte[0];
                    var txtAfter = File.Exists(txtPath) ? File.ReadAllBytes(txtPath) : new byte[0];
                    var plain = message.Length > 0 && message.Length <= 160 &&
                                message.IndexOf('\n') < 0 && message.IndexOf('\r') < 0 &&
                                message.IndexOf("rule-based emphasis is used", StringComparison.Ordinal) >= 0 &&
                                message.IndexOf("HTTP 200", StringComparison.Ordinal) < 0 &&
                                message.IndexOf(FakeKey, StringComparison.Ordinal) < 0 &&
                                message.IndexOf(cases[i][4], StringComparison.OrdinalIgnoreCase) < 0;
                    var filesKept = BytesEqual(jsonBefore, jsonAfter) && BytesEqual(txtBefore, txtAfter) &&
                                    wrote && readBefore.Valid && readAfter.Found && readAfter.Valid &&
                                    readAfter.Source == "test" && sigAfter == sigBefore &&
                                    trackAfter.Emphasis != null && trackAfter.Emphasis.At(0, 1).Fx == EmphasisFx.Glow;
                    var caseOk = !callOk && postCalls == 1 && server.Requests == 1 && server.Error.Length == 0 &&
                                 threw.Length == 0 && plain && filesKept && watch.Elapsed.TotalSeconds < 5.0;
                    logText.AppendLine(label + ": " + message);
                    allOk = allOk && caseOk;
                    if (!caseOk)
                    {
                        detail.Append(" [").Append(label).Append(": ok=").Append(callOk)
                            .Append(" post=").Append(postCalls).Append(" req=").Append(server.Requests)
                            .Append(" threw=").Append(threw.Length > 0 ? threw : "no")
                            .Append(" plain=").Append(plain).Append(" files=").Append(filesKept)
                            .Append(" server=").Append(server.Error.Length > 0 ? server.Error : "no")
                            .Append(" msg='").Append(message).Append("']");
                    }
                }

                // The 401 real HTTP case: the key goes only in the request header, and the
                // refusal, files and log line never hold it.
                var authServer = Serve("401 Unauthorized", "{\"error\":{\"message\":\"invalid api key\"}}", -1);
                var authDir = Path.Combine(root, "bad-auth");
                Directory.CreateDirectory(authDir);
                var authPath = WriteLyric(authDir, "Band - Auth Song.lrc", LrcA);
                var authMessage = string.Empty;
                var authOk = true;
                EmphasisAi.Post = delegate(string requestUrl, string key, string requestBody, out string response, out string error)
                {
                    response = string.Empty;
                    error = string.Empty;
                    try
                    {
                        var args = new object[] { authServer.Url, key, requestBody, null, null };
                        authOk = postJson != null && (bool)postJson.Invoke(null, args);
                        response = args[3] as string ?? string.Empty;
                        error = args[4] as string ?? string.Empty;
                    }
                    catch (Exception)
                    {
                        error = "network error";
                        authOk = false;
                    }

                    return authOk;
                };
                var authCall = EmphasisAi.MakeMarksFromFile(authPath, out authMessage);
                authServer.Join(3000);
                authMessage = authMessage ?? string.Empty;
                var authLine = AutoAiPlan.LogLine(authMessage);
                var authClean = !authCall && !authOk && authServer.Requests == 1 &&
                                authServer.Headers.IndexOf("Authorization: Bearer " + FakeKey, StringComparison.OrdinalIgnoreCase) >= 0 &&
                                authMessage.IndexOf("HTTP 401", StringComparison.Ordinal) >= 0 &&
                                authMessage.IndexOf(FakeKey, StringComparison.Ordinal) < 0 &&
                                authLine.IndexOf(FakeKey, StringComparison.Ordinal) < 0 &&
                                authMessage.IndexOf("invalid api key", StringComparison.OrdinalIgnoreCase) < 0 &&
                                !File.Exists(EmphasisExport.JsonPathFor(authPath)) &&
                                !File.Exists(EmphasisExport.TxtPathFor(authPath)) &&
                                !logText.ToString().Contains(FakeKey);
                Program.Check(allOk && authClean,
                    "round 67 bad AI replies (HTTP 400, 429, 500, cut-off body, wrong shape, empty content, empty answer, " +
                    "no marks list, cut-off content, prose answer, too many cue lines, too few cue lines) and HTTP 401: each is " +
                    "one request refused with one plain message that says rule-based emphasis is used, keeps the existing " +
                    "emphasis files byte-for-byte and the existing plan word for word, writes no bad data, and no message, " +
                    "log line or file holds the key or the reply body" +
                    (detail.Length > 0 ? detail.ToString() : " (all twelve cases passed)"));
            }
            finally
            {
                EmphasisAi.Post = oldPost;
                Environment.SetEnvironmentVariable("APPDATA", oldAppData);
            }
        }

        // ------------------------------------------------------------ key file states

        private static void KeyFiles(string root)
        {
            var oldPost = EmphasisAi.Post;
            var oldAppData = Environment.GetEnvironmentVariable("APPDATA");
            var cases = new[] { "missing", "empty", "whitespace", "unreadable path" };
            var allOk = true;
            var detail = new StringBuilder();
            try
            {
                for (var i = 0; i < cases.Length; i++)
                {
                    var appData = Path.Combine(root, "key-" + i.ToString(CultureInfo.InvariantCulture));
                    var keyDir = Path.Combine(appData, "LiftoffLyrics");
                    var keyPath = Path.Combine(keyDir, "groq.key");
                    if (cases[i] != "missing")
                    {
                        Directory.CreateDirectory(keyDir);
                    }

                    if (cases[i] == "empty")
                    {
                        File.WriteAllText(keyPath, string.Empty, new UTF8Encoding(false));
                    }
                    else if (cases[i] == "whitespace")
                    {
                        File.WriteAllText(keyPath, " \t\r\n\n", new UTF8Encoding(false));
                    }
                    else if (cases[i] == "unreadable path")
                    {
                        // The key path is a directory: it exists but cannot be read as a key file.
                        Directory.CreateDirectory(keyPath);
                    }

                    Environment.SetEnvironmentVariable("APPDATA", appData);
                    var freshCase = Directory.CreateDirectory(Path.Combine(root, "key-case-" + i.ToString(CultureInfo.InvariantCulture)));
                    var path = WriteLyric(freshCase.FullName, "Band - Key Song.lrc", LrcA);
                    var calls = 0;
                    EmphasisAi.Post = delegate(string url, string key, string body, out string response, out string error)
                    {
                        calls++;
                        response = Reply(MarksA);
                        error = string.Empty;
                        return true;
                    };
                    var resolved = EmphasisAi.ResolveKey();
                    var message = string.Empty;
                    var threw = string.Empty;
                    var ok = false;
                    try
                    {
                        ok = EmphasisAi.MakeMarksFromFile(path, out message);
                    }
                    catch (Exception exception)
                    {
                        threw = exception.GetType().Name;
                    }

                    message = message ?? string.Empty;
                    var line = AutoAiPlan.LogLine(message);
                    var track = LyricFormat.Parse(LrcA, path, 3.4).Finish();
                    track.SourcePath = path;
                    var read = EmphasisFile.LoadForTrack(track, path);
                    var caseOk = threw.Length == 0 && resolved.Length == 0 && calls == 0 && !ok &&
                                 message.IndexOf("No Groq key", StringComparison.Ordinal) >= 0 &&
                                 message.Length <= 160 && message.IndexOf('\n') < 0 &&
                                 line.IndexOf('\n') < 0 && line.Length <= 220 &&
                                 !read.Found && track.Emphasis != null && track.Emphasis.Source == "rules" &&
                                 !File.Exists(EmphasisExport.JsonPathFor(path)) &&
                                 !File.Exists(EmphasisExport.TxtPathFor(path));
                    allOk = allOk && caseOk;
                    if (!caseOk)
                    {
                        detail.Append(" [").Append(cases[i]).Append(": resolved=").Append(resolved.Length)
                            .Append(" calls=").Append(calls).Append(" ok=").Append(ok)
                            .Append(" threw=").Append(threw.Length > 0 ? threw : "no")
                            .Append(" msg='").Append(message).Append("']");
                    }
                }

                // Unreadable key file by permissions when this host is not root.
                var chmodAppData = Path.Combine(root, "key-chmod");
                var chmodDir = Path.Combine(chmodAppData, "LiftoffLyrics");
                Directory.CreateDirectory(chmodDir);
                var chmodPath = Path.Combine(chmodDir, "groq.key");
                File.WriteAllText(chmodPath, FakeKey + "\n", new UTF8Encoding(false));
                var chmodUsable = false;
                try
                {
                    if (Environment.UserName != "root")
                    {
                        File.SetUnixFileMode(chmodPath, UnixFileMode.None);
                        chmodUsable = true;
                    }
                }
                catch (Exception)
                {
                }

                if (chmodUsable)
                {
                    Environment.SetEnvironmentVariable("APPDATA", chmodAppData);
                    var calls = 0;
                    EmphasisAi.Post = delegate(string url, string key, string body, out string response, out string error)
                    {
                        calls++;
                        response = string.Empty;
                        error = "network error";
                        return false;
                    };
                    var resolved = EmphasisAi.ResolveKey();
                    var dir = Directory.CreateDirectory(Path.Combine(root, "key-chmod-case"));
                    var path = WriteLyric(dir.FullName, "Band - Chmod Song.lrc", LrcA);
                    string message;
                    var ok = EmphasisAi.MakeMarksFromFile(path, out message);
                    message = message ?? string.Empty;
                    var caseOk = resolved.Length == 0 && calls == 0 && !ok &&
                                 message.IndexOf("No Groq key", StringComparison.Ordinal) >= 0 &&
                                 message.IndexOf(FakeKey, StringComparison.Ordinal) < 0 &&
                                 !File.Exists(EmphasisExport.JsonPathFor(path));
                    allOk = allOk && caseOk;
                    if (!caseOk)
                    {
                        detail.Append(" [chmod: resolved=").Append(resolved.Length).Append(" calls=").Append(calls)
                            .Append(" ok=").Append(ok).Append(" msg='").Append(message).Append("']");
                    }

                    try { File.SetUnixFileMode(chmodPath, UnixFileMode.UserRead | UnixFileMode.UserWrite); } catch { }
                }

                Program.Check(allOk,
                    "round 67 key file states (missing, empty, whitespace-only and an unreadable key path): no request is " +
                    "sent, no crash, no .emph file is made, the song keeps rule-based emphasis, and the message and auto " +
                    "log line never hold the key" + detail.ToString());
            }
            finally
            {
                EmphasisAi.Post = oldPost;
                Environment.SetEnvironmentVariable("APPDATA", oldAppData);
            }
        }

        // ------------------------------------------------------------ auto off and wiring

        private static void AutoOffAndWiring(string root)
        {
            var oldPost = EmphasisAi.Post;
            var oldAppData = Environment.GetEnvironmentVariable("APPDATA");
            var calls = 0;
            try
            {
                var appData = KeyFolder(root, "off-appdata");
                Environment.SetEnvironmentVariable("APPDATA", appData);
                var dir = Path.Combine(root, "off-song");
                Directory.CreateDirectory(dir);
                var path = WriteLyric(dir, "Band - Off Song.lrc", LrcA);
                EmphasisAi.Post = delegate(string url, string key, string body, out string response, out string error)
                {
                    calls++;
                    response = Reply(MarksA);
                    error = string.Empty;
                    return true;
                };
                var stamp = AutoRefreshFiles.Stamp(path);
                var gate = new AutoAiGate();
                var autoOff = gate.ShouldRun(path, stamp, true, false, false);
                var aiOff = gate.ShouldRun(path, stamp, false, true, false);
                if (autoOff || aiOff)
                {
                    EmphasisAi.MakeMarksFromFile(path, out var unused);
                }

                var form = Read("app", "LiftoffLyricsControl", "MainForm.cs");
                var stepBody = Between(form, "private void StepAutoAi()", "private void RunAiMarks(");
                var makeBody = Between(form, "private void RunMakeAiMarks()", "private void StepAutoAi()");
                var stepGuard = stepBody.IndexOf("if (!_lastStatus.AiEmphasis || !_lastStatus.AiEmphasisAuto)", StringComparison.Ordinal) >= 0 &&
                                stepBody.IndexOf("_autoAiGate.ObserveOff();", StringComparison.Ordinal) >= 0 &&
                                stepBody.IndexOf("MakeMarksFromFile", StringComparison.Ordinal) < 0;
                var makeGuard = makeBody.IndexOf("if (!_lastStatus.AiEmphasis)", StringComparison.Ordinal) >= 0 &&
                                makeBody.IndexOf("if (_autoAiBusy)", StringComparison.Ordinal) >= 0 &&
                                makeBody.IndexOf("MakeMarksFromFile", StringComparison.Ordinal) < 0;
                var busyGuard = stepBody.IndexOf("if (_lastStatus == null || _autoAiBusy)", StringComparison.Ordinal) >= 0;
                var yes = !autoOff && !aiOff && calls == 0 && stepGuard && makeGuard && busyGuard &&
                          !File.Exists(EmphasisExport.JsonPathFor(path)) &&
                          !File.Exists(EmphasisExport.TxtPathFor(path));
                Program.Check(yes,
                    "round 67 auto emphasis off: the gate makes no request even with a key file and a song, no .emph file " +
                    "is made, and the app checks both AI switches and its busy guard before its only AI call " +
                    "(calls " + calls + ", step " + stepGuard + ", make " + makeGuard + ", busy " + busyGuard + ")");
            }
            finally
            {
                EmphasisAi.Post = oldPost;
                Environment.SetEnvironmentVariable("APPDATA", oldAppData);
            }
        }

        // ------------------------------------------------------------ helpers

        private static string KeyFolder(string root, string name)
        {
            var appData = Path.Combine(root, name);
            var keyDir = Path.Combine(appData, "LiftoffLyrics");
            Directory.CreateDirectory(keyDir);
            File.WriteAllText(Path.Combine(keyDir, "groq.key"), FakeKey + "\n", new UTF8Encoding(false));
            return appData;
        }

        private static string WriteLyric(string dir, string name, string text)
        {
            var path = Path.Combine(dir, name);
            File.WriteAllText(path, text, new UTF8Encoding(false));
            return path;
        }

        private static string Reply(string content)
        {
            var sb = new StringBuilder();
            sb.Append("{\"choices\":[{\"message\":{\"content\":");
            SimpleJson.AppendString(sb, content);
            sb.Append("}}]}");
            return sb.ToString();
        }

        private static string BuildMarks(int[] lines, int[] words)
        {
            var sb = new StringBuilder();
            sb.Append("{\"marks\":[");
            for (var i = 0; i < lines.Length; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append("{\"line\":").Append(lines[i].ToString(CultureInfo.InvariantCulture))
                    .Append(",\"word\":").Append(words[Math.Min(i, words.Length - 1)].ToString(CultureInfo.InvariantCulture))
                    .Append(",\"time\":1.0,\"effect\":\"glow\",\"reason\":\"test mark\",\"hue\":0}");
            }

            sb.Append("]}");
            return sb.ToString();
        }

        private static string PlanSignature(EmphasisPlan plan, LyricTrack track)
        {
            if (plan == null || track == null)
            {
                return string.Empty;
            }

            var sb = new StringBuilder();
            sb.Append(plan.Source).Append('|').Append(plan.EmphasisedWords).Append('|');
            for (var l = 0; l < track.Lines.Count; l++)
            {
                var words = track.Lines[l] != null && track.Lines[l].Words != null
                    ? track.Lines[l].Words
                    : new string[0];
                for (var w = 0; w < words.Length; w++)
                {
                    var mark = plan.At(l, w);
                    sb.Append(l).Append(':').Append(w).Append(':').Append((int)mark.Fx).Append(':')
                        .Append(mark.Hue).Append(':').Append(mark.IsEmphasised ? 1 : 0).Append(';');
                }
            }

            return sb.ToString();
        }

        private sealed class OneShotServer
        {
            public string Url = string.Empty;
            public string Headers = string.Empty;
            public string Body = string.Empty;
            public int Requests;
            public string Error = string.Empty;
            public Thread Thread;

            public void Join(int milliseconds)
            {
                if (Thread != null)
                {
                    Thread.Join(milliseconds);
                }
            }
        }

        private static OneShotServer Serve(string statusLine, string body, int claimLength)
        {
            var server = new OneShotServer();
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            var port = ((IPEndPoint)listener.LocalEndpoint).Port;
            server.Url = "http://127.0.0.1:" + port.ToString(CultureInfo.InvariantCulture) + "/openai/v1/chat/completions";
            server.Thread = new Thread(delegate()
            {
                try
                {
                    using (var client = listener.AcceptTcpClient())
                    {
                        client.ReceiveTimeout = 5000;
                        var stream = client.GetStream();
                        var collected = new MemoryStream();
                        var buffer = new byte[8192];
                        var headerEnd = -1;
                        var contentLength = 0;
                        var sentContinue = false;
                        while (true)
                        {
                            var read = stream.Read(buffer, 0, buffer.Length);
                            if (read <= 0)
                            {
                                break;
                            }

                            collected.Write(buffer, 0, read);
                            var bytesNow = collected.ToArray();
                            if (headerEnd < 0)
                            {
                                var ascii = Encoding.ASCII.GetString(bytesNow);
                                headerEnd = ascii.IndexOf("\r\n\r\n", StringComparison.Ordinal);
                                if (headerEnd >= 0)
                                {
                                    server.Headers = ascii.Substring(0, headerEnd);
                                    var lengthAt = server.Headers.IndexOf("Content-Length:", StringComparison.OrdinalIgnoreCase);
                                    if (lengthAt >= 0)
                                    {
                                        var lineEnd = server.Headers.IndexOf("\r\n", lengthAt, StringComparison.Ordinal);
                                        var text = lineEnd > lengthAt
                                            ? server.Headers.Substring(lengthAt + 15, lineEnd - lengthAt - 15).Trim()
                                            : string.Empty;
                                        int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out contentLength);
                                    }

                                    if (!sentContinue && server.Headers.IndexOf("Expect: 100-continue", StringComparison.OrdinalIgnoreCase) >= 0)
                                    {
                                        var cont = Encoding.ASCII.GetBytes("HTTP/1.1 100 Continue\r\n\r\n");
                                        stream.Write(cont, 0, cont.Length);
                                        stream.Flush();
                                        sentContinue = true;
                                    }
                                }
                            }

                            if (headerEnd >= 0 && bytesNow.Length - (headerEnd + 4) >= contentLength)
                            {
                                break;
                            }
                        }

                        var all = collected.ToArray();
                        if (headerEnd >= 0)
                        {
                            server.Body = Encoding.UTF8.GetString(all, headerEnd + 4,
                                Math.Max(0, all.Length - headerEnd - 4));
                        }

                        server.Requests++;
                        var bodyBytes = Encoding.UTF8.GetBytes(body ?? string.Empty);
                        var lengthToClaim = claimLength >= 0 ? claimLength : bodyBytes.Length;
                        var head = "HTTP/1.1 " + statusLine + "\r\nContent-Type: application/json\r\nContent-Length: " +
                                   lengthToClaim.ToString(CultureInfo.InvariantCulture) + "\r\nConnection: close\r\n\r\n";
                        var headBytes = Encoding.ASCII.GetBytes(head);
                        stream.Write(headBytes, 0, headBytes.Length);
                        if (bodyBytes.Length > 0)
                        {
                            stream.Write(bodyBytes, 0, bodyBytes.Length);
                        }

                        stream.Flush();
                    }
                }
                catch (Exception exception)
                {
                    server.Error = exception.GetType().Name + ": " + exception.Message;
                }
                finally
                {
                    try { listener.Stop(); } catch { }
                }
            });
            server.Thread.IsBackground = true;
            server.Thread.Start();
            return server;
        }

        private static bool BytesEqual(byte[] a, byte[] b)
        {
            if (a == null || b == null || a.Length != b.Length)
            {
                return false;
            }

            for (var i = 0; i < a.Length; i++)
            {
                if (a[i] != b[i])
                {
                    return false;
                }
            }

            return true;
        }

        private static string Between(string text, string start, string end)
        {
            var at = text.IndexOf(start, StringComparison.Ordinal);
            if (at < 0)
            {
                return string.Empty;
            }

            var stop = text.IndexOf(end, at + start.Length, StringComparison.Ordinal);
            return stop > at ? text.Substring(at, stop - at) : text.Substring(at);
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
    }
}
