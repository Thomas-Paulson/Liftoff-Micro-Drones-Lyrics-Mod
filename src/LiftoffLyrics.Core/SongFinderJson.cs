using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace LiftoffLyrics.Core
{
    /// <summary>One Internet Archive search result.</summary>
    public sealed class SongFinderDoc
    {
        public string Identifier = string.Empty;
        public string Title = string.Empty;
        public string Creator = string.Empty;
    }

    /// <summary>One file in an Internet Archive item.</summary>
    public sealed class SongFinderAudio
    {
        public string Name = string.Empty;
        public string Format = string.Empty;
        public long Size;
    }

    /// <summary>One LRCLIB search result.</summary>
    public sealed class SongFinderLyricRecord
    {
        public int Id;
        public string Title = string.Empty;
        public string Artist = string.Empty;
        public string SyncedLyrics = string.Empty;
        public string PlainLyrics = string.Empty;

        public bool HasSynced
        {
            get { return !string.IsNullOrWhiteSpace(SyncedLyrics); }
        }
    }

    /// <summary>
    /// Pure JSON readers for Song Finder. Every reader returns an empty result for a broken
    /// page or a 404 body and never throws, so the menu can show a plain status line.
    /// </summary>
    public static class SongFinderJson
    {
        public static List<SongFinderDoc> ParseSearch(string json)
        {
            var docs = new List<SongFinderDoc>();
            object root;
            if (!TryParse(json, out root))
            {
                return docs;
            }

            var rootObj = root as Dictionary<string, object>;
            if (rootObj == null)
            {
                return docs;
            }

            object responseObj;
            if (!rootObj.TryGetValue("response", out responseObj))
            {
                return docs;
            }

            var response = responseObj as Dictionary<string, object>;
            if (response == null)
            {
                return docs;
            }

            object docsObj;
            if (!response.TryGetValue("docs", out docsObj))
            {
                return docs;
            }

            var items = docsObj as List<object>;
            if (items == null)
            {
                return docs;
            }

            for (var i = 0; i < items.Count; i++)
            {
                var item = items[i] as Dictionary<string, object>;
                if (item == null)
                {
                    continue;
                }

                var identifier = GetString(item, "identifier").Trim();
                if (identifier.Length == 0)
                {
                    continue;
                }

                docs.Add(new SongFinderDoc
                {
                    Identifier = identifier,
                    Title = GetString(item, "title"),
                    Creator = ReadCreator(item)
                });
            }

            return docs;
        }

        private static string ReadCreator(Dictionary<string, object> item)
        {
            object value;
            if (!item.TryGetValue("creator", out value) || value == null)
            {
                return string.Empty;
            }

            var single = value as string;
            if (single != null)
            {
                return single.Trim();
            }

            var list = value as List<object>;
            if (list != null)
            {
                var parts = new List<string>();
                for (var i = 0; i < list.Count; i++)
                {
                    var part = list[i] as string;
                    if (part != null && !string.IsNullOrWhiteSpace(part))
                    {
                        parts.Add(part.Trim());
                    }
                }

                return string.Join(", ", parts.ToArray());
            }

            return Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty;
        }

        public static List<SongFinderAudio> ParseAudioFiles(string json)
        {
            var files = new List<SongFinderAudio>();
            object root;
            if (!TryParse(json, out root))
            {
                return files;
            }

            var rootObj = root as Dictionary<string, object>;
            if (rootObj == null)
            {
                return files;
            }

            object filesObj;
            if (!rootObj.TryGetValue("files", out filesObj))
            {
                return files;
            }

            var items = filesObj as List<object>;
            if (items == null)
            {
                return files;
            }

            for (var i = 0; i < items.Count; i++)
            {
                var item = items[i] as Dictionary<string, object>;
                if (item == null)
                {
                    continue;
                }

                var name = GetString(item, "name").Trim();
                if (name.Length == 0)
                {
                    continue;
                }

                files.Add(new SongFinderAudio
                {
                    Name = name,
                    Format = GetString(item, "format"),
                    Size = GetLong(item, "size")
                });
            }

            return files;
        }

        /// <summary>
        /// Choose the audio file to download. A thumbnail or a text file is skipped. MP3 wins
        /// over OGG, and OGG wins over FLAC, so a playable copy is picked when an item has
        /// several formats.
        /// </summary>
        public static SongFinderAudio ChooseAudio(string json)
        {
            return ChooseAudio(ParseAudioFiles(json));
        }

        public static SongFinderAudio ChooseAudio(IList<SongFinderAudio> files)
        {
            if (files == null || files.Count == 0)
            {
                return null;
            }

            string[] extensions = { ".mp3", ".ogg", ".flac" };
            for (var e = 0; e < extensions.Length; e++)
            {
                for (var i = 0; i < files.Count; i++)
                {
                    var file = files[i];
                    if (file == null || string.IsNullOrEmpty(file.Name))
                    {
                        continue;
                    }

                    var name = file.Name.ToLowerInvariant();
                    var format = (file.Format ?? string.Empty).ToLowerInvariant();
                    if (name.IndexOf("thumb", StringComparison.Ordinal) >= 0 ||
                        format.IndexOf("thumb", StringComparison.Ordinal) >= 0 ||
                        format.IndexOf("item tile", StringComparison.Ordinal) >= 0)
                    {
                        continue;
                    }

                    if (name.EndsWith(extensions[e], StringComparison.Ordinal))
                    {
                        return file;
                    }
                }
            }

            return null;
        }

        public static List<SongFinderLyricRecord> ParseLrclibSearch(string json)
        {
            var records = new List<SongFinderLyricRecord>();
            object root;
            if (!TryParse(json, out root))
            {
                return records;
            }

            var rootObj = root as Dictionary<string, object>;
            if (rootObj != null)
            {
                var single = ReadLyricRecord(rootObj);
                if (single != null)
                {
                    records.Add(single);
                }

                return records;
            }

            var items = root as List<object>;
            if (items == null)
            {
                return records;
            }

            for (var i = 0; i < items.Count; i++)
            {
                var item = items[i] as Dictionary<string, object>;
                if (item == null)
                {
                    continue;
                }

                var record = ReadLyricRecord(item);
                if (record != null)
                {
                    records.Add(record);
                }
            }

            return records;
        }

        private static SongFinderLyricRecord ReadLyricRecord(Dictionary<string, object> item)
        {
            return new SongFinderLyricRecord
            {
                Id = GetInt(item, "id"),
                Title = GetString(item, "trackName"),
                Artist = GetString(item, "artistName"),
                SyncedLyrics = GetString(item, "syncedLyrics"),
                PlainLyrics = GetString(item, "plainLyrics")
            };
        }

        /// <summary>The first record with synced words, or null when only plain words exist.</summary>
        public static SongFinderLyricRecord ChooseSynced(IList<SongFinderLyricRecord> records)
        {
            if (records == null)
            {
                return null;
            }

            for (var i = 0; i < records.Count; i++)
            {
                if (records[i] != null && records[i].HasSynced)
                {
                    return records[i];
                }
            }

            return null;
        }

        private static string GetString(Dictionary<string, object> item, string key)
        {
            object value;
            if (!item.TryGetValue(key, out value) || value == null)
            {
                return string.Empty;
            }

            var text = value as string;
            if (text != null)
            {
                return text;
            }

            return Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty;
        }

        private static long GetLong(Dictionary<string, object> item, string key)
        {
            object value;
            if (!item.TryGetValue(key, out value) || value == null)
            {
                return 0L;
            }

            var text = value as string;
            if (text != null)
            {
                long parsed;
                return long.TryParse(text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed)
                    ? parsed
                    : 0L;
            }

            if (value is double)
            {
                return (long)Math.Round((double)value);
            }

            return 0L;
        }

        private static int GetInt(Dictionary<string, object> item, string key)
        {
            return (int)GetLong(item, key);
        }

        public static bool TryParse(string json, out object value)
        {
            value = null;
            if (string.IsNullOrWhiteSpace(json))
            {
                return false;
            }

            try
            {
                var reader = new JsonReader(json);
                if (!reader.ReadValue(out value))
                {
                    return false;
                }

                reader.SkipSpace();
                return reader.AtEnd;
            }
            catch (Exception)
            {
                value = null;
                return false;
            }
        }

        /// <summary>A small JSON reader for objects, arrays, strings, numbers and literals.</summary>
        private sealed class JsonReader
        {
            private readonly string _text;
            private int _index;

            public JsonReader(string text)
            {
                _text = text;
            }

            public bool AtEnd
            {
                get { return _index >= _text.Length; }
            }

            public void SkipSpace()
            {
                while (_index < _text.Length && char.IsWhiteSpace(_text[_index]))
                {
                    _index++;
                }
            }

            public bool ReadValue(out object value)
            {
                value = null;
                SkipSpace();
                if (_index >= _text.Length)
                {
                    return false;
                }

                var ch = _text[_index];
                if (ch == '{')
                {
                    return ReadObject(out value);
                }

                if (ch == '[')
                {
                    return ReadArray(out value);
                }

                if (ch == '"')
                {
                    string text;
                    if (!ReadString(out text))
                    {
                        return false;
                    }

                    value = text;
                    return true;
                }

                if (ch == 't')
                {
                    if (Match("true"))
                    {
                        value = true;
                        return true;
                    }

                    return false;
                }

                if (ch == 'f')
                {
                    if (Match("false"))
                    {
                        value = false;
                        return true;
                    }

                    return false;
                }

                if (ch == 'n')
                {
                    return Match("null");
                }

                if (ch == '-' || (ch >= '0' && ch <= '9'))
                {
                    return ReadNumber(out value);
                }

                return false;
            }

            private bool Match(string word)
            {
                if (_index + word.Length > _text.Length ||
                    string.CompareOrdinal(_text, _index, word, 0, word.Length) != 0)
                {
                    return false;
                }

                _index += word.Length;
                return true;
            }

            private bool ReadObject(out object value)
            {
                value = null;
                var map = new Dictionary<string, object>(StringComparer.Ordinal);
                _index++;
                SkipSpace();
                if (_index < _text.Length && _text[_index] == '}')
                {
                    _index++;
                    value = map;
                    return true;
                }

                while (_index < _text.Length)
                {
                    SkipSpace();
                    string key;
                    if (!ReadString(out key))
                    {
                        return false;
                    }

                    SkipSpace();
                    if (_index >= _text.Length || _text[_index] != ':')
                    {
                        return false;
                    }

                    _index++;
                    object item;
                    if (!ReadValue(out item))
                    {
                        return false;
                    }

                    map[key] = item;
                    SkipSpace();
                    if (_index >= _text.Length)
                    {
                        return false;
                    }

                    if (_text[_index] == ',')
                    {
                        _index++;
                        continue;
                    }

                    if (_text[_index] == '}')
                    {
                        _index++;
                        value = map;
                        return true;
                    }

                    return false;
                }

                return false;
            }

            private bool ReadArray(out object value)
            {
                value = null;
                var list = new List<object>();
                _index++;
                SkipSpace();
                if (_index < _text.Length && _text[_index] == ']')
                {
                    _index++;
                    value = list;
                    return true;
                }

                while (_index < _text.Length)
                {
                    object item;
                    if (!ReadValue(out item))
                    {
                        return false;
                    }

                    list.Add(item);
                    SkipSpace();
                    if (_index >= _text.Length)
                    {
                        return false;
                    }

                    if (_text[_index] == ',')
                    {
                        _index++;
                        continue;
                    }

                    if (_text[_index] == ']')
                    {
                        _index++;
                        value = list;
                        return true;
                    }

                    return false;
                }

                return false;
            }

            private bool ReadString(out string value)
            {
                value = null;
                if (_index >= _text.Length || _text[_index] != '"')
                {
                    return false;
                }

                _index++;
                var sb = new StringBuilder(32);
                while (_index < _text.Length)
                {
                    var ch = _text[_index++];
                    if (ch == '"')
                    {
                        value = sb.ToString();
                        return true;
                    }

                    if (ch != '\\')
                    {
                        sb.Append(ch);
                        continue;
                    }

                    if (_index >= _text.Length)
                    {
                        return false;
                    }

                    var escape = _text[_index++];
                    switch (escape)
                    {
                        case '"':
                            sb.Append('"');
                            break;
                        case '\\':
                            sb.Append('\\');
                            break;
                        case '/':
                            sb.Append('/');
                            break;
                        case 'b':
                            sb.Append('\b');
                            break;
                        case 'f':
                            sb.Append('\f');
                            break;
                        case 'n':
                            sb.Append('\n');
                            break;
                        case 'r':
                            sb.Append('\r');
                            break;
                        case 't':
                            sb.Append('\t');
                            break;
                        case 'u':
                            if (_index + 4 > _text.Length)
                            {
                                return false;
                            }

                            int code;
                            if (!int.TryParse(_text.Substring(_index, 4), NumberStyles.HexNumber,
                                    CultureInfo.InvariantCulture, out code))
                            {
                                return false;
                            }

                            sb.Append((char)code);
                            _index += 4;
                            break;
                        default:
                            return false;
                    }
                }

                return false;
            }

            private bool ReadNumber(out object value)
            {
                value = null;
                var start = _index;
                if (_text[_index] == '-')
                {
                    _index++;
                }

                while (_index < _text.Length)
                {
                    var ch = _text[_index];
                    if ((ch >= '0' && ch <= '9') || ch == '.' || ch == 'e' || ch == 'E' || ch == '+' || ch == '-')
                    {
                        if ((ch == '+' || ch == '-') && _index > start &&
                            _text[_index - 1] != 'e' && _text[_index - 1] != 'E')
                        {
                            break;
                        }

                        _index++;
                        continue;
                    }

                    break;
                }

                double number;
                if (!double.TryParse(_text.Substring(start, _index - start), NumberStyles.Float,
                        CultureInfo.InvariantCulture, out number))
                {
                    return false;
                }

                value = number;
                return true;
            }
        }
    }

    /// <summary>Plain status lines and the small retry rule for Song Finder.</summary>
    public static class SongFinderText
    {
        public const string EmptySearchLine = "No results. Try another search.";
        public const string NoSyncedLine = "No synced lyrics found; this track was skipped.";
        public const string NoAudioLine = "No audio file found for this track.";
        public const string EmptyFileLine = "Download failed: the file was empty.";
        public const string IncompleteFileLine = "Download failed: the file was incomplete.";
    }

    /// <summary>
    /// One retry only, after a few seconds. A busy server or a server error may retry once;
    /// a 404, a bad request or a second failure stops at once.
    /// </summary>
    public static class SongFinderRetry
    {
        public const int MaxAttempts = 2;
        public const double BackoffSeconds = 3.0;

        public static bool ShouldRetry(int attempt, int statusCode, string error)
        {
            if (attempt < 0 || attempt + 1 >= MaxAttempts)
            {
                return false;
            }

            if (statusCode == 429 || statusCode >= 500)
            {
                return true;
            }

            return statusCode <= 0 && !string.IsNullOrEmpty(error);
        }

        public static string WaitLine(string service, int statusCode)
        {
            var name = string.IsNullOrEmpty(service) ? "The server" : service;
            var delay = BackoffSeconds.ToString("0.#", CultureInfo.InvariantCulture);
            if (statusCode == 429)
            {
                return name + " is busy (429). Waiting " + delay + " s, then one retry...";
            }

            if (statusCode >= 500)
            {
                return name + " had a server error (" + statusCode + "). Waiting " + delay + " s, then one retry...";
            }

            return name + " did not answer. Waiting " + delay + " s, then one retry...";
        }

        public static string StatusLine(string service, int statusCode, string error)
        {
            var name = string.IsNullOrEmpty(service) ? "The server" : service;
            if (statusCode == 404)
            {
                return name + " has no result for that request (404).";
            }

            if (statusCode == 429)
            {
                return name + " is busy (429). Try again in a few seconds.";
            }

            if (statusCode >= 500)
            {
                return name + " has a server error (" + statusCode + "). Try again later.";
            }

            if (statusCode >= 400)
            {
                return name + " answered " + statusCode + ".";
            }

            if (statusCode <= 0)
            {
                return name + " could not be reached" +
                       (string.IsNullOrEmpty(error) ? "." : ": " + error + ".");
            }

            return name + " answered " + statusCode + ".";
        }
    }

    /// <summary>The answer from one download check.</summary>
    public sealed class SongDownloadResult
    {
        public bool Ok;
        public string Message = string.Empty;
    }

    /// <summary>
    /// Checks a finished download before it is kept. A zero-byte file, a truncated file or
    /// a server error deletes the partial file and returns one plain line.
    /// </summary>
    public static class SongDownloadPolicy
    {
        public static SongDownloadResult Check(int statusCode, long downloadedBytes, long contentLength,
            long expectedBytes, string error)
        {
            var result = new SongDownloadResult();
            if (statusCode == 429)
            {
                result.Message = "Internet Archive is busy (429). Try again in a few seconds.";
                return result;
            }

            if (statusCode >= 500)
            {
                result.Message = "Download failed: the server answered " + statusCode + ".";
                return result;
            }

            if (statusCode >= 400)
            {
                result.Message = "Download failed: the server answered " + statusCode + ".";
                return result;
            }

            if (statusCode <= 0 && !string.IsNullOrEmpty(error))
            {
                var text = error.Trim();
                while (text.EndsWith(".", StringComparison.Ordinal))
                {
                    text = text.Substring(0, text.Length - 1);
                }

                result.Message = "Download failed: " + text + ".";
                return result;
            }

            if (downloadedBytes <= 0)
            {
                result.Message = SongFinderText.EmptyFileLine;
                return result;
            }

            if ((contentLength > 0 && downloadedBytes < contentLength) ||
                (expectedBytes > 0 && downloadedBytes < expectedBytes))
            {
                result.Message = SongFinderText.IncompleteFileLine;
                return result;
            }

            result.Ok = true;
            return result;
        }

        /// <summary>
        /// Check the temporary file, delete it on every failure, and move it to
        /// <paramref name="finalPath"/> only when the check passes.
        /// </summary>
        public static SongDownloadResult Commit(string partPath, string finalPath, int statusCode,
            long downloadedBytes, long contentLength, long expectedBytes, string error)
        {
            long actualBytes = 0L;
            try
            {
                if (!string.IsNullOrEmpty(partPath) && File.Exists(partPath))
                {
                    actualBytes = new FileInfo(partPath).Length;
                }
            }
            catch (Exception)
            {
                actualBytes = 0L;
            }

            var bytes = downloadedBytes > actualBytes ? downloadedBytes : actualBytes;
            var result = Check(statusCode, bytes, contentLength, expectedBytes, error);
            if (!result.Ok)
            {
                Delete(partPath);
                return result;
            }

            try
            {
                var folder = Path.GetDirectoryName(finalPath);
                if (!string.IsNullOrEmpty(folder))
                {
                    Directory.CreateDirectory(folder);
                }

                if (File.Exists(finalPath))
                {
                    File.Delete(finalPath);
                }

                File.Move(partPath, finalPath);
            }
            catch (Exception exception)
            {
                Delete(partPath);
                result.Ok = false;
                result.Message = "Download failed: the file could not be saved: " + exception.Message;
            }

            return result;
        }

        public static void Delete(string path)
        {
            try
            {
                if (!string.IsNullOrEmpty(path) && File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch (Exception)
            {
                // A missing or locked partial file must not stop cleanup or the menu.
            }
        }
    }
}
