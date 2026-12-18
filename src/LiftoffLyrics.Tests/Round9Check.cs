using System;
using System.Collections.Generic;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.121.0 round 9: the 13 findings from docs/bug-hunt-2.md. One offline check per
    /// still-real fix; the findings already fixed by 1.119.0/1.120.0 keep their existing
    /// Round7Check and BugHuntCheck tests. No game, audio file or network is needed.
    /// </summary>
    internal static class Round9Check
    {
        public static void Run()
        {
            Program.Section("round 9 bug hunt 2 (1.121.0)");

            var root = Path.Combine("testout", "round9");
            if (Directory.Exists(root))
            {
                Directory.Delete(root, true);
            }

            Directory.CreateDirectory(root);

            var runtime = Read("src", "LiftoffLyrics", "LyricRuntime.cs");

            // 1. A manual lyric file belongs to the song it was chosen for.
            var findBlock = Slice(runtime,
                "private LyricTrack FindLyrics(string artist, string title, bool quiet)",
                "_fitDurationTried = _lastDuration;");
            var manualClears = CountOf(runtime, "_manualTrack = null;");
            var keyClears = CountOf(runtime, "_manualKey = string.Empty;");
            Program.Check(runtime.Contains("private string _manualKey = string.Empty;") &&
                          runtime.Contains("_manualKey = _conductor.SongKey;") &&
                          findBlock.Contains("if (_manualTrack != null &&") &&
                          findBlock.Contains("string.Equals(_manualKey, TitleClean.Key(artist, title), StringComparison.OrdinalIgnoreCase)") &&
                          findBlock.Contains("return _manualTrack;") &&
                          manualClears == 6 && keyClears == manualClears + 1 &&
                          TitleClean.Key("Artist", "Song") != TitleClean.Key("Artist", "Song Two"),
                "a manual lyric file is used only for the song it was chosen for, not the next song");

            // 2. After a backward Windows clock step, a new app command is still recent.
            var now = new DateTime(2026, 12, 18, 11, 0, 0, DateTimeKind.Utc);
            var clockFolder = Path.Combine(root, "bridge-clock-step");
            var clockBridge = new ControlBridge(clockFolder, delegate { return now; });
            var clockCommands = Path.Combine(clockFolder, "control", "commands");
            var clockApplied = 0;
            var clockNotes = new List<string>();
            clockBridge.Tick(1000.0, null, delegate { clockApplied++; return true; }, clockNotes.Add);
            Directory.CreateDirectory(clockCommands);
            var oldPath = Path.Combine(clockCommands, "old.cmd");
            File.WriteAllText(oldPath, "protocol=1\naction=nudge\nvalue=0.1\n");
            File.SetLastWriteTimeUtc(oldPath, now.AddMinutes(-5));
            clockBridge.Tick(1000.3, null, delegate { clockApplied++; return true; }, clockNotes.Add);
            var oldIgnored = clockApplied == 0 && !File.Exists(oldPath);
            now = now.AddMinutes(-10);
            var freshPath = Path.Combine(clockCommands, "fresh.cmd");
            File.WriteAllText(freshPath, "protocol=1\naction=nudge\nvalue=0.1\n");
            File.SetLastWriteTimeUtc(freshPath, now.AddSeconds(-0.5));
            clockBridge.Tick(990.0, null, delegate { clockApplied++; return true; }, clockNotes.Add);
            Program.Check(oldIgnored && clockApplied == 1 && !File.Exists(freshPath) &&
                          Read("src", "LiftoffLyrics", "ControlBridge.cs")
                              .Contains("stamp < _startedUtc.AddSeconds(-2.0) &&") &&
                          Read("src", "LiftoffLyrics", "ControlBridge.cs")
                              .Contains("stamp < _utcNow().AddSeconds(-2.0);"),
                "a new app command still runs after a backward Windows clock step, while an old session command is still ignored");

            // 3. The fuzzy lookup tier refuses Hello vs Hello Goodbye and keeps real fuzzy matches.
            var wrongRecords = new List<LyricCandidate>
            {
                new LyricCandidate
                {
                    Id = "wrong", Artist = "Artist", Title = "Hello", Duration = 0.0,
                    Timed = true, Text = "[00:01.00]wrong words", Source = "lrclib.net"
                }
            };
            LyricCandidate chosen;
            var wrongFuzzy = LyricMatch.ChooseFuzzy(wrongRecords, 0.0, "Artist", "Hello Goodbye");
            var looseRejected = !LyricLookup.TrySelectLoose(wrongRecords, "Artist", "Hello Goodbye", 0.0, out chosen);
            Program.Check(!wrongFuzzy.Found && wrongFuzzy.Reason == "no fuzzy match" &&
                          looseRejected &&
                          !LyricMatch.FuzzyNamesMatch("Artist", "Hello Goodbye", "Artist", "Hello") &&
                          !LyricMatch.FuzzyNamesMatch("Artist", "Hello", "Artist", "Hello Goodbye") &&
                          LyricMatch.NameScore("Artist", "Hello", "Artist", "Hello Goodbye") == 0.0 &&
                          LyricMatch.FuzzyNamesMatch("Artist", "Hello", "Artist", "Hello") &&
                          LyricMatch.NameScore("Foster The People", "Pumped Up Kicks (Radio Edit)",
                              "Foster The People", "Pumped Up Kicks") >= LyricMatch.FuzzyThreshold &&
                          LyricMatch.NameScore("Foster The People", "Pumped Up Kicks - Live",
                              "Foster The People", "Pumped Up Kicks") >= LyricMatch.FuzzyThreshold &&
                          Read("src", "LiftoffLyrics.Core", "LyricMatch.cs")
                              .Contains("!NameMatch.TitleAgrees(candidateTitle, artist, title)"),
                "the fuzzy and loose title tiers refuse Hello vs Hello Goodbye but keep real fuzzy matches");

            // 7. A missing lyrics folder is optional in Verify; the mod creates it on start.
            var verify = Read("Verify.ps1");
            var lyricsBlock = Slice(verify, "$lyrics = Find-LyricFolder $GameRoot", "$source = Find-SourceCheck $GameRoot");
            Program.Check(lyricsBlock.Contains("Add-Check $true \"Lyrics folder\" \"not found (fine; the mod creates it on first start)\"") &&
                          !lyricsBlock.Contains("Add-Check $false \"Lyrics folder\""),
                "Verify passes a missing lyrics folder because the mod creates it on first start");

            // 8. A failed Desktop copy is a note, not an install FAIL.
            var desktopBlock = Slice(verify, "if (-not $onDesktop) {", "if ($script:failures -gt 0)");
            Program.Check(desktopBlock.Contains("$note = \"Note: verify.txt is in the game folder: \" + $verifyPath") &&
                          desktopBlock.Contains("Write-Host $note") &&
                          !desktopBlock.Contains("FAIL  verify.txt") &&
                          !desktopBlock.Contains("$script:failures++") &&
                          !desktopBlock.Contains("$lines.Add"),
                "a failed Desktop copy of verify.txt shows a note and does not fail a healthy install");

            // 10. Docs and setting agree that there is no on-screen overlay; Numpad 2 clears old HUD text.
            var settingsDoc = Read("SETTINGS.md");
            var controlsDoc = Read("docs", "CONTROLS.md");
            var readme = Read("README.md");
            var settings = Read("src", "LiftoffLyrics", "Settings.cs");
            Program.Check(settingsDoc.Contains("Remove old on-screen HUD text") &&
                          settingsDoc.Contains("no effect; old setting kept for old configs") &&
                          !settingsDoc.Contains("Toggle on-screen lyrics | Words in front of your eyes") &&
                          controlsDoc.Contains("Remove old on-screen HUD text") &&
                          !controlsDoc.Contains("Toggle on-screen lyrics (words in front of your eyes).") &&
                          readme.Contains("| `Numpad 2` | Remove old on-screen HUD text |") &&
                          settings.Contains("\"No effect. The old on-screen overlay was removed; words show in the world. \"") &&
                          settings.Contains("Removes old on-screen HUD text; words stay in the world.") &&
                          !Read("src", "LiftoffLyrics", "SettingsMenu.cs").Contains("On-screen line") &&
                          !runtime.Contains("removed (Numpad 2 clears old HUD text)") &&
                          runtime.Contains("ShowControlError(_settings.KeyOsd.Value, UserMessages.HudTextRemoved)") &&
                          runtime.Contains("_osdOn = false;") &&
                          !readme.Contains("the on-screen line comes on") &&
                          !settingsDoc.Contains("on-screen line and gate") &&
                          !settingsDoc.Contains("gate columns and the on-screen line") &&
                          !settingsDoc.Contains("the\n      on-screen line and the gate columns") &&
                          !settingsDoc.Contains("on-screen line") &&
                          !readme.Contains("docs/audit-1to1.md") &&
                          !settingsDoc.Contains("docs/audit-1to1.md") &&
                          !settingsDoc.Contains("docs/look-parity.md") &&
                          !settingsDoc.Contains("docs/SMOOTH-SPAWN.md"),
                "docs, config text and the settings menu agree that Numpad 2 clears old HUD text and there is no on-screen overlay");

            // 11. Quitting mid-lookup does not join the network worker for 5.5 s on the game thread.
            var fetcher = Read("src", "LiftoffLyrics", "LyricFetcher.cs");
            var disposeBlock = Slice(fetcher, "public void Dispose()", "/// <summary>True while the background lookup thread");
            Program.Check(disposeBlock.Length > 0 &&
                          disposeBlock.Contains("_stop = true;") &&
                          disposeBlock.Contains("Monitor.PulseAll(_lock);") &&
                          disposeBlock.Contains("_thread = null;") &&
                          !disposeBlock.Contains("Join(") &&
                          !disposeBlock.Contains("5500") &&
                          fetcher.Contains("IsBackground = true") &&
                          runtime.Contains("_fetcher.Dispose();") &&
                          runtime.Contains("SafeLogWarning(\"Shutdown: lookup: \""),
                "quitting during a lookup signals the background worker and returns without a 5.5 s join");
        }

        private static int CountOf(string text, string part)
        {
            var count = 0;
            var at = 0;
            while ((at = text.IndexOf(part, at, StringComparison.Ordinal)) >= 0)
            {
                count++;
                at += part.Length;
            }

            return count;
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
