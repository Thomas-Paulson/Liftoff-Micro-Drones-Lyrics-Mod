using System;
using System.Globalization;
using System.IO;
using System.Text;

namespace LiftoffLyrics.Core
{
    /// <summary>Everything the one-key proof found.</summary>
    public sealed class ProofFacts
    {
        public string PluginVersion = string.Empty;
        public string CameraName = string.Empty;
        public string DrawPath = DrawPaths.Polling;
        public string WordPath = DrawPaths.None;

        public int DemoDrawn;
        public int DemoTotal = DemoTimeline.WordCount;
        public string DemoPath = string.Empty;

        /// <summary>Why the mesh path failed, when the demo drew nothing.</summary>
        public string MeshFailure = string.Empty;

        /// <summary>Why the Canvas path failed, when the demo drew nothing.</summary>
        public string CanvasFailure = string.Empty;

        public bool MediaReadOk;
        public string MediaValue = string.Empty;

        public bool ReportWrittenOk;
        public string ReportValue = string.Empty;

        /// <summary>Frames counted in the idle window (120 when valid; 0 fails closed).</summary>
        public int IdleFrames;

        /// <summary>Frames counted in the demo window (the whole demo when valid; 0 fails closed).</summary>
        public int DemoFrames;

        public double IdleAverageMs;
        public double DemoAverageMs;

        /// <summary>When set, the timing run is invalid and the reason is printed on all three frame lines.</summary>
        public string TimingInvalidReason = string.Empty;
    }

    /// <summary>
    /// The nine proof checks: the six 1.43.0 lines plus the three 1.44.0 frame timing
    /// lines. Each check line has PASS or FAIL and names the value it saw. The final line
    /// is one plain PASS or FAIL result for the whole proof. The same ten lines go into
    /// liftofflyrics-proof.txt, the report and the state JSON.
    /// </summary>
    public static class ProofReport
    {
        public const string FileName = "liftofflyrics-proof.txt";
        public const int CheckCount = 9;
        public const int LineCount = 10;

        public static string[] BuildLines(ProofFacts facts)
        {
            if (facts == null)
            {
                facts = new ProofFacts();
            }

            var lines = new string[LineCount];
            var version = Clean(facts.PluginVersion);
            var loaded = version.Length > 0;
            lines[0] = Line(loaded, "plugin loaded", loaded
                ? "Liftoff Lyrics " + version
                : "version not read");

            var camera = Clean(facts.CameraName);
            var cameraFound = camera.Length > 0;
            lines[1] = Line(cameraFound, "camera found", cameraFound
                ? "'" + camera + "'"
                : "no camera");

            var hookPath = DrawPaths.NormalizeHookPath(facts.DrawPath);
            var wordPath = DrawPaths.NormalizeWordPath(facts.WordPath);
            var pathSet = wordPath == DrawPaths.Mesh || wordPath == DrawPaths.Canvas;
            lines[2] = Line(pathSet, "draw path set",
                "drawPath " + hookPath + ", wordPath " + wordPath);

            var total = facts.DemoTotal > 0 ? facts.DemoTotal : DemoTimeline.WordCount;
            var drawn = Math.Max(0, Math.Min(facts.DemoDrawn, total));
            var wordsOk = total > 0 && drawn >= total;
            var usedPath = Clean(facts.DemoPath);
            if (usedPath.Length == 0)
            {
                usedPath = wordPath == DrawPaths.None ? "no draw path" : wordPath;
            }

            string wordsValue;
            if (wordsOk)
            {
                wordsValue = drawn.ToString(CultureInfo.InvariantCulture) + "/" +
                             total.ToString(CultureInfo.InvariantCulture) + " drawn with " + usedPath;
            }
            else
            {
                var reasons = "mesh: " + Or(facts.MeshFailure, "not reported") +
                              "; canvas: " + Or(facts.CanvasFailure, "not reported");
                if (drawn == 0)
                {
                    wordsValue = "0/" + total.ToString(CultureInfo.InvariantCulture) + "; " + reasons;
                }
                else
                {
                    wordsValue = drawn.ToString(CultureInfo.InvariantCulture) + "/" +
                                 total.ToString(CultureInfo.InvariantCulture) + " drawn with " + usedPath +
                                 "; " + reasons;
                }
            }

            lines[3] = Line(wordsOk, "words drawn from the demo", wordsValue);
            lines[4] = Line(facts.MediaReadOk, "media session read",
                Or(facts.MediaValue, facts.MediaReadOk ? "reader ready" : "not read"));
            lines[5] = Line(facts.ReportWrittenOk, "report written",
                Or(facts.ReportValue, facts.ReportWrittenOk
                    ? RunReport.FileName + " and " + RunState.FileName
                    : "not written"));

            // 1.44.0: frame timing. The idle line and the demo line record valid samples;
            // the delta line passes only when the demo minus idle is at or below 0.30 ms.
            var invalid = Clean(facts.TimingInvalidReason);
            if (invalid.Length == 0 && facts.IdleFrames != ProofSession.IdleFrameCount)
            {
                invalid = "idle window had " + facts.IdleFrames.ToString(CultureInfo.InvariantCulture) +
                          " of " + ProofSession.IdleFrameCount.ToString(CultureInfo.InvariantCulture) +
                          " frames";
            }

            if (invalid.Length == 0 && facts.DemoFrames <= 0)
            {
                invalid = "no demo frames were measured";
            }

            if (invalid.Length > 0)
            {
                lines[6] = "FAIL  frame: idle invalid: " + invalid;
                lines[7] = "FAIL  frame: demo invalid: " + invalid;
                lines[8] = "FAIL  frame: delta invalid: " + invalid;
            }
            else
            {
                // Round the two printed averages to 0.01 ms once, subtract those printed
                // numbers, then decide PASS/FAIL on the same printed delta. The lines can
                // never show a number that contradicts their own verdict.
                var idleMs = ProofSession.RoundedMs(facts.IdleAverageMs);
                var demoMs = ProofSession.RoundedMs(facts.DemoAverageMs);
                var delta = ProofSession.RoundedMs(demoMs - idleMs);
                lines[6] = "PASS  frame: idle " + Ms(idleMs) +
                           " ms avg over " + ProofSession.IdleFrameCount.ToString(CultureInfo.InvariantCulture) +
                           " frames";
                lines[7] = "PASS  frame: demo " + Ms(demoMs) +
                           " ms avg over the demo";
                var pass = ProofSession.FramePassFor(false, facts.IdleFrames, facts.DemoFrames, delta);
                lines[8] = (pass ? "PASS  " : "FAIL  ") + "frame: delta " + Ms(delta) + " ms";
            }

            var failed = 0;
            for (var i = 0; i < CheckCount; i++)
            {
                if (!lines[i].StartsWith("PASS  ", StringComparison.Ordinal))
                {
                    failed++;
                }
            }

            lines[CheckCount] = ResultLine(failed == 0, failed);
            return lines;
        }

        /// <summary>The plain final line, made for a screenshot: PASS or FAIL in words.</summary>
        public static string ResultLine(bool passed, int failedChecks)
        {
            if (passed)
            {
                return "PASS  demo proof: all " + CheckCount.ToString(CultureInfo.InvariantCulture) +
                       " checks passed";
            }

            var failed = failedChecks < 1 ? 1 : (failedChecks > CheckCount ? CheckCount : failedChecks);
            return "FAIL  demo proof: " + failed.ToString(CultureInfo.InvariantCulture) +
                   " of " + CheckCount.ToString(CultureInfo.InvariantCulture) + " checks failed";
        }

        public static string Build(ProofFacts facts)
        {
            var lines = BuildLines(facts);
            var text = new StringBuilder(512);
            for (var i = 0; i < lines.Length; i++)
            {
                text.AppendLine(lines[i]);
            }

            return text.ToString();
        }

        private static string Line(bool ok, string name, string value)
        {
            return (ok ? "PASS  " : "FAIL  ") + name + ": " + Clean(value);
        }

        private static string Ms(double value)
        {
            return value.ToString("0.00", CultureInfo.InvariantCulture);
        }

        private static string Or(string value, string fallback)
        {
            var clean = Clean(value);
            return clean.Length > 0 ? clean : fallback;
        }

        private static string Clean(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }

            var clean = value.Replace('\r', ' ').Replace('\n', ' ').Trim();
            if (clean.Length > 240)
            {
                clean = clean.Substring(0, 240).TrimEnd() + "...";
            }

            return clean;
        }
    }

    /// <summary>Writes liftofflyrics-proof.txt beside the report. Never throws.</summary>
    public sealed class ProofReportWriter
    {
        private readonly string _folder;

        public ProofReportWriter(string folder)
        {
            _folder = folder ?? string.Empty;
        }

        public string PathName
        {
            get { return Path.Combine(_folder, ProofReport.FileName); }
        }

        public bool Write(ProofFacts facts, out string error)
        {
            return WriteLines(ProofReport.BuildLines(facts), out error);
        }

        public bool WriteLines(string[] lines, out string error)
        {
            error = null;
            try
            {
                var path = PathName;
                var text = new StringBuilder(512);
                var count = lines != null ? lines.Length : 0;
                for (var i = 0; i < count; i++)
                {
                    text.AppendLine(lines[i] ?? string.Empty);
                }

                return FileResilience.WriteAtomic(path, text.ToString(), out error);
            }
            catch (Exception exception)
            {
                error = exception.Message;
                return false;
            }
        }
    }
}
