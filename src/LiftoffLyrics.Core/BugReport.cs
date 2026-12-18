using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace LiftoffLyrics.Core
{
    /// <summary>Counts one run of word placements, so the fault report has real numbers.</summary>
    public sealed class WordRunStats
    {
        public int Placed;
        public int Refused;
        public int Split;
        public int Faded;
        public int Dropped;

        public void Reset()
        {
            Placed = 0;
            Refused = 0;
            Split = 0;
            Faded = 0;
            Dropped = 0;
        }
    }

    /// <summary>
    /// The last fifty events of the run. Each line has a local time stamp and one plain
    /// sentence. The ring never grows past its cap.
    /// </summary>
    public sealed class ReportEventRing
    {
        public const int MaxEvents = 50;
        public const int MaxMessageChars = 240;

        private readonly List<string> _events = new List<string>(MaxEvents);
        private readonly object _lock = new object();

        public int Cap
        {
            get { return MaxEvents; }
        }

        public int Count
        {
            get
            {
                lock (_lock)
                {
                    return _events.Count;
                }
            }
        }

        public void Add(string message)
        {
            Add(DateTime.Now, message);
        }

        public void Add(DateTime when, string message)
        {
            if (string.IsNullOrEmpty(message))
            {
                return;
            }

            var clean = message.Replace("\r", " ").Replace("\n", " ").Trim();
            if (clean.Length == 0)
            {
                return;
            }

            if (clean.Length > MaxMessageChars)
            {
                clean = clean.Substring(0, MaxMessageChars - 3).TrimEnd() + "...";
            }

            var stamp = when.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture);
            var line = stamp + " " + clean;
            lock (_lock)
            {
                if (_events.Count >= MaxEvents)
                {
                    _events.RemoveAt(0);
                }

                _events.Add(line);
            }
        }

        public List<string> Copy()
        {
            lock (_lock)
            {
                return new List<string>(_events);
            }
        }

        public void Clear()
        {
            lock (_lock)
            {
                _events.Clear();
            }
        }
    }

    /// <summary>Every fact in one fault report. No Unity or game types are needed to fill it.</summary>
    public sealed class BugReportFacts
    {
        public string Reason = "report key";
        public string When = string.Empty;
        public string PluginVersion = string.Empty;

        public string SongTitle = string.Empty;
        public string SongArtist = string.Empty;
        public string AudioSource = string.Empty;
        public string Timing = string.Empty;

        public string Style = string.Empty;
        public string Size = string.Empty;

        public List<string> Settings = new List<string>();

        public string FrameProfile = string.Empty;

        /// <summary>Whole-mod budget line for the seven stages and the per-stage lines.</summary>
        public string StageBudget = string.Empty;
        public List<string> StageCosts = new List<string>();
        public string ClosedUi = string.Empty;

        /// <summary>The predictive model's last choice: cell, direction, confidence and why.</summary>
        public string Prediction = string.Empty;

        public int Placed;
        public int Refused;
        public int Split;
        public int Faded;
        public int Dropped;

        public List<string> Events = new List<string>();
    }

    /// <summary>
    /// Builds a plain text fault report with one section for each thing Thomas needs to see.
    /// The page is short enough to send as one file and easy to read by eye.
    /// </summary>
    public static class BugReport
    {
        public const string SectionSong = "== Song ==";
        public const string SectionLook = "== Look ==";
        public const string SectionSettings = "== Settings ==";
        public const string SectionProfile = "== Frame profile ==";
        public const string SectionPrediction = "== Prediction ==";
        public const string SectionStageCosts = "== Stage costs ==";
        public const string SectionCounts = "== Word counts ==";
        public const string SectionEvents = "== Events ==";

        public static string Build(BugReportFacts facts)
        {
            if (facts == null)
            {
                facts = new BugReportFacts();
            }

            var text = new StringBuilder(4096);
            var version = Clean(facts.PluginVersion);
            text.AppendLine("Liftoff Lyrics " + (version.Length > 0 ? version : "version not read") +
                            " - fault report");
            text.AppendLine("Written: " + Or(Clean(facts.When), "time not set") + ", " +
                            Or(Clean(facts.Reason), "report key"));

            text.AppendLine(SectionSong);
            text.AppendLine("Song: " + Or(Clean(facts.SongTitle), "none"));
            text.AppendLine("Artist: " + Or(Clean(facts.SongArtist), "none"));
            text.AppendLine("Audio source: " + Or(Clean(facts.AudioSource), "none"));
            text.AppendLine("Timing: " + Or(Clean(facts.Timing), "not found"));

            text.AppendLine(SectionLook);
            text.AppendLine("Style: " + Or(Clean(facts.Style), "none"));
            text.AppendLine("Size: " + Or(Clean(facts.Size), "none"));

            text.AppendLine(SectionSettings);
            var settings = facts.Settings ?? new List<string>();
            text.AppendLine("Settings: " + settings.Count.ToString(CultureInfo.InvariantCulture) +
                            " value(s)");
            for (var i = 0; i < settings.Count; i++)
            {
                var line = Clean(settings[i]);
                if (line.Length > 0)
                {
                    text.AppendLine(line);
                }
            }

            text.AppendLine(SectionProfile);
            text.AppendLine("Frame profile: " + Or(Clean(facts.FrameProfile), "off"));
            if (!string.IsNullOrEmpty(Clean(facts.StageBudget)))
            {
                text.AppendLine(Clean(facts.StageBudget));
            }

            text.AppendLine(SectionPrediction);
            var prediction = string.IsNullOrEmpty(facts.Prediction) ? new string[0] :
                facts.Prediction.Replace("\r", string.Empty).Split('\n');
            if (prediction.Length == 0)
            {
                text.AppendLine("Model: not started");
            }
            else
            {
                for (var i = 0; i < prediction.Length; i++)
                {
                    var line = Clean(prediction[i]);
                    if (line.Length > 0)
                    {
                        text.AppendLine(line);
                    }
                }
            }

            text.AppendLine(SectionStageCosts);
            text.AppendLine(Or(Clean(facts.StageBudget), "Stage budget: no reading"));
            var stageCosts = facts.StageCosts ?? new List<string>();
            for (var i = 0; i < stageCosts.Count; i++)
            {
                var line = Clean(stageCosts[i]);
                if (line.Length > 0)
                {
                    text.AppendLine(line);
                }
            }

            if (!string.IsNullOrEmpty(Clean(facts.ClosedUi)))
            {
                text.AppendLine(Clean(facts.ClosedUi));
            }

            text.AppendLine(SectionCounts);
            text.AppendLine("Placed: " + facts.Placed.ToString(CultureInfo.InvariantCulture));
            text.AppendLine("Refused: " + facts.Refused.ToString(CultureInfo.InvariantCulture));
            text.AppendLine("Split: " + facts.Split.ToString(CultureInfo.InvariantCulture));
            text.AppendLine("Faded: " + facts.Faded.ToString(CultureInfo.InvariantCulture));
            text.AppendLine("Dropped: " + facts.Dropped.ToString(CultureInfo.InvariantCulture));

            text.AppendLine(SectionEvents);
            var events = facts.Events ?? new List<string>();
            var shown = Math.Min(events.Count, ReportEventRing.MaxEvents);
            text.AppendLine("Events: " + shown.ToString(CultureInfo.InvariantCulture) +
                            " shown, last " + ReportEventRing.MaxEvents.ToString(CultureInfo.InvariantCulture) +
                            " at most");
            for (var i = events.Count - shown; i < events.Count; i++)
            {
                var line = Clean(events[i]);
                if (line.Length > 0)
                {
                    text.AppendLine(line);
                }
            }

            return text.ToString();
        }

        private static string Or(string value, string fallback)
        {
            return value.Length > 0 ? value : fallback;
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
    /// Writes reports in BepInEx\plugins\LiftoffLyrics\logs. Each file is capped, and only the
    /// last five reports stay. Every fault is caught: a failed report never stops the game.
    /// </summary>
    public sealed class BugReportWriter
    {
        public const string FilePrefix = "report-";
        public const int MaxBytes = 64 * 1024;
        public const int KeepFiles = 5;

        private readonly string _pluginFolder;

        public BugReportWriter(string pluginFolder)
        {
            _pluginFolder = pluginFolder ?? string.Empty;
        }

        public string Folder
        {
            get { return Path.Combine(_pluginFolder, "logs"); }
        }

        /// <summary>The report file name for a song and local time, safe on Windows.</summary>
        public static string FileNameFor(string song, DateTime when)
        {
            var name = Sanitize(song);
            if (name.Length == 0)
            {
                name = "no-song";
            }

            return FilePrefix + name + "-" +
                   when.ToString("yyyyMMdd-HHmmss-fff", CultureInfo.InvariantCulture) + ".txt";
        }

        public bool Write(BugReportFacts facts, string song, DateTime when, out string path,
            out string error)
        {
            path = null;
            error = null;
            try
            {
                var folder = Folder;
                Directory.CreateDirectory(folder);
                var text = Cap(BugReport.Build(facts), MaxBytes);
                var name = FileNameFor(song, when);
                var full = Path.Combine(folder, name);
                var baseName = Path.GetFileNameWithoutExtension(name);
                var number = 2;
                while (File.Exists(full))
                {
                    full = Path.Combine(folder, baseName + "-" +
                                                number.ToString(CultureInfo.InvariantCulture) + ".txt");
                    number++;
                }

                if (!FileResilience.WriteAtomic(full, text, out error))
                {
                    return false;
                }

                path = full;
                TrimOld(folder, KeepFiles);
                return true;
            }
            catch (Exception exception)
            {
                error = exception.Message;
                return false;
            }
        }

        /// <summary>Keep only the newest reports. Returns how many old files were removed.</summary>
        public static int TrimOld(string folder, int keep)
        {
            if (string.IsNullOrEmpty(folder) || keep < 1 || !Directory.Exists(folder))
            {
                return 0;
            }

            try
            {
                var files = Directory.GetFiles(folder, FilePrefix + "*.txt");
                if (files.Length <= keep)
                {
                    return 0;
                }

                Array.Sort(files, CompareOldestFirst);
                var remove = files.Length - keep;
                var removed = 0;
                for (var i = 0; i < remove; i++)
                {
                    try
                    {
                        File.Delete(files[i]);
                        removed++;
                    }
                    catch (Exception)
                    {
                        // A locked old report stays; the new report is still written.
                    }
                }

                return removed;
            }
            catch (Exception)
            {
                return 0;
            }
        }

        /// <summary>Cut a page to a byte cap without splitting a UTF-8 symbol.</summary>
        public static string Cap(string text, int maxBytes)
        {
            var raw = text ?? string.Empty;
            if (maxBytes < 1)
            {
                return string.Empty;
            }

            var bytes = Encoding.UTF8.GetBytes(raw);
            if (bytes.Length <= maxBytes)
            {
                return raw;
            }

            var marker = "\n[report cut at " + maxBytes.ToString(CultureInfo.InvariantCulture) +
                         " bytes]\n";
            var markerBytes = Encoding.UTF8.GetByteCount(marker);
            var limit = maxBytes - markerBytes;
            if (limit < 0)
            {
                return string.Empty;
            }

            var kept = new StringBuilder(raw.Length);
            var used = 0;
            for (var i = 0; i < raw.Length; i++)
            {
                var ch = raw[i];
                string piece;
                if (char.IsHighSurrogate(ch) && i + 1 < raw.Length && char.IsLowSurrogate(raw[i + 1]))
                {
                    piece = raw.Substring(i, 2);
                    i++;
                }
                else
                {
                    piece = ch.ToString();
                }

                var size = Encoding.UTF8.GetByteCount(piece);
                if (used + size > limit)
                {
                    break;
                }

                kept.Append(piece);
                used += size;
            }

            return kept + marker;
        }

        private static int CompareOldestFirst(string a, string b)
        {
            var left = File.GetLastWriteTimeUtc(a);
            var right = File.GetLastWriteTimeUtc(b);
            var byTime = left.CompareTo(right);
            if (byTime != 0)
            {
                return byTime;
            }

            return string.Compare(a, b, StringComparison.OrdinalIgnoreCase);
        }

        private static string Sanitize(string song)
        {
            if (string.IsNullOrEmpty(song))
            {
                return string.Empty;
            }

            var invalid = Path.GetInvalidFileNameChars();
            var builder = new StringBuilder(song.Length);
            var dash = false;
            for (var i = 0; i < song.Length && builder.Length < 48; i++)
            {
                var ch = song[i];
                var ok = true;
                for (var n = 0; n < invalid.Length; n++)
                {
                    if (ch == invalid[n])
                    {
                        ok = false;
                        break;
                    }
                }

                if (!ok || char.IsControl(ch))
                {
                    if (!dash && builder.Length > 0)
                    {
                        builder.Append('-');
                        dash = true;
                    }

                    continue;
                }

                if (char.IsWhiteSpace(ch))
                {
                    if (!dash && builder.Length > 0)
                    {
                        builder.Append('-');
                        dash = true;
                    }

                    continue;
                }

                builder.Append(ch);
                dash = false;
            }

            var clean = builder.ToString().Trim('-', '.', ' ');
            return clean;
        }
    }
}
