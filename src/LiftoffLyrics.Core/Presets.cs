using System;
using System.Collections.Generic;

namespace LiftoffLyrics.Core
{
    /// <summary>The three sizes, cycled with one key. No config file needed.</summary>
    public enum PresetKind
    {
        Small,
        Medium,
        Large
    }

    /// <summary>Everything one preset sets, plus the numbers needed to check it.</summary>
    public struct PresetValues
    {
        public PresetKind Kind;
        public string Name;

        public double WordHeight;
        public double MinDistance;
        public double MaxDistance;
        public double MaxBlockWidth;
        public int MaxSurfaces;

        public double GateWordHeight;
        public double GateColumnWidth;
        public double GateGapWidth;
        public int GateRows;
        public double GateFirstDistance;
        public double GateSpacing;

        /// <summary>How far ahead of the drone a new line of words is aimed, in metres.</summary>
        public double LineAhead;

        /// <summary>The least a new line goes past the last one, in metres.</summary>
        public double LineGap;

        public double RowHeight
        {
            get { return WordHeight * 1.15; }
        }

        public double GateRowHeight
        {
            get { return GateWordHeight * 1.15; }
        }

        /// <summary>Full gate width: hole in the middle plus two word columns.</summary>
        public double GatePanelWidth
        {
            get { return GateGapWidth + 2.0 * GateColumnWidth; }
        }

        /// <summary>One short line for the log and the on-screen hint.</summary>
        public string Describe()
        {
            return Name + ": words " + WordHeight.ToString("0.00") + " m, surfaces " + MinDistance.ToString("0.0") +
                   "-" + MaxDistance.ToString("0.0") + " m, " + MaxSurfaces + " at once, gates " +
                   GateWordHeight.ToString("0.00") + " m at " + GateFirstDistance.ToString("0.0") + " m, lines " +
                   LineAhead.ToString("0.0") + " m ahead (" + Presets.LineSeconds(this).ToString("0.00") +
                   " s at " + Presets.RhythmSpeed.ToString("0") + " m/s)";
        }
    }

    /// <summary>
    /// Small, Medium and Large. Each one sets the word size, how near and far the words
    /// search, how many surfaces may carry words, and the gate size and spacing that goes
    /// with that size. Medium is the shipped default.
    /// </summary>
    public static class Presets
    {
        private const double HorizontalFov = 90.0;
        private const int ScreenHeight = 1080;

        private static readonly PresetValues[] Table =
        {
            new PresetValues
            {
                Kind = PresetKind.Small,
                Name = "Small",
                WordHeight = 0.20,
                MinDistance = 1.0,
                MaxDistance = 80.0,
                MaxBlockWidth = 2.2,
                MaxSurfaces = 12,
                GateWordHeight = 0.35,
                GateColumnWidth = 3.0,
                GateGapWidth = 2.0,
                GateRows = 2,
                GateFirstDistance = 8.0,
                GateSpacing = 11.0,
                LineAhead = 4.5,
                LineGap = 3.0
            },
            new PresetValues
            {
                Kind = PresetKind.Medium,
                Name = "Medium",
                WordHeight = 0.35,
                MinDistance = 1.0,
                MaxDistance = 200.0,
                MaxBlockWidth = 2.8,
                MaxSurfaces = 14,
                GateWordHeight = 0.55,
                GateColumnWidth = 3.6,
                GateGapWidth = 2.2,
                GateRows = 2,
                GateFirstDistance = 9.0,
                GateSpacing = 13.0,
                LineAhead = 6.0,
                LineGap = 4.0
            },
            new PresetValues
            {
                Kind = PresetKind.Large,
                Name = "Large",
                WordHeight = 0.60,
                MinDistance = 1.0,
                MaxDistance = 300.0,
                MaxBlockWidth = 3.6,
                MaxSurfaces = 14,
                GateWordHeight = 0.75,
                GateColumnWidth = 4.4,
                GateGapWidth = 2.6,
                GateRows = 2,
                GateFirstDistance = 12.0,
                GateSpacing = 17.0,
                LineAhead = 8.0,
                LineGap = 5.5
            }
        };

        public static IList<PresetValues> All
        {
            get { return Table; }
        }

        public static PresetValues Get(PresetKind kind)
        {
            return Table[(int)kind];
        }

        public static PresetValues Default
        {
            get { return Table[(int)PresetKind.Medium]; }
        }

        /// <summary>Small -> Medium -> Large -> Small.</summary>
        public static PresetKind Next(PresetKind kind)
        {
            var index = ((int)kind + 1) % Table.Length;
            return (PresetKind)index;
        }

        public static bool TryParse(string name, out PresetKind kind)
        {
            kind = PresetKind.Medium;
            if (string.IsNullOrEmpty(name))
            {
                return false;
            }

            var text = name.Trim();
            for (var i = 0; i < Table.Length; i++)
            {
                if (string.Equals(Table[i].Name, text, StringComparison.OrdinalIgnoreCase))
                {
                    kind = Table[i].Kind;
                    return true;
                }
            }

            return false;
        }

        /// <summary>Angle of the clear hole in a gate, from the first gate distance.</summary>
        public static double HoleDegrees(PresetValues preset)
        {
            var half = Math.Max(0.1, preset.GateGapWidth * 0.5);
            var distance = Math.Max(1.0, preset.GateFirstDistance);
            return 2.0 * Math.Atan(half / distance) * 180.0 / Math.PI;
        }

        /// <summary>Height of one gate word on a 1080 line screen at the first gate.</summary>
        public static double GateWordPixels(PresetValues preset)
        {
            var tanHalfH = Math.Tan(HorizontalFov * 0.5 * Math.PI / 180.0);
            var tanHalfV = tanHalfH * (ScreenHeight / 1920.0);
            var distance = Math.Max(1.0, preset.GateFirstDistance);
            return preset.GateWordHeight / distance / tanHalfV * ScreenHeight * 0.5;
        }

        /// <summary>
        /// Height of one wall letter on a 1080 line screen at a given distance. The letter height
        /// follows the distance curve, so this stays about the same at any distance.
        /// </summary>
        public static double WordPixels(PresetValues preset, double distance)
        {
            var tanHalfH = Math.Tan(HorizontalFov * 0.5 * Math.PI / 180.0);
            var tanHalfV = tanHalfH * (ScreenHeight / 1920.0);
            return LetterHeight.At(distance, preset.WordHeight) / Math.Max(0.5, distance) /
                   tanHalfV * ScreenHeight * 0.5;
        }

        /// <summary>
        /// Seconds between two gates at a given speed, so the words can be read in time.
        /// </summary>
        public static double GateSeconds(PresetValues preset, double metresPerSecond)
        {
            return Math.Max(0.01, preset.GateSpacing) / Math.Max(1.0, metresPerSecond);
        }

        /// <summary>Nominal flying speed used when the reading rhythm is turned into seconds.</summary>
        public const double RhythmSpeed = 15.0;

        /// <summary>Seconds between two lines of words at the nominal speed.</summary>
        public static double LineSeconds(PresetValues preset)
        {
            return Math.Max(0.01, preset.LineAhead) / RhythmSpeed;
        }

        /// <summary>Seconds between two gates at the nominal speed.</summary>
        public static double GateSecondsAtRhythm(PresetValues preset)
        {
            return GateSeconds(preset, RhythmSpeed);
        }
    }
}
