using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace LiftoffLyrics.Core
{
    /// <summary>The view samples the surface search uses, shared by the plugin and the benchmark.</summary>
    public static class RayFan
    {
        // Low on purpose: words sit where a painter would put them, not in the sky.
        public static readonly double[] X = { 0.10, 0.27, 0.50, 0.73, 0.90 };
        public static readonly double[] Y = { 0.30, 0.40, 0.50 };

        public const int Count = 15;

        /// <summary>Sample i of the fan, 0 = bottom left of the view, 1 = top right.</summary>
        public static void Sample(int index, double viewAngleDegrees, out double x, out double y)
        {
            var i = ((index % Count) + Count) % Count;
            x = X[i % X.Length];
            y = Y[i / X.Length];

            // Pull the samples towards the centre when the user asks for a narrow fan.
            var centreShift = Math.Max(0.0, Math.Min(1.0, 1.0 - viewAngleDegrees / 180.0));
            x = 0.5 + (x - 0.5) * (1.0 - centreShift * 0.35);
        }
    }

    /// <summary>What a lyric lookup returned. Both lyric forms can be present.</summary>
    public struct FoundLyrics
    {
        public bool Found;
        public bool Synced;
        public string SyncedText;
        public string PlainText;
        public string MatchedArtist;
        public string MatchedTitle;

        public static readonly FoundLyrics NotFound = new FoundLyrics();
    }

    /// <summary>One lookup in the plan, and whether it is the fuzzy tier.</summary>
    public struct LrclibQuery
    {
        public string Url;
        public bool Fuzzy;

        public LrclibQuery(string url, bool fuzzy)
        {
            Url = url;
            Fuzzy = fuzzy;
        }
    }

    /// <summary>
    /// Talks to LRCLIB, the free synced-lyric service: no account, no key, no payment.
    /// The documented search endpoint takes the exact cleaned title and artist. One song
    /// change makes one request; no extra search tiers or listening data are sent.
    /// </summary>
    public static class LrclibApi
    {
        public const string Host = "https://lrclib.net";
        public const string Endpoint = "/api/search";

        /// <summary>
        /// The one request for a song: the documented search endpoint with the cleaned title
        /// and artist as query parameters. No duration, no free-text search, no history.
        /// </summary>
        public static IList<LrclibQuery> QueryPlan(string artist, string title, double duration)
        {
            var plan = new List<LrclibQuery>(1);
            var url = SearchUrl(Host, artist, title);
            if (url.Length > 0)
            {
                plan.Add(new LrclibQuery(url, false));
            }

            return plan;
        }

        /// <summary>1.108.0: the documented free-text LRCLIB search URL for song keywords.</summary>
        public static string KeywordUrl(string baseUrl, string query)
        {
            var clean = (query ?? string.Empty).Trim();
            if (clean.Length == 0)
            {
                return string.Empty;
            }

            var root = string.IsNullOrEmpty(baseUrl) ? Host : baseUrl.TrimEnd('/');
            return root + Endpoint + "?q=" + Uri.EscapeDataString(clean);
        }

        /// <summary>The documented LRCLIB search URL for a title and artist, or empty when title is empty.</summary>
        public static string SearchUrl(string baseUrl, string artist, string title)
        {
            string cleanArtist;
            string cleanTitle;
            TitleClean.ArtistAndTitle(artist, title, out cleanArtist, out cleanTitle);
            cleanTitle = TitleClean.Clean(cleanTitle);
            cleanArtist = TitleClean.CleanArtist(cleanArtist);
            if (string.IsNullOrEmpty(cleanTitle))
            {
                return string.Empty;
            }

            var root = string.IsNullOrEmpty(baseUrl) ? Host : baseUrl.TrimEnd('/');
            var t = Uri.EscapeDataString(cleanTitle);
            var a = string.IsNullOrEmpty(cleanArtist) ? string.Empty : Uri.EscapeDataString(cleanArtist);
            return root + Endpoint + "?track_name=" + t + (a.Length > 0 ? "&artist_name=" + a : string.Empty);
        }

        /// <summary>The URL list carries the one request (kept for older callers and tests).</summary>
        public static IList<string> QueryUrls(string artist, string title, double duration)
        {
            var plan = QueryPlan(artist, title, duration);
            var urls = new List<string>(plan.Count);
            for (var i = 0; i < plan.Count; i++)
            {
                urls.Add(plan[i].Url);
            }

            return urls;
        }

        /// <summary>True when the answer looks like a JSON object or array, not a broken page.</summary>
        public static bool IsValidAnswer(string json)
        {
            if (string.IsNullOrEmpty(json))
            {
                return false;
            }

            var text = json.Trim();
            if (text.Length < 2)
            {
                return false;
            }

            var first = text[0];
            var last = text[text.Length - 1];
            if (first == '[' && last == ']')
            {
                return true;
            }

            if (first == '{' && last == '}')
            {
                return true;
            }

            return false;
        }

        /// <summary>Read the JSON answer. Never throws; a malformed answer is "not found".</summary>
        public static FoundLyrics Parse(string json)
        {
            var result = new FoundLyrics();
            if (string.IsNullOrEmpty(json))
            {
                return result;
            }

            // A search answer is a list of records. Some of them are instrumentals or the
            // wrong song, so the first record with words wins, not the first record.
            var synced = FirstValue(json, "syncedLyrics");
            var plain = FirstValue(json, "plainLyrics");
            var title = ReadString(json, "trackName") ?? ReadString(json, "name");
            var artist = ReadString(json, "artistName");

            result.SyncedText = synced;
            result.PlainText = plain;
            result.MatchedArtist = artist ?? string.Empty;
            result.MatchedTitle = title ?? string.Empty;
            result.Synced = !string.IsNullOrEmpty(synced);
            result.Found = result.Synced || !string.IsNullOrEmpty(plain);
            return result;
        }

        /// <summary>
        /// Every record in an answer, with its own artist, title, length and text. A search
        /// answers with several recordings of the same name and they are different lengths, so
        /// the choice is made on the length, not on the order the service gave.
        /// </summary>
        public static List<LyricCandidate> ParseAll(string json)
        {
            return ParseAll(json, "lrclib.net", "lrclib");
        }

        /// <summary>1.108.0: the same parser for another service with the same record fields.</summary>
        public static List<LyricCandidate> ParseAll(string json, string sourceName, string idPrefix)
        {
            var list = new List<LyricCandidate>();
            if (string.IsNullOrEmpty(json))
            {
                return list;
            }

            var prefix = string.IsNullOrEmpty(idPrefix) ? "lyrics" : idPrefix;
            var objects = Objects(json);
            for (var i = 0; i < objects.Count; i++)
            {
                var obj = objects[i];
                var candidate = new LyricCandidate();
                var id = ReadNumber(obj, "id");
                candidate.Id = id > 0.0 ? prefix + " #" + Math.Round(id).ToString("0") : prefix;
                candidate.Artist = ReadString(obj, "artistName") ?? string.Empty;
                candidate.Title = ReadString(obj, "trackName") ?? ReadString(obj, "name") ?? string.Empty;
                candidate.Duration = ReadNumber(obj, "duration");
                var synced = ReadString(obj, "syncedLyrics");
                var plain = ReadString(obj, "plainLyrics");
                candidate.Timed = !string.IsNullOrEmpty(synced);
                candidate.Text = candidate.Timed ? synced : plain;
                candidate.Source = string.IsNullOrEmpty(sourceName) ? "lrclib.net" : sourceName;
                list.Add(candidate);
            }

            return list;
        }

        /// <summary>The top-level records of a JSON array or single object, as separate texts.</summary>
        public static List<string> Objects(string json)
        {
            var list = new List<string>(8);
            if (string.IsNullOrEmpty(json))
            {
                return list;
            }

            var start = -1;
            var depth = 0;
            var inString = false;
            for (var i = 0; i < json.Length; i++)
            {
                var ch = json[i];
                if (inString)
                {
                    if (ch == '\\')
                    {
                        i++;
                        continue;
                    }

                    if (ch == '"')
                    {
                        inString = false;
                    }

                    continue;
                }

                if (ch == '"')
                {
                    inString = true;
                    continue;
                }

                if (ch == '{')
                {
                    depth++;
                    if (depth == 1)
                    {
                        start = i;
                    }

                    continue;
                }

                if (ch == '}')
                {
                    if (depth == 1 && start >= 0)
                    {
                        list.Add(json.Substring(start, i - start + 1));
                        start = -1;
                    }

                    if (depth > 0)
                    {
                        depth--;
                    }
                }
            }

            return list;
        }

        /// <summary>Read a JSON number value, or 0 when it is missing.</summary>
        public static double ReadNumber(string json, string key)
        {
            if (string.IsNullOrEmpty(json) || string.IsNullOrEmpty(key))
            {
                return 0.0;
            }

            var needle = "\"" + key + "\"";
            var index = json.IndexOf(needle, StringComparison.Ordinal);
            if (index < 0)
            {
                return 0.0;
            }

            index += needle.Length;
            while (index < json.Length && (json[index] == ' ' || json[index] == ':'))
            {
                index++;
            }

            var start = index;
            while (index < json.Length && (char.IsDigit(json[index]) || json[index] == '.' || json[index] == '-'))
            {
                index++;
            }

            if (index <= start)
            {
                return 0.0;
            }

            double value;
            return double.TryParse(json.Substring(start, index - start),
                System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture,
                out value)
                ? value
                : 0.0;
        }

        /// <summary>The first non-empty value of a key anywhere in the page: a list may hold many.</summary>
        public static string FirstValue(string json, string key)
        {
            if (string.IsNullOrEmpty(json) || string.IsNullOrEmpty(key))
            {
                return null;
            }

            var needle = "\"" + key + "\"";
            var index = 0;
            while (index < json.Length)
            {
                var at = json.IndexOf(needle, index, StringComparison.Ordinal);
                if (at < 0)
                {
                    return null;
                }

                var value = ReadString(json.Substring(at), key);
                if (!string.IsNullOrEmpty(value))
                {
                    return value;
                }

                index = at + needle.Length;
            }

            return null;
        }

        /// <summary>Read a JSON string value, or null when it is missing or null.</summary>
        public static string ReadString(string json, string key)
        {
            if (string.IsNullOrEmpty(json))
            {
                return null;
            }

            var needle = "\"" + key + "\"";
            var index = json.IndexOf(needle, StringComparison.Ordinal);
            if (index < 0)
            {
                return null;
            }

            index += needle.Length;
            while (index < json.Length && (json[index] == ' ' || json[index] == ':'))
            {
                index++;
            }

            if (index >= json.Length || json[index] == 'n')
            {
                return null;
            }

            if (json[index] != '"')
            {
                return null;
            }

            index++;
            var sb = new StringBuilder(256);
            while (index < json.Length)
            {
                var ch = json[index++];
                if (ch == '"')
                {
                    break;
                }

                if (ch != '\\')
                {
                    sb.Append(ch);
                    continue;
                }

                if (index >= json.Length)
                {
                    break;
                }

                var escape = json[index++];
                switch (escape)
                {
                    case 'n':
                        sb.Append('\n');
                        break;
                    case 't':
                        sb.Append('\t');
                        break;
                    case 'r':
                        sb.Append('\r');
                        break;
                    case '"':
                        sb.Append('"');
                        break;
                    case '\\':
                        sb.Append('\\');
                        break;
                    case '/':
                        sb.Append('/');
                        break;
                    case 'u':
                        if (index + 4 <= json.Length)
                        {
                            int code;
                            if (int.TryParse(json.Substring(index, 4), System.Globalization.NumberStyles.HexNumber,
                                    System.Globalization.CultureInfo.InvariantCulture, out code))
                            {
                                sb.Append((char)code);
                            }

                            index += 4;
                        }

                        break;
                    default:
                        sb.Append(escape);
                        break;
                }
            }

            return sb.ToString();
        }
    }

    /// <summary>One lyric line set read from the Songs folder, with the source that found it.</summary>
    public sealed class CachedLyricSet
    {
        public string Path = string.Empty;
        public string Text = string.Empty;
        public string Source = string.Empty;
        public string Id = string.Empty;
        public string Artist = string.Empty;
        public string Title = string.Empty;
        public double RecordedDuration;
        public double TrackDuration;
    }

    /// <summary>
    /// Every lyric result found is kept in the lyrics folder as a normal .lrc file named
    /// "Artist - Song.lrc", so the second play needs no network. A miss is kept there too
    /// as a short note with a 24-hour expiry.
    /// </summary>
    public static class LyricCache
    {
        public const string FolderName = "lyrics";

        public const string MissTag = "ll-miss";
        public const string MissUntilTag = "ll-miss-until";
        public const string NoteTag = "ll-note";
        public const string LookupTag = "ll-lookup";
        public const string LookupVersion = "4";

        /// <summary>Header tag that says whether the word timing of this set was checked.</summary>
        public const string WordTag = "ll-word";

        /// <summary>Tag of a complete cache file written in the current format.</summary>
        public const string CacheTag = "ll-cache";
        public const string EndTag = "ll-end";
        public const string CacheVersion = "2";

        /// <summary>True when the lyric text has enhanced LRC word tags such as &lt;00:12.34&gt;.</summary>
        public static bool HasWordTiming(string text)
        {
            return LyricFormat.HasWordTags(text);
        }

        /// <summary>True when this set was already searched for word timing once.</summary>
        public static bool IsWordChecked(string text)
        {
            return HeaderValue(text, WordTag, string.Empty).Length > 0;
        }

        /// <summary>True when the file was written by an online lookup, not by the user.</summary>
        public static bool IsOnlineHit(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return false;
            }

            return text.IndexOf("[ll-source:", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   text.IndexOf("[ll-id:", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>
        /// Remember in a cached set that the word-timing search ran and found nothing, so
        /// the same song is not searched again on every play. A real lyric file is kept.
        /// </summary>
        public static bool MarkWordChecked(string folder, string artist, string title, string text, bool word)
        {
            if (string.IsNullOrEmpty(text) || IsMiss(text) || IsWordChecked(text))
            {
                return !string.IsNullOrEmpty(text) && IsMiss(text) == false;
            }

            var path = PathFor(folder, artist, title);
            if (ProtectsUserFile(path))
            {
                return false;
            }

            return WriteFile(path,
                "[" + WordTag + ":" + (word ? "word" : "line") + "]\n" + text);
        }

        /// <summary>True when the path holds a hand-made lyric file that a cache write must not replace.</summary>
        private static bool ProtectsUserFile(string path)
        {
            try
            {
                if (!File.Exists(path))
                {
                    return false;
                }

                var existing = FileResilience.ReadTextWithLatin1Fallback(path);
                if (existing.State != SafeFileState.Ok)
                {
                    // A corrupt cache file is backed up and replaced by WriteAtomic, as before.
                    return false;
                }

                if (string.IsNullOrEmpty(existing.Text) || IsMiss(existing.Text) ||
                    IsOnlineHit(existing.Text))
                {
                    return false;
                }

                // 1.156.38: a non-UTF-8 cache from us is truncated, and a file with no
                // complete lyric line is not a hand-made lyric file. Let the fresh set replace it.
                if (existing.Message != null &&
                    existing.Message.IndexOf("Latin-1", StringComparison.OrdinalIgnoreCase) >= 0 &&
                    IsOnlineHit(existing.Text))
                {
                    return false;
                }

                return HasLyricContent(existing.Text, path);
            }
            catch (Exception)
            {
                return true;
            }
        }

        /// <summary>The normal .lrc name: "Artist - Song.lrc".</summary>
        public static string FileName(string artist, string title)
        {
            return TitleClean.CacheFileName(artist, title) + ".lrc";
        }

        public static string PathFor(string folder, string artist, string title)
        {
            return Path.Combine(folder, FileName(artist, title));
        }

        private static bool SamePath(string a, string b)
        {
            try
            {
                return string.Equals(Path.GetFullPath(a), Path.GetFullPath(b),
                    StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>One cache file per song now; kept for older callers and tests.</summary>
        public static string SetFileName(string artist, string title, string id)
        {
            return FileName(artist, title);
        }

        /// <summary>The readable part of the cache file name for this song.</summary>
        public static string Prefix(string artist, string title)
        {
            return Path.GetFileNameWithoutExtension(FileName(artist, title));
        }

        /// <summary>
        /// Write one found line set. The header keeps its record length and the track length
        /// it was found for; the body is the lyric text itself.
        /// </summary>
        public static bool WriteSet(string folder, string artist, string title, LyricCandidate candidate,
            double trackDuration)
        {
            return WriteSet(folder, artist, title, candidate, trackDuration, true);
        }

        /// <summary>
        /// Write one found set. When wordChecked is false the file keeps no word-check mark,
        /// so a line-timed set is looked at again for word timing on the next play.
        /// </summary>
        public static bool WriteSet(string folder, string artist, string title, LyricCandidate candidate,
            double trackDuration, bool wordChecked)
        {
            return WriteSet(folder, artist, title, candidate, trackDuration, wordChecked, true);
        }

        private static bool WriteSet(string folder, string artist, string title, LyricCandidate candidate,
            double trackDuration, bool wordChecked, bool protectUserFile)
        {
            if (candidate.Text == null || candidate.Text.Length == 0)
            {
                return false;
            }

            var path = PathFor(folder, artist, title);
            if (protectUserFile && ProtectsUserFile(path))
            {
                return false;
            }

            var timing = LyricFormat.HasWordTags(candidate.Text) ? "word" : "line";
            var mark = wordChecked || timing == "word"
                ? "[" + WordTag + ":" + timing + "]\n"
                : string.Empty;
            var body = candidate.Text;
            if (!body.EndsWith("\n", StringComparison.Ordinal))
            {
                body += "\n";
            }

            return WriteFile(path,
                LyricPick.Header(candidate, trackDuration) + mark +
                "[" + CacheTag + ":" + CacheVersion + "]\n" + body +
                "[" + EndTag + ":" + CacheVersion + "]\n");
        }

        /// <summary>
        /// Keep one of his own lyric files beside the found sets, with its stated length and
        /// its source. The raw text is read here, so the caller does not need to hold it.
        /// </summary>
        public static bool WriteLocal(string folder, string artist, string title, string path,
            double recordDuration, double trackDuration)
        {
            try
            {
                if (string.IsNullOrEmpty(path) || !File.Exists(path))
                {
                    return false;
                }

                var read = FileResilience.ReadTextWithLatin1Fallback(path);
                if (read.State != SafeFileState.Ok)
                {
                    return false;
                }

                var candidate = new LyricCandidate
                {
                    Id = Path.GetFileName(path),
                    Artist = artist,
                    Title = title,
                    Duration = recordDuration,
                    Source = "your Lyrics folder",
                    Text = read.Text
                };
                var target = PathFor(folder, artist, title);
                var sameFile = SamePath(path, target);
                return WriteSet(folder, artist, title, candidate, trackDuration, true, !sameFile);
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>1.156.38: copy a local lyric file to the cache on the background writer.</summary>
        public static void WriteLocalBackground(string folder, string artist, string title, string path,
            double recordDuration, double trackDuration)
        {
            if (string.IsNullOrEmpty(path))
            {
                return;
            }

            BackgroundFileWriter.Queue(delegate
            {
                try
                {
                    if (!WriteLocal(folder, artist, title, path, recordDuration, trackDuration))
                    {
                        BackgroundFileWriter.ReportError("a lyric cache copy could not be written");
                    }
                }
                catch (Exception exception)
                {
                    // A copy that fails costs nothing: the song still plays.
                    BackgroundFileWriter.ReportError(exception.Message);
                }
            });
        }

        /// <summary>
        /// Read a cache file as UTF-8. A cache is always written as UTF-8; if strict UTF-8
        /// fails, the file is truncated or damaged and must be fetched again, never shown as
        /// Latin-1 text.
        /// </summary>
        private static bool TryReadCacheText(string path, out string text)
        {
            text = null;
            var read = FileResilience.ReadTextWithLatin1Fallback(path);
            if (read.State != SafeFileState.Ok)
            {
                return false;
            }

            if (read.Message != null &&
                read.Message.IndexOf("Latin-1", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return false;
            }

            if (IsIncompleteCache(read.Text))
            {
                return false;
            }

            text = read.Text;
            return true;
        }

        /// <summary>
        /// True when a cache file has the current-format tag but lost its end tag,
        /// so it was cut short while being written. Older files have no tag and still load.
        /// </summary>
        private static bool IsIncompleteCache(string text)
        {
            if (string.IsNullOrEmpty(text) ||
                HeaderValue(text, CacheTag, string.Empty).Length == 0)
            {
                return false;
            }

            var trimmed = text.TrimEnd();
            var end = "[" + EndTag + ":" + CacheVersion + "]";
            return !trimmed.EndsWith(end, StringComparison.OrdinalIgnoreCase);
        }

        private static bool HasLyricContent(string text, string path)
        {
            try
            {
                var parsed = LyricFormat.Parse(text, path, 3.0);
                return parsed != null && parsed.Count > 0;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>
        /// Every set already kept for this song. Reads only local files; never the network.
        /// A broken file is skipped, not fatal.
        /// </summary>
        public static List<CachedLyricSet> ReadAll(string folder, string artist, string title)
        {
            var sets = new List<CachedLyricSet>(1);
            try
            {
                if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder))
                {
                    return sets;
                }

                var path = LegacyLayout.EnsureCachePath(folder, artist, title);
                string text;
                if (!TryReadCacheText(path, out text) ||
                    string.IsNullOrEmpty(text) || IsMiss(text) || !HasLyricContent(text, path))
                {
                    return sets;
                }

                sets.Add(new CachedLyricSet
                {
                    Path = path,
                    Text = text,
                    Source = HeaderValue(text, "ll-source", "the lyrics folder"),
                    Id = HeaderValue(text, "ll-id", Path.GetFileName(path)),
                    Artist = HeaderValue(text, "ar", string.Empty),
                    Title = HeaderValue(text, "ti", string.Empty),
                    RecordedDuration = HeaderNumber(text, "length"),
                    TrackDuration = HeaderNumber(text, "ll-track")
                });
            }
            catch (Exception)
            {
                // A locked or missing folder only means no cache this run.
            }

            return sets;
        }

        /// <summary>True when the file is a cached miss note rather than lyrics.</summary>
        public static bool IsMiss(string text)
        {
            return !string.IsNullOrEmpty(text) &&
                   text.IndexOf("[" + MissTag + ":", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>When a cached miss may ask the network again; DateTime.MinValue if unreadable.</summary>
        public static DateTime MissUntil(string text)
        {
            var value = HeaderValue(text, MissUntilTag, string.Empty);
            DateTime parsed;
            if (DateTime.TryParseExact(value, "yyyy-MM-ddTHH:mm:ssZ",
                    System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.AssumeUniversal |
                    System.Globalization.DateTimeStyles.AdjustToUniversal, out parsed))
            {
                return parsed;
            }

            return DateTime.MinValue;
        }

        /// <summary>
        /// True when a miss for this song from the current lookup is still inside its
        /// 24-hour window. A miss from an older lookup is asked again once, so improved
        /// title matching applies at once.
        /// </summary>
        public static bool HasFreshMiss(string folder, string artist, string title, DateTime utcNow)
        {
            var text = Read(folder, artist, title);
            if (!IsMiss(text))
            {
                return false;
            }

            if (!string.Equals(HeaderValue(text, LookupTag, string.Empty), LookupVersion,
                    StringComparison.Ordinal))
            {
                return false;
            }

            var until = MissUntil(text);
            return until > utcNow.ToUniversalTime();
        }

        /// <summary>
        /// Keep a miss for one day with a short note. It never overwrites a real lyric file
        /// or a cached hit: a failed fresh lookup leaves existing words alone.
        /// </summary>
        public static bool WriteMiss(string folder, string artist, string title, DateTime utcNow, string reason)
        {
            var path = PathFor(folder, artist, title);
            var when = utcNow.ToUniversalTime();
            var until = when.AddDays(1.0);
            try
            {
                if (File.Exists(path))
                {
                    var existing = FileResilience.ReadTextWithLatin1Fallback(path);
                    if (existing.State == SafeFileState.Ok &&
                        !string.IsNullOrEmpty(existing.Text) && !IsMiss(existing.Text) &&
                        (!IsOnlineHit(existing.Text) || LyricLineFilter.HasRealWords(existing.Text)))
                    {
                        return false;
                    }
                }
            }
            catch (Exception)
            {
                return false;
            }

            var why = CleanHeader(reason);
            if (why.Length == 0)
            {
                why = "no lyrics found";
            }

            var stamp = when.ToString("yyyy-MM-ddTHH:mm:ssZ",
                System.Globalization.CultureInfo.InvariantCulture);
            var expiry = until.ToString("yyyy-MM-ddTHH:mm:ssZ",
                System.Globalization.CultureInfo.InvariantCulture);
            var text = "[ti:" + CleanHeader(title) + "]\n" +
                       "[ar:" + CleanHeader(artist) + "]\n" +
                       "[" + MissTag + ":" + stamp + "]\n" +
                       "[" + MissUntilTag + ":" + expiry + "]\n" +
                       "[" + LookupTag + ":" + LookupVersion + "]\n" +
                       "[" + NoteTag + ":" + why + "; cached for 24 h, try again after " + expiry + "]\n";
            return WriteFile(path, text);
        }

        /// <summary>
        /// 1.113.0: remove a cached miss note after a timeout or offline result so the next
        /// play tries the network again. A real lyric file is never removed.
        /// </summary>
        public static void ClearMiss(string folder, string artist, string title)
        {
            try
            {
                var path = PathFor(folder, artist, title);
                if (!File.Exists(path))
                {
                    return;
                }

                var read = FileResilience.ReadTextWithLatin1Fallback(path);
                if (read.State == SafeFileState.Ok && IsMiss(read.Text))
                {
                    File.Delete(path);
                }
            }
            catch (Exception)
            {
                // A miss note that cannot be removed only delays the next try; never fatal.
            }
        }

        private static string CleanHeader(string value)
        {
            return (value ?? string.Empty).Replace('\r', ' ').Replace('\n', ' ').Replace(']', ' ').Trim();
        }

        /// <summary>One header value, or the fallback when it is not there.</summary>
        public static string HeaderValue(string text, string key, string fallback)
        {
            if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(key))
            {
                return fallback;
            }

            var needle = "[" + key + ":";
            var at = text.IndexOf(needle, StringComparison.OrdinalIgnoreCase);
            if (at < 0 || at > 4096)
            {
                return fallback;
            }

            var start = at + needle.Length;
            var end = text.IndexOf(']', start);
            if (end < 0)
            {
                return fallback;
            }

            var value = text.Substring(start, end - start).Trim();
            return value.Length == 0 ? fallback : value;
        }

        /// <summary>A header number, or 0 when it is not there or not a number.</summary>
        public static double HeaderNumber(string text, string key)
        {
            var value = HeaderValue(text, key, string.Empty);
            if (value.Length == 0)
            {
                return 0.0;
            }

            return LrcParser.ReadLength(value);
        }

        public static bool Has(string folder, string artist, string title)
        {
            try
            {
                return File.Exists(LegacyLayout.EnsureCachePath(folder, artist, title));
            }
            catch (Exception)
            {
                return false;
            }
        }

        public static string Read(string folder, string artist, string title)
        {
            try
            {
                var path = LegacyLayout.EnsureCachePath(folder, artist, title);
                string text;
                if (!TryReadCacheText(path, out text))
                {
                    return null;
                }

                if (IsMiss(text))
                {
                    return text;
                }

                return HasLyricContent(text, path) ? text : null;
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>Write the cache file. A failed write is not an error: the song still plays.</summary>
        public static bool Write(string folder, string artist, string title, string content)
        {
            if (string.IsNullOrEmpty(content))
            {
                return false;
            }

            return WriteFile(PathFor(folder, artist, title), content);
        }

        private static bool WriteFile(string path, string content)
        {
            string error;
            return FileResilience.WriteAtomic(path, content, out error);
        }

        /// <summary>
        /// Make room: drop the oldest lookup cache files when the cache is bigger than the
        /// limit. User lyric files have no lookup mark and are never deleted.
        /// </summary>
        public static int Trim(string folder, int maxFiles)
        {
            var removed = 0;
            try
            {
                if (!Directory.Exists(folder) || maxFiles <= 0)
                {
                    return 0;
                }

                var all = Directory.GetFiles(folder, "*.lrc");
                var paths = new List<string>(all.Length);
                for (var i = 0; i < all.Length; i++)
                {
                    try
                    {
                        var read = FileResilience.ReadTextWithLatin1Fallback(all[i]);
                        if (read.State != SafeFileState.Ok)
                        {
                            continue;
                        }

                        var text = read.Text;
                        if (IsMiss(text) ||
                            text.IndexOf("[ll-source:", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            paths.Add(all[i]);
                        }
                    }
                    catch (Exception)
                    {
                        // A locked file is left alone.
                    }
                }

                if (paths.Count <= maxFiles)
                {
                    return 0;
                }

                paths.Sort(delegate(string a, string b)
                {
                    return File.GetLastWriteTimeUtc(a).CompareTo(File.GetLastWriteTimeUtc(b));
                });

                for (var i = 0; i < paths.Count - maxFiles; i++)
                {
                    File.Delete(paths[i]);
                    removed++;
                }
            }
            catch (Exception)
            {
                // cache housekeeping is best effort
            }

            return removed;
        }

        /// <summary>FNV-1a: the same song always gets the same name, on any machine.</summary>
        public static string StableHash(string text)
        {
            unchecked
            {
                var hash = 2166136261u;
                for (var i = 0; i < (text ?? string.Empty).Length; i++)
                {
                    hash ^= text[i];
                    hash *= 16777619u;
                }

                return hash.ToString("x8");
            }
        }
    }
}
