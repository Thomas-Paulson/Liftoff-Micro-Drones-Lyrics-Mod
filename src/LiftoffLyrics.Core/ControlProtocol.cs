using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace LiftoffLyrics.Core
{
    /// <summary>One request from the desktop control app to the mod.</summary>
    public sealed class ControlCommand
    {
        public int Protocol = ControlProtocol.ProtocolVersion;
        public string Action = string.Empty;
        public string Key = string.Empty;
        public string Value = string.Empty;
    }

    /// <summary>What the mod writes for the desktop app. It carries no secrets.</summary>
    public sealed class ControlStatus
    {
        public int Protocol = ControlProtocol.ProtocolVersion;
        public string Version = string.Empty;
        public double UpdatedUnix;
        public string Song = string.Empty;
        public string Source = string.Empty;
        public string SourceDetail = string.Empty;
        public bool HasPosition;
        public double Position = -1.0;
        public double Duration;
        public bool Playing;
        public string LyricLine = string.Empty;
        public bool WatcherRunning;
        public bool Listening;
        public string OffsetLabel = "0.0 s";
        public string OffsetStatus = string.Empty;
        public string Colour = string.Empty;
        public string Preset = string.Empty;
        public double WordHeight = ControlSettings.WordHeightDefault;
        public int MaxVisibleWords = ControlSettings.MaxVisibleWordsDefault;
        public double MaxDistance = ControlSettings.MaxDistanceDefault;
        public double FadeOut = ControlSettings.FadeOutDefault;
        public string LookQuality = ControlSettings.LookQualityDefault;
        public bool Plate = true;
        public bool Shadow = true;
        public double TubeThickness = ControlSettings.TubeThicknessDefault;
        public double GlowStrength = ControlSettings.GlowStrengthDefault;
        public bool HudDocking = true;
        public bool OcclusionDocking = true;
        public bool DebugPanel;
        public bool PlacementOverlay;
        public bool GhostLine;

        // Optional additive fields. They leave protocol 1 and every existing key unchanged.
        public string LastError = string.Empty;
        public string StatusMessage = string.Empty;
        public string TimingMode = string.Empty;
        public string OffsetHint = string.Empty;
        public string OffsetNotice = string.Empty;
        // 1.143.0: additive optional fields for the word style, the text mode and the surface turn.
        public string Style = string.Empty;
        public string Mode = string.Empty;
        public bool SurfaceFacesPlayer;
        // 1.153.0 emphasis look: additive optional fields, safe defaults when absent.
        public bool EmphasisColour = ControlSettings.EmphasisColourDefault;
        public bool MostRecentColour = ControlSettings.MostRecentColourDefault;
        // 1.157.0 physical sign style: additive optional field. Empty or bad reads as Neon.
        public string SignStyle = string.Empty;
    }

    /// <summary>
    /// The file protocol between the desktop app and the mod. Files live under
    /// &lt;plugin folder&gt;\control\: commands are one .cmd file each in commands\, and the
    /// mod writes status.txt in the control folder. Every value is a plain key=value line.
    /// A missing or half-written file is ignored on both sides.
    /// </summary>
    public static class ControlProtocol
    {
        public const int ProtocolVersion = 1;
        public const string FolderName = "control";
        public const string CommandsFolderName = "commands";
        public const string StatusFileName = "status.txt";
        public const string CommandExtension = ".cmd";
        public const double StatusStaleSeconds = 2.5;

        public const string PreviousSong = "previous_song";
        public const string NextSong = "next_song";
        public const string PlayPause = "play_pause";
        public const string NextPlaylist = "next_playlist";
        public const string StartListening = "start_listening";
        public const string StopListening = "stop_listening";
        public const string Nudge = "nudge";
        public const string SaveOffset = "save_offset";
        public const string ResetOffset = "reset_offset";
        public const string AlignHere = "align_here";
        public const string NextColour = "next_colour";
        public const string Preset = "preset";
        public const string SelfTest = "self_test";
        public const string Set = "set";

        private static readonly string[] Actions =
        {
            PreviousSong, NextSong, PlayPause, NextPlaylist, StartListening, StopListening,
            Nudge, SaveOffset, ResetOffset, AlignHere, NextColour, Preset, SelfTest, Set
        };

        private static readonly string[] StatusKeys =
        {
            "version", "updated_unix", "song", "source", "source_detail", "has_position",
            "position", "duration", "playing", "lyric_line", "watcher_running", "listening",
            "offset_label", "offset_status", "colour", "preset", "word_height",
            "max_visible_words", "max_distance", "fade_out", "look_quality", "plate",
            "shadow", "tube_thickness", "glow_strength", "hud_docking", "occlusion_docking",
            "debug_panel", "placement_overlay", "ghost_line"
        };

        public static bool IsKnownAction(string action)
        {
            for (var i = 0; i < Actions.Length; i++)
            {
                if (string.Equals(Actions[i], action, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        public static string FormatCommand(ControlCommand command)
        {
            if (command == null)
            {
                return string.Empty;
            }

            var sb = new StringBuilder();
            sb.Append("protocol=").Append(ProtocolVersion).Append('\n');
            sb.Append("action=").Append(Clean(command.Action)).Append('\n');
            if (!string.IsNullOrEmpty(command.Key))
            {
                sb.Append("key=").Append(Clean(command.Key)).Append('\n');
            }

            if (!string.IsNullOrEmpty(command.Value))
            {
                sb.Append("value=").Append(Clean(command.Value)).Append('\n');
            }

            return sb.ToString();
        }

        public static bool TryParseCommand(string text, out ControlCommand command, out string problem)
        {
            command = null;
            problem = string.Empty;
            Dictionary<string, string> map;
            if (!TryReadMap(text, out map, out problem))
            {
                return false;
            }

            var protocol = 0;
            if (!map.TryGetValue("protocol", out var protocolText) ||
                !int.TryParse(protocolText, NumberStyles.Integer, CultureInfo.InvariantCulture, out protocol))
            {
                problem = "missing protocol";
                return false;
            }

            if (protocol != ProtocolVersion)
            {
                problem = "unsupported protocol " + protocol.ToString(CultureInfo.InvariantCulture);
                return false;
            }

            string action;
            if (!map.TryGetValue("action", out action) || !IsKnownAction(action))
            {
                problem = "unknown action";
                return false;
            }

            var parsed = new ControlCommand { Protocol = protocol, Action = action };
            map.TryGetValue("key", out parsed.Key);
            map.TryGetValue("value", out parsed.Value);
            parsed.Key = parsed.Key ?? string.Empty;
            parsed.Value = parsed.Value ?? string.Empty;

            if (string.Equals(action, Set, StringComparison.Ordinal) &&
                (parsed.Key.Length == 0 || parsed.Value.Length == 0))
            {
                problem = "set needs key and value";
                return false;
            }

            if ((string.Equals(action, Nudge, StringComparison.Ordinal) ||
                 string.Equals(action, Preset, StringComparison.Ordinal)) &&
                parsed.Value.Length == 0)
            {
                problem = action + " needs a value";
                return false;
            }

            if (string.Equals(action, Nudge, StringComparison.Ordinal))
            {
                double seconds;
                if (!ControlSettings.TryParseNudge(parsed.Value, out seconds))
                {
                    problem = "nudge value is out of range";
                    return false;
                }
            }
            else if (string.Equals(action, Preset, StringComparison.Ordinal))
            {
                string name;
                if (!ControlSettings.TryParsePreset(parsed.Value, out name))
                {
                    problem = "unknown preset";
                    return false;
                }
            }
            else if (string.Equals(action, Set, StringComparison.Ordinal))
            {
                ControlSetting setting;
                if (!ControlSettings.TryParseSet(parsed.Key, parsed.Value, out setting, out problem))
                {
                    return false;
                }
            }

            command = parsed;
            return true;
        }

        public static string FormatStatus(ControlStatus status)
        {
            if (status == null)
            {
                return string.Empty;
            }

            var sb = new StringBuilder(1024);
            FormatStatus(status, sb);
            return sb.ToString();
        }

        /// <summary>
        /// Write the status into a reusable builder. The output is byte for byte the same as
        /// FormatStatus(status), with no per-field clean strings. 1.71.0.
        /// </summary>
        public static void FormatStatus(ControlStatus status, StringBuilder sb)
        {
            if (sb == null)
            {
                return;
            }

            sb.Length = 0;
            if (status == null)
            {
                return;
            }

            Line(sb, "protocol", ProtocolVersion.ToString(CultureInfo.InvariantCulture));
            LineClean(sb, "version", status.Version);
            Line(sb, "updated_unix", status.UpdatedUnix.ToString("0.000", CultureInfo.InvariantCulture));
            LineClean(sb, "song", status.Song);
            LineClean(sb, "source", status.Source);
            LineClean(sb, "source_detail", status.SourceDetail);
            Line(sb, "has_position", BoolText(status.HasPosition));
            Line(sb, "position", status.Position.ToString("0.000", CultureInfo.InvariantCulture));
            Line(sb, "duration", status.Duration.ToString("0.000", CultureInfo.InvariantCulture));
            Line(sb, "playing", BoolText(status.Playing));
            LineClean(sb, "lyric_line", status.LyricLine);
            Line(sb, "watcher_running", BoolText(status.WatcherRunning));
            Line(sb, "listening", BoolText(status.Listening));
            LineClean(sb, "offset_label", status.OffsetLabel);
            LineClean(sb, "offset_status", status.OffsetStatus);
            LineClean(sb, "colour", status.Colour);
            LineClean(sb, "preset", status.Preset);
            Line(sb, "word_height", status.WordHeight.ToString("0.00", CultureInfo.InvariantCulture));
            Line(sb, "max_visible_words", status.MaxVisibleWords.ToString(CultureInfo.InvariantCulture));
            Line(sb, "max_distance", status.MaxDistance.ToString("0.0", CultureInfo.InvariantCulture));
            Line(sb, "fade_out", status.FadeOut.ToString("0.00", CultureInfo.InvariantCulture));
            LineClean(sb, "look_quality", status.LookQuality);
            Line(sb, "plate", BoolText(status.Plate));
            Line(sb, "shadow", BoolText(status.Shadow));
            Line(sb, "tube_thickness", status.TubeThickness.ToString("0.000", CultureInfo.InvariantCulture));
            Line(sb, "glow_strength", status.GlowStrength.ToString("0.00", CultureInfo.InvariantCulture));
            Line(sb, "hud_docking", BoolText(status.HudDocking));
            Line(sb, "occlusion_docking", BoolText(status.OcclusionDocking));
            Line(sb, "debug_panel", BoolText(status.DebugPanel));
            Line(sb, "placement_overlay", BoolText(status.PlacementOverlay));
            Line(sb, "ghost_line", BoolText(status.GhostLine));
            // Additive optional keys: an older parser ignores them; a new parser accepts
            // an older status file without them.
            LineClean(sb, "last_error", status.LastError);
            LineClean(sb, "status_message", status.StatusMessage);
            LineClean(sb, "timing_mode", status.TimingMode);
            LineClean(sb, "offset_hint", status.OffsetHint);
            LineClean(sb, "offset_notice", status.OffsetNotice);
            LineClean(sb, "style", status.Style);
            LineClean(sb, "mode", status.Mode);
            Line(sb, "surface_faces_player", BoolText(status.SurfaceFacesPlayer));
            Line(sb, "emphasis_colour", BoolText(status.EmphasisColour));
            Line(sb, "most_recent_colour", BoolText(status.MostRecentColour));
            LineClean(sb, "sign_style", status.SignStyle);
        }

        public static bool TryParseStatus(string text, out ControlStatus status, out string problem)
        {
            status = null;
            problem = string.Empty;
            Dictionary<string, string> map;
            if (!TryReadMap(text, out map, out problem))
            {
                return false;
            }

            var protocol = 0;
            if (!map.TryGetValue("protocol", out var protocolText) ||
                !int.TryParse(protocolText, NumberStyles.Integer, CultureInfo.InvariantCulture, out protocol) ||
                protocol != ProtocolVersion)
            {
                problem = "missing or wrong protocol";
                return false;
            }

            for (var i = 0; i < StatusKeys.Length; i++)
            {
                if (!map.ContainsKey(StatusKeys[i]))
                {
                    problem = "missing " + StatusKeys[i];
                    return false;
                }
            }

            var parsed = new ControlStatus { Protocol = protocol };
            parsed.Version = Value(map, "version");
            parsed.UpdatedUnix = SafeUpdated(Double(map, "updated_unix"));
            parsed.Song = Value(map, "song");
            parsed.Source = Value(map, "source");
            parsed.SourceDetail = Value(map, "source_detail");
            parsed.HasPosition = Bool(map, "has_position");
            parsed.Position = SafePosition(Double(map, "position"));
            parsed.Duration = SafeDuration(Double(map, "duration"));
            if (parsed.HasPosition && parsed.Position < 0.0)
            {
                parsed.HasPosition = false;
                parsed.Position = -1.0;
            }

            parsed.Playing = Bool(map, "playing");
            parsed.LyricLine = Value(map, "lyric_line");
            parsed.WatcherRunning = Bool(map, "watcher_running");
            parsed.Listening = Bool(map, "listening");
            parsed.OffsetLabel = Value(map, "offset_label");
            parsed.OffsetStatus = Value(map, "offset_status");
            parsed.Colour = Value(map, "colour");
            parsed.Preset = Value(map, "preset");
            parsed.WordHeight = SafeRange(Double(map, "word_height"),
                ControlSettings.WordHeightMin, ControlSettings.WordHeightMax,
                ControlSettings.WordHeightDefault);
            parsed.MaxVisibleWords = SafeInt(Int(map, "max_visible_words"),
                ControlSettings.MaxVisibleWordsMin, ControlSettings.MaxVisibleWordsMax,
                ControlSettings.MaxVisibleWordsDefault);
            parsed.MaxDistance = SafeRange(Double(map, "max_distance"),
                ControlSettings.MaxDistanceMin, ControlSettings.MaxDistanceMax,
                ControlSettings.MaxDistanceDefault);
            parsed.FadeOut = SafeRange(Double(map, "fade_out"),
                ControlSettings.FadeOutMin, ControlSettings.FadeOutMax,
                ControlSettings.FadeOutDefault);
            parsed.LookQuality = Value(map, "look_quality");
            parsed.Plate = Bool(map, "plate");
            parsed.Shadow = Bool(map, "shadow");
            parsed.TubeThickness = SafeRange(Double(map, "tube_thickness"),
                ControlSettings.TubeThicknessMin, ControlSettings.TubeThicknessMax,
                ControlSettings.TubeThicknessDefault);
            parsed.GlowStrength = SafeRange(Double(map, "glow_strength"),
                ControlSettings.GlowStrengthMin, ControlSettings.GlowStrengthMax,
                ControlSettings.GlowStrengthDefault);
            parsed.HudDocking = Bool(map, "hud_docking");
            parsed.OcclusionDocking = Bool(map, "occlusion_docking");
            parsed.DebugPanel = Bool(map, "debug_panel");
            parsed.PlacementOverlay = Bool(map, "placement_overlay");
            parsed.GhostLine = Bool(map, "ghost_line");
            parsed.LastError = Value(map, "last_error");
            parsed.StatusMessage = Value(map, "status_message");
            parsed.TimingMode = Value(map, "timing_mode");
            parsed.OffsetHint = Value(map, "offset_hint");
            parsed.OffsetNotice = Value(map, "offset_notice");
            parsed.Style = Value(map, "style");
            parsed.Mode = Value(map, "mode");
            parsed.SurfaceFacesPlayer = Bool(map, "surface_faces_player");
            // Optional additive keys: an older status file without them uses the defaults.
            parsed.EmphasisColour = BoolOr(map, "emphasis_colour",
                ControlSettings.EmphasisColourDefault);
            parsed.MostRecentColour = BoolOr(map, "most_recent_colour",
                ControlSettings.MostRecentColourDefault);
            // 1.157.0: absent or bad falls back to the current look, Neon.
            parsed.SignStyle = SignStyles.Name(SignStyles.ParseOrDefault(Value(map, "sign_style")));
            status = parsed;
            return true;
        }

        private static bool TryReadMap(string text, out Dictionary<string, string> map, out string problem)
        {
            map = new Dictionary<string, string>(StringComparer.Ordinal);
            problem = string.Empty;
            if (string.IsNullOrEmpty(text))
            {
                problem = "empty file";
                return false;
            }

            if (text.Length > 65536)
            {
                problem = "file is too large";
                return false;
            }

            for (var i = 0; i < text.Length; i++)
            {
                var ch = text[i];
                if (ch == '\0' || (ch < ' ' && ch != '\r' && ch != '\n' && ch != '\t'))
                {
                    problem = "file has broken characters";
                    return false;
                }
            }

            var lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            var any = false;
            for (var i = 0; i < lines.Length; i++)
            {
                var line = lines[i].Trim();
                if (line.Length == 0)
                {
                    continue;
                }

                var at = line.IndexOf('=');
                if (at <= 0)
                {
                    problem = "bad line " + (i + 1).ToString(CultureInfo.InvariantCulture);
                    return false;
                }

                var key = line.Substring(0, at).Trim();
                var value = line.Substring(at + 1).Trim();
                if (key.Length == 0)
                {
                    problem = "bad line " + (i + 1).ToString(CultureInfo.InvariantCulture);
                    return false;
                }

                map[key] = value;
                any = true;
            }

            if (!any)
            {
                problem = "no keys";
                return false;
            }

            return true;
        }

        private static void Line(StringBuilder sb, string key, string value)
        {
            sb.Append(key).Append('=').Append(value).Append('\n');
        }

        /// <summary>Same text as Line(sb, key, Clean(value)), written without a temp string.</summary>
        private static void LineClean(StringBuilder sb, string key, string value)
        {
            sb.Append(key).Append('=');
            if (!string.IsNullOrEmpty(value))
            {
                var start = 0;
                var end = value.Length;
                while (start < end && char.IsWhiteSpace(value[start]))
                {
                    start++;
                }

                while (end > start && char.IsWhiteSpace(value[end - 1]))
                {
                    end--;
                }

                var written = 0;
                for (var i = start; i < end && written < 300; i++, written++)
                {
                    var c = value[i];
                    sb.Append(c == '\r' || c == '\n' || c == '\t' ? ' ' : c);
                }
            }

            sb.Append('\n');
        }

        private static string BoolText(bool value)
        {
            return value ? "on" : "off";
        }

        private static string Clean(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }

            var sb = new StringBuilder(value.Length);
            for (var i = 0; i < value.Length; i++)
            {
                var c = value[i];
                sb.Append(c == '\r' || c == '\n' || c == '\t' ? ' ' : c);
            }

            var clean = sb.ToString().Trim();
            if (clean.Length > 300)
            {
                clean = clean.Substring(0, 300);
            }

            return clean;
        }

        private static string Value(Dictionary<string, string> map, string key)
        {
            string value;
            return map.TryGetValue(key, out value) ? value : string.Empty;
        }

        private static double Double(Dictionary<string, string> map, string key)
        {
            double value;
            return double.TryParse(Value(map, key), NumberStyles.Float, CultureInfo.InvariantCulture, out value) &&
                   !double.IsNaN(value) && !double.IsInfinity(value)
                ? value
                : 0.0;
        }

        private static int Int(Dictionary<string, string> map, string key)
        {
            int value;
            return int.TryParse(Value(map, key), NumberStyles.Integer, CultureInfo.InvariantCulture, out value)
                ? value
                : 0;
        }

        private static double SafeUpdated(double value)
        {
            return value < 0.0 || value > 1000000000000.0 ? 0.0 : value;
        }

        private static double SafePosition(double value)
        {
            return value < -1.0 || value > 1000000000.0 ? -1.0 : value;
        }

        private static double SafeDuration(double value)
        {
            return value < 0.0 || value > 1000000000.0 ? 0.0 : value;
        }

        private static double SafeRange(double value, double min, double max, double fallback)
        {
            if (double.IsNaN(value) || double.IsInfinity(value) || value < min || value > max)
            {
                return fallback;
            }

            return value;
        }

        private static int SafeInt(int value, int min, int max, int fallback)
        {
            return value < min || value > max ? fallback : value;
        }

        private static bool Bool(Dictionary<string, string> map, string key)
        {
            var value = Value(map, key);
            return string.Equals(value, "on", StringComparison.OrdinalIgnoreCase) || value == "1" ||
                   string.Equals(value, "true", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>A missing or unreadable optional bool uses its safe default.</summary>
        private static bool BoolOr(Dictionary<string, string> map, string key, bool fallback)
        {
            string raw;
            if (!map.TryGetValue(key, out raw))
            {
                return fallback;
            }

            bool value;
            return ControlSettings.TryParseBool(raw, out value) ? value : fallback;
        }
    }

    /// <summary>One parsed setting from a "set" command.</summary>
    public sealed class ControlSetting
    {
        public string Key = string.Empty;
        public bool IsBool;
        public bool BoolValue;
        public bool IsInt;
        public int IntValue;
        public double NumberValue;
        public string TextValue = string.Empty;
    }

    /// <summary>
    /// Parses and checks the settings the desktop app may change. Every range and default
    /// matches the mod's config rules, so a bad or half-written value changes nothing.
    /// </summary>
    public static class ControlSettings
    {
        public const string WordHeightKey = "word_height";
        public const string MaxVisibleWordsKey = "max_visible_words";
        public const string MaxDistanceKey = "max_distance";
        public const string FadeOutKey = "fade_out";
        public const string TubeThicknessKey = "tube_thickness";
        public const string GlowStrengthKey = "glow_strength";
        public const string LookQualityKey = "look_quality";
        public const string PlateKey = "plate";
        public const string ShadowKey = "shadow";
        public const string HudDockingKey = "hud_docking";
        public const string OcclusionDockingKey = "occlusion_docking";
        public const string DebugPanelKey = "debug_panel";
        public const string PlacementOverlayKey = "placement_overlay";
        public const string GhostLineKey = "ghost_line";
        public const string StyleKey = "style";
        public const string ModeKey = "mode";
        public const string SurfaceFacesKey = "surface_faces_player";
        public const string EmphasisColourKey = "emphasis_colour";
        public const string MostRecentColourKey = "most_recent_colour";
        public const string SignStyleKey = "sign_style";

        public const double WordHeightDefault = 0.35;
        public const double WordHeightMin = 0.10;
        public const double WordHeightMax = 1.20;
        public const int MaxVisibleWordsDefault = 12;
        public const int MaxVisibleWordsMin = 1;
        public const int MaxVisibleWordsMax = 24;
        public const double MaxDistanceDefault = 200.0;
        public const double MaxDistanceMin = 1.0;
        public const double MaxDistanceMax = 350.0;
        public const double FadeOutDefault = 1.20;
        public const double FadeOutMin = 0.05;
        public const double FadeOutMax = 3.00;
        public const double TubeThicknessDefault = 0.032;
        public const double TubeThicknessMin = 0.012;
        public const double TubeThicknessMax = 0.060;
        public const double GlowStrengthDefault = 1.00;
        public const double GlowStrengthMin = 0.00;
        public const double GlowStrengthMax = 2.00;
        public const string LookQualityDefault = "Normal";
        public const string PresetDefault = "Medium";

        public static readonly string[] LookQualities = { "Low", "Normal", "High" };
        public static readonly string[] Presets = { "Small", "Medium", "Large" };
        public static readonly string[] StyleNames = { "Neon", "Channel", "LED", "Block", "Metal" };
        public static readonly string[] SignStyleNames = SignStyles.Names;
        public const string SignStyleDefault = SignStyles.DefaultName;
        public static readonly string[] ModeNames = { "Normal", "Tricks" };
        public const string StyleDefault = "LED";
        public const string ModeDefault = "Normal";
        public const bool EmphasisColourDefault = true;
        public const bool MostRecentColourDefault = false;

        public static bool TryParseStyle(string raw, out string name)
        {
            return TryChoice(raw, StyleNames, out name);
        }

        public static bool TryParseMode(string raw, out string name)
        {
            return TryChoice(raw, ModeNames, out name);
        }

        /// <summary>Strict sign style parse: true only for Neon, Rooftop, Industrial, Marquee, Bracket or Painted.</summary>
        public static bool TryParseSignStyle(string raw, out string name)
        {
            name = SignStyleDefault;
            SignStyle style;
            if (!SignStyles.TryParse(raw, out style))
            {
                return false;
            }

            name = SignStyles.Name(style);
            return true;
        }

        public static bool TryParseNudge(string raw, out double seconds)
        {
            seconds = 0.0;
            if (!TryNumber(raw, out seconds))
            {
                return false;
            }

            if (seconds < -10.0 || seconds > 10.0 || Math.Abs(seconds) < 0.0001)
            {
                seconds = 0.0;
                return false;
            }

            seconds = Math.Round(seconds, 2, MidpointRounding.AwayFromZero);
            return true;
        }

        public static bool TryParsePreset(string raw, out string name)
        {
            return TryChoice(raw, Presets, out name);
        }

        public static bool TryParseLookQuality(string raw, out string name)
        {
            return TryChoice(raw, LookQualities, out name);
        }

        public static bool TryParseSet(string key, string raw, out ControlSetting setting, out string problem)
        {
            setting = null;
            problem = string.Empty;
            if (string.IsNullOrEmpty(key))
            {
                problem = "empty key";
                return false;
            }

            var cleanKey = key.Trim();
            if (string.Equals(cleanKey, WordHeightKey, StringComparison.Ordinal))
            {
                double value;
                if (!TryRanged(raw, WordHeightMin, WordHeightMax, 2, out value))
                {
                    problem = "word_height out of range";
                    return false;
                }

                return Float(setting = New(cleanKey), value, out problem);
            }

            if (string.Equals(cleanKey, MaxVisibleWordsKey, StringComparison.Ordinal))
            {
                int value;
                if (!int.TryParse((raw ?? string.Empty).Trim(), NumberStyles.Integer,
                        CultureInfo.InvariantCulture, out value) ||
                    value < MaxVisibleWordsMin || value > MaxVisibleWordsMax)
                {
                    problem = "max_visible_words out of range";
                    return false;
                }

                var parsed = New(cleanKey);
                parsed.IsInt = true;
                parsed.IntValue = value;
                parsed.NumberValue = value;
                setting = parsed;
                return true;
            }

            if (string.Equals(cleanKey, MaxDistanceKey, StringComparison.Ordinal))
            {
                double value;
                if (!TryRanged(raw, MaxDistanceMin, MaxDistanceMax, 0, out value))
                {
                    problem = "max_distance out of range";
                    return false;
                }

                return Float(setting = New(cleanKey), value, out problem);
            }

            if (string.Equals(cleanKey, FadeOutKey, StringComparison.Ordinal))
            {
                double value;
                if (!TryRanged(raw, FadeOutMin, FadeOutMax, 2, out value))
                {
                    problem = "fade_out out of range";
                    return false;
                }

                return Float(setting = New(cleanKey), value, out problem);
            }

            if (string.Equals(cleanKey, TubeThicknessKey, StringComparison.Ordinal))
            {
                double value;
                if (!TryRanged(raw, TubeThicknessMin, TubeThicknessMax, 3, out value))
                {
                    problem = "tube_thickness out of range";
                    return false;
                }

                return Float(setting = New(cleanKey), value, out problem);
            }

            if (string.Equals(cleanKey, GlowStrengthKey, StringComparison.Ordinal))
            {
                double value;
                if (!TryRanged(raw, GlowStrengthMin, GlowStrengthMax, 2, out value))
                {
                    problem = "glow_strength out of range";
                    return false;
                }

                return Float(setting = New(cleanKey), value, out problem);
            }

            if (string.Equals(cleanKey, LookQualityKey, StringComparison.Ordinal))
            {
                string name;
                if (!TryParseLookQuality(raw, out name))
                {
                    problem = "look_quality is not Low, Normal or High";
                    return false;
                }

                var parsed = New(cleanKey);
                parsed.TextValue = name;
                setting = parsed;
                return true;
            }

            if (string.Equals(cleanKey, StyleKey, StringComparison.Ordinal))
            {
                string styleName;
                if (!TryParseStyle(raw, out styleName))
                {
                    problem = "style is not Neon, Channel, LED, Block or Metal";
                    return false;
                }

                var parsed = New(cleanKey);
                parsed.TextValue = styleName;
                setting = parsed;
                return true;
            }

            if (string.Equals(cleanKey, SignStyleKey, StringComparison.Ordinal))
            {
                string signStyleName;
                if (!TryParseSignStyle(raw, out signStyleName))
                {
                    problem = "sign_style is not Neon, Rooftop, Industrial, Marquee, Bracket or Painted";
                    return false;
                }

                var parsedSign = New(cleanKey);
                parsedSign.TextValue = signStyleName;
                setting = parsedSign;
                return true;
            }

            if (string.Equals(cleanKey, ModeKey, StringComparison.Ordinal))
            {
                string modeName;
                if (!TryParseMode(raw, out modeName))
                {
                    problem = "mode is not Normal or Tricks";
                    return false;
                }

                var parsed = New(cleanKey);
                parsed.TextValue = modeName;
                setting = parsed;
                return true;
            }

            if (IsBoolKey(cleanKey))
            {
                bool value;
                if (!TryParseBool(raw, out value))
                {
                    problem = cleanKey + " is not on or off";
                    return false;
                }

                var parsed = New(cleanKey);
                parsed.IsBool = true;
                parsed.BoolValue = value;
                parsed.TextValue = value ? "on" : "off";
                setting = parsed;
                return true;
            }

            problem = "unknown setting";
            return false;
        }

        public static bool TryParseBool(string raw, out bool value)
        {
            value = false;
            var text = (raw ?? string.Empty).Trim();
            if (string.Equals(text, "on", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(text, "true", StringComparison.OrdinalIgnoreCase) || text == "1")
            {
                value = true;
                return true;
            }

            if (string.Equals(text, "off", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(text, "false", StringComparison.OrdinalIgnoreCase) || text == "0")
            {
                return true;
            }

            return false;
        }

        private static bool IsBoolKey(string key)
        {
            return string.Equals(key, PlateKey, StringComparison.Ordinal) ||
                   string.Equals(key, ShadowKey, StringComparison.Ordinal) ||
                   string.Equals(key, HudDockingKey, StringComparison.Ordinal) ||
                   string.Equals(key, OcclusionDockingKey, StringComparison.Ordinal) ||
                   string.Equals(key, DebugPanelKey, StringComparison.Ordinal) ||
                   string.Equals(key, PlacementOverlayKey, StringComparison.Ordinal) ||
                   string.Equals(key, GhostLineKey, StringComparison.Ordinal) ||
                   string.Equals(key, SurfaceFacesKey, StringComparison.Ordinal) ||
                   string.Equals(key, EmphasisColourKey, StringComparison.Ordinal) ||
                   string.Equals(key, MostRecentColourKey, StringComparison.Ordinal);
        }

        private static ControlSetting New(string key)
        {
            return new ControlSetting { Key = key };
        }

        private static bool Float(ControlSetting setting, double value, out string problem)
        {
            setting.NumberValue = value;
            setting.TextValue = value.ToString("0.###", CultureInfo.InvariantCulture);
            problem = string.Empty;
            return true;
        }

        private static bool TryRanged(string raw, double min, double max, int decimals, out double value)
        {
            value = 0.0;
            if (!TryNumber(raw, out value))
            {
                return false;
            }

            if (value < min || value > max)
            {
                value = 0.0;
                return false;
            }

            value = Math.Round(value, decimals, MidpointRounding.AwayFromZero);
            return value >= min && value <= max;
        }

        private static bool TryNumber(string raw, out double value)
        {
            value = 0.0;
            if (string.IsNullOrEmpty(raw))
            {
                return false;
            }

            if (!double.TryParse(raw.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out value))
            {
                return false;
            }

            return !double.IsNaN(value) && !double.IsInfinity(value);
        }

        private static bool TryChoice(string raw, string[] choices, out string name)
        {
            name = string.Empty;
            if (string.IsNullOrEmpty(raw))
            {
                return false;
            }

            var text = raw.Trim();
            for (var i = 0; i < choices.Length; i++)
            {
                if (string.Equals(choices[i], text, StringComparison.OrdinalIgnoreCase))
                {
                    name = choices[i];
                    return true;
                }
            }

            return false;
        }
    }
}
