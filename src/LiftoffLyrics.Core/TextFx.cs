using System;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// The three optional colour effects on painted letters. They are all off by default;
    /// a blank structure is the old flat colour.
    /// </summary>
    public struct TextFxSettings
    {
        public bool TopDown;
        public bool LetterOffset;
        public bool ColourCycle;

        public bool Any
        {
            get { return TopDown || LetterOffset || ColourCycle; }
        }
    }

    /// <summary>
    /// Colour maths for the letters, with no Unity types, so the same numbers can be checked
    /// offline. The hue step and the cycle speed come from the flowing colour in Lyrical's
    /// shader: a hue turn is 0.08 of the clock per unit of speed, as at lyrics.hlsl:162.
    /// </summary>
    public static class TextFx
    {
        /// <summary>
        /// One slow turn of the colour wheel at speed 1: the reference's flow factor is 0.08 of
        /// a turn a second (lyrics.hlsl:162). Its presets can set a higher speed; this mod keeps
        /// the slow factor, so the default look does not race.
        /// </summary>
        public const double CycleSeconds = 12.5;

        /// <summary>Hue change from one letter to the next, as a share of the wheel.</summary>
        public const double LetterHueStep = 0.06;

        /// <summary>Letters of hue between one painted line and the next, so phrases differ.</summary>
        public const int LinePhaseLetters = 3;

        /// <summary>Brightness at the top and bottom of a letter for the top-down gradient.</summary>
        public const double TopGain = 1.30;
        public const double BottomGain = 0.62;

        public static Rgb At(Rgb baseColour, double vertical, int letter, double seconds,
            TextFxSettings settings)
        {
            if (!settings.Any)
            {
                return Rgb.Clamp(baseColour);
            }

            var colour = Rgb.Clamp(baseColour);
            var hue = 0.0;
            if (settings.LetterOffset)
            {
                hue += Math.Max(0, letter) * LetterHueStep;
            }

            if (settings.ColourCycle)
            {
                hue += seconds / CycleSeconds;
            }

            if (hue != 0.0)
            {
                colour = ShiftHue(colour, hue);
            }

            if (settings.TopDown)
            {
                var at = vertical < 0.0 ? 0.0 : (vertical > 1.0 ? 1.0 : vertical);
                var gain = BottomGain + (TopGain - BottomGain) * at;
                colour = new Rgb(colour.R * gain, colour.G * gain, colour.B * gain);
            }

            return Rgb.Clamp(colour);
        }

        /// <summary>Turn a colour round the hue wheel. One whole turn gives the same colour back.</summary>
        public static Rgb ShiftHue(Rgb colour, double turns)
        {
            double hue;
            double saturation;
            double value;
            ToHsv(colour, out hue, out saturation, out value);
            hue = Wrap(hue + turns);
            return FromHsv(hue, saturation, value);
        }

        public static void ToHsv(Rgb colour, out double hue, out double saturation, out double value)
        {
            var max = Math.Max(colour.R, Math.Max(colour.G, colour.B));
            var min = Math.Min(colour.R, Math.Min(colour.G, colour.B));
            var delta = max - min;
            hue = 0.0;
            if (delta > 1e-9)
            {
                if (max == colour.R)
                {
                    hue = ((colour.G - colour.B) / delta) % 6.0;
                }
                else if (max == colour.G)
                {
                    hue = (colour.B - colour.R) / delta + 2.0;
                }
                else
                {
                    hue = (colour.R - colour.G) / delta + 4.0;
                }

                hue /= 6.0;
            }

            hue = Wrap(hue);
            saturation = max <= 1e-9 ? 0.0 : delta / max;
            value = max;
        }

        public static Rgb FromHsv(double hue, double saturation, double value)
        {
            hue = Wrap(hue);
            saturation = Clamp01(saturation);
            value = Clamp01(value);
            var sector = hue * 6.0;
            var whole = (int)Math.Floor(sector);
            var f = sector - whole;
            var p = value * (1.0 - saturation);
            var q = value * (1.0 - saturation * f);
            var t = value * (1.0 - saturation * (1.0 - f));
            switch (whole % 6)
            {
                case 0:
                    return new Rgb(value, t, p);
                case 1:
                    return new Rgb(q, value, p);
                case 2:
                    return new Rgb(p, value, t);
                case 3:
                    return new Rgb(p, q, value);
                case 4:
                    return new Rgb(t, p, value);
                default:
                    return new Rgb(value, p, q);
            }
        }

        private static double Wrap(double value)
        {
            value -= Math.Floor(value);
            return value < 0.0 ? value + 1.0 : value;
        }

        private static double Clamp01(double value)
        {
            return value < 0.0 ? 0.0 : (value > 1.0 ? 1.0 : value);
        }
    }

    /// <summary>
    /// The glow numbers taken from Lyrical: its Basic Paint screen preset (screen.lua:66)
    /// uses glow_size 10, glow_strength 3 and glow_falloff 10. The shader turns them into
    /// reach, power and gain (wshader.lua:516-518). They are fed to a TextMeshPro glow material
    /// when that material has the glow properties; otherwise the ring halo stays.
    /// </summary>
    public static class TextGlowPlan
    {
        public const double Size = 10.0;
        public const double Strength = 3.0;
        public const double Falloff = 10.0;

        public static double Reach
        {
            get { return HaloReference.OuterWidthAt(Size); }
        }

        public static double Power
        {
            get { return HaloReference.Power(Falloff); }
        }

        /// <summary>The glow alpha for the material: the reference's 14-step gain, at strength 3.</summary>
        public static double Alpha
        {
            get { return Math.Min(1.0, HaloReference.Gain(Strength) * HaloReference.GainSteps); }
        }

        public static string Describe()
        {
            return "reach " + Reach.ToString("0.00") + ", power " + Power.ToString("0.00") +
                   ", alpha " + Alpha.ToString("0.00");
        }
    }
}
