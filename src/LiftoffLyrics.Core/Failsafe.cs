using System;
using System.Collections.Generic;
using System.Text;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// The 30 s failsafe clock. It starts when a song is detected, stops if one piece is
    /// drawn, and fires once per song when no piece has been drawn within the limit.
    /// </summary>
    public sealed class FailsafeTimer
    {
        public const double LimitSeconds = 30.0;

        private string _song = string.Empty;
        private double _since = -1.0;
        private bool _drew;
        private bool _fired;
        private bool _hasSong;

        public bool Fired
        {
            get { return _fired; }
        }

        public string Song
        {
            get { return _song; }
        }

        public double SecondsSongsWaiting(double now)
        {
            return _since < 0.0 ? 0.0 : Math.Max(0.0, now - _since);
        }

        /// <summary>
        /// Call once per Update. True means this frame is the first frame at or past 30 s
        /// for a song that has not drawn one piece.
        /// </summary>
        public bool Observe(double now, string songKey, bool hasSong, bool drewAny)
        {
            var key = songKey ?? string.Empty;
            if (!hasSong)
            {
                _hasSong = false;
                _since = -1.0;
                _drew = false;
                _song = string.Empty;
                return false;
            }

            if (!_hasSong || !string.Equals(key, _song, StringComparison.Ordinal))
            {
                _hasSong = true;
                _song = key;
                _since = now;
                _drew = drewAny;
                _fired = false;
                return false;
            }

            if (drewAny)
            {
                _drew = true;
            }

            if (_drew || _fired || _since < 0.0)
            {
                return false;
            }

            if (now - _since < LimitSeconds)
            {
                return false;
            }

            _fired = true;
            return true;
        }

        public void Reset()
        {
            _song = string.Empty;
            _since = -1.0;
            _drew = false;
            _fired = false;
            _hasSong = false;
        }
    }

    /// <summary>The five single reasons the 30 s on-screen line can give.</summary>
    public static class StallReasons
    {
        public const string NoLyricsFound = "no lyrics found";
        public const string MediaReaderOff = "media reader off";
        public const string DrawPathOff = "draw path off";
        public const string HookMissing = "hook missing";
        public const string ShaderOff = "shader off";

        /// <summary>
        /// Pick exactly one reason. The direct blockers come first: a switch that is off,
        /// then the shader, then the reader, then missing lyrics, then a missing hook.
        /// </summary>
        public static string Pick(StallFacts facts)
        {
            if (facts == null)
            {
                return DrawPathOff;
            }

            if (facts.DrawPathOff) return DrawPathOff;
            if (facts.ShaderOff) return ShaderOff;
            if (facts.MediaReaderOff) return MediaReaderOff;
            if (facts.NoLyricsFound) return NoLyricsFound;
            if (facts.HookMissing) return HookMissing;
            return DrawPathOff;
        }
    }

    /// <summary>
    /// Turns the runtime's plain yes/no facts into one of the five single reasons. Keeping
    /// this mapping here makes it testable with no Unity.
    /// </summary>
    public static class StallReasonRules
    {
        public static string Pick(bool wordsCut, bool styleOff, bool allModesOff,
            bool rigBroken, bool neonReady, bool selfTestSaysNoShader,
            bool mediaPartOff, bool mediaMissing, bool bothMediaRoutesOff,
            bool noLyrics, bool hooksUsable)
        {
            var facts = new StallFacts
            {
                DrawPathOff = wordsCut || styleOff || allModesOff,
                // A missing custom shader bundle still draws with built-in text, so only a
                // genuinely broken text path (with no ready neon fallback) is shader off.
                ShaderOff = (rigBroken && !neonReady) || (!neonReady && selfTestSaysNoShader),
                MediaReaderOff = mediaPartOff || mediaMissing || bothMediaRoutesOff,
                NoLyricsFound = noLyrics,
                HookMissing = !hooksUsable
            };
            return StallReasons.Pick(facts);
        }
    }

    /// <summary>What is known when the 30 s failsafe fires.</summary>
    public sealed class StallFacts
    {
        public bool NoLyricsFound;
        public bool MediaReaderOff;
        public bool DrawPathOff;
        public bool HookMissing;
        public bool ShaderOff;
    }

    /// <summary>Everything the one-page failsafe diagnosis needs.</summary>
    public sealed class FailsafeFacts
    {
        public string Version = string.Empty;
        public string When = string.Empty;
        public string Song = string.Empty;
        public string Trigger = string.Empty;

        /// <summary>selftest: drawn or selftest: failed: &lt;reason&gt;, written as its own exact line.</summary>
        public string SelfTest = string.Empty;

        /// <summary>One line per part: PASS or FAIL with what that part reported.</summary>
        public List<string> PartLines = new List<string>();

        /// <summary>One PASS or NOT FOUND line per hook target.</summary>
        public List<string> HookLines = new List<string>();

        /// <summary>Short facts: camera, media, style, words, cost, lyric file.</summary>
        public List<string> DetailLines = new List<string>();

        public List<string> LogLines = new List<string>();
    }

    /// <summary>Builds the compact diagnosis written at 30 s when no piece has been drawn.</summary>
    public static class FailsafeDiagnosis
    {
        public const int MaxLogLines = 10;
        public const int MaxDetailLines = 16;

        public static string Build(FailsafeFacts facts)
        {
            if (facts == null)
            {
                facts = new FailsafeFacts();
            }

            var text = new StringBuilder(4096);
            var version = string.IsNullOrEmpty(facts.Version) ? "version not read" : facts.Version;
            text.AppendLine("Liftoff Lyrics " + version + " - 30 s failsafe diagnosis");
            text.AppendLine("Written: " + OneLine(facts.When) + "; " + OneLine(facts.Trigger));
            text.AppendLine("Song: " + Or(OneLine(facts.Song), "none detected"));
            var selfTest = OneLine(facts.SelfTest);
            if (selfTest.Length > 0)
            {
                text.AppendLine(selfTest);
            }

            text.AppendLine();

            text.AppendLine("Parts:");
            if (facts.PartLines == null || facts.PartLines.Count == 0)
            {
                text.AppendLine("FAIL  Part list: no part reported");
            }
            else
            {
                for (var i = 0; i < facts.PartLines.Count; i++)
                {
                    text.AppendLine(OneLine(facts.PartLines[i]));
                }
            }

            text.AppendLine();
            text.AppendLine("Hooks:");
            if (facts.HookLines == null || facts.HookLines.Count == 0)
            {
                text.AppendLine("NOT FOUND  Hook list: no hook check was made");
            }
            else
            {
                for (var i = 0; i < facts.HookLines.Count; i++)
                {
                    text.AppendLine(OneLine(facts.HookLines[i]));
                }
            }

            if (facts.DetailLines != null && facts.DetailLines.Count > 0)
            {
                text.AppendLine();
                text.AppendLine("State:");
                var shownDetails = Math.Min(facts.DetailLines.Count, MaxDetailLines);
                for (var i = 0; i < shownDetails; i++)
                {
                    text.AppendLine(OneLine(facts.DetailLines[i]));
                }
            }

            if (facts.LogLines != null && facts.LogLines.Count > 0)
            {
                text.AppendLine();
                text.AppendLine("Last log lines:");
                var shownLogs = Math.Min(facts.LogLines.Count, MaxLogLines);
                var first = facts.LogLines.Count - shownLogs;
                for (var i = first; i < facts.LogLines.Count; i++)
                {
                    text.AppendLine(OneLine(facts.LogLines[i]));
                }
            }

            return text.ToString();
        }

        private static string OneLine(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }

            return value.Replace('\r', ' ').Replace('\n', ' ').Trim();
        }

        private static string Or(string value, string fallback)
        {
            return string.IsNullOrEmpty(value) ? fallback : value;
        }
    }
}
