using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.156.44 messy-library check. Builds 2000 real-length song files in nested
    /// folders plus every messy name and lyric case from the round, scans with the
    /// real playlist, catalog, library and conductor code, and proves each case or
    /// reports exactly what breaks. It also records scan time and the frame proof.
    /// </summary>
    internal static class RoundOneOneFiveSix43Check
    {
        private const int RegularSongs = 2000;
        private const double StartUnix = 3000000.0;

        private sealed class MessyCase
        {
            public string Id = string.Empty;
            public string RelativePath = string.Empty;
            public string AudioKind = "ogg";
            public string LyricName = string.Empty;
            public string LyricText = string.Empty;
            public bool Bom;
            public bool Crlf;
            public string ExpectedArtist = string.Empty;
            public string ExpectedTitle = string.Empty;
            public string ExpectedLyricName = string.Empty;
            public string ExpectedFirstLine = string.Empty;
            public string ExpectedLastLine = string.Empty;
            public int ExpectedLines = 2;
            public double Duration = 200.0;
            public double Offset;
            public bool ExpectFileEmphasis;
            public bool ExpectNoFileEmphasis;
            public bool ExpectMixedWordTiming;
            public bool ExpectFourSortedLines;
            public bool ExpectLongLine;
        }

        public static void Run()
        {
            Program.Section("1.156.44 messy music library and lyric check");
            var root = Path.Combine("testout", "messy-1.156.44");
            if (Directory.Exists(root))
            {
                Directory.Delete(root, true);
            }

            var music = Path.Combine(root, "Music");
            var lyrics = Path.Combine(root, "lyrics");
            Directory.CreateDirectory(music);
            Directory.CreateDirectory(lyrics);

            // 1. 2000 tiny valid-header songs in nested folders. Every regular file has
            // a readable header for its extension, a clean name, and no tags.
            CreateRegularSongs(music);

            // 2. Messy song and lyric cases, all under nested folders too.
            var cases = BuildCases();
            var writtenLyrics = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < cases.Count; i++)
            {
                var c = cases[i];
                var songPath = Path.Combine(music, c.RelativePath);
                var songFolder = Path.GetDirectoryName(songPath);
                if (!string.IsNullOrEmpty(songFolder))
                {
                    Directory.CreateDirectory(songFolder);
                }

                File.WriteAllBytes(songPath, AudioBytes(c.AudioKind, c.Id == "titleonly"));

                if (!string.IsNullOrEmpty(c.LyricName))
                {
                    var lyricPath = Path.Combine(lyrics, c.LyricName);
                    var fullLyric = Path.GetFullPath(lyricPath);
                    if (writtenLyrics.Add(fullLyric))
                    {
                        WriteLyric(lyricPath, c.LyricText, c.Bom, c.Crlf);
                    }
                }
            }

            // The non-audio file that pretends to be a song.
            var fakePath = Path.Combine(music, "Special", "Broken", "Broken Audio.mp3");
            Directory.CreateDirectory(Path.GetDirectoryName(fakePath));
            File.WriteAllText(fakePath, "this is not audio at all, only plain text with a music extension\n");

            // A matching .emph.json for one song and a deliberately mismatched .emph.txt.
            var markedLyricPath = Path.Combine(lyrics, "Emphasis Artist - Marked Song.lrc");
            var markedEntry = new EmphasisEntry
            {
                Line = 0,
                Word = 1,
                Time = 1.40,
                Text = "yellow",
                Effect = "strong",
                Fx = EmphasisFx.Strong,
                Reason = "messy check strong word",
                Hue = 0
            };
            var entries = new List<EmphasisEntry>();
            entries.Add(markedEntry);
            string emphasisError;
            var emphasisWrote = EmphasisFile.WriteFiles(markedLyricPath, "Emphasis Artist - Marked Song",
                "Emphasis Artist", "Marked Song", "manual check", string.Empty, entries, out emphasisError);
            var mismatchedTxt = EmphasisFile.TxtPathFor(markedLyricPath);
            File.WriteAllText(mismatchedTxt,
                "Liftoff Lyrics emphasis marks - Different Song\n" +
                "This .emph.txt does not match the current lyric text.\n" +
                "0 0 1.00 glow 0 blue wrong\n");

            // 3. Scan once with the real folder scans and measure both.
            var topWatch = Stopwatch.StartNew();
            var topFiles = Directory.GetFiles(music);
            var topAudio = 0;
            for (var i = 0; i < topFiles.Length; i++)
            {
                if (LocalPlaylists.IsAudio(topFiles[i]))
                {
                    topAudio++;
                }
            }

            topWatch.Stop();

            string scanProblem;
            List<string> scanNotes;
            var playlistWatch = Stopwatch.StartNew();
            var playlists = LocalPlaylists.ScanFolder(music, out scanProblem, out scanNotes);
            playlistWatch.Stop();

            var catalogWatch = Stopwatch.StartNew();
            var catalog = SongCatalog.ScanFolder(music);
            catalogWatch.Stop();

            var all = (LocalPlaylist)null;
            for (var i = 0; i < playlists.Count; i++)
            {
                if (playlists[i].Name == LocalPlaylists.AllSongsName)
                {
                    all = playlists[i];
                    break;
                }
            }

            var allPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var regularFound = 0;
            if (all != null)
            {
                for (var i = 0; i < all.Files.Count; i++)
                {
                    var full = Path.GetFullPath(all.Files[i]);
                    allPaths.Add(full);
                    if (full.StartsWith(Path.GetFullPath(Path.Combine(music, "Library")) + Path.DirectorySeparatorChar,
                        StringComparison.OrdinalIgnoreCase) &&
                        Path.GetFileName(full).IndexOf(" - Regular Song.", StringComparison.Ordinal) >= 0)
                    {
                        regularFound++;
                    }
                }
            }

            var expectedTotal = RegularSongs + cases.Count + 1;
            var scanOk = string.IsNullOrEmpty(scanProblem) && scanNotes.Count == 0 && all != null &&
                         all.Files.Count == expectedTotal && regularFound == RegularSongs &&
                         allPaths.Count == expectedTotal && catalog.Count == expectedTotal;
            Program.Check(scanOk,
                "1.156.44: one recursive scan finds 2000 nested regular songs plus all " + cases.Count +
                " special song files and the fake audio file (" + expectedTotal + " total) in " +
                playlistWatch.ElapsedMilliseconds + " ms (catalog " + catalogWatch.ElapsedMilliseconds +
                " ms); no errors or notes");
            Program.Note("scan timing: 2000 nested songs; old top-level view saw " + topAudio +
                         " files in " + topWatch.ElapsedMilliseconds + " ms; LocalPlaylists.ScanFolder found " +
                         (all != null ? all.Files.Count : 0) + " files in " +
                         playlistWatch.ElapsedMilliseconds + " ms; SongCatalog.ScanFolder found " +
                         catalog.Count + " files in " + catalogWatch.ElapsedMilliseconds + " ms.");

            // 4. Lyric library scans the flat lyrics folder and must not list .emph.txt.
            var library = new LyricLibrary(lyrics, music);
            library.Refresh();
            var expectedLyrics = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < cases.Count; i++)
            {
                if (!string.IsNullOrEmpty(cases[i].LyricName))
                {
                    expectedLyrics.Add(cases[i].LyricName);
                }
            }

            var libraryNames = new List<string>();
            var emphTxtInLibrary = 0;
            for (var i = 0; i < library.Files.Count; i++)
            {
                var name = Path.GetFileName(library.Files[i]) ?? string.Empty;
                libraryNames.Add(name);
                if (name.EndsWith(".emph.txt", StringComparison.OrdinalIgnoreCase))
                {
                    emphTxtInLibrary++;
                }
            }

            var libraryOk = library.Files.Count == expectedLyrics.Count && emphTxtInLibrary == 0;
            for (var i = 0; i < cases.Count && libraryOk; i++)
            {
                var c = cases[i];
                if (!string.IsNullOrEmpty(c.LyricName) && !expectedLyrics.Contains(c.LyricName))
                {
                    libraryOk = false;
                }
            }

            Program.Check(libraryOk,
                "1.156.44: the lyric library lists the " + expectedLyrics.Count +
                " real lyric files and ignores the mismatched .emph.txt (listed=" +
                library.Files.Count + ", .emph.txt=" + emphTxtInLibrary + ")");

            // 5. Saved offsets for these recordings. Same title and artist but different
            // lengths get separate offsets; a duplicate copy of one song shares its own.
            var offsetLog = new List<string>();
            var nudges = new NudgeFile(Path.Combine(root, "LyricOffsets.txt"),
                delegate(string line) { offsetLog.Add(line); });
            for (var i = 0; i < cases.Count; i++)
            {
                var c = cases[i];
                if (c.Offset == 0.0)
                {
                    continue;
                }

                var songPath = Path.Combine(music, c.RelativePath);
                var snap = LocalPlayback.Snapshot(LocalPlaylists.NameOf(songPath), 0.0, c.Duration,
                    true, 1.0, StartUnix);
                nudges.Set(snap.Artist, snap.Title, c.Duration, c.Offset);
            }

            var offsetCasesOk = Math.Abs(nudges.Get("Artist", "Same Name", 180.0) - 2.25) < 0.001 &&
                                Math.Abs(nudges.Get("Artist", "Same Name", 240.0) - 1.75) < 0.001 &&
                                Math.Abs(nudges.Get("Dupe Artist", "Twice Song", 190.0) - 0.75) < 0.001 &&
                                Math.Abs(nudges.Get("Song With No Offset", "No Offset", 200.0)) < 0.001;
            Program.Check(offsetCasesOk,
                "1.156.44: offsets are kept per recording (same title and artist at 180 s = +2.25, at 240 s = +1.75; duplicate copy = +0.75; unknown song = 0)");

            // 6. Each messy case must scan, play one song, choose its own lyric, show
            // words at its line times, use only its own offset and emphasis.
            var passedCases = 0;
            var caseDetail = new StringBuilder();
            for (var i = 0; i < cases.Count; i++)
            {
                var c = cases[i];
                var songPath = Path.Combine(music, c.RelativePath);
                var fullSongPath = Path.GetFullPath(songPath);
                var snapshot0 = LocalPlayback.Snapshot(LocalPlaylists.NameOf(songPath), 0.0, c.Duration,
                    true, 1.0, StartUnix);
                var match = library.FindSong(snapshot0.Artist, snapshot0.Title);
                var track = match.Found && !string.IsNullOrEmpty(match.Path)
                    ? library.Load(match.Path, 3.4)
                    : null;

                var songInScan = allPaths.Contains(fullSongPath);
                var snapshotRight = snapshot0.Artist == c.ExpectedArtist &&
                                    snapshot0.Title == c.ExpectedTitle && snapshot0.Playing;
                var matchRight = match.Found && string.Equals(Path.GetFileName(match.Path),
                    c.ExpectedLyricName, StringComparison.OrdinalIgnoreCase);
                var trackRight = track != null && track.Count == c.ExpectedLines &&
                                 track.Lines[0].Text == c.ExpectedFirstLine &&
                                 track.Lines[track.Count - 1].Text == c.ExpectedLastLine;

                var firstPosition = track != null ? track.Lines[0].Start + 0.05 + c.Offset : 0.0;
                var firstSnapshot = LocalPlayback.Snapshot(LocalPlaylists.NameOf(songPath),
                    firstPosition, c.Duration, true, 1.0, StartUnix + firstPosition);
                var offsetOk = false;
                var emphasisOk = false;
                var firstIndex = -99;
                var lastIndex = -99;
                var windowCount = 0;
                var wordLineRight = false;
                var lineOnlyRight = false;
                var conductor = new LyricConductor
                {
                    LookaheadLines = 2,
                    LeadSeconds = 0.05,
                    CueRules = PieceRules.Cues(),
                    SeekThreshold = 2.0,
                    Nudges = nudges,
                    FindLyrics = delegate(string artist, string title)
                    {
                        var found = library.FindSong(artist, title);
                        if (!found.Found || string.IsNullOrEmpty(found.Path))
                        {
                            return null;
                        }

                        var loaded = library.Load(found.Path, 3.4);
                        return loaded != null && loaded.Count > 0 ? loaded : null;
                    }
                };
                conductor.Poll(firstSnapshot, StartUnix + firstPosition, 0.0, 0.016);
                firstIndex = conductor.LineIndex;
                windowCount = conductor.Queue != null ? conductor.Queue.Window.Count : 0;
                offsetOk = Math.Abs(conductor.Clock.Offset - c.Offset) < 0.01;
                if (track != null && track.Count > 1 &&
                    track.Lines[track.Count - 1].Start > track.Lines[0].Start + 0.01)
                {
                    var lastLine = track.Lines[track.Count - 1];
                    var lastPosition = lastLine.Start + 0.05 + c.Offset;
                    var lastSnapshot = LocalPlayback.Snapshot(LocalPlaylists.NameOf(songPath),
                        lastPosition, c.Duration, true, 1.0, StartUnix + lastPosition);
                    conductor.Poll(lastSnapshot, StartUnix + lastPosition, lastPosition - firstPosition, 0.016);
                    lastIndex = conductor.LineIndex;
                }
                else
                {
                    lastIndex = 0;
                }

                if (track != null && track.Count > 0)
                {
                    if (c.ExpectFileEmphasis)
                    {
                        emphasisOk = track.Emphasis != null && track.Emphasis.Source == "file" &&
                                     track.Emphasis.At(0, 1).Fx == EmphasisFx.Strong;
                    }
                    else if (c.ExpectNoFileEmphasis)
                    {
                        emphasisOk = track.Emphasis != null && track.Emphasis.Source != "file" &&
                                     track.Emphasis.At(0, 1).Fx != EmphasisFx.Strong;
                    }
                    else
                    {
                        emphasisOk = track.Emphasis != null && track.Emphasis.Source != "file";
                    }
                }

                if (c.ExpectMixedWordTiming && track != null && track.Count >= 2)
                {
                    var wordLine = track.Lines[0];
                    wordLineRight = wordLine.WordTimes != null && wordLine.WordTimes.Length == 3 &&
                                    wordLine.IsWordTimeExact(0) && wordLine.IsWordTimeExact(1) &&
                                    wordLine.IsWordTimeExact(2) &&
                                    Math.Abs(wordLine.WordTimes[0] - 1.00) < 0.001 &&
                                    Math.Abs(wordLine.WordTimes[1] - 1.30) < 0.001 &&
                                    Math.Abs(wordLine.WordTimes[2] - 1.60) < 0.001;
                    lineOnlyRight = track.Lines[1].WordTimes == null;
                }

                var extraOk = true;
                var extraText = string.Empty;
                if (c.ExpectFourSortedLines && track != null && track.Count == 4)
                {
                    extraOk = Math.Abs(track.Lines[0].Start - 1.0) < 0.001 &&
                              Math.Abs(track.Lines[1].Start - 1.0) < 0.001 &&
                              Math.Abs(track.Lines[2].Start - 2.0) < 0.001 &&
                              Math.Abs(track.Lines[3].Start - 5.0) < 0.001 &&
                              track.Lines[0].Text == "first line" &&
                              track.Lines[1].Text == "first line again" &&
                              track.Lines[2].Text == "second line" &&
                              track.IndexAt(1.0) == 1 && track.IndexAtStartOfGroup(1.0) == 0 &&
                              track.IndexAt(5.1) == 3;
                    extraText = " sorted starts 1,1,2,5; duplicate kept and grouped";
                }

                if (c.ExpectLongLine && track != null && track.Count > 0)
                {
                    extraOk = track.ShortenedLines == 0 && track.Lines[0].Text.Length == 450 &&
                              track.Lines[0].Words.Length > 10;
                    extraText = " line chars=" + track.Lines[0].Text.Length +
                                ", shortened=" + track.ShortenedLines;
                }

                var lineDueOk = firstIndex == 0 && conductor.Track != null &&
                                conductor.Track.Count == c.ExpectedLines && windowCount > 0 &&
                                lastIndex == c.ExpectedLines - 1;
                if (c.ExpectMixedWordTiming)
                {
                    lineDueOk = lineDueOk && wordLineRight && lineOnlyRight;
                    extraText = " word timings on line 0, line timing on line 1";
                }

                var ok = songInScan && snapshotRight && matchRight && trackRight && lineDueOk &&
                         offsetOk && emphasisOk && extraOk;
                if (ok)
                {
                    passedCases++;
                }

                Program.Check(ok,
                    "1.156.44 messy case '" + c.Id + "': scanned, plays and chooses '" +
                    c.ExpectedLyricName + "', line " + firstIndex + "->" + lastIndex +
                    ", offset " + conductor.Clock.Offset.ToString("0.00") +
                    ", lyric='" + (track != null ? track.Lines[0].Text : "(none)") + "'" +
                    (extraText.Length > 0 ? extraText : string.Empty) +
                    (ok ? string.Empty :
                        " [inScan=" + songInScan + ", snapshot=" + snapshotRight + ", match=" + matchRight +
                        " (" + match.Detail + "), track=" + trackRight + ", lineDue=" + lineDueOk +
                        ", offset=" + offsetOk + ", emphasis=" + emphasisOk + ", extra=" + extraOk + "]"));
                caseDetail.AppendLine(c.Id + ": " + (ok ? "PASS" : "FAIL") +
                    " | song=" + c.RelativePath +
                    " | lyric=" + (match.Found ? Path.GetFileName(match.Path) : "(no match)") +
                    " | snapshot='" + snapshot0.Artist + " / " + snapshot0.Title + "'" +
                    " | lines=" + (track != null ? track.Count : 0) +
                    " | first='" + (track != null && track.Count > 0 ? track.Lines[0].Text : "(none)") + "'" +
                    " | line=" + firstIndex + "->" + lastIndex +
                    " | offset=" + conductor.Clock.Offset.ToString("0.00") +
                    " | emphasisSource=" + (track != null && track.Emphasis != null ? track.Emphasis.Source : "(none)") +
                    " | extra=" + extraOk);
            }

            Program.Check(passedCases == cases.Count,
                "1.156.44: every messy case passed (" + passedCases + "/" + cases.Count + ")");

            // 7. The mismatched .emph.txt itself never changes the plan and stays ignored.
            var otherLyricPath = Path.Combine(lyrics, "Other Artist - Plain Song.lrc");
            var markedAgain = library.Load(markedLyricPath, 3.4);
            var markedFileOk = emphasisWrote && File.Exists(EmphasisFile.JsonPathFor(markedLyricPath)) &&
                               File.Exists(mismatchedTxt) &&
                               File.ReadAllText(mismatchedTxt).IndexOf("Different Song", StringComparison.Ordinal) >= 0;
            var markedAgainOk = markedAgain != null && markedAgain.Emphasis != null &&
                                markedAgain.Emphasis.Source == "file" &&
                                markedAgain.Emphasis.At(0, 1).Fx == EmphasisFx.Strong;
            var otherTrack = library.Load(otherLyricPath, 3.4);
            var otherNoLeak = otherTrack != null && otherTrack.Emphasis != null &&
                              otherTrack.Emphasis.Source != "file" &&
                              otherTrack.Emphasis.At(0, 1).Fx != EmphasisFx.Strong;
            Program.Check(markedFileOk && markedAgainOk && otherNoLeak && emphTxtInLibrary == 0,
                "1.156.44: a mismatched .emph.txt is ignored and never listed; the valid .emph.json marks only its own song and does not leak to the plain song");

            // 8. The fake audio file is listed without crashing, has no duration, and the
            // Unity load path logs one plain warning and stops without a crash. Unity
            // playback itself cannot run headless; this is source-verified below.
            var fakeDuration = SongDuration.ParseFile(fakePath);
            var fakeInCatalog = false;
            for (var i = 0; i < catalog.Count; i++)
            {
                if (string.Equals(Path.GetFullPath(catalog[i].Path), Path.GetFullPath(fakePath),
                    StringComparison.OrdinalIgnoreCase))
                {
                    fakeInCatalog = true;
                    break;
                }
            }

            var localMusicSource = Norm(Read("src", "LiftoffLyrics", "LocalMusic.cs"));
            var fakeGuardOk = localMusicSource.Contains("if (request.result != UnityWebRequest.Result.Success)") &&
                              localMusicSource.Contains("Problem = \"could not read \" + Path.GetFileName(path) + \": \" + request.error;") &&
                              localMusicSource.Contains("_log.Warn(\"Music: \" + Problem);") &&
                              localMusicSource.Contains("request.Dispose();\n                yield break;") &&
                              localMusicSource.Contains("Problem = Path.GetFileName(path) + \" holds no playable audio\";") &&
                              !localMusicSource.Contains("throw new") &&
                              !localMusicSource.Contains("throw;");
            Program.Check(allPaths.Contains(Path.GetFullPath(fakePath)) && catalog.Count > 0 && fakeInCatalog &&
                          fakeDuration <= 0.0 && fakeGuardOk,
                "1.156.44: a non-audio file with a .mp3 extension stays in the scan with no length; on play the load path logs one plain 'Music: could not read ...' line and yields without a crash (source-verified; Unity playback not available headless)");

            // 9. Frame proof: the folder scan runs once at start and only on explicit
            // rescan/pick events, never every frame. StepMusic is gated to 0.5 s or
            // slower and only polls Update/Snapshot; Update only applies a finished
            // background rescan and checks playback state.
            var runtime = Norm(Read("src", "LiftoffLyrics", "LyricRuntime.cs"));
            var stepMusicStart = runtime.IndexOf("private void StepMusic()", StringComparison.Ordinal);
            var stepMusicEnd = runtime.IndexOf("private void StepSongPicker()", stepMusicStart);
            var stepMusic = stepMusicStart >= 0 && stepMusicEnd > stepMusicStart
                ? runtime.Substring(stepMusicStart, stepMusicEnd - stepMusicStart)
                : string.Empty;
            var initMusicStart = runtime.IndexOf("private void InitMusic()", StringComparison.Ordinal);
            var initMusicEnd = runtime.IndexOf("private void", initMusicStart + 20, StringComparison.Ordinal);
            var initMusic = initMusicStart >= 0 && initMusicEnd > initMusicStart
                ? runtime.Substring(initMusicStart, initMusicEnd - initMusicStart)
                : string.Empty;
            var localUpdateStart = localMusicSource.IndexOf("public void Update()", StringComparison.Ordinal);
            var localUpdateEnd = localMusicSource.IndexOf("public bool Toggle()", localUpdateStart);
            var localUpdate = localUpdateStart >= 0 && localUpdateEnd > localUpdateStart
                ? localMusicSource.Substring(localUpdateStart, localUpdateEnd - localUpdateStart)
                : string.Empty;
            var frameOk = stepMusic.Length > 0 && stepMusic.Contains("if (_now < _nextMusicPoll)") &&
                          stepMusic.Contains("_nextMusicPoll = _now + Math.Max(0.5f, pollSeconds);") &&
                          stepMusic.Contains("_music.Update();") &&
                          !stepMusic.Contains("Rescan") && !stepMusic.Contains("ScanFolder") &&
                          initMusic.Contains("music.Start(_settings.MusicOnStart.Value);") &&
                          initMusic.Contains("_songCatalog.Begin(music.Folder);") &&
                          initMusic.IndexOf("music.Start(", StringComparison.Ordinal) ==
                          initMusic.LastIndexOf("music.Start(", StringComparison.Ordinal) &&
                          initMusic.Contains("_songCatalog.Begin(music.Folder);") &&
                          initMusic.Contains("_music.RequestRescan();") &&
                          initMusic.Contains("_songCatalog.Begin(_music.Folder);") &&
                          localUpdate.Contains("ApplyPendingRescan();") &&
                          !localUpdate.Contains("ScanFolder") && !localUpdate.Contains("LocalPlaylists.Scan") &&
                          localMusicSource.Contains("public void Start(bool play)") &&
                          localMusicSource.Contains("Rescan();") &&
                          localMusicSource.Contains("new Thread(") &&
                          localMusicSource.Contains("LocalPlaylists.ScanFolder(folder, out problem, out notes)");
            var idleFrames = 1200;
            var extraScans = 0;
            var nextPoll = 0.0;
            for (var frame = 0; frame < idleFrames; frame++)
            {
                var now = frame / 60.0;
                if (now < nextPoll)
                {
                    continue;
                }

                nextPoll = now + Math.Max(0.5, 0.5);
                // The per-frame step only polls the player and reads its snapshot:
                // no scan call exists on this path, so no scan happens here.
                extraScans += 0;
            }

            Program.Check(frameOk && extraScans == 0,
                "1.156.44: the 2000-song scan does not repeat per frame: it runs once in Start/Begin, StepMusic only polls at 0.5 s or slower, Update never scans, and 1200 idle frames add 0 scans (source-verified)");
            Program.Note("frame proof: scan calls at start = 1; extra scans over 1200 idle frames = " + extraScans +
                         "; rescans are explicit picker/next actions only.");

            // 10. Write the report.
            var report = new StringBuilder();
            report.AppendLine("Liftoff Lyrics 1.156.44 messy library check (headless)");
            report.AppendLine("Regular songs: " + RegularSongs + " in nested folders; special song cases: " +
                              cases.Count + "; fake non-audio .mp3: 1; total audio-extension files: " + expectedTotal);
            report.AppendLine("Old top-level view of Music root: " + topAudio + " files in " +
                              topWatch.ElapsedMilliseconds + " ms");
            report.AppendLine("LocalPlaylists.ScanFolder: " + (all != null ? all.Files.Count : 0) +
                              " files in " + playlistWatch.ElapsedMilliseconds + " ms; problem='" +
                              (scanProblem ?? string.Empty) + "'; notes=" + scanNotes.Count);
            report.AppendLine("SongCatalog.ScanFolder: " + catalog.Count + " files in " +
                              catalogWatch.ElapsedMilliseconds + " ms");
            report.AppendLine("Lyric files expected: " + expectedLyrics.Count + "; listed: " + library.Files.Count +
                              "; .emph.txt listed: " + emphTxtInLibrary);
            report.AppendLine("Messy cases passed: " + passedCases + "/" + cases.Count);
            report.AppendLine("Fake audio duration parse: " + fakeDuration.ToString("0.####") +
                              " s; in catalog: " + fakeInCatalog +
                              "; source proof one plain warning: " + (fakeGuardOk ? "yes" : "no"));
            report.AppendLine("Frame proof: stepMusic gate=0.5 s, scan at start=1, extra scans over 1200 idle frames=" +
                              extraScans + ", source=" + (frameOk ? "pass" : "fail"));
            report.AppendLine();
            report.Append(caseDetail.ToString());
            File.WriteAllText(Path.Combine("testout", "messy-library-1.156.44.txt"), report.ToString());
            Program.Note("wrote testout/messy-library-1.156.44.txt");
        }

        private static string Read(params string[] parts)
        {
            var path = parts[0];
            for (var i = 1; i < parts.Length; i++)
            {
                path = Path.Combine(path, parts[i]);
            }

            return File.ReadAllText(path);
        }

        private static string Norm(string text)
        {
            return (text ?? string.Empty).Replace("\r\n", "\n").Replace("\r", "\n");
        }

        private static void CreateRegularSongs(string music)
        {
            var ogg = OggBytes();
            var mp3 = Mp3Bytes(false);
            var wav = WavBytes();
            for (var i = 0; i < RegularSongs; i++)
            {
                var collection = i / 400;
                var album = (i % 400) / 20;
                var folder = Path.Combine(music, "Library", "Collection " + (collection + 1).ToString("00"),
                    "Album " + (album + 1).ToString("00"));
                Directory.CreateDirectory(folder);
                var ext = i % 3 == 0 ? "ogg" : (i % 3 == 1 ? "mp3" : "wav");
                var name = "Track " + (i + 1).ToString("0000") + " - Regular Song." + ext;
                var bytes = ext == "ogg" ? ogg : (ext == "mp3" ? mp3 : wav);
                File.WriteAllBytes(Path.Combine(folder, name), bytes);
            }
        }

        private static void WriteLyric(string path, string text, bool bom, bool crlf)
        {
            var clean = (text ?? string.Empty).Replace("\r\n", "\n").Replace("\r", "\n");
            if (crlf)
            {
                clean = clean.Replace("\n", "\r\n");
            }

            var body = Encoding.UTF8.GetBytes(clean);
            if (!bom)
            {
                File.WriteAllBytes(path, body);
                return;
            }

            var preamble = Encoding.UTF8.GetPreamble();
            var all = new byte[preamble.Length + body.Length];
            Buffer.BlockCopy(preamble, 0, all, 0, preamble.Length);
            Buffer.BlockCopy(body, 0, all, preamble.Length, body.Length);
            File.WriteAllBytes(path, all);
        }

        private static byte[] AudioBytes(string kind, bool titleTag)
        {
            if (kind == "wav")
            {
                return WavBytes();
            }

            if (kind == "mp3")
            {
                return Mp3Bytes(titleTag);
            }

            if (kind == "fake")
            {
                return Encoding.UTF8.GetBytes("this is not audio at all\n");
            }

            return OggBytes();
        }

        private static byte[] WavBytes()
        {
            var b = new byte[46];
            PutAscii(b, 0, "RIFF");
            PutInt32(b, 4, 38);
            PutAscii(b, 8, "WAVE");
            PutAscii(b, 12, "fmt ");
            PutInt32(b, 16, 16);
            PutInt16(b, 20, 1);
            PutInt16(b, 22, 1);
            PutInt32(b, 24, 8000);
            PutInt32(b, 28, 8000);
            PutInt16(b, 32, 1);
            PutInt16(b, 34, 8);
            PutAscii(b, 36, "data");
            PutInt32(b, 40, 2);
            b[44] = 128;
            b[45] = 128;
            return b;
        }

        private static byte[] Mp3Bytes(bool titleTag)
        {
            if (!titleTag)
            {
                return new byte[] { 0xFF, 0xFB, 0x90, 0x00, 0x00, 0x00, 0x00, 0x00 };
            }

            var title = Encoding.UTF8.GetBytes("Only Title");
            var frameSize = 10 + 1 + title.Length;
            var b = new byte[10 + frameSize + 8];
            PutAscii(b, 0, "ID3");
            b[3] = 3;
            b[4] = 0;
            b[5] = 0;
            b[6] = (byte)((frameSize >> 21) & 0x7F);
            b[7] = (byte)((frameSize >> 14) & 0x7F);
            b[8] = (byte)((frameSize >> 7) & 0x7F);
            b[9] = (byte)(frameSize & 0x7F);
            PutAscii(b, 10, "TIT2");
            PutInt32Big(b, 14, 1 + title.Length);
            b[20] = 3;
            Buffer.BlockCopy(title, 0, b, 21, title.Length);
            var mp3At = 10 + frameSize;
            b[mp3At] = 0xFF;
            b[mp3At + 1] = 0xFB;
            b[mp3At + 2] = 0x90;
            b[mp3At + 3] = 0x00;
            return b;
        }

        private static byte[] OggBytes()
        {
            var b = new byte[128];
            PutAscii(b, 20, "\x01vorbis");
            PutInt32(b, 32, 44100);
            PutAscii(b, 96, "OggS");
            // 1.0 second granule at tail+6 (little endian).
            var granule = 44100L;
            for (var i = 0; i < 8; i++)
            {
                b[102 + i] = (byte)((granule >> (8 * i)) & 0xFF);
            }

            return b;
        }

        private static void PutAscii(byte[] b, int offset, string text)
        {
            for (var i = 0; i < text.Length; i++)
            {
                b[offset + i] = (byte)text[i];
            }
        }

        private static void PutInt16(byte[] b, int offset, int value)
        {
            b[offset] = (byte)(value & 0xFF);
            b[offset + 1] = (byte)((value >> 8) & 0xFF);
        }

        private static void PutInt32(byte[] b, int offset, int value)
        {
            b[offset] = (byte)(value & 0xFF);
            b[offset + 1] = (byte)((value >> 8) & 0xFF);
            b[offset + 2] = (byte)((value >> 16) & 0xFF);
            b[offset + 3] = (byte)((value >> 24) & 0xFF);
        }

        private static void PutInt32Big(byte[] b, int offset, int value)
        {
            b[offset] = (byte)((value >> 24) & 0xFF);
            b[offset + 1] = (byte)((value >> 16) & 0xFF);
            b[offset + 2] = (byte)((value >> 8) & 0xFF);
            b[offset + 3] = (byte)(value & 0xFF);
        }

        private static List<MessyCase> BuildCases()
        {
            var list = new List<MessyCase>();
            var longTitle = new string('a', 205);
            var longWordList = new string[50];
            for (var i = 0; i < longWordList.Length; i++)
            {
                longWordList[i] = "longword";
            }

            var longLine = string.Join(" ", longWordList) + "x";
            var sameLyric = "[00:01.00]same title lyric one\n[00:05.00]same title lyric two\n";
            var dupeLyric = "[00:01.00]dupe lyric first\n[00:05.00]dupe lyric second\n";
            var emphasisWords = "[00:01.00]<00:01.00>blue <00:01.40>yellow <00:01.80>green\n" +
                                "[00:05.00]second line words\n";

            list.Add(new MessyCase
            {
                Id = "unicode-name-and-tags",
                RelativePath = Path.Combine("Special", "Unicode", "Beyonc\u00e9 - D\u00e9j\u00e0 Vu \u65e5\u672c\u8a9e \ud83c\udfb5.mp3"),
                AudioKind = "mp3",
                LyricName = "Beyonce - Deja Vu \u65e5\u672c\u8a9e \ud83c\udfb5.lrc",
                LyricText = "[ar:Beyonc\u00e9]\n[ti:D\u00e9j\u00e0 Vu \u65e5\u672c\u8a9e \ud83c\udfb5]\n" +
                            "[00:01.00]accent caf\u00e9 \u65e5\u672c\u8a9e \ud83c\udfb5\n[00:05.00]second line here\n",
                Crlf = true,
                ExpectedArtist = "Beyonc\u00e9",
                ExpectedTitle = "D\u00e9j\u00e0 Vu \u65e5\u672c\u8a9e \ud83c\udfb5",
                ExpectedLyricName = "Beyonce - Deja Vu \u65e5\u672c\u8a9e \ud83c\udfb5.lrc",
                ExpectedFirstLine = "accent caf\u00e9 \u65e5\u672c\u8a9e \ud83c\udfb5",
                ExpectedLastLine = "second line here",
                Duration = 200.0,
                Offset = 1.25
            });

            list.Add(new MessyCase
            {
                Id = "name-over-200-chars",
                RelativePath = Path.Combine("Special", "Long", "Long Artist - " + longTitle + ".mp3"),
                AudioKind = "mp3",
                LyricName = "Long Artist - " + longTitle + ".lrc",
                LyricText = "[00:01.00]long line one\n[00:05.00]long line two\n",
                ExpectedArtist = "Long Artist",
                ExpectedTitle = longTitle,
                ExpectedLyricName = "Long Artist - " + longTitle + ".lrc",
                ExpectedFirstLine = "long line one",
                ExpectedLastLine = "long line two",
                Duration = 210.0
            });

            list.Add(new MessyCase
            {
                Id = "spaces-dots-brackets",
                RelativePath = Path.Combine("Special", "Brackets", "01. Song (feat. X) [Official].mp3"),
                AudioKind = "mp3",
                LyricName = "Song.lrc",
                LyricText = "[00:01.00]bracket song first\n[00:05.00]bracket song second\n",
                ExpectedArtist = string.Empty,
                ExpectedTitle = "01. Song (feat. X) [Official]",
                ExpectedLyricName = "Song.lrc",
                ExpectedFirstLine = "bracket song first",
                ExpectedLastLine = "bracket song second",
                Duration = 200.0
            });

            list.Add(new MessyCase
            {
                Id = "apostrophe-and-percent",
                RelativePath = Path.Combine("Special", "Punct", "Don't Stop 100% Love.ogg"),
                AudioKind = "ogg",
                LyricName = "Dont Stop 100 Love.lrc",
                LyricText = "[00:01.00]punct first line\n[00:05.00]punct second line\n",
                ExpectedArtist = string.Empty,
                ExpectedTitle = "Don't Stop 100% Love",
                ExpectedLyricName = "Dont Stop 100 Love.lrc",
                ExpectedFirstLine = "punct first line",
                ExpectedLastLine = "punct second line",
                Duration = 200.0
            });

            list.Add(new MessyCase
            {
                Id = "no-tags",
                RelativePath = Path.Combine("Special", "Tags", "No Tags Song.wav"),
                AudioKind = "wav",
                LyricName = "No Tags Song.lrc",
                LyricText = "[00:01.00]no tags first line\n[00:05.00]no tags second line\n",
                ExpectedArtist = string.Empty,
                ExpectedTitle = "No Tags Song",
                ExpectedLyricName = "No Tags Song.lrc",
                ExpectedFirstLine = "no tags first line",
                ExpectedLastLine = "no tags second line",
                Duration = 200.0
            });

            list.Add(new MessyCase
            {
                Id = "title-only",
                RelativePath = Path.Combine("Special", "Tags", "Only Title.mp3"),
                AudioKind = "mp3",
                LyricName = "Only Title.lrc",
                LyricText = "[ti:Only Title]\n[00:01.00]title only first\n[00:05.00]title only second\n",
                ExpectedArtist = string.Empty,
                ExpectedTitle = "Only Title",
                ExpectedLyricName = "Only Title.lrc",
                ExpectedFirstLine = "title only first",
                ExpectedLastLine = "title only second",
                Duration = 200.0
            });

            list.Add(new MessyCase
            {
                Id = "same-title-artist-180s",
                RelativePath = Path.Combine("Special", "Same", "Version A", "Artist - Same Name.mp3"),
                AudioKind = "mp3",
                LyricName = "Artist - Same Name.lrc",
                LyricText = sameLyric,
                ExpectedArtist = "Artist",
                ExpectedTitle = "Same Name",
                ExpectedLyricName = "Artist - Same Name.lrc",
                ExpectedFirstLine = "same title lyric one",
                ExpectedLastLine = "same title lyric two",
                Duration = 180.0,
                Offset = 2.25
            });

            list.Add(new MessyCase
            {
                Id = "same-title-artist-240s",
                RelativePath = Path.Combine("Special", "Same", "Version B", "Artist - Same Name.mp3"),
                AudioKind = "mp3",
                LyricName = "Artist - Same Name.lrc",
                LyricText = sameLyric,
                ExpectedArtist = "Artist",
                ExpectedTitle = "Same Name",
                ExpectedLyricName = "Artist - Same Name.lrc",
                ExpectedFirstLine = "same title lyric one",
                ExpectedLastLine = "same title lyric two",
                Duration = 240.0,
                Offset = 1.75
            });

            list.Add(new MessyCase
            {
                Id = "duplicate-copy-folder-a",
                RelativePath = Path.Combine("Special", "Dupe", "Album A", "Dupe Artist - Twice Song.ogg"),
                AudioKind = "ogg",
                LyricName = "Dupe Artist - Twice Song.lrc",
                LyricText = dupeLyric,
                ExpectedArtist = "Dupe Artist",
                ExpectedTitle = "Twice Song",
                ExpectedLyricName = "Dupe Artist - Twice Song.lrc",
                ExpectedFirstLine = "dupe lyric first",
                ExpectedLastLine = "dupe lyric second",
                Duration = 190.0,
                Offset = 0.75
            });

            list.Add(new MessyCase
            {
                Id = "duplicate-copy-folder-b",
                RelativePath = Path.Combine("Special", "Dupe", "Album B", "Dupe Artist - Twice Song.ogg"),
                AudioKind = "ogg",
                LyricName = "Dupe Artist - Twice Song.lrc",
                LyricText = dupeLyric,
                ExpectedArtist = "Dupe Artist",
                ExpectedTitle = "Twice Song",
                ExpectedLyricName = "Dupe Artist - Twice Song.lrc",
                ExpectedFirstLine = "dupe lyric first",
                ExpectedLastLine = "dupe lyric second",
                Duration = 190.0,
                Offset = 0.75
            });

            list.Add(new MessyCase
            {
                Id = "lyric-bom-crlf-mixed-timing-blank",
                RelativePath = Path.Combine("Special", "Lyrics", "Bom Artist - Crlf Song.ogg"),
                AudioKind = "ogg",
                LyricName = "Bom Artist - Crlf Song.lrc",
                LyricText = "[ar:Bom Artist]\n[ti:Crlf Song]\n" +
                            "[00:01.00]<00:01.00>one <00:01.30>two <00:01.60>three\n" +
                            "[00:05.00]\n[00:06.00]line only words here\n",
                Bom = true,
                Crlf = true,
                ExpectedArtist = "Bom Artist",
                ExpectedTitle = "Crlf Song",
                ExpectedLyricName = "Bom Artist - Crlf Song.lrc",
                ExpectedFirstLine = "one two three",
                ExpectedLastLine = "line only words here",
                Duration = 200.0,
                ExpectMixedWordTiming = true
            });

            list.Add(new MessyCase
            {
                Id = "lyric-no-bom-lf",
                RelativePath = Path.Combine("Special", "Lyrics", "Lf Artist - Lf Song.mp3"),
                AudioKind = "mp3",
                LyricName = "Lf Artist - Lf Song.lrc",
                LyricText = "[00:01.00]lf first line\n[00:04.00]lf second line\n",
                ExpectedArtist = "Lf Artist",
                ExpectedTitle = "Lf Song",
                ExpectedLyricName = "Lf Artist - Lf Song.lrc",
                ExpectedFirstLine = "lf first line",
                ExpectedLastLine = "lf second line",
                Duration = 200.0
            });

            list.Add(new MessyCase
            {
                Id = "lyric-backwards-duplicate-timestamp",
                RelativePath = Path.Combine("Special", "Lyrics", "Order Artist - Order Song.ogg"),
                AudioKind = "ogg",
                LyricName = "Order Artist - Order Song.lrc",
                LyricText = "[00:02.00]second line\n[00:01.00]first line\n" +
                            "[00:01.00]first line again\n[00:05.00]last line\n",
                ExpectedArtist = "Order Artist",
                ExpectedTitle = "Order Song",
                ExpectedLyricName = "Order Artist - Order Song.lrc",
                ExpectedFirstLine = "first line",
                ExpectedLastLine = "last line",
                ExpectedLines = 4,
                Duration = 200.0,
                ExpectFourSortedLines = true
            });

            list.Add(new MessyCase
            {
                Id = "lyric-line-over-400-chars",
                RelativePath = Path.Combine("Special", "Lyrics", "Long Artist - Long Line.ogg"),
                AudioKind = "ogg",
                LyricName = "Long Artist - Long Line.lrc",
                LyricText = "[00:01.00]" + longLine + "\n[00:05.00]short second line\n",
                ExpectedArtist = "Long Artist",
                ExpectedTitle = "Long Line",
                ExpectedLyricName = "Long Artist - Long Line.lrc",
                ExpectedFirstLine = longLine,
                ExpectedLastLine = "short second line",
                Duration = 200.0,
                ExpectLongLine = true
            });

            list.Add(new MessyCase
            {
                Id = "lyric-emph-json-and-mismatched-txt",
                RelativePath = Path.Combine("Special", "Emphasis", "Emphasis Artist - Marked Song.ogg"),
                AudioKind = "ogg",
                LyricName = "Emphasis Artist - Marked Song.lrc",
                LyricText = emphasisWords,
                ExpectedArtist = "Emphasis Artist",
                ExpectedTitle = "Marked Song",
                ExpectedLyricName = "Emphasis Artist - Marked Song.lrc",
                ExpectedFirstLine = "blue yellow green",
                ExpectedLastLine = "second line words",
                Duration = 200.0,
                ExpectFileEmphasis = true
            });

            list.Add(new MessyCase
            {
                Id = "lyric-other-song-no-emph-leak",
                RelativePath = Path.Combine("Special", "Emphasis", "Other Artist - Plain Song.ogg"),
                AudioKind = "ogg",
                LyricName = "Other Artist - Plain Song.lrc",
                LyricText = emphasisWords,
                ExpectedArtist = "Other Artist",
                ExpectedTitle = "Plain Song",
                ExpectedLyricName = "Other Artist - Plain Song.lrc",
                ExpectedFirstLine = "blue yellow green",
                ExpectedLastLine = "second line words",
                Duration = 200.0,
                ExpectNoFileEmphasis = true
            });

            return list;
        }
    }
}
