using System;
using System.IO;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.153.0 consistency check: current player docs, F2 labels, the companion app labels
    /// and the config key names agree with the code on word styles, distance limits,
    /// Tricks mode, ghost line and the renamed word-style key.
    /// </summary>
    internal static class DocsConfigCheck
    {
        public static void Run()
        {
            Program.Section("1.156.10 docs, F2 and config consistency");
            var controls = Norm(Read("docs", "CONTROLS.md"));
            var readme = Norm(Read("README.md"));
            var settingsDoc = Norm(Read("SETTINGS.md"));
            var quick = Norm(Read("QUICKSTART.md"));
            var troubleshooting = Norm(Read("docs", "TROUBLESHOOTING.md"));
            var settings = Norm(Read("src", "LiftoffLyrics", "Settings.cs"));
            var mouse = Norm(Read("src", "LiftoffLyrics", "MouseWindow.cs"));
            var runtime = Norm(Read("src", "LiftoffLyrics", "LyricRuntime.cs"));
            var messages = Norm(Read("src", "LiftoffLyrics.Core", "UserMessages.cs"));
            var form = Norm(Read("app", "LiftoffLyricsControl", "MainForm.cs"));
            var changelog = Norm(Read("CHANGELOG.md"));

            var styleNames = new[] { "Neon", "Channel", "LED", "Block", "Metal", "Off" };
            var f6Line = "| `F6` | Step through the word styles: Neon, Channel, LED, Block, Metal and Off. Shift with F6 moves to the next line colour. |";
            var padLine = "| `Numpad 4` | Step through the word styles: Neon, Channel, LED, Block, Metal and Off. Shift with Numpad 4 moves to the next line colour. |";
            Program.Check(controls.Contains(f6Line) && controls.Contains(padLine) &&
                          !controls.Contains("LED is the only style") &&
                          settingsDoc.Contains("Steps through Neon, Channel, LED, Block, Metal and Off") &&
                          quick.Contains("Neon, Channel, LED, Block,\nMetal and Off") &&
                          !quick.Contains("keep the LED style"),
                "F6 and Numpad 4 docs list every word style and Off, with no LED-only text left");

            var styleOk = readme.Contains("docs/CONTROLS.md") &&
                          readme.Contains("Neon, Channel, LED, Block, Metal") &&
                          readme.Contains("Off") &&
                          !readme.Contains("LED is the only style");
            for (var i = 0; i < styleNames.Length; i++)
            {
                styleOk = styleOk && controls.Contains(styleNames[i]);
            }

            Program.Check(styleOk,
                "README links docs/CONTROLS.md and its short controls list names every word style and Off");

            var maxRow = "| Max distance (m) | 2 - Placement | 1 to 350 | 200 |";
            Program.Check(settingsDoc.Contains(maxRow) &&
                          settingsDoc.Contains("defaults 1 m and 200 m") &&
                          settingsDoc.Contains("| Start the media watcher script | 7 - Lyrics | on or off | true (on) |") &&
                          readme.Contains("docs/CONTROLS.md") &&
                          !settingsDoc.Contains("| Max distance (m) | 2 - Placement | 20 to 350 | 200 |") &&
                          !settingsDoc.Contains("Start the media watcher script (fallback)"),
                "SETTINGS matches the real max distance range and default and the real watcher key name, and README links docs/CONTROLS.md");

            Program.Check(settings.Contains("MaxDistance = config.Bind(paint, \"Max distance (m)\", 200f,") &&
                          settings.Contains("MinDistance = config.Bind(paint, \"Min distance (m)\", 1f,") &&
                          settings.Contains("GhostLineOn = config.Bind(general, \"Ghost line\", false,") &&
                          settings.Contains("TextMode = config.Bind(paint, \"Text mode (Normal or Tricks)\", \"Normal\",") &&
                          settings.Contains("StartStyle = config.Bind(style, \"Word style (Neon, Channel, LED, Block or Metal)\", \"LED\",") &&
                          settings.Contains("\"Word style\", styleKeyDefault") &&
                          settings.Contains("\"word style\", KeyStyle"),
                "plugin config binds and key list use the real distance, ghost, Tricks, style and renamed style-key names");

            Program.Check(mouse.Contains("GUILayout.Label(_host.StyleName, _big);") &&
                          mouse.Contains("Words appear in the world as 3D signs") &&
                          mouse.Contains("SliderRow(\"Max search distance\", _settings.MaxDistance.Value, 1f, 350f,") &&
                          mouse.Contains("within the search distance") &&
                          !mouse.Contains("Only word style") &&
                          !mouse.Contains("3D LED boards") &&
                          !mouse.Contains("20f, 350f") &&
                          !mouse.Contains("within 15 m"),
                "F2 window shows the live style and uses the real distance limits with no LED-only text");

            Program.Check(form.Contains("\"Word style (default LED):\"") &&
                          form.Contains("Word style (default LED):") &&
                                                    !form.Contains("Surface words face the player")
                          &&
                          form.Contains("\"Tricks mode: fixed words, collision, no HUD, 10 s (default off)\"") &&
                          form.Contains("\"Ghost line (default off)\"") &&
                          form.Contains("\"Max search distance in metres (default 200):\"") &&
                          controls.Contains("`Word style` list: Neon, Channel, LED, Block, Metal or Off.") &&
                          controls.Contains("`Surface words face the player`: legacy no-effect setting kept for old configs.") &&
                          controls.Contains("`Tricks mode`") &&
                          controls.Contains("`Ghost line`") &&
                          controls.Contains("`Max search distance`"),
                "companion app labels list the real styles, Tricks mode, surface facing, ghost line and distance, and docs/CONTROLS names them");

            Program.Check(runtime.Contains("string.Equals(keys[i].Key, \"word style\", StringComparison.Ordinal)") &&
                          messages.Contains("public const string NoLedSign = \"word style is off\";") &&
                          troubleshooting.Contains("The hint may say `word style is off`.") &&
                          troubleshooting.Contains("turn the word style back on with") &&
                          !troubleshooting.Contains("LED words are off") &&
                          !troubleshooting.Contains("turn the LED word style back on"),
                "the runtime key report and the off-style hint use the renamed word style, not LED only");

                        Program.Check(changelog.Contains("## 1.156.10 - 2026-12-20") &&
                          changelog.Contains("A second copy of a `Songs.txt` entry now keeps fields that only the first line had") &&
                          changelog.Contains("A later zero line in `LyricOffsets.txt` now removes an earlier copy") &&
                          changelog.Contains("When `Songs.txt` or `LyricOffsets.txt` is past 400 entries and a save fails") &&
                          changelog.Contains("A busy or locked data file is now refused") &&
                          changelog.Contains("read-only old config is kept whole") &&
                          changelog.Contains("cache file could not be written no longer says it was saved") &&
                          changelog.Contains("## 1.156.9 - 2026-12-20") &&
                          changelog.Contains("first-run report now refreshes at most once a second") &&
                          changelog.Contains("guarded frame steps and the control bridge now pass cached delegates") &&
                          changelog.Contains("prediction song key are cached") &&
                          changelog.Contains("HUD dock path computes its camera pose once per frame") &&
                          changelog.Contains("Each live word is projected once per frame") &&
                          changelog.Contains("Curved-letter placement reuses one list") &&
                          changelog.Contains("4740 checks, 0 failed.") &&
                          changelog.Contains("INSTALL_1.156.10.md") &&
                          changelog.Contains("## 1.156.7 - 2026-12-20") &&
                          changelog.Contains("package DLL and control app report the same version") &&
                          changelog.Contains("4691 checks, 0 failed.") &&
                          changelog.Contains("INSTALL_1.156.7.md") &&
                          changelog.Contains("## 1.156.6 - 2026-12-20") &&
                          changelog.Contains("Changing the word style from the F2 control window now keeps the song's saved colour") &&
                          changelog.Contains("Both halves of a split word now share one palette colour") &&
                          changelog.Contains("A split word now keeps its Accent emphasis mark") &&
                          changelog.Contains("Word replacement no longer picks one half of a split word") &&
                          changelog.Contains("gate row count of 4") &&
                          changelog.Contains("4685 checks, 0 failed.") &&
                          changelog.Contains("INSTALL_1.156.6.md") &&
                          changelog.Contains("## 1.156.5 - 2026-12-19") &&
                          changelog.Contains("blank or bad `status.txt` value for plate, shadow, HUD docking, occlusion docking or look quality") &&
                          changelog.Contains("INSTALL_1.156.5.md") &&
                          changelog.Contains("## 1.156.4 - 2026-12-19") &&
                          changelog.Contains("Cross-line old word replacement now allows a word exactly four places old") &&
                          changelog.Contains("keeps the floor kind instead of curved") &&
                          changelog.Contains("drops the most-recent colour at once") &&
                          changelog.Contains("media stop at the track end finishes the last line") &&
                          changelog.Contains("Lines with the same timestamp keep the lyric file order") &&
                          changelog.Contains("Tap targets include the first lines cue") &&
                          changelog.Contains("4670 checks, 0 failed.") &&
                          changelog.Contains("## 1.156.3 - 2026-12-19") &&
                          changelog.Contains("bad optional colour value") &&
                          changelog.Contains("no real lyric words") &&
                          changelog.Contains("custom shader gradient colours") &&
                          changelog.Contains("stopped `MediaWatcher.ps1` process") &&
                          changelog.Contains("backup folders by numeric timestamp and suffix") &&
                          changelog.Contains("4664 checks, 0 failed.") &&
                          changelog.Contains("## 1.156.2 - 2026-12-19") &&
                          changelog.Contains("Turning emphasis colour back on") &&
                          changelog.Contains("Repeated hooks and repeated lines are Accent only") &&
                          changelog.Contains("StrongHookScale") &&
                          changelog.Contains("4650 checks, 0 failed.") &&
                          changelog.Contains("## 1.156.1 - 2026-12-19") &&
                          changelog.Contains("lrc.red timeout") &&
                          changelog.Contains("word-check mark") &&
                          changelog.Contains("version matching now works both ways") &&
                          changelog.Contains("Strong word") &&
                          changelog.Contains("newest word colour") &&
                          changelog.Contains("4647 checks, 0 failed.") &&
                          changelog.Contains("## 1.156.0 - 2026-12-19") &&
                          changelog.Contains("Neon glow strength now applies once") &&
                          changelog.Contains("Glow no longer dims with distance") &&
                          changelog.Contains("Emphasis words") &&
                          changelog.Contains("ffd23a") &&
                          changelog.Contains("fff1d0") &&
                          changelog.Contains("lrc.red") &&
                          changelog.Contains("4639 checks, 0 failed.") &&
                          changelog.Contains("## 1.155.0 - 2026-12-19") &&
                          changelog.Contains("Neon glow strength now applies once") &&
                          changelog.Contains("Glow no longer dims with distance") &&
                          changelog.Contains("Font neon signs no longer create the extra glow copy objects") &&
                          changelog.Contains("spread over four frames") &&
                          changelog.Contains("4573 checks, 0 failed.") &&
                          changelog.Contains("## 1.154.0 - 2026-12-19") &&
                          changelog.Contains("Floor signs stay upright and steady") &&
                          changelog.Contains("overlap guard fades out over 0.12 s") &&
                          changelog.Contains("Tricks soak now models the same overlap fade") &&
                          changelog.Contains("4572 checks, 0 failed.") &&
                          changelog.Contains("Tricks air words fit their per-letter panel") &&
                          changelog.Contains("Tricks worst-case update and placement hot paths reuse buffers") &&
                          changelog.Contains("max-live-words soak checks 24 live words") &&
                          changelog.Contains("4566 checks, 0 failed.") &&
                          changelog.Contains("Malformed `.lrc` files") &&
                          changelog.Contains("missing-character box"),
                "the 1.156.10 and 1.156.6 changelog entries cover the fixes and current check count, and the 1.156.4, 1.156.3, 1.156.2, 1.156.1, 1.156.0 and older entries stay intact");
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
