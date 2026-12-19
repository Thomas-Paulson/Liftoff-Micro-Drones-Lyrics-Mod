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
    /// 1.153.0 word-timing search: lrc.red is asked first for word-timed lyrics, the
    /// names and lengths are matched after cleaning, only line timing falls back as
    /// before with a log note, and an old line-timed cache is checked once.
    /// </summary>
    internal static class WordTimingSearchCheck
    {
        private const string WordLrc =
            "[ti:Mr. Brightside]\n[ar:The Killers]\n[length:03:45]\n\n" +
            "[00:12.34]<00:12.34>Im <00:12.60>coming <00:13.10>out <00:13.40>of <00:13.70>my <00:14.00>cage\n";

        private const string LineLrc =
            "[ti:Mr. Brightside]\n[ar:The Killers]\n[length:03:45]\n\n[00:12.34]Im coming out of my cage\n";

        private const string LrcRedSearch =
            "{\"hits\":[" +
            "{\"isrc\":\"GBAAA0000001\",\"title\":\"Mr. Brightside\",\"artist\":\"The Killers\",\"album\":\"Hot Fuss\",\"duration\":227.9}," +
            "{\"isrc\":\"USIR20400750\",\"title\":\"Mr. Brightside (CD Pro Version)\",\"artist\":\"The Killers\",\"album\":\"Hot Fuss\",\"duration\":225.093}," +
            "{\"isrc\":\"USIR55555555\",\"title\":\"Mr. Brightside (Live)\",\"artist\":\"The Killers\",\"album\":\"Live\",\"duration\":228.1}," +
            "{\"isrc\":\"USIR20400274\",\"title\":\"Mr. Brightside\",\"artist\":\"The Killers\",\"album\":\"Hot Fuss\",\"duration\":224.0}," +
            "{\"isrc\":\"USIR99999999\",\"title\":\"Mr. Brightside\",\"artist\":\"Other Singer\",\"album\":\"Covers\",\"duration\":227.9}," +
            "{\"isrc\":\"USUM70741299\",\"title\":\"Stronger\",\"artist\":\"Kanye West\",\"album\":\"Graduation\",\"duration\":314.267}" +
            "],\"next\":null}";

        private const string LrclibLineJson =
            "[{\"id\":77,\"trackName\":\"Mr. Brightside\",\"artistName\":\"The Killers\",\"duration\":228.0," +
            "\"syncedLyrics\":\"[00:12.34]Im coming out of my cage\",\"plainLyrics\":\"Im coming out of my cage\"}]";

        private const string WordSyncJson =
            "{\"track\":{\"title\":\"Song\",\"artist\":\"Band\",\"duration\":210}," +
            "\"meta\":{\"source\":{\"id\":\"deezer\",\"name\":\"Deezer\"}}," +
            "\"lines\":[{\"text\":\"Guess I got what I deserved\",\"start\":8850,\"end\":12025," +
            "\"words\":[{\"text\":\"Guess \",\"start\":8850,\"end\":9087},{\"text\":\"I \",\"start\":9187,\"end\":9200}," +
            "{\"text\":\"got \",\"start\":9575,\"end\":10050},{\"text\":\"what \",\"start\":10550,\"end\":10775}," +
            "{\"text\":\"I \",\"start\":10887,\"end\":10900},{\"text\":\"deserved\",\"start\":11087,\"end\":12025}]}]}";

        public static void Run()
        {
            Program.Section("word timing search: lrc.red first, names, length and cache");
            CheckCleaning();
            CheckLrcRedApi();
            CheckWordSourcePreferred();
            CheckLineOnlyFallback();
            CheckRedDownFallsThrough();
            CheckOldCacheUpgrade();
            CheckNoisyRecordTitleWordSync();
            CheckRedTimeoutIsQuick();
            CheckRedVersionSymmetric();
        }

        private static void CheckCleaning()
        {
            Program.Check(TitleClean.Clean("Never Gonna Give You Up (2022 Remaster)") ==
                          "Never Gonna Give You Up" &&
                          TitleClean.Clean("Bohemian Rhapsody (Remastered 2011)") == "Bohemian Rhapsody" &&
                          TitleClean.Clean("Wake Me Up (Radio Edit)") == "Wake Me Up" &&
                          TitleClean.Clean("Mr. Brightside (CD Pro Version)") == "Mr. Brightside" &&
                          TitleClean.Clean("Get Lucky (feat. Pharrell Williams)") == "Get Lucky" &&
                          TitleClean.Clean("Song (Live at Wembley)") == "Song (Live at Wembley)" &&
                          TitleClean.Clean("Wake Me Up (Reggae Mix)") == "Wake Me Up (Reggae Mix)",
                "edition labels (remaster, radio edit, CD Pro Version, feat.) are stripped; live and remix are kept");

            string artist;
            string title;
            TitleClean.ArtistAndTitle("Queen Official",
                "Queen \u2013 Bohemian Rhapsody (Official Video Remastered)", out artist, out title);
            Program.Check(artist == "Queen" && title == "Bohemian Rhapsody",
                "an en dash and a channel name clean to the real artist and title, got " + artist + " / " + title);
            Program.Check(TitleClean.Clean("Rick Astley - Never Gonna Give You Up (Official Video) (4K Remaster)") ==
                          "Rick Astley - Never Gonna Give You Up",
                "a YouTube title with Official Video and 4K Remaster cleans to Artist - Title");

            Program.Check(LyricPick.NamesMatch("Queen", "Bohemian Rhapsody (Remastered 2011)",
                              "Queen Official", "Queen \u2013 Bohemian Rhapsody") &&
                          LyricPick.NamesMatch("The Killers", "Mr. Brightside (CD Pro Version)",
                              "TheKillersMusic", "Mr. Brightside") &&
                          !LyricPick.NamesMatch("The Killers", "Mr. Brightside", "Other Singer", "Mr. Brightside"),
                "names match after cleaning, and a different singer stays different");

            // A record title that still carries its edition year matches the clean track.
            var records = new List<LyricCandidate>
            {
                new LyricCandidate
                {
                    Id = "lrclib #1", Artist = "Nirvana", Title = "Smells Like Teen Spirit (Remastered)",
                    Duration = 301.9, Timed = true, Text = "[00:01.00]words here", Source = "lrclib.net"
                }
            };
            LyricCandidate chosen;
            var picked = LyricLookup.TrySelect(records, "Nirvana", "Smells Like Teen Spirit", 301.5, out chosen);
            Program.Check(picked && chosen.Id == "lrclib #1",
                "a record with (Remastered) in its title matches the clean track name");
        }

        private static void CheckLrcRedApi()
        {
            var url = LrcRedApi.SearchUrl(null, "Journey", "Don't Stop Believin'");
            Program.Check(url == "https://lrc.red/search.json?q=Dont%20Stop%20Believin%20Journey" ||
                          url == "https://lrc.red/search.json?q=Dont%20Stop%20Believin%27%20Journey",
                "the lrc.red search drops the apostrophes that make its search miss, got " + url);
            Program.Check(LrcRedApi.SongUrl(null, "usir20400750", ".lrc") ==
                          "https://lrc.red/s/USIR20400750.lrc" &&
                          LrcRedApi.SongUrl(null, "../bad", ".lrc").Length == 0 &&
                          LrcRedApi.SongUrl(null, "SHORT", ".lrc").Length == 0,
                "the lrc.red lyric URL uses an uppercase checked ISRC only");

            var hits = LrcRedApi.ParseSearch(LrcRedSearch);
            Program.Check(hits.Count == 6 && hits[1].Isrc == "USIR20400750" &&
                          hits[1].Title == "Mr. Brightside (CD Pro Version)" &&
                          hits[1].Artist == "The Killers" &&
                          Math.Abs(hits[1].Duration - 225.093) < 0.01 &&
                          LrcRedApi.ParseSearch("<html>broken</html>").Count == 0 &&
                          LrcRedApi.ParseSearch(null).Count == 0 &&
                          LrcRedApi.ParseSearch("{\"hits\":[{\"isrc\":\"bad\",\"title\":\"X\"}]}").Count == 0,
                "the lrc.red search answer parses hits and ignores broken or unsafe ones");

            Program.Check(LyricFormat.HasWordTags(WordLrc) &&
                          !LyricFormat.HasWordTags(LineLrc) &&
                          !LyricFormat.HasWordTags("<html><b>no</b></html>") &&
                          !LyricFormat.HasWordTags(null),
                "enhanced LRC word tags are told apart from line timing and HTML");
        }

        private static void CheckWordSourcePreferred()
        {
            var folder = NewFolder("word-preferred");
            using (var server = new ScriptedServer(delegate(string target)
            {
                if (target.StartsWith("/search.json", StringComparison.Ordinal))
                {
                    return LrcRedSearch;
                }

                if (target.StartsWith("/s/USIR20400750.lrc", StringComparison.Ordinal))
                {
                    return WordLrc;
                }

                if (target.StartsWith("/s/GBAAA0000001.lrc", StringComparison.Ordinal))
                {
                    return LineLrc;
                }

                if (target.StartsWith("/api/search", StringComparison.Ordinal))
                {
                    return LrclibLineJson;
                }

                return "[]";
            }, 0))
            {
                var hit = LyricLookup.Fetch(folder, "TheKillersMusic",
                    "The Killers - Mr. Brightside (Official Music Video)", 228.0,
                    server.BaseUrl, 5000, Utc(), false, server.BaseUrl);
                var text = LyricCache.Read(folder, "TheKillersMusic",
                    "The Killers - Mr. Brightside (Official Music Video)") ?? string.Empty;
                var requests = server.Requests;

                Program.Check(hit.Found && hit.Outcome == LyricLookupOutcome.Hit &&
                              hit.Record.Source == "lrc.red" &&
                              hit.Record.Id == "lrc.red USIR20400750" &&
                              hit.Detail.IndexOf("word-synced lyrics found on lrc.red",
                                  StringComparison.Ordinal) >= 0,
                    "a word-timed lrc.red hit is chosen first, got " + hit.Outcome + " / " + hit.Detail);
                Program.Check(LyricFormat.HasWordTags(text) &&
                              text.IndexOf("[ll-source:lrc.red]", StringComparison.Ordinal) >= 0 &&
                              text.IndexOf("[ll-word:word]", StringComparison.Ordinal) >= 0,
                    "the word-timed hit is cached with its source and the word check mark");
                Program.Check(!HasRequest(requests, "/api/search") && !HasRequest(requests, "/get?"),
                    "after the word-timed lrc.red hit no LRCLIB or lrcmux request is made, got " +
                    string.Join(" ", requests.ToArray()));
                Program.Check(HasRequest(requests, "/search.json?q=Mr.%20Brightside%20The%20Killers") ||
                              HasRequest(requests, "/search.json?q=Mr.%20Brightside"),
                    "the lrc.red search asks for the cleaned title and artist");
                Program.Check(Contains(requests, "/s/GBAAA0000001.lrc"),
                    "a closer line-timed hit is skipped in favour of a word-timed hit");
                Program.Check(!Contains(requests, "/s/USIR55555555.lrc"),
                    "a live version at the right length is not used for the studio song");
                Program.Check(!Contains(requests, "/s/USIR20400274.lrc"),
                    "a word-timed hit over 3 s away from the track is not downloaded");

                var again = LyricLookup.Fetch(folder, "TheKillersMusic",
                    "The Killers - Mr. Brightside (Official Music Video)", 228.0,
                    server.BaseUrl, 5000, Utc(), false, server.BaseUrl);
                Program.Check(again.Found && again.FromCache && server.RequestCount == requests.Count,
                    "a second play reuses the cached word-timed hit with no network request");
            }
        }

        private static void CheckLineOnlyFallback()
        {
            var folder = NewFolder("line-fallback");
            using (var server = new ScriptedServer(delegate(string target)
            {
                if (target.StartsWith("/search.json", StringComparison.Ordinal))
                {
                    // A line-only hit that fits the length, and a word hit far away.
                    return "{\"hits\":[" +
                           "{\"isrc\":\"USIR20400274\",\"title\":\"Mr. Brightside\",\"artist\":\"The Killers\",\"duration\":228.0}," +
                           "{\"isrc\":\"USIR20400750\",\"title\":\"Mr. Brightside\",\"artist\":\"The Killers\",\"duration\":224.0}" +
                           "]}";
                }

                if (target.StartsWith("/s/USIR20400274.lrc", StringComparison.Ordinal))
                {
                    return LineLrc;
                }

                if (target.StartsWith("/api/search", StringComparison.Ordinal))
                {
                    return LrclibLineJson;
                }

                return "[]";
            }, 0))
            {
                var hit = LyricLookup.Fetch(folder, "The Killers", "Mr. Brightside", 228.0,
                    server.BaseUrl, 5000, Utc(), false, server.BaseUrl);
                var text = LyricCache.Read(folder, "The Killers", "Mr. Brightside") ?? string.Empty;
                Program.Check(hit.Found && hit.Record.Timed && !LyricFormat.HasWordTags(text),
                    "only line timing is used when no word-timed file fits the track length");
                Program.Check(hit.Detail.IndexOf("synced lyrics found on lrclib.net", StringComparison.Ordinal) >= 0 &&
                              hit.Detail.IndexOf("line timing; no word timing found", StringComparison.Ordinal) >= 0 &&
                              hit.Detail.IndexOf("lrc.red had line timing only", StringComparison.Ordinal) >= 0,
                    "the log line says line timing was used and no word timing was found, got " + hit.Detail);
                Program.Check(text.IndexOf("[ll-word:line]", StringComparison.Ordinal) >= 0,
                    "the cached line-timed hit is marked as word checked");

                var before = server.RequestCount;
                var again = LyricLookup.Fetch(folder, "The Killers", "Mr. Brightside", 228.0,
                    server.BaseUrl, 5000, Utc(), false, server.BaseUrl);
                Program.Check(again.FromCache && server.RequestCount == before,
                    "a line-timed cache with the check mark is not searched again");
            }
        }

        private static void CheckRedDownFallsThrough()
        {
            var folder = NewFolder("red-down");
            using (var server = new ScriptedServer(delegate(string target)
            {
                if (target.StartsWith("/search.json", StringComparison.Ordinal))
                {
                    return "<html>not json</html>";
                }

                if (target.StartsWith("/api/search", StringComparison.Ordinal))
                {
                    return LrclibLineJson;
                }

                return "[]";
            }, 0))
            {
                var hit = LyricLookup.Fetch(folder, "The Killers", "Mr. Brightside", 228.0,
                    server.BaseUrl, 5000, Utc(), false, server.BaseUrl);
                Program.Check(hit.Found && hit.Record.Source == "lrclib.net" &&
                              hit.Detail.IndexOf("line timing; no word timing found", StringComparison.Ordinal) >= 0,
                    "a broken lrc.red answer falls through to LRCLIB and keeps line timing, got " +
                    hit.Outcome + " / " + hit.Detail);
            }

            // A real custom base URL without an lrc.red base keeps the older single-server tests
            // unchanged: no lrc.red request is made.
            var folderOld = NewFolder("no-red-base");
            using (var server = new ScriptedServer(delegate(string target)
            {
                return target.StartsWith("/api/search", StringComparison.Ordinal) ? LrclibLineJson : "[]";
            }, 0))
            {
                var hit = LyricLookup.Fetch(folderOld, "The Killers", "Mr. Brightside", 228.0,
                    server.BaseUrl, 5000, Utc(), false);
                Program.Check(hit.Found && !HasRequest(server.Requests, "/search.json"),
                    "a custom test base URL without an lrc.red base makes no lrc.red request");
            }
        }

        private static void CheckOldCacheUpgrade()
        {
            var folder = NewFolder("old-cache-upgrade");
            Directory.CreateDirectory(folder);
            const string old =
                "[ti:Old Song]\n[ar:Old Band]\n[length:03:30]\n[ll-id:lrclib #5]\n[ll-source:lrclib.net]\n" +
                "[00:05.00]line only words\n";
            File.WriteAllText(LyricCache.PathFor(folder, "Old Band", "Old Song"), old);
            using (var server = new ScriptedServer(delegate(string target)
            {
                if (target.StartsWith("/search.json", StringComparison.Ordinal))
                {
                    return "{\"hits\":[{\"isrc\":\"USAAA1234567\",\"title\":\"Old Song\",\"artist\":\"Old Band\",\"duration\":210.0}]}";
                }

                if (target.StartsWith("/s/USAAA1234567.lrc", StringComparison.Ordinal))
                {
                    return WordLrc;
                }

                if (target.StartsWith("/api/search", StringComparison.Ordinal))
                {
                    return "[]";
                }

                return "[]";
            }, 0))
            {
                var first = LyricLookup.Fetch(folder, "Old Band", "Old Song", 210.0,
                    server.BaseUrl, 5000, Utc(), false, server.BaseUrl);
                var text = LyricCache.Read(folder, "Old Band", "Old Song") ?? string.Empty;
                Program.Check(first.Found && !first.FromCache &&
                              first.Detail.IndexOf("word-synced lyrics found on lrc.red", StringComparison.Ordinal) >= 0 &&
                              LyricFormat.HasWordTags(text) &&
                              text.IndexOf("[ll-word:word]", StringComparison.Ordinal) >= 0,
                    "an old cached line-timed hit is upgraded to word timing once, got " + first.Detail);
                var before = server.RequestCount;
                var second = LyricLookup.Fetch(folder, "Old Band", "Old Song", 210.0,
                    server.BaseUrl, 5000, Utc(), false, server.BaseUrl);
                Program.Check(second.Found && second.FromCache && server.RequestCount == before,
                    "the upgraded cache needs no second search");
            }

            var folderNone = NewFolder("old-cache-none");
            Directory.CreateDirectory(folderNone);
            File.WriteAllText(LyricCache.PathFor(folderNone, "Old Band", "Old Song"), old);
            using (var server = new ScriptedServer(delegate(string target) { return "[]"; }, 0))
            {
                var first = LyricLookup.Fetch(folderNone, "Old Band", "Old Song", 210.0,
                    server.BaseUrl, 5000, Utc(), false, server.BaseUrl);
                var text = LyricCache.Read(folderNone, "Old Band", "Old Song") ?? string.Empty;
                var before = server.RequestCount;
                var second = LyricLookup.Fetch(folderNone, "Old Band", "Old Song", 210.0,
                    server.BaseUrl, 5000, Utc(), false, server.BaseUrl);
                Program.Check(first.Found && first.FromCache &&
                              first.Detail.IndexOf("no word timing found", StringComparison.Ordinal) >= 0 &&
                              text.IndexOf("[ll-word:line]", StringComparison.Ordinal) >= 0 &&
                              LyricFormat.HasWordTags(text) == false &&
                              second.FromCache && server.RequestCount == before,
                    "a line-timed cached hit with no word timing is marked and not searched again");
            }

            var fetcher = Read("src", "LiftoffLyrics", "LyricFetcher.cs");
            Program.Check(fetcher.Contains("LyricCache.HasWordTiming(text) || LyricCache.IsWordChecked(text)"),
                "the fetcher treats an old line-timed cache hit as not final so one lookup can upgrade it");
        }

        private static void CheckNoisyRecordTitleWordSync()
        {
            var folder = NewFolder("noisy-record-title");
            using (var server = new ScriptedServer(delegate(string target)
            {
                if (target.StartsWith("/api/search", StringComparison.Ordinal))
                {
                    return "[{\"id\":91,\"trackName\":\"Song (Remastered 2011)\",\"artistName\":\"Band\"," +
                           "\"duration\":210.0,\"syncedLyrics\":\"[00:08.00]line words here\"}]";
                }

                if (target.StartsWith("/search.json", StringComparison.Ordinal))
                {
                    return "{\"hits\":[]}";
                }

                if (target.IndexOf("/get?", StringComparison.Ordinal) >= 0 &&
                    target.IndexOf("title=Song%20(Remastered%202011)", StringComparison.Ordinal) >= 0)
                {
                    return null;
                }

                if (target.StartsWith("/get?", StringComparison.Ordinal))
                {
                    return WordSyncJson;
                }

                return "[]";
            }, 0))
            {
                var hit = LyricLookup.Fetch(folder, "Band", "Song", 210.0,
                    server.BaseUrl, 5000, Utc(), false, server.BaseUrl);
                Program.Check(hit.Found && hit.Detail.IndexOf("word-synced lyrics found on lrcmux.dev",
                                  StringComparison.Ordinal) >= 0 &&
                              Contains(server.Requests, "/get?artist=Band&title=Song&duration=210&format=json"),
                    "the lrcmux word-sync try also uses the cleaned names when a record title has a label, got " +
                    hit.Detail);
            }
        }

        private static void CheckRedTimeoutIsQuick()
        {
            var folder = NewFolder("red-timeout");
            using (var slow = new ScriptedServer(delegate(string target) { return "{\"hits\":[]}"; }, 600))
            using (var fast = new ScriptedServer(delegate(string target)
            {
                return target.StartsWith("/api/search", StringComparison.Ordinal) ? LrclibLineJson : "[]";
            }, 0))
            {
                var watch = System.Diagnostics.Stopwatch.StartNew();
                var hit = LyricLookup.Fetch(folder, "The Killers", "Mr. Brightside", 228.0,
                    fast.BaseUrl, 150, Utc(), false, slow.BaseUrl);
                watch.Stop();
                var text = LyricCache.Read(folder, "The Killers", "Mr. Brightside") ?? string.Empty;
                Program.Check(hit.Found && watch.ElapsedMilliseconds < 1200 && slow.RequestCount == 1,
                    "an lrc.red timeout stops the other lrc.red URLs and falls to LRCLIB, took " +
                    watch.ElapsedMilliseconds + " ms, requests " + slow.RequestCount + ", got " + hit.Outcome);
                Program.Check(hit.Found && text.IndexOf("[ll-word:", StringComparison.Ordinal) < 0,
                    "a line-timed hit found while lrc.red timed out keeps no word-check mark so the next play can retry");

                slow.Dispose();
                using (var redFast = new ScriptedServer(delegate(string target)
                {
                    if (target.StartsWith("/search.json", StringComparison.Ordinal))
                    {
                        return LrcRedSearch;
                    }

                    if (target.StartsWith("/s/USIR20400750.lrc", StringComparison.Ordinal))
                    {
                        return WordLrc;
                    }

                    if (target.StartsWith("/s/GBAAA0000001.lrc", StringComparison.Ordinal))
                    {
                        return LineLrc;
                    }

                    return "[]";
                }, 0))
                {
                    var retry = LyricLookup.Fetch(folder, "The Killers", "Mr. Brightside", 228.0,
                        fast.BaseUrl, 5000, Utc(), false, redFast.BaseUrl);
                    var repaired = LyricCache.Read(folder, "The Killers", "Mr. Brightside") ?? string.Empty;
                    Program.Check(retry.Found && !retry.FromCache && LyricFormat.HasWordTags(repaired) &&
                                  repaired.IndexOf("[ll-word:word]", StringComparison.Ordinal) >= 0,
                        "the next play after the lrc.red timeout retries and upgrades the cache to word timing, got " +
                        retry.Detail);
                }
            }

            // A timed-out cached upgrade is not marked checked either.
            var folderCached = NewFolder("red-timeout-upgrade");
            Directory.CreateDirectory(folderCached);
            const string old =
                "[ti:Old Song]\n[ar:Old Band]\n[length:03:30]\n[ll-id:lrclib #5]\n[ll-source:lrclib.net]\n" +
                "[00:05.00]line only words\n";
            File.WriteAllText(LyricCache.PathFor(folderCached, "Old Band", "Old Song"), old);
            using (var slow = new ScriptedServer(delegate(string target) { return "{\"hits\":[]}"; }, 600))
            using (var fast = new ScriptedServer(delegate(string target) { return "[]"; }, 0))
            {
                var hit = LyricLookup.Fetch(folderCached, "Old Band", "Old Song", 210.0,
                    fast.BaseUrl, 150, Utc(), false, slow.BaseUrl);
                var text = LyricCache.Read(folderCached, "Old Band", "Old Song") ?? string.Empty;
                Program.Check(hit.Found && hit.FromCache && slow.RequestCount == 1 &&
                              text.IndexOf("[ll-word:", StringComparison.Ordinal) < 0,
                    "an old cache hit is not marked checked when the lrc.red upgrade times out, requests " +
                    slow.RequestCount);
            }
        }

        private static void CheckRedVersionSymmetric()
        {
            var folder = NewFolder("red-version-symmetric");
            using (var server = new ScriptedServer(delegate(string target)
            {
                if (target.StartsWith("/search.json", StringComparison.Ordinal))
                {
                    return "{\"hits\":[{\"isrc\":\"USSTUDIO0001\",\"title\":\"Mr. Brightside\"," +
                           "\"artist\":\"The Killers\",\"duration\":228.0}]}";
                }

                if (target.StartsWith("/s/USSTUDIO0001.lrc", StringComparison.Ordinal))
                {
                    return WordLrc;
                }

                if (target.StartsWith("/api/search", StringComparison.Ordinal))
                {
                    return LrclibLineJson;
                }

                return "[]";
            }, 0))
            {
                var hit = LyricLookup.Fetch(folder, "The Killers", "Mr. Brightside (Live)", 228.0,
                    server.BaseUrl, 5000, Utc(), false, server.BaseUrl);
                Program.Check(hit.Found && hit.Record.Source == "lrclib.net" &&
                              !HasRequest(server.Requests, "/s/USSTUDIO0001.lrc"),
                    "a studio lrc.red hit is refused when the requested title names a live version, got " +
                    hit.Detail);
            }
        }

        private static DateTime Utc()
        {
            return new DateTime(2026, 12, 19, 12, 0, 0, DateTimeKind.Utc);
        }

        private static string NewFolder(string name)
        {
            var root = Path.Combine("testout", "word-timing-search");
            if (!Directory.Exists(root))
            {
                Directory.CreateDirectory(root);
            }

            var folder = Path.Combine(root, name);
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, true);
            }

            return folder;
        }

        private static bool HasRequest(List<string> requests, string fragment)
        {
            return Contains(requests, fragment);
        }

        private static bool Contains(List<string> requests, string fragment)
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

        private static string Read(params string[] parts)
        {
            var path = parts[0];
            for (var i = 1; i < parts.Length; i++)
            {
                path = Path.Combine(path, parts[i]);
            }

            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }

        private sealed class ScriptedServer : IDisposable
        {
            private readonly TcpListener _listener;
            private readonly Func<string, string> _responder;
            private readonly int _delayMs;
            private readonly List<string> _requests = new List<string>();
            private volatile bool _stop;

            public ScriptedServer(Func<string, string> responder, int delayMs)
            {
                _responder = responder;
                _delayMs = delayMs;
                _listener = new TcpListener(IPAddress.Loopback, 0);
                _listener.Start();
                var port = ((IPEndPoint)_listener.LocalEndpoint).Port;
                BaseUrl = "http://127.0.0.1:" + port;
                var thread = new Thread(AcceptLoop) { IsBackground = true };
                thread.Start();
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

                        var line = raw.ToString().Split('\n')[0].Trim();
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
