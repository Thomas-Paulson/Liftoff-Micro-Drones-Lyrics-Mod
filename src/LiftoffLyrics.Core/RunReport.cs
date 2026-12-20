using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// Everything the support report says. The game fills this in; the builder and the writer
    /// have no Unity and no game, so the whole page can be tested offline.
    /// </summary>
    public sealed class RunReportFacts
    {
        /// <summary>"first frame", "F7" or "quit".</summary>
        public string Reason = "first frame";

        /// <summary>Local time of the write, already formatted.</summary>
        public string When = string.Empty;

        public string PluginVersion = string.Empty;
        public string BepInExVersion = string.Empty;
        public string GameName = string.Empty;
        public string GameVersion = string.Empty;
        public string UnityVersion = string.Empty;

        /// <summary>PASS, FAIL or NOT FOUND, and the plain reason. Empty reads as NOT FOUND.</summary>
        public string ShaderState = string.Empty;

        /// <summary>"built-in" or "bundle": the short line a reader looks for first.</summary>
        public string ShaderPath = string.Empty;
        public string ShaderDetail = string.Empty;

        public string LyricFolder = string.Empty;
        public int LyricFiles;
        public string LyricFile = string.Empty;
        public string LyricSource = string.Empty;
        public string LyricWhy = string.Empty;

        /// <summary>"on (lrclib.net, timeout 5 s)" or "off": the online lookup setting.</summary>
        public string OnlineLookup = string.Empty;

        /// <summary>PASS or NOT FOUND: did a player win a route? Empty reads as NOT FOUND.</summary>
        public string MediaState = string.Empty;
        public string MediaRoute = string.Empty;
        public string MediaRouteWhy = string.Empty;
        public string PlayerApp = string.Empty;
        public string SongTitle = string.Empty;
        public string SongArtist = string.Empty;
        public string Position = string.Empty;

        public string DisplayMode = string.Empty;
        public string Style = string.Empty;
        public string Offset = string.Empty;
        public string Size = string.Empty;
        public string Panel = string.Empty;

        /// <summary>PASS or NOT FOUND: something is drawn this frame. Empty reads as NOT FOUND.</summary>
        public string DrawingState = string.Empty;
        public string Drawing = string.Empty;

        /// <summary>selftest: drawn: mesh, selftest: drawn: canvas or selftest: failed: &lt;reason&gt;. Written as its own exact line.</summary>
        public string SelfTest = string.Empty;

        /// <summary>polling or patched; written as its own exact line drawPath: ...</summary>
        public string DrawPath = string.Empty;

        /// <summary>mesh, canvas or none; written as its own exact line wordPath: ...</summary>
        public string WordPath = string.Empty;

        /// <summary>The six proof lines from liftofflyrics-proof.txt, written as their own exact lines.</summary>
        public List<string> ProofLines = new List<string>();

        /// <summary>Own-work frame time for the last 600 frames with words on and with words off.</summary>
        public string FrameCostOn = string.Empty;
        public string FrameCostOff = string.Empty;

        /// <summary>Min, average and worst frame while a wall word was visible; "off" when not profiling.</summary>
        public string ProfileFrames = string.Empty;

        /// <summary>Per-stage avg/worst/p99 lines and the whole-mod budget line.</summary>
        public string StageBudget = string.Empty;
        public List<string> StageCosts = new List<string>();
        public string ClosedUi = string.Empty;

        /// <summary>Renderer and draw call counts the mod adds to the scene.</summary>
        public string Renderers = string.Empty;
        public string DrawCalls = string.Empty;

        /// <summary>Bytes held for loaded lyric sets and owned textures.</summary>
        public string LyricMemory = string.Empty;
        public string TextureMemory = string.Empty;

        /// <summary>One PASS or NOT FOUND line per hook target, already formatted.</summary>
        public List<string> HookLines = new List<string>();

        /// <summary>One PASS or FAIL line per optional part, already formatted.</summary>
        public List<string> PartLines = new List<string>();

        /// <summary>Every key the mod listens for: "words on the level = Numpad1".</summary>
        public List<string> Keys = new List<string>();

        /// <summary>Up to twenty lines, each with its own time.</summary>
        public List<string> LogLines = new List<string>();

        /// <summary>Parts that could not be read. Each one becomes a FAIL line with its reason.</summary>
        public List<string> Missing = new List<string>();
    }

    /// <summary>
    /// Builds the one file he sends after a first run. One plain line per fact, each starting
    /// with PASS, FAIL or NOT FOUND. No jargon, no guessing: a value that is not there says
    /// so and why.
    /// </summary>
    public static class RunReport
    {
        public const string FileName = "liftofflyrics-report.txt";
        public const string OldFileName = "liftofflyrics-report.txt.old";
        public const int MaxLogLines = 20;

        public static string Build(RunReportFacts facts)
        {
            if (facts == null)
            {
                facts = new RunReportFacts();
            }

            var text = new StringBuilder(4096);
            var version = Clean(facts.PluginVersion);
            text.AppendLine("Liftoff Lyrics " + (version.Length > 0 ? version : "version not read") +
                            " - first run report");
            text.AppendLine("Written: " + Clean(facts.When) + ", " + Clean(facts.Reason));

            Fact(text, State(version), "Mod version", Or(version, "the version could not be read"));
            Fact(text, State(facts.BepInExVersion), "BepInEx version",
                Or(Clean(facts.BepInExVersion), "the version could not be read"));
            Fact(text, State(facts.GameName), "Game",
                Or(GameLine(facts), "the game name could not be read"));
            Fact(text, State(facts.UnityVersion), "Unity",
                Or(Clean(facts.UnityVersion), "the Unity version could not be read"));

            AppendExtraLines(text, facts.HookLines);
            AppendExtraLines(text, facts.PartLines);

            var shaderPath = Clean(facts.ShaderPath);
            var shaderDetail = Clean(facts.ShaderDetail);
            Fact(text, Or(Clean(facts.ShaderState), "NOT FOUND"), "Shader",
                shaderPath.Length > 0 ? shaderPath : Or(shaderDetail, "the shader could not be checked"));
            if (shaderPath.Length > 0 && shaderDetail.Length > 0 &&
                !string.Equals(shaderPath, shaderDetail, StringComparison.OrdinalIgnoreCase))
            {
                Fact(text, "PASS", "Shader detail", shaderDetail);
            }

            Fact(text, State(facts.LyricFolder), "Lyric folder",
                Or(Clean(facts.LyricFolder), "the lyric folder could not be read"));
            Fact(text, "PASS", "Lyric files", facts.LyricFiles + " found");
            var onlineLookup = Clean(facts.OnlineLookup);
            Fact(text, onlineLookup.Length > 0 ? "PASS" : "NOT FOUND", "Online lookup",
                Or(onlineLookup, "the online lookup state could not be read"));
            if (Clean(facts.LyricFile).Length > 0)
            {
                var file = Clean(facts.LyricFile);
                var source = Clean(facts.LyricSource);
                Fact(text, "PASS", "Lyric file", file + (source.Length > 0 ? " (from " + source + ")" : string.Empty));
            }
            else
            {
                Fact(text, "NOT FOUND", "Lyric file",
                    Or(Clean(facts.LyricWhy), "no lyric file was chosen yet"));
            }

            Fact(text, Or(Clean(facts.MediaState), "NOT FOUND"), "Media route",
                Or(Clean(facts.MediaRoute), Or(Clean(facts.MediaRouteWhy), "no player has reported a song")));
            Fact(text, State(facts.PlayerApp), "Player app",
                Or(Clean(facts.PlayerApp), "no player has reported a song"));
            Fact(text, State(facts.SongTitle), "Song title",
                Or(Clean(facts.SongTitle), "no song title has been reported"));
            Fact(text, State(facts.SongArtist), "Song artist",
                Or(Clean(facts.SongArtist), "no song artist has been reported"));
            Fact(text, State(facts.Position), "Position",
                Or(Clean(facts.Position), "no position; the words use our own clock"));

            Fact(text, State(facts.DisplayMode), "Display",
                Or(Clean(facts.DisplayMode), "the display state could not be read"));
            Fact(text, State(facts.Style), "Style", Or(Clean(facts.Style), "the style could not be read"));
            Fact(text, State(facts.Offset), "Timing offset", Or(Clean(facts.Offset), "the offset could not be read"));
            Fact(text, State(facts.Size), "Word size", Or(Clean(facts.Size), "the size could not be read"));
            Fact(text, State(facts.Panel), "Panel", Or(Clean(facts.Panel), "the panel state could not be read"));
            Fact(text, Or(Clean(facts.DrawingState), "NOT FOUND"), "Drawing",
                Or(Clean(facts.Drawing), "the drawing state could not be read"));
            var selfTest = Clean(facts.SelfTest);
            if (selfTest.Length > 0)
            {
                text.AppendLine(selfTest);
            }

            var drawPath = Clean(facts.DrawPath);
            if (drawPath.Length > 0)
            {
                text.AppendLine("drawPath: " + DrawPaths.NormalizeHookPath(drawPath));
            }

            var wordPath = Clean(facts.WordPath);
            if (wordPath.Length > 0)
            {
                text.AppendLine("wordPath: " + DrawPaths.NormalizeWordPath(wordPath));
            }

            AppendExtraLines(text, facts.ProofLines);

            Fact(text, State(facts.FrameCostOn), "Frame cost, words on",
                Or(Clean(facts.FrameCostOn), "the meter has no reading for words on"));
            Fact(text, State(facts.FrameCostOff), "Frame cost, words off",
                Or(Clean(facts.FrameCostOff), "the meter has no reading for words off"));
            Fact(text, State(facts.ProfileFrames), "Frame profile",
                Or(Clean(facts.ProfileFrames), "the profiler is off; set Profile frames to true"));
            if (Clean(facts.StageBudget).Length > 0)
            {
                var budgetFail = Clean(facts.StageBudget).IndexOf("FAIL", StringComparison.Ordinal) >= 0;
                Fact(text, budgetFail ? "FAIL" : "PASS", "Stage budget", Clean(facts.StageBudget));
            }

            if (facts.StageCosts != null)
            {
                for (var i = 0; i < facts.StageCosts.Count; i++)
                {
                    var line = Clean(facts.StageCosts[i]);
                    if (line.Length > 0)
                    {
                        text.AppendLine("Stage " + line);
                    }
                }
            }

            if (Clean(facts.ClosedUi).Length > 0)
            {
                var closedFail = Clean(facts.ClosedUi).IndexOf("FAIL", StringComparison.Ordinal) >= 0;
                Fact(text, closedFail ? "FAIL" : "PASS", "Closed UI", Clean(facts.ClosedUi));
            }
            Fact(text, State(facts.Renderers), "Renderers",
                Or(Clean(facts.Renderers), "the renderer count could not be read"));
            Fact(text, State(facts.DrawCalls), "Draw calls (renderer materials)",
                Or(Clean(facts.DrawCalls), "the draw call estimate could not be read"));
            Fact(text, State(facts.LyricMemory), "Lyric memory (estimate)",
                Or(Clean(facts.LyricMemory), "the lyric memory estimate could not be read"));
            Fact(text, State(facts.TextureMemory), "Texture memory (estimate)",
                Or(Clean(facts.TextureMemory), "the texture memory estimate could not be read"));

            if (facts.Keys == null || facts.Keys.Count == 0)
            {
                Fact(text, "FAIL", "Keys", "the key list could not be read");
            }
            else
            {
                for (var i = 0; i < facts.Keys.Count; i++)
                {
                    Fact(text, "PASS", "Key", facts.Keys[i]);
                }
            }

            if (facts.Missing != null)
            {
                for (var i = 0; i < facts.Missing.Count; i++)
                {
                    Fact(text, "FAIL", "Could not read", facts.Missing[i]);
                }
            }

            if (facts.LogLines == null || facts.LogLines.Count == 0)
            {
                Fact(text, "NOT FOUND", "Log", "the mod has written no log line yet");
            }
            else
            {
                var shown = Math.Min(facts.LogLines.Count, MaxLogLines);
                Fact(text, "PASS", "Log", shown + " line(s) from the mod follow, newest last");
                var first = facts.LogLines.Count - shown;
                for (var i = first; i < facts.LogLines.Count; i++)
                {
                    text.AppendLine(Clean(facts.LogLines[i]));
                }
            }

            return text.ToString();
        }

        public static string State(string value)
        {
            return Clean(value).Length > 0 ? "PASS" : "NOT FOUND";
        }

        private static void AppendExtraLines(StringBuilder text, List<string> lines)
        {
            if (lines == null)
            {
                return;
            }

            for (var i = 0; i < lines.Count; i++)
            {
                var line = Clean(lines[i]);
                if (line.Length > 0)
                {
                    text.AppendLine(line);
                }
            }
        }

        private static string GameLine(RunReportFacts facts)
        {
            var name = Clean(facts.GameName);
            var version = Clean(facts.GameVersion);
            if (name.Length == 0)
            {
                return string.Empty;
            }

            return version.Length > 0 ? name + ", version " + version : name + ", version not set by the game";
        }

        private static void Fact(StringBuilder text, string state, string label, string detail)
        {
            text.Append(state).Append("  ").Append(label ?? string.Empty);
            var clean = Clean(detail);
            if (clean.Length > 0)
            {
                text.Append(": ").Append(clean);
            }

            text.AppendLine();
        }

        private static string Or(string value, string fallback)
        {
            return Clean(value).Length > 0 ? Clean(value) : fallback;
        }

        private static string Clean(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }

            return value.Replace("\r", " ").Replace("\n", " ").Trim();
        }
    }

    /// <summary>
    /// Writes the report beside the game. The old file is copied to .old first, so a second
    /// report never loses the first. Every fault is caught: the game never learns about it.
    /// </summary>
    public sealed class RunReportWriter
    {
        private readonly string _folder;

        public RunReportWriter(string folder)
        {
            _folder = folder ?? string.Empty;
        }

        public string PathName
        {
            get { return Path.Combine(_folder, RunReport.FileName); }
        }

        public string OldPathName
        {
            get { return PathName + ".old"; }
        }

        public bool Write(RunReportFacts facts, out string error)
        {
            error = null;
            try
            {
                if (facts == null)
                {
                    facts = new RunReportFacts();
                }

                return WriteText(RunReport.Build(facts), out error);
            }
            catch (Exception exception)
            {
                error = exception.Message;
                return false;
            }
        }

        /// <summary>Write one already-built page to liftofflyrics-report.txt.</summary>
        public bool WriteText(string text, out string error)
        {
            error = null;
            try
            {
                var path = PathName;
                var folder = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(folder))
                {
                    Directory.CreateDirectory(folder);
                }

                if (File.Exists(path))
                {
                    try
                    {
                        File.Copy(path, OldPathName, true);
                    }
                    catch (Exception exception)
                    {
                        error = "the old report could not be copied to " + OldPathName + ": " + exception.Message;
                        return false;
                    }
                }

                return FileResilience.WriteAtomic(path, text ?? string.Empty, out error);
            }
            catch (Exception exception)
            {
                error = exception.Message;
                return false;
            }
        }
    }

    /// <summary>
    /// The last twenty lines the mod itself logged, with the local time of each. The plugin
    /// feeds it from its own log source; it is safe to add from worker threads.
    /// </summary>
    public sealed class RecentLog
    {
        private readonly List<string> _lines;
        private readonly object _lock = new object();
        private readonly int _maxLines;

        public RecentLog() : this(RunReport.MaxLogLines)
        {
        }

        /// <summary>1.156.18: the F10 report keeps the last 200 lines; the old F7 report keeps 20.</summary>
        public RecentLog(int maxLines)
        {
            _maxLines = maxLines > 0 ? maxLines : RunReport.MaxLogLines;
            _lines = new List<string>(_maxLines);
        }

        public int Count
        {
            get
            {
                lock (_lock)
                {
                    return _lines.Count;
                }
            }
        }

        public void Add(DateTime when, string level, string message)
        {
            if (message == null)
            {
                return;
            }

            var stamp = when.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
            var prefix = stamp + " " + (string.IsNullOrEmpty(level) ? "Log" : level.Trim()) + ": ";
            var lines = message.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            lock (_lock)
            {
                for (var i = 0; i < lines.Length; i++)
                {
                    var line = lines[i].Trim();
                    if (line.Length == 0)
                    {
                        continue;
                    }

                    _lines.Add(prefix + line);
                }

                while (_lines.Count > _maxLines)
                {
                    _lines.RemoveAt(0);
                }
            }
        }

        public List<string> Copy()
        {
            lock (_lock)
            {
                return new List<string>(_lines);
            }
        }
    }
}
