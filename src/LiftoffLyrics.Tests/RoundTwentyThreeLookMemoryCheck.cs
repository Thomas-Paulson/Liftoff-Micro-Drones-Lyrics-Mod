using System;
using System.IO;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.161.71 check for the per-song look memory save. The F2 "Word height" slider
    /// (WindowWordHeightChanged) and the companion app (control setting word_height) call
    /// NoteLookScaleChanged, which notes the hand-set scale in SongLookMemory
    /// (SongLookMemory.NoteScaleChanged -> Persist). The settings menu row "Word height (m)"
    /// (SettingsMenu.StepHeight) writes the same setting and calls _host.Changed("Word height ..."),
    /// and Changed rebuilt the text scale but never noted the scale in the look memory.
    /// So a word height set from the menu was not saved in SongLooks.txt and not restored
    /// for that song next time, while the same value set from F2 or the app was.
    /// </summary>
    internal static class RoundTwentyThreeLookMemoryCheck
    {
        public static void Run()
        {
            Program.Section("A word height set from the menu is saved in the per-song look memory (1.161.71)");
            var runtime = Read("src/LiftoffLyrics/LyricRuntime.cs");
            var menu = Read("src/LiftoffLyrics/SettingsMenu.cs");
            var memory = Read("src/LiftoffLyrics.Core/SongLookMemory.cs");

            var menuWrites = Between(menu, "private void StepHeight()", "private void StepDwell()");
            Program.Check(menuWrites.Contains("_settings.WordHeight.Value = Next(Heights, _settings.WordHeight.Value);") &&
                          menuWrites.Contains("_host.Changed(\"Word height \""),
                "the settings menu Word height row writes WordHeight and calls Changed");

            var changed = Between(runtime, "public void Changed(string what)", "public bool WindowPanelOn");
            var wordHeight = Between(changed, "StartsWith(\"Word height\"", "}");
            Program.Check(wordHeight.Contains("NoteLookScaleChanged();"),
                "Changed calls NoteLookScaleChanged for the Word height row (" +
                wordHeight.Length + " chars)");

            var note = Between(runtime, "private void NoteLookScaleChanged()", "private void NoteLookDistanceChanged()");
            Program.Check(note.Contains("_lookMemory.NoteScaleChanged(_settings.WordHeight.Value);"),
                "NoteLookScaleChanged notes the scale in the per-song look memory");

            var persist = Between(memory, "public bool NoteScaleChanged(double value)", "public bool NoteDistanceChanged(double value)");
            Program.Check(persist.Contains("return Persist();") &&
                          memory.Contains("_save(_filePath, _store.Clone());"),
                "SongLookMemory.NoteScaleChanged persists the look file");

            Program.Check(runtime.Contains("public void WindowWordHeightChanged()") &&
                          Between(runtime, "public void WindowWordHeightChanged()", "public void WindowMaxDistanceChanged()")
                              .Contains("NoteLookScaleChanged();"),
                "the F2 slider path still calls NoteLookScaleChanged");
        }

        private static string Read(string path)
        {
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }

        private static string Between(string source, string from, string to)
        {
            var start = source.IndexOf(from, StringComparison.Ordinal);
            if (start < 0)
            {
                return string.Empty;
            }

            var end = source.IndexOf(to, start + from.Length, StringComparison.Ordinal);
            return end > start ? source.Substring(start, end - start) : string.Empty;
        }
    }
}
