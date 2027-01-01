using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// Round 41: the .emph.json locked or unreadable while its song plays.
    /// When only the emphasis file changed and another program held it, the auto refresh
    /// loaded the track again with rule-based emphasis and logged "emphasis file changed
    /// ... the emphasis is loaded again", so the saved emphasis was silently lost and the
    /// log never said the file could not be read.
    /// </summary>
    internal static class RoundFortyOneEmphasisLockCheck
    {
        private const string Lrc =
            "[00:01.00]Shining bright tonight\n[00:05.00]Hold the line\n[00:09.00]Final word\n";

        public static void Run()
        {
            Program.Section("round 41 emphasis file locked while its song plays");
            var root = Path.Combine(Path.GetTempPath(), "ll-round41-emph-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try
            {
                CheckLockedEmphasisKeepsOld(root);
                CheckRecoveryAfterUnlock(root);
                CheckRuntimeKeepsOldTrack();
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

        private static string BuildJson(string effect)
        {
            var entries = new List<EmphasisEntry>
            {
                new EmphasisEntry
                {
                    Line = 0, Word = 0, Time = 1.0, Text = "Shining", Effect = effect,
                    Fx = EmphasisFx.Glow, Reason = "hook", Hue = 0
                }
            };
            return EmphasisExport.BuildJson("Lock Song", "Lock Artist", "Lock Song", "ai",
                EmphasisAi.Model, entries);
        }

        private static void CheckLockedEmphasisKeepsOld(string root)
        {
            var work = Path.Combine(root, "locked");
            Directory.CreateDirectory(work);
            var lyricPath = Path.Combine(work, "Lock Song.lrc");
            File.WriteAllText(lyricPath, Lrc, new UTF8Encoding(false));
            var jsonPath = EmphasisExport.JsonPathFor(lyricPath);
            File.WriteAllText(jsonPath, BuildJson("glow"), new UTF8Encoding(false));

            var watcher = new AutoRefreshWatcher(500);
            watcher.SetTarget("lock|song", lyricPath, string.Empty, 3.4);
            watcher.PollOnce();
            watcher.PollOnce();

            // The rule-based plan must differ from the saved emphasis, so a fallback is visible.
            var baseTrack = LyricFormat.Parse(Lrc, lyricPath, 3.4);
            baseTrack.SourcePath = lyricPath;
            EmphasisFile.LoadForTrack(baseTrack, lyricPath);
            var rules = Emphasis.Analyse(baseTrack);
            var savedDiffers = baseTrack.Emphasis.Source == "file" &&
                               baseTrack.Emphasis.At(0, 0).Fx == EmphasisFx.Glow &&
                               rules.At(0, 0).Fx != EmphasisFx.Glow;

            // A new emphasis file is written, then another program holds it open.
            File.WriteAllText(jsonPath, BuildJson("pulse"), new UTF8Encoding(false));
            File.SetLastWriteTimeUtc(jsonPath, DateTime.UtcNow.AddSeconds(4));
            AutoRefreshResult result;
            bool armed;
            bool fired;
            bool taken;
            using (var hold = new FileStream(jsonPath, FileMode.Open, FileAccess.ReadWrite,
                       FileShare.None))
            {
                armed = watcher.PollOnce();
                fired = watcher.PollOnce();
                taken = watcher.TryTake(out result);
            }

            var afterPoll = watcher.PollOnce();
            AutoRefreshResult repeat;
            var noRepeat = !watcher.TryTake(out repeat) && watcher.ResultsBuilt == 1;
            var line = result != null ? result.LogLine : string.Empty;
            var lockedOk = taken && result != null && result.Kind == AutoRefreshKind.Emphasis &&
                           result.Track == null && !armed && fired && !afterPoll && noRepeat &&
                           line.StartsWith("Auto refresh: ", StringComparison.Ordinal) &&
                           line.IndexOf("Lock Song.emph.json", StringComparison.Ordinal) >= 0 &&
                           line.IndexOf("busy or locked", StringComparison.Ordinal) >= 0 &&
                           line.IndexOf("old emphasis stays", StringComparison.Ordinal) >= 0 &&
                           line.IndexOf("loaded again", StringComparison.Ordinal) < 0 &&
                           line.Length <= 220 &&
                           line.IndexOf(work, StringComparison.Ordinal) < 0 &&
                           line.IndexOf('\n') < 0 && line.IndexOf('\r') < 0;
            watcher.Dispose();

            Program.Check(savedDiffers && lockedOk,
                "round 41 locked emphasis file: a saved emphasis that differs from rule-based marks stays in place, " +
                "the watcher builds no new track and logs one plain line that names Lock Song.emph.json, says it is busy " +
                "or locked and that the old emphasis stays, with no full path and no repeat poll (line '" + line + "')");
        }

        private static void CheckRecoveryAfterUnlock(string root)
        {
            var work = Path.Combine(root, "recover");
            Directory.CreateDirectory(work);
            var lyricPath = Path.Combine(work, "Lock Song.lrc");
            File.WriteAllText(lyricPath, Lrc, new UTF8Encoding(false));
            var jsonPath = EmphasisExport.JsonPathFor(lyricPath);
            File.WriteAllText(jsonPath, BuildJson("glow"), new UTF8Encoding(false));

            var watcher = new AutoRefreshWatcher(500);
            watcher.SetTarget("recover|song", lyricPath, string.Empty, 3.4);
            watcher.PollOnce();
            watcher.PollOnce();

            File.WriteAllText(jsonPath, BuildJson("pulse"), new UTF8Encoding(false));
            File.SetLastWriteTimeUtc(jsonPath, DateTime.UtcNow.AddSeconds(4));
            AutoRefreshResult locked;
            using (var hold = new FileStream(jsonPath, FileMode.Open, FileAccess.ReadWrite,
                       FileShare.None))
            {
                watcher.PollOnce();
                watcher.PollOnce();
                watcher.TryTake(out locked);
            }

            // After the lock is gone the file is saved again: the new emphasis loads once.
            File.WriteAllText(jsonPath, BuildJson("pulse"), new UTF8Encoding(false));
            File.SetLastWriteTimeUtc(jsonPath, DateTime.UtcNow.AddSeconds(9));
            watcher.PollOnce();
            watcher.PollOnce();
            AutoRefreshResult fresh;
            var freshTaken = watcher.TryTake(out fresh);
            var built = watcher.ResultsBuilt;
            watcher.Dispose();

            var freshOk = freshTaken && fresh != null && fresh.Kind == AutoRefreshKind.Emphasis &&
                          fresh.Track != null && fresh.Track.Emphasis != null &&
                          fresh.Track.Emphasis.Source == "file" &&
                          fresh.Track.Emphasis.At(0, 0).Fx == EmphasisFx.Pulse &&
                          fresh.Track.Count == 3 &&
                          built == 2 &&
                          fresh.LogLine.IndexOf("emphasis file changed", StringComparison.Ordinal) >= 0;

            Program.Check(locked != null && locked.Track == null && freshOk,
                "round 41 emphasis file recovery: while the file is held no new track is built; after the lock is gone the saved emphasis loads once and the three lyric lines are kept");
        }

        private static void CheckRuntimeKeepsOldTrack()
        {
            var runtime = File.ReadAllText(Path.Combine("src", "LiftoffLyrics", "LyricRuntime.cs"))
                .Replace("\r\n", "\n").Replace('\r', '\n');
            var start = runtime.IndexOf("private void StepAutoRefresh(double now, bool useLocal)",
                StringComparison.Ordinal);
            var end = start >= 0
                ? runtime.IndexOf("private void ", start + 10, StringComparison.Ordinal)
                : -1;
            var body = start >= 0 && end > start ? runtime.Substring(start, end - start) : string.Empty;
            var nullAt = body.IndexOf("if (result.Track == null)", StringComparison.Ordinal);
            var deliverAt = body.IndexOf("_conductor.Deliver(", StringComparison.Ordinal);
            var logAt = body.IndexOf("result.LogLine", nullAt, StringComparison.Ordinal);
            var wiringOk = nullAt >= 0 && deliverAt > nullAt && logAt > nullAt &&
                           body.IndexOf("ClearWordsForChange();", nullAt, StringComparison.Ordinal) > deliverAt;

            Program.Check(wiringOk,
                "round 41 runtime wiring: when the refresh result has no track, the step logs the plain line and leaves the old words and emphasis in place; a delivered track still clears and places the new words");
        }
    }
}
