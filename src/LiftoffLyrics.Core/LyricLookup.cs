using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;

namespace LiftoffLyrics.Core
{
    /// <summary>What one online lookup did, including the quiet failure kinds.</summary>
    public enum LyricLookupOutcome
    {
        Hit,
        Miss,
        Timeout,
        Offline,
        BadReply
    }

    /// <summary>The result of one lookup request, or of reading its cached answer.</summary>
    public sealed class LyricLookupResult
    {
        public LyricLookupOutcome Outcome;
        public bool FromCache;
        public bool MissCached;
        public string Artist = string.Empty;
        public string Title = string.Empty;
        public string LookupArtist = string.Empty;
        public string LookupTitle = string.Empty;
        public string CachePath = string.Empty;
        public string CacheFolder = string.Empty;
        public string Reason = string.Empty;
        public string Detail = string.Empty;
        public LyricCandidate Record;

        public bool Found
        {
            get { return Outcome == LyricLookupOutcome.Hit; }
        }
    }

    /// <summary>
    /// 1.108.0: lrcmux, a free keyless service that aggregates Deezer, KuGou and YouTube
    /// Music lyrics. It has an LRCLIB-compatible search answer, so the same parser and
    /// length rules apply.
    /// </summary>
    public static class LrcmuxApi
    {
        public const string Host = "https://api.lrcmux.dev";
        public const string Endpoint = "/compat/lrclib/api/search";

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

        public static List<string> SearchUrls(string baseUrl, string artist, string title)
        {
            var urls = new List<string>(3);
            string cleanArtist;
            string cleanTitle;
            TitleClean.ArtistAndTitle(artist, title, out cleanArtist, out cleanTitle);
            cleanTitle = TitleClean.Clean(cleanTitle);
            cleanArtist = TitleClean.CleanArtist(cleanArtist);
            var titles = TitleClean.SearchTitles(cleanTitle);
            for (var i = 0; i < titles.Count && urls.Count < 3; i++)
            {
                var url = string.IsNullOrEmpty(cleanArtist)
                    ? SearchTitleOnly(baseUrl, titles[i])
                    : SearchUrl(baseUrl, cleanArtist, titles[i]);
                AddUnique(urls, url);
            }

            return urls;
        }

        private static string SearchTitleOnly(string baseUrl, string title)
        {
            if (string.IsNullOrEmpty(title))
            {
                return string.Empty;
            }

            var root = string.IsNullOrEmpty(baseUrl) ? Host : baseUrl.TrimEnd('/');
            return root + Endpoint + "?track_name=" + Uri.EscapeDataString(title);
        }

        private static void AddUnique(List<string> list, string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return;
            }

            for (var i = 0; i < list.Count; i++)
            {
                if (string.Equals(list[i], value, StringComparison.Ordinal))
                {
                    return;
                }
            }

            list.Add(value);
        }
    }

    /// <summary>
    /// 1.108.0: lyrics.ovh, a free keyless plain-lyrics service with a Deezer-backed catalog.
    /// It answers with one JSON string of plain lyric lines.
    /// </summary>
    public static class LyricsOvhApi
    {
        public const string Host = "https://api.lyrics.ovh";

        public static string LyricsUrl(string baseUrl, string artist, string title)
        {
            string cleanArtist;
            string cleanTitle;
            TitleClean.ArtistAndTitle(artist, title, out cleanArtist, out cleanTitle);
            cleanTitle = TitleClean.Clean(cleanTitle);
            cleanArtist = TitleClean.CleanArtist(cleanArtist);
            if (string.IsNullOrEmpty(cleanArtist) || string.IsNullOrEmpty(cleanTitle))
            {
                return string.Empty;
            }

            var root = string.IsNullOrEmpty(baseUrl) ? Host : baseUrl.TrimEnd('/');
            return root + "/v1/" + Uri.EscapeDataString(cleanArtist) + "/" +
                   Uri.EscapeDataString(cleanTitle);
        }

        public static List<string> SearchUrls(string baseUrl, string artist, string title)
        {
            var urls = new List<string>(2);
            string cleanArtist;
            string cleanTitle;
            TitleClean.ArtistAndTitle(artist, title, out cleanArtist, out cleanTitle);
            cleanTitle = TitleClean.Clean(cleanTitle);
            cleanArtist = TitleClean.CleanArtist(cleanArtist);
            if (string.IsNullOrEmpty(cleanArtist))
            {
                return urls;
            }

            var titles = TitleClean.SearchTitles(cleanTitle);
            for (var i = 0; i < titles.Count && urls.Count < 2; i++)
            {
                var url = LyricsUrl(baseUrl, cleanArtist, titles[i]);
                if (string.IsNullOrEmpty(url))
                {
                    continue;
                }

                var seen = false;
                for (var j = 0; j < urls.Count; j++)
                {
                    if (string.Equals(urls[j], url, StringComparison.Ordinal))
                    {
                        seen = true;
                        break;
                    }
                }

                if (!seen)
                {
                    urls.Add(url);
                }
            }

            return urls;
        }

        /// <summary>Read the plain lyric text from a lyrics.ovh JSON answer.</summary>
        public static string ParseLyrics(string json)
        {
            if (string.IsNullOrEmpty(json))
            {
                return null;
            }

            var lyrics = LrclibApi.ReadString(json, "lyrics");
            return lyrics == null ? null : lyrics.Trim();
        }
    }

    /// <summary>
    /// The whole online lookup path in one testable place: documented LRCLIB searches from
    /// the exact cleaned title and artist to shorter title forms and the title alone, then
    /// LRCLIB free-text keywords, then the lrcmux multi-provider service, then lyrics.ovh
    /// plain lyrics. A synced result is preferred; a hit is cached as Artist - Song.lrc and
    /// a miss for one day with a short note. No account, machine name, or listening history
    /// is sent.
    /// </summary>
    public static class LyricLookup
    {
        public const int MaxTimeoutMs = 5000;
        public const double MissHours = 24.0;
        public const string NoLyricsDetail =
            "no lyrics were found on lrclib.net, lrcmux.dev or lyrics.ovh";

        public static LyricLookupResult Fetch(string folder, string artist, string title,
            double trackDuration, string baseUrl, int timeoutMs, DateTime utcNow, bool force)
        {
            var result = new LyricLookupResult
            {
                Artist = artist ?? string.Empty,
                Title = title ?? string.Empty,
                CacheFolder = folder ?? string.Empty,
                CachePath = string.IsNullOrEmpty(folder) ? string.Empty : LyricCache.PathFor(folder, artist, title)
            };

            // 1.110.0: the reported artist may be a channel name and the title may itself
            // hold "Artist - Song". Search the primary pair and any embedded pair.
            var pairs = TitleClean.LookupPairs(artist, title);
            var lookupArtist = pairs[0][0];
            var lookupTitle = pairs[0][1];
            result.LookupArtist = lookupArtist;
            result.LookupTitle = lookupTitle;

            if (!force && !string.IsNullOrEmpty(folder))
            {
                var cached = LyricCache.Read(folder, artist, title);
                if (!string.IsNullOrEmpty(cached))
                {
                    if (LyricCache.IsMiss(cached))
                    {
                        if (LyricCache.HasFreshMiss(folder, artist, title, utcNow))
                        {
                            result.Outcome = LyricLookupOutcome.Miss;
                            result.FromCache = true;
                            result.Reason = "cached miss";
                            result.Detail = LyricCache.HeaderValue(cached, LyricCache.NoteTag, NoLyricsDetail);
                            return result;
                        }
                    }
                    else
                    {
                        result.Outcome = LyricLookupOutcome.Hit;
                        result.FromCache = true;
                        result.Reason = "cached hit";
                        result.Detail = "cached lyrics were used; no network";
                        return result;
                    }
                }
            }

            var structured = new List<string>(8);
            for (var p = 0; p < pairs.Count; p++)
            {
                var titles = TitleClean.SearchTitles(pairs[p][1]);
                for (var t = 0; t < titles.Count && structured.Count < 6; t++)
                {
                    if (pairs[p][0].Length > 0)
                    {
                        AddUrl(structured, LrclibApi.SearchUrl(baseUrl, pairs[p][0], titles[t]));
                    }
                }
            }

            for (var p = 0; p < pairs.Count; p++)
            {
                var titles = TitleClean.SearchTitles(pairs[p][1]);
                for (var t = 0; t < titles.Count && structured.Count < 8; t++)
                {
                    AddUrl(structured, LrclibApi.SearchUrl(baseUrl, string.Empty, titles[t]));
                }
            }

            var keywords = new List<string>(4);
            var lrcmuxRoot = RootFor(baseUrl, LrcmuxApi.Host);
            var ovhRoot = RootFor(baseUrl, LyricsOvhApi.Host);
            var lrcmux = new List<string>(4);
            var ovh = new List<string>(3);
            for (var p = 0; p < pairs.Count; p++)
            {
                AddUrls(keywords, KeywordUrls(baseUrl, pairs[p][0], pairs[p][1]), 4);
                AddUrls(lrcmux, LrcmuxApi.SearchUrls(lrcmuxRoot, pairs[p][0], pairs[p][1]), 4);
                AddUrls(ovh, LyricsOvhApi.SearchUrls(ovhRoot, pairs[p][0], pairs[p][1]), 3);
            }
            if (structured.Count == 0 && keywords.Count == 0 && lrcmux.Count == 0 && ovh.Count == 0)
            {
                result.Outcome = LyricLookupOutcome.BadReply;
                result.Reason = "bad reply";
                result.Detail = "there is no song title to look up";
                return result;
            }

            if (timeoutMs <= 0 || timeoutMs > MaxTimeoutMs)
            {
                timeoutMs = MaxTimeoutMs;
            }

            LyricCandidate chosen = default(LyricCandidate);
            string foundOn = null;
            var sawBadReply = false;
            var badDetail = string.Empty;
            for (var source = 0; source < 4 && foundOn == null; source++)
            {
                LyricLookupOutcome outcome;
                string detail;
                if (source == 0)
                {
                    outcome = TryJsonSource(structured, "lrclib.net", "lrclib", false,
                        pairs, trackDuration, timeoutMs, out chosen, out detail);
                }
                else if (source == 1)
                {
                    outcome = TryJsonSource(keywords, "lrclib.net", "lrclib", true,
                        pairs, trackDuration, timeoutMs, out chosen, out detail);
                }
                else if (source == 2)
                {
                    outcome = TryJsonSource(lrcmux, "lrcmux.dev", "lrcmux", true,
                        pairs, trackDuration, timeoutMs, out chosen, out detail);
                }
                else
                {
                    outcome = TryPlainSource(ovh, "lyrics.ovh", pairs,
                        trackDuration, timeoutMs, out chosen, out detail);
                }

                if (outcome == LyricLookupOutcome.Hit)
                {
                    foundOn = string.IsNullOrEmpty(chosen.Source) ? "lrclib.net" : chosen.Source;
                    break;
                }

                if (outcome == LyricLookupOutcome.Timeout || outcome == LyricLookupOutcome.Offline)
                {
                    // 1.113.0: no network is not a reason to wait 24 hours. Clear an old
                    // miss note so the next play tries again when the network may be back.
                    result.Outcome = outcome;
                    result.Reason = ReasonName(outcome);
                    result.Detail = detail;
                    if (!string.IsNullOrEmpty(folder))
                    {
                        LyricCache.ClearMiss(folder, artist, title);
                    }

                    result.MissCached = false;
                    return result;
                }

                if (outcome == LyricLookupOutcome.BadReply)
                {
                    sawBadReply = true;
                    if (string.IsNullOrEmpty(badDetail))
                    {
                        badDetail = detail;
                    }
                }
            }

            if (foundOn != null)
            {
                chosen.Source = foundOn;
                var wordDetail = string.Empty;
                if (chosen.Timed)
                {
                    // 1.110.0: a synced hit gets one word-sync upgrade attempt. A miss,
                    // timeout or bad answer keeps the line-synced lyrics already found.
                    LyricCandidate wordChosen;
                    if (TryWordSync(lrcmuxRoot, chosen, trackDuration, timeoutMs, out wordChosen, out wordDetail))
                    {
                        chosen = wordChosen;
                        foundOn = "lrcmux.dev";
                    }
                }

                result.Outcome = LyricLookupOutcome.Hit;
                result.Reason = "hit";
                result.Record = chosen;
                result.Detail = wordDetail.Length > 0
                    ? wordDetail
                    : (chosen.Timed ? "synced" : "plain") + " lyrics found on " + foundOn;
                if (!string.IsNullOrEmpty(folder))
                {
                    if (LyricCache.WriteSet(folder, artist, title, chosen, trackDuration))
                    {
                        result.CachePath = LyricCache.PathFor(folder, artist, title);
                    }
                    else
                    {
                        result.Reason = "hit (cache write failed)";
                    }
                }

                return result;
            }

            if (sawBadReply)
            {
                result.Outcome = LyricLookupOutcome.BadReply;
                result.Reason = "bad reply";
                result.Detail = string.IsNullOrEmpty(badDetail)
                    ? "lyrics services sent a bad reply"
                    : badDetail;
                // 1.124.0: only a real no-results miss is saved for 24 hours. A server
                // error, HTML error page or empty body is retried on the next play.
                result.MissCached = false;
                return result;
            }

            result.Outcome = LyricLookupOutcome.Miss;
            result.Reason = "miss";
            result.Detail = NoLyricsDetail;
            CacheMiss(folder, artist, title, utcNow, result.Detail, result);
            return result;
        }

        /// <summary>
        /// The documented search URLs to try for one song, in order and without repeats:
        /// the cleaned title and artist, shorter title forms with the artist, then the same
        /// title forms with no artist.
        /// </summary>
        public static List<string> SearchUrls(string baseUrl, string artist, string title)
        {
            var urls = new List<string>(6);
            string cleanArtist;
            string cleanTitle;
            TitleClean.ArtistAndTitle(artist, title, out cleanArtist, out cleanTitle);
            cleanTitle = TitleClean.Clean(cleanTitle);
            cleanArtist = TitleClean.CleanArtist(cleanArtist);
            var titles = TitleClean.SearchTitles(cleanTitle);
            for (var i = 0; i < titles.Count && urls.Count < 6; i++)
            {
                if (cleanArtist.Length > 0)
                {
                    AddUrl(urls, LrclibApi.SearchUrl(baseUrl, cleanArtist, titles[i]));
                }
            }

            for (var i = 0; i < titles.Count && urls.Count < 6; i++)
            {
                AddUrl(urls, LrclibApi.SearchUrl(baseUrl, string.Empty, titles[i]));
            }

            return urls;
        }

        /// <summary>
        /// 1.108.0: documented LRCLIB keyword searches. Keywords match any field, so these
        /// find records where the artist and title are swapped or the artist is spelled a
        /// different way.
        /// </summary>
        public static List<string> KeywordUrls(string baseUrl, string artist, string title)
        {
            var urls = new List<string>(2);
            string cleanArtist;
            string cleanTitle;
            TitleClean.ArtistAndTitle(artist, title, out cleanArtist, out cleanTitle);
            cleanTitle = TitleClean.Clean(cleanTitle);
            cleanArtist = TitleClean.CleanArtist(cleanArtist);
            var titles = TitleClean.SearchTitles(cleanTitle);
            for (var i = 0; i < titles.Count && urls.Count < 2; i++)
            {
                var query = cleanArtist.Length > 0 ? cleanArtist + " " + titles[i] : titles[i];
                AddUrl(urls, LrclibApi.KeywordUrl(baseUrl, query));
            }

            return urls;
        }

        private static void AddUrl(List<string> urls, string url)
        {
            if (string.IsNullOrEmpty(url))
            {
                return;
            }

            for (var i = 0; i < urls.Count; i++)
            {
                if (string.Equals(urls[i], url, StringComparison.Ordinal))
                {
                    return;
                }
            }

            urls.Add(url);
        }

        private static string RootFor(string baseUrl, string realHost)
        {
            if (string.IsNullOrEmpty(baseUrl))
            {
                return realHost;
            }

            var root = baseUrl.TrimEnd('/');
            return string.Equals(root, LrclibApi.Host, StringComparison.OrdinalIgnoreCase)
                ? realHost
                : root;
        }

        private static void AddUrls(List<string> into, IList<string> urls, int cap)
        {
            if (into == null || urls == null)
            {
                return;
            }

            for (var i = 0; i < urls.Count && into.Count < cap; i++)
            {
                AddUrl(into, urls[i]);
            }
        }

        private static bool TryWordSync(string root, LyricCandidate chosen, double trackDuration,
            int timeoutMs, out LyricCandidate upgraded, out string detail)
        {
            upgraded = default(LyricCandidate);
            detail = string.Empty;
            var url = LrcmuxWordSync.GetUrl(root, chosen.Artist, chosen.Title,
                trackDuration > 1.0 ? trackDuration : chosen.Duration);
            if (url.Length == 0)
            {
                return false;
            }

            LyricLookupOutcome outcome;
            string ignored;
            var body = Get(url, timeoutMs, "lrcmux.dev", out outcome, out ignored);
            if (body == null || !LrclibApi.IsValidAnswer(body))
            {
                return false;
            }

            string lrc;
            bool wordSynced;
            string provider;
            string artist;
            string title;
            double duration;
            if (!LrcmuxWordSync.TryParse(body, out lrc, out wordSynced, out provider, out artist, out title,
                    out duration) || !wordSynced || string.IsNullOrEmpty(lrc))
            {
                return false;
            }

            var matchArtist = string.IsNullOrEmpty(chosen.Artist) ? artist : chosen.Artist;
            var matchTitle = string.IsNullOrEmpty(chosen.Title) ? title : chosen.Title;
            var nameOk = LyricPick.NamesMatch(artist, title, matchArtist, matchTitle) ||
                         LyricMatch.FuzzyNamesMatch(artist, title, matchArtist, matchTitle);
            if (!nameOk)
            {
                return false;
            }

            if (trackDuration > 1.0 && duration > 1.0 &&
                !LyricPick.LengthMatches(duration, trackDuration))
            {
                return false;
            }

            upgraded = new LyricCandidate
            {
                Id = "lrcmux word sync" + (string.IsNullOrEmpty(provider) ? string.Empty : " (" + provider + ")"),
                Artist = string.IsNullOrEmpty(artist) ? matchArtist : artist,
                Title = string.IsNullOrEmpty(title) ? matchTitle : title,
                Duration = trackDuration > 1.0 ? trackDuration : duration,
                Timed = true,
                Text = lrc,
                Source = "lrcmux.dev"
            };
            detail = "word-synced lyrics found on lrcmux.dev" +
                     (string.IsNullOrEmpty(provider) ? string.Empty : " (" + provider + ")");
            return true;
        }

        private static bool NameFitsPairs(LyricCandidate record, IList<string[]> pairs, bool relaxed)
        {
            if (pairs == null)
            {
                return false;
            }

            for (var i = 0; i < pairs.Count; i++)
            {
                if (NameFits(record, pairs[i][0], pairs[i][1], relaxed))
                {
                    return true;
                }
            }

            return false;
        }

        private static LyricLookupOutcome TryJsonSource(IList<string> urls, string sourceName,
            string idPrefix, bool relaxed, IList<string[]> pairs, double trackDuration,
            int timeoutMs, out LyricCandidate chosen, out string detail)
        {
            chosen = default(LyricCandidate);
            detail = "no lyrics were found on " + sourceName;
            for (var i = 0; i < urls.Count; i++)
            {
                LyricLookupOutcome outcome;
                string oneDetail;
                var body = Get(urls[i], timeoutMs, sourceName, out outcome, out oneDetail);
                if (body == null)
                {
                    if (outcome == LyricLookupOutcome.Miss)
                    {
                        continue;
                    }

                    detail = oneDetail;
                    return outcome;
                }

                if (!LrclibApi.IsValidAnswer(body))
                {
                    detail = sourceName + " sent a bad reply";
                    return LyricLookupOutcome.BadReply;
                }

                var records = LrclibApi.ParseAll(body, sourceName, idPrefix);
                var ok = TrySelectCore(records, pairs, trackDuration, relaxed, out chosen);
                if (!ok)
                {
                    continue;
                }

                chosen.Source = sourceName;
                return LyricLookupOutcome.Hit;
            }

            return LyricLookupOutcome.Miss;
        }

        private static LyricLookupOutcome TryPlainSource(IList<string> urls, string sourceName,
            IList<string[]> pairs, double trackDuration, int timeoutMs,
            out LyricCandidate chosen, out string detail)
        {
            chosen = default(LyricCandidate);
            detail = "no lyrics were found on " + sourceName;
            var artist = pairs != null && pairs.Count > 0 ? pairs[0][0] : string.Empty;
            var title = pairs != null && pairs.Count > 0 ? pairs[0][1] : string.Empty;
            for (var i = 0; i < urls.Count; i++)
            {
                LyricLookupOutcome outcome;
                string oneDetail;
                var body = Get(urls[i], timeoutMs, sourceName, out outcome, out oneDetail);
                if (body == null)
                {
                    if (outcome == LyricLookupOutcome.Miss)
                    {
                        continue;
                    }

                    detail = oneDetail;
                    return outcome;
                }

                if (!LrclibApi.IsValidAnswer(body))
                {
                    detail = sourceName + " sent a bad reply";
                    return LyricLookupOutcome.BadReply;
                }

                var lyrics = LyricsOvhApi.ParseLyrics(body);
                if (string.IsNullOrEmpty(lyrics) || !LyricLineFilter.HasRealWords(lyrics))
                {
                    continue;
                }

                chosen = new LyricCandidate
                {
                    Id = "lyrics.ovh",
                    Artist = artist,
                    Title = title,
                    Duration = trackDuration > 1.0 ? trackDuration : 0.0,
                    Timed = false,
                    Text = lyrics,
                    Source = sourceName
                };
                return LyricLookupOutcome.Hit;
            }

            return LyricLookupOutcome.Miss;
        }

        /// <summary>
        /// Take a synced result when there is one that fits the track within 3 s; otherwise
        /// take the best fitting plain result. Names must match after cleaning, and when
        /// both lengths are known the record must fit the track within 3 s, so a cached hit
        /// is never rejected later by the lyric library for its length.
        /// </summary>
        public static bool TrySelect(IList<LyricCandidate> records, string artist, string title,
            double trackDuration, out LyricCandidate chosen)
        {
            return TrySelectCore(records, SinglePair(artist, title), trackDuration, false, out chosen);
        }

        /// <summary>1.108.0: keyword and multi-provider results also allow swapped names or a close spelling.</summary>
        public static bool TrySelectLoose(IList<LyricCandidate> records, string artist, string title,
            double trackDuration, out LyricCandidate chosen)
        {
            return TrySelectCore(records, SinglePair(artist, title), trackDuration, true, out chosen);
        }

        private static List<string[]> SinglePair(string artist, string title)
        {
            var list = new List<string[]>(1);
            list.Add(new[] { artist ?? string.Empty, title ?? string.Empty });
            return list;
        }

        private static bool TrySelectCore(IList<LyricCandidate> records, IList<string[]> pairs,
            double trackDuration, bool relaxed, out LyricCandidate chosen)
        {
            chosen = default(LyricCandidate);
            if (records == null || records.Count == 0)
            {
                return false;
            }

            var bestSynced = -1;
            var bestPlain = -1;
            var bestSyncedScore = double.MinValue;
            var bestPlainScore = double.MinValue;
            var trackKnown = trackDuration > 1.0;
            for (var i = 0; i < records.Count; i++)
            {
                var record = records[i];
                if (record.Text == null || record.Text.Length == 0)
                {
                    continue;
                }

                if (!NameFitsPairs(record, pairs, relaxed))
                {
                    continue;
                }

                if (trackKnown && (record.Duration <= 1.0 ||
                                   !LyricPick.LengthMatches(record.Duration, trackDuration)))
                {
                    continue;
                }

                var score = trackKnown && record.Duration > 1.0
                    ? -Math.Abs(record.Duration - trackDuration)
                    : 0.0;

                if (record.Timed)
                {
                    if (score > bestSyncedScore)
                    {
                        bestSyncedScore = score;
                        bestSynced = i;
                    }
                }
                else if (score > bestPlainScore)
                {
                    bestPlainScore = score;
                    bestPlain = i;
                }
            }

            var best = bestSynced >= 0 ? bestSynced : bestPlain;
            if (best >= 0)
            {
                chosen = records[best];
                return true;
            }

            // No record fits the track's length within 3 s. Still take the closest name
            // match (synced first) so the current line always has words to show; a longer
            // YouTube video is the usual reason for the gap.
            var looseSynced = -1;
            var loosePlain = -1;
            var looseSyncedGap = double.MaxValue;
            var loosePlainGap = double.MaxValue;
            for (var i = 0; i < records.Count; i++)
            {
                var record = records[i];
                if (string.IsNullOrEmpty(record.Text) || !NameFitsPairs(record, pairs, relaxed))
                {
                    continue;
                }

                var gap = trackKnown
                    ? (record.Duration > 1.0 ? Math.Abs(record.Duration - trackDuration) : 1000000.0)
                    : 0.0;
                if (record.Timed)
                {
                    if (gap < looseSyncedGap)
                    {
                        looseSyncedGap = gap;
                        looseSynced = i;
                    }
                }
                else if (gap < loosePlainGap)
                {
                    loosePlainGap = gap;
                    loosePlain = i;
                }
            }

            var loose = looseSynced >= 0 ? looseSynced : loosePlain;
            if (loose < 0)
            {
                return false;
            }

            chosen = records[loose];
            return true;
        }

        private static bool NameFits(LyricCandidate record, string artist, string title, bool relaxed)
        {
            if (LyricPick.NamesMatch(record.Artist, record.Title, artist, title))
            {
                return true;
            }

            if (!relaxed)
            {
                return false;
            }

            // Keyword results sometimes list the title as the artist and the artist as the title.
            if (LyricPick.NamesMatch(record.Artist, record.Title, title, artist))
            {
                return true;
            }

            return LyricMatch.FuzzyNamesMatch(record.Artist, record.Title, artist, title);
        }

        private static void CacheMiss(string folder, string artist, string title, DateTime utcNow,
            string reason, LyricLookupResult result)
        {
            if (string.IsNullOrEmpty(folder))
            {
                return;
            }

            result.MissCached = LyricCache.WriteMiss(folder, artist, title, utcNow, reason);
        }

        private static string ReasonName(LyricLookupOutcome outcome)
        {
            switch (outcome)
            {
                case LyricLookupOutcome.Timeout:
                    return "timeout";
                case LyricLookupOutcome.Offline:
                    return "offline";
                case LyricLookupOutcome.BadReply:
                    return "bad reply";
                case LyricLookupOutcome.Miss:
                    return "miss";
                default:
                    return "hit";
            }
        }

        private static string Get(string url, int timeoutMs, string service,
            out LyricLookupOutcome outcome, out string detail)
        {
            outcome = LyricLookupOutcome.BadReply;
            detail = service + " sent a bad reply";
            HttpWebRequest request = null;
            try
            {
                request = (HttpWebRequest)WebRequest.Create(url);
                request.Method = "GET";
                request.UserAgent = "LiftoffLyrics/1.135.0";
                request.Accept = "application/json";
                request.Timeout = timeoutMs;
                request.ReadWriteTimeout = timeoutMs;
                request.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;

                using (var response = (HttpWebResponse)request.GetResponse())
                {
                    var code = (int)response.StatusCode;
                    if (code == 404)
                    {
                        outcome = LyricLookupOutcome.Miss;
                        detail = "no lyrics were found on " + service;
                        return null;
                    }

                    if (code < 200 || code >= 300)
                    {
                        outcome = LyricLookupOutcome.BadReply;
                        detail = service + " answered " + code;
                        return null;
                    }

                    using (var stream = response.GetResponseStream())
                    {
                        if (stream == null)
                        {
                            return null;
                        }

                        using (var reader = new StreamReader(stream, Encoding.UTF8))
                        {
                            outcome = LyricLookupOutcome.Hit;
                            detail = "ok";
                            return reader.ReadToEnd();
                        }
                    }
                }
            }
            catch (WebException exception)
            {
                var response = exception.Response as HttpWebResponse;
                if (exception.Status == WebExceptionStatus.Timeout)
                {
                    outcome = LyricLookupOutcome.Timeout;
                    detail = service + " took longer than " + Seconds(timeoutMs) + " s";
                }
                else if (response != null && (int)response.StatusCode == 404)
                {
                    outcome = LyricLookupOutcome.Miss;
                    detail = "no lyrics were found on " + service;
                }
                else if (response != null)
                {
                    outcome = LyricLookupOutcome.BadReply;
                    detail = service + " answered " + (int)response.StatusCode;
                }
                else
                {
                    outcome = LyricLookupOutcome.Offline;
                    detail = service + " could not be reached";
                }

                return null;
            }
            catch (Exception)
            {
                outcome = LyricLookupOutcome.Offline;
                detail = service + " could not be reached";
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

        private static string Seconds(int milliseconds)
        {
            return (milliseconds / 1000.0).ToString("0.##", CultureInfo.InvariantCulture);
        }
    }
}
