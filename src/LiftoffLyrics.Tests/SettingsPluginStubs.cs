using System;

// Minimal managed stubs so the real plugin Settings, SettingsStore and SettingsCheck
// code can be compiled into the offline test assembly without Unity or BepInEx running.
namespace UnityEngine
{
    public enum KeyCode
    {
        None = 0, Backspace = 8, Semicolon = 59, Quote = 39, LeftBracket = 91, RightBracket = 93, BackQuote = 96,
        F1 = 282, F2 = 283, F3 = 284, F4 = 285, F5 = 286, F6 = 287, F7 = 288, F8 = 289, F9 = 290,
        F10 = 291, F11 = 292, F12 = 293,
        Keypad0 = 256, Keypad1 = 257, Keypad2 = 258, Keypad3 = 259, Keypad4 = 260, Keypad5 = 261,
        Keypad6 = 262, Keypad7 = 263, Keypad8 = 264, Keypad9 = 265, KeypadDivide = 267,
        KeypadMultiply = 268, KeypadMinus = 269, KeypadPlus = 270, KeypadPeriod = 266, KeypadEquals = 272
    }

    public struct Color
    {
        public float r, g, b, a;

        public Color(float r, float g, float b, float a)
        {
            this.r = r;
            this.g = g;
            this.b = b;
            this.a = a;
        }

        public Color(float r, float g, float b)
        {
            this.r = r;
            this.g = g;
            this.b = b;
            this.a = 1f;
        }

        public static Color white
        {
            get { return new Color(1f, 1f, 1f, 1f); }
        }
    }

    public static class Mathf
    {
        public static float Max(float a, float b)
        {
            return a > b ? a : b;
        }

        public static int Abs(int value)
        {
            return value < 0 ? -value : value;
        }

        public static int RoundToInt(float f)
        {
            return (int)Math.Round(f);
        }

        public static int Clamp(int v, int a, int b)
        {
            return v < a ? a : (v > b ? b : v);
        }

        public static float Clamp(float v, float a, float b)
        {
            return v < a ? a : (v > b ? b : v);
        }
    }
}

#if PLUGIN_SETTINGS_AVAILABLE
namespace BepInEx.Logging
{
    public static class LogWarnShim
    {
        public static void Warn(this ManualLogSource log, object data)
        {
        }
    }
}
#endif

namespace LiftoffLyrics
{
    internal static class Plugin
    {
        public const string PluginGuid = "com.freebuff.liftofflyrics";
    }
}
