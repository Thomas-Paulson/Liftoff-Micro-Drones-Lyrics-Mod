using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Threading;
using BepInEx.Configuration;
using BepInEx.Logging;
using LiftoffLyrics;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.E2E
{
    /// <summary>
    /// One recorded media session played through the plugin's own code, with no Unity and
    /// no game: the real MediaSource (text-file fallback route), the real LyricConductor,
    /// the real LRC parser and the real lyric cache. Every check prints one PASS/FAIL line.
    /// </summary>
    internal static class Program
    {
        private const double PlainLineSeconds = 3.4;
        private const double TimeTolerance = 0.2;

        private static readonly List<string> Failures = new List<string>();
        private static readonly List<string> LogLines = new List<string>();
        private static int _checks;

        private static string _root;
        private static string _pluginDir;
        private static string _cacheDir;
        private static string _lyricsDir;

        private static ConfigFile _config;
        private static Settings _settings;
        private static ManualLogSource _log;

        private static object _media;
        private static MethodInfo _mediaStart;
        private static MethodInfo _mediaPoll;
        private static MethodInfo _mediaDispose;
        private static PropertyInfo _mediaModeLine;

        private static object _fetcher;
        private static MethodInfo _fetchReadCache;
        private static MethodInfo _fetchRequest;
        private static MethodInfo _fetchTryTake;
        private static MethodInfo _fetchDispose;
        private static ConstructorInfo _fetchCtorBase;

        private static LyricLibrary _library;
        private static NudgeFile _nudges;
        private static double _lastDuration;
        private static int _frameErrors;
        private static string WordsAt = string.Empty;

        private sealed class Frame
        {
            public double T;
            public double Unix;
            public string Title;
            public string Artist;
            public string Album;
            public string Source;
            public double Position;
            public double Duration;
            public bool Playing;
        }

        private sealed class State
        {
            public double T;
            public int Line;
            public string Text;
            public bool Holding;
            public string Key;
            public double Time;
            public bool Paused;
            public string SourcePath;
        }

        private static int Main(string[] args)
        {
            _root = FindRoot();
            PrepareUnityProbe();
            var fixtures = Path.Combine(_root, "fixtures");

            Console.WriteLine("Liftoff Lyrics - end-to-end run of the real plugin code, no Unity.");
            Console.WriteLine("Plugin DLL: " + typeof(Settings).Assembly.GetName().Version + ", " +
                              typeof(Settings).Assembly.Location);
            Console.WriteLine();

            PrepareFolder(fixtures);

            var session = JsonDocument.Parse(File.ReadAllText(Path.Combine(fixtures, "session.json")));
            var frames = ReadFrames(session.RootElement);
            var expects = ReadExpects(session.RootElement);

            var lrclibJson = File.ReadAllText(Path.Combine(fixtures, "lrclib-pumped-up-kicks.json"));
            var songB = ReadSong(session.RootElement, "B");

            BuildSettings();
            BuildMedia();
            BuildFetcher();
            SeedCache(lrclibJson, songB);

            var conductor = NewConductor();
            var states = Play(conductor, frames);

            CheckRoute();
            CheckRecordedAnswer(lrclibJson, songB);
            CheckRealAnswers();
            CheckLyricLines(states, expects, songB);
            CheckEvents(conductor, states, frames);
            CheckWordsOnScreen(conductor, states);
            CheckNudgeMemory(frames);
            CheckFakeFetcherLookup();
            Check139HooksAndParts();
            Check142DrawPaths();
            Check143Proof();

            Console.WriteLine();
            Console.WriteLine("Media log lines, from the plugin itself:");
            for (var i = 0; i < LogLines.Count && i < 4; i++)
            {
                Console.WriteLine("  " + LogLines[i]);
            }

            Dispose();

            Console.WriteLine();
            if (Failures.Count == 0)
            {
                Console.WriteLine("All " + _checks + " checks passed.");
                return 0;
            }

            Console.WriteLine(_checks + " checks, " + Failures.Count + " failed: " + string.Join(", ", Failures.ToArray()));
            return 1;
        }

        // ------------------------------------------------------------------ setup

        /// <summary>
        /// The .NET host refuses a Unity reference method that is both engine-provided and has
        /// IL ("Internal call method with non_NULL RVA"). Mono in the game accepts it. Zero only
        /// the 4-byte body pointer of those methods in the copied probe files, exactly as
        /// LoadCheck does; names, signatures and every metadata row stay unchanged. This runs
        /// before any Unity type is touched, so the load-time hook self-check can inspect the
        /// real type and signature here.
        /// </summary>
        private static void PrepareUnityProbe()
        {
            var folder = AppContext.BaseDirectory;
            foreach (var file in Directory.GetFiles(folder, "UnityEngine*.dll"))
            {
                var bytes = File.ReadAllBytes(file);
                try
                {
                    using (var stream = new MemoryStream(bytes))
                    using (var pe = new PEReader(stream))
                    {
                        var metadata = pe.GetMetadataReader();
                        var metadataRva = pe.PEHeaders.CorHeader.MetadataDirectory.RelativeVirtualAddress;
                        var metadataFileOffset = 0;
                        foreach (var section in pe.PEHeaders.SectionHeaders)
                        {
                            var span = Math.Max(section.SizeOfRawData, section.VirtualSize);
                            if (metadataRva >= section.VirtualAddress && metadataRva < section.VirtualAddress + span)
                            {
                                metadataFileOffset = metadataRva - section.VirtualAddress + section.PointerToRawData;
                                break;
                            }
                        }

                        var tableOffset = metadataFileOffset + metadata.GetTableMetadataOffset(TableIndex.MethodDef);
                        var rowSize = metadata.GetTableRowSize(TableIndex.MethodDef);
                        var rows = metadata.GetTableRowCount(TableIndex.MethodDef);
                        var patched = 0;
                        for (var row = 0; row < rows; row++)
                        {
                            var offset = tableOffset + row * rowSize;
                            if (offset + 6 > bytes.Length)
                            {
                                break;
                            }

                            var rva = BitConverter.ToInt32(bytes, offset);
                            var implFlags = BitConverter.ToUInt16(bytes, offset + 4);
                            if (rva != 0 && (implFlags & 0x1FFF) != 0)
                            {
                                Array.Clear(bytes, offset, 4);
                                patched++;
                            }
                        }

                        if (patched > 0)
                        {
                            File.WriteAllBytes(file, bytes);
                        }
                    }
                }
                catch (Exception)
                {
                    // The probe is best effort; a failed patch shows up as a hook check below.
                }
            }
        }

        private static string FindRoot()
        {
            var dir = new DirectoryInfo(Directory.GetCurrentDirectory());
            while (dir != null)
            {
                if (Directory.Exists(Path.Combine(dir.FullName, "fixtures")) &&
                    Directory.Exists(Path.Combine(dir.FullName, "src")))
                {
                    return dir.FullName;
                }

                dir = dir.Parent;
            }

            return Directory.GetCurrentDirectory();
        }

        /// <summary>A throwaway plugin folder, laid out like a real install.</summary>
        private static void PrepareFolder(string fixtures)
        {
            _pluginDir = Path.Combine(Path.GetTempPath(), "liftofflyrics-e2e");
            if (Directory.Exists(_pluginDir))
            {
                Directory.Delete(_pluginDir, true);
            }

            _lyricsDir = Path.Combine(_pluginDir, "lyrics");
            _cacheDir = _lyricsDir;
            Directory.CreateDirectory(_cacheDir);
            Directory.CreateDirectory(_lyricsDir);

            File.Copy(Path.Combine(_root, "src", "LiftoffLyrics", "MediaWatcher.ps1"),
                Path.Combine(_pluginDir, "MediaWatcher.ps1"), true);
            File.Copy(Path.Combine(fixtures, "lyrics", "Weezer - Say It Ain't So.lrc"),
                Path.Combine(_lyricsDir, "Weezer - Say It Ain't So.lrc"), true);
        }

        /// <summary>
        /// The real Settings object, with real BepInEx ConfigEntries. Its constructor is not
        /// run: it builds UnityEngine.Color values, and the Unity reference assemblies throw
        /// when executed off Unity. So we make the object and bind the entries the media
        /// reader and the lyric cache read. Nothing else is needed by this run.
        /// </summary>
        private static void BuildSettings()
        {
            _log = new ManualLogSource("LiftoffLyrics.E2E");
            _log.LogEvent += delegate(object sender, LogEventArgs e)
            {
                LogLines.Add("[" + e.Level + "] " + e.Data);
            };

            _config = new ConfigFile(Path.Combine(_pluginDir, "LiftoffLyrics.cfg"), true);
            _settings = (Settings)RuntimeHelpers.GetUninitializedObject(typeof(Settings));

            BindSetting("ReadMediaDirectly", "7 - Lyrics", "Read the Windows media session directly", true);
            BindSetting("MediaPollSeconds", "7 - Lyrics", "Media poll (s)", 0.4f);
            BindSetting("StartMediaWatcher", "7 - Lyrics", "Start the media watcher script (fallback)", true);
            BindSetting("RememberTiming", "7 - Lyrics", "Remember timing per song", true);
            BindSetting("PlainLineSeconds", "7 - Lyrics", "Seconds per line for plain .txt", PlainLineSeconds);
            BindSetting("LookupOnline", "8 - Online lyrics", "Look up lyrics online", true);
            BindSetting("CacheFolder", "8 - Online lyrics", "Cache folder", "lyrics");
            BindSetting("KeepCachedSongs", "8 - Online lyrics", "Keep cached songs", 200);
            BindSetting("LookupTimeout", "8 - Online lyrics", "Lookup timeout (s)", 5f);
            BindSetting("LyricsFolder", "7 - Lyrics", "Lyrics folder", "lyrics");
            BindKeyNextFile();

            SetField(_settings, "LyricsFolderPath", _lyricsDir);
            SetField(_settings, "CacheFolderPath", _cacheDir);
        }

        private static void BindSetting<T>(string field, string section, string key, T value)
        {
            var entry = _config.Bind(section, key, value);
            SetField(_settings, field, entry);
        }

        /// <summary>KeyCode lives in a Unity assembly: bind it through reflection.</summary>
        private static void BindKeyNextFile()
        {
            try
            {
                var keyCode = Type.GetType("UnityEngine.KeyCode, UnityEngine.CoreModule", true);
                var bind = typeof(ConfigFile).GetMethods().First(delegate(MethodInfo m)
                {
                    return m.Name == "Bind" && m.IsGenericMethodDefinition && m.GetParameters().Length == 4 &&
                           m.GetParameters()[3].ParameterType == typeof(string);
                });

                var entry = bind.MakeGenericMethod(keyCode).Invoke(_config,
                    new object[] { "9 - Keys", "Next lyric file", Enum.Parse(keyCode, "F9"), "Default F9." });
                SetField(_settings, "KeyNextFile", entry);
            }
            catch (Exception exception)
            {
                Console.WriteLine("  (key binding skipped: " + exception.GetBaseException().Message + ")");
            }
        }

        private static void SetField(object target, string name, object value)
        {
            var field = target.GetType().GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (field != null)
            {
                field.SetValue(target, value);
                return;
            }

            var property = target.GetType().GetProperty(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (property == null || property.GetSetMethod(true) == null)
            {
                throw new InvalidOperationException("Settings." + name + " is missing");
            }

            property.SetValue(target, value, null);
        }

        private static void BuildMedia()
        {
            var type = PluginType("LiftoffLyrics.MediaSource");
            var ctor = type.GetConstructors(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
                .First(delegate(ConstructorInfo c) { return c.GetParameters().Length == 3; });
            _media = ctor.Invoke(new object[] { _settings, _pluginDir, _log });
            _mediaStart = type.GetMethod("Start");
            _mediaPoll = type.GetMethod("Poll");
            _mediaDispose = type.GetMethod("Dispose");
            _mediaModeLine = type.GetProperty("ModeLine");
            _mediaStart.Invoke(_media, null);
        }

        private static void BuildFetcher()
        {
            var type = PluginType("LiftoffLyrics.LyricFetcher");
            var ctor = type.GetConstructors(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
                .First(delegate(ConstructorInfo c) { return c.GetParameters().Length == 3; });
            _fetcher = ctor.Invoke(new object[] { _settings, _pluginDir, _log });
            _fetchReadCache = type.GetMethod("ReadCache");
            _fetchRequest = type.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
                .First(delegate(MethodInfo m)
                {
                    return m.Name == "Request" && m.GetParameters().Length == 3;
                });
            _fetchTryTake = type.GetMethod("TryTake");
            _fetchDispose = type.GetMethod("Dispose");
            _fetchCtorBase = type.GetConstructors(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
                .First(delegate(ConstructorInfo c) { return c.GetParameters().Length == 4; });
            _library = new LyricLibrary(_lyricsDir) { PlainLineSeconds = PlainLineSeconds };
            _library.Refresh();
            _nudges = new NudgeFile(Path.Combine(_pluginDir, NudgeFile.FileName));
        }

        private static Type PluginType(string name)
        {
            var type = typeof(Settings).Assembly.GetType(name, false);
            if (type == null)
            {
                throw new InvalidOperationException("The plugin has no type " + name);
            }

            return type;
        }

        /// <summary>
        /// Put the recorded lrclib answer where the plugin's own cache reader looks, the same
        /// place and format a real lookup writes. No network is used anywhere in this run.
        /// </summary>
        private static void SeedCache(string lrclibJson, Song songB)
        {
            var answer = LrclibApi.Parse(lrclibJson);
            LyricCache.Write(_cacheDir, songB.Artist, songB.Title, answer.SyncedText);
        }

        private static LyricConductor NewConductor()
        {
            var conductor = new LyricConductor
            {
                PlainLineSeconds = PlainLineSeconds,
                LookaheadLines = 2,
                Nudges = _nudges
            };

            conductor.FindLyrics = FindLyrics;
            conductor.RequestLookup = delegate(string artist, string title)
            {
                _fetchRequest.Invoke(_fetcher, new object[] { artist, title, _lastDuration });
            };
            return conductor;
        }

        /// <summary>
        /// The body of LyricRuntime.FindLyrics, copied: that method sits in a MonoBehaviour, so
        /// the game is needed to call it. Every call inside is the plugin's own code.
        /// </summary>
        private static LyricTrack FindLyrics(string artist, string title)
        {
            _library.Refresh();
            var path = _library.Match(artist, title);
            if (path != null)
            {
                var local = _library.Load(path, PlainLineSeconds);
                if (local != null && local.Count > 0)
                {
                    return local;
                }
            }

            var text = (string)_fetchReadCache.Invoke(_fetcher, new object[] { artist, title });
            if (!string.IsNullOrEmpty(text))
            {
                var cached = LyricFormat.Parse(text, LyricCache.FileName(artist, title), PlainLineSeconds);
                if (cached != null && cached.Count > 0)
                {
                    cached.SourcePath = LyricCache.PathFor(_cacheDir, artist, title);
                    return cached;
                }
            }

            return null;
        }

        /// <summary>The body of LyricRuntime.DrainLookups, copied for the same reason.</summary>
        private static void DrainLookups(LyricConductor conductor)
        {
            for (var i = 0; i < 2; i++)
            {
                var args = new object[] { null };
                if (!(bool)_fetchTryTake.Invoke(_fetcher, args))
                {
                    return;
                }

                var result = args[0];
                var type = result.GetType();
                var artist = (string)type.GetField("Artist").GetValue(result);
                var title = (string)type.GetField("Title").GetValue(result);
                var sets = (int)type.GetField("Sets").GetValue(result);
                if (sets <= 0)
                {
                    conductor.MarkMissing(artist, title);
                    continue;
                }

                var track = FindLyrics(artist, title);
                if (track == null || track.Count == 0)
                {
                    conductor.MarkMissing(artist, title);
                    continue;
                }

                conductor.Deliver(artist, title, track);
            }
        }

        // ------------------------------------------------------------------ the run

        /// <summary>
        /// One frame of the game: write what the watcher saw, read it through the real media
        /// reader, and hand it to the real conductor with the same arguments LyricRuntime uses.
        /// </summary>
        private static Dictionary<double, State> Play(LyricConductor conductor, List<Frame> frames)
        {
            var states = new Dictionary<double, State>();
            var file = Path.Combine(_pluginDir, NowPlayingFile.FileName);

            foreach (var frame in frames)
            {
                try
                {
                    var written = new NowPlayingSnapshot
                    {
                        Title = frame.Title,
                        Artist = frame.Artist,
                        Album = frame.Album,
                        Source = frame.Source,
                        Position = frame.Position,
                        Duration = frame.Duration,
                        Playing = frame.Playing,
                        HasPosition = true,
                        UpdatedUnix = frame.Unix
                    };
                    File.WriteAllText(file, NowPlayingFile.Format(written));

                    var snapshot = (NowPlayingSnapshot)_mediaPoll.Invoke(_media, new object[] { frame.T, frame.Unix });
                    _lastDuration = snapshot.Duration;
                    conductor.Poll(snapshot, frame.Unix, frame.T, 0.5);
                    DrainLookups(conductor);

                    if (Math.Abs(frame.T - 39.0) < 0.001)
                    {
                        WordsAt = QueueWords(conductor);
                    }

                    states[frame.T] = new State
                    {
                        T = frame.T,
                        Line = conductor.LineIndex,
                        Text = LineText(conductor),
                        Holding = conductor.Holding,
                        Key = conductor.SongKey,
                        Time = Math.Round(conductor.Time, 3),
                        Paused = conductor.Paused,
                        SourcePath = conductor.Track != null ? conductor.Track.SourcePath : string.Empty
                    };
                }
                catch (Exception exception)
                {
                    _frameErrors++;
                    Console.WriteLine("  frame " + frame.T + " threw: " + exception.GetBaseException().Message);
                }
            }

            return states;
        }

        /// <summary>The words the painter would take next, in song order.</summary>
        private static string QueueWords(LyricConductor conductor)
        {
            var queue = conductor.Queue;
            var words = new List<string>();
            for (var i = queue.Cursor; i < queue.Window.Count && words.Count < 8; i++)
            {
                words.Add(queue.Window[i].Text);
            }

            return string.Join(" ", words.ToArray());
        }

        private static string LineText(LyricConductor conductor)
        {
            if (conductor.Track == null || conductor.LineIndex < 0 || conductor.LineIndex >= conductor.Track.Count)
            {
                return string.Empty;
            }

            return conductor.Track.Lines[conductor.LineIndex].Text;
        }

        // ------------------------------------------------------------------ checks

        private static void CheckRoute()
        {
            var modeLine = (string)_mediaModeLine.GetValue(_media);
            Check("e2e-01", "media reader chose a route by itself",
                !string.IsNullOrEmpty(modeLine) && modeLine.IndexOf("MediaWatcher.ps1", StringComparison.Ordinal) >= 0,
                modeLine);
            Check("e2e-02", "every recorded frame played without an exception",
                _frameErrors == 0, _frameErrors + " error(s)");
        }

        private static void CheckRecordedAnswer(string lrclibJson, Song songB)
        {
            var plan = LrclibApi.QueryPlan(songB.Artist, songB.Title, songB.Duration);
            var urls = LrclibApi.QueryUrls(songB.Artist, songB.Title, songB.Duration);
            var answer = LrclibApi.Parse(lrclibJson);
            var cached = LyricCache.Read(_cacheDir, songB.Artist, songB.Title);
            var orderOk = plan.Count == 1 && urls.Count == 1 &&
                urls[0].Contains("/api/search?track_name=") && urls[0].Contains("artist_name=") &&
                !urls[0].Contains("duration=") && !urls[0].Contains("q=") && !plan[0].Fuzzy;

            Check("e2e-03", "the recorded answer is a usable synced result",
                answer.Found && answer.Synced && answer.MatchedTitle == songB.Title &&
                orderOk, "url " + urls[0]);
            Check("e2e-04", "the plugin's own parser reads the recorded answer",
                answer.SyncedText != null && answer.SyncedText.IndexOf("[00:21.00]", StringComparison.Ordinal) >= 0,
                answer.SyncedText == null ? "null" : "16 lines");
            Check("e2e-05", "the plugin's own cache returns it for that song",
                cached == answer.SyncedText && LyricCache.Has(_cacheDir, songB.Artist, songB.Title),
                LyricCache.FileName(songB.Artist, songB.Title));
        }

        /// <summary>
        /// The answers that really came back from lrclib.net on this machine, saved as
        /// fixtures. They go through the same parser as a live answer would.
        /// </summary>
        private static void CheckRealAnswers()
        {
            var files = Directory.GetFiles(Path.Combine(_root, "fixtures"), "lrclib-live-*.json");
            Array.Sort(files);
            Check("e2e-16", "real lrclib answers are used as fixtures", files.Length >= 1,
                files.Length + " file(s)");

            for (var i = 0; i < files.Length; i++)
            {
                var name = Path.GetFileNameWithoutExtension(files[i]);
                var answer = LrclibApi.Parse(File.ReadAllText(files[i]));
                LyricTrack track = null;
                if (answer.SyncedText != null)
                {
                    track = LyricFormat.Parse(answer.SyncedText, "live.lrc", PlainLineSeconds);
                }

                var ok = answer.Found && track != null && track.Count >= 20;
                Check("e2e-real-" + (i + 1), "a real lrclib answer parses to a timed song", ok,
                    (track == null ? "no track" : track.Count + " lines") + ", " + answer.MatchedTitle);
            }
        }

        /// <summary>The heart of it: the right line at the right time, from the fixture's times.</summary>
        private static void CheckLyricLines(Dictionary<double, State> states, List<Expect> expects, Song songB)
        {
            foreach (var expect in expects)
            {
                State state;
                if (!states.TryGetValue(expect.At, out state))
                {
                    Check("e2e-lyric@" + expect.At, "line at game time " + expect.At, false, "no frame at that time");
                    continue;
                }

                var lineOk = state.Line == expect.Line && string.Equals(state.Text, expect.Text, StringComparison.Ordinal);
                var wantSong = expect.Song == "B" ? TitleClean.Key(songB.Artist, songB.Title) : state.Key;
                var songOk = !expect.SongMustMatch || string.Equals(state.Key, wantSong, StringComparison.Ordinal);

                Check("e2e-lyric@" + expect.At.ToString("0.0", CultureInfo.InvariantCulture),
                    "line " + expect.Line + " at " + expect.Note,
                    lineOk && songOk,
                    lineOk ? state.Text : "got line " + state.Line + " '" + state.Text + "'");
            }
        }

        private static void CheckEvents(LyricConductor conductor, Dictionary<double, State> states, List<Frame> frames)
        {
            var seekBack = states[11.0];
            var paused = states[18.0];
            var resumed = states[22.0];
            var seekForward = states[27.0];
            var advert = states[34.0];
            var beforeAdvert = states[29.5];
            var second = states[39.0];

            Check("e2e-06", "a backward jump moves the words within one poll",
                seekBack.Line == 1, "line " + seekBack.Line + " at song time " + seekBack.Time);
            Check("e2e-07", "a pause holds the words where they were",
                paused.Paused && paused.Line == 2 && Math.Abs(paused.Time - 9.0) < TimeTolerance,
                "line " + paused.Line + " at song time " + paused.Time);
            Check("e2e-08", "a resume follows the player again",
                !resumed.Paused && Math.Abs(resumed.Time - 11.0) < TimeTolerance,
                "song time " + resumed.Time);
            Check("e2e-09", "a forward jump lands on the right line",
                seekForward.Line == 15 && Math.Abs(seekForward.Time - 61.0) < TimeTolerance,
                "song time " + seekForward.Time);
            Check("e2e-10", "an advert does not replace the song",
                advert.Holding && advert.Line == beforeAdvert.Line && advert.Key == beforeAdvert.Key &&
                !string.IsNullOrEmpty(advert.SourcePath),
                "holding=" + advert.Holding + ", key " + advert.Key);
            Check("e2e-11", "a song change switches to the new words",
                second.Key == TitleClean.Key("Foster The People", "Pumped Up Kicks") &&
                second.SourcePath.EndsWith(".lrc", StringComparison.Ordinal) &&
                second.SourcePath.IndexOf("lyrics", StringComparison.OrdinalIgnoreCase) >= 0,
                second.SourcePath);
            Check("e2e-12", "no line is shown before the first lyric time",
                states[frames[0].T].Line <= 0, "first frame line " + states[frames[0].T].Line);
        }

        /// <summary>What the plugin would have painted at one moment: words and queue.</summary>
        private static void CheckWordsOnScreen(LyricConductor conductor, Dictionary<double, State> states)
        {
            var line = states[39.0];
            Check("e2e-13", "the paint queue holds the words of the current line, in song order",
                !string.IsNullOrEmpty(WordsAt) && WordsAt.StartsWith("But he's coming", StringComparison.Ordinal),
                "\"" + WordsAt + "\"");
            Console.WriteLine("      at game 00:39.0 (song 00:21.0) the line is '" + line.Text +
                              "' and the wall gets: " + WordsAt);
        }

        /// <summary>
        /// The per-song timing shift: set it, write it, then start again with a fresh
        /// conductor and a fresh read of the file. The words must come back shifted.
        /// </summary>
        private static void CheckNudgeMemory(List<Frame> frames)
        {
            var first = NewConductor();
            var probe = new Frame
            {
                T = 100.0,
                Unix = 1700000100.0,
                Title = "Pumped Up Kicks",
                Artist = "Foster The People",
                Album = "Torches",
                Source = "chrome.exe",
                Position = 20.0,
                Duration = 242.0,
                Playing = true
            };

            first.Poll(PollFrame(probe), probe.Unix, probe.T, 0.5);
            first.Nudge(-0.4);

            // A fresh conductor and a fresh read of the file: the shift must come back.
            var saved = new NudgeFile(Path.Combine(_pluginDir, NudgeFile.FileName));
            var offset = saved.Get("Foster The People", "Pumped Up Kicks", 242.0);

            var again = NewConductor();
            again.Nudges = saved;
            var frame = new Frame
            {
                T = 200.0,
                Unix = 1700000200.0,
                Title = "Pumped Up Kicks",
                Artist = "Foster The People",
                Album = "Torches",
                Source = "chrome.exe",
                Position = 20.0,
                Duration = 242.0,
                Playing = true
            };

            var snapshot = PollFrame(frame);
            again.Poll(snapshot, frame.Unix, frame.T, 0.5);

            Check("e2e-14", "the timing shift is saved per recording and comes back",
                Math.Abs(offset + 0.4) < 0.001 &&
                Math.Abs(again.Clock.Offset + 0.4) < 0.001 &&
                Math.Abs(again.Time - 19.6) < 0.02 &&
                again.LineIndex == 6,
                "offset " + again.Clock.Offset + " s, line " + again.LineIndex + ", song time " + again.Time);

            again.ForgetNudge();
            Check("e2e-15", "forget clears it for that song",
                Math.Abs(saved.Get("Foster The People", "Pumped Up Kicks", 242.0)) < 0.001 &&
                Math.Abs(again.Clock.Offset) < 0.001, "offset now 0");
        }

        private static NowPlayingSnapshot PollFrame(Frame frame)
        {
            var file = Path.Combine(_pluginDir, NowPlayingFile.FileName);
            File.WriteAllText(file, NowPlayingFile.Format(new NowPlayingSnapshot
            {
                Title = frame.Title,
                Artist = frame.Artist,
                Album = frame.Album,
                Source = frame.Source,
                Position = frame.Position,
                Duration = frame.Duration,
                Playing = frame.Playing,
                HasPosition = true,
                UpdatedUnix = frame.Unix
            }));

            return (NowPlayingSnapshot)_mediaPoll.Invoke(_media, new object[] { frame.T, frame.Unix });
        }

        /// <summary>
        /// The real plugin LyricFetcher worker against a local fake LRCLIB server: one hit
        /// writes Artist - Song.lrc and a second play reuses it with zero network requests.
        /// </summary>
        private static void CheckFakeFetcherLookup()
        {
            var folder = Path.Combine(Path.GetTempPath(), "liftofflyrics-e2e-fake-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            var oldCache = _cacheDir;
            var oldLyrics = _lyricsDir;
            var body = "[{\"id\":77,\"trackName\":\"Fake Song\",\"artistName\":\"Fake Artist\"," +
                       "\"duration\":210.0,\"syncedLyrics\":\"[00:01.00]fake first line\\n[00:05.00]fake second line\"}]";
            var server = new E2EFakeServer(body);
            object fetcher = null;
            try
            {
                SetField(_settings, "CacheFolderPath", folder);
                SetField(_settings, "LyricsFolderPath", folder);
                fetcher = _fetchCtorBase.Invoke(new object[] { _settings, _pluginDir, _log, server.BaseUrl });
                var request = fetcher.GetType().GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
                    .First(delegate(MethodInfo m) { return m.Name == "Request" && m.GetParameters().Length == 3; });
                var take = fetcher.GetType().GetMethod("TryTake");
                var dispose = fetcher.GetType().GetMethod("Dispose");

                request.Invoke(fetcher, new object[] { "Fake Artist - Topic", "Fake Song (Official Video)", 210.0 });
                var first = WaitForResult(fetcher, take, 2500);
                Check("e2e-17", "the real fetcher gets one hit from a local fake server",
                    first != null && (bool)GetField(first, "Found") && (int)GetField(first, "Sets") == 1 &&
                    server.RequestCount == 1, "requests=" + server.RequestCount);
                Check("e2e-18", "the real fetcher sends the cleaned title and artist in the one request",
                    server.LastRequest.StartsWith("GET /api/search?track_name=Fake%20Song&artist_name=Fake%20Artist HTTP/1.1",
                        StringComparison.Ordinal), server.LastRequest.Split('\r')[0]);
                var cachedPath = Path.Combine(folder, "Fake Artist - Fake Song.lrc");
                var cacheDetail = File.Exists(cachedPath)
                    ? File.ReadAllText(cachedPath).Replace("\r", " ").Replace("\n", " | ")
                    : "missing; files: " + string.Join(", ", Directory.GetFiles(folder));
                Check("e2e-19", "the real fetcher writes the hit as Fake Artist - Fake Song.lrc",
                    File.Exists(cachedPath) && File.ReadAllText(cachedPath).Contains("[00:01.00]fake first line"),
                    cacheDetail);

                // The runtime's local-file path must keep the lrclib.net source of a cached
                // hit, skip cached miss notes, and not treat a user's own file as an online hit.
                var parsedHit = File.Exists(cachedPath)
                    ? LyricFormat.Parse(File.ReadAllText(cachedPath), cachedPath, 3.4)
                    : null;
                var localCandidate = parsedHit != null
                    ? LyricPick.FileCandidate("Fake Artist - Topic", "Fake Song (Official Video)", cachedPath, parsedHit)
                    : default(LyricCandidate);
                Check("e2e-21", "a cached lookup hit keeps its lrclib.net source in the runtime path",
                    parsedHit != null && localCandidate.Source == "lrclib.net" && localCandidate.Id == "lrclib #77",
                    localCandidate.Source + " " + localCandidate.Id);

                var library = new LyricLibrary(folder);
                var libraryFiles = library.Refresh();
                Check("e2e-22", "the cached hit is a normal lyric file in the lyrics folder",
                    libraryFiles.Count == 1 &&
                    string.Equals(Path.GetFileName(libraryFiles[0]), "Fake Artist - Fake Song.lrc",
                        StringComparison.Ordinal), "files=" + libraryFiles.Count);

                LyricCache.WriteMiss(folder, "Nobody", "Unheard Song", DateTime.UtcNow,
                    "no lyrics were found on lrclib.net");
                var userPath = Path.Combine(folder, "User Artist - User Song.lrc");
                File.WriteAllText(userPath, "[length:02:00]\r\n[00:01.00]user words\r\n");
                libraryFiles = library.Refresh();
                Check("e2e-23", "a cached miss .lrc is skipped by the lyric library and file cycle",
                    libraryFiles.Count == 2 && library.Match("Nobody", "Unheard Song") == null &&
                    string.Equals(library.Next(cachedPath), userPath, StringComparison.OrdinalIgnoreCase),
                    "files=" + libraryFiles.Count + ", next=" + Path.GetFileName(library.Next(cachedPath) ?? ""));

                var hasSets = fetcher.GetType().GetMethod("HasSets");
                Check("e2e-24", "a user's own lyric file does not count as a cached online hit",
                    (bool)hasSets.Invoke(fetcher, new object[] { "Fake Artist - Topic", "Fake Song (Official Video)" }) &&
                    !(bool)hasSets.Invoke(fetcher, new object[] { "User Artist", "User Song" }),
                    "hit=" + hasSets.Invoke(fetcher, new object[] { "Fake Artist - Topic", "Fake Song (Official Video)" }) +
                    ", user=" + hasSets.Invoke(fetcher, new object[] { "User Artist", "User Song" }));

                request.Invoke(fetcher, new object[] { "Fake Artist - Topic", "Fake Song (Official Video)", 210.0 });
                var second = WaitForResult(fetcher, take, 2500);
                Check("e2e-20", "the real fetcher reuses the cache without a second network request",
                    second != null && (bool)GetField(second, "Found") && (bool)GetField(second, "Cached") &&
                    server.RequestCount == 1, "requests=" + server.RequestCount);
                dispose.Invoke(fetcher, null);
                fetcher = null;
            }
            finally
            {
                if (fetcher != null)
                {
                    try
                    {
                        fetcher.GetType().GetMethod("Dispose").Invoke(fetcher, null);
                    }
                    catch (Exception)
                    {
                        // already disposed
                    }
                }
                server.Dispose();
                SetField(_settings, "CacheFolderPath", oldCache);
                SetField(_settings, "LyricsFolderPath", oldLyrics);
                try
                {
                    Directory.Delete(folder, true);
                }
                catch (Exception)
                {
                    // The temp folder is best effort.
                }
            }
        }

        private static object WaitForResult(object fetcher, MethodInfo take, int timeoutMs)
        {
            var until = DateTime.UtcNow.AddMilliseconds(timeoutMs);
            while (DateTime.UtcNow < until)
            {
                var args = new object[] { null };
                if ((bool)take.Invoke(fetcher, args))
                {
                    return args[0];
                }

                Thread.Sleep(20);
            }

            return null;
        }

        private static object GetField(object target, string name)
        {
            return target.GetType().GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
                .GetValue(target);
        }

        private sealed class E2EFakeServer : IDisposable
        {
            private readonly TcpListener _listener;
            private readonly int _status;
            private readonly string _body;
            private readonly List<string> _requests = new List<string>();

            public E2EFakeServer(string body, int status = 200)
            {
                _status = status;
                _body = body ?? string.Empty;
                _listener = new TcpListener(IPAddress.Loopback, 0);
                _listener.Start();
                BaseUrl = "http://127.0.0.1:" + ((IPEndPoint)_listener.LocalEndpoint).Port;
                var thread = new Thread(AcceptLoop) { IsBackground = true };
                thread.Start();
            }

            public string BaseUrl { get; private set; }

            public int RequestCount
            {
                get { lock (_requests) { return _requests.Count; } }
            }

            public string LastRequest
            {
                get
                {
                    lock (_requests)
                    {
                        return _requests.Count == 0 ? string.Empty : _requests[_requests.Count - 1];
                    }
                }
            }

            private void AcceptLoop()
            {
                while (true)
                {
                    TcpClient client;
                    try
                    {
                        client = _listener.AcceptTcpClient();
                    }
                    catch (Exception)
                    {
                        return;
                    }

                    var worker = new Thread(delegate() { Handle(client); }) { IsBackground = true };
                    worker.Start();
                }
            }

            private void Handle(TcpClient client)
            {
                try
                {
                    using (client)
                    {
                        var stream = client.GetStream();
                        stream.ReadTimeout = 2000;
                        var raw = new StringBuilder();
                        var buffer = new byte[4096];
                        while (raw.Length < 16384)
                        {
                            var read = stream.Read(buffer, 0, buffer.Length);
                            if (read <= 0)
                            {
                                break;
                            }

                            raw.Append(Encoding.ASCII.GetString(buffer, 0, read));
                            if (raw.ToString().IndexOf("\r\n\r\n", StringComparison.Ordinal) >= 0)
                            {
                                break;
                            }
                        }

                        lock (_requests)
                        {
                            _requests.Add(raw.ToString());
                        }

                        var bodyBytes = Encoding.UTF8.GetBytes(_body);
                        var reason = _status == 200 ? "OK" : "Error";
                        var head = "HTTP/1.1 " + _status + " " + reason + "\r\n" +
                                   "Content-Type: application/json; charset=utf-8\r\n" +
                                   "Content-Length: " + bodyBytes.Length + "\r\n" +
                                   "Connection: close\r\n\r\n";
                        var headBytes = Encoding.ASCII.GetBytes(head);
                        stream.Write(headBytes, 0, headBytes.Length);
                        stream.Write(bodyBytes, 0, bodyBytes.Length);
                        stream.Flush();
                    }
                }
                catch (Exception)
                {
                    // The client may have closed early.
                }
            }

            public void Dispose()
            {
                try
                {
                    _listener.Stop();
                }
                catch (Exception)
                {
                    // already stopped
                }
            }
        }

        /// <summary>
        /// 1.39.0: the hook self-check on the loaded Unity references, the polling path with
        /// patching disabled and no Harmony patch active, the media session worker thread,
        /// and a forced throw in each part one at a time while the game-facing frame and
        /// the rest of the mod carry on.
        /// </summary>
        private static void Check139HooksAndParts()
        {
            var pluginAsm = typeof(Settings).Assembly;
            var hooksType = pluginAsm.GetType("LiftoffLyrics.GameHooks", false);
            Check("e2e-25", "the optional Harmony hook layer is in the built plugin",
                hooksType != null, hooksType != null ? hooksType.FullName : "missing");

            IList checks = null;
            if (hooksType != null)
            {
                var selfCheck = hooksType.GetMethod("RunSelfCheck", BindingFlags.Public | BindingFlags.Static);
                if (selfCheck != null)
                {
                    checks = selfCheck.Invoke(null, null) as IList;
                }
            }

            var passLines = new List<string>();
            var allFound = checks != null && checks.Count == 2;
            if (checks != null)
            {
                for (var i = 0; i < checks.Count; i++)
                {
                    var item = checks[i];
                    var found = (bool)item.GetType().GetField("Found").GetValue(item);
                    var line = (string)item.GetType().GetField("Line").GetValue(item);
                    passLines.Add(line);
                    allFound = allFound && found && line.StartsWith("PASS  Hook ", StringComparison.Ordinal) &&
                               line.Contains("UnityEngine.Camera") && line.Contains("Source: ");
                }
            }

            Check("e2e-26", "the load-time hook self-check passes both targets by reflection on the Unity references",
                allFound, string.Join(" | ", passLines.ToArray()));

            var installStatus = string.Empty;
            var installedPatched = true;
            var installedPolling = false;
            var installChecks = 0;
            var harmonyMade = true;
            if (hooksType != null)
            {
                var hooks = Activator.CreateInstance(hooksType, new object[] { (Action<string>)(delegate(string s) { }) });
                var install = hooksType.GetMethod("Install", BindingFlags.Public | BindingFlags.Instance);
                var returned = install != null && (bool)install.Invoke(hooks, new object[] { false });
                installedPatched = (bool)hooksType.GetProperty("Patched").GetValue(hooks);
                installedPolling = (bool)hooksType.GetProperty("Polling").GetValue(hooks);
                installStatus = (string)hooksType.GetProperty("StatusLine").GetValue(hooks);
                var list = hooksType.GetProperty("Checks").GetValue(hooks) as IList;
                installChecks = list != null ? list.Count : 0;
                var harmonyField = hooksType.GetField("_harmony", BindingFlags.NonPublic | BindingFlags.Instance);
                harmonyMade = harmonyField == null || harmonyField.GetValue(hooks) != null;
                var uninstall = hooksType.GetMethod("Uninstall", BindingFlags.Public | BindingFlags.Instance);
                if (uninstall != null)
                {
                    uninstall.Invoke(hooks, null);
                }

                Check("e2e-27", "with patching disabled the hook layer returns no patches and the polling path is active",
                    !returned && !installedPatched && installedPolling && !harmonyMade &&
                    installStatus.IndexOf("polling path active", StringComparison.Ordinal) >= 0 &&
                    installStatus.IndexOf("off by request", StringComparison.Ordinal) >= 0 && installChecks == 2,
                    installStatus + "; checks " + installChecks + "; harmony instance " + harmonyMade);
            }
            else
            {
                Check("e2e-27", "with patching disabled the hook layer returns no patches and the polling path is active",
                    false, "GameHooks missing");
            }

            Check("e2e-28", "with patching disabled no Harmony instance or patch is created at all",
                hooksType != null && !harmonyMade && !installedPatched, "harmony instance " + harmonyMade);

            // The Windows media session reader starts its own background thread. Off Windows
            // WinRT is not there, so the thread reports that reason and exits without blocking.
            var session = new WindowsMediaSession(0.5);
            var started = false;
            var threadOk = false;
            var problem = string.Empty;
            var title = string.Empty;
            try
            {
                session.Start();
                started = true;
                Thread.Sleep(150);
                var threadField = typeof(WindowsMediaSession).GetField("_thread", BindingFlags.NonPublic | BindingFlags.Instance);
                var worker = threadField != null ? threadField.GetValue(session) as Thread : null;
                threadOk = worker != null && worker.Name == "LiftoffLyricsMedia";
                problem = session.Problem ?? string.Empty;
                title = session.Snapshot().Title ?? string.Empty;
            }
            finally
            {
                session.Dispose();
            }

            Check("e2e-29", "the media session reader creates and starts its own background worker thread",
                started && threadOk, "worker thread " + threadOk + "; problem: " + problem);
            Check("e2e-30", "off Windows the media session explains itself and returns an empty snapshot",
                string.IsNullOrEmpty(title), "title '" + title + "'; " + problem);

            // Forced failure in each part, one at a time, through the real guard, report and
            // conductor queue. The paint step reads the real words of a parsed lyric track.
            var track = LyricFormat.Parse("[00:00.00]forced failure still draws\n[00:02.00]second line\n",
                Path.Combine(_lyricsDir, "forced.lrc"), PlainLineSeconds);
            var forcedConductor = new LyricConductor { PlainLineSeconds = PlainLineSeconds, LookaheadLines = 2 };
            forcedConductor.UseTrack(track);
            var names = Parts.All();
            var allOff = true;
            var allOneLine = true;
            var othersRan = true;
            var paintStillDraws = true;
            var paintFailureCarriesOn = true;
            var stopped = 0;
            for (var i = 0; i < names.Length; i++)
            {
                var bad = names[i];
                var guard = new FaultGuard();
                var report = new FirstRunReport();
                var logged = 0;
                var stepsRan = 0;
                var paintRan = false;
                var paintWords = 0;
                var gatesRan = 0;
                guard.OnFault = delegate(string part, string message)
                {
                    logged++;
                    report.Fail("Part " + part, "off: " + message);
                };
                for (var s = 0; s < names.Length; s++)
                {
                    var step = names[s];
                    guard.Run(step, delegate
                    {
                        stepsRan++;
                        if (step == bad)
                        {
                            throw new InvalidOperationException("forced " + step);
                        }

                        if (step == Parts.Paint)
                        {
                            paintRan = true;
                            paintWords = forcedConductor.Queue.Window.Count;
                        }

                        if (step == Parts.Gates)
                        {
                            gatesRan++;
                        }
                    });
                }

                var page = report.Render("Liftoff Lyrics 1.39.0 - forced failure proof", "Rollback: none");
                var oneLine = logged == 1 && report.Count == 1 &&
                              page.IndexOf("FAIL  Part " + bad + ": off: forced " + bad, StringComparison.Ordinal) >= 0;
                allOff = allOff && guard.IsOff(bad) && !guard.Run(bad, delegate { stopped++; });
                allOneLine = allOneLine && oneLine;
                othersRan = othersRan && stepsRan == names.Length;
                if (bad == Parts.Paint)
                {
                    paintFailureCarriesOn = paintFailureCarriesOn && !paintRan && gatesRan == 1;
                }
                else
                {
                    paintStillDraws = paintStillDraws && paintRan && paintWords > 0;
                }
            }

            Check("e2e-31", "a forced throw in each of the " + names.Length + " parts turns only that part off",
                allOff && stopped == 0, "off " + allOff + "; later runs " + stopped);
            Check("e2e-32", "each forced failure writes exactly one clear report line",
                allOneLine, allOneLine ? string.Empty : "missing a Part line");
            Check("e2e-33", "after every forced failure the game-facing frame still runs every other part",
                othersRan, othersRan ? string.Empty : "a step did not run");
            Check("e2e-34", "after every non-paint failure the wall paint step still reads real lyric words",
                paintStillDraws, paintStillDraws ? string.Empty : "paint step did not read words");
            Check("e2e-35", "when the wall paint itself fails, the gate step and the rest of the frame carry on",
                paintFailureCarriesOn, paintFailureCarriesOn ? string.Empty : "gate step did not run");
        }

        /// <summary>
        /// 1.42.0: the built plugin carries the independent Canvas path and the core rules
        /// name both paths in the self-test and the state JSON. Nothing here calls Unity code.
        /// </summary>
        private static void Check142DrawPaths()
        {
            var pluginAsm = typeof(Settings).Assembly;
            var canvasType = pluginAsm.GetType("LiftoffLyrics.CanvasWordsView", false);
            var canvasTextType = pluginAsm.GetType("LiftoffLyrics.CanvasTextPath", false);
            var selfTestType = pluginAsm.GetType("LiftoffLyrics.SelfTestView", false);
            Check("e2e-36", "the built plugin carries the independent world-space Canvas path",
                canvasType != null && canvasTextType != null && selfTestType != null,
                "CanvasWordsView " + (canvasType != null) + "; CanvasTextPath " + (canvasTextType != null) +
                "; SelfTestView " + (selfTestType != null));

            var meshLabel = DrawPaths.SelfTestDrawn(DrawPaths.Mesh);
            var canvasLabel = DrawPaths.SelfTestDrawn(DrawPaths.Canvas);
            var router = new WordDrawRouter();
            var canvasCalls = 0;
            var meshDisabled = router.Draw(LoadSelfTest.Word, false, delegate { return true; },
                true, delegate { canvasCalls++; return true; });
            Check("e2e-37", "the self-test and router name mesh then canvas, with canvas forced by disabling mesh",
                meshLabel == "selftest: drawn: mesh" && canvasLabel == "selftest: drawn: canvas" &&
                meshDisabled && router.ActivePath == DrawPaths.Canvas && canvasCalls == 1 &&
                DrawPaths.WordPathFromSelfTest(canvasLabel) == DrawPaths.Canvas,
                meshLabel + " / " + canvasLabel + " / active " + router.ActivePath);

            var state = new RunStateFacts
            {
                DrawPath = DrawPaths.Polling,
                WordPath = DrawPaths.Canvas,
                SelfTest = canvasLabel
            };
            var json = RunState.Build(state);
            Check("e2e-38", "state JSON names drawPath polling, wordPath canvas and selftest drawn: canvas",
                json.Contains("\"drawPath\": \"polling\"") &&
                json.Contains("\"wordPath\": \"canvas\"") &&
                json.Contains("\"selftest\": \"selftest: drawn: canvas\""),
                json.Replace("\r", "").Replace("\n", " "));
        }

        /// <summary>
        /// 1.44.0 - One key proves it: the built plugin carries the demo timeline, the proof
        /// report and the demo view; the headless proof lines reach the report and state JSON.
        /// </summary>
        private static void Check143Proof()
        {
            var pluginAsm = typeof(Settings).Assembly;
            var demoViewType = pluginAsm.GetType("LiftoffLyrics.DemoView", false);
            var proofType = pluginAsm.GetType("LiftoffLyrics.Core.ProofReport", false);
            var playbackType = pluginAsm.GetType("LiftoffLyrics.Core.DemoPlayback", false);
            var sessionType = pluginAsm.GetType("LiftoffLyrics.Core.ProofSession", false);
            Check("e2e-39", "the built plugin carries DemoView, ProofSession and ProofReport",
                demoViewType != null && proofType != null && playbackType != null && sessionType != null,
                "DemoView " + (demoViewType != null) + "; ProofSession " + (sessionType != null) +
                "; ProofReport " + (proofType != null));

            var spot = DemoTimeline.WordAt(11);
            var words = DemoTimeline.Words();
            Check("e2e-40", "the built plugin bundles twelve fixed demo words over twelve seconds",
                DemoTimeline.WordCount == 12 && words.Length == 12 &&
                Math.Abs(DemoTimeline.DurationSeconds - 12.0) < 1e-9 &&
                spot != null && spot.Text == "PROVES" && Math.Abs(spot.Time - 11.0) < 1e-9,
                "words " + words.Length + "; duration " + DemoTimeline.DurationSeconds +
                "; last " + (spot != null ? spot.Text : "none"));

            var facts = new ProofFacts
            {
                PluginVersion = "1.44.0",
                CameraName = "Main Camera",
                DrawPath = DrawPaths.Polling,
                WordPath = DrawPaths.Canvas,
                DemoDrawn = 12,
                DemoTotal = 12,
                DemoPath = DrawPaths.Canvas,
                IdleFrames = 120,
                DemoFrames = 720,
                IdleAverageMs = 10.0,
                DemoAverageMs = 10.2,
                MediaReadOk = true,
                MediaValue = "no song playing; reader ready (Windows media session)",
                ReportWrittenOk = true,
                ReportValue = "liftofflyrics-report.txt and liftofflyrics-state.json"
            };
            var lines = ProofReport.BuildLines(facts);
            var report = RunReport.Build(new RunReportFacts
            {
                PluginVersion = "1.44.0",
                Reason = "proof",
                When = "2026-12-15 12:00:00",
                ProofLines = new List<string>(lines)
            });
            var state = RunState.Build(new RunStateFacts
            {
                WrittenAt = "2026-12-15 12:00:00",
                Reason = "proof",
                DrawPath = DrawPaths.Polling,
                WordPath = DrawPaths.Canvas,
                SelfTest = "selftest: drawn: canvas",
                ProofLines = new List<string>(lines)
            });
            var reportHasAll = true;
            for (var i = 0; i < lines.Length; i++)
            {
                reportHasAll = reportHasAll && report.Contains(lines[i]);
            }

            var stateOk = false;
            using (var doc = JsonDocument.Parse(state))
            {
                JsonElement proof;
                if (doc.RootElement.TryGetProperty("proof", out proof) &&
                    proof.ValueKind == JsonValueKind.Array && proof.GetArrayLength() == 9)
                {
                    stateOk = true;
                    for (var i = 0; i < lines.Length; i++)
                    {
                        stateOk = stateOk && proof[i].GetString() == lines[i];
                    }
                }
            }

            Check("e2e-41", "nine exact proof lines (six existing plus three frame lines) reach the report and state proof array",
                lines.Length == 9 && lines[3].Contains("12/12") && lines[3].Contains("canvas") &&
                lines[6] == "PASS  frame: idle 10.00 ms avg over 120 frames" &&
                lines[7] == "PASS  frame: demo 10.20 ms avg over the demo" &&
                lines[8] == "PASS  frame: delta 0.20 ms" &&
                reportHasAll && stateOk,
                lines.Length > 8 ? lines[8] : "no frame line");

            var failFacts = new ProofFacts
            {
                PluginVersion = "1.44.0",
                CameraName = "Main Camera",
                DrawPath = DrawPaths.Polling,
                WordPath = DrawPaths.None,
                DemoDrawn = 0,
                DemoTotal = 12,
                MeshFailure = "TMP shader missing",
                CanvasFailure = "no built-in font",
                MediaReadOk = true,
                MediaValue = "no song playing; reader ready (Windows media session)",
                ReportWrittenOk = true,
                ReportValue = "liftofflyrics-report.txt and liftofflyrics-state.json"
            };
            var failLines = ProofReport.BuildLines(failFacts);
            Check("e2e-42", "a forced both-path failure names mesh and canvas reasons on one FAIL line",
                failLines[3].StartsWith("FAIL  words drawn from the demo: 0/12", StringComparison.Ordinal) &&
                failLines[3].Contains("mesh: TMP shader missing") &&
                failLines[3].Contains("canvas: no built-in font"),
                failLines[3]);

            var slowFacts = new ProofFacts
            {
                PluginVersion = "1.44.0",
                CameraName = "Main Camera",
                DrawPath = DrawPaths.Polling,
                WordPath = DrawPaths.Mesh,
                DemoDrawn = 12,
                DemoTotal = 12,
                DemoPath = DrawPaths.Mesh,
                IdleFrames = 120,
                DemoFrames = 720,
                IdleAverageMs = 10.0,
                DemoAverageMs = 10.35,
                MediaReadOk = true,
                MediaValue = "no song playing; reader ready (Windows media session)",
                ReportWrittenOk = true,
                ReportValue = "liftofflyrics-report.txt and liftofflyrics-state.json"
            };
            var slowLines = ProofReport.BuildLines(slowFacts);
            var invalidFacts = new ProofFacts
            {
                PluginVersion = "1.44.0",
                CameraName = "Main Camera",
                DrawPath = DrawPaths.Polling,
                WordPath = DrawPaths.Mesh,
                DemoDrawn = 12,
                DemoTotal = 12,
                DemoPath = DrawPaths.Mesh,
                IdleFrames = 30,
                DemoFrames = 0,
                TimingInvalidReason = "scene changed during the proof run",
                MediaReadOk = true,
                MediaValue = "no song playing; reader ready (Windows media session)",
                ReportWrittenOk = true,
                ReportValue = "liftofflyrics-report.txt and liftofflyrics-state.json"
            };
            var invalidLines = ProofReport.BuildLines(invalidFacts);
            Check("e2e-43", "frame delta above 0.30 ms fails with its number and an invalid move names its reason",
                slowLines[8] == "FAIL  frame: delta 0.35 ms" &&
                invalidLines[6].StartsWith("FAIL  frame: idle invalid: ", StringComparison.Ordinal) &&
                invalidLines[7].StartsWith("FAIL  frame: demo invalid: ", StringComparison.Ordinal) &&
                invalidLines[8].StartsWith("FAIL  frame: delta invalid: ", StringComparison.Ordinal) &&
                invalidLines[8].Contains("scene changed during the proof run"),
                slowLines[8] + " | " + invalidLines[8]);
        }

        private static void Check(string id, string what, bool ok, string detail)
        {
            _checks++;
            Console.WriteLine((ok ? "PASS  " : "FAIL  ") + id + "  " + what +
                              (string.IsNullOrEmpty(detail) ? string.Empty : "   [" + detail + "]"));
            if (!ok)
            {
                Failures.Add(id);
            }
        }

        // ------------------------------------------------------------------ fixtures

        private sealed class Song
        {
            public string Artist;
            public string Title;
            public double Duration;
        }

        private sealed class Expect
        {
            public double At;
            public string Song;
            public bool SongMustMatch;
            public int Line;
            public string Text;
            public string Note;
        }

        private static List<Frame> ReadFrames(JsonElement root)
        {
            var frames = new List<Frame>(128);
            foreach (var item in root.GetProperty("frames").EnumerateArray())
            {
                frames.Add(new Frame
                {
                    T = item.GetProperty("t").GetDouble(),
                    Unix = item.GetProperty("unix").GetDouble(),
                    Title = item.GetProperty("title").GetString(),
                    Artist = item.GetProperty("artist").GetString(),
                    Album = item.GetProperty("album").GetString(),
                    Source = item.GetProperty("source").GetString(),
                    Position = item.GetProperty("position").GetDouble(),
                    Duration = item.GetProperty("duration").GetDouble(),
                    Playing = item.GetProperty("playing").GetBoolean()
                });
            }

            return frames;
        }

        private static List<Expect> ReadExpects(JsonElement root)
        {
            var list = new List<Expect>();
            foreach (var item in root.GetProperty("expects").EnumerateArray())
            {
                var song = item.GetProperty("song").GetString();
                list.Add(new Expect
                {
                    At = item.GetProperty("at").GetDouble(),
                    Song = song,
                    SongMustMatch = song == "B",
                    Line = item.GetProperty("line").GetInt32(),
                    Text = item.GetProperty("text").GetString(),
                    Note = item.GetProperty("note").GetString()
                });
            }

            return list;
        }

        private static Song ReadSong(JsonElement root, string name)
        {
            var song = root.GetProperty("songs").GetProperty(name);
            return new Song
            {
                Artist = song.GetProperty("artist").GetString(),
                Title = song.GetProperty("title").GetString(),
                Duration = song.GetProperty("duration").GetDouble()
            };
        }

        private static void Dispose()
        {
            try
            {
                _mediaDispose.Invoke(_media, null);
            }
            catch (Exception)
            {
                // a background thread that will not stop is not this test's business
            }

            try
            {
                _fetchDispose.Invoke(_fetcher, null);
            }
            catch (Exception)
            {
            }
        }
    }
}
