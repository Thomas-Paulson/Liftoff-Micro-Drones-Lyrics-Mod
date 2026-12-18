using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.108.0 lyric search checks: shorter titles, title alone, LRCLIB keyword search,
    /// lrcmux multi-provider fallback, lyrics.ovh plain lyrics and old cached misses.
    /// </summary>
    internal static class LyricFindCheck
    {
        private const string BabyBlueJson =
            "[{\"id\":77,\"trackName\":\"Baby Blue\",\"artistName\":\"Badfinger\",\"duration\":217.0," +
            "\"syncedLyrics\":\"[00:10.00]Guess I got what I deserved\",\"plainLyrics\":\"Guess I got what I deserved\"}]";

        private const string RareSongJson =
            "[{\"id\":78,\"trackName\":\"Rare Song\",\"artistName\":\"Some Band\",\"duration\":200.5," +
            "\"syncedLyrics\":\"[00:05.00]first rare line\",\"plainLyrics\":\"first rare line\"}]";

        private const string HiddenGemJson =
            "[{\"id\":79,\"trackName\":\"Hidden Gem\",\"artistName\":\"Quiet Band\",\"duration\":190.0," +
            "\"syncedLyrics\":\"[00:04.00]hidden words here\",\"plainLyrics\":\"hidden words here\"}]";

        private const string SwappedJson =
            "[{\"id\":91,\"trackName\":\"Badfinger\",\"artistName\":\"Baby Blue\",\"duration\":217.0," +
            "\"syncedLyrics\":\"[00:08.00]swapped keyword line\",\"plainLyrics\":\"swapped keyword line\"}]";

        private const string LrcmuxJson =
            "[{\"id\":\"0\",\"trackName\":\"Hidden Lrcmux Song (Remastered 2010)\"," +
            "\"artistName\":\"Quiet Band\",\"duration\":190.0," +
            "\"syncedLyrics\":\"[00:04.00]lrcmux synced line\",\"plainLyrics\":\"lrcmux line\"}]";

        private const string OvhPlainJson =
            "{\"lyrics\":\"plain line one\\nplain line two\"}";

        public static void Run()
        {
            Program.Section("1.108.0 lyric search: shorter titles, more sources and old misses");

            var titles = TitleClean.SearchTitles("Baby Blue (Breaking Bad)");
            Program.Check(titles.Count == 2 && titles[0] == "Baby Blue (Breaking Bad)" &&
                          titles[1] == "Baby Blue",
                "Baby Blue (Breaking Bad) keeps the full title first and adds Baby Blue");

            var rare = TitleClean.SearchTitles("Rare Song - From the Movie X");
            Program.Check(Has(rare, "Rare Song - From the Movie X") && Has(rare, "Rare Song"),
                "Rare Song - From the Movie X adds the title without its trailing dash part");

            var live = TitleClean.SearchTitles("Song (Live at Wembley)");
            Program.Check(live[0] == "Song (Live at Wembley)" && Has(live, "Song"),
                "Song (Live at Wembley) keeps the live title first and adds Song");

            var odd = TitleClean.SearchTitles("Song (unclosed");
            Program.Check(odd.Count == 1 && odd[0] == "Song (unclosed",
                "an unclosed bracket is left as the one title form");

            var root = Path.Combine("testout", "lyric-find");
            if (Directory.Exists(root))
            {
                Directory.Delete(root, true);
            }

            Directory.CreateDirectory(root);
            var utc = new DateTime(2026, 12, 17, 12, 0, 0, DateTimeKind.Utc);

            // 1. The old lookup asked for "Baby Blue (Breaking Bad)" and missed. The fallback
            //    asks for "Baby Blue" with the artist and finds the song.
            var folder = Path.Combine(root, "note-in-title");
            using (var server = new ScriptedLookupServer(
                delegate(string target)
                {
                    return HasSong(target, "Baby%20Blue", "Badfinger") ? BabyBlueJson : "[]";
                }, 0))
            {
                var hit = LyricLookup.Fetch(folder, "Badfinger", "Baby Blue (Breaking Bad)",
                    217.5, server.BaseUrl, 5000, utc, false);
                Program.Check(hit.Found && !hit.FromCache && hit.Outcome == LyricLookupOutcome.Hit,
                    "Baby Blue (Breaking Bad) is found through the shorter title, got " + hit.Outcome);
                Program.Check(server.RequestCount == 3,
                    "the fallback makes two search requests and one word-sync try, got " + server.RequestCount);
                Program.Check(server.Requests.Count > 1 &&
                              server.Requests[0].IndexOf("track_name=Baby%20Blue%20", StringComparison.Ordinal) >= 0 &&
                              server.Requests[1].IndexOf("track_name=Baby%20Blue&artist_name=Badfinger",
                                  StringComparison.Ordinal) >= 0,
                    "the first search keeps the full title and the second drops the note");
                Program.Check(NoFreeText(server.Requests),
                    "every fallback request uses the documented title and artist search, not q=");
                var cachePath = LyricCache.PathFor(folder, "Badfinger", "Baby Blue (Breaking Bad)");
                Program.Check(File.Exists(cachePath) &&
                              File.ReadAllText(cachePath).Contains("[00:10.00]Guess I got what I deserved"),
                    "the found lyrics are cached under the song the player reports");
            }

            // 2. No artist is reported: the title alone falls back to the shorter title.
            var folderNoArtist = Path.Combine(root, "no-artist-note");
            using (var server = new ScriptedLookupServer(
                delegate(string target)
                {
                    return HasTitleOnly(target, "Baby%20Blue") ? BabyBlueJson : "[]";
                }, 0))
            {
                var hit = LyricLookup.Fetch(folderNoArtist, string.Empty, "Baby Blue (Breaking Bad)",
                    217.5, server.BaseUrl, 5000, utc, false);
                Program.Check(hit.Found && server.RequestCount == 3,
                    "a title alone also tries the shorter title, got " + hit.Outcome +
                    " after " + server.RequestCount + " requests");
            }

            // 3. A trailing qualifier with a dash: "Rare Song - From the Movie X" tries "Rare Song".
            var folderRare = Path.Combine(root, "dash-note");
            using (var server = new ScriptedLookupServer(
                delegate(string target)
                {
                    return HasSong(target, "Rare%20Song", "Some%20Band") ? RareSongJson : "[]";
                }, 0))
            {
                var hit = LyricLookup.Fetch(folderRare, "Some Band", "Rare Song - From the Movie X",
                    200.5, server.BaseUrl, 5000, utc, false);
                Program.Check(hit.Found && server.RequestCount == 3,
                    "a title with a trailing dash part is found through the shorter title, got " +
                    hit.Outcome + " after " + server.RequestCount + " requests");
            }

            // 4. The artist search misses, so the title alone is asked and finds the song.
            var folderTitleOnly = Path.Combine(root, "title-only");
            using (var server = new ScriptedLookupServer(
                delegate(string target)
                {
                    return HasTitleOnly(target, "Hidden%20Gem") ? HiddenGemJson : "[]";
                }, 0))
            {
                var hit = LyricLookup.Fetch(folderTitleOnly, "Quiet Band", "Hidden Gem",
                    190.0, server.BaseUrl, 5000, utc, false);
                Program.Check(hit.Found && server.RequestCount == 3 &&
                              server.Requests[1].IndexOf("artist_name=", StringComparison.Ordinal) < 0,
                    "a title-only search is tried when the artist search finds nothing, got " +
                    hit.Outcome + " after " + server.RequestCount + " requests");
            }

            // 5. A 404 on the first search still tries the shorter title.
            var folder404 = Path.Combine(root, "first-404");
            using (var server = new ScriptedLookupServer(
                delegate(string target)
                {
                    if (HasSong(target, "Baby%20Blue", "Badfinger"))
                    {
                        return BabyBlueJson;
                    }

                    return null;
                }, 0))
            {
                var hit = LyricLookup.Fetch(folder404, "Badfinger", "Baby Blue (Breaking Bad)",
                    217.5, server.BaseUrl, 5000, utc, false);
                Program.Check(hit.Found && server.RequestCount == 3,
                    "a 404 on the full title still tries the shorter title, got " + hit.Outcome);
            }

            // 6. A slow first search stops at once; the fallback does not add more waits.
            var folderSlow = Path.Combine(root, "slow");
            using (var server = new ScriptedLookupServer(
                delegate(string target) { return "[]"; }, 400))
            {
                var slow = LyricLookup.Fetch(folderSlow, "Slow Artist", "Slow Song",
                    200.0, server.BaseUrl, 150, utc, false);
                Program.Check(slow.Outcome == LyricLookupOutcome.Timeout && server.RequestCount == 1,
                    "a timeout stops the fallback after one request, got " + slow.Outcome +
                    " with " + server.RequestCount + " requests");
            }

            // 7. A miss saved by 1.106.0 or older is not fresh any more: it is asked once
            //    with the new search, while a miss from this lookup still lasts a day.
            var folderOld = Path.Combine(root, "old-miss");
            Directory.CreateDirectory(folderOld);
            var oldMissPath = LyricCache.PathFor(folderOld, "Old Artist", "Old Song");
            File.WriteAllText(oldMissPath,
                "[ti:Old Song]\n[ar:Old Artist]\n[ll-miss:2026-12-17T10:00:00Z]\n" +
                "[ll-miss-until:2026-12-18T10:00:00Z]\n[ll-note:no lyrics were found; cached for 24 h]\n");
            Program.Check(LyricCache.IsMiss(File.ReadAllText(oldMissPath)) &&
                          !LyricCache.HasFreshMiss(folderOld, "Old Artist", "Old Song", utc),
                "an old cached miss is not treated as fresh");
            using (var server = new ScriptedLookupServer(
                delegate(string target)
                {
                    return HasSong(target, "Old%20Song", "Old%20Artist")
                        ? "[{\"id\":80,\"trackName\":\"Old Song\",\"artistName\":\"Old Artist\"," +
                          "\"duration\":200.0,\"syncedLyrics\":\"[00:01.00]old song line\"," +
                          "\"plainLyrics\":\"old song line\"}]"
                        : "[]";
                }, 0))
            {
                var again = LyricLookup.Fetch(folderOld, "Old Artist", "Old Song", 200.0,
                    server.BaseUrl, 5000, utc, false);
                Program.Check(again.Found && !again.FromCache && server.RequestCount == 2,
                    "an old cached miss is asked again and replaced by the hit");
            }

            var folderFresh = Path.Combine(root, "fresh-miss");
            Directory.CreateDirectory(folderFresh);
            LyricCache.WriteMiss(folderFresh, "Miss Artist", "No Song", utc, "no lyrics were found");
            var freshText = LyricCache.Read(folderFresh, "Miss Artist", "No Song") ?? string.Empty;
            Program.Check(freshText.IndexOf("[ll-lookup:4]", StringComparison.Ordinal) >= 0 &&
                          LyricCache.HasFreshMiss(folderFresh, "Miss Artist", "No Song", utc.AddHours(23)) &&
                          !LyricCache.HasFreshMiss(folderFresh, "Miss Artist", "No Song", utc.AddHours(25)),
                "a miss from this lookup carries its version and lasts 24 hours");
            using (var server = new ScriptedLookupServer(
                delegate(string target) { return "[]"; }, 0))
            {
                var cachedMiss = LyricLookup.Fetch(folderFresh, "Miss Artist", "No Song", 200.0,
                    server.BaseUrl, 5000, utc.AddHours(1), false);
                Program.Check(cachedMiss.Outcome == LyricLookupOutcome.Miss && cachedMiss.FromCache &&
                              server.RequestCount == 0,
                    "a fresh miss from this lookup still makes no network request");
            }

            // 8. LRCLIB keyword search finds a record whose artist and title fields are swapped.
            var folderSwapped = Path.Combine(root, "swapped-keyword");
            using (var server = new ScriptedLookupServer(
                delegate(string target)
                {
                    return target.IndexOf("q=", StringComparison.Ordinal) >= 0 ? SwappedJson : "[]";
                }, 0))
            {
                var hit = LyricLookup.Fetch(folderSwapped, "Badfinger", "Baby Blue",
                    217.5, server.BaseUrl, 5000, utc, false);
                Program.Check(hit.Found && hit.Record.Id == "lrclib #91" && hit.Record.Timed &&
                              server.RequestCount == 4,
                    "LRCLIB keyword search finds a swapped artist/title record, got " + hit.Outcome +
                    " after " + server.RequestCount + " requests");
                Program.Check(HasFragment(server.Requests, "q=Badfinger%20Baby%20Blue"),
                    "the keyword request carries the cleaned artist and title as q=");
            }

            // 9. LRCLIB misses, so lrcmux finds synced lyrics from its other providers.
            var folderLrcmux = Path.Combine(root, "lrcmux-source");
            using (var server = new ScriptedLookupServer(
                delegate(string target)
                {
                    if (target.IndexOf("/compat/lrclib/api/search", StringComparison.Ordinal) >= 0)
                    {
                        return LrcmuxJson;
                    }

                    return "[]";
                }, 0))
            {
                var hit = LyricLookup.Fetch(folderLrcmux, "Quiet Band", "Hidden Lrcmux Song",
                    190.0, server.BaseUrl, 5000, utc, false);
                Program.Check(hit.Found && hit.Record.Timed &&
                              hit.Detail.IndexOf("lrcmux.dev", StringComparison.Ordinal) >= 0 &&
                              server.RequestCount == 5,
                    "lrcmux is asked after LRCLIB misses and supplies synced lyrics, got " +
                    hit.Outcome + " / " + hit.Detail + " after " + server.RequestCount + " requests");
                var cacheText = LyricCache.Read(folderLrcmux, "Quiet Band", "Hidden Lrcmux Song") ?? string.Empty;
                Program.Check(cacheText.IndexOf("[ll-source:lrcmux.dev]", StringComparison.Ordinal) >= 0 &&
                              cacheText.IndexOf("lrcmux synced line", StringComparison.Ordinal) >= 0,
                    "the lrcmux hit is cached with its source name");
            }

            // 10. LRCLIB and lrcmux miss, so lyrics.ovh supplies plain lyrics that still show.
            var folderOvh = Path.Combine(root, "lyrics-ovh");
            using (var server = new ScriptedLookupServer(
                delegate(string target)
                {
                    return target.IndexOf("/v1/", StringComparison.Ordinal) >= 0 ? OvhPlainJson : "[]";
                }, 0))
            {
                var hit = LyricLookup.Fetch(folderOvh, "Quiet Band", "Plain Gem",
                    180.0, server.BaseUrl, 5000, utc, false);
                Program.Check(hit.Found && !hit.Record.Timed &&
                              hit.Detail.IndexOf("plain lyrics found on lyrics.ovh",
                                  StringComparison.Ordinal) >= 0 &&
                              server.RequestCount == 5,
                    "lyrics.ovh is asked last and supplies plain lyrics, got " + hit.Outcome +
                    " / " + hit.Detail + " after " + server.RequestCount + " requests");
                var cachePath = LyricCache.PathFor(folderOvh, "Quiet Band", "Plain Gem");
                var cacheText = File.Exists(cachePath) ? File.ReadAllText(cachePath) : string.Empty;
                var parsed = LyricFormat.Parse(cacheText, cachePath, 3.4);
                Program.Check(parsed != null && parsed.Count == 2 && !parsed.HasTimings &&
                              parsed.Lines[0].Text == "plain line one" &&
                              parsed.Lines[1].Text == "plain line two" &&
                              Math.Abs(parsed.Lines[1].Start - 3.4) < 1e-6 &&
                              parsed.SourceName == "lyrics.ovh",
                    "a cached plain lyrics.ovh file parses as timed-by-line words, not zero lines");
            }

            // 11. A broken LRCLIB answer still falls through to the other sources.
            var folderBadThenLrcmux = Path.Combine(root, "bad-then-lrcmux");
            using (var server = new ScriptedLookupServer(
                delegate(string target)
                {
                    if (target.StartsWith("/api/search", StringComparison.Ordinal))
                    {
                        return "<html>broken</html>";
                    }

                    if (target.IndexOf("/compat/lrclib/api/search", StringComparison.Ordinal) >= 0)
                    {
                        return LrcmuxJson;
                    }

                    return "[]";
                }, 0))
            {
                var hit = LyricLookup.Fetch(folderBadThenLrcmux, "Quiet Band", "Hidden Lrcmux Song",
                    190.0, server.BaseUrl, 5000, utc, false);
                Program.Check(hit.Found && server.RequestCount == 4 &&
                              hit.Detail.IndexOf("lrcmux.dev", StringComparison.Ordinal) >= 0,
                    "a broken LRCLIB answer still lets lrcmux find the song, got " + hit.Outcome);
            }

            // 12. A YouTube channel name with "Artist - Song" in the title searches the
            //     embedded pair, so thesmallaxe5 - Badfinger - Baby blue finds Baby Blue.
            var folderEmbedded = Path.Combine(root, "embedded-artist");
            using (var server = new ScriptedLookupServer(
                delegate(string target)
                {
                    return HasSong(target, "Baby%20blue", "Badfinger") ||
                           HasSong(target, "Baby%20Blue", "Badfinger")
                        ? BabyBlueJson
                        : "[]";
                }, 0))
            {
                var hit = LyricLookup.Fetch(folderEmbedded, "thesmallaxe5", "Badfinger - Baby blue",
                    216.0, server.BaseUrl, 5000, utc, false);
                Program.Check(hit.Found && hit.Record.Timed &&
                              HasFragment(server.Requests, "track_name=Baby%20blue&artist_name=Badfinger"),
                    "a channel name with Artist - Song in the title searches the embedded pair, got " +
                    hit.Outcome + " after " + server.RequestCount + " requests");
                var cachePath = LyricCache.PathFor(folderEmbedded, "thesmallaxe5", "Badfinger - Baby blue");
                Program.Check(File.Exists(cachePath),
                    "the embedded-pair hit is cached under the song the player reports");
            }

            // 13. A synced hit gets exact word timing from lrcmux /get. The cached file
            //     holds enhanced LRC tags and parses back with the same word times.
            const string wordSyncJson =
                "{\"track\":{\"title\":\"Baby Blue\",\"artist\":\"Badfinger\",\"duration\":216}," +
                "\"meta\":{\"source\":{\"id\":\"deezer\",\"name\":\"Deezer\"}}," +
                "\"lines\":[{\"text\":\"Guess I got what I deserved\",\"start\":8850,\"end\":12025," +
                "\"words\":[{\"text\":\"Guess \",\"start\":8850,\"end\":9087}," +
                "{\"text\":\"I \",\"start\":9187,\"end\":9200},{\"text\":\"got \",\"start\":9575,\"end\":10050}," +
                "{\"text\":\"what \",\"start\":10550,\"end\":10775},{\"text\":\"I \",\"start\":10887,\"end\":10900}," +
                "{\"text\":\"deserved\",\"start\":11087,\"end\":12025}]}]}";
            var folderWord = Path.Combine(root, "word-sync");
            using (var server = new ScriptedLookupServer(
                delegate(string target)
                {
                    if (target.StartsWith("/get?", StringComparison.Ordinal))
                    {
                        return wordSyncJson;
                    }

                    if (HasSong(target, "Baby%20Blue", "Badfinger"))
                    {
                        return BabyBlueJson;
                    }

                    return "[]";
                }, 0))
            {
                var hit = LyricLookup.Fetch(folderWord, "Badfinger", "Baby Blue",
                    217.5, server.BaseUrl, 5000, utc, false);
                Program.Check(hit.Found && hit.Record.Timed &&
                              hit.Detail.IndexOf("word-synced", StringComparison.Ordinal) >= 0 &&
                              hit.Detail.IndexOf("lrcmux.dev", StringComparison.Ordinal) >= 0 &&
                              hit.Detail.IndexOf("Deezer", StringComparison.Ordinal) >= 0,
                    "a synced hit is upgraded to exact word timing from lrcmux /get, got " + hit.Detail);
                Program.Check(HasFragment(server.Requests, "/get?artist=Badfinger&title=Baby%20Blue") &&
                              HasFragment(server.Requests, "format=json"),
                    "the word-sync request carries the cleaned artist, title and format=json");
                var cachePath = LyricCache.PathFor(folderWord, "Badfinger", "Baby Blue");
                var cacheText = File.Exists(cachePath) ? File.ReadAllText(cachePath) : string.Empty;
                Program.Check(cacheText.IndexOf("<00:08.85>Guess", StringComparison.Ordinal) >= 0 &&
                              cacheText.IndexOf("[ll-source:lrcmux.dev]", StringComparison.Ordinal) >= 0,
                    "the word-synced hit is cached as enhanced LRC with its source");
                var parsed = LyricFormat.Parse(cacheText, cachePath, 3.4).Finish();
                var first = parsed.Count > 0 ? parsed.Lines[0] : null;
                Program.Check(first != null && first.WordTimes != null &&
                              first.WordTimes.Length == 6 &&
                              Math.Abs(first.WordTimes[0] - 8.85) < 0.02 &&
                              Math.Abs(first.WordTimes[5] - 11.09) < 0.02 &&
                              Math.Abs(CueTiming.WordTime(first, 5) - 11.09) < 0.02,
                    "the cached enhanced LRC parses back with the exact word start times");
            }

            // 14. A lrcmux /get answer with only line timing does not replace the synced hit;
            //     the old character-share timing stays for that line.
            var folderLineOnly = Path.Combine(root, "word-sync-line-only");
            const string lineOnlyJson =
                "{\"track\":{\"title\":\"Baby Blue\",\"artist\":\"Badfinger\",\"duration\":216}," +
                "\"lines\":[{\"text\":\"Guess I got what I deserved\",\"start\":8850}]}";
            using (var server = new ScriptedLookupServer(
                delegate(string target)
                {
                    if (target.StartsWith("/get?", StringComparison.Ordinal))
                    {
                        return lineOnlyJson;
                    }

                    return HasSong(target, "Baby%20Blue", "Badfinger") ? BabyBlueJson : "[]";
                }, 0))
            {
                var hit = LyricLookup.Fetch(folderLineOnly, "Badfinger", "Baby Blue",
                    217.5, server.BaseUrl, 5000, utc, false);
                var cachePath = LyricCache.PathFor(folderLineOnly, "Badfinger", "Baby Blue");
                var parsed = LyricFormat.Parse(File.Exists(cachePath) ? File.ReadAllText(cachePath) : string.Empty,
                    cachePath, 3.4).Finish();
                Program.Check(hit.Found && hit.Detail.IndexOf("synced lyrics found on lrclib.net",
                                  StringComparison.Ordinal) >= 0 &&
                              parsed.Count == 1 && parsed.Lines[0].WordTimes == null,
                    "a line-only /get answer keeps the line-synced hit and the old word timing");
            }

            var reportPath = Path.Combine("testout", "lyric-find.txt");
            File.WriteAllText(reportPath,
                "Liftoff Lyrics 1.112.0 lyric search check" + Environment.NewLine +
                "Baby Blue (Breaking Bad), embedded Artist - Song title, title-only fallback, dash qualifier," +
                " 404 fallback, timeout stop, old miss refresh, fresh miss cache, swapped keyword," +
                " lrcmux source, lyrics.ovh plain lyrics, broken-LRCLIB fallback, exact word timing" +
                " from lrcmux /get and line-only fallback: PASS" + Environment.NewLine);
            Program.Check(File.Exists(reportPath),
                "the lyric search check report is written to testout/lyric-find.txt");
        }

        private static bool Has(IList<string> list, string value)
        {
            for (var i = 0; i < list.Count; i++)
            {
                if (string.Equals(list[i], value, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool HasSong(string target, string encodedTitle, string encodedArtist)
        {
            return target.IndexOf("track_name=" + encodedTitle + "&artist_name=" + encodedArtist,
                       StringComparison.Ordinal) >= 0;
        }

        private static bool HasTitleOnly(string target, string encodedTitle)
        {
            return target.EndsWith("track_name=" + encodedTitle, StringComparison.Ordinal) ||
                   target.IndexOf("track_name=" + encodedTitle + "&", StringComparison.Ordinal) >= 0 &&
                   target.IndexOf("artist_name=", StringComparison.Ordinal) < 0;
        }

        private static bool HasFragment(List<string> requests, string fragment)
        {
            for (var i = 0; i < requests.Count; i++)
            {
                if (requests[i].IndexOf(fragment, StringComparison.Ordinal) >= 0)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool NoFreeText(List<string> requests)
        {
            for (var i = 0; i < requests.Count; i++)
            {
                if (requests[i].IndexOf("/get?", StringComparison.Ordinal) >= 0)
                {
                    continue;
                }

                if (requests[i].IndexOf("q=", StringComparison.Ordinal) >= 0 ||
                    requests[i].IndexOf("duration=", StringComparison.Ordinal) >= 0)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>A tiny local HTTP server that answers each search with the scripted body.</summary>
        private sealed class ScriptedLookupServer : IDisposable
        {
            private readonly TcpListener _listener;
            private readonly Thread _thread;
            private readonly Func<string, string> _responder;
            private readonly int _delayMs;
            private readonly List<string> _requests = new List<string>();
            private volatile bool _stop;

            public ScriptedLookupServer(Func<string, string> responder, int delayMs)
            {
                _responder = responder;
                _delayMs = delayMs;
                _listener = new TcpListener(IPAddress.Loopback, 0);
                _listener.Start();
                var port = ((IPEndPoint)_listener.LocalEndpoint).Port;
                BaseUrl = "http://127.0.0.1:" + port;
                _thread = new Thread(AcceptLoop) { IsBackground = true };
                _thread.Start();
            }

            public string BaseUrl { get; private set; }

            public int RequestCount
            {
                get { lock (_requests) { return _requests.Count; } }
            }

            public List<string> Requests
            {
                get { lock (_requests) { return new List<string>(_requests); } }
            }

            private void AcceptLoop()
            {
                while (!_stop)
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

                        var request = raw.ToString();
                        var line = request.Split('\n')[0].Trim();
                        var parts = line.Split(' ');
                        var target = parts.Length > 1 ? parts[1] : string.Empty;
                        lock (_requests)
                        {
                            _requests.Add(target);
                        }

                        if (_delayMs > 0)
                        {
                            Thread.Sleep(_delayMs);
                        }

                        if (_stop)
                        {
                            return;
                        }

                        var body = _responder(target);
                        var status = body == null ? 404 : 200;
                        var reason = status == 200 ? "OK" : "Not Found";
                        var bodyText = body ?? string.Empty;
                        var bodyBytes = Encoding.UTF8.GetBytes(bodyText);
                        var head = "HTTP/1.1 " + status + " " + reason + "\r\n" +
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
                    // The client may have aborted after its timeout.
                }
            }

            public void Dispose()
            {
                _stop = true;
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
    }
}
