using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using BepInEx.Logging;
using LiftoffLyrics.Core;
using UnityEngine;
using UnityEngine.Networking;

namespace LiftoffLyrics
{
    internal class IaDoc
    {
        public string identifier;
        public string title;
        public string creator;
    }

    internal sealed class SongFinder
    {
        private readonly LyricRuntime _host;
        private readonly string _folder;
        private readonly ManualLogSource _log;

        public bool Open;
        public string SearchText = string.Empty;
        public readonly List<IaDoc> Results = new List<IaDoc>();
        public int Selected;
        public string Status = "Type a search, then press Enter.";
        public float Progress;
        public bool Busy;

        private bool _downloading;
        private bool _cancelRequested;
        private UnityWebRequest _activeRequest;
        private float _downloadStartRealtime;
        private string _replyBody = string.Empty;
        private int _replyStatus;
        private bool _replyOk;
        private string _replyError = string.Empty;
        private const int MaxCachedSearches = 16;
        private readonly Dictionary<string, List<IaDoc>> _cache =
            new Dictionary<string, List<IaDoc>>(StringComparer.OrdinalIgnoreCase);
        private readonly Queue<string> _cacheOrder = new Queue<string>(MaxCachedSearches);

        public SongFinder(LyricRuntime host, string songFolder, ManualLogSource log)
        {
            _host = host;
            _folder = songFolder ?? string.Empty;
            _log = log;
        }

        public LocalMusic Music
        {
            get { return _host != null ? _host.Music : null; }
        }

        public string StatusLine
        {
            get { return Results.Count > 0 ? Results.Count + " result(s)" : "search music"; }
        }

        public void OpenPage()
        {
            Open = true;
            if (string.IsNullOrEmpty(Status))
            {
                Status = "Type a search, then press Enter.";
            }
        }

        public void Close()
        {
            Cancel();
            Open = false;
        }

        /// <summary>Stop any download or request and free its object on shutdown.</summary>
        public void Dispose()
        {
            Close();
            CleanupRequest();
            Results.Clear();
            _cache.Clear();
            _cacheOrder.Clear();
            Busy = false;
            Progress = 0f;
        }

        public void Cancel()
        {
            _cancelRequested = true;
            if (_activeRequest != null)
            {
                try
                {
                    _activeRequest.Abort();
                }
                catch (Exception)
                {
                }
            }
        }

        public void Type(char c)
        {
            if (Busy)
            {
                return;
            }

            if (c >= 32 && c < 127)
            {
                SearchText += c;
            }
        }

        public void Backspace()
        {
            if (Busy)
            {
                return;
            }

            if (SearchText.Length > 0)
            {
                SearchText = SearchText.Substring(0, SearchText.Length - 1);
            }
            else
            {
                Close();
            }
        }

        public void Move(int delta)
        {
            if (Busy || Results.Count == 0)
            {
                return;
            }

            Selected = (Selected + delta % Results.Count + Results.Count) % Results.Count;
        }

        public void Enter()
        {
            if (Busy)
            {
                return;
            }

            if (Results.Count == 0)
            {
                if (!string.IsNullOrWhiteSpace(SearchText))
                {
                    _host.StartCoroutine(SearchRoutine(SearchText.Trim()));
                }

                return;
            }

            if (Selected >= 0 && Selected < Results.Count)
            {
                _host.StartCoroutine(DownloadRoutine(Results[Selected]));
            }
        }

        /// <summary>
        /// One text GET with at most one retry after a few seconds. The wait is a coroutine
        /// pause, so the menu keeps drawing and Cancel still works. The answer lands in the
        /// _reply fields because an iterator cannot return a value.
        /// </summary>
        private IEnumerator GetText(string url, string service)
        {
            _replyBody = string.Empty;
            _replyStatus = 0;
            _replyOk = false;
            _replyError = string.Empty;

            for (var attempt = 0; attempt < SongFinderRetry.MaxAttempts; attempt++)
            {
                if (_cancelRequested)
                {
                    yield break;
                }

                CleanupRequest();
                _activeRequest = UnityWebRequest.Get(url);
                yield return _activeRequest.SendWebRequest();

                if (_cancelRequested)
                {
                    CleanupRequest();
                    yield break;
                }

                _replyStatus = (int)_activeRequest.responseCode;
                _replyError = _activeRequest.error ?? string.Empty;
                if (_activeRequest.result == UnityWebRequest.Result.Success)
                {
                    _replyBody = _activeRequest.downloadHandler != null
                        ? _activeRequest.downloadHandler.text
                        : string.Empty;
                    _replyOk = true;
                    CleanupRequest();
                    yield break;
                }

                CleanupRequest();
                if (!SongFinderRetry.ShouldRetry(attempt, _replyStatus, _replyError))
                {
                    yield break;
                }

                Status = SongFinderRetry.WaitLine(service, _replyStatus);
                yield return new WaitForSecondsRealtime((float)SongFinderRetry.BackoffSeconds);
            }
        }

        private IEnumerator SearchRoutine(string query)
        {
            List<IaDoc> cached;
            if (_cache.TryGetValue(query, out cached))
            {
                Results.Clear();
                Results.AddRange(cached);
                Selected = 0;
                Status = Results.Count > 0
                    ? Results.Count + " result(s). Enter downloads. Backspace or Esc goes back."
                    : SongFinderText.EmptySearchLine;
                yield break;
            }

            Busy = true;
            _cancelRequested = false;
            Progress = 0f;
            Status = "Searching Internet Archive...";
            Results.Clear();

            var url = "https://archive.org/advancedsearch.php?q=collection%3Aaudio_music+AND+mediatype%3Aaudio+AND+" +
                      UnityWebRequest.EscapeURL(query) +
                      "&fl%5B%5D=identifier&fl%5B%5D=title&fl%5B%5D=creator&rows=20&page=1&output=json";

            yield return GetText(url, "Internet Archive");

            if (_cancelRequested)
            {
                CleanupRequest();
                Busy = false;
                Status = "Search cancelled.";
                yield break;
            }

            if (!_replyOk)
            {
                CleanupRequest();
                Busy = false;
                Status = SongFinderRetry.StatusLine("Internet Archive", _replyStatus, _replyError) + " Menu still usable.";
                yield break;
            }

            try
            {
                var docs = SongFinderJson.ParseSearch(_replyBody);
                for (var i = 0; i < docs.Count; i++)
                {
                    var doc = docs[i];
                    if (doc != null && !string.IsNullOrEmpty(doc.Identifier))
                    {
                        Results.Add(new IaDoc
                        {
                            identifier = doc.Identifier,
                            title = doc.Title,
                            creator = doc.Creator
                        });
                    }
                }
            }
            catch (Exception)
            {
                CleanupRequest();
                Busy = false;
                Status = "Could not read the search result. Menu still usable.";
                yield break;
            }

            if (!_cache.ContainsKey(query))
            {
                _cacheOrder.Enqueue(query);
            }

            _cache[query] = new List<IaDoc>(Results);
            while (_cacheOrder.Count > MaxCachedSearches)
            {
                _cache.Remove(_cacheOrder.Dequeue());
            }

            Selected = 0;
            Status = Results.Count > 0
                ? Results.Count + " result(s). Enter downloads. Backspace or Esc goes back."
                : SongFinderText.EmptySearchLine;
            CleanupRequest();
            Busy = false;
        }

        private IEnumerator DownloadRoutine(IaDoc doc)
        {
            if (doc == null || string.IsNullOrEmpty(doc.identifier))
            {
                Status = "That result has no identifier.";
                yield break;
            }

            if (_downloading)
            {
                yield break;
            }

            _downloading = true;
            Busy = true;
            _cancelRequested = false;
            Progress = 0f;
            Status = "Looking up lyrics...";

            var title = string.IsNullOrEmpty(doc.title) ? doc.identifier : doc.title;
            var artist = doc.creator ?? string.Empty;

            var lyricUrl = "https://lrclib.net/api/search?track_name=" + UnityWebRequest.EscapeURL(title) +
                           "&artist_name=" + UnityWebRequest.EscapeURL(artist);

            yield return GetText(lyricUrl, "lrclib.net");

            if (_cancelRequested)
            {
                CleanupRequest();
                FinishDownload("Download cancelled.");
                yield break;
            }

            if (!_replyOk)
            {
                CleanupRequest();
                FinishDownload(SongFinderRetry.StatusLine("lrclib.net", _replyStatus, _replyError));
                yield break;
            }

            var records = SongFinderJson.ParseLrclibSearch(_replyBody);
            var synced = SongFinderJson.ChooseSynced(records);
            if (synced == null || !synced.HasSynced)
            {
                CleanupRequest();
                FinishDownload(SongFinderText.NoSyncedLine);
                yield break;
            }

            var lrc = synced.SyncedLyrics;

            Status = "Loading track files...";
            var metaUrl = "https://archive.org/metadata/" + UnityWebRequest.EscapeURL(doc.identifier);

            yield return GetText(metaUrl, "Internet Archive");

            if (_cancelRequested)
            {
                CleanupRequest();
                FinishDownload("Download cancelled.");
                yield break;
            }

            if (!_replyOk)
            {
                CleanupRequest();
                FinishDownload(SongFinderRetry.StatusLine("Internet Archive", _replyStatus, _replyError));
                yield break;
            }

            var audioFiles = SongFinderJson.ParseAudioFiles(_replyBody);
            var audio = SongFinderJson.ChooseAudio(audioFiles);
            if (audio == null || string.IsNullOrEmpty(audio.Name))
            {
                CleanupRequest();
                FinishDownload(SongFinderText.NoAudioLine);
                yield break;
            }

            CleanupRequest();
            try
            {
                Directory.CreateDirectory(_folder);
            }
            catch (Exception exception)
            {
                FinishDownload("Could not make the song folder: " + exception.Message);
                yield break;
            }

            var safeName = audio.Name.Replace('\\', '_').Replace('/', '_');
            var audioPath = Path.Combine(_folder, safeName);
            var partPath = audioPath + ".part";
            var downloadUrl = "https://archive.org/download/" + doc.identifier + "/" +
                              UnityWebRequest.EscapeURL(audio.Name).Replace("%2F", "/");
            var expectedBytes = audio.Size;

            CleanupPartial(partPath);
            var downloadedOk = false;
            for (var attempt = 0; attempt < SongFinderRetry.MaxAttempts; attempt++)
            {
                if (_cancelRequested)
                {
                    break;
                }

                CleanupPartial(partPath);
                Status = "Downloading " + title + "...";
                Progress = 0f;
                _downloadStartRealtime = Time.realtimeSinceStartup;

                _activeRequest = new UnityWebRequest(downloadUrl, UnityWebRequest.kHttpVerbGET);
                _activeRequest.downloadHandler = new DownloadHandlerFile(partPath);
                var operation = _activeRequest.SendWebRequest();

                while (!operation.isDone)
                {
                    if (_cancelRequested)
                    {
                        _activeRequest.Abort();
                    }

                    Progress = _activeRequest.downloadProgress;
                    if (float.IsNaN(Progress) || Progress < 0f)
                    {
                        Progress = 0f;
                    }

                    var elapsed = Time.realtimeSinceStartup - _downloadStartRealtime;
                    var speedText = string.Empty;
                    if (elapsed > 0.001f)
                    {
                        var speed = _activeRequest.downloadedBytes / elapsed;
                        if (speed >= 1048576f)
                        {
                            speedText = " at " + (speed / 1048576f).ToString("0.0") + " MB/s";
                        }
                        else
                        {
                            speedText = " at " + (speed / 1024f).ToString("0.0") + " KB/s";
                        }
                    }

                    Status = "Downloading " + title + " (" + Mathf.RoundToInt(Progress * 100f) + "%)" + speedText + "...";
                    yield return null;
                }

                if (_cancelRequested)
                {
                    CleanupPartial(partPath);
                    CleanupRequest();
                    FinishDownload("Download cancelled.");
                    yield break;
                }

                var status = (int)_activeRequest.responseCode;
                var downloaded = (long)_activeRequest.downloadedBytes;
                var contentLength = HeaderLength(_activeRequest.GetResponseHeader("Content-Length"));
                var error = _activeRequest.error ?? string.Empty;
                var httpOk = _activeRequest.result == UnityWebRequest.Result.Success &&
                             (status == 0 || (status >= 200 && status < 300));
                CleanupRequest();

                if (httpOk)
                {
                    var saved = SongDownloadPolicy.Commit(partPath, audioPath, status, downloaded,
                        contentLength, expectedBytes, error);
                    if (saved.Ok)
                    {
                        downloadedOk = true;
                        break;
                    }

                    CleanupPartial(partPath);
                    FinishDownload(saved.Message);
                    yield break;
                }

                if (SongFinderRetry.ShouldRetry(attempt, status, error))
                {
                    CleanupPartial(partPath);
                    Status = SongFinderRetry.WaitLine("Internet Archive", status);
                    yield return new WaitForSecondsRealtime((float)SongFinderRetry.BackoffSeconds);
                    if (_cancelRequested)
                    {
                        break;
                    }

                    continue;
                }

                var failed = SongDownloadPolicy.Commit(partPath, audioPath, status, downloaded,
                    contentLength, expectedBytes, error);
                CleanupPartial(partPath);
                FinishDownload(failed.Message);
                yield break;
            }

            if (!downloadedOk)
            {
                CleanupPartial(partPath);
                FinishDownload("Download cancelled.");
                yield break;
            }

            Progress = 1f;
            Status = "Writing lyrics...";

            var lrcPath = Path.ChangeExtension(audioPath, ".lrc");
            string lrcError;
            if (!FileResilience.WriteAtomic(lrcPath, lrc, out lrcError))
            {
                CleanupPartial(audioPath);
                FinishDownload("Audio saved, but the LRC file could not be written: " + lrcError);
                yield break;
            }

            if (Music != null)
            {
                Music.AddDownloaded(audioPath, true);
            }

            FinishDownload("Downloaded: " + title);
        }

        private static long HeaderLength(string value)
        {
            long length;
            return long.TryParse((value ?? string.Empty).Trim(), NumberStyles.Integer,
                CultureInfo.InvariantCulture, out length)
                ? length
                : 0L;
        }

        private void CleanupRequest()
        {
            if (_activeRequest != null)
            {
                try
                {
                    _activeRequest.Dispose();
                }
                catch (Exception)
                {
                }

                _activeRequest = null;
            }
        }

        private void CleanupPartial(string path)
        {
            SongDownloadPolicy.Delete(path);
        }

        private void FinishDownload(string message)
        {
            Status = message;
            Progress = 0f;
            Busy = false;
            _downloading = false;
            _cancelRequested = false;
        }
    }
}
