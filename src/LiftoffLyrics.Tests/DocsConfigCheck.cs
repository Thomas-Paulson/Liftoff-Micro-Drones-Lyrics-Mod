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
            Program.Section("1.153.0 docs, F2 and config consistency");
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

            var styleOk = readme.Contains("steps through Neon, Channel, LED, Block, Metal and Off") &&
                          readme.Contains("| `Numpad 4` / `F6` | Word style: Neon, Channel, LED, Block, Metal, Off") &&
                          !readme.Contains("| `Numpad 4` / `F6` | Keep LED");
            for (var i = 0; i < styleNames.Length; i++)
            {
                styleOk = styleOk && controls.Contains(styleNames[i]);
            }

            Program.Check(styleOk,
                "README style text and key table list every word style and Off");

            var maxRow = "| Max distance (m) | 2 - Placement | 1 to 350 | 200 |";
            Program.Check(settingsDoc.Contains(maxRow) &&
                          settingsDoc.Contains("defaults 1 m and 200 m") &&
                          settingsDoc.Contains("| Start the media watcher script | 7 - Lyrics | on or off | true (on) |") &&
                          readme.Contains("`Max distance (m)` (default 200 m, range 1 to 350 m)") &&
                          !settingsDoc.Contains("| Max distance (m) | 2 - Placement | 20 to 350 | 200 |") &&
                          !settingsDoc.Contains("Start the media watcher script (fallback)"),
                "SETTINGS and README match the real max distance range and default, and the real watcher key name");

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

            Program.Check(changelog.Contains("Tricks air words fit their per-letter panel") &&
                          changelog.Contains("Tricks worst-case update and placement hot paths reuse buffers") &&
                          changelog.Contains("max-live-words soak checks 24 live words") &&
                          changelog.Contains("4566 checks, 0 failed.") &&
                          changelog.Contains("Malformed `.lrc` files") &&
                          changelog.Contains("missing-character box"),
                "the 1.153.0 changelog covers the Tricks readability and performance work and the current check count");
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
