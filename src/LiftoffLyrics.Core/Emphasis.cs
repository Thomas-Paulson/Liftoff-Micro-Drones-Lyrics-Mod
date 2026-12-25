using System;
using System.Collections.Generic;

namespace LiftoffLyrics.Core
{
    /// <summary>How strongly a word is shown. Normal words take no part in the emphasis look.</summary>
    public enum EmphasisTier
    {
        None = 0,
        Accent = 1,
        Strong = 2
    }

    /// <summary>The real evidence that gave a word its emphasis.</summary>
    public enum EmphasisKind
    {
        None = 0,
        LongHold,
        Pause,
        Exclamation,
        Caps,
        RepeatedHook,
        RepeatedLine
    }

    /// <summary>What one word earned. Every value comes from song data, never from audio.</summary>
    public struct EmphasisMark
    {
        public EmphasisTier Tier;
        public EmphasisKind Kind;
        public EmphasisFx Fx;
        public int Hue;
        public string Reason;
        public int Score;

        /// <summary>True for a long hold or a pause before the word.</summary>
        public bool HasTimingSignal;

        /// <summary>
        /// True for a long hold, a pause, shouted punctuation or an ALL CAPS shout: proof
        /// that allows Strong. Repeated hooks and lines never set this.
        /// </summary>
        public bool HasStrongSignal;

        /// <summary>Length of a long hold in seconds, for the hold swell. 0 for other kinds.</summary>
        public double HoldSeconds;

        public bool IsEmphasised
        {
            get { return Tier != EmphasisTier.None; }
        }

        public bool IsStrong
        {
            get { return Tier == EmphasisTier.Strong; }
        }

        public string EffectName
        {
            get
            {
                if (Fx != EmphasisFx.None)
                {
                    return EmphasisEffects.Name(Fx);
                }

                return Tier == EmphasisTier.Strong ? "strong" :
                    (Tier == EmphasisTier.Accent ? "accent" : "none");
            }
        }

        public string ColourHex
        {
            get
            {
                if (Fx == EmphasisFx.Accent || Fx == EmphasisFx.Strong)
                {
                    return PaletteCheck.EmphasisGold;
                }

                if (Fx == EmphasisFx.Colour)
                {
                    return EmphasisEffect.HueHex(Hue);
                }

                if (Fx != EmphasisFx.None)
                {
                    return string.Empty;
                }

                return EmphasisEffect.ColourHex(Kind, Tier);
            }
        }

        /// <summary>Letter height multiplier chosen before placement. 1 for normal and Accent words.</summary>
        public double HeightScale
        {
            get
            {
                if (Fx == EmphasisFx.SizeSwell)
                {
                    return EmphasisEffect.SizeSwellScale;
                }

                if (Fx == EmphasisFx.Strong)
                {
                    return EmphasisEffect.FileStrongScale;
                }

                if (Fx != EmphasisFx.None)
                {
                    return 1.0;
                }

                return EmphasisEffect.HeightScale(Kind, Tier);
            }
        }

        public double GasWhiteMix
        {
            get
            {
                if (Fx == EmphasisFx.Strong)
                {
                    return EmphasisEffect.FileStrongGasWhiteMix;
                }

                if (Fx == EmphasisFx.BrightTube)
                {
                    return EmphasisEffect.BrightTubeGasWhiteMix;
                }

                if (Fx != EmphasisFx.None)
                {
                    return 0.0;
                }

                return EmphasisEffect.GasWhiteMix(Kind, Tier);
            }
        }

        /// <summary>
        /// Persistent halo and bloom boost, 0..1. Every emphasised word gets a clear halo
        /// so it stands apart from normal words; each named effect adds its own share.
        /// </summary>
        public double BloomGain
        {
            get
            {
                if (!IsEmphasised)
                {
                    return 0.0;
                }

                if (Fx != EmphasisFx.None)
                {
                    var share = EmphasisEffect.FxBloom(Fx);
                    if (share > 0.0)
                    {
                        return share;
                    }
                }

                return EmphasisEffect.MarkBloom;
            }
        }
    }

    /// <summary>The emphasis result of one song, indexed by line and word in line.</summary>
    public sealed class EmphasisPlan
    {
        public static readonly EmphasisPlan Empty = new EmphasisPlan();

        public EmphasisMark[][] Lines = new EmphasisMark[0][];
        public int EmphasisedWords;
        public int SongCap;
        public bool CapsSignalOn = true;
        public string Source = "rules";

        public EmphasisMark At(int line, int word)
        {
            if (line < 0 || line >= Lines.Length || Lines[line] == null)
            {
                return default(EmphasisMark);
            }

            var row = Lines[line];
            return word >= 0 && word < row.Length ? row[word] : default(EmphasisMark);
        }

        public int CountInLine(int line)
        {
            if (line < 0 || line >= Lines.Length || Lines[line] == null)
            {
                return 0;
            }

            var count = 0;
            var row = Lines[line];
            for (var i = 0; i < row.Length; i++)
            {
                if (row[i].IsEmphasised)
                {
                    count++;
                }
            }

            return count;
        }
    }

    /// <summary>
    /// Scores each word from real evidence only: exact word timing, punctuation, capitals and
    /// repeated lines or hooks. It never invents loudness, beat or section data.
    /// </summary>
    public static class Emphasis
    {
        public const int ThresholdScore = 3;
        public const int StrongScore = 5;

        public const int LongHoldScore = 3;
        public const int PauseScore = 2;
        public const int ExclamationScore = 2;
        public const int DoubleExclamationScore = 1;
        public const int CapsScore = 2;
        public const int RepeatedHookScore = 2;
        public const int RepeatedLineScore = 1;
        public const int EdgeWordScore = 1;

        /// <summary>A normal word lasts about 0.37 s; a held word must last at least 2.0 s.</summary>
        public const double HoldMinSeconds = 2.0;

        /// <summary>And it must be at least 1.8 times its own normal length.</summary>
        public const double HoldRatio = 1.8;

        public const double PauseSeconds = 0.5;
        public const double LineStartPauseSeconds = 0.8;
        public const double CapsDisableShare = 0.60;
        public const int HookMinLines = 3;
        public const double SongCapShare = 0.05;
        public const int SongCapMinWords = 20;
        public const int TinySongMinLines = 2;
        public const int TinySongMinWords = 8;

        /// <summary>Lines after a Strong word that are capped at Accent.</summary>
        public const int StrongSpacingLines = 2;

        /// <summary>
        /// Tallest Strong word in one line (1 when none is Strong). A line spot and fit box
        /// must be measured with this scale so a later Strong word fits its own taller letters.
        /// </summary>
        public static double LineHeightScale(EmphasisPlan plan, int line)
        {
            if (plan == null || line < 0 || line >= plan.Lines.Length || plan.Lines[line] == null)
            {
                return 1.0;
            }

            var scale = 1.0;
            var row = plan.Lines[line];
            for (var i = 0; i < row.Length; i++)
            {
                if (row[i].IsStrong && row[i].HeightScale > scale)
                {
                    scale = row[i].HeightScale;
                }
            }

            return scale;
        }

        /// <summary>Return the cached plan for a track, or analyse it once and cache it.</summary>
        public static EmphasisPlan For(LyricTrack track)
        {
            if (track == null)
            {
                return EmphasisPlan.Empty;
            }

            if (track.Emphasis == null)
            {
                track.Emphasis = Analyse(track);
            }

            return track.Emphasis;
        }

        /// <summary>Score every word, apply the calm rules and return the result.</summary>
        public static EmphasisPlan Analyse(LyricTrack track)
        {
            var plan = new EmphasisPlan();
            if (track == null || track.Lines.Count == 0)
            {
                return plan;
            }

            var lines = track.Lines;
            var planRows = new EmphasisMark[lines.Count][];
            var totalWords = 0;
            for (var l = 0; l < lines.Count; l++)
            {
                var count = lines[l].Words != null ? lines[l].Words.Length : 0;
                planRows[l] = new EmphasisMark[count];
                totalWords += count;
            }

            plan.Lines = planRows;
            plan.CapsSignalOn = true;
            if (lines.Count < TinySongMinLines || totalWords < TinySongMinWords)
            {
                plan.SongCap = 0;
                return plan;
            }

            plan.SongCap = SongCapFor(totalWords);

            // Repeated line text, the same normal form as ChorusPhrases (lowercase letters and digits).
            var lineCounts = new Dictionary<string, int>(StringComparer.Ordinal);
            var lineNorms = new string[lines.Count];
            for (var l = 0; l < lines.Count; l++)
            {
                var norm = LineNorm(lines[l]);
                lineNorms[l] = norm;
                if (norm.Length == 0)
                {
                    continue;
                }

                int seen;
                lineCounts.TryGetValue(norm, out seen);
                lineCounts[norm] = seen + 1;
            }

            // Every song in capitals loses the capitals signal as a whole.
            var letterWords = 0;
            var capsWords = 0;
            var textLines = new int[lines.Count];
            for (var l = 0; l < lines.Count; l++)
            {
                var words = lines[l].Words ?? WordSplitter.Empty;
                textLines[l] = words.Length;
                for (var w = 0; w < words.Length; w++)
                {
                    if (!HasLetter(words[w]))
                    {
                        continue;
                    }

                    letterWords++;
                    if (IsAllCapsWord(words[w]))
                    {
                        capsWords++;
                    }
                }
            }

            var capsOn = letterWords == 0 || (double)capsWords / letterWords < CapsDisableShare;
            plan.CapsSignalOn = capsOn;

            // The normalised word must appear in this many different lines to be a hook word.
            var wordLines = new Dictionary<string, HashSet<int>>(StringComparer.Ordinal);
            for (var l = 0; l < lines.Count; l++)
            {
                var words = lines[l].Words ?? WordSplitter.Empty;
                for (var w = 0; w < words.Length; w++)
                {
                    var norm = ChorusPhrases.Normalize(words[w]);
                    if (norm.Length == 0)
                    {
                        continue;
                    }

                    HashSet<int> where;
                    if (!wordLines.TryGetValue(norm, out where))
                    {
                        where = new HashSet<int>();
                        wordLines[norm] = where;
                    }

                    where.Add(l);
                }
            }

            var timingAllowed = track.HasTimings;
            var pace = timingAllowed ? CueTiming.Pace(lines) : CueTiming.DefaultPace;
            var scored = new int[lines.Count][];
            var timingSignals = new bool[lines.Count][];
            var strongSignals = new bool[lines.Count][];
            var kinds = new EmphasisKind[lines.Count][];

            for (var l = 0; l < lines.Count; l++)
            {
                var line = lines[l];
                var words = line.Words ?? WordSplitter.Empty;
                var n = words.Length;
                scored[l] = new int[n];
                timingSignals[l] = new bool[n];
                strongSignals[l] = new bool[n];
                kinds[l] = new EmphasisKind[n];
                var lineRepeats = lineNorms[l].Length > 0 && CountOf(lineCounts, lineNorms[l]) >= 2;

                for (var w = 0; w < n; w++)
                {
                    var word = words[w] ?? string.Empty;
                    var score = 0;
                    var kind = EmphasisKind.None;
                    var hasTiming = false;
                    var hasStrong = false;
                    var holdSeconds = 0.0;
                    var norm = ChorusPhrases.Normalize(word);
                    var normalSeconds = CueTiming.Weight(word) * pace;

                    // 1. Long hold: the word's own life is at least 2.0 s and 1.8x its normal length.
                    // The last word of a line has no exact end, so it never gets a hold.
                    if (timingAllowed && n > 1 && w + 1 < n && line.IsWordTimeExact(w) &&
                        line.IsWordTimeExact(w + 1))
                    {
                        var start = line.WordTimes[w];
                        var end = line.WordTimes[w + 1];
                        var life = end - start;
                        if (life > 0.0 && life >= HoldMinSeconds &&
                            life >= normalSeconds * HoldRatio)
                        {
                            score += LongHoldScore;
                            hasTiming = true;
                            hasStrong = true;
                            holdSeconds = life;
                            kind = EmphasisKind.LongHold;
                        }
                    }

                    // 2. Pause before the word: after the previous word's normal end, or 0.8 s
                    // after the previous line's last word at the start of a line.
                    if (timingAllowed && line.IsWordTimeExact(w))
                    {
                        var pause = false;
                        if (w > 0 && line.IsWordTimeExact(w - 1))
                        {
                            var previousEnd = line.WordTimes[w - 1] +
                                              CueTiming.Weight(words[w - 1]) * pace;
                            pause = line.WordTimes[w] - previousEnd >= PauseSeconds;
                        }
                        else if (w == 0 && l > 0)
                        {
                            var previousLine = lines[l - 1];
                            var previousWords = previousLine.Words ?? WordSplitter.Empty;
                            var last = previousWords.Length - 1;
                            if (last >= 0 && previousLine.IsWordTimeExact(last))
                            {
                                var previousEnd = previousLine.WordTimes[last] +
                                                  CueTiming.Weight(previousWords[last]) * pace;
                                pause = line.WordTimes[0] - previousEnd >= LineStartPauseSeconds;
                            }
                        }

                        if (pause)
                        {
                            score += PauseScore;
                            hasTiming = true;
                            hasStrong = true;
                            if (kind == EmphasisKind.None)
                            {
                                kind = EmphasisKind.Pause;
                            }
                        }
                    }

                    // 3. Punctuation on the stored word: a shouted word is a Strong signal.
                    if (HasExclamation(word))
                    {
                        score += ExclamationScore;
                        if (HasDoubleExclamation(word))
                        {
                            score += DoubleExclamationScore;
                        }

                        hasStrong = true;
                        if (kind == EmphasisKind.None)
                        {
                            kind = EmphasisKind.Exclamation;
                        }
                    }

                    // 4. ALL CAPS, with at least two letters, only when the song is not mostly caps.
                    // A shouted ALL CAPS word is also a Strong signal.
                    if (capsOn && IsAllCapsWord(word))
                    {
                        score += CapsScore;
                        hasStrong = true;
                        if (kind == EmphasisKind.None)
                        {
                            kind = EmphasisKind.Caps;
                        }
                    }

                    // 5. Repeated hook: the word is in 3 or more lines and this line repeats.
                    // Repeated lines, phrases and hooks are Accent only; they never give Strong.
                    if (lineRepeats && norm.Length > 0)
                    {
                        HashSet<int> where;
                        if (wordLines.TryGetValue(norm, out where) && where.Count >= HookMinLines)
                        {
                            score += RepeatedHookScore;
                            if (kind == EmphasisKind.None)
                            {
                                kind = EmphasisKind.RepeatedHook;
                            }
                        }
                    }

                    // 6. First and last word of a line. A one-word line is both at once,
                    // so it takes the edge point once, not twice.
                    if (w == 0)
                    {
                        score += EdgeWordScore;
                    }

                    if (w == n - 1 && n > 1)
                    {
                        score += EdgeWordScore;
                    }

                    scored[l][w] = score;
                    timingSignals[l][w] = hasTiming;
                    strongSignals[l][w] = hasStrong;
                    kinds[l][w] = kind;
                    if (holdSeconds > 0.0)
                    {
                        // Keep the hold length next to the flags; written into the mark below.
                        strongSignals[l][w] = true;
                    }
                }

                // 7. Repeated line: +1 to the line's best word only.
                if (lineRepeats && n > 0)
                {
                    var best = BestWord(scored[l], timingSignals[l]);
                    if (best >= 0)
                    {
                        scored[l][best] += RepeatedLineScore;
                        if (kinds[l][best] == EmphasisKind.None)
                        {
                            kinds[l][best] = EmphasisKind.RepeatedLine;
                        }
                    }
                }
            }

            // One word per line. Tie: timing signal first, then the later word.
            var candidates = new List<Candidate>(lines.Count);
            for (var l = 0; l < lines.Count; l++)
            {
                var words = lines[l].Words ?? WordSplitter.Empty;
                var best = -1;
                for (var w = 0; w < words.Length; w++)
                {
                    if (scored[l][w] < ThresholdScore)
                    {
                        continue;
                    }

                    if (best < 0 || Better(scored[l][w], timingSignals[l][w], w,
                            scored[l][best], timingSignals[l][best], best))
                    {
                        best = w;
                    }
                }

                if (best < 0)
                {
                    continue;
                }

                var score = scored[l][best];
                var strong = score >= StrongScore && strongSignals[l][best];
                var kind = kinds[l][best];
                var hold = 0.0;
                if (kind == EmphasisKind.LongHold && timingAllowed)
                {
                    hold = lines[l].WordTimes[best + 1] - lines[l].WordTimes[best];
                }

                var mark = new EmphasisMark
                {
                    Tier = strong ? EmphasisTier.Strong : EmphasisTier.Accent,
                    Kind = kind,
                    Score = score,
                    HasTimingSignal = timingSignals[l][best],
                    HasStrongSignal = strongSignals[l][best],
                    HoldSeconds = hold
                };
                candidates.Add(new Candidate { Line = l, Word = best, Mark = mark });
            }

            // After a Strong word, the next two lines are capped at Accent.
            var lastStrong = -1000;
            for (var i = 0; i < candidates.Count; i++)
            {
                var c = candidates[i];
                if (c.Mark.Tier != EmphasisTier.Strong)
                {
                    continue;
                }

                if (c.Line - lastStrong <= StrongSpacingLines)
                {
                    c.Mark.Tier = EmphasisTier.Accent;
                    candidates[i] = c;
                }
                else
                {
                    lastStrong = c.Line;
                }
            }

            // Song cap: drop the weakest scores first on ties (lower tier, then later line).
            if (candidates.Count > plan.SongCap)
            {
                candidates.Sort(CompareStrongestFirst);
                candidates.RemoveRange(plan.SongCap, candidates.Count - plan.SongCap);
            }

            for (var i = 0; i < candidates.Count; i++)
            {
                var c = candidates[i];
                planRows[c.Line][c.Word] = c.Mark;
                plan.EmphasisedWords++;
            }

            return plan;
        }

        public static int SongCapFor(int totalWords)
        {
            if (totalWords < TinySongMinWords)
            {
                return 0;
            }

            var cap = (int)Math.Floor(totalWords * SongCapShare);
            if (totalWords >= SongCapMinWords && cap < 1)
            {
                cap = 1;
            }

            return cap;
        }

        private struct Candidate
        {
            public int Line;
            public int Word;
            public EmphasisMark Mark;
        }

        private static int CompareStrongestFirst(Candidate a, Candidate b)
        {
            var byScore = b.Mark.Score.CompareTo(a.Mark.Score);
            if (byScore != 0)
            {
                return byScore;
            }

            var byTier = b.Mark.Tier.CompareTo(a.Mark.Tier);
            if (byTier != 0)
            {
                return byTier;
            }

            return a.Line.CompareTo(b.Line);
        }

        private static int BestWord(int[] scores, bool[] timing)
        {
            var best = -1;
            for (var i = 0; i < scores.Length; i++)
            {
                if (best < 0 || Better(scores[i], timing[i], i, scores[best], timing[best], best))
                {
                    best = i;
                }
            }

            return best;
        }

        private static bool Better(int score, bool timing, int index, int bestScore, bool bestTiming,
            int bestIndex)
        {
            if (score != bestScore)
            {
                return score > bestScore;
            }

            if (timing != bestTiming)
            {
                return timing;
            }

            return index > bestIndex;
        }

        private static int CountOf(Dictionary<string, int> counts, string key)
        {
            int value;
            return counts.TryGetValue(key, out value) ? value : 0;
        }

        private static string LineNorm(TimedLine line)
        {
            if (line == null)
            {
                return string.Empty;
            }

            return ChorusPhrases.Normalize(line.Text ?? string.Empty);
        }

        private static bool HasExclamation(string word)
        {
            return !string.IsNullOrEmpty(word) &&
                   (word.IndexOf('!') >= 0 || word.IndexOf('?') >= 0);
        }

        private static bool HasDoubleExclamation(string word)
        {
            return !string.IsNullOrEmpty(word) &&
                   (word.IndexOf("!!", StringComparison.Ordinal) >= 0 ||
                    word.IndexOf("?!", StringComparison.Ordinal) >= 0);
        }

        private static bool HasLetter(string word)
        {
            if (string.IsNullOrEmpty(word))
            {
                return false;
            }

            for (var i = 0; i < word.Length; i++)
            {
                if (char.IsLetter(word[i]))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Two or more letters and every letter is uppercase. "I" alone does not count.</summary>
        public static bool IsAllCapsWord(string word)
        {
            if (string.IsNullOrEmpty(word))
            {
                return false;
            }

            var letters = 0;
            for (var i = 0; i < word.Length; i++)
            {
                var c = word[i];
                if (!char.IsLetter(c))
                {
                    continue;
                }

                if (char.IsLower(c))
                {
                    return false;
                }

                letters++;
            }

            return letters >= 2;
        }
    }

    /// <summary>
    /// The effect numbers from the design. All are pure; the plugin and the tests read the same
    /// values. The colours live once, beside the other colour defaults in PaletteCheck.
    /// </summary>
    public static class EmphasisEffect
    {
        public const double HoldRiseSeconds = 0.25;
        public const double HoldFallSeconds = 0.35;
        public const double LandRiseSeconds = 0.12;
        public const double LandFallSeconds = 0.30;
        public const double SwellGain = 0.35;

        public const double HoldGasWhiteMix = 0.20;
        public const double ExclamationGasWhiteMix = 0.25;
        public const double CapsGasWhiteMix = 0.15;

        public const double StrongHoldScale = 1.20;
        public const double StrongPauseScale = 1.15;
        public const double StrongExclamationScale = 1.15;
        public const double StrongCapsScale = 1.20;
        public const double FileStrongScale = 1.15;
        public const double SizeSwellScale = 1.18;
        public const double FileStrongGasWhiteMix = 0.20;
        public const double BrightTubeGasWhiteMix = 0.15;
        public const double GlowGain = 0.25;
        public const double DimGain = 0.55;
        public const double PulseGain = 0.40;
        public const double FlickerGain = 0.45;
        public const double BrightTubeGain = 0.45;
        public const double OutlineGain = 0.10;
        public const double ColourMix = 0.85;
        public const double PulseRate = 1.7;
        public const double FlickerStepSeconds = 0.075;

        /// <summary>Persistent halo and bloom boost for every emphasised word.</summary>
        public const double MarkBloom = 0.65;
        public const double GlowBloom = 1.0;
        public const double OutlineBloom = 0.85;
        public const double BrightTubeBloom = 0.75;
        public const double DimBloom = 0.45;

        /// <summary>Extra tube light and halo size at full bloom, for the stronger game bloom.</summary>
        public const double BloomCoreLift = 0.22;
        public const double BloomHaloSize = 0.35;

        /// <summary>Hue to a readable RGB hex for the colour effect.</summary>
        public static string HueHex(int hue)
        {
            var h = ((hue % 360) + 360) % 360;
            var sector = (int)Math.Floor(h / 60.0);
            var f = h / 60.0 - sector;
            double r;
            double g;
            double b;
            switch (sector)
            {
                case 0:
                    r = 1.0; g = f; b = 0.0; break;
                case 1:
                    r = 1.0 - f; g = 1.0; b = 0.0; break;
                case 2:
                    r = 0.0; g = 1.0; b = f; break;
                case 3:
                    r = 0.0; g = 1.0 - f; b = 1.0; break;
                case 4:
                    r = f; g = 0.0; b = 1.0; break;
                default:
                    r = 1.0; g = 0.0; b = 1.0 - f; break;
            }

            var red = (int)Math.Round((0.35 + 0.65 * r) * 255.0);
            var green = (int)Math.Round((0.35 + 0.65 * g) * 255.0);
            var blue = (int)Math.Round((0.35 + 0.65 * b) * 255.0);
            return red.ToString("x2") + green.ToString("x2") + blue.ToString("x2");
        }

        /// <summary>How far the named effect is on at this word time, 0..1.</summary>
        public static double FxLevel(EmphasisFx fx, double elapsedSeconds, int seed)
        {
            if (elapsedSeconds < 0.0)
            {
                return 0.0;
            }

            switch (fx)
            {
                case EmphasisFx.Accent:
                    return SwellAt(EmphasisKind.RepeatedHook, elapsedSeconds, 0.0);
                case EmphasisFx.Strong:
                    return SwellAt(EmphasisKind.Pause, elapsedSeconds, 0.0);
                case EmphasisFx.Pulse:
                {
                    var wave = 0.5 - 0.5 * Math.Cos(elapsedSeconds * PulseRate * Math.PI * 2.0);
                    return clamp01(wave);
                }
                case EmphasisFx.Flicker:
                {
                    var step = (int)Math.Floor(elapsedSeconds / FlickerStepSeconds);
                    var hash = (step * 1103515245 + seed * 12345 + 12345) & 0x7fffffff;
                    var value = (hash % 100) / 100.0;
                    return value < 0.30 ? 0.15 : (value < 0.60 ? 0.55 : 1.0);
                }
                default:
                    return Smooth(Math.Min(1.0, elapsedSeconds / LandRiseSeconds));
            }
        }

        public static double FxGain(EmphasisFx fx, double level)
        {
            var l = clamp01(level);
            switch (fx)
            {
                case EmphasisFx.Glow: return GlowGain * l;
                case EmphasisFx.Dim: return DimGain * l;
                case EmphasisFx.Pulse: return PulseGain * l;
                case EmphasisFx.Flicker: return FlickerGain * (1.0 - l);
                case EmphasisFx.BrightTube: return BrightTubeGain * l;
                case EmphasisFx.Outline: return OutlineGain * l;
                case EmphasisFx.SizeSwell: return 0.12 * l;
                default: return SwellGain * l;
            }
        }

        public static double FxGlow(EmphasisFx fx, double level)
        {
            var l = clamp01(level);
            switch (fx)
            {
                case EmphasisFx.Glow: return 1.40 * l;
                case EmphasisFx.BrightTube: return 0.70 * l;
                case EmphasisFx.Outline: return 1.80 * l;
                case EmphasisFx.Pulse: return 0.70 * l;
                case EmphasisFx.Flicker: return 0.60 * l;
                default: return 0.0;
            }
        }

        public static double FxDim(EmphasisFx fx, double level)
        {
            return fx == EmphasisFx.Dim ? clamp01(level) : 0.0;
        }

        public static double FxOutline(EmphasisFx fx, double level)
        {
            return fx == EmphasisFx.Outline ? clamp01(level) : 0.0;
        }

        /// <summary>Persistent halo and bloom share for a named effect. 0 for no effect or an unknown value.</summary>
        public static double FxBloom(EmphasisFx fx)
        {
            switch (fx)
            {
                case EmphasisFx.Accent:
                case EmphasisFx.Strong:
                case EmphasisFx.Colour:
                case EmphasisFx.Pulse:
                case EmphasisFx.Flicker:
                case EmphasisFx.SizeSwell:
                    return MarkBloom;
                case EmphasisFx.Glow: return GlowBloom;
                case EmphasisFx.Outline: return OutlineBloom;
                case EmphasisFx.BrightTube: return BrightTubeBloom;
                case EmphasisFx.Dim: return DimBloom;
                case EmphasisFx.None: return 0.0;
                default: return 0.0;
            }
        }

        public static double FxColourMix(EmphasisFx fx, double level)
        {
            return fx == EmphasisFx.Colour ? ColourMix * clamp01(level) : 0.0;
        }

        public static string ColourHex(EmphasisKind kind, EmphasisTier tier)
        {
            switch (kind)
            {
                case EmphasisKind.Pause:
                case EmphasisKind.Exclamation:
                    return PaletteCheck.EmphasisWarmWhite;
                case EmphasisKind.Caps:
                    return tier == EmphasisTier.Strong
                        ? PaletteCheck.EmphasisGold
                        : PaletteCheck.EmphasisWarmWhite;
                default:
                    return PaletteCheck.EmphasisGold;
            }
        }

        /// <summary>Taller letters for Strong only. Chosen before placement; never a scale animation.</summary>
        public static double HeightScale(EmphasisKind kind, EmphasisTier tier)
        {
            if (tier != EmphasisTier.Strong)
            {
                return 1.0;
            }

            switch (kind)
            {
                case EmphasisKind.LongHold:
                    return StrongHoldScale;
                case EmphasisKind.Pause:
                    return StrongPauseScale;
                case EmphasisKind.Exclamation:
                    return StrongExclamationScale;
                case EmphasisKind.Caps:
                    return StrongCapsScale;
                default:
                    return 1.0;
            }
        }

        public static double GasWhiteMix(EmphasisKind kind, EmphasisTier tier)
        {
            switch (kind)
            {
                case EmphasisKind.LongHold:
                    return HoldGasWhiteMix;
                case EmphasisKind.Exclamation:
                    return ExclamationGasWhiteMix;
                case EmphasisKind.Caps:
                    return CapsGasWhiteMix;
                default:
                    return 0.0;
            }
        }

        public static bool HasSwell(EmphasisKind kind)
        {
            return kind == EmphasisKind.LongHold || kind == EmphasisKind.Pause ||
                   kind == EmphasisKind.RepeatedHook || kind == EmphasisKind.RepeatedLine;
        }

        public static bool HasHoldSwell(EmphasisKind kind)
        {
            return kind == EmphasisKind.LongHold;
        }

        public static double RiseSeconds(EmphasisKind kind)
        {
            return kind == EmphasisKind.LongHold ? HoldRiseSeconds : LandRiseSeconds;
        }

        /// <summary>One swell for one word, 0 to 1 and back to 0. Smooth at both ends.</summary>
        public static double SwellAt(EmphasisKind kind, double elapsedSeconds, double holdSeconds)
        {
            if (!HasSwell(kind) || elapsedSeconds < 0.0)
            {
                return 0.0;
            }

            if (kind == EmphasisKind.LongHold)
            {
                if (holdSeconds <= 0.0 || elapsedSeconds >= holdSeconds)
                {
                    return 0.0;
                }

                var fallStart = holdSeconds - HoldFallSeconds;
                if (fallStart < HoldRiseSeconds)
                {
                    fallStart = Math.Min(HoldRiseSeconds, holdSeconds * 0.5);
                }

                if (elapsedSeconds < HoldRiseSeconds)
                {
                    return Smooth(elapsedSeconds / HoldRiseSeconds);
                }

                if (elapsedSeconds < fallStart)
                {
                    return 1.0;
                }

                return 1.0 - Smooth((elapsedSeconds - fallStart) / HoldFallSeconds);
            }

            var endRise = LandRiseSeconds;
            if (elapsedSeconds < endRise)
            {
                return Smooth(elapsedSeconds / endRise);
            }

            var down = (elapsedSeconds - endRise) / LandFallSeconds;
            if (down >= 1.0)
            {
                return 0.0;
            }

            return 1.0 - Smooth(down);
        }

        /// <summary>Brightness added to the tube and halo at the top of the swell.</summary>
        public static double Gain(EmphasisKind kind, double swell)
        {
            if (swell <= 0.0)
            {
                return 0.0;
            }

            return SwellGain * clamp01(swell);
        }

        /// <summary>
        /// 1.161.16: emphasis extra look. Every emphasised word is a little larger
        /// (bulging) and carries ghost copies above and below it. The nearest copy on
        /// each side is nearly the main size; each farther copy is smaller and fainter,
        /// so the run grows toward the main word and vanishes into the distance. The
        /// lower run is mirrored and slanted away from the viewer like a flipped echo.
        /// </summary>
        public const int GhostCopiesPerSide = 4;
        public const double BulgeShare = 0.03;
        public const double GhostDownSlantDegrees = 30.0;
        private static readonly double[] GhostScales = { 0.96, 0.78, 0.60, 0.44 };
        private static readonly double[] GhostOpacities = { 0.55, 0.34, 0.19, 0.08 };
        private static readonly double[] GhostOffsets = { 1.12, 2.09, 2.88, 3.50 };

        /// <summary>Total ghost copies for one emphasised word: four above, four below.</summary>
        public static int GhostCount
        {
            get { return GhostCopiesPerSide * 2; }
        }

        /// <summary>Scale of ghost copy 0..7 (0..3 above, 4..7 below). Always below 1.</summary>
        public static double GhostCopyScale(int index)
        {
            var step = GhostStep(index);
            return step < 0 ? 0.0 : GhostScales[step];
        }

        /// <summary>Opacity of ghost copy 0..7, lower for each copy farther out.</summary>
        public static double GhostCopyOpacity(int index)
        {
            var step = GhostStep(index);
            return step < 0 ? 0.0 : GhostOpacities[step];
        }

        /// <summary>Distance of ghost copy 0..7 from the word centre, in word heights. Positive is up.</summary>
        public static double GhostCopyOffset(int index)
        {
            if (index < 0 || index >= GhostCount)
            {
                return 0.0;
            }

            var step = index % GhostCopiesPerSide;
            return index < GhostCopiesPerSide ? GhostOffsets[step] : -GhostOffsets[step];
        }

        /// <summary>True for the lower ghost run: those copies are mirrored top to bottom.</summary>
        public static bool GhostCopyMirrored(int index)
        {
            return index >= GhostCopiesPerSide && index < GhostCount;
        }

        /// <summary>Slant in degrees about the horizontal axis: the lower run leans away from the viewer, the upper run stays flat.</summary>
        public static double GhostCopySlant(int index)
        {
            return GhostCopyMirrored(index) ? GhostDownSlantDegrees : 0.0;
        }

        /// <summary>
        /// Local position for one ghost copy so its mesh centre lands on the target point
        /// in the sign root's space. The word mesh starts at its lower-left corner (its
        /// origin is not the word centre), so the scaled, mirrored and slanted copy must be
        /// offset by its own transformed centre to stay centred on the main word.
        /// </summary>
        public static Vec3 GhostLocalPosition(Vec3 centre, double targetY, double targetZ,
            double scale, bool mirrored, double slantDegrees)
        {
            var sx = centre.X * scale;
            var sy = centre.Y * scale * (mirrored ? -1.0 : 1.0);
            var sz = centre.Z * scale;
            var radians = slantDegrees * Math.PI / 180.0;
            var cos = Math.Cos(radians);
            var sin = Math.Sin(radians);
            var ry = sy * cos - sz * sin;
            var rz = sy * sin + sz * cos;
            return new Vec3(centre.X - sx, targetY - ry, targetZ - rz);
        }

        /// <summary>Small size boost for an emphasised word: 1.0 at rest, up to 1.06 when shown.</summary>
        public static double Bulge(double shown)
        {
            return 1.0 + BulgeShare * 2.0 * clamp01(shown);
        }

        /// <summary>Most-recent colour never overrides an emphasised word or a fading one.</summary>
        public static bool MostRecentAllowed(bool emphasised, bool fadingGhost)
        {
            return !emphasised && !fadingGhost;
        }

        private static int GhostStep(int index)
        {
            return index < 0 || index >= GhostCopiesPerSide * 2 ? -1 : index % GhostCopiesPerSide;
        }

        private static double Smooth(double t)
        {
            t = clamp01(t);
            return t * t * (3.0 - 2.0 * t);
        }

        private static double clamp01(double value)
        {
            return value < 0.0 ? 0.0 : (value > 1.0 ? 1.0 : value);
        }
    }
}
