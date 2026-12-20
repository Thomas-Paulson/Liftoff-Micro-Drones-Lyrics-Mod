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
            Program.Section("1.161.0 docs, F2 and config consistency");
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
                          form.Contains("\"Surface words face the player (default off)\"") &&
                          form.Contains("\"Tricks mode: fixed words, collision, no HUD, 10 s (default off)\"") &&
                          form.Contains("\"Ghost line (default off)\"") &&
                          form.Contains("\"Max search distance in metres (default 200):\"") &&
                          controls.Contains("`Word style` list: Neon, Channel, LED, Block or Metal.") &&
                          controls.Contains("`Surface words face the player`") &&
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

                        Program.Check(changelog.Contains("## 1.161.0 - 2026-12-19") &&
                          changelog.Contains("Painted") &&
                          changelog.Contains("outward") &&
                          changelog.Contains("5364 checks, 0 failed.") &&
                          changelog.IndexOf("## 1.161.0", StringComparison.Ordinal) <
                          changelog.IndexOf("## 1.160.0", StringComparison.Ordinal) &&
                          changelog.IndexOf("## 1.160.0", StringComparison.Ordinal) <
                          changelog.IndexOf("## 1.159.0", StringComparison.Ordinal) &&
                          changelog.IndexOf("## 1.159.0", StringComparison.Ordinal) <
                          changelog.IndexOf("## 1.158.0", StringComparison.Ordinal),
                "the 1.161.0 changelog entry is on top with the current check count and the 1.160.0, 1.159.0 and 1.158.0 entries stay below it");

            Program.Check(changelog.Contains("## 1.160.0 - 2026-12-19") &&
                          changelog.Contains("Round 3, distance read") &&
                          changelog.Contains("5360 checks, 0 failed.") &&
                          changelog.Contains("## 1.159.0 - 2026-12-19") &&
                          changelog.Contains("5327 checks, 0 failed."),
                "the 1.160.0 distance read entry stays below as history with its 5360 count and the 1.159.0 entry below it");

            Program.Check(changelog.Contains("## 1.159.0 - 2026-12-19") &&
                          changelog.Contains("Painted") &&
                          changelog.Contains("5327 checks, 0 failed.") &&
                          changelog.Contains("## 1.158.0 - 2026-12-19") &&
                          changelog.Contains("5168 checks, 0 failed."),
                "the 1.159.0 Painted entry stays below as history with its 5327 count and the 1.158.0 entry below it");

            Program.Check(changelog.Contains("## 1.158.0 - 2026-12-19") &&
                          changelog.Contains("5168 checks, 0 failed.") &&
                          changelog.Contains("## 1.157.0 - 2026-12-19") &&
                          changelog.Contains("Rooftop") &&
                          changelog.Contains("Sign style (default Neon):") &&
                          changelog.Contains("sign_style") &&
                          changelog.Contains("5100 checks, 0 failed.") &&
                          changelog.Contains("## 1.156.4 - 2026-12-19") &&
                          changelog.Contains("Cross-line old word replacement now allows a word exactly four places old") &&
                          changelog.Contains("keeps the floor kind instead of curved") &&
                          changelog.Contains("drops the most-recent colour at once") &&
                          changelog.Contains("media stop at the track end finishes the last line") &&
                          changelog.Contains("Lines with the same timestamp keep the lyric file order") &&
                          changelog.Contains("Tap targets include the first lines cue") &&
                          changelog.Contains("4670 checks, 0 failed.") &&
                          changelog.Contains("## 1.156.3 - 2026-12-19") &&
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
                "the 1.161.0, 1.160.0, 1.158.0 and 1.157.0 changelog entries cover the sign styles and current check count, the 1.156.4 and 1.156.3 entries stay intact, and the 1.156.2, 1.156.1, 1.156.0 and older entries stay intact");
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
