using System;
using System.Globalization;
using System.IO;
using System.Text;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.161.75 round 46: the control app stays open while the game closes and starts
    /// again. The status reader trusted a status time up to 60 s in the future, so a
    /// status file stamped ahead of the PC clock showed an old song and a live state
    /// as if the game were still writing it. The reader now rejects a status time
    /// more than StatusFutureSeconds ahead of the app clock as stale.
    /// </summary>
    internal static class RoundFortySixReconnectStatusCheck
    {
        public static void Run()
        {
            Program.Section("round 46 control app across a game restart (1.161.75)");

            var root = Path.Combine(Path.GetTempPath(), "ll-round46-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try
            {
                var statusPath = Path.Combine(root, "status.txt");
                const double now = 5000.0;

                // 1. A status file written 30 s in the future is not trusted.
                var future = Status(now + 30.0, "Old Song");
                File.WriteAllText(statusPath, ControlProtocol.FormatStatus(future), new UTF8Encoding(false));
                var futureRead = ControlStatusReader.Read(statusPath, now);
                Program.Check(futureRead != null && futureRead.State == ControlStatusReadState.Stale &&
                              futureRead.Status == null,
                    "a status file written 30 s in the future is stale and is not applied (state " +
                    (futureRead != null ? futureRead.State.ToString() : "null") + ")");

                // 2. A status file 2 s in the future is not trusted either.
                File.WriteAllText(statusPath, ControlProtocol.FormatStatus(Status(now + 2.0, "Old Song")),
                    new UTF8Encoding(false));
                var nearFuture = ControlStatusReader.Read(statusPath, now);
                Program.Check(nearFuture != null && nearFuture.State == ControlStatusReadState.Stale &&
                              nearFuture.Status == null,
                    "a status file written 2 s in the future is stale and is not applied (state " +
                    (nearFuture != null ? nearFuture.State.ToString() : "null") + ")");

                // 3. The small gap of a normal write then read still reads as fresh.
                File.WriteAllText(statusPath, ControlProtocol.FormatStatus(Status(now + 0.5, "New Song")),
                    new UTF8Encoding(false));
                var fresh = ControlStatusReader.Read(statusPath, now);
                Program.Check(fresh != null && fresh.State == ControlStatusReadState.Ok &&
                              fresh.Status != null && fresh.Status.Song == "New Song",
                    "a status written 0.5 s ahead of the read time is accepted as fresh");

                // 4. A status file from far in the past is stale and is not applied.
                File.WriteAllText(statusPath, ControlProtocol.FormatStatus(Status(now - 600.0, "Old Song")),
                    new UTF8Encoding(false));
                var past = ControlStatusReader.Read(statusPath, now);
                Program.Check(past != null && past.State == ControlStatusReadState.Stale &&
                              past.Status == null,
                    "a status file written 600 s in the past is stale and is not applied");

                // 5. After the game was seen off, its old status stays rejected and a new
                //    game's status is accepted; the reader rejects a future-stamped status.
                var gate = new ControlAppConnectionGate();
                gate.SawGameAbsent(now);
                var oldStatus = Status(now - 4.0, "Old Song");
                var newStatus = Status(now + 0.4, "New Song");
                File.WriteAllText(statusPath, ControlProtocol.FormatStatus(Status(now + 30.0, "Old Song")),
                    new UTF8Encoding(false));
                var futureAfterRestart = ControlStatusReader.Read(statusPath, now + 1.0);
                Program.Check(gate.IsOldSession(oldStatus) && !gate.IsOldSession(newStatus) &&
                              futureAfterRestart != null &&
                              futureAfterRestart.State == ControlStatusReadState.Stale &&
                              futureAfterRestart.Status == null,
                    "the old-session gate rejects the closed game's status, accepts the new game's status, and the reader rejects a future-stamped status after the restart");

                var paths = Norm(Read("src", "LiftoffLyrics.Core", "ControlAppPaths.cs"));
                var form = Norm(Read("app", "LiftoffLyricsControl", "MainForm.cs"));
                var headless = Norm(Read("app", "LiftoffLyricsControl", "HeadlessProgram.cs"));
                Program.Check(paths.Contains("status.UpdatedUnix - unixNow > ControlProtocol.StatusFutureSeconds") &&
                              !paths.Contains("status.UpdatedUnix - unixNow > 60.0") &&
                              form.Contains("ControlStatusReader.Read(_statusPath, now)") &&
                              form.Contains("_connectionGate.IsOldSession(result.Status)") &&
                              headless.Contains("ControlStatusReader.Read(statusPath, now)") &&
                              headless.Contains("gate.IsOldSession(result.Status)"),
                    "the window and the headless app share the reader that rejects a status time ahead of the PC clock, with no per-app copy of the limit");
            }
            finally
            {
                try
                {
                    if (Directory.Exists(root))
                    {
                        Directory.Delete(root, true);
                    }
                }
                catch (Exception)
                {
                }
            }
        }

        private static ControlStatus Status(double updatedUnix, string song)
        {
            return new ControlStatus
            {
                Version = ControlProtocol.AppVersion,
                UpdatedUnix = updatedUnix,
                Song = song,
                Source = "Local file",
                HasPosition = true,
                Position = 3.0,
                Duration = 120.0,
                Playing = true,
                LyricLine = "first line",
                StatusMessage = "ready"
            };
        }

        private static string Norm(string text)
        {
            return (text ?? string.Empty).Replace("\r\n", "\n").Replace('\r', '\n');
        }

        private static string Read(params string[] parts)
        {
            var path = Path.Combine(parts);
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }
    }
}
