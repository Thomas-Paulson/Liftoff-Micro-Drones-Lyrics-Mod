using System;
using System.Collections.Generic;

namespace LiftoffLyrics.Core
{
    /// <summary>What the corner panel says, in one small set of facts.</summary>
    public struct PanelFacts
    {
        public string Version;
        public bool Loop;
        public string TextRoute;

        /// <summary>Which text shader is active, or why the custom one was not used.</summary>
        public string Shader;

        /// <summary>"Spotify, media session, position live" - the player, the route and the clock.</summary>
        public string Source;

        /// <summary>"20 on, 2 off: Harmony patches, shader path" - optional part states.</summary>
        public string Parts;
        public bool PartsOff;
        public string Song;
        public int LyricLines;
        public string Cue;

        /// <summary>Average and worst own-work frame time for the current words state.</summary>
        public string Cost;
        public string Words;
        public bool WordsFault;

        /// <summary>The active cost preset, for example "Normal - 14 pieces, 1 glow, 0.12 s write".</summary>
        public string Quality;

        /// <summary>"texture 256, shader Sprites/Default" or the stacked-copy fallback.</summary>
        public string Halo;

        /// <summary>"HIGHLIGHT: split layers" once the first piece is painted.</summary>
        public string Highlight;

        /// <summary>The material and shader of the dim base, once.</summary>
        public string HighlightBase;

        /// <summary>The material and shader of the bright layer, once.</summary>
        public string HighlightBright;

        /// <summary>Why there are no lyrics: "no match for this track (track 214 s)".</summary>
        public string LyricsWhy;

        /// <summary>One plain line: no lyric file, the shader failed, or no player after 10 s.</summary>
        public string Problem;

        /// <summary>The one safe-mode line, when a fault switched the words off for this song.</summary>
        public string SafeMode;
        public string Fault;
    }

    /// <summary>One line of the panel, and whether it says something is wrong.</summary>
    public struct PanelLine
    {
        public string Text;
        public bool IsFault;

        public PanelLine(string text, bool isFault)
        {
            Text = text ?? string.Empty;
            IsFault = isFault;
        }
    }

    /// <summary>
    /// The lines of the always-on corner panel. The panel is drawn with Unity's own GUI,
    /// which needs no font asset and no scene object, so it still shows when the text
    /// library failed. This file holds only the words, so they can be checked offline.
    /// </summary>
    public static class PanelText
    {
        /// <summary>Most lines the panel shows, so it never covers the view.</summary>
        public const int MaxLines = 15;

        /// <summary>Most FAIL lines taken from the report.</summary>
        public const int MaxReportFaults = 6;

        /// <summary>Longest detail kept from a report line.</summary>
        public const int MaxDetail = 110;

        public static List<PanelLine> Build(PanelFacts facts, FirstRunReport report)
        {
            var lines = new List<PanelLine>(MaxLines);

            var version = string.IsNullOrEmpty(facts.Version) ? "?" : facts.Version;
            lines.Add(new PanelLine(
                "Liftoff Lyrics " + version + " - " + (facts.Loop ? "loop running" : "UPDATE LOOP STOPPED"),
                !facts.Loop));

            var textFault = report != null && report.StateOf("Text") == ReportState.Fail;
            var route = string.IsNullOrEmpty(facts.TextRoute) ? "not built yet" : facts.TextRoute;
            lines.Add(new PanelLine("Text: " + route, textFault));
            if (!string.IsNullOrEmpty(facts.Shader))
            {
                lines.Add(new PanelLine("Shader: " + Clip(facts.Shader, MaxDetail), false));
            }

            lines.Add(new PanelLine("Source: " + Or(facts.Source, "no source yet"), false));

            if (!string.IsNullOrEmpty(facts.Parts))
            {
                lines.Add(new PanelLine("Parts: " + Clip(facts.Parts, MaxDetail), facts.PartsOff));
            }

            if (!string.IsNullOrEmpty(facts.Problem))
            {
                lines.Add(new PanelLine(facts.Problem, false));
            }

            lines.Add(new PanelLine(
                string.IsNullOrEmpty(facts.Song) ? "Song: nothing playing" : "Song: " + facts.Song, false));

            if (!string.IsNullOrEmpty(facts.SafeMode))
            {
                lines.Add(new PanelLine(facts.SafeMode, true));
            }

            if (facts.LyricLines > 0)
            {
                lines.Add(new PanelLine("Lyrics: " + facts.LyricLines + " line(s)", false));
            }
            else
            {
                var why = string.IsNullOrEmpty(facts.LyricsWhy)
                    ? "none yet - no words without a song and a lyric line"
                    : facts.LyricsWhy;

                // A track with no fitting record is not a fault of the mod: no red line.
                lines.Add(new PanelLine("Lyrics: " + why, false));
            }

            if (!string.IsNullOrEmpty(facts.Cue))
            {
                lines.Add(new PanelLine("Cue: " + facts.Cue, false));
            }

            if (!string.IsNullOrEmpty(facts.Cost))
            {
                lines.Add(new PanelLine("Cost: " + facts.Cost, false));
            }

            if (!string.IsNullOrEmpty(facts.Words))
            {
                lines.Add(new PanelLine("Words: " + facts.Words, facts.WordsFault));
            }

            lines.Add(new PanelLine("Quality: " + Or(facts.Quality, "Normal"), false));
            if (!string.IsNullOrEmpty(facts.Halo))
            {
                lines.Add(new PanelLine("Halo: " + facts.Halo, false));
            }

            if (!string.IsNullOrEmpty(facts.Highlight))
            {
                lines.Add(new PanelLine(facts.Highlight, false));
                if (!string.IsNullOrEmpty(facts.HighlightBase))
                {
                    lines.Add(new PanelLine(Clip(facts.HighlightBase, MaxDetail), false));
                }

                if (!string.IsNullOrEmpty(facts.HighlightBright))
                {
                    lines.Add(new PanelLine(Clip(facts.HighlightBright, MaxDetail), false));
                }
            }

            if (!string.IsNullOrEmpty(facts.Fault))
            {
                lines.Add(new PanelLine("FAIL " + Clip(facts.Fault, MaxDetail), true));
            }

            if (report != null)
            {
                var items = report.Items;
                var shown = 0;
                for (var i = 0; i < items.Count && shown < MaxReportFaults; i++)
                {
                    if (items[i].State != ReportState.Fail)
                    {
                        continue;
                    }

                    // The first fault is already on its own line above: one red line per cause.
                    // A failed part also has a "Part <name>" item in the report; skip that one
                    // too when it is the same fault as facts.Fault.
                    if (!string.IsNullOrEmpty(facts.Fault) &&
                        string.Equals(items[i].Name, "Faults", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    if (!string.IsNullOrEmpty(facts.Fault) &&
                        items[i].Name != null &&
                        items[i].Name.StartsWith("Part ", StringComparison.Ordinal))
                    {
                        var partName = items[i].Name.Substring(5);
                        var itemDetail = items[i].Detail ?? string.Empty;
                        if (itemDetail.StartsWith("off: ", StringComparison.Ordinal))
                        {
                            itemDetail = itemDetail.Substring(5);
                        }

                        if (string.Equals(partName + ": " + itemDetail, facts.Fault, StringComparison.Ordinal))
                        {
                            continue;
                        }
                    }

                    var detail = string.IsNullOrEmpty(items[i].Detail)
                        ? string.Empty
                        : ": " + Clip(items[i].Detail, MaxDetail);
                    lines.Add(new PanelLine("FAIL " + items[i].Name + detail, true));
                    shown++;
                }
            }

            if (lines.Count > MaxLines)
            {
                // A fault line is the one thing the panel must never hide. Drop ordinary
                // lines from the bottom first, then cap if every line is a fault.
                for (var i = lines.Count - 1; i >= 0 && lines.Count > MaxLines; i--)
                {
                    if (!lines[i].IsFault)
                    {
                        lines.RemoveAt(i);
                    }
                }

                if (lines.Count > MaxLines)
                {
                    lines.RemoveRange(MaxLines, lines.Count - MaxLines);
                }
            }

            return lines;
        }

        /// <summary>True when the panel has nothing to warn about.</summary>
        public static bool AllWell(PanelFacts facts, FirstRunReport report)
        {
            if (!facts.Loop || facts.PartsOff || !string.IsNullOrEmpty(facts.Fault) ||
                !string.IsNullOrEmpty(facts.SafeMode) || !string.IsNullOrEmpty(facts.Problem))
            {
                return false;
            }

            return report == null || !report.HasFault;
        }

        private static string Or(string value, string fallback)
        {
            return string.IsNullOrEmpty(value) ? fallback : value;
        }

        private static string Clip(string value, int most)
        {
            if (string.IsNullOrEmpty(value) || value.Length <= most)
            {
                return value ?? string.Empty;
            }

            return value.Substring(0, most).TrimEnd() + "...";
        }
    }
}
