using System;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.161.81 round 36: the F6 old look (WorldStyle.Off) and what is saved around it.
    /// The runtime keeps the word style a song with no saved look uses in `_normalStyle`.
    /// NextStyle and the control style key only stored a style that is not Off, and
    /// InitWorld changed a saved Off start style to LED, so the old look was forgotten as
    /// soon as a song without its own saved look started and after a restart.
    /// </summary>
    internal static class RoundThirtySixOldLookCheck
    {
        public static void Run()
        {
            Program.Section("round 36 F6 old look saved and restored (1.161.81)");
            CheckSavedOldLookRoundTrip();
            CheckInitAndStyleKeepOldLook();
            CheckApplySongLookUsesNormalStyle();
        }

        private static void CheckSavedOldLookRoundTrip()
        {
            var root = Path.Combine(Path.GetTempPath(), "ll-round36-oldlook-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            var settingsOk = false;
            var songOk = false;
            try
            {
#if PLUGIN_SETTINGS_AVAILABLE
                var cfgPath = Path.Combine(root, "LiftoffLyrics.cfg");
                var config = new BepInEx.Configuration.ConfigFile(cfgPath, false);
                LiftoffLyrics.SettingsStore.PrepareInMemory(config);
                var settings = new LiftoffLyrics.Settings(config, root);
                settings.StartStyle.Value = "Off";
                string saveError;
                var saved = LiftoffLyrics.SettingsStore.Save(settings, out saveError);
                var text = File.Exists(cfgPath) ? File.ReadAllText(cfgPath) : string.Empty;
                var reopenedConfig = new BepInEx.Configuration.ConfigFile(cfgPath, false);
                LiftoffLyrics.SettingsStore.PrepareInMemory(reopenedConfig);
                var again = new LiftoffLyrics.Settings(reopenedConfig, root);
                var notes = LiftoffLyrics.SettingsCheck.Apply(again, null);
                settingsOk = saved && string.IsNullOrEmpty(saveError) &&
                             text.Contains("Word style (Neon, Channel, LED, Block or Metal) = Off") &&
                             again.StartStyle.Value == "Off" && notes.Count == 0;
#else
                settingsOk = true;
#endif
                var songsPath = Path.Combine(root, SongStore.FileName);
                var songs = new SongStore(songsPath);
                songs.SetLook("Old Look Band", "Old Look Song", WorldStyles.Name(WorldStyle.Off),
                    "ff8a3d", PaletteCheck.DefaultPalette, true, false, 2.8, false);
                var reload = new SongStore(songsPath);
                var entry = reload.Get("Old Look Band", "Old Look Song");
                WorldStyle parsed;
                songOk = reload.LastSaveOk && entry.HasSavedLook && entry.Style == "Off" &&
                         WorldStyles.TryParse(entry.Style, out parsed) && parsed == WorldStyle.Off;
            }
            finally
            {
                if (Directory.Exists(root))
                {
                    Directory.Delete(root, true);
                }
            }

            Program.Check(settingsOk && songOk,
                "a settings file and a Songs.txt line written while the old look (Off) is on read back as Off without a note");
        }

        private static void CheckInitAndStyleKeepOldLook()
        {
            var runtime = Norm(Read("src", "LiftoffLyrics", "LyricRuntime.cs"));
            var init = Between(runtime, "private void InitWorld()", "private void InitSelfTest()");
            var nextStyle = Between(runtime, "private void NextStyle(double now)", "private bool CanShow");
            var styleCase = Between(runtime, "case ControlSettings.StyleKey:", "case ControlSettings.ModeKey:");

            var initOk = init.Contains("_normalStyle = _style;") &&
                         !init.Contains("WorldStyle.Off ? WorldStyle.Led");
            var nextOk = nextStyle.Contains("_style = style;") &&
                         nextStyle.Contains("_normalStyle = style;") &&
                         !nextStyle.Contains("if (style != WorldStyle.Off)");
            var controlOk = styleCase.Contains("_normalStyle = style;") &&
                            !styleCase.Contains("if (style != WorldStyle.Off)");

            Program.Check(initOk,
                "a restart with the old look saved as the start style keeps Off as the normal style instead of changing it to LED");
            Program.Check(nextOk && controlOk,
                "F6 and the control style key store Off as the normal style, so the old look is kept when a song with no saved look starts");
        }

        private static void CheckApplySongLookUsesNormalStyle()
        {
            var runtime = Norm(Read("src", "LiftoffLyrics", "LyricRuntime.cs"));
            var apply = Between(runtime, "private void ApplySongLook()", "private void ApplyLook(WorldStyle style");
            var ok = apply.Contains("if (!entry.HasLook || entry.Unused)") &&
                     apply.Contains("ApplyLook(_normalStyle, null);") &&
                     apply.Contains("var style = _normalStyle;");
            Program.Check(ok,
                "a song with no saved look follows the normal style and a song with a saved style restores that style");
        }

        private static string Norm(string text)
        {
            return text.Replace("\r\n", "\n").Replace('\r', '\n');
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

        private static string Read(params string[] parts)
        {
            var path = Path.Combine(parts);
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }
    }
}
