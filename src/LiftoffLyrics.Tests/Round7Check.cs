using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.119.0: the round 7 hardening pass. One offline check per small fix:
    /// atomic saves, round 6 edge cases, stale upgrade cleanup, unicode labels and
    /// the first-run no-network message. No game, audio file or network is needed.
    /// </summary>
    internal static class Round7Check
    {
        public static void Run()
        {
            Program.Section("round 7 hardening (1.119.0)");

            var root = Path.Combine("testout", "round7");
            if (Directory.Exists(root))
            {
                Directory.Delete(root, true);
            }

            Directory.CreateDirectory(root);

            // 1. Offset and song saves swap a flushed temp file in; a reader never sees an empty
            // or half-written file while saves run.
            var atomicPath = Path.Combine(root, "atomic-offsets.txt");
            var atomicFile = new NudgeFile(atomicPath);
            atomicFile.Set("Atomic Artist", "Atomic Song", 1.0);
            var stop = false;
            var badReads = 0;
            var reader = new Thread(delegate()
            {
                while (!Volatile.Read(ref stop))
                {
                    var read = FileResilience.ReadText(atomicPath, 65536);
                    if (read.State == SafeFileState.Empty || read.State == SafeFileState.Corrupt)
                    {
                        Interlocked.Increment(ref badReads);
                    }
                }
            });
            reader.IsBackground = true;
            reader.Start();
            for (var i = 0; i < 120; i++)
            {
                atomicFile.Set("Atomic Artist", "Atomic Song " + i.ToString(CultureInfo.InvariantCulture),
                    1.0 + i * 0.05);
            }

            Volatile.Write(ref stop, true);
            reader.Join(2000);
            var librarySource = Read("src", "LiftoffLyrics.Core", "FileResilience.cs");
            var atomicBlock = Slice(librarySource,
                "public static bool WriteAtomicSharedBytes", "catch (Exception exception)");
            var atomicOk = atomicBlock.Length > 0 &&
                           atomicBlock.Contains("stream.Flush(true)") &&
                           atomicBlock.Contains("ReplaceWholeFile(temp, path)") &&
                           librarySource.Contains("MoveFileExW(temp, path, MoveFileReplaceExisting | MoveFileWriteThrough)") &&
                           !atomicBlock.Contains("File.Delete(path)") &&
                           badReads == 0 &&
                           !File.Exists(atomicPath + ".tmp") &&
                           Math.Abs(new NudgeFile(atomicPath).Get("Atomic Artist", "Atomic Song 119") - 6.95) < 0.01;
            Program.Check(atomicOk,
                "offset saves flush and replace the file atomically, and a reader never sees a half-written file");

            // 2. A save that cannot write leaves the old offset file complete.
            var failPath = Path.Combine(root, "fail-offsets.txt");
            File.WriteAllText(failPath, "old|song\t2.00\n");
            Directory.CreateDirectory(failPath + ".tmp");
            string failError;
            var failSaved = FileResilience.WriteAtomic(failPath, "new|song\t3.00\n", out failError);
            Program.Check(!failSaved && !string.IsNullOrEmpty(failError) &&
                          File.ReadAllText(failPath) == "old|song\t2.00\n",
                "a failed save leaves the old offset file untouched and reports the error");

            // 3. The cap note says what really happened (one old entry removed, not "oldest").
            var capPath = Path.Combine(root, "cap-offsets.txt");
            var capFile = new NudgeFile(capPath);
            for (var i = 0; i < 402; i++)
            {
                capFile.Set("Cap Artist", "Song " + i.ToString(CultureInfo.InvariantCulture), 1.0);
            }

            var capSongsPath = Path.Combine(root, "cap-songs.txt");
            var capSongs = new SongStore(capSongsPath);
            for (var i = 0; i < 402; i++)
            {
                capSongs.SetTap("Cap Artist", "Song " + i.ToString(CultureInfo.InvariantCulture), 0.5, 2);
            }

            Program.Check(capFile.LastMessage.IndexOf("one old entry was removed", StringComparison.Ordinal) >= 0 &&
                          capFile.LastMessage.IndexOf("oldest entry", StringComparison.Ordinal) < 0 &&
                          capSongs.LastMessage.IndexOf("one old entry was removed", StringComparison.Ordinal) >= 0 &&
                          capSongs.LastMessage.IndexOf("oldest entry", StringComparison.Ordinal) < 0,
                "the 400-entry cap note says one old entry was removed instead of claiming the oldest");

            // 4. Saving from the app or F2 window keeps that offset when the audio length arrives late.
            var saveLrc = LyricFormat.Parse("[00:08.00]first sung line\n[00:12.00]second line\n", "save.lrc", 3.4);
            var savePath = Path.Combine(root, "save-offsets.txt");
            var saveStore = new NudgeFile(savePath);
            saveStore.Set("Save Artist", "Save Song", 270.0, -30.0);
            var saveConductor = new LyricConductor { Nudges = saveStore };
            saveConductor.FindLyrics = delegate(string artist, string title) { return saveLrc; };
            var noLength = new NowPlayingSnapshot
            {
                Title = "Save Song", Artist = "Save Artist", Playing = true, Position = 0.0,
                Duration = 0.0, HasPosition = true, UpdatedUnix = 1000.0
            };
            var withLength = new NowPlayingSnapshot
            {
                Title = "Save Song", Artist = "Save Artist", Playing = true, Position = 1.0,
                Duration = 270.0, HasPosition = true, UpdatedUnix = 1000.2
            };
            saveConductor.Poll(noLength, 1000.0, 0.0, 0.016);
            saveConductor.MarkOffsetTouched();
            saveConductor.Poll(withLength, 1000.2, 0.2, 0.016);
            var runtime = Read("src", "LiftoffLyrics", "LyricRuntime.cs");
            var saveBlock = Slice(runtime, "public bool WindowSaveOffset()", "public void WindowForgetOffset()");
            Program.Check(Math.Abs(saveConductor.Clock.Offset) < 0.005 &&
                          saveBlock.Contains("_conductor.MarkOffsetTouched();") &&
                          saveBlock.IndexOf("_conductor.MarkOffsetTouched();", StringComparison.Ordinal) <
                          saveBlock.IndexOf("_hintText = \"saved \"", StringComparison.Ordinal),
                "saving from the app or F2 window stops a late audio length from replacing the saved offset");

            // 5. A command written just before the game starts is not dropped as stale.
            var folder = Path.Combine(root, "bridge-same-second");
            var commands = Path.Combine(folder, "control", "commands");
            Directory.CreateDirectory(commands);
            var samePath = Path.Combine(commands, "start.cmd");
            File.WriteAllText(samePath, "protocol=2\naction=nudge\nvalue=0.1\n");
            File.SetLastWriteTimeUtc(samePath, DateTime.UtcNow.AddMilliseconds(-500));
            var bridge = new ControlBridge(folder);
            var applied = 0;
            bridge.Tick(1000.0, null, delegate { applied++; return true; }, null);
            Program.Check(applied == 1 && !File.Exists(samePath),
                "a command written just before the game starts in the same second still runs");

            // 6. A busy queue keeps a dropped lookup unasked over several tries and runs it later.
            var tries = 0;
            var busyConductor = new LyricConductor();
            busyConductor.FindLyrics = delegate(string artist, string title) { return null; };
            busyConductor.TryRequestLookup = delegate(string artist, string title)
            {
                if (tries < 2)
                {
                    tries++;
                    return false;
                }

                tries++;
                return true;
            };
            busyConductor.Poll(new NowPlayingSnapshot
            {
                Title = "Busy Song", Artist = "Busy Artist", Playing = true, Position = 1.0,
                Duration = 200.0, HasPosition = true, UpdatedUnix = 1000.0
            }, 1000.0, 0.0, 0.016);
            var firstRetry = busyConductor.RetryLookup();
            var secondRetry = busyConductor.RetryLookup();
            var thirdRetry = busyConductor.RetryLookup();
            var busyBlock = Slice(runtime, "if (!_fetcher.Request(_conductor.Artist, _conductor.Title, _lastDuration, true))",
                "ShowPanel(now);");
            Program.Check(!firstRetry && secondRetry && !thirdRetry &&
                          busyConductor.WasLookedUp("Busy Artist", "Busy Song") &&
                          busyConductor.LookupsStarted == 1 &&
                          busyBlock.Contains("UserMessages.LookupBusy") &&
                          busyBlock.Contains("_hintText = \"lookup busy; try again\""),
                "a busy lookup queue keeps the song unasked and retries it until it is queued, with a clear hint");

            // 7. Upgrade removes old shader bundles, shader folders and stale docs, with backup.
            var install = Read("Install.ps1");
            Program.Check(install.Contains("$legacyShaderFiles = @(") &&
                          install.Contains("LiftoffLyricsShaders.bundle") &&
                          install.Contains("$legacyFolders = @(") &&
                          install.Contains("foreach ($legacyChild in @(Get-ChildItem -LiteralPath $legacyFolder -Recurse -File") &&
                          install.Contains("$installedDocsDir = Join-Path $gameRoot $docsRel") &&
                          install.Contains("if (-not $seenRel.Contains($oldDocRel) -and -not (Test-ProtectedRelativePath $oldDocRel))") &&
                          install.Contains("$legacyPaths.Add($oldDoc.FullName)") &&
                          install.Contains("Remove-Item -LiteralPath $legacyFolder -Recurse -Force") &&
                          install.Contains("Copy-Item -LiteralPath $legacyPath -Destination $backupFile -Force"),
                "the installer backs up and removes old shader bundles, shader folders and stale docs on upgrade");

            // 8. Shortening a long or emoji title never cuts a surrogate pair in half.
            var longEmoji = "ab\uD83D\uDE00cdef";
            var cleanMessage = UserMessages.Clean(longEmoji, 6);
            var cleanOneLine = ControlAppText.OneLine(longEmoji, 6);
            Program.Check(cleanMessage == "ab..." && cleanOneLine == "ab..." &&
                          !cleanMessage.Contains("\uD83D") && !cleanOneLine.Contains("\uD83D") &&
                          !cleanMessage.Contains("\uDE00") && !cleanOneLine.Contains("\uDE00"),
                "shortened status and title text keeps unicode surrogate pairs whole");

            // 9. The F2 window fits a tiny or high-DPI screen and shortens long song/status text.
            var mouse = Read("src", "LiftoffLyrics", "MouseWindow.cs");
            Program.Check(mouse.Contains("Mathf.Min(640f, Mathf.Max(120f, Screen.width - 40f))") &&
                          mouse.Contains("Mathf.Min(680f, Mathf.Max(120f, Screen.height - 40f))") &&
                          mouse.Contains("Mathf.Min(_rect.width, Screen.width)") &&
                          mouse.Contains("Mathf.Min(_rect.height, Screen.height)") &&
                          mouse.Contains("GUILayout.Label(UserMessages.Clean(_host.SongName, 60), _big);") &&
                          mouse.Contains("_runtime != null ? _runtime.WindowOffsetStatus : \"no song yet\", 100)") &&
                          mouse.Contains("GUILayout.Label(\"Status: \" + UserMessages.Clean("),
                "the F2 window fits tiny screens and keeps long or unicode titles and status lines inside the window");

            // 10. First run with no network returns at once, writes no cached miss and names the reason.
            var offlineFolder = Path.Combine(root, "offline-lyrics");
            Directory.CreateDirectory(offlineFolder);
            var watch = Stopwatch.StartNew();
            var offline = LyricLookup.Fetch(offlineFolder, "Offline Artist", "Offline Song", 200.0,
                "http://127.0.0.1:1/", 300, DateTime.UtcNow, false);
            watch.Stop();
            Program.Check((offline.Outcome == LyricLookupOutcome.Offline || offline.Outcome == LyricLookupOutcome.Timeout) &&
                          !offline.Found && !offline.FromCache && !offline.MissCached &&
                          offline.Reason.Length > 0 && offline.Detail.Length > 0 &&
                          Directory.GetFiles(offlineFolder).Length == 0 &&
                          watch.ElapsedMilliseconds < 3000 &&
                          runtime.Contains("\"online lyrics lookup could not reach the internet\""),
                "with no network the lookup returns quickly, writes no miss note and shows a clear reason");

            // 11. A missing lookup service tells the player instead of doing nothing.
            Program.Check(runtime.Contains("_lookupProblem = UserMessages.LookupUnavailable") &&
                          Read("src", "LiftoffLyrics.Core", "UserMessages.cs")
                              .Contains("LookupUnavailable = \"online lookup is not available\""),
                "when the lookup service is missing the player sees \"online lookup is not available\"");
        }

        private static string Slice(string text, string start, string end)
        {
            var from = text.IndexOf(start, StringComparison.Ordinal);
            if (from < 0)
            {
                return string.Empty;
            }

            var to = text.IndexOf(end, from + start.Length, StringComparison.Ordinal);
            return to > from ? text.Substring(from, to - from) : string.Empty;
        }

        private static string Read(params string[] parts)
        {
            var path = Path.Combine(parts);
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }
    }
}
