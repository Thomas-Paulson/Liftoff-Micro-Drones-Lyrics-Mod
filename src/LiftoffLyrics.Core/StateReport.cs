using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace LiftoffLyrics.Core
{
    /// <summary>Where the lyric set in use came from, in the four words the state file uses.</summary>
    public static class StateLyricSources
    {
        public const string Cache = "cache";
        public const string Online = "online";
        public const string File = "file";
        public const string None = "none";

        public static string Normalize(string value)
        {
            if (string.Equals(value, Cache, StringComparison.OrdinalIgnoreCase)) return Cache;
            if (string.Equals(value, Online, StringComparison.OrdinalIgnoreCase)) return Online;
            if (string.Equals(value, File, StringComparison.OrdinalIgnoreCase)) return File;
            return None;
        }
    }

    /// <summary>
    /// Every fact in liftofflyrics-state.json. The game fills this in; the builder has no
    /// Unity, so the whole file is proved offline.
    /// </summary>
    public sealed class RunStateFacts
    {
        public string WrittenAt = string.Empty;
        public string Reason = string.Empty;

        /// <summary>What the media reader saw, not what a lyric file says.</summary>
        public string SongTitle = string.Empty;
        public string SongArtist = string.Empty;

        /// <summary>cache, online, file or none.</summary>
        public string LyricSource = StateLyricSources.None;

        public int TimedLineCount;
        public int CurrentLineIndex = -1;
        public int PiecesDrawnLastFrame;
        public long PiecesDrawnTotal;

        /// <summary>Game time in seconds of the last frame with a piece drawn, or -1.</summary>
        public double LastDrawTime = -1.0;

        public double CameraPosX;
        public double CameraPosY;
        public double CameraPosZ;
        public double CameraRotX;
        public double CameraRotY;
        public double CameraRotZ;
        public double CameraRotW = 1.0;

        /// <summary>Text scale in use (metres per text unit).</summary>
        public double Scale;

        /// <summary>The camera's own transform scale.</summary>
        public double CameraScale = 1.0;

        /// <summary>Metres from the camera to the nearest piece drawn, or -1 when none.</summary>
        public double Distance = -1.0;

        /// <summary>The camera near clip plane, or -1 when no camera is known yet.</summary>
        public double NearPlane = -1.0;

        public string ShaderName = string.Empty;
        public string MaterialName = string.Empty;

        /// <summary>polling or patched: how the camera and song are read.</summary>
        public string DrawPath = DrawPaths.Polling;

        /// <summary>mesh, canvas or none: which draw path drew the words.</summary>
        public string WordPath = DrawPaths.None;

        /// <summary>Exactly one PASS or NOT FOUND line per Harmony hook.</summary>
        public List<string> HarmonyHooks = new List<string>();

        /// <summary>selftest: drawn: mesh, selftest: drawn: canvas or selftest: failed: &lt;reason&gt;.</summary>
        public string SelfTest = string.Empty;

        /// <summary>The six proof lines written by the proof key, or empty before a proof run.</summary>
        public List<string> ProofLines = new List<string>();
    }

    /// <summary>Builds the small, plain JSON state file written next to the report on F7.</summary>
    public static class RunState
    {
        public const string FileName = "liftofflyrics-state.json";
        public const string Schema = "liftofflyrics-state-v1";

        public static string Build(RunStateFacts facts)
        {
            if (facts == null)
            {
                facts = new RunStateFacts();
            }

            var text = new StringBuilder(1024);
            text.AppendLine("{");
            Line(text, "schema", Schema, true);
            Line(text, "writtenAt", Clean(facts.WrittenAt), true);
            Line(text, "reason", Clean(facts.Reason), true);
            Line(text, "drawPath", DrawPaths.NormalizeHookPath(facts.DrawPath), true);
            Line(text, "wordPath", DrawPaths.NormalizeWordPath(facts.WordPath), true);
            Line(text, "songTitle", OrNone(facts.SongTitle), true);
            Line(text, "songArtist", OrNone(facts.SongArtist), true);
            Line(text, "lyricSource", StateLyricSources.Normalize(facts.LyricSource), true);
            NumberLine(text, "timedLineCount", facts.TimedLineCount, true);
            NumberLine(text, "currentLineIndex", facts.CurrentLineIndex, true);
            NumberLine(text, "piecesDrawnLastFrame", facts.PiecesDrawnLastFrame, true);
            NumberLine(text, "piecesDrawnTotal", facts.PiecesDrawnTotal, true);
            DoubleLine(text, "lastDrawTime", facts.LastDrawTime, true);

            text.Append("  \"cameraPosition\": { \"x\": ")
                .Append(Number(facts.CameraPosX))
                .Append(", \"y\": ").Append(Number(facts.CameraPosY))
                .Append(", \"z\": ").Append(Number(facts.CameraPosZ))
                .AppendLine(" },");
            text.Append("  \"cameraRotation\": { \"x\": ")
                .Append(Number(facts.CameraRotX))
                .Append(", \"y\": ").Append(Number(facts.CameraRotY))
                .Append(", \"z\": ").Append(Number(facts.CameraRotZ))
                .Append(", \"w\": ").Append(Number(facts.CameraRotW))
                .AppendLine(" },");

            DoubleLine(text, "scale", facts.Scale, true);
            DoubleLine(text, "cameraScale", facts.CameraScale, true);
            DoubleLine(text, "distance", facts.Distance, true);
            DoubleLine(text, "nearPlane", facts.NearPlane, true);
            Line(text, "shaderName", OrNone(facts.ShaderName), true);
            Line(text, "materialName", OrNone(facts.MaterialName), true);
            Line(text, "selftest", OrNone(facts.SelfTest), true);

            text.AppendLine("  \"proof\": [");
            if (facts.ProofLines == null || facts.ProofLines.Count == 0)
            {
                text.AppendLine("    " + Quote("NOT RUN  proof: press the proof key to run the demo proof"));
            }
            else
            {
                for (var i = 0; i < facts.ProofLines.Count; i++)
                {
                    text.Append("    ").Append(Quote(OrNone(facts.ProofLines[i])));
                    text.AppendLine(i + 1 < facts.ProofLines.Count ? "," : string.Empty);
                }
            }

            text.AppendLine("  ],");
            text.AppendLine("  \"harmonyHooks\": [");
            var hooks = facts.HarmonyHooks;
            if (hooks == null || hooks.Count == 0)
            {
                text.AppendLine("    " + Quote("NOT FOUND  Hook targets were not checked"));
            }
            else
            {
                for (var i = 0; i < hooks.Count; i++)
                {
                    text.Append("    ").Append(Quote(OrNone(hooks[i])));
                    text.AppendLine(i + 1 < hooks.Count ? "," : string.Empty);
                }
            }

            text.AppendLine("  ]");
            text.AppendLine("}");
            return text.ToString();
        }

        private static void Line(StringBuilder text, string key, string value, bool comma)
        {
            text.Append("  ").Append(Quote(key)).Append(": ").Append(Quote(value ?? string.Empty));
            text.AppendLine(comma ? "," : string.Empty);
        }

        private static void NumberLine(StringBuilder text, string key, long value, bool comma)
        {
            text.Append("  ").Append(Quote(key)).Append(": ")
                .Append(value.ToString(CultureInfo.InvariantCulture));
            text.AppendLine(comma ? "," : string.Empty);
        }

        private static void DoubleLine(StringBuilder text, string key, double value, bool comma)
        {
            text.Append("  ").Append(Quote(key)).Append(": ").Append(Number(value));
            text.AppendLine(comma ? "," : string.Empty);
        }

        private static string Number(double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
            {
                return "0";
            }

            return value.ToString("0.######", CultureInfo.InvariantCulture);
        }

        private static string Quote(string value)
        {
            var text = new StringBuilder((value ?? string.Empty).Length + 2);
            text.Append('"');
            var raw = value ?? string.Empty;
            for (var i = 0; i < raw.Length; i++)
            {
                var ch = raw[i];
                switch (ch)
                {
                    case '"':
                        text.Append("\\\"");
                        break;
                    case '\\':
                        text.Append("\\\\");
                        break;
                    case '\b':
                        text.Append("\\b");
                        break;
                    case '\f':
                        text.Append("\\f");
                        break;
                    case '\n':
                        text.Append("\\n");
                        break;
                    case '\r':
                        text.Append("\\r");
                        break;
                    case '\t':
                        text.Append("\\t");
                        break;
                    default:
                        if (ch < ' ')
                        {
                            text.Append("\\u").Append(((int)ch).ToString("x4", CultureInfo.InvariantCulture));
                        }
                        else
                        {
                            text.Append(ch);
                        }

                        break;
                }
            }

            text.Append('"');
            return text.ToString();
        }

        private static string OrNone(string value)
        {
            var clean = Clean(value);
            return clean.Length > 0 ? clean : "none";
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

    /// <summary>Writes liftofflyrics-state.json next to the report. Never throws.</summary>
    public sealed class RunStateWriter
    {
        private readonly string _folder;

        public RunStateWriter(string folder)
        {
            _folder = folder ?? string.Empty;
        }

        public string PathName
        {
            get { return Path.Combine(_folder, RunState.FileName); }
        }

        public bool Write(RunStateFacts facts, out string error)
        {
            error = null;
            try
            {
                var text = RunState.Build(facts);
                var path = PathName;
                return FileResilience.WriteAtomic(path, text, out error);
            }
            catch (Exception exception)
            {
                error = exception.Message;
                return false;
            }
        }
    }
}
