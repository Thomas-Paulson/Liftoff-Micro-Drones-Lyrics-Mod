using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.156.25 first-run pass. One offline check for each of the eight first-run rules:
    /// empty setup hint, missing lyric file name, title-only and closest-name report,
    /// automatic first start and one F1 hint, short F2/app state, one complete control
    /// list, no-file play plus live rescan, and uninstall that keeps the user folders.
    /// </summary>
    internal static class FirstRunPassCheck
    {
        public static void Run()
        {
            Program.Section("1.156.25 first-run pass");

            var runtime = Norm(Read("src", "LiftoffLyrics", "LyricRuntime.cs"));
            var form = Norm(Read("app", "LiftoffLyricsControl", "MainForm.cs"));
            var mouse = Norm(Read("src", "LiftoffLyrics", "MouseWindow.cs"));
            var protocol = Norm(Read("src", "LiftoffLyrics.Core", "ControlProtocol.cs"));
            var controls = Norm(Read("docs", "CONTROLS.md"));
            var uninstall = Norm(Read("Uninstall.ps1"));

            // 1. Fresh install with empty Music and empty lyrics: the mod loads and says
            // once where the files go; the hint is drawn even with no account or file.
            var emptyRoot = TempFolder("empty");
            try
            {
                var emptyMusic = Path.Combine(emptyRoot, "Music");
                var emptyLyrics = Path.Combine(emptyRoot, "lyrics");
                Directory.CreateDirectory(emptyMusic);
                Directory.CreateDirectory(emptyLyrics);
                var library = new LyricLibrary(emptyLyrics, emptyMusic);
                var empty = library.Refresh().Count == 0;
                var startup = LiftoffLyrics.Core.FirstRunState.StartupHint;
                var log = LiftoffLyrics.Core.FirstRunState.StartupLog(emptyMusic, emptyLyrics);
                Program.Check(empty &&
                              startup.Contains("put songs in Music") &&
                              startup.Contains(".lrc lyric files in lyrics") &&
                              startup.Length <= UserMessages.MaxLength &&
                              log.Contains(emptyMusic) && log.Contains(emptyLyrics) &&
                              runtime.Contains("FirstRunState.StartupLog(_settings.SongFolderPath,") &&
                              runtime.Contains("_hintText = FirstRunState.StartupHint;") &&
                              runtime.Contains("_hintUntil = Time.time + 10.0;") &&
                              runtime.Contains("OnScreenUi.HintLine(_hintText);"),
                    "1.156.25: an empty Music and lyrics setup loads without error and shows one short startup hint saying where songs and .lrc files go");
            }
            finally
            {
                Delete(emptyRoot);
            }

            // 2. Music but no lyric files: the message and log name the file looked for,
            // and the game keeps running with no popup.
            var noFile = UserMessages.NoLyricsFor("Daft Punk", "Get Lucky");
            var noFileAction = UserMessages.WithAction(noFile);
            Program.Check(noFile.Contains("Daft Punk - Get Lucky.lrc") &&
                          noFile.Contains("Get Lucky.lrc") &&
                          noFile.Length <= UserMessages.MaxLength &&
                          noFileAction.Contains("press Numpad 6") &&
                          noFileAction.Length <= UserMessages.MaxLength &&
                          runtime.Contains("message = UserMessages.NoLyricsFor(_conductor.Artist, _conductor.Title);") &&
                          runtime.Contains("SafeLogInfo(\"Lyrics: no lyric file in \" + _library.Folder +") &&
                          runtime.Contains("looked for \" +") &&
                          !runtime.Contains("MessageBox.Show"),
                    "1.156.25: with music but no lyric file, the game and log say which file was looked for and the game keeps running with no popup");

            // 3. No match: exact artist and title wins, title only is tried, then the
            // closest local names are reported once in the log and on the app.
            var matchRoot = TempFolder("nomatch");
            try
            {
                var folder = Path.Combine(matchRoot, "lyrics");
                Directory.CreateDirectory(folder);
                File.WriteAllText(Path.Combine(folder, "Get Lucky.lrc"), "[00:01.00]one\n");
                File.WriteAllText(Path.Combine(folder, "Daft Punk - One More Time.lrc"), "[00:01.00]two\n");
                var library = new LyricLibrary(folder);
                library.Refresh();
                var titleOnly = library.FindSong("Daft Punk", "Get Lucky");
                File.WriteAllText(Path.Combine(folder, "Daft Punk - Get Lucky.lrc"), "[00:01.00]three\n");
                library.Refresh();
                var exact = library.FindSong("Daft Punk", "Get Lucky");
                var closestLibrary = new LyricLibrary(folder);
                closestLibrary.Refresh();
                var noMatch = closestLibrary.FindSong("Daft Punk", "A Different Song");
                var closest = closestLibrary.Closest("Daft Punk", "A Different Song", 3);
                var appMessage = UserMessages.NoLyricsMatch("Daft Punk", "A Different Song", closest);
                var closestOnce = Between(runtime, "else if (_library.Files.Count > 0)",
                    "if (path != null)");
                var logCount = Regex.Matches(runtime,
                    "Lyrics: no lyric file match for '").Count;
                Program.Check(titleOnly.Found && titleOnly.FileName == "Get Lucky.lrc" &&
                              exact.Found && exact.FileName == "Daft Punk - Get Lucky.lrc" &&
                              !noMatch.Found && closest.Contains("Daft Punk - Get Lucky.lrc") &&
                              appMessage.Contains("closest:") &&
                              closestOnce.Contains("_noMatchLoggedKey") &&
                              closestOnce.Contains("closest: \" + _closestLyrics") &&
                              logCount == 1 &&
                              runtime.Contains("BuildStatusMessage()") &&
                              runtime.Contains("UserMessages.NoLyricsMatch(_conductor.Artist, _conductor.Title, _closestLyrics)") &&
                              form.Contains("Status: \" + ValueOrDash(status.StatusMessage)") &&
                              !runtime.Contains("MessageBox.Show"),
                    "1.156.25: a song with no lyric match tries artist and title then title only, then reports the closest names once in the log and app, never as a popup");
            }
            finally
            {
                Delete(matchRoot);
            }

            // 4. First start: words begin at the right place with no key press, and the
            // F1 tap-the-beat hint appears once only.
            var lrc = LyricFormat.Parse(
                "[00:02.00]line one starts here\n[00:08.00]line two follows\n", "first.lrc", 3.4);
            var conductor = new LyricConductor
            {
                FindLyrics = delegate(string artist, string title) { return lrc; }
            };
            conductor.Poll(Snapshot("First Song", "Band", 2.0, 200.0, 1000.0), 1000.0, 0.0, 0.016);
            var autoStart = conductor.Track != null && conductor.LineIndex == 0 &&
                            Math.Abs(conductor.Time - 2.0) < 0.05;
            var tapHint = LiftoffLyrics.Core.FirstRunState.TapHint("F1");
            var hintCalls = Regex.Matches(runtime, "ShowTapHintOnce\\(\\);").Count;
            Program.Check(autoStart &&
                          tapHint.Contains("Press F1 to tap the beat") &&
                          runtime.Contains("private bool _tapHintShown;") &&
                          runtime.Contains("if (_tapHintShown)") &&
                          runtime.Contains("_tapHintShown = true;") &&
                          runtime.Contains("_hintText = FirstRunState.TapHint(") &&
                          hintCalls == 1,
                    "1.156.25: first start of a song shows line one without any key press and the F1 tap-the-beat hint shows once only");

            // 5. F2 and the app show one short first-run line: loaded, counts, next step.
            var emptyState = LiftoffLyrics.Core.FirstRunState.Build("Led", 0, 0, false, false);
            var pickState = LiftoffLyrics.Core.FirstRunState.Build("Led", 2, 3, false, false);
            var loadedState = LiftoffLyrics.Core.FirstRunState.Build("Led", 2, 3, true, true);
            ControlStatus status;
            string problem;
            var sampleStatus = ControlProtocol.FormatStatus(new ControlStatus
            {
                FirstRunState = emptyState
            });
            var roundTrip = ControlProtocol.TryParseStatus(sampleStatus, out status, out problem) &&
                            status.FirstRunState == emptyState;
            Program.Check(emptyState == "Loaded: Led style; songs: 0; lyric files: 0; next: put songs in Music and .lrc files in lyrics." &&
                          emptyState.Length <= 160 && emptyState.IndexOf('\n') < 0 &&
                          pickState.Contains("next: pick a song with F8") &&
                          loadedState.Contains("next: none; words are loaded") &&
                          roundTrip &&
                          sampleStatus.Contains("first_run_state=" + emptyState) &&
                          runtime.Contains("status.FirstRunState = BuildFirstRunState();") &&
                          runtime.Contains("public string FirstRunLine") &&
                          mouse.Contains("GUILayout.Label(UserMessages.Clean(_host.FirstRunLine, 180), _wrapMuted);") &&
                          form.Contains("_lblFirstRun.Text = \"First run: \" + ValueOrDash(status.FirstRunState);"),
                    "1.156.25: F2 and the control app show one short first-run line with what is loaded, the song and lyric file counts and the one next step");

            // 6. Every keyboard and app control is listed once, in one place, with no
            // old or wrong key in the key table.
            var labels = new List<string>();
            foreach (Match m in Regex.Matches(form, "Add(?:Local)?Button\\([^,]+,\\s*\"([^\"]+)\""))
            {
                labels.Add(m.Groups[1].Value);
            }

            foreach (Match m in Regex.Matches(form, "MakeCheck\\([^,]+,\\s*\"([^\"]+)\""))
            {
                labels.Add(m.Groups[1].Value);
            }

            var appSection = controls.Substring(controls.IndexOf("## Control app", StringComparison.Ordinal));
            var missingLabels = new List<string>();
            for (var i = 0; i < labels.Count; i++)
            {
                var key = AppControlLabel(labels[i]);
                if (key.Length > 0 && appSection.IndexOf(key, StringComparison.Ordinal) < 0)
                {
                    missingLabels.Add(key);
                }
            }

            var docKeys = new HashSet<string>(StringComparer.Ordinal);
            var duplicateKeys = 0;
            var oldKeys = false;
            foreach (var raw in controls.Replace("\r\n", "\n").Split('\n'))
            {
                var line = raw.Trim();
                if (!line.StartsWith("|", StringComparison.Ordinal))
                {
                    continue;
                }

                var cells = line.Split('|');
                if (cells.Length < 3)
                {
                    continue;
                }

                var tokens = Regex.Matches(cells[1], "`([^`]+)`");
                for (var t = 0; t < tokens.Count; t++)
                {
                    var key = tokens[t].Groups[1].Value.Trim();
                    if (key.Length == 0)
                    {
                        continue;
                    }

                    if (!docKeys.Add(key))
                    {
                        duplicateKeys++;
                    }

                    if (key == "F4" || key == "F5" || key == "F11" || key == "F12")
                    {
                        oldKeys = true;
                    }
                }
            }

            Program.Check(labels.Count >= 20 && missingLabels.Count == 0 &&
                          duplicateKeys == 0 && docKeys.Count >= 30 && !oldKeys &&
                          controls.Contains("`Numpad 4`") && controls.Contains("`F6`") &&
                          controls.Contains("Reset all settings to defaults"),
                "1.156.25: the key table lists every bound key once and the app section lists every app control, with no old or wrong key" +
                (missingLabels.Count == 0 ? string.Empty : " (missing: " + string.Join(", ", missingLabels) + ")"));

            // 7. Nothing blocks play: no files stays quiet and cheap, and a file added
            // while running is picked up on the next song pick without a restart.
            var rescanRoot = TempFolder("rescan");
            try
            {
                var music = Path.Combine(rescanRoot, "Music");
                Directory.CreateDirectory(music);
                List<string> notes;
                string rescanProblem;
                var before = LocalPlaylists.ScanFolder(music, out rescanProblem, out notes);
                File.WriteAllText(Path.Combine(music, "Band - New Song.ogg"), "stub");
                var after = LocalPlaylists.ScanFolder(music, out rescanProblem, out notes);
                var pickerBlock = Between(runtime, "private void OpenSongPicker()", "private void CloseSongPicker()");
                var nextBlock = Between(runtime, "public void NextSong()", "public void PreviousSong()");
                Program.Check(before.Count == 0 && after.Count == 1 && after[0].Files.Count == 1 &&
                              pickerBlock.Contains("_music.RequestRescan();") &&
                              pickerBlock.Contains("_songCatalog.Begin(_music.Folder);") &&
                              nextBlock.Contains("_music.Rescan();") &&
                              runtime.Contains("if (_conductor.Track == null && !_manualLyricChoice &&") &&
                              runtime.Contains("!string.IsNullOrEmpty(_conductor.SongKey) &&") &&
                              runtime.Contains("if (!hasSong || (track != null && track.Count > 0))"),
                    "1.156.25: with no files the mod stays quiet and does no lyric retry, and songs added while running are picked up on the next song pick without a restart");
            }
            finally
            {
                Delete(rescanRoot);
            }

            // 8. Uninstall from a fresh install restores the game folder and keeps the
            // Music and lyrics user folders, as decided for the user files.
            var keepBlock = Between(uninstall, "foreach ($relDir in $dirList)", "$removedFiles = 0");
            Program.Check(keepBlock.Contains("$dirLeaf -ieq \"Music\" -or $dirLeaf -ieq \"lyrics\"") &&
                          keepBlock.Contains("$dirParent -ieq \"LiftoffLyrics\"") &&
                          keepBlock.Contains("Write-Host (\"Kept      \" + $relDir + \" (user folder)\")") &&
                          keepBlock.IndexOf("continue", StringComparison.Ordinal) > 0 &&
                          uninstall.Contains("Remove-Item -LiteralPath $backup.Dir.FullName -Recurse -Force") &&
                          uninstall.Contains("Write-Pass \"Done\" (\"Liftoff Lyrics removed from \" + $gameRoot)") &&
                          uninstall.Contains("left in place"),
                "1.156.25: uninstall from a fresh install restores the game folder, removes its backup and keeps the Music and lyrics folders even when they are empty");
        }

        private static string AppControlLabel(string text)
        {
            var value = (text ?? string.Empty).Trim();
            var paren = value.IndexOf(" (", StringComparison.Ordinal);
            if (paren > 0)
            {
                value = value.Substring(0, paren);
            }

            var colon = value.IndexOf(':');
            if (colon > 0)
            {
                value = value.Substring(0, colon);
            }

            return value.Trim();
        }

        private static string TempFolder(string name)
        {
            var root = Path.Combine(Path.GetTempPath(),
                "liftoff-first-run-" + name + "-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            return root;
        }

        private static void Delete(string folder)
        {
            try
            {
                if (Directory.Exists(folder))
                {
                    Directory.Delete(folder, true);
                }
            }
            catch
            {
            }
        }

        private static NowPlayingSnapshot Snapshot(string title, string artist, double position,
            double duration, double updated)
        {
            return new NowPlayingSnapshot
            {
                Title = title, Artist = artist, Playing = true, Position = position,
                Duration = duration, HasPosition = true, UpdatedUnix = updated
            };
        }

        private static string Between(string text, string start, string end)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            var from = text.IndexOf(start, StringComparison.Ordinal);
            if (from < 0)
            {
                return string.Empty;
            }

            from += start.Length;
            var to = text.IndexOf(end, from, StringComparison.Ordinal);
            return to < 0 ? text.Substring(from) : text.Substring(from, to - from);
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
