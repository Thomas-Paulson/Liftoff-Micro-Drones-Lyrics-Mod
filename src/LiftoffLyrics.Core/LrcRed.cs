using System;
using System.Collections.Generic;
using System.Text;

namespace LiftoffLyrics.Core
{
    /// <summary>One lrc.red search hit: a recording with its ISRC, names and length.</summary>
    public sealed class LrcRedHit
    {
        public string Isrc = string.Empty;
        public string Title = string.Empty;
        public string Artist = string.Empty;
        public string Album = string.Empty;
        public double Duration;
    }

    /// <summary>
    /// lrc.red, a free keyless lyric service with word-timed LRC files for many popular
    /// songs. Its search is free text: /search.json?q= answers
    /// {"hits":[{"isrc","title","artist","album","year","duration"}],"next":...}; the
    /// lyric file is /s/{ISRC}.lrc and uses enhanced LRC word tags such as &lt;00:12.34&gt;.
    /// This class builds the URLs and reads the answers. It never trusts the order of the
    /// hits: the caller matches the names and the length.
    /// </summary>
    public static class LrcRedApi
    {
        public const string Host = "https://lrc.red";
        public const string SearchEndpoint = "/search.json";
        public const string SongEndpoint = "/s/";

        /// <summary>
        /// The search URL for one cleaned title and artist. Apostrophes are dropped:
        /// the lrc.red search misses words with an apostrophe inside ("Don't").
        /// </summary>
        public static string SearchUrl(string baseUrl, string artist, string title)
        {
            string cleanArtist;
            string cleanTitle;
            TitleClean.ArtistAndTitle(artist, title, out cleanArtist, out cleanTitle);
            cleanTitle = TitleClean.Clean(cleanTitle);
            cleanArtist = TitleClean.CleanArtist(cleanArtist);
            return SearchUrlFor(baseUrl, cleanArtist, cleanTitle);
        }

        public static string SearchUrlFor(string baseUrl, string cleanArtist, string cleanTitle)
        {
            var title = DropApostrophes(cleanTitle);
            if (title.Length == 0)
            {
                return string.Empty;
            }

            var artist = DropApostrophes(cleanArtist);
            var query = artist.Length > 0 ? title + " " + artist : title;
            var root = string.IsNullOrEmpty(baseUrl) ? Host : baseUrl.TrimEnd('/');
            return root + SearchEndpoint + "?q=" + Uri.EscapeDataString(query);
        }

        /// <summary>The lyric file URL for one ISRC, or empty when the ISRC is not safe.</summary>
        public static string SongUrl(string baseUrl, string isrc, string extension)
        {
            if (!IsIsrc(isrc))
            {
                return string.Empty;
            }

            var root = string.IsNullOrEmpty(baseUrl) ? Host : baseUrl.TrimEnd('/');
            var ext = string.IsNullOrEmpty(extension) ? ".lrc" : extension;
            return root + SongEndpoint + isrc.ToUpperInvariant() + ext;
        }

        /// <summary>12 letters or digits, such as GBARL9300135. Keeps bad data out of a URL.</summary>
        public static bool IsIsrc(string value)
        {
            if (value == null || value.Length != 12)
            {
                return false;
            }

            for (var i = 0; i < value.Length; i++)
            {
                if (!char.IsLetterOrDigit(value[i]))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>Read every hit of a search.json answer. A broken answer gives an empty list.</summary>
        public static List<LrcRedHit> ParseSearch(string json)
        {
            var hits = new List<LrcRedHit>();
            if (string.IsNullOrEmpty(json))
            {
                return hits;
            }

            var array = BlockAfter(json, "hits", '[', ']');
            if (string.IsNullOrEmpty(array))
            {
                return hits;
            }

            var objects = LrclibApi.Objects(array);
            for (var i = 0; i < objects.Count; i++)
            {
                var obj = objects[i];
                var isrc = LrclibApi.ReadString(obj, "isrc") ?? string.Empty;
                if (!IsIsrc(isrc))
                {
                    continue;
                }

                var title = (LrclibApi.ReadString(obj, "title") ?? string.Empty).Trim();
                if (title.Length == 0)
                {
                    continue;
                }

                var hit = new LrcRedHit
                {
                    Isrc = isrc.ToUpperInvariant(),
                    Title = title,
                    Artist = (LrclibApi.ReadString(obj, "artist") ?? string.Empty).Trim(),
                    Album = (LrclibApi.ReadString(obj, "album") ?? string.Empty).Trim(),
                    Duration = LrclibApi.ReadNumber(obj, "duration")
                };
                hits.Add(hit);
            }

            return hits;
        }

        private static string DropApostrophes(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            var sb = new StringBuilder(text.Length);
            for (var i = 0; i < text.Length; i++)
            {
                var ch = text[i];
                if (ch == '\'' || ch == '\u2018' || ch == '\u2019' || ch == '`' || ch == '\u00b4')
                {
                    continue;
                }

                sb.Append(ch);
            }

            return sb.ToString();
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
