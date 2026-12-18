using System;
using System.IO;
using System.Reflection;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.127.0 round 15 wording pass. One offline check for the player-facing messages:
    /// every required message key is a short non-empty line, old wording is gone, and the
    /// app shows a status-file error in one place only.
    /// </summary>
    internal static class Round15Check
    {
        public static void Run()
        {
            Program.Section("round 15 wording pass (1.127.0)");

            var keysOk = true;
            var keyCount = 0;
            var forbidden = new[]
            {
                "on-screen lyrics", "on-screen words", "Numpad 9 and save again",
                "HUD text was removed", "lyric library is off", "Run F10 in the game first"
            };
            var fields = typeof(UserMessages).GetFields(BindingFlags.Public | BindingFlags.Static);
            for (var i = 0; i < fields.Length; i++)
            {
                var field = fields[i];
                if (!field.IsLiteral || field.FieldType != typeof(string))
                {
                    continue;
                }

                keyCount++;
                var value = field.GetRawConstantValue() as string ?? string.Empty;
                if (value.Length == 0 || value.Length > UserMessages.MaxLength ||
                    value != value.Trim() || value.IndexOf('\r') >= 0 || value.IndexOf('\n') >= 0)
                {
                    keysOk = false;
                }

                for (var f = 0; f < forbidden.Length; f++)
                {
                    if (value.IndexOf(forbidden[f], StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        keysOk = false;
                    }
                }
            }

            var files = new[]
            {
                "src/LiftoffLyrics.Core/UserMessages.cs",
                "src/LiftoffLyrics.Core/ControlAppPaths.cs",
                "src/LiftoffLyrics.Core/PanelText.cs",
                "src/LiftoffLyrics.Core/SongPicker.cs",
                "src/LiftoffLyrics.Core/SongFinderJson.cs",
                "src/LiftoffLyrics/LyricRuntime.cs",
                "src/LiftoffLyrics/MouseWindow.cs",
                "src/LiftoffLyrics/OnScreenUi.cs",
                "src/LiftoffLyrics/SettingsMenu.cs",
                "src/LiftoffLyrics/SongFinder.cs",
                "app/LiftoffLyricsControl/MainForm.cs"
            };
            var wordingOk = true;
            var app = string.Empty;
            for (var i = 0; i < files.Length; i++)
            {
                var path = files[i];
                var text = File.Exists(path) ? File.ReadAllText(path) : string.Empty;
                if (text.Length == 0)
                {
                    wordingOk = false;
                    continue;
                }

                if (path.EndsWith("MainForm.cs", StringComparison.Ordinal))
                {
                    app = text;
                }

                for (var f = 0; f < forbidden.Length; f++)
                {
                    if (text.IndexOf(forbidden[f], StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        wordingOk = false;
                    }
                }
            }

            var oneErrorPlace = app.Length > 0 &&
                                app.Contains("ShowStatusError(\"Status file is old; waiting for the mod.\")") &&
                                app.Contains("ShowStatusError(\"Status file is corrupt: \"") &&
                                !app.Contains("_lblMessage.Text = \"Status: status file") &&
                                !app.Contains("Status: put the app in the plugin folder") &&
                                app.Contains("_lblOffset.Text = \"Offset: \"");

            Program.Check(keyCount >= 30 && keysOk && wordingOk && oneErrorPlace,
                "every required message key is a short non-empty line, no forbidden old wording remains, and the app shows a status-file error once");
        }
    }
}
