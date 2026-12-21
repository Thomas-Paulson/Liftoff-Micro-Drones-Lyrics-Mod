using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.118.0: the 15 findings from the bug-hunt review, one offline check each.
    /// No game, audio file or network is needed.
    /// </summary>
    internal static class BugHuntCheck
    {
        public static void Run()
        {
            Program.Section("bug hunt fixes (1.118.0)");

            var root = Path.Combine("testout", "bug-hunt");
            if (Directory.Exists(root))
            {
                Directory.Delete(root, true);
            }

            Directory.CreateDirectory(root);

            // 1. Watcher writes invariant numbers; the parser accepts comma decimals and dots.
            var watcher = Read("src", "LiftoffLyrics", "MediaWatcher.ps1");
            var comma = NowPlayingFile.Parse(
                "title=Song\nartist=Artist\nposition=12,345\nduration=200,500\nrate=1,25\n" +
                "playing=1\nhasposition=1\nupdated=1766000000,123\n");
            Program.Check(watcher.Contains("CurrentCulture = [System.Globalization.CultureInfo]::InvariantCulture") &&
                          watcher.Contains("CurrentUICulture = [System.Globalization.CultureInfo]::InvariantCulture") &&
                          Math.Abs(comma.Position - 12.345) < 1e-9 &&
                          Math.Abs(comma.Duration - 200.5) < 1e-9 &&
                          Math.Abs(comma.PlaybackRate - 1.25) < 1e-9 &&
                          Math.Abs(comma.UpdatedUnix - 1766000000.123) < 1e-3 &&
                          comma.HasPosition,
                "the media watcher writes dotted numbers and the parser reads comma decimals and dots");

            // 2. A saved per-recording offset applies when the duration arrives after the start.
            var lrc = LyricFormat.Parse("[00:08.00]first sung line\n[00:12.00]second line\n", "intro.lrc", 3.4);
            var latePath = Path.Combine(root, "late-offset.txt");
            var lateStore = new NudgeFile(latePath);
            lateStore.Set("Late Artist", "Late Song", 270.0, -30.0);
            var lateConductor = new LyricConductor { Nudges = lateStore };
            lateConductor.FindLyrics = delegate(string artist, string title) { return lrc; };
            var noLength = new NowPlayingSnapshot
            {
                Title = "Late Song", Artist = "Late Artist", Playing = true, Position = 0.0,
                Duration = 0.0, HasPosition = true, UpdatedUnix = 1000.0
            };
            var withLength = new NowPlayingSnapshot
            {
                Title = "Late Song", Artist = "Late Artist", Playing = true, Position = 1.0,
                Duration = 270.0, HasPosition = true, UpdatedUnix = 1000.2
            };
            lateConductor.Poll(noLength, 1000.0, 0.0, 0.016);
            var beforeLength = lateConductor.Clock.Offset;
            lateConductor.Poll(withLength, 1000.2, 0.2, 0.016);
            var lateApplied = Math.Abs(lateConductor.Clock.Offset + 30.0) < 1e-9;
            var manualStore = new NudgeFile(Path.Combine(root, "late-manual.txt"));
            manualStore.Set("Late Artist", "Late Song", 270.0, -30.0);
            var manualConductor = new LyricConductor { Nudges = manualStore };
            manualConductor.FindLyrics = delegate(string artist, string title) { return lrc; };
            manualConductor.Poll(noLength, 1000.0, 0.0, 0.016);
            manualConductor.Nudge(1.0);
            manualConductor.Poll(withLength, 1000.2, 0.2, 0.016);
            Program.Check(beforeLength == 0.0 && lateApplied &&
                          Math.Abs(manualConductor.Clock.Offset - 1.0) < 0.05,
                "a late audio duration applies the saved recording offset unless the player changed it");

            // 3. A lookup dropped by a full queue is not marked asked and is retried.
            var queueConductor = new LyricConductor();
            queueConductor.FindLyrics = delegate(string artist, string title) { return null; };
            var queued = 0;
            queueConductor.TryRequestLookup = delegate(string artist, string title)
            {
                if (queued == 0)
                {
                    return false;
                }

                queued++;
                return true;
            };
            var queueSnap = new NowPlayingSnapshot
            {
                Title = "Queue Song", Artist = "Queue Artist", Playing = true, Position = 1.0,
                Duration = 200.0, HasPosition = true, UpdatedUnix = 1000.0
            };
            queueConductor.Poll(queueSnap, 1000.0, 0.0, 0.016);
            var droppedNotAsked = !queueConductor.WasLookedUp("Queue Artist", "Queue Song") &&
                                  queueConductor.LookupsStarted == 0;
            queued = 1;
            var retried = queueConductor.RetryLookup() && queueConductor.WasLookedUp("Queue Artist", "Queue Song") &&
                          queueConductor.LookupsStarted == 1;
            var fetcher = Read("src", "LiftoffLyrics", "LyricFetcher.cs");
            var runtime = Read("src", "LiftoffLyrics", "LyricRuntime.cs");
            Program.Check(droppedNotAsked && retried &&
                          fetcher.Contains("if (_requests.Count >= 4)") && fetcher.Contains("return false;") &&
                          runtime.Contains("if (!_fetcher.Request(_conductor.Artist, _conductor.Title, _lastDuration, true))") &&
                          runtime.Contains("_conductor.RetryLookup();") &&
                          runtime.Contains("UserMessages.LookupBusy") &&
                          Read("src", "LiftoffLyrics.Core", "UserMessages.cs").Contains("LookupBusy"),
                "a dropped online lookup stays unasked, is retried and the fresh key says when the queue is full");

            // 4. LRC offset and timestamps reject NaN, Infinity and overflow.
            double lrcSeconds;
            var nanOffset = LyricFormat.Parse("[offset:NaN]\n[00:05.00]line\n", "nan.lrc", 3.4);
            var infOffset = LyricFormat.Parse("[offset:1e999]\n[00:05.00]line\n", "inf.lrc", 3.4);
            var negInfOffset = LyricFormat.Parse("[offset:-Infinity]\n[00:05.00]line\n", "ninf.lrc", 3.4);
            var hugeTime = LyricFormat.Parse("[999999999999999999999999999999:00]line\n[00:03.00]good\n", "huge.lrc", 3.4);
            Program.Check(!LrcParser.TryParseTime("999999999999999999999999999999:00", out lrcSeconds) &&
                          LrcParser.TryParseTime("00:05.50", out lrcSeconds) && Math.Abs(lrcSeconds - 5.5) < 1e-9 &&
                          nanOffset.Lines.Count == 1 && Math.Abs(nanOffset.Lines[0].Start - 5.0) < 1e-9 &&
                          infOffset.Lines.Count == 1 && Math.Abs(infOffset.Lines[0].Start - 5.0) < 1e-9 &&
                          negInfOffset.Lines.Count == 1 && Math.Abs(negInfOffset.Lines[0].Start - 5.0) < 1e-9 &&
                          hugeTime.Lines.Count == 1 && Math.Abs(hugeTime.Lines[0].Start - 3.0) < 1e-9,
                "LRC metadata and timestamps reject NaN, Infinity and overflow");

            // 5. Now-playing rejects non-finite numbers and the lyric clock ignores non-finite input.
            var nanPosition = NowPlayingFile.Parse("title=Song\nposition=NaN\nhasposition=1\n");
            var infPosition = NowPlayingFile.Parse("title=Song\nposition=1e999\nhasposition=1\n");
            var badUpdated = NowPlayingFile.Parse("title=Song\nposition=5.0\nhasposition=1\nupdated=NaN\n");
            var goodPosition = NowPlayingFile.Parse("title=Song\nposition=5.0\nhasposition=1\nupdated=1000.0\n");
            var guardClock = new LyricClock();
            guardClock.Start(10.0);
            guardClock.Seek(double.NaN);
            guardClock.Follow(double.PositiveInfinity, 1.0);
            guardClock.Tick(double.NaN);
            var infiniteClock = new LyricClock();
            infiniteClock.Start(double.NegativeInfinity);
            Program.Check(nanPosition.Position == 0.0 && !nanPosition.HasPosition &&
                          infPosition.Position == 0.0 && !infPosition.HasPosition &&
                          badUpdated.UpdatedUnix == 0.0 && goodPosition.HasPosition &&
                          Math.Abs(goodPosition.Position - 5.0) < 1e-9 &&
                          Math.Abs(guardClock.Position - 10.0) < 1e-9 &&
                          Math.Abs(infiniteClock.Position) < 1e-9,
                "non-finite now-playing values are rejected and the lyric clock ignores NaN and Infinity");

            // 6. A partly bad offsets or songs file keeps its good lines on disk.
            var mixPath = Path.Combine(root, "mixed-offsets.txt");
            File.WriteAllText(mixPath, "artist|song\t-2.50\nbroken line without tab\nother|song\t4.00\n");
            var mixed = new NudgeFile(mixPath);
            var reloadedMixed = new NudgeFile(mixPath);
            var mixSongsPath = Path.Combine(root, "mixed-songs.txt");
            File.WriteAllText(mixSongsPath,
                "artist|song\ttap=0.50\ttaps=2\nbroken line\nother|song\ttap=-0.25\ttaps=1\n");
            var mixedSongs = new SongStore(mixSongsPath);
            var reloadedSongs = new SongStore(mixSongsPath);
            Program.Check(mixed.Count == 2 && Math.Abs(reloadedMixed.Get("Artist", "Song") + 2.5) < 1e-9 &&
                          !File.ReadAllText(mixPath).Contains("broken") &&
                          mixedSongs.Count == 2 && reloadedSongs.Get("Artist", "Song").HasTap &&
                          Math.Abs(reloadedSongs.Get("Artist", "Song").TapShift - 0.5) < 1e-9 &&
                          !File.ReadAllText(mixSongsPath).Contains("broken"),
                "partly bad offsets and songs files rewrite the good lines instead of deleting them");

            // 7. A late duration re-checks an automatic track choice.
            Program.Check(runtime.Contains("var canRecheck = _conductor.Track == null || (_manualTrack == null && !_manualLyricChoice);") &&
                          runtime.Contains("!ReferenceEquals(chosenBefore, late)") &&
                          runtime.Contains("_fitDurationTried <= 1.0") &&
                          runtime.Contains("FadeOldWords(now, 0.2)") &&
                          runtime.Contains("track length is now"),
                "a late audio duration re-checks an automatic lyric choice and keeps a manual one");

            // 8. A wrong-length manual pick clears the old track and words.
            var trackConductor = new LyricConductor();
            trackConductor.UseTrack(lrc);
            var hadTrack = trackConductor.Track != null;
            trackConductor.UseTrack(null);
            var wrongBlock = Slice(runtime, "if (fit == LyricFit.WrongLength)", "_manualTrack = track;");
            Program.Check(hadTrack && trackConductor.Track == null &&
                          wrongBlock.Contains("_manualTrack = null;") &&
                          wrongBlock.Contains("_conductor.UseTrack(null);") &&
                          wrongBlock.Contains("_lyricOrigin = StateLyricSources.None;") &&
                          runtime.Contains("if (late != null && !ReferenceEquals(chosenBefore, late)") &&
                          runtime.Contains("_manualLyricChoice = true;"),
                "a wrong-length manual file clears the old track and the automatic retry does not bring it back");

            // 9. Online name match refuses a short title inside a different longer title.
            Program.Check(!LyricPick.NamesMatch("Artist", "Hello", "Artist", "Hello Goodbye") &&
                          !LyricPick.NamesMatch("Artist", "Hello Goodbye", "Artist", "Hello") &&
                          LyricPick.NamesMatch("Artist", "Hello Goodbye", "Artist", "Hello Goodbye") &&
                          LyricPick.NamesMatch("Artist", "Hello (Official Video)", "Artist", "Hello") &&
                          LyricPick.NamesMatch("Some Band", "Rare Song", "Some Band", "Rare Song - From the Movie X") &&
                          !LyricPick.NamesMatch("Other Band", "Hello", "Artist", "Hello"),
                "online name matching refuses a short title inside a different longer title");

            // 10. Saving past 400 entries evicts the oldest and keeps the newest on disk.
            var capPath = Path.Combine(root, "cap-offsets.txt");
            var capFile = new NudgeFile(capPath);
            for (var i = 0; i < 405; i++)
            {
                capFile.Set("Cap Artist", "Song " + i.ToString(CultureInfo.InvariantCulture), 1.0 + i * 0.05);
            }

            var capReload = new NudgeFile(capPath);
            var capSongsPath = Path.Combine(root, "cap-songs.txt");
            var capSongs = new SongStore(capSongsPath);
            for (var i = 0; i < 405; i++)
            {
                capSongs.SetTap("Cap Artist", "Song " + i.ToString(CultureInfo.InvariantCulture), 0.5, 2);
            }

            var capSongsReload = new SongStore(capSongsPath);
            Program.Check(capFile.Count == 400 && capReload.Get("Cap Artist", "Song 404") > 0.0 &&
                          File.ReadAllText(capPath).Contains("cap artist|song 404") &&
                          capFile.LastMessage.IndexOf("one old entry was removed", StringComparison.Ordinal) >= 0 &&
                          capSongs.Count == 400 && capSongsReload.Get("Cap Artist", "Song 404").HasTap &&
                          File.ReadAllText(capSongsPath).Contains("cap artist|song 404") &&
                          capSongs.LastMessage.IndexOf("one old entry was removed", StringComparison.Ordinal) >= 0,
                "saving past 400 entries evicts the oldest entry with a note and keeps the newest on disk");

            // 11. ControlBridge polls again after the wall clock steps backwards.
            var clockFolder = Path.Combine(root, "bridge-clock");
            var clockBridge = new ControlBridge(clockFolder);
            var clockApplied = 0;
            var clockNotes = new List<string>();
            clockBridge.Tick(1000.0, null, delegate { return true; }, clockNotes.Add);
            var clockCommands = Path.Combine(clockFolder, "control", "commands");
            Directory.CreateDirectory(clockCommands);
            File.WriteAllText(Path.Combine(clockCommands, "a.cmd"), "protocol=2\naction=nudge\nvalue=0.1\n");
            clockBridge.Tick(1000.1, null, delegate { clockApplied++; return true; }, clockNotes.Add);
            var beforeStep = clockApplied;
            clockBridge.Tick(990.0, null, delegate { clockApplied++; return true; }, clockNotes.Add);
            Program.Check(beforeStep == 0 && clockApplied == 1,
                "a backward wall-clock step resets the control poll cooldown and commands run again");

            // 12. In-session nudge is clamped to +/-600 s with a plain hint.
            var clampClock = new LyricClock();
            clampClock.Nudge(601.0);
            var plusClamp = Math.Abs(clampClock.Offset - 600.0) < 1e-9;
            clampClock.Nudge(-1201.0);
            var minusClamp = Math.Abs(clampClock.Offset + 600.0) < 1e-9;
            var clampConductor = new LyricConductor();
            clampConductor.FindLyrics = delegate(string artist, string title) { return lrc; };
            clampConductor.Poll(new NowPlayingSnapshot
            {
                Title = "Clamp Song", Artist = "Clamp Artist", Playing = true, Position = 1.0,
                Duration = 200.0, HasPosition = true, UpdatedUnix = 1000.0
            }, 1000.0, 0.0, 0.016);
            var plusLimited = clampConductor.Nudge(700.0);
            clampConductor.ForgetNudge();
            var normalLimited = clampConductor.Nudge(0.1);
            Program.Check(plusClamp && minusClamp && plusLimited && !normalLimited &&
                          Math.Abs(clampConductor.Clock.Offset - 0.1) < 1e-9 &&
                          runtime.Contains("ShowErrorNow(UserMessages.OffsetLimited)") &&
                          Read("src", "LiftoffLyrics.Core", "UserMessages.cs").Contains("offset must be between -600.0 and 600.0 s"),
                "in-session nudges stop at the 600 s save limit and show the limit hint");

            // 13. Stale app commands do not run at launch and _done keeps undeletable paths.
            var staleFolder = Path.Combine(root, "bridge-stale");
            var staleBridge = new ControlBridge(staleFolder);
            var staleCommands = Path.Combine(staleFolder, "control", "commands");
            Directory.CreateDirectory(staleCommands);
            var stalePath = Path.Combine(staleCommands, "old.cmd");
            File.WriteAllText(stalePath, "protocol=2\naction=nudge\nvalue=0.1\n");
            File.SetLastWriteTimeUtc(stalePath, DateTime.UtcNow.AddMinutes(-5));
            var staleApplied = 0;
            var staleNotes = new List<string>();
            staleBridge.Tick(1000.0, null, delegate { staleApplied++; return true; }, staleNotes.Add);
            var freshPath = Path.Combine(staleCommands, "fresh.cmd");
            File.WriteAllText(freshPath, "protocol=2\naction=nudge\nvalue=0.1\n");
            staleBridge.Tick(1000.6, null, delegate { staleApplied++; return true; }, staleNotes.Add);
            Program.Check(staleApplied == 1 && !File.Exists(stalePath) &&
                          staleNotes.Exists(n => n.IndexOf("earlier session", StringComparison.Ordinal) >= 0) &&
                          staleBridge.LastProblem.IndexOf("earlier session", StringComparison.Ordinal) >= 0 &&
                          Read("src", "LiftoffLyrics", "ControlBridge.cs").Contains("_done.RemoveWhere(p => !File.Exists(p));") &&
                          !Read("src", "LiftoffLyrics", "ControlBridge.cs").Contains("_done.Clear();"),
                "a stale command from an earlier session is ignored and undeletable paths stay in the done set");

            // 14. Logs and status numbers stay invariant under a comma-decimal culture.
            var previousCulture = Thread.CurrentThread.CurrentCulture;
            var noisy = "0.1 s";
            try
            {
                Thread.CurrentThread.CurrentCulture = new CultureInfo("de-DE");
                var cultureClock = new LyricClock();
                cultureClock.Nudge(0.1);
                noisy = cultureClock.OffsetLabel();
            }
            finally
            {
                Thread.CurrentThread.CurrentCulture = previousCulture;
            }

            var localMusic = Read("src", "LiftoffLyrics", "LocalMusic.cs");
            Program.Check(noisy == "+0.1 s" &&
                          !runtime.Contains("songTime.ToString(\"0.00\")") &&
                          !runtime.Contains("_conductor.Time.ToString(\"0.00\")") &&
                          !runtime.Contains("_music.Length.ToString(\"0.0\")") &&
                          !runtime.Contains("Math.Round(_lastDuration).ToString(\"0\")") &&
                          !localMusic.Contains("clip.length.ToString(\"0.0\")") &&
                          runtime.Contains("CultureInfo.InvariantCulture") &&
                          localMusic.Contains("CultureInfo.InvariantCulture"),
                "logs and status numbers use InvariantCulture and stay dotted under a German locale");

            // 15. RemoveEmoji drops a lone high surrogate without eating the next character.
            Program.Check(TitleClean.RemoveEmoji("a\uD800b") == "ab" &&
                          TitleClean.RemoveEmoji("a\uD83D\uDE00b") == "ab" &&
                          TitleClean.RemoveEmoji("a\uDC00b") == "ab" &&
                          Read("src", "LiftoffLyrics.Core", "TitleClean.cs")
                              .Contains("if (i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))"),
                "RemoveEmoji drops a lone surrogate without dropping the following character");
        }

        private static string Slice(string text, string start, string end)
        {
            var from = text.IndexOf(start, StringComparison.Ordinal);
            if (from < 0)
            {
                return string.Empty;
            }

            var to = text.IndexOf(end, from, StringComparison.Ordinal);
            return to > from ? text.Substring(from, to - from) : string.Empty;
        }

        private static string Read(params string[] parts)
        {
            var path = Path.Combine(parts);
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }
    }
}
