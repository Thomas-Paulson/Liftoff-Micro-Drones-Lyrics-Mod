using System;
using System.Collections.Generic;
using LiftoffLyrics.Core;

namespace LiftoffLyrics
{
    /// <summary>
    /// The settings menu: the settings that matter, one line each, with a key to change each
    /// one. No mouse: the number pad moves the selection and changes the value. Values are
    /// written into the config entries at once and saved when the menu closes.
    /// </summary>
    internal sealed class SettingsMenu
    {
        /// <summary>What the menu asks the running mod to do.</summary>
        public interface IHost
        {
            string StyleName { get; }
            string ColourName { get; }
            string PresetName { get; }
            string PanelName { get; }
            void CycleStyle();
            void CycleColour();
            void CyclePreset();
            void TogglePanel();
            string PlaylistName { get; }
            void NextPlaylist();
            string SongName { get; }
            void NextSong();
            void PreviousSong();
            string MusicState { get; }
            void ToggleMusic();
            void Changed(string what);
            void SaveConfig();
            LocalMusic Music { get; }
            string FirstRunLine { get; }
        }

        private sealed class Item
        {
            public string Name;
            public Func<string> Value;
            public Action Step;
        }

        private static readonly float[] Heights = { 0.20f, 0.28f, 0.35f, 0.45f, 0.60f };
        private static readonly float[] DwellShort = { 0.8f, 1.2f, 1.8f };
        private static readonly float[] DwellLong = { 2.5f, 4.0f, 6.0f };
        private static readonly int[] CueWordValues = { 1, 2, 3, 4, 5, 6 };
        private static readonly int[] CueCharValues = { 8, 10, 12, 15, 20, 25, 30 };
        private static readonly int[] VisibleWordValues = { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23, 24 };
        private static readonly float[] TapWindows = { 0.4f, 0.6f, 0.9f, 1.2f, 1.6f, 2.0f };
        private static readonly int[] ShaderStops = { 2, 3, 4 };
        private static readonly float[] ShaderSpeeds = { 0f, 0.04f, 0.08f, 0.16f, 0.32f };
        private static readonly float[] ShaderPowers = { 2f, 3f, 4.45f, 6f, 9f };
        private static readonly float[] ShaderBevels = { 0f, 0.05f, 0.10f, 0.15f, 0.25f };

        private readonly Settings _settings;
        private readonly IHost _host;
        private readonly List<Item> _items = new List<Item>(21);

        public SettingsMenu(Settings settings, IHost host)
        {
            _settings = settings;
            _host = host;

            Add("Playlist", () => _host.PlaylistName, () => { _host.NextPlaylist(); _host.Changed("Playlist"); });
            Add("Song", () => _host.SongName, () => { _host.NextSong(); _host.Changed("Song"); });
            Add("Previous song", () => "back one", () => { _host.PreviousSong(); _host.Changed("Previous song"); });
            Add("Music", () => _host.MusicState, () => { _host.ToggleMusic(); _host.Changed("Music"); });
            Add("Line colour", () => _host.ColourName, () => { _host.CycleColour(); _host.Changed("Colour"); });
            Add("Word height (m)", () => Number(_settings.WordHeight.Value, "0.00"), () => StepHeight());
            Add("Max visible words", () => _settings.MaxVisibleWords.Value.ToString(), StepVisibleWords);
            Add("Word stay time (s)", DwellLabel, StepDwell);
            Add("Words per cue", () => _settings.CueWords.Value.ToString(), StepCueWords);
            Add("Max characters per cue", () => _settings.CueChars.Value.ToString(), StepCueChars);
            Add("Remember timing per song", () => OnOff(_settings.RememberTiming.Value),
                () => StepBool(_settings.RememberTiming, "Timing memory"));
            Add("Tap window (s)", () => Number(_settings.TapWindow.Value, "0.0"), StepTapWindow);
            Add("Word size", () => _host.PresetName, () => { _host.CyclePreset(); _host.Changed("Word size"); });
            Add("Letter glow", () => OnOff(_settings.LetterGlow.Value), () => StepBool(_settings.LetterGlow, "Letter glow"));
            Add("Top-down gradient", () => OnOff(_settings.GradientTopDown.Value),
                () => StepBool(_settings.GradientTopDown, "Top-down gradient"));
            Add("Per-letter colour shift", () => OnOff(_settings.LetterColourOffset.Value),
                () => StepBool(_settings.LetterColourOffset, "Per-letter colour shift"));
            Add("Slow colour cycle", () => OnOff(_settings.ColourCycle.Value),
                () => StepBool(_settings.ColourCycle, "Slow colour cycle"));
            Add("Custom text shader", () => OnOff(_settings.UseCustomShader.Value),
                () => StepBool(_settings.UseCustomShader, "Custom text shader"));
            Add("Shader gradient stops", () => _settings.ShaderGradientStops.Value.ToString(), StepShaderStops);
            Add("Shader scroll speed", () => Number(_settings.ShaderScrollSpeed.Value, "0.00"), StepShaderSpeed);
            Add("Shader glow power", () => Number(_settings.ShaderGlowPower.Value, "0.00"), StepShaderPower);
            Add("Shader bevel depth", () => Number(_settings.ShaderBevelDepth.Value, "0.00"), StepShaderBevel);
            Add("Diagnostic panel", () => _host.PanelName, () => { _host.TogglePanel(); });
        }

        public bool Open { get; private set; }

        public int Index { get; private set; }

        public int Count
        {
            get { return _items.Count; }
        }

        public string NameAt(int index)
        {
            return index >= 0 && index < _items.Count ? _items[index].Name : string.Empty;
        }

        public string ValueAt(int index)
        {
            if (index < 0 || index >= _items.Count)
            {
                return string.Empty;
            }

            try
            {
                return _items[index].Value();
            }
            catch (Exception)
            {
                return "?";
            }
        }

        public void Toggle()
        {
            Open = !Open;
            Index = 0;
        }

        public void Close()
        {
            if (!Open)
            {
                return;
            }

            Open = false;
            _host.SaveConfig();
        }

        public void Move(int delta)
        {
            if (!Open || _items.Count == 0)
            {
                return;
            }

            Index = ((Index + delta) % _items.Count + _items.Count) % _items.Count;
        }

        /// <summary>Change the value on the selected line. The change is logged by the host.</summary>
        public void Change()
        {
            if (!Open || Index < 0 || Index >= _items.Count)
            {
                return;
            }

            try
            {
                _items[Index].Step();
            }
            catch (Exception exception)
            {
                _host.Changed("That setting could not change: " + exception.Message);
            }
        }

        public void Add(string name, Func<string> value, Action step)
        {
            _items.Add(new Item { Name = name, Value = value, Step = step });
        }

        private static string Number(float value, string format)
        {
            return value.ToString(format);
        }

        private static string OnOff(bool value)
        {
            return value ? "on" : "off";
        }

        private void StepBool(BepInEx.Configuration.ConfigEntry<bool> entry, string name)
        {
            entry.Value = !entry.Value;
            _host.Changed(name + " " + OnOff(entry.Value));
        }

        private string DwellLabel()
        {
            return Number(_settings.DwellShortest.Value, "0.0") + " - " +
                   Number(_settings.DwellLongest.Value, "0.0");
        }

        private void StepHeight()
        {
            _settings.WordHeight.Value = Next(Heights, _settings.WordHeight.Value);
            _host.Changed("Word height " + Number(_settings.WordHeight.Value, "0.00") +
                          " m. The next line is that size.");
        }

        private void StepDwell()
        {
            var index = Nearest(DwellShort, _settings.DwellShortest.Value);
            index = (index + 1) % DwellShort.Length;
            _settings.DwellShortest.Value = DwellShort[index];
            _settings.DwellLongest.Value = DwellLong[index];
            _host.Changed("A word piece stays " + DwellLabel() + " s.");
        }

        private void StepCueWords()
        {
            _settings.CueWords.Value = NextInt(CueWordValues, _settings.CueWords.Value);
            _host.Changed("A cue is " + _settings.CueWords.Value + (_settings.CueWords.Value == 1 ? " word." : " words."));
        }

        private void StepCueChars()
        {
            _settings.CueChars.Value = NextInt(CueCharValues, _settings.CueChars.Value);
            _host.Changed("A cue stops at " + _settings.CueChars.Value + " characters.");
        }

        private void StepVisibleWords()
        {
            _settings.MaxVisibleWords.Value = NextInt(VisibleWordValues, _settings.MaxVisibleWords.Value);
            _host.Changed("Max visible words " + _settings.MaxVisibleWords.Value);
        }

        private void StepTapWindow()
        {
            _settings.TapWindow.Value = Next(TapWindows, _settings.TapWindow.Value);
            _host.Changed("A tap counts within " + Number(_settings.TapWindow.Value, "0.0") + " s.");
        }

        private void StepShaderStops()
        {
            _settings.ShaderGradientStops.Value =
                NextInt(ShaderStops, _settings.ShaderGradientStops.Value);
            _host.Changed("The custom shader gradient has " + _settings.ShaderGradientStops.Value + " stops.");
        }

        private void StepShaderSpeed()
        {
            _settings.ShaderScrollSpeed.Value = Next(ShaderSpeeds, _settings.ShaderScrollSpeed.Value);
            _host.Changed("The custom shader gradient scrolls at " +
                          Number(_settings.ShaderScrollSpeed.Value, "0.00") + ".");
        }

        private void StepShaderPower()
        {
            _settings.ShaderGlowPower.Value = Next(ShaderPowers, _settings.ShaderGlowPower.Value);
            _host.Changed("The custom shader glow power is " +
                          Number(_settings.ShaderGlowPower.Value, "0.00") + ".");
        }

        private void StepShaderBevel()
        {
            _settings.ShaderBevelDepth.Value = Next(ShaderBevels, _settings.ShaderBevelDepth.Value);
            _host.Changed("The custom shader bevel depth is " +
                          Number(_settings.ShaderBevelDepth.Value, "0.00") + ".");
        }

        private static float Next(float[] values, float current)
        {
            return values[(Nearest(values, current) + 1) % values.Length];
        }

        private static int NextInt(int[] values, int current)
        {
            var index = 0;
            var best = int.MaxValue;
            for (var i = 0; i < values.Length; i++)
            {
                var gap = Math.Abs(values[i] - current);
                if (gap < best)
                {
                    best = gap;
                    index = i;
                }
            }

            return values[(index + 1) % values.Length];
        }

        private static int Nearest(float[] values, float current)
        {
            var index = 0;
            var best = double.MaxValue;
            for (var i = 0; i < values.Length; i++)
            {
                var gap = Math.Abs(values[i] - current);
                if (gap < best)
                {
                    best = gap;
                    index = i;
                }
            }

            return index;
        }
    }
}
