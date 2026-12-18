using System;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// How the words that are already up change as the song reaches them: the sung part is
    /// lit and the part still to come is dim. The reference mod does this word by word.
    /// The numbers here are shared by the plugin, the preview and the tests.
    /// </summary>
    public static class WordHighlight
    {
        /// <summary>Time for one word to go from dim to lit, in seconds.</summary>
        public const double AttackSeconds = 0.08;

        /// <summary>
        /// Time between two letters of the write-on and the highlight, in seconds. The
        /// reference writes letter by letter; the user asked for this step to stay at 0.12 s.
        /// </summary>
        public const double LetterSeconds = 0.12;

        /// <summary>Largest dim setting. Above this the unsung words get too faint to read.</summary>
        public const double MaxDim = 0.75;

        /// <summary>Lowest painted brightness. No setting may take the paint below this.</summary>
        public const float MinPainted = 0.25f;

        public static double ClampDim(double dim)
        {
            if (dim < 0.0)
            {
                return 0.0;
            }

            return dim > MaxDim ? MaxDim : dim;
        }

        /// <summary>0 at the word's start, 1 after the attack. Smooth at both ends.</summary>
        public static float Weight(double secondsSinceStart)
        {
            if (secondsSinceStart <= 0.0)
            {
                return 0f;
            }

            var t = secondsSinceStart / AttackSeconds;
            if (t >= 1.0)
            {
                return 1f;
            }

            // Smoothstep, so the word does not switch on with a hard edge.
            return (float)(t * t * (3.0 - 2.0 * t));
        }

        /// <summary>Alpha of painted words: the unsung part is thinner paint, never invisible.</summary>
        public static float PaintedAlpha(float weight, double dim)
        {
            var value = 1.0 - ClampDim(dim) * (1.0 - weight);
            return value < MinPainted ? MinPainted : (float)value;
        }

        /// <summary>Glass brightness of a sign with no sung words yet. Lit words add a second layer.</summary>
        public static float NeonBaseCore(double dim)
        {
            return (float)(1.0 - 0.55 * ClampDim(dim));
        }

        /// <summary>Halo brightness of the dim base. The lighter of the two dims, so it still glows.</summary>
        public static float NeonBaseHalo(double dim)
        {
            return (float)(1.0 - ClampDim(dim));
        }

        /// <summary>Dot brightness of the dim LED board. The extra dots arrive with the song.</summary>
        public static float LedBase(double dim)
        {
            return (float)(1.0 - 0.70 * ClampDim(dim));
        }

        /// <summary>Alpha of the bright overlay for one word. 0 = not sung, 1 = fully lit.</summary>
        public static float Overlay(float weight)
        {
            return weight < 0f ? 0f : (weight > 1f ? 1f : weight);
        }
    }

    /// <summary>One of the three quality presets. It sets the cost, not the look of one line.</summary>
    public enum QualityKind
    {
        Low,
        Normal,
        High
    }

    /// <summary>Everything one quality preset sets: pieces, glow layers, halo and write speed.</summary>
    public struct QualityValues
    {
        public QualityKind Kind;
        public string Name;
        public int MaxPieces;
        public int GlowLayers;
        public double HaloStrength;
        public double WriteSeconds;

        public string Describe()
        {
            return Name + ": " + MaxPieces + " piece(s), " + GlowLayers + " glow layer(s), halo " +
                   HaloStrength.ToString("0.00") + ", " + WriteSeconds.ToString("0.00") + " s write";
        }

        /// <summary>One short line for the corner panel.</summary>
        public string PanelLine()
        {
            return Name + " - " + MaxPieces + " pieces, " + GlowLayers + " glow, " +
                   WriteSeconds.ToString("0.00") + " s write";
        }
    }

    /// <summary>
    /// Low, Normal and High. Each one sets the cost together, so nothing is half changed:
    /// how many pieces may be up, how many glow layers a sign draws, how strong the halo is
    /// and how fast a cue is written.
    /// </summary>
    public static class QualityPresets
    {
        private static readonly QualityValues[] Table =
        {
            new QualityValues
            {
                Kind = QualityKind.Low,
                Name = "Low",
                MaxPieces = 8,
                GlowLayers = GlowStack.LowLayers,
                HaloStrength = 0.70,
                WriteSeconds = 0.20
            },
            new QualityValues
            {
                Kind = QualityKind.Normal,
                Name = "Normal",
                MaxPieces = 14,
                GlowLayers = GlowStack.NormalLayers,
                HaloStrength = 1.00,
                WriteSeconds = 0.12
            },
            new QualityValues
            {
                Kind = QualityKind.High,
                Name = "High",
                MaxPieces = 20,
                GlowLayers = GlowStack.HighLayers,
                HaloStrength = 1.30,
                WriteSeconds = 0.08
            }
        };

        public static QualityValues Get(QualityKind kind)
        {
            return Table[(int)kind];
        }

        public static QualityValues Default
        {
            get { return Table[(int)QualityKind.Normal]; }
        }

        public static string AllNames
        {
            get { return "Low, Normal or High"; }
        }

        public static bool TryParse(string name, out QualityValues quality)
        {
            quality = Default;
            if (string.IsNullOrEmpty(name))
            {
                return false;
            }

            var text = name.Trim();
            for (var i = 0; i < Table.Length; i++)
            {
                if (string.Equals(Table[i].Name, text, StringComparison.OrdinalIgnoreCase))
                {
                    quality = Table[i];
                    return true;
                }
            }

            return false;
        }
    }
}
