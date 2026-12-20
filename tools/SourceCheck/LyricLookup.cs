using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.SourceCheck
{
    /// <summary>
    /// The mod's lyric rules, outside the game: a local file in Lyrics first, then the sets
    /// kept in Songs, then lrclib.net (artist and title, title alone, then the fuzzy tier).
    /// Every set is saved to Songs with its length and source, and only a set within three
    /// seconds of the track is used.
    /// </summary>
    internal sealed class LyricLookup
    {
        private readonly string _lyricsFolder;
        private readonly string _songsFolder;
        private readonly bool _online;
        private readonly object _lock = new object();
        private readonly LyricLibrary _library;
        private int _token;
        private string _key = string.Empty;
        private string _file = string.Empty;
        private string _fit = "no song yet";
        private string _detail = string.Empty;

        public LyricLookup(string lyricsFolder, string songsFolder, bool online)
        {
            _lyricsFolder = lyricsFolder;
            _songsFolder = songsFolder;
            _online = online;
            Directory.CreateDirectory(_lyricsFolder);
            Directory.CreateDirectory(_songsFolder);
            _library = new LyricLibrary(_lyricsFolder) { PlainLineSeconds = 3.4 };
            _library.Refresh();
        }

        public string File
        {
            get { lock (_lock) { return _file; } }
        }

        public string Fit
        {
            get { lock (_lock) { return _fit; } }
        }

        /// <summary>One line about where the words came from, for the summary.</summary>
        public string Detail
        {
            get { lock (_lock) { return _detail; } }
        }

        public string SongsFolder
        {
            get { return _songsFolder; }
        }

        /// <summary>Start a lookup for this song. A second call for the same song does nothing.</summary>
        public void Begin(string artist, string title, double duration)
        {
            var key = TitleClean.Key(artist, title);
            if (key.Length == 0)
            {
                return;
            }

            int token;
            lock (_lock)
            {
                if (key == _key)
                {
                    return;
                }

                _key = key;
                _file = string.Empty;
                _fit = "looking up lyrics...";
                _detail = string.Empty;
                token = ++_token;
            }

            var thread = new Thread(delegate() { Run(token, artist, title, duration); });
            thread.IsBackground = true;
            thread.Start();
        }

        private void Run(int token, string artist, string title, double duration)
        {
            try
            {
                // 1. His own lyric file in Lyrics.
                _library.Refresh();
                var path = _library.Match(artist, title);
                if (path != null)
                {
                    var local = _library.Load(path, 3.4);
                    if (local != null && local.Count > 0)
                    {
                        var stated = LyricPick.KnownLength(local);
                        var fit = LyricPick.Fit(stated, duration);
                        if (fit == LyricFit.Fit || fit == LyricFit.UnknownLength)
                        {
                            Set(token, Path.GetFileName(path), FitText(stated, duration, fit),
                                "your Lyrics folder (" + local.Count + " lines)");
                            return;
                        }

                        // A local file of the wrong length is another recording: note it and
                        // let the kept sets and the lookup try.
                        lock (_lock)
                        {
                            if (token == _token)
                            {
                                _detail = "local file " + Path.GetFileName(path) + " is " +
                                          Math.Round(stated).ToString("0", CultureInfo.InvariantCulture) +
                                          " s, not within 3 s of the track; ";
                            }
                        }
                    }
                }

                // 2. Sets already kept in Songs.
                var sets = LyricCache.ReadAll(_songsFolder, artist, title);
                var cachedBest = -1;
                var cachedBestScore = double.MinValue;
                var cachedFit = string.Empty;
                var cachedFile = string.Empty;
                for (var i = 0; i < sets.Count; i++)
                {
                    var track = LyricFormat.Parse(sets[i].Text, sets[i].Path, 3.4);
                    if (track == null || track.Count == 0)
                    {
                        continue;
                    }

                    var stated = LyricPick.KnownLength(track);
                    if (stated <= 1.0 && sets[i].RecordedDuration > 1.0)
                    {
                        stated = sets[i].RecordedDuration;
                    }

                    var fit = LyricPick.Fit(stated, duration);
                    if (fit != LyricFit.Fit && !(duration <= 1.0 && fit == LyricFit.UnknownLength))
                    {
                        continue;
                    }

                    var score = (track.HasTimings ? 100.0 : 0.0) -
                                (duration > 1.0 ? Math.Abs(stated - duration) : 0.0);
                    if (score > cachedBestScore)
                    {
                        cachedBestScore = score;
                        cachedBest = i;
                        cachedFit = FitText(stated, duration, fit);
                        cachedFile = Path.GetFileName(sets[i].Path);
                    }
                }

                if (cachedBest >= 0)
                {
                    Set(token, cachedFile, cachedFit, "Songs folder (" + sets.Count + " set(s) kept)");
                    return;
                }

                // 3. lrclib.net: artist and title, title alone, then the fuzzy tier.
                if (!_online)
                {
                    Set(token, string.Empty, NoSetText(duration, false), "online lookup is off");
                    return;
                }

                var plan = LrclibApi.QueryPlan(artist, title, duration);
                var seen = new HashSet<string>(StringComparer.Ordinal);
                var kept = 0;
                var named = 0;
                for (var q = 0; q < plan.Count; q++)
                {
                    var body = Get(plan[q].Url);
                    if (body == null)
                    {
                        continue;
                    }

                    var records = LrclibApi.ParseAll(body);
                    var usable = new List<LyricCandidate>(records.Count);
                    for (var r = 0; r < records.Count; r++)
                    {
                        var record = records[r];
                        if (string.IsNullOrEmpty(record.Text))
                        {
                            continue;
                        }

                        var matches = plan[q].Fuzzy
                            ? LyricMatch.FuzzyNamesMatch(record.Artist, record.Title, artist, title)
                            : LyricPick.NamesMatch(record.Artist, record.Title, artist, title);
                        if (!matches)
                        {
                            continue;
                        }

                        named++;
                        var fingerprint = (record.Id ?? string.Empty) + "|" + LyricCache.StableHash(record.Text);
                        if (!seen.Add(fingerprint))
                        {
                            continue;
                        }

                        record.Source = plan[q].Fuzzy ? "lrclib.net (fuzzy)" : "lrclib.net";
                        if (LyricCache.WriteSet(_songsFolder, artist, title, record, duration))
                        {
                            kept++;
                        }

                        usable.Add(record);
                    }

                    var pick = plan[q].Fuzzy
                        ? LyricMatch.ChooseFuzzy(usable, duration, artist, title)
                        : LyricPick.Choose(usable, duration, artist, title);
                    if (!pick.Found)
                    {
                        continue;
                    }

                    var chosen = pick.Record;
                    var file = LyricCache.SetFileName(artist, title, chosen.Id);
                    Set(token, file, FitText(chosen.Duration, duration, LyricFit.Fit),
                        "lrclib.net " + (plan[q].Fuzzy ? "fuzzy" : "exact") + " lookup (" + kept +
                        " set(s) saved to Songs)");
                    return;
                }

                if (kept > 0 || named > 0)
                {
                    Set(token, string.Empty, NoFitText(duration, named), "lrclib.net found " + named +
                        " named set(s), " + kept + " saved to Songs");
                    return;
                }

                Set(token, string.Empty, NoSetText(duration, true), "lrclib.net found nothing");
            }
            catch (Exception exception)
            {
                Set(token, string.Empty, "lookup failed: " + exception.GetType().Name + ": " + exception.Message,
                    "lookup error");
            }
        }

        private void Set(int token, string file, string fit, string detail)
        {
            lock (_lock)
            {
                if (token != _token)
                {
                    return;
                }

                _file = file ?? string.Empty;
                _fit = fit ?? string.Empty;
                _detail = detail ?? string.Empty;
            }
        }

        private static string FitText(double setSeconds, double trackSeconds, LyricFit fit)
        {
            var track = Math.Round(Math.Max(0.0, trackSeconds)).ToString("0", CultureInfo.InvariantCulture) + " s";
            if (fit == LyricFit.UnknownLength || setSeconds <= 1.0)
            {
                return "length not stated; track " + track + ", check the timing";
            }

            var set = Math.Round(setSeconds).ToString("0", CultureInfo.InvariantCulture);
            return fit == LyricFit.Fit
                ? set + " s against track " + track + ", fits within 3 s"
                : set + " s against track " + track + ", does not fit within 3 s";
        }

        private static string NoFitText(double duration, int found)
        {
            return "no fit: track " + Math.Round(Math.Max(0.0, duration)).ToString("0", CultureInfo.InvariantCulture) +
                   " s; " + found + " set(s) found, none within 3 s";
        }

        private static string NoSetText(double duration, bool online)
        {
            return "no set found for track " +
                   Math.Round(Math.Max(0.0, duration)).ToString("0", CultureInfo.InvariantCulture) +
                   " s" + (online ? " (lrclib.net)" : " (online lookup off)");
        }

        /// <summary>A blocking GET on the lookup thread. Null on any problem.</summary>
        private static string Get(string url)
        {
            HttpWebRequest request = null;
            try
            {
                request = (HttpWebRequest)WebRequest.Create(url);
                request.Method = "GET";
                request.UserAgent = "LiftoffLyrics/1.156.26";
                request.Accept = "application/json";
                request.Timeout = 5000;
                request.ReadWriteTimeout = 5000;
                request.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
                using (var response = (HttpWebResponse)request.GetResponse())
                using (var stream = response.GetResponseStream())
                {
                    if (stream == null)
                    {
                        return null;
                    }

                    using (var reader = new StreamReader(stream, Encoding.UTF8))
                    {
                        return reader.ReadToEnd();
                    }
                }
            }
            catch (Exception)
            {
                return null;
            }
            finally
            {
                if (request != null)
                {
                    request.Abort();
                }
            }
        }
    }
}
