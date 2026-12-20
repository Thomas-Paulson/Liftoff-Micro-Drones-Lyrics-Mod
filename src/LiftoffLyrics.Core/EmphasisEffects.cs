using System;
using System.Collections.Generic;
using System.Text;

namespace LiftoffLyrics.Core
{
    /// <summary>Named emphasis effects. Accent and Strong keep the old rule-based look.</summary>
    public enum EmphasisFx
    {
        None = 0,
        Accent = 1,
        Strong = 2,
        Glow = 3,
        Dim = 4,
        Colour = 5,
        Pulse = 6,
        Flicker = 7,
        BrightTube = 8,
        Outline = 9,
        SizeSwell = 10
    }

    /// <summary>One valid emphasis entry beside a lyric file.</summary>
    public sealed class EmphasisEntry
    {
        public int Line;
        public int Word;
        public double Time;
        public string Text = string.Empty;
        public string Effect = string.Empty;
        public EmphasisFx Fx;
        public string Reason = string.Empty;
        public int Hue;
    }

    /// <summary>The names written in the .emph files and the AI request.</summary>
    public static class EmphasisEffects
    {
        public static readonly string[] Names =
        {
            "accent", "strong", "glow", "dim", "colour", "pulse", "flicker",
            "bright_tube", "outline", "size_swell"
        };

        public static string Name(EmphasisFx fx)
        {
            switch (fx)
            {
                case EmphasisFx.Accent: return "accent";
                case EmphasisFx.Strong: return "strong";
                case EmphasisFx.Glow: return "glow";
                case EmphasisFx.Dim: return "dim";
                case EmphasisFx.Colour: return "colour";
                case EmphasisFx.Pulse: return "pulse";
                case EmphasisFx.Flicker: return "flicker";
                case EmphasisFx.BrightTube: return "bright_tube";
                case EmphasisFx.Outline: return "outline";
                case EmphasisFx.SizeSwell: return "size_swell";
                default: return "none";
            }
        }

        public static bool TryParse(string text, out EmphasisFx fx)
        {
            fx = EmphasisFx.None;
            var clean = text ?? string.Empty;
            for (var i = 0; i < Names.Length; i++)
            {
                if (string.Equals(Names[i], clean, StringComparison.Ordinal))
                {
                    fx = (EmphasisFx)(i + 1);
                    return true;
                }
            }

            return false;
        }

        private static readonly HashSet<string> Glue = new HashSet<string>(StringComparer.Ordinal)
        {
            "the", "a", "an", "and", "or", "of", "to", "in", "on", "at", "for", "with",
            "is", "are", "was", "were", "be", "been", "it", "its", "that", "this", "as",
            "by", "from", "my", "your", "our", "their", "we", "they", "he", "she", "me",
            "us", "them", "do", "does", "did"
        };

        /// <summary>True for a short glue word the AI prompt asks to leave unmarked.</summary>
        public static bool IsGlueWord(string word)
        {
            var norm = NormalizeWord(word);
            return norm.Length > 0 && Glue.Contains(norm);
        }

        private static string NormalizeWord(string word)
        {
            var sb = new StringBuilder();
            var text = (word ?? string.Empty).ToLowerInvariant();
            for (var i = 0; i < text.Length; i++)
            {
                var c = text[i];
                if ((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || ((c >= '0' && c <= '9') && false))
                {
                    sb.Append(c);
                }
            }

            return sb.ToString();
        }

        /// <summary>
        /// At most about 5% of the song's words, minimum one for a short song. This follows
        /// the same cap as the loaded-file check, so a mark accepted for the app is never
        /// rejected when the .emph.json loads in the mod.
        /// </summary>
        public static int SongCapFor(int totalWords)
        {
            if (totalWords <= 0)
            {
                return 0;
            }

            var cap = (int)Math.Floor(totalWords * 0.05);
            if (cap < 1)
            {
                cap = 1;
            }

            return Math.Min(totalWords, cap);
        }
    }
}
