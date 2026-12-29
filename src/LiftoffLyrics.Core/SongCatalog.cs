using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;

namespace LiftoffLyrics.Core
{
    /// <summary>One song file as the picker shows it: title, artist, length and full path.</summary>
    public sealed class SongInfo
    {
        public string Path = string.Empty;
        public string FileName = string.Empty;
        public string Title = string.Empty;
        public string Artist = string.Empty;
        public double LengthSeconds;

        public string LengthText
        {
            get { return SongDuration.Format(LengthSeconds); }
        }
    }

    /// <summary>Reads "Artist - Title" from a song file name, the same rule LocalMusic uses.</summary>
    public static class SongName
    {
        public const string UnknownArtist = "Unknown artist";

        /// <summary>
        /// 1.161.74: the raw title and artist of a song file name, the same rule the player
        /// uses (LocalPlayback.Snapshot), so the song list and the played song name one
        /// file the same way. A leading track number ("01 - ") is not part of the name,
        /// and a leading track number on the artist side is dropped too.
        /// </summary>
        public static void Split(string fileNameWithoutExtension, out string title, out string artist)
        {
            var name = (fileNameWithoutExtension ?? string.Empty).Trim();
            var prefix = 0;
            while (prefix < name.Length && (char.IsDigit(name[prefix]) || name[prefix] == '.' ||
                                           name[prefix] == ' '))
            {
                prefix++;
            }

            if (prefix > 0 && prefix + 1 < name.Length && name[prefix] == '-' && name[prefix + 1] == ' ')
            {
                name = name.Substring(prefix + 2).Trim();
            }

            artist = string.Empty;
            title = name;
            var split = name.IndexOf(" - ", StringComparison.Ordinal);
            if (split > 0)
            {
                artist = name.Substring(0, split).Trim();
                title = name.Substring(split + 3).Trim();
            }

            var digits = 0;
            while (digits < artist.Length && (char.IsDigit(artist[digits]) || artist[digits] == '.' ||
                                              artist[digits] == ' '))
            {
                digits++;
            }

            if (digits > 0 && digits < artist.Length && artist[digits - 1] == ' ')
            {
                artist = artist.Substring(digits).Trim();
            }
        }

        public static void Parse(string fileNameWithoutExtension, out string title, out string artist)
        {
            var name = (fileNameWithoutExtension ?? string.Empty).Trim();
            Split(name, out title, out artist);
            if (artist.Length == 0)
            {
                artist = UnknownArtist;
            }

            if (title.Length == 0)
            {
                title = name;
            }
        }

        /// <summary>
        /// 1.161.74: the song key the played song uses for this row, so the song list and
        /// the saved data key one file the same way. The Unknown artist display name is
        /// an empty artist for the key, as the player reports it.
        /// </summary>
        public static string SongKey(SongInfo song)
        {
            if (song == null)
            {
                return string.Empty;
            }

            var artist = string.Equals(song.Artist, UnknownArtist, StringComparison.Ordinal)
                ? string.Empty
                : song.Artist;
            return TitleClean.Key(artist, song.Title);
        }
    }

    /// <summary>The length shown in the song picker: minutes and seconds, or --:-- when unknown.</summary>
    public static class SongDuration
    {
        public static string Format(double seconds)
        {
            if (double.IsNaN(seconds) || double.IsInfinity(seconds) || seconds <= 0.05)
            {
                return "--:--";
            }

            // 1.161.74: round a half second up, not to the even second (2.5 s was "0:02").
            var total = (long)Math.Round(seconds, MidpointRounding.AwayFromZero);
            var hours = total / 3600;
            var minutes = (total % 3600) / 60;
            var secs = total % 60;
            if (hours > 0)
            {
                return hours + ":" + minutes.ToString("00") + ":" + secs.ToString("00");
            }

            return minutes + ":" + secs.ToString("00");
        }

        /// <summary>
        /// Read the length from the file header. WAV is exact; OGG uses the last page granule
        /// and MP3 uses the first frame or Xing header. It never throws and returns 0 when the
        /// file cannot be read. This does file work, so call it off the draw thread.
        /// </summary>
        public static double ParseFile(string path)
        {
            try
            {
                if (string.IsNullOrEmpty(path) || !File.Exists(path))
                {
                    return 0.0;
                }

                var extension = Path.GetExtension(path).ToLowerInvariant();
                if (extension == ".wav")
                {
                    return WavSeconds(path);
                }

                if (extension == ".ogg")
                {
                    return OggSeconds(path);
                }

                if (extension == ".mp3")
                {
                    return Mp3Seconds(path);
                }
            }
            catch (Exception)
            {
                // A damaged or locked file only shows --:--; it never stops the scan.
            }

            return 0.0;
        }

        private static string Tag(BinaryReader reader)
        {
            var bytes = reader.ReadBytes(4);
            return bytes.Length == 4 ? Encoding.ASCII.GetString(bytes) : string.Empty;
        }

        private static double WavSeconds(string path)
        {
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            using (var reader = new BinaryReader(stream))
            {
                if (stream.Length < 44 || Tag(reader) != "RIFF")
                {
                    return 0.0;
                }

                stream.Position = 8;
                if (Tag(reader) != "WAVE")
                {
                    return 0.0;
                }

                long byteRate = 0;
                long dataBytes = 0;
                while (stream.Position + 8 <= stream.Length)
                {
                    var id = Tag(reader);
                    var size = reader.ReadUInt32();
                    var body = stream.Position;
                    if (id == "fmt ")
                    {
                        if (size < 16)
                        {
                            return 0.0;
                        }

                        reader.ReadUInt16(); // format
                        reader.ReadUInt16(); // channels
                        reader.ReadUInt32(); // sample rate
                        byteRate = reader.ReadUInt32();
                    }
                    else if (id == "data")
                    {
                        dataBytes = size;
                        if (dataBytes == 0 || dataBytes == 0xFFFFFFFFL || body + dataBytes > stream.Length)
                        {
                            dataBytes = stream.Length - body;
                        }

                        break;
                    }

                    var next = body + size + (size & 1u);
                    if (next <= body || next > stream.Length)
                    {
                        break;
                    }

                    stream.Position = next;
                }

                if (byteRate <= 0 || dataBytes <= 0)
                {
                    return 0.0;
                }

                return (double)dataBytes / byteRate;
            }
        }

        private static double OggSeconds(string path)
        {
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                if (stream.Length < 64)
                {
                    return 0.0;
                }

                var headLength = (int)Math.Min(stream.Length, 65536L);
                var head = new byte[headLength];
                stream.Position = 0;
                var read = stream.Read(head, 0, headLength);
                var sampleRate = 0;
                for (var i = 0; i + 16 <= read; i++)
                {
                    if (head[i] == 1 && head[i + 1] == 'v' && head[i + 2] == 'o' && head[i + 3] == 'r' &&
                        head[i + 4] == 'b' && head[i + 5] == 'i' && head[i + 6] == 's')
                    {
                        // The sample rate starts at byte 12 after 0x01 "vorbis": 1 + 6 + version 4 + channels 1.
                        sampleRate = (head[i + 12] & 0xFF) | ((head[i + 13] & 0xFF) << 8) |
                                     ((head[i + 14] & 0xFF) << 16) | ((head[i + 15] & 0xFF) << 24);
                        break;
                    }
                }

                if (sampleRate <= 0)
                {
                    return 0.0;
                }

                var tailLength = (int)Math.Min(stream.Length, 65536L);
                var tail = new byte[tailLength];
                stream.Position = stream.Length - tailLength;
                var got = stream.Read(tail, 0, tailLength);
                long granule = 0;
                for (var i = got - 27; i >= 0; i--)
                {
                    if (tail[i] == 'O' && tail[i + 1] == 'g' && tail[i + 2] == 'g' && tail[i + 3] == 'S')
                    {
                        granule = (long)((ulong)tail[i + 6] | ((ulong)tail[i + 7] << 8) |
                                         ((ulong)tail[i + 8] << 16) | ((ulong)tail[i + 9] << 24) |
                                         ((ulong)tail[i + 10] << 32) | ((ulong)tail[i + 11] << 40) |
                                         ((ulong)tail[i + 12] << 48) | ((ulong)tail[i + 13] << 56));
                        break;
                    }
                }

                if (granule <= 0)
                {
                    return 0.0;
                }

                return (double)granule / sampleRate;
            }
        }

        private static readonly int[] Mpeg1Layer3Bitrates =
        {
            0, 32, 40, 48, 56, 64, 80, 96, 112, 128, 160, 192, 224, 256, 320, 0
        };

        private static readonly int[] Mpeg1Rates = { 44100, 48000, 32000, 0 };
        private static readonly int[] Mpeg2Rates = { 22050, 24000, 16000, 0 };

        private static double Mp3Seconds(string path)
        {
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                var length = stream.Length;
                var headerLength = (int)Math.Min(length, 131072L);
                var header = new byte[headerLength];
                var read = stream.Read(header, 0, headerLength);
                var start = 0;
                if (read > 10 && header[0] == 'I' && header[1] == 'D' && header[2] == '3')
                {
                    start = 10 + ((header[6] & 0x7F) << 21) + ((header[7] & 0x7F) << 14) +
                            ((header[8] & 0x7F) << 7) + (header[9] & 0x7F);
                }

                for (var i = Math.Max(0, start); i + 4 <= read; i++)
                {
                    if (header[i] != 0xFF || (header[i + 1] & 0xE0) != 0xE0)
                    {
                        continue;
                    }

                    var version = (header[i + 1] >> 3) & 3;
                    var layer = (header[i + 1] >> 1) & 3;
                    var bitrateIndex = (header[i + 2] >> 4) & 0xF;
                    var rateIndex = (header[i + 2] >> 2) & 3;
                    var mono = ((header[i + 3] >> 6) & 3) == 3;
                    if (version != 3 || layer != 1 || bitrateIndex <= 0 || bitrateIndex >= 15 || rateIndex == 3)
                    {
                        continue;
                    }

                    var bitrate = Mpeg1Layer3Bitrates[bitrateIndex] * 1000;
                    var rate = Mpeg1Rates[rateIndex];
                    var side = mono ? 17 : 32;
                    var xing = i + 4 + side;
                    if (xing + 12 <= read &&
                        ((header[xing] == 'X' && header[xing + 1] == 'i' && header[xing + 2] == 'n' && header[xing + 3] == 'g') ||
                         (header[xing] == 'I' && header[xing + 1] == 'n' && header[xing + 2] == 'f' && header[xing + 3] == 'o')))
                    {
                        var flags = (header[xing + 4] << 24) | (header[xing + 5] << 16) |
                                    (header[xing + 6] << 8) | header[xing + 7];
                        if ((flags & 1) != 0)
                        {
                            var frames = (long)((header[xing + 8] << 24) | (header[xing + 9] << 16) |
                                                (header[xing + 10] << 8) | header[xing + 11]);
                            if (frames > 0)
                            {
                                return frames * 1152.0 / rate;
                            }
                        }
                    }

                    if (bitrate > 0 && rate > 0 && length > i)
                    {
                        return (length - i) * 8.0 / bitrate;
                    }
                }
            }

            return 0.0;
        }
    }

    /// <summary>
    /// Reads the Music folder into SongInfo rows. It does file work: call it from the
    /// background loader, never from a menu draw.
    /// </summary>
    public static class SongCatalog
    {
        public static List<SongInfo> ScanFolder(string folder)
        {
            var songs = new List<SongInfo>();
            if (string.IsNullOrEmpty(folder))
            {
                return songs;
            }

            try
            {
                if (!Directory.Exists(folder))
                {
                    return songs;
                }

                var found = LocalPlaylists.CollectFiles(folder, null);
                for (var i = 0; i < found.Count; i++)
                {
                    var path = found[i];
                    if (!LocalPlaylists.IsAudio(path))
                    {
                        continue;
                    }

                    string title;
                    string artist;
                    SongName.Parse(LocalPlaylists.NameOf(path), out title, out artist);
                    songs.Add(new SongInfo
                    {
                        Path = path,
                        FileName = Path.GetFileName(path),
                        Title = title,
                        Artist = artist,
                        LengthSeconds = SongDuration.ParseFile(path)
                    });
                }
            }
            catch (Exception)
            {
                // A missing or locked folder gives an empty list; the picker says so.
            }

            return songs;
        }
    }

    /// <summary>
    /// Scans the song folder on a worker thread and hands the finished list to the next
    /// Update. The caller never waits, so opening the picker or drawing it costs no file work.
    /// </summary>
    public sealed class SongCatalogLoader
    {
        private readonly object _gate = new object();
        private Thread _thread;
        private List<SongInfo> _songs = new List<SongInfo>();
        private bool _loading;
        private bool _ready;
        private string _error = string.Empty;
        private int _generation;

        /// <summary>True while the worker is reading the folder.</summary>
        public bool IsLoading
        {
            get { lock (_gate) { return _loading; } }
        }

        /// <summary>True after one scan has finished, with or without songs.</summary>
        public bool IsReady
        {
            get { lock (_gate) { return _ready; } }
        }

        /// <summary>Why the last scan failed, or empty.</summary>
        public string Error
        {
            get { lock (_gate) { return _error; } }
        }

        /// <summary>The last finished list. It is never changed in place.</summary>
        public List<SongInfo> Songs
        {
            get { lock (_gate) { return _songs; } }
        }

        /// <summary>Start reading a folder in the background. Old work is dropped.</summary>
        public void Begin(string folder)
        {
            var path = folder ?? string.Empty;
            Begin(delegate { return SongCatalog.ScanFolder(path); });
        }

        /// <summary>Start any scan in the background. Used by tests to hold the worker.</summary>
        public void Begin(Func<List<SongInfo>> scan)
        {
            if (scan == null)
            {
                return;
            }

            int generation;
            lock (_gate)
            {
                _generation++;
                generation = _generation;
                _loading = true;
                _ready = false;
                _error = string.Empty;
            }

            var thread = new Thread(delegate()
            {
                var result = new List<SongInfo>();
                var error = string.Empty;
                try
                {
                    var scanned = scan();
                    if (scanned != null)
                    {
                        result = scanned;
                    }
                }
                catch (Exception exception)
                {
                    error = exception.Message ?? "the song folder could not be read";
                }

                lock (_gate)
                {
                    if (generation != _generation)
                    {
                        return;
                    }

                    _songs = result;
                    _error = error;
                    _loading = false;
                    _ready = true;
                }
            });
            thread.IsBackground = true;
            thread.Name = "LiftoffLyrics.SongScan";
            lock (_gate)
            {
                _thread = thread;
            }

            thread.Start();
        }

        /// <summary>Wait for the current scan. Only for offline tests; the game never waits.</summary>
        public bool WaitForTests(int milliseconds)
        {
            Thread thread;
            lock (_gate)
            {
                thread = _thread;
            }

            return thread == null || thread.Join(milliseconds);
        }

        /// <summary>Stop the picker scan thread and wait briefly for it to leave.</summary>
        public void Dispose()
        {
            Thread thread;
            lock (_gate)
            {
                _generation++;
                _loading = false;
                thread = _thread;
                _thread = null;
            }

            if (thread != null && thread != Thread.CurrentThread)
            {
                try
                {
                    thread.Join(1000);
                }
                catch (Exception)
                {
                    // A background scan thread dies with the process.
                }
            }
        }

        /// <summary>True while the worker thread is still alive (used by the shutdown checks).</summary>
        public bool WorkerAlive
        {
            get
            {
                Thread thread;
                lock (_gate)
                {
                    thread = _thread;
                }

                return thread != null && thread.IsAlive;
            }
        }
    }
}
