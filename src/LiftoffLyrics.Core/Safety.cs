using System;
using System.Collections.Generic;

namespace LiftoffLyrics.Core
{
    /// <summary>One part that failed, and why. The part stays off for the rest of the session.</summary>
    public sealed class FaultEntry
    {
        public string Part = string.Empty;
        public string Message = string.Empty;

        /// <summary>The full exception with its stack, so the log can name the line.</summary>
        public string Stack = string.Empty;

        public override string ToString()
        {
            return Part + ": " + Message;
        }
    }

    /// <summary>
    /// The parts that go through the guard. Every entry point from the game, and every part
    /// of the frame that can fail on its own, has one of these names: the log line, the
    /// report lines, the panel and the 30 s diagnosis use them.
    /// </summary>
    public static class Parts
    {
        public const string Start = "start";
        public const string Update = "update";
        public const string Scene = "scene";
        public const string Keys = "keys";
        public const string Hooks = "Harmony patches";
        public const string Camera = "camera";
        public const string Media = "media reader";
        public const string Watcher = "nowplaying file watcher";
        public const string Music = "song file player";
        public const string Song = "song poll";
        public const string Offsets = "timing offsets";
        public const string Shader = "shader path";
        public const string SelfTest = "load self-test";
        public const string Proof = "demo proof";
        public const string Library = "lyric library";
        public const string Lookups = "lookup";
        public const string Neon = "neon";
        public const string Osd = "on-screen text";
        public const string Paint = "wall paint";
        public const string Place = "words place";
        public const string Gates = "gate words";
        public const string CanvasWords = "Canvas words";
        public const string Panel = "panel";
        public const string Gui = Panel;
        public const string FlatPanel = "flat panel";
        public const string Preset = "presets";
        public const string Cost = "cost meter";
        public const string Failsafe = "failsafe timer";
        public const string Report = "report";
        public const string Control = "control files";
        public const string Shutdown = "shutdown";
        public const string Diagnostic = "diagnostic";

        public static string[] All()
        {
            return new[]
            {
                Start, Update, Scene, Keys, Hooks, Camera, Media, Watcher, Music, Song, Offsets, Shader, SelfTest,
                Proof, Library, Lookups, Neon, Osd, Paint, Place, Gates, CanvasWords, Panel, FlatPanel, Preset, Cost,
                Failsafe, Report, Control, Shutdown, Diagnostic
            };
        }
    }

    /// <summary>
    /// 1.102.0: a recovery guard for each independent subsystem. A throw is stopped here,
    /// reported once at warning level with the subsystem name, and the same error from the
    /// same subsystem is suppressed for 10 s. The subsystem stays on and is tried again on
    /// the next frame or poll, so a fixed file or a passing fault recovers without a restart.
    /// </summary>
    public sealed class FaultIsolation
    {
        public const double RepeatSeconds = 10.0;

        /// <summary>1.156.31: three faults in a row turn that subsystem off for the rest of the level.</summary>
        public const int DisableAfter = 3;

        /// <summary>1.156.31: hard cap for remembered error keys, so a fault path cannot grow without limit.</summary>
        public const int MaxSeenEntries = 128;

        private sealed class Seen
        {
            public double Last = double.NegativeInfinity;
            public int Suppressed;
        }

        private sealed class PartState
        {
            public int Consecutive;
            public bool Disabled;
            public string Message = string.Empty;
        }

        private readonly Dictionary<string, Seen> _seen =
            new Dictionary<string, Seen>(StringComparer.Ordinal);

        private readonly Dictionary<string, PartState> _parts =
            new Dictionary<string, PartState>(StringComparer.Ordinal);

        private readonly List<FaultEntry> _off = new List<FaultEntry>(4);

        /// <summary>Called with one complete warning line when a fault is reported.</summary>
        public Action<string> OnWarning;

        /// <summary>1.156.31: called once when a subsystem turns itself off for the level.</summary>
        public Action<string, string> OnDisabled;

        /// <summary>1.156.31: called on each caught fault so the runtime can clear touched words.</summary>
        public Action<string> OnFault;

        public int LoggedCount { get; private set; }

        public int SuppressedCount { get; private set; }

        public int TrackedCount
        {
            get { return _seen.Count; }
        }

        public bool AnyOff
        {
            get { return _off.Count > 0; }
        }

        public IList<FaultEntry> OffEntries
        {
            get { return _off; }
        }

        private static string PartName(string subsystem)
        {
            return string.IsNullOrEmpty(subsystem) ? "unknown" : subsystem.Trim();
        }

        /// <summary>True when this subsystem is off for the rest of the level.</summary>
        public bool IsOff(string subsystem)
        {
            PartState state;
            return _parts.TryGetValue(PartName(subsystem), out state) && state.Disabled;
        }

        /// <summary>Run one independent subsystem. False means it threw or it is off.</summary>
        public bool Run(string subsystem, double now, Action action)
        {
            if (action == null)
            {
                return true;
            }

            var part = PartName(subsystem);
            if (IsOff(part))
            {
                return false;
            }

            try
            {
                action();
                PartState done;
                if (_parts.TryGetValue(part, out done))
                {
                    done.Consecutive = 0;
                }

                return true;
            }
            catch (Exception exception)
            {
                Fail(part, Describe(exception), now);
                return false;
            }
        }

        public bool Report(string subsystem, Exception exception, double now)
        {
            return Fail(PartName(subsystem), Describe(exception), now);
        }

        public bool Report(string subsystem, string message, double now)
        {
            return Fail(PartName(subsystem), OneLine(message), now);
        }

        private bool Fail(string part, string message, double now)
        {
            var reason = OneLine(message);
            if (reason.Length == 0)
            {
                reason = "unknown error";
            }

            PartState state;
            if (!_parts.TryGetValue(part, out state))
            {
                state = new PartState();
                _parts[part] = state;
            }

            if (state.Disabled)
            {
                return false;
            }

            state.Consecutive++;
            var callback = OnFault;
            if (callback != null)
            {
                try
                {
                    callback(part);
                }
                catch (Exception)
                {
                    // A cleanup handler must never become a fault of its own.
                }
            }

            var logged = LogFault(part, reason, now);
            if (state.Consecutive >= DisableAfter)
            {
                Disable(part, state, reason);
            }

            return logged;
        }

        private bool LogFault(string part, string reason, double now)
        {
            var key = part + "\n" + reason;
            Seen seen;
            if (!_seen.TryGetValue(key, out seen))
            {
                if (_seen.Count >= MaxSeenEntries - 1)
                {
                    key = part + "\n<further errors>";
                    if (!_seen.TryGetValue(key, out seen))
                    {
                        seen = new Seen();
                        _seen[key] = seen;
                    }
                }
                else
                {
                    seen = new Seen();
                    _seen[key] = seen;
                }
            }

            if (now - seen.Last < RepeatSeconds)
            {
                seen.Suppressed++;
                SuppressedCount++;
                return false;
            }

            var repeats = seen.Suppressed;
            seen.Last = now;
            seen.Suppressed = 0;
            LoggedCount++;
            var line = WarningLine(part, reason);
            if (repeats > 0)
            {
                line += " Repeated " + repeats + " more time" +
                        (repeats == 1 ? "" : "s") + " since the last line.";
            }

            Invoke(OnWarning, line);
            return true;
        }

        private void Disable(string part, PartState state, string reason)
        {
            state.Disabled = true;
            state.Message = reason;
            var entry = new FaultEntry { Part = part, Message = reason };
            _off.Add(entry);
            var line = OffLine(part, reason);
            var callback = OnDisabled;
            if (callback != null)
            {
                try
                {
                    callback(part, line);
                }
                catch (Exception)
                {
                    // The off message must never become a fault of its own.
                }
            }
            else
            {
                Invoke(OnWarning, line);
            }
        }

        private static void Invoke(Action<string> callback, string line)
        {
            if (callback == null)
            {
                return;
            }

            try
            {
                callback(line);
            }
            catch (Exception)
            {
                // A broken logger must not stop the game loop or the guard.
            }
        }

        /// <summary>Start again for a new level: clear streaks, logs and off subsystems.</summary>
        public void Reset()
        {
            _seen.Clear();
            _parts.Clear();
            _off.Clear();
            LoggedCount = 0;
            SuppressedCount = 0;
        }

        public void ResetLevel()
        {
            Reset();
        }

        public static string WarningLine(string subsystem, string message)
        {
            return "Part '" + subsystem + "': " + OneLine(message) +
                   ". The rest keeps running; retrying.";
        }

        public static string OffLine(string subsystem, string message)
        {
            return "Part '" + subsystem + "' failed " + DisableAfter +
                   " times in a row and is off for this level. The game and the other parts keep running. Last error: " +
                   OneLine(message) + ".";
        }

        private static string Describe(Exception exception)
        {
            if (exception == null)
            {
                return "unknown error";
            }

            var text = OneLine(exception.Message);
            return text.Length == 0 ? exception.GetType().Name : exception.GetType().Name + ": " + text;
        }

        private static string OneLine(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            var one = text.Replace('\r', ' ').Replace('\n', ' ').Trim();
            return one.Length <= 500 ? one : one.Substring(0, 497).TrimEnd() + "...";
        }
    }

    /// <summary>
    /// Runs one part of the mod and never lets it throw past this point. The first fault in a
    /// part writes one line through <see cref="OnFault"/> and turns that part off for the rest
    /// of the run; every later call returns at once, so the game and the other parts keep
    /// going. Every entry point from the game goes through here.
    /// </summary>
    public sealed class FaultGuard
    {
        private readonly Dictionary<string, FaultEntry> _failed =
            new Dictionary<string, FaultEntry>(StringComparer.Ordinal);

        private readonly Dictionary<string, string> _details =
            new Dictionary<string, string>(StringComparer.Ordinal);

        private readonly List<FaultEntry> _entries = new List<FaultEntry>(8);

        /// <summary>Called once per failed part, with the part's name and the reason.</summary>
        public Action<string, string> OnFault;

        /// <summary>
        /// Called after <see cref="OnFault"/>, with the part, the reason and the full stack.
        /// The log takes the stack; the report keeps the short reason line.
        /// </summary>
        public Action<string, string, string> OnFaultDetail;

        public bool Any
        {
            get { return _entries.Count > 0; }
        }

        public int Count
        {
            get { return _entries.Count; }
        }

        public List<FaultEntry> Entries
        {
            get { return _entries; }
        }

        /// <summary>True when this part has failed and is off.</summary>
        public bool IsOff(string part)
        {
            return part != null && _failed.ContainsKey(part);
        }

        /// <summary>Remember what a working part reported, for the 30 s diagnosis.</summary>
        public void Note(string part, string detail)
        {
            if (string.IsNullOrEmpty(part))
            {
                return;
            }

            _details[part] = detail ?? string.Empty;
        }

        /// <summary>What this part reported: off with its fault, or its last good note.</summary>
        public string DetailOf(string part)
        {
            if (string.IsNullOrEmpty(part))
            {
                return "no part name";
            }

            FaultEntry entry;
            if (_failed.TryGetValue(part, out entry))
            {
                return "off: " + entry.Message;
            }

            string detail;
            return _details.TryGetValue(part, out detail) && !string.IsNullOrEmpty(detail)
                ? detail
                : "on (no fault reported)";
        }

        public string MessageOf(string part)
        {
            if (string.IsNullOrEmpty(part))
            {
                return string.Empty;
            }

            FaultEntry entry;
            return _failed.TryGetValue(part, out entry) ? entry.Message : string.Empty;
        }

        /// <summary>One line for the 30 s diagnosis: PASS with the note, or FAIL with the fault.</summary>
        public string DiagnosisLine(string part)
        {
            return IsOff(part)
                ? "FAIL  Part " + part + ": " + DetailOf(part)
                : "PASS  Part " + part + ": " + DetailOf(part);
        }

        /// <summary>
        /// Run one part. False means the part is off (it failed before, or it failed now).
        /// The exception never leaves this method.
        /// </summary>
        public bool Run(string part, Action action)
        {
            if (action == null || IsOff(part))
            {
                return false;
            }

            try
            {
                action();
                return true;
            }
            catch (Exception exception)
            {
                Trip(part, exception);
                return false;
            }
        }

        /// <summary>
        /// Try one part without changing its off state and without writing a line. Every
        /// exception stops here.
        /// </summary>
        public bool TryQuiet(Action action)
        {
            if (action == null)
            {
                return false;
            }

            try
            {
                action();
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>Mark a part as failed and tell the log once.</summary>
        public void Trip(string part, Exception exception)
        {
            if (!_failed.ContainsKey(part))
            {
                var entry = new FaultEntry
                {
                    Part = part,
                    Message = Describe(exception),
                    Stack = Stack(exception)
                };

                _failed[part] = entry;
                _entries.Add(entry);
                Notify(entry);
            }
        }

        /// <summary>Mark a part as failed with a plain reason, for a check that found a problem.</summary>
        public void Trip(string part, string message)
        {
            Trip(part, new InvalidOperationException(message));
        }

        /// <summary>
        /// Mark a part as failed with a reason and a stack that came from another thread.
        /// The worker thread sends the text; the game thread calls this method.
        /// </summary>
        public void Trip(string part, string message, string stack)
        {
            if (_failed.ContainsKey(part))
            {
                return;
            }

            var entry = new FaultEntry
            {
                Part = part,
                Message = message ?? "unknown fault",
                Stack = stack ?? string.Empty
            };

            _failed[part] = entry;
            _entries.Add(entry);
            Notify(entry);
        }

        /// <summary>Let every part run again and clear the notes. Used by unit checks.</summary>
        public void Reset()
        {
            _failed.Clear();
            _entries.Clear();
            _details.Clear();
        }

        /// <summary>The exception with its stack and its inner exceptions, as the log wants it.</summary>
        private void Notify(FaultEntry entry)
        {
            var handler = OnFault;
            if (handler != null)
            {
                try
                {
                    handler(entry.Part, entry.Message);
                }
                catch (Exception)
                {
                    // A logger that fails must not take the game down either.
                }
            }

            var detail = OnFaultDetail;
            if (detail != null)
            {
                try
                {
                    detail(entry.Part, entry.Message, entry.Stack);
                }
                catch (Exception)
                {
                    // Same rule for the second logger.
                }
            }
        }

        private static string Stack(Exception exception)
        {
            if (exception == null)
            {
                return string.Empty;
            }

            var text = exception.ToString();
            if (text.Length > 6000)
            {
                text = text.Substring(0, 6000);
            }

            return text;
        }

        private static string Describe(Exception exception)
        {
            if (exception == null)
            {
                return "unknown fault";
            }

            var message = exception.Message;
            if (string.IsNullOrEmpty(message))
            {
                message = exception.GetType().Name;
            }

            return message.Replace('\r', ' ').Replace('\n', ' ');
        }
    }
}
