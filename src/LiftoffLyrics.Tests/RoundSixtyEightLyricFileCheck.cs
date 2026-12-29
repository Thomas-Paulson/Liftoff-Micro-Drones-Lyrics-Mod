using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.161.79 check for a lyric file that is written, locked, deleted or replaced on disk
    /// while the mod has it open or is playing it. A lyric file locked for a moment by
    /// another app was not retried and was refused as "corrupt" with the OS path text, and
    /// the auto refresh only said "could not be read" for a missing or locked lyric file.
    /// </summary>
    internal static class RoundSixtyEightLyricFileCheck
    {
        private const string LrcLock =
            "[00:01.00]lock line one\n[00:05.00]lock line two\n";

        private const string LrcWatchOne =
            "[ti:Watch Song]\n[00:01.00]watch line one\n[00:05.00]watch line two\n";

        private const string LrcWatchTwo =
            "[ti:Watch Song]\n[00:01.00]watch line one\n[00:05.00]watch line two\n[00:09.00]watch line three\n";

        private const string LrcWatchThree =
            "[ti:Watch Song]\n[00:01.00]watch line one\n[00:05.00]watch line two\n[00:09.00]watch line four\n";

        public static void Run()
        {
            Program.Section("round 68 lyric file edited, locked or deleted on disk: redraw, plain refusal, no stale copy, no write back");
            var root = Path.Combine(Path.GetTempPath(), "ll-round68-lyric-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try
            {
                CheckLockedLyricFile(root);
                CheckLockedInWatcher(root);
                CheckDeletedWhilePlaying(root);
                CheckFreshVersionAndUserFile(root);
                CheckWiring();
            }
            finally
            {
                try
                {
                    Directory.Delete(root, true);
                }
                catch (Exception)
                {
                    // A temp folder that will not delete must not fail the check.
                }
            }
        }

        // ------------------------------------------------------------ locked lyric file

        private static void CheckLockedLyricFile(string root)
        {
            var work = Path.Combine(root, "locked");
            Directory.CreateDirectory(work);
            var path = Path.Combine(work, "Lock Song.lrc");
            File.WriteAllText(path, LrcLock, new UTF8Encoding(false));

            var logs = new List<string>();
            var library = new LyricLibrary(work, null, logs.Add) { PlainLineSeconds = 3.4 };

            // A lock that lasts a moment: one clean retry path reads the file.
            var hold = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
            var start = new ManualResetEvent(false);
            var helper = new Thread(delegate()
            {
                start.WaitOne();
                var spin = Stopwatch.StartNew();
                while (spin.ElapsedMilliseconds < 2)
                {
                    Thread.Yield();
                }

                try
                {
                    hold.Dispose();
                }
                catch (Exception)
                {
                }
            });
            helper.IsBackground = true;
            helper.Priority = ThreadPriority.AboveNormal;
            helper.Start();
            start.Set();
            var retryTrack = library.Load(path, 3.4);
            helper.Join(2000);
            var momentaryOk = retryTrack != null && retryTrack.Count == 2 &&
                              retryTrack.Lines[0].Text == "lock line one";

            // A lock that stays: a plain refusal, quickly, with no full path and no "corrupt".
            string lockedProblem;
            long elapsedMs;
            LyricTrack lockedTrack;
            using (var holdAgain = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                var watch = Stopwatch.StartNew();
                lockedTrack = library.Load(path, 3.4);
                watch.Stop();
                elapsedMs = watch.ElapsedMilliseconds;
                lockedProblem = library.LastProblem;
            }

            var afterTrack = library.Load(path, 3.4);
            var busyLine = string.Empty;
            for (var i = 0; i < logs.Count; i++)
            {
                if (logs[i].IndexOf("busy or locked", StringComparison.Ordinal) >= 0)
                {
                    busyLine = logs[i];
                }
            }

            var plain = lockedTrack == null && elapsedMs < 400 &&
                        lockedProblem.IndexOf("busy or locked", StringComparison.Ordinal) >= 0 &&
                        lockedProblem.IndexOf("Lock Song.lrc", StringComparison.Ordinal) >= 0 &&
                        lockedProblem.IndexOf("skipped", StringComparison.Ordinal) >= 0 &&
                        lockedProblem.IndexOf("corrupt", StringComparison.OrdinalIgnoreCase) < 0 &&
                        lockedProblem.IndexOf(work, StringComparison.Ordinal) < 0 &&
                        lockedProblem.IndexOf('\n') < 0 && lockedProblem.IndexOf('\r') < 0;
            var logOk = logs.Count == 1 && busyLine.Length > 0 && busyLine.Length <= 220 &&
                        busyLine.IndexOf(work, StringComparison.Ordinal) < 0 &&
                        busyLine.IndexOf('\n') < 0 && busyLine.IndexOf('\r') < 0;
            var afterOk = afterTrack != null && afterTrack.Count == 2 &&
                          afterTrack.Lines[1].Text == "lock line two";

            Program.Check(momentaryOk && plain && logOk && afterOk,
                "round 68 locked lyric file: a lock that lasts a moment is retried and the file loads; a lock that stays is refused quickly (" +
                elapsedMs + " ms) with one plain line that says busy or locked, names the file, is not called corrupt and has no full path; after the lock is gone the same load works");
        }

        // ------------------------------------------------------------ locked lyric file in the watcher

        private static void CheckLockedInWatcher(string root)
        {
            var work = Path.Combine(root, "watch-locked");
            Directory.CreateDirectory(work);
            var path = Path.Combine(work, "Watch Song.lrc");
            File.WriteAllText(path, LrcWatchOne, new UTF8Encoding(false));

            var watcher = new AutoRefreshWatcher(500);
            watcher.SetTarget("watch|song", path, string.Empty, 3.4);
            watcher.PollOnce();
            watcher.PollOnce();

            File.WriteAllText(path, LrcWatchTwo, new UTF8Encoding(false));
            File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddSeconds(4));
            var hold = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
            AutoRefreshResult locked;
            bool armed, fired, taken;
            try
            {
                armed = watcher.PollOnce();
                fired = watcher.PollOnce();
                taken = watcher.TryTake(out locked);
            }
            finally
            {
                hold.Dispose();
            }

            var lockedLine = locked != null ? locked.LogLine : string.Empty;
            var lockedOk = taken && locked != null && locked.Kind == AutoRefreshKind.Lyric &&
                           locked.Track == null &&
                           armed == false && fired &&
                           lockedLine.StartsWith("Auto refresh: ", StringComparison.Ordinal) &&
                           lockedLine.IndexOf("Watch Song.lrc", StringComparison.Ordinal) >= 0 &&
                           lockedLine.IndexOf("busy or locked", StringComparison.Ordinal) >= 0 &&
                           lockedLine.IndexOf("old words stay", StringComparison.Ordinal) >= 0 &&
                           lockedLine.Length <= 220 &&
                           lockedLine.IndexOf(work, StringComparison.Ordinal) < 0 &&
                           lockedLine.IndexOf('\n') < 0 && lockedLine.IndexOf('\r') < 0;

            File.WriteAllText(path, LrcWatchThree, new UTF8Encoding(false));
            File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddSeconds(9));
            watcher.PollOnce();
            watcher.PollOnce();
            AutoRefreshResult fresh;
            var freshTaken = watcher.TryTake(out fresh);
            var freshOk = freshTaken && fresh != null && fresh.Track != null &&
                          fresh.Track.Count == 3 &&
                          fresh.Track.Lines[0].Text == "watch line one" &&
                          fresh.Track.Lines[2].Text == "watch line four";
            watcher.Dispose();

            Program.Check(lockedOk && freshOk,
                "round 68 locked lyric file in the auto refresh: while another app holds the file the watcher builds no words and logs one plain line that says busy or locked and that the old words stay; after the save the new complete words load once (line '" +
                lockedLine + "')");
        }

        // ------------------------------------------------------------ deleted while playing

        private static void CheckDeletedWhilePlaying(string root)
        {
            var work = Path.Combine(root, "deleted");
            Directory.CreateDirectory(work);
            var path = Path.Combine(work, "Gone Song.lrc");
            File.WriteAllText(path, LrcLock, new UTF8Encoding(false));

            var watcher = new AutoRefreshWatcher(500);
            watcher.SetTarget("gone|song", path, string.Empty, 3.4);
            watcher.PollOnce();
            watcher.PollOnce();

            File.Delete(path);
            watcher.PollOnce();
            watcher.PollOnce();
            AutoRefreshResult gone;
            var taken = watcher.TryTake(out gone);
            var afterPoll = watcher.PollOnce();
            AutoRefreshResult repeat;
            var noRepeat = !watcher.TryTake(out repeat) && watcher.ResultsBuilt == 1;
            watcher.Dispose();

            var goneLine = gone != null ? gone.LogLine : string.Empty;
            var watcherOk = taken && gone != null && gone.Kind == AutoRefreshKind.Lyric &&
                            gone.Track == null && !afterPoll && noRepeat &&
                            goneLine.StartsWith("Auto refresh: ", StringComparison.Ordinal) &&
                            goneLine.IndexOf("Gone Song.lrc", StringComparison.Ordinal) >= 0 &&
                            goneLine.IndexOf("missing", StringComparison.Ordinal) >= 0 &&
                            goneLine.IndexOf("old words stay", StringComparison.Ordinal) >= 0 &&
                            goneLine.Length <= 220 &&
                            goneLine.IndexOf(work, StringComparison.Ordinal) < 0 &&
                            goneLine.IndexOf('\n') < 0 && goneLine.IndexOf('\r') < 0;

            var logs = new List<string>();
            var library = new LyricLibrary(work, null, logs.Add) { PlainLineSeconds = 3.4 };
            LyricTrack none = null;
            var threw = false;
            try
            {
                none = library.Load(path, 3.4);
            }
            catch (Exception)
            {
                threw = true;
            }

            var missingProblem = library.LastProblem;
            var nextLoadOk = !threw && none == null &&
                             missingProblem.IndexOf("not found", StringComparison.Ordinal) >= 0 &&
                             missingProblem.IndexOf("Gone Song.lrc", StringComparison.Ordinal) >= 0 &&
                             missingProblem.IndexOf("skipped", StringComparison.Ordinal) >= 0 &&
                             logs.Count == 1 && logs[0].IndexOf("Gone Song.lrc", StringComparison.Ordinal) >= 0;

            // The words already on screen keep their own timing while the file is gone.
            var oldTrack = LyricFormat.Parse(LrcLock, path, 3.4).Finish();
            oldTrack.SourcePath = path;
            var conductor = new LyricConductor();
            conductor.FindLyrics = delegate(string artist, string title) { return null; };
            conductor.RequestLookup = delegate(string artist, string title) { };
            var first = new NowPlayingSnapshot
            {
                Artist = "Gone", Title = "Song", Position = 1.0, Duration = 20.0,
                Playing = true, HasPosition = true, UpdatedUnix = 1000.0
            };
            conductor.Poll(first, 1000.0, 0.0, 0.016);
            var delivered = conductor.Deliver("Gone", "Song", oldTrack);
            var second = new NowPlayingSnapshot
            {
                Artist = "Gone", Title = "Song", Position = 5.4, Duration = 20.0,
                Playing = true, HasPosition = true, UpdatedUnix = 1005.4
            };
            conductor.Poll(second, 1005.4, 5.4, 0.016);
            var timingOk = delivered && ReferenceEquals(conductor.Track, oldTrack) &&
                           conductor.Track.Count == 2 &&
                           Math.Abs(conductor.Track.Lines[0].Start - 1.0) < 1e-6 &&
                           Math.Abs(conductor.Track.Lines[1].Start - 5.0) < 1e-6 &&
                           conductor.LineIndex == 1;

            Program.Check(watcherOk && nextLoadOk && timingOk,
                "round 68 lyric file deleted while the song plays: the watcher builds no words and logs one plain line that says the file is missing and that the old words stay; the next load reports the file as not found plainly with no crash; the track already delivered keeps its cue times and line at the same clock position (line '" +
                goneLine + "')");
        }

        // ------------------------------------------------------------ fresh version, no write back

        private static void CheckFreshVersionAndUserFile(string root)
        {
            var freshDir = Path.Combine(root, "fresh");
            Directory.CreateDirectory(freshDir);
            var path = Path.Combine(freshDir, "Edit Artist - Edit Song.lrc");
            const string first = "[00:01.00]old words one\n[00:05.00]old words two\n";
            const string second = "[00:01.00]new words one\n[00:05.00]new words two\n";
            File.WriteAllText(path, first, new UTF8Encoding(false));
            var ticks = File.GetLastWriteTimeUtc(path);
            var library = new LyricLibrary(freshDir) { PlainLineSeconds = 3.4 };
            library.Refresh();
            var matchOne = library.FindSong("Edit Artist", "Edit Song");
            var trackOne = matchOne.Found ? library.Load(matchOne.Path, 3.4) : null;

            // Same length and same write time: only a fresh read sees the new words.
            File.WriteAllText(path, second, new UTF8Encoding(false));
            File.SetLastWriteTimeUtc(path, ticks);
            library.Refresh();
            var matchTwo = library.FindSong("Edit Artist", "Edit Song");
            var trackTwo = matchTwo.Found ? library.Load(matchTwo.Path, 3.4) : null;
            var freshOk = trackOne != null && trackOne.Count == 2 && trackOne.Lines[0].Text == "old words one" &&
                          trackTwo != null && trackTwo.Count == 2 && trackTwo.Lines[0].Text == "new words one" &&
                          trackTwo.Lines[1].Text == "new words two" &&
                          File.ReadAllText(path) == second;

            // Two-part save in the watcher: a truncated body for a moment builds no words.
            var work = Path.Combine(root, "two-part");
            Directory.CreateDirectory(work);
            var watchPath = Path.Combine(work, "Two Song.lrc");
            File.WriteAllText(watchPath, LrcWatchOne, new UTF8Encoding(false));
            var watcher = new AutoRefreshWatcher(500);
            watcher.SetTarget("two|song", watchPath, string.Empty, 3.4);
            watcher.PollOnce();
            watcher.PollOnce();
            File.WriteAllText(watchPath, "[ti:Watch Song]\n[00:01.00]watch line one\n[00:05.00]wa",
                new UTF8Encoding(false));
            File.SetLastWriteTimeUtc(watchPath, DateTime.UtcNow.AddSeconds(4));
            var partArmed = watcher.PollOnce();
            AutoRefreshResult partResult;
            var partTaken = watcher.TryTake(out partResult);
            File.WriteAllText(watchPath, LrcWatchTwo, new UTF8Encoding(false));
            File.SetLastWriteTimeUtc(watchPath, DateTime.UtcNow.AddSeconds(9));
            var fullArmed = watcher.PollOnce();
            var fullFired = watcher.PollOnce();
            AutoRefreshResult fullResult;
            var fullTaken = watcher.TryTake(out fullResult);
            var built = watcher.ResultsBuilt;
            watcher.Dispose();
            var twoPartOk = !partArmed && !partTaken && !fullArmed && fullFired && fullTaken &&
                            fullResult != null && fullResult.Track != null &&
                            fullResult.Track.Count == 3 &&
                            fullResult.Track.Lines[2].Text == "watch line three" && built == 1;

            // Nothing writes back over his own lyric file.
            var protDir = Path.Combine(root, "protect");
            Directory.CreateDirectory(protDir);
            var userPath = LyricCache.PathFor(protDir, "Prot Artist", "Prot Song");
            const string userText = "[00:01.00]my own words stay here\n";
            File.WriteAllText(userPath, userText, new UTF8Encoding(false));
            var candidate = new LyricCandidate
            {
                Id = "lrclib #1", Artist = "Prot Artist", Title = "Prot Song", Duration = 180.0,
                Timed = true, Lines = 1, Source = "lrclib.net", Text = "[00:01.00]downloaded words\n"
            };
            var wroteSet = LyricCache.WriteSet(protDir, "Prot Artist", "Prot Song", candidate, 180.0, true);
            var marked = LyricCache.MarkWordChecked(protDir, "Prot Artist", "Prot Song", userText, false);
            var wroteMiss = LyricCache.WriteMiss(protDir, "Prot Artist", "Prot Song",
                new DateTime(2026, 12, 29, 12, 0, 0, DateTimeKind.Utc), "no lyrics");
            var kept = !wroteSet && !marked && !wroteMiss && File.ReadAllText(userPath) == userText;
            var loadKept = library.Load(path, 3.4) != null && File.ReadAllText(path) == second;

            Program.Check(freshOk && twoPartOk && kept && loadKept,
                "round 68 fresh version and no write back: a fresh song start reads the edited file even when its length and write time did not change (old '" +
                (trackOne != null ? trackOne.Lines[0].Text : "-") + "', new '" +
                (trackTwo != null ? trackTwo.Lines[0].Text : "-") +
                "'); a two-part save with a truncated body for a moment builds no words and the complete save loads once; loading and cache writes leave his own lyric file byte for byte");
        }

        // ------------------------------------------------------------ wiring

        private static void CheckWiring()
        {
            var resilience = File.ReadAllText(Path.Combine("src", "LiftoffLyrics.Core", "FileResilience.cs"));
            var library = File.ReadAllText(Path.Combine("src", "LiftoffLyrics.Core", "LyricLibrary.cs"));
            var refresh = File.ReadAllText(Path.Combine("src", "LiftoffLyrics.Core", "AutoRefresh.cs"));
            var normal = Norm(resilience);
            var loadStart = library.IndexOf("public LyricTrack Load(string path, double plainLineSeconds)", StringComparison.Ordinal);
            var loadEnd = loadStart >= 0 ? library.IndexOf("private void NoteOnce(", loadStart, StringComparison.Ordinal) : -1;
            var loadBody = loadStart >= 0 && loadEnd > loadStart ? library.Substring(loadStart, loadEnd - loadStart) : string.Empty;
            var readStart = normal.IndexOf("public static SafeFileReadResult ReadTextWithLatin1Fallback(", StringComparison.Ordinal);
            var readEnd = readStart >= 0 ? normal.IndexOf("private static string DecodeNonUtf8(", readStart, StringComparison.Ordinal) : -1;
            var readBody = readStart >= 0 && readEnd > readStart ? normal.Substring(readStart, readEnd - readStart) : string.Empty;
            var ok = normal.Contains("private static FileStream OpenSharedRead(string path, bool retryBusy") &&
                     normal.Contains("var attempts = retryBusy ? SharedWriteAttempts : 1;") &&
                     normal.Contains("Thread.Sleep(1 + attempt * 2);") &&
                     readBody.Contains("ReadText(path, maxBytes, true)") &&
                     readBody.IndexOf("OpenSharedRead(path, true", StringComparison.Ordinal) >= 0 &&
                     normal.IndexOf("OpenSharedRead(path, true", readStart, StringComparison.Ordinal) >= 0 &&
                     loadBody.Contains("\"Lyric file is busy or locked: \"") &&
                     loadBody.Contains("\"Lyric file could not be read: \"") &&
                     loadBody.IndexOf("if (read.State == SafeFileState.Busy || read.State == SafeFileState.Unreadable)", StringComparison.Ordinal) >= 0 &&
                     refresh.Contains("why = \"is missing\";") &&
                     refresh.Contains("why = \"is busy or locked\";") &&
                     refresh.Contains("\"; the old words stay.\"");
            Program.Check(ok,
                "round 68 wiring: the lyric reader retries a busy file a bounded number of times through one shared open helper; the lyric library gives a plain busy-or-locked or could-not-be-read refusal without the OS path text; the auto refresh names a missing or busy lyric file plainly");
        }

        private static string Norm(string text)
        {
            return (text ?? string.Empty).Replace("\r\n", "\n");
        }
    }
}
