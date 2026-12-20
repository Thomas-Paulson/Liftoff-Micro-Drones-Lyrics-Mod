using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace LiftoffLyrics.Core
{
    /// <summary>
    /// 1.109.0: word-level lyrics from lrcmux.dev. Its /get endpoint returns lines with a
    /// word list and start/end times in milliseconds (Deezer and KuGou word sync). The
    /// answer is turned into enhanced LRC, so the cached .lrc keeps exact word times and
    /// the normal parser reads them back.
    /// </summary>
    public static class LrcmuxWordSync
    {
        public const string Endpoint = "/get";

        /// <summary>The word-sync request URL for one song, or empty when the title is empty.</summary>
        public static string GetUrl(string baseUrl, string artist, string title, double duration)
        {
            string cleanArtist;
            string cleanTitle;
            TitleClean.ArtistAndTitle(artist, title, out cleanArtist, out cleanTitle);
            cleanTitle = TitleClean.Clean(cleanTitle);
            cleanArtist = TitleClean.CleanArtist(cleanArtist);
            if (cleanTitle.Length == 0)
            {
                return string.Empty;
            }

            var root = string.IsNullOrEmpty(baseUrl) ? LrcmuxApi.Host : baseUrl.TrimEnd('/');
            var url = root + Endpoint + "?artist=" + Uri.EscapeDataString(cleanArtist) +
                      "&title=" + Uri.EscapeDataString(cleanTitle);
            if (duration > 1.0 && !double.IsNaN(duration) && !double.IsInfinity(duration))
            {
                url += "&duration=" + Math.Round(duration).ToString("0", CultureInfo.InvariantCulture);
            }

            return url + "&format=json";
        }

        /// <summary>
        /// Read a lrcmux /get JSON answer. Returns true when it holds real timed lines.
        /// <paramref name="wordSynced"/> is true only when at least one line has two or more
        /// timed words, so a line-only answer does not replace a line-synced hit.
        /// </summary>
        public static bool TryParse(string json, out string lrc, out bool wordSynced, out string provider,
            out string artist, out string title, out double duration)
        {
            lrc = null;
            wordSynced = false;
            provider = string.Empty;
            artist = string.Empty;
            title = string.Empty;
            duration = 0.0;
            if (string.IsNullOrEmpty(json))
            {
                return false;
            }

            var linesJson = ArrayAfter(json, "lines");
            if (string.IsNullOrEmpty(linesJson))
            {
                return false;
            }

            var track = ObjectAfter(json, "track");
            if (!string.IsNullOrEmpty(track))
            {
                artist = LrclibApi.ReadString(track, "artist") ?? string.Empty;
                title = LrclibApi.ReadString(track, "title") ?? string.Empty;
                duration = LrclibApi.ReadNumber(track, "duration");
            }

            var meta = ObjectAfter(json, "meta");
            var source = !string.IsNullOrEmpty(meta) ? ObjectAfter(meta, "source") : null;
            provider = !string.IsNullOrEmpty(source) ? LrclibApi.ReadString(source, "name") ?? string.Empty : string.Empty;
            if (provider.Length == 0)
            {
                provider = "lrcmux";
            }

            var lineObjects = LrclibApi.Objects(linesJson);
            var sb = new StringBuilder(512);
            var timedLines = 0;
            for (var i = 0; i < lineObjects.Count; i++)
            {
                var line = lineObjects[i];
                var text = LrclibApi.ReadString(line, "text") ?? string.Empty;
                var startMs = LrclibApi.ReadNumber(line, "start");
                var wordsJson = ArrayAfter(line, "words");
                var wordObjects = !string.IsNullOrEmpty(wordsJson)
                    ? LrclibApi.Objects(wordsJson)
                    : new List<string>();
                var words = new List<string>(wordObjects.Count);
                var starts = new List<double>(wordObjects.Count);
                for (var w = 0; w < wordObjects.Count; w++)
                {
                    var wordText = (LrclibApi.ReadString(wordObjects[w], "text") ?? string.Empty).Trim();
                    if (wordText.Length == 0)
                    {
                        continue;
                    }

                    words.Add(wordText);
                    starts.Add(LrclibApi.ReadNumber(wordObjects[w], "start"));
                }

                if (words.Count > 0)
                {
                    var joined = string.Join(" ", words.ToArray());
                    if (!LyricLineFilter.HasRealWords(joined))
                    {
                        continue;
                    }

                    if (startMs <= 0.0 && starts[0] > 0.0)
                    {
                        startMs = starts[0];
                    }

                    sb.Append('[').Append(FormatTime(startMs / 1000.0)).Append(']');
                    for (var w = 0; w < words.Count; w++)
                    {
                        if (w > 0)
                        {
                            sb.Append(' ');
                        }

                        var at = starts[w] >= 0.0 ? starts[w] / 1000.0 : startMs / 1000.0;
                        sb.Append('<').Append(FormatTime(at)).Append('>').Append(words[w]);
                    }

                    sb.Append('\n');
                    timedLines++;
                    if (words.Count >= 2)
                    {
                        wordSynced = true;
                    }

                    continue;
                }

                var clean = SrtParser.Collapse(SrtParser.StripTags(text));
                if (!LyricLineFilter.HasRealWords(clean))
                {
                    continue;
                }

                sb.Append('[').Append(FormatTime(startMs / 1000.0)).Append(']').Append(clean).Append('\n');
                timedLines++;
            }

            if (timedLines == 0 || sb.Length == 0)
            {
                return false;
            }

            lrc = sb.ToString();
            return true;
        }

        /// <summary>mm:ss.xx, or mm:ss.xxx when the source has a millisecond digit that must not be lost.</summary>
        public static string FormatTime(double seconds)
        {
            if (seconds < 0.0 || double.IsNaN(seconds) || double.IsInfinity(seconds))
            {
                seconds = 0.0;
            }

            var total = (long)Math.Round(seconds * 1000.0, MidpointRounding.AwayFromZero);
            var minutes = total / 60000;
            var rest = total % 60000;
            var whole = rest / 1000;
            var millis = rest % 1000;
            var fraction = millis % 10 == 0
                ? (millis / 10).ToString("00", CultureInfo.InvariantCulture)
                : millis.ToString("000", CultureInfo.InvariantCulture);
            return minutes.ToString("00", CultureInfo.InvariantCulture) + ":" +
                   whole.ToString("00", CultureInfo.InvariantCulture) + "." + fraction;
        }

        private static string ArrayAfter(string json, string key)
        {
            return BlockAfter(json, key, '[', ']');
        }

        private static string ObjectAfter(string json, string key)
        {
            return BlockAfter(json, key, '{', '}');
        }

        private static string BlockAfter(string json, string key, char open, char close)
        {
            if (string.IsNullOrEmpty(json) || string.IsNullOrEmpty(key))
            {
                return null;
            }

            var needle = "\"" + key + "\"";
            var at = json.IndexOf(needle, StringComparison.Ordinal);
            if (at < 0)
            {
                return null;
            }

            var i = at + needle.Length;
            while (i < json.Length && (json[i] == ' ' || json[i] == '\t' || json[i] == '\r' || json[i] == '\n'))
            {
                i++;
            }

            if (i >= json.Length || json[i] != ':')
            {
                return null;
            }

            i++;
            while (i < json.Length && (json[i] == ' ' || json[i] == '\t' || json[i] == '\r' || json[i] == '\n'))
            {
                i++;
            }

            if (i >= json.Length || json[i] != open)
            {
                return null;
            }

            var start = i;
            var depth = 0;
            var inString = false;
            for (; i < json.Length; i++)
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

                if (ch == open)
                {
                    depth++;
                }
                else if (ch == close)
                {
                    depth--;
                    if (depth == 0)
                    {
                        return json.Substring(start, i - start + 1);
                    }
                }
            }

            return null;
        }
    }
}
