using System;
using System.IO;
using System.Text;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.161.47 check for the auto refresh on a song change. PollMedia cleared the manual
    /// track and choices on a new song, but kept _lyricPath, so a new song with no lyric
    /// yet still gave the watcher the old song's lyric path. A change to the old lyric or
    /// its .emph.json then built a result tagged with the new song key and the old track,
    /// and StepAutoRefresh took it because the path matched _lyricPath. The new-song branch
    /// now clears _lyricPath, like the song picker and scene reset already do.
    /// </summary>
    internal static class RoundThirtyAutoRefreshSongCheck
    {
        private const string LrcOne =
            "[00:01.00]old song first line\n[00:05.00]old song second line\n";

        public static void Run()
        {
            Program.Section("Auto refresh does not apply the old song on a song change (1.161.47)");

            var runtime = File.ReadAllText(Path.Combine("src", "LiftoffLyrics", "LyricRuntime.cs"));
            var pollStart = runtime.IndexOf("private void PollMedia(double now, double unixNow)",
                StringComparison.Ordinal);
            var pollEnd = pollStart >= 0
                ? runtime.IndexOf("private void StepAutoRefresh(", pollStart, StringComparison.Ordinal)
                : -1;
            var pollBody = pollStart >= 0 && pollEnd > pollStart
                ? runtime.Substring(pollStart, pollEnd - pollStart)
                : string.Empty;
            var changeStart = pollBody.IndexOf("else if (_conductor.SongKey != before)",
                StringComparison.Ordinal);
            var changeEnd = changeStart >= 0
                ? pollBody.IndexOf("else if (evt == ConductorEvent.Seek)", changeStart, StringComparison.Ordinal)
                : -1;
            var changeBody = changeStart >= 0 && changeEnd > changeStart
                ? pollBody.Substring(changeStart, changeEnd - changeStart)
                : string.Empty;

            var resetStart = runtime.IndexOf("private void ResetWordsForNewSong()", StringComparison.Ordinal);
            var resetEnd = resetStart >= 0
                ? runtime.IndexOf("private void ", resetStart + 10, StringComparison.Ordinal)
                : -1;
            var resetBody = resetStart >= 0 && resetEnd > resetStart
                ? runtime.Substring(resetStart, resetEnd - resetStart)
                : string.Empty;
            var sceneStart = runtime.IndexOf("private void ResetForSceneChange(string reason, int sceneHandle)",
                StringComparison.Ordinal);
            var sceneEnd = sceneStart >= 0
                ? runtime.IndexOf("private static int CurrentSceneHandle()", sceneStart, StringComparison.Ordinal)
                : -1;
            var sceneBody = sceneStart >= 0 && sceneEnd > sceneStart
                ? runtime.Substring(sceneStart, sceneEnd - sceneStart)
                : string.Empty;

            Program.Check(changeBody.Length > 0 && changeBody.IndexOf("_lyricPath = string.Empty;",
                    StringComparison.Ordinal) >= 0 &&
                          pollBody.IndexOf("StepAutoRefresh(now, useLocal);", StringComparison.Ordinal) >= 0,
                "the new-song branch in PollMedia clears _lyricPath before StepAutoRefresh gives the watcher its target");

            Program.Check(changeBody.Length > 0 &&
                          changeBody.IndexOf("_lyricPath = string.Empty;", StringComparison.Ordinal) >= 0 &&
                          resetBody.IndexOf("_lyricPath = string.Empty;", StringComparison.Ordinal) >= 0 &&
                          sceneBody.IndexOf("_lyricPath = string.Empty;", StringComparison.Ordinal) >= 0,
                "every song reset clears the lyric path: the song picker, the scene reset and a new song from the player");

            var stepStart = runtime.IndexOf("private void StepAutoRefresh(", StringComparison.Ordinal);
            var stepEnd = stepStart >= 0
                ? runtime.IndexOf("private void LogCueLine()", stepStart, StringComparison.Ordinal)
                : -1;
            var stepBody = stepStart >= 0 && stepEnd > stepStart
                ? runtime.Substring(stepStart, stepEnd - stepStart)
                : string.Empty;
            Program.Check(stepBody.Length > 0 &&
                          stepBody.IndexOf("_autoRefresh.SetTarget(songKey, songKey.Length > 0 ? _lyricPath : string.Empty",
                              StringComparison.Ordinal) >= 0 &&
                          stepBody.IndexOf("string.Equals(result.LyricPath, _lyricPath, StringComparison.OrdinalIgnoreCase)",
                              StringComparison.Ordinal) >= 0,
                "StepAutoRefresh gives the watcher _lyricPath and only accepts a lyric result for the same path");

            var root = Path.Combine(Path.GetTempPath(), "ll-round30-refresh-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            var oldLyric = Path.Combine(root, "Old Song.lrc");
            var oldEmph = EmphasisFile.JsonPathFor(oldLyric);
            var oldAudio = Path.Combine(root, "Old Song.ogg");
            var fixedQuiet = false;
            var staleWrongSong = false;
            try
            {
                File.WriteAllText(oldLyric, LrcOne, new UTF8Encoding(false));
                File.WriteAllText(oldEmph, "{\"version\":1,\"effects\":[]}", new UTF8Encoding(false));
                File.WriteAllBytes(oldAudio, new byte[] { 1, 2, 3 });

                // Fixed flow: the new song has no lyric path yet, so the watcher looks at no
                // file and a change to the old song's files builds nothing.
                var fixedWatcher = new AutoRefreshWatcher(500);
                fixedWatcher.SetTarget("new artist|new song", string.Empty, string.Empty, 3.4);
                fixedWatcher.PollOnce();
                fixedWatcher.PollOnce();
                File.WriteAllText(oldLyric, LrcOne + "[00:09.00]added later\n", new UTF8Encoding(false));
                File.SetLastWriteTimeUtc(oldLyric, DateTime.UtcNow.AddSeconds(4));
                File.WriteAllText(oldEmph, "{\"version\":1,\"effects\":[]}{\"edited\":true}", new UTF8Encoding(false));
                File.SetLastWriteTimeUtc(oldEmph, DateTime.UtcNow.AddSeconds(4));
                var staleA = fixedWatcher.PollOnce();
                var staleB = fixedWatcher.PollOnce();
                AutoRefreshResult fixedResult;
                fixedQuiet = !staleA && !staleB && !fixedWatcher.TryTake(out fixedResult) &&
                             fixedWatcher.ResultsBuilt == 0;
                fixedWatcher.Dispose();

                // Stale path (what the old code passed): the core tags the old track with the
                // new song key, so the runtime must clear _lyricPath on a song change.
                var staleWatcher = new AutoRefreshWatcher(500);
                staleWatcher.SetTarget("new artist|new song", oldLyric, string.Empty, 3.4);
                staleWatcher.PollOnce();
                staleWatcher.PollOnce();
                File.WriteAllText(oldLyric, LrcOne + "[00:11.00]added again\n", new UTF8Encoding(false));
                File.SetLastWriteTimeUtc(oldLyric, DateTime.UtcNow.AddSeconds(8));
                staleWatcher.PollOnce();
                staleWatcher.PollOnce();
                AutoRefreshResult staleResult;
                var took = staleWatcher.TryTake(out staleResult);
                staleWrongSong = took && staleResult != null &&
                                 staleResult.SongKey == "new artist|new song" &&
                                 string.Equals(staleResult.LyricPath, oldLyric, StringComparison.Ordinal) &&
                                 staleResult.Track != null &&
                                 string.Equals(staleResult.Track.SourcePath, oldLyric, StringComparison.Ordinal);
                staleWatcher.Dispose();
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

            Program.Check(fixedQuiet,
                "a new song with no lyric path yet ignores changes to the old song's lyric and emphasis files: the watcher builds no result");
            Program.Check(staleWrongSong,
                "with a stale lyric path the watcher would tag the old track with the new song key, so the new-song branch must clear the path");
        }
    }
}
