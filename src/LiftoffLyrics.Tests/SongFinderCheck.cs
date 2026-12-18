using System;
using System.Collections.Generic;
using System.IO;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// Offline checks for Song Finder. The saved JSON fixtures stand in for Internet Archive
    /// and lrclib.net. The download checks use real temporary files, so a partial file is
    /// seen deleted without the game.
    /// </summary>
    internal static class SongFinderCheck
    {
        private const string FixtureFolder = "src/LiftoffLyrics.Tests/Fixtures";

        public static void Run()
        {
            Program.Section("song finder: saved JSON, retry and download cleanup");

            var searchJson = Read("ia-search.json");
            var docs = SongFinderJson.ParseSearch(searchJson);
            Program.Check(docs.Count == 2, "the search fixture returns both results, got " + docs.Count);
            if (docs.Count == 2)
            {
                Program.Check(docs[0].Identifier == "blue-hour-sessions" &&
                              docs[0].Title == "Blue Hour Sessions" &&
                              docs[0].Creator == "Maya Lane",
                    "a creator given as a string keeps the title and creator");
                Program.Check(docs[1].Identifier == "night-flight-radio" &&
                              docs[1].Title == "Night Flight Radio" &&
                              docs[1].Creator == "Jon Bell, The Night Owls",
                    "a creator given as an array is joined with commas");
            }

            var emptySearch = SongFinderJson.ParseSearch(Read("ia-search-empty.json"));
            Program.Check(emptySearch.Count == 0 && SongFinderText.EmptySearchLine == "No results. Try another search.",
                "an empty search result shows one plain message");

            var audioJson = Read("ia-metadata-audio.json");
            var files = SongFinderJson.ParseAudioFiles(audioJson);
            Program.Check(files.Count == 5,
                "the metadata fixture lists the thumbnail and every audio file, got " + files.Count);
            var audio = SongFinderJson.ChooseAudio(audioJson);
            Program.Check(audio != null && audio.Name == "blue-hour-sessions.mp3" &&
                          audio.Size == 5242880L,
                "the MP3 is chosen over OGG and FLAC and the thumbnail is skipped");
            Program.Check(SongFinderJson.ChooseAudio(Read("ia-metadata-no-audio.json")) == null &&
                          SongFinderText.NoAudioLine == "No audio file found for this track.",
                "an item with no audio file returns no choice and one plain message");

            var syncedRecords = SongFinderJson.ParseLrclibSearch(Read("lrclib-search-synced.json"));
            var synced = SongFinderJson.ChooseSynced(syncedRecords);
            Program.Check(syncedRecords.Count == 2 && synced != null && synced.Id == 1002 &&
                          synced.Title == "Blue Hour" && synced.Artist == "Maya Lane" &&
                          synced.SyncedLyrics.IndexOf("[00:12.00]", StringComparison.Ordinal) >= 0,
                "the synced hit is chosen even when a plain-only record comes first");
            Program.Check(syncedRecords.Count == 2 && !syncedRecords[0].HasSynced && syncedRecords[0].PlainLyrics.Length > 0,
                "a plain-only record is kept for reading but is not synced");

            var plainOnly = SongFinderJson.ParseLrclibSearch(Read("lrclib-search-plain-only.json"));
            Program.Check(plainOnly.Count == 1 && SongFinderJson.ChooseSynced(plainOnly) == null,
                "a plain-only answer has no synced hit to download");
            var emptyLyrics = SongFinderJson.ParseLrclibSearch(Read("lrclib-search-empty.json"));
            Program.Check(emptyLyrics.Count == 0 && SongFinderJson.ChooseSynced(emptyLyrics) == null &&
                          SongFinderText.NoSyncedLine == "No synced lyrics found; this track was skipped.",
                "an empty lyric answer shows one plain skip message");

            var notFoundBody = Read("http-404.html");
            var notFoundThrew = false;
            try
            {
                var notFoundDocs = SongFinderJson.ParseSearch(notFoundBody);
                var notFoundFiles = SongFinderJson.ParseAudioFiles(notFoundBody);
                var notFoundLyrics = SongFinderJson.ParseLrclibSearch(notFoundBody);
                Program.Check(notFoundDocs.Count == 0 && notFoundFiles.Count == 0 && notFoundLyrics.Count == 0,
                    "the 404 body is read as empty results");
                Program.Check(SongFinderJson.ChooseAudio(notFoundBody) == null &&
                              SongFinderJson.ChooseSynced(notFoundLyrics) == null,
                    "the 404 body has no audio choice and no synced lyrics");
            }
            catch (Exception)
            {
                notFoundThrew = true;
            }

            Program.Check(!notFoundThrew, "a 404 body does not throw");
            Program.Check(SongFinderRetry.StatusLine("Internet Archive", 404, string.Empty) ==
                          "Internet Archive has no result for that request (404).",
                "a 404 becomes one plain status line");
            Program.Check(!SongFinderRetry.ShouldRetry(0, 404, "Not Found"),
                "a 404 is not retried");
            Program.Check(SongFinderRetry.StatusLine("Internet Archive", 429, string.Empty) ==
                          "Internet Archive is busy (429). Try again in a few seconds.",
                "a rate limit response becomes one plain line");

            Program.Check(SongFinderRetry.MaxAttempts == 2,
                "the retry rule allows one retry only");
            Program.Check(SongFinderRetry.BackoffSeconds >= 2.0 && SongFinderRetry.BackoffSeconds <= 5.0,
                "the retry backoff is a few seconds");
            Program.Check(SongFinderRetry.ShouldRetry(0, 429, string.Empty) &&
                          !SongFinderRetry.ShouldRetry(1, 429, string.Empty),
                "a rate limit retries once and never retries forever");
            Program.Check(SongFinderRetry.ShouldRetry(0, 503, "Server error") &&
                          !SongFinderRetry.ShouldRetry(1, 503, "Server error"),
                "a server error retries once and then stops");
            Program.Check(SongFinderRetry.ShouldRetry(0, 0, "network error") &&
                          !SongFinderRetry.ShouldRetry(1, 0, "network error"),
                "a network error retries once and then stops");
            var waitLine = SongFinderRetry.WaitLine("Internet Archive", 429);
            Program.Check(waitLine.Contains("busy (429)") && waitLine.Contains("Waiting") &&
                          waitLine.Contains("3") && waitLine.Contains("one retry") &&
                          waitLine.IndexOf('\n') < 0,
                "the menu shows one plain status line while it waits: " + waitLine);

            var partialFolder = Path.Combine("testout", "songfinder-check");
            if (Directory.Exists(partialFolder))
            {
                Directory.Delete(partialFolder, true);
            }

            Directory.CreateDirectory(partialFolder);

            var truncatedPart = Path.Combine(partialFolder, "truncated.mp3.part");
            var truncatedFinal = Path.Combine(partialFolder, "truncated.mp3");
            WriteBytes(truncatedPart, 50);
            var truncated = SongDownloadPolicy.Commit(truncatedPart, truncatedFinal, 200, 50, 100, 100, string.Empty);
            Program.Check(!truncated.Ok && !File.Exists(truncatedPart) && !File.Exists(truncatedFinal) &&
                          truncated.Message == SongFinderText.IncompleteFileLine,
                "a truncated download is deleted and reported as incomplete");

            var emptyPart = Path.Combine(partialFolder, "empty.mp3.part");
            var emptyFinal = Path.Combine(partialFolder, "empty.mp3");
            File.WriteAllBytes(emptyPart, new byte[0]);
            var empty = SongDownloadPolicy.Commit(emptyPart, emptyFinal, 200, 0, 0, 0, string.Empty);
            Program.Check(!empty.Ok && !File.Exists(emptyPart) && !File.Exists(emptyFinal) &&
                          empty.Message == SongFinderText.EmptyFileLine,
                "a zero-byte download is deleted and reported as empty");

            var errorPart = Path.Combine(partialFolder, "server.mp3.part");
            var errorFinal = Path.Combine(partialFolder, "server.mp3");
            WriteBytes(errorPart, 20);
            var serverError = SongDownloadPolicy.Commit(errorPart, errorFinal, 500, 20, 0, 0, "Server error");
            Program.Check(!serverError.Ok && !File.Exists(errorPart) && !File.Exists(errorFinal) &&
                          serverError.Message.IndexOf("500", StringComparison.Ordinal) >= 0 &&
                          serverError.Message.IndexOf('\n') < 0,
                "a server error download is deleted and reported in one plain line");

            var okPart = Path.Combine(partialFolder, "ok.mp3.part");
            var okFinal = Path.Combine(partialFolder, "ok.mp3");
            WriteBytes(okPart, 10);
            var saved = SongDownloadPolicy.Commit(okPart, okFinal, 200, 10, 10, 10, string.Empty);
            Program.Check(saved.Ok && !File.Exists(okPart) && File.Exists(okFinal) &&
                          new FileInfo(okFinal).Length == 10,
                "a complete download is moved to its final name");

            var songFinder = Read("src/LiftoffLyrics/SongFinder.cs");
            var retrySource = Read("src/LiftoffLyrics.Core/SongFinderJson.cs");
            Program.Check(songFinder.Contains("SongFinderJson.ParseSearch") &&
                          songFinder.Contains("SongFinderJson.ParseAudioFiles") &&
                          songFinder.Contains("SongFinderJson.ChooseAudio") &&
                          songFinder.Contains("SongFinderJson.ParseLrclibSearch") &&
                          songFinder.Contains("SongFinderJson.ChooseSynced") &&
                          !songFinder.Contains("JsonUtility.FromJson<Ia") &&
                          !songFinder.Contains("JsonUtility.FromJson<Lrc"),
                "Song Finder uses the Core JSON readers, not Unity JsonUtility");
            Program.Check(songFinder.Contains("SongFinderRetry.MaxAttempts") &&
                          songFinder.Contains("SongFinderRetry.ShouldRetry") &&
                          songFinder.Contains("SongFinderRetry.WaitLine") &&
                          songFinder.Contains("new WaitForSecondsRealtime") &&
                          songFinder.Contains("DownloadHandlerFile(partPath)") &&
                          songFinder.Contains("SongDownloadPolicy.Commit(partPath, audioPath") &&
                          songFinder.Contains("CleanupPartial(partPath)") &&
                          retrySource.Contains("public const int MaxAttempts = 2") &&
                          retrySource.Contains("public const double BackoffSeconds = 3.0"),
                "the runtime uses one delayed retry, waits without blocking, and checks the part file");
            Program.Check(songFinder.Contains("SongFinderText.EmptySearchLine") &&
                          songFinder.Contains("SongFinderText.NoSyncedLine") &&
                          songFinder.Contains("SongFinderText.NoAudioLine") &&
                          retrySource.Contains("public static SongDownloadResult Commit"),
                "the runtime uses the plain messages and the testable download commit path");
        }

        private static string Read(string name)
        {
            var path = name.IndexOf('/') >= 0 || name.EndsWith(".cs", StringComparison.Ordinal)
                ? name
                : Path.Combine(FixtureFolder, name);
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }

        private static void WriteBytes(string path, int count)
        {
            var bytes = new byte[count];
            for (var i = 0; i < bytes.Length; i++)
            {
                bytes[i] = (byte)(i % 251);
            }

            File.WriteAllBytes(path, bytes);
        }
    }
}
