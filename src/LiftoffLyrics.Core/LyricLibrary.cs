using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace LiftoffLyrics.Core
{
    /// <summary>Finds a lyric file for the song that is playing.</summary>
    public static class NameMatch
    {
        /// <summary>One file's match result: rank 0 = none, 1 = contained title, 2 = exact title, 3 = exact artist and title.</summary>
        public struct Detail
        {
            public int Rank;
            public int Score;
            public string Kind;

            public bool Found
            {
                get { return Rank > 0; }
            }
        }

        public const int RankNone = 0;
        public const int RankContained = 1;
        public const int RankTitleExact = 2;
        public const int RankArtistTitleExact = 3;

        private static readonly HashSet<string> AllowedExtra = new HashSet<string>(StringComparer.Ordinal)
        {
            "official", "video", "audio", "lyric", "lyrics", "music", "hd", "hq", "uhd", "4k", "8k",
            "1080p", "720p", "mv", "visualizer", "visualiser", "remaster", "remastered", "explicit",
            "clean", "version", "extended", "radio", "edit", "clip", "premiere", "premiered", "only",
            "free", "download", "quality", "high", "full", "song", "new", "feat", "ft", "featuring",
            "prod", "produced", "by", "topic", "vevo", "spotify", "youtube", "soundcloud", "deezer",
            "tidal", "live", "acoustic", "instrumental", "karaoke", "cover", "remix", "mix", "mono",
            "stereo", "deluxe", "bonus", "edition", "from", "movie", "ost", "soundtrack", "original",
            "tv", "size", "stream", "streaming", "channel", "the", "a", "an", "of", "x"
        };

        /// <summary>
        /// Lower case, no brackets, punctuation, apostrophes, accents or dashes, single spaces.
        /// "Don't Stop (Official Video)" and "dont stop" normalize to "dont stop".
        /// </summary>
        public static string Normalize(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            // 1.113.0: a broken Unicode surrogate from a bad song title must never throw.
            var safe = new StringBuilder(text.Length);
            for (var i = 0; i < text.Length; i++)
            {
                var c = text[i];
                if (char.IsHighSurrogate(c))
                {
                    if (i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
                    {
                        safe.Append(c);
                        safe.Append(text[++i]);
                    }
                    else
                    {
                        safe.Append(' ');
                    }
                }
                else if (char.IsLowSurrogate(c))
                {
                    safe.Append(' ');
                }
                else
                {
                    safe.Append(c);
                }
            }

            var decomposed = StripLeadingTrackNumber(safe.ToString()).Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder(decomposed.Length);
            var space = true;
            var depth = 0;
            for (var i = 0; i < decomposed.Length; i++)
            {
                var ch = decomposed[i];
                if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark)
                {
                    continue;
                }

                if (ch == '(' || ch == '[' || ch == '{' || ch == '\u3010' || ch == '\u300c')
                {
                    depth++;
                    continue;
                }

                if (ch == ')' || ch == ']' || ch == '}' || ch == '\u3011' || ch == '\u300d')
                {
                    if (depth > 0)
                    {
                        depth--;
                    }

                    continue;
                }

                if (depth > 0)
                {
                    continue;
                }

                if (ch == '\'' || ch == '\u2019' || ch == '\u2018' || ch == '`')
                {
                    // Apostrophes are ignored, not turned into a word break.
                    continue;
                }

                if (char.IsLetterOrDigit(ch))
                {
                    sb.Append(char.ToLowerInvariant(ch));
                    space = false;
                }
                else if (!space)
                {
                    sb.Append(' ');
                    space = true;
                }
            }

            return sb.ToString().Trim();
        }

        /// <summary>
        /// 1.156.45: "01. Song" and "01 - Song" are track-number prefixes, not the title.
        /// Only a short leading number with a dot, dash, colon, underscore or bracket is
        /// removed, so titles like "99 Problems" and years like "1999. Song" stay whole.
        /// </summary>
        private static string StripLeadingTrackNumber(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            var i = 0;
            while (i < text.Length && text[i] >= '0' && text[i] <= '9')
            {
                i++;
            }

            if (i == 0 || i > 3)
            {
                return text;
            }

            var j = i;
            while (j < text.Length && char.IsWhiteSpace(text[j]))
            {
                j++;
            }

            if (j >= text.Length)
            {
                return text;
            }

            var separator = text[j];
            if (separator != '.' && separator != '-' && separator != ')' && separator != ':' && separator != '_')
            {
                return text;
            }

            var k = j + 1;
            if (k < text.Length && separator != '.' && !char.IsWhiteSpace(text[k]))
            {
                return text;
            }

            if (k < text.Length && separator == '.' && text[k] >= '0' && text[k] <= '9')
            {
                return text;
            }

            while (k < text.Length && char.IsWhiteSpace(text[k]))
            {
                k++;
            }

            return k < text.Length ? text.Substring(k) : text;
        }

        /// <summary>
        /// 1.118.0: true when two song titles name the same song. Exact cleaned titles match;
        /// a contained title matches only when the extra words are labels or the artist, so
        /// "Hello" does not match "Hello Goodbye".
        /// </summary>
        public static bool TitleAgrees(string candidateTitle, string artist, string title)
        {
            // Clean both sides first: "(Remastered 2011)", "(Radio Edit)" and "(CD Pro
            // Version)" are edition labels, not part of the song name.
            var file = Normalize(TitleClean.Clean(candidateTitle));
            var track = Normalize(TitleClean.Clean(title));
            if (file.Length == 0 || track.Length == 0)
            {
                return false;
            }

            var a = Normalize(TitleClean.CleanArtist(artist));
            var trackTitle = StripArtist(track, a);
            var fileTitle = StripArtist(file, a);
            if (file == track || fileTitle == trackTitle)
            {
                return true;
            }

            if (fileTitle.Length >= 3 && trackTitle.Length > fileTitle.Length &&
                ContainsPhrase(trackTitle, fileTitle) && SafeExtra(trackTitle, fileTitle, a))
            {
                return true;
            }

            if (trackTitle.Length >= 3 && fileTitle.Length > trackTitle.Length &&
                ContainsPhrase(fileTitle, trackTitle) && SafeExtra(fileTitle, trackTitle, a))
            {
                return true;
            }

            return false;
        }

        /// <summary>
        /// Deliberate match order: exact artist and title, exact title, then a file title
        /// contained in the track title. A match on the artist alone is never a match.
        /// </summary>
        public static Detail Evaluate(string fileName, string artist, string title)
        {
            var none = new Detail();
            if (string.IsNullOrEmpty(fileName) || string.IsNullOrEmpty(title))
            {
                return none;
            }

            var file = Normalize(Path.GetFileNameWithoutExtension(fileName));
            var track = Normalize(title);
            if (file.Length == 0 || track.Length == 0)
            {
                return none;
            }

            var a = Normalize(TitleClean.CleanArtist(artist));
            var trackTitle = StripArtist(track, a);
            var fileTitle = StripArtist(file, a);

            if (a.Length > 0 &&
                (file == a + " " + trackTitle || file == trackTitle + " " + a))
            {
                return Make(RankArtistTitleExact, "exact artist and title", fileName);
            }

            if (file == track || file == trackTitle)
            {
                return Make(RankTitleExact, "exact title", fileName);
            }

            if (a.Length == 0 && trackTitle.Length >= 3 && file.EndsWith(" " + trackTitle, StringComparison.Ordinal))
            {
                // 1.156.45: a title at the end of a longer file name is a contained
                // match, so an exact "Song.lrc" wins over "Other Song.lrc" ties.
                return Make(RankContained, "title at end of file name", fileName);
            }

            // A title inside a longer track title is used only when the extra words are
            // labels or the artist. A different longer song title ("Hello Goodbye") is refused.
            if (fileTitle.Length >= 3 && trackTitle.Length > fileTitle.Length &&
                ContainsPhrase(trackTitle, fileTitle) && SafeExtra(trackTitle, fileTitle, a))
            {
                return Make(RankContained, "title contained in track title", fileName);
            }

            return none;
        }

        private static Detail Make(int rank, string kind, string fileName)
        {
            return new Detail
            {
                Rank = rank,
                Score = rank * 100 + ExtensionBonus(fileName),
                Kind = kind
            };
        }

        private static string StripArtist(string normalized, string artist)
        {
            if (artist.Length == 0)
            {
                return normalized;
            }

            if (normalized.StartsWith(artist + " ", StringComparison.Ordinal))
            {
                return normalized.Substring(artist.Length + 1).Trim();
            }

            if (normalized.EndsWith(" " + artist, StringComparison.Ordinal))
            {
                return normalized.Substring(0, normalized.Length - artist.Length - 1).Trim();
            }

            return normalized;
        }

        private static bool ContainsPhrase(string haystack, string phrase)
        {
            return (" " + haystack + " ").IndexOf(" " + phrase + " ", StringComparison.Ordinal) >= 0;
        }

        /// <summary>"Remastered 2011" and "2022 Remaster" carry a year, which is still a label.</summary>
        private static bool IsEditionYear(string word)
        {
            if (word == null || word.Length != 4)
            {
                return false;
            }

            for (var i = 0; i < word.Length; i++)
            {
                if (!char.IsDigit(word[i]))
                {
                    return false;
                }
            }

            int year;
            return int.TryParse(word, out year) && year >= 1900 && year <= 2099;
        }

        private static bool SafeExtra(string trackTitle, string fileTitle, string artist)
        {
            var trackWords = trackTitle.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            var titleWords = fileTitle.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            var artistWords = artist.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            for (var start = 0; start + titleWords.Length <= trackWords.Length; start++)
            {
                var match = true;
                for (var i = 0; i < titleWords.Length; i++)
                {
                    if (!string.Equals(trackWords[start + i], titleWords[i], StringComparison.Ordinal))
                    {
                        match = false;
                        break;
                    }
                }

                if (!match)
                {
                    continue;
                }

                for (var w = 0; w < trackWords.Length; w++)
                {
                    if (w >= start && w < start + titleWords.Length)
                    {
                        continue;
                    }

                    var word = trackWords[w];
                    if (AllowedExtra.Contains(word) || IsEditionYear(word))
                    {
                        continue;
                    }

                    var isArtist = false;
                    for (var x = 0; x < artistWords.Length; x++)
                    {
                        if (string.Equals(word, artistWords[x], StringComparison.Ordinal))
                        {
                            isArtist = true;
                            break;
                        }
                    }

                    if (!isArtist)
                    {
                        return false;
                    }
                }

                return true;
            }

            return false;
        }

        /// <summary>
        /// Score how well a lyric file name matches the playing song.
        /// 0 = no match. Artist-only files score 0.
        /// </summary>
        public static int Score(string fileName, string artist, string title)
        {
            return Evaluate(fileName, artist, title).Score;
        }

        private static int ExtensionBonus(string fileName)
        {
            var extension = (Path.GetExtension(fileName) ?? string.Empty).ToLowerInvariant();
            if (extension == ".lrc")
            {
                return 5;
            }

            if (extension == ".srt")
            {
                return 3;
            }

            if (extension == ".vtt")
            {
                return 2;
            }

            return 1;
        }
    }

        /// <summary>1.97.0: the chosen lyric file and why it won, including a deterministic tie.</summary>
    public sealed class SongMatch
    {
        public bool Found;
        public string Path = string.Empty;
        public string FileName = string.Empty;
        public string Kind = string.Empty;
        public int Rank;
        public int Score;
        public int TieCount;
        public string RunnerUp = string.Empty;
        public string TieReason = string.Empty;

        public string Detail
        {
            get
            {
                if (!Found)
                {
                    return "no matching lyric file";
                }

                var text = Kind + ", score " + Score;
                if (TieCount > 1)
                {
                    text += "; " + TieCount + " files matched equally, picked " + FileName +
                            (TieReason.Length > 0 ? TieReason : " by file name order") +
                            " (next: " + (RunnerUp.Length > 0 ? RunnerUp : "none") + ")";
                }
                else
                {
                    text += "; only match";
                }

                return text;
            }
        }
    }

    /// <summary>The lyrics folder: list files, match the playing song, load a track.</summary>
    public sealed class LyricLibrary
    {
        private readonly List<string> _files = new List<string>();
        private readonly List<string> _folders = new List<string>(2);
        private readonly HashSet<string> _noted = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly List<long> _folderStamps = new List<long>();
        private readonly List<string> _scanListing = new List<string>();
        private readonly Dictionary<string, string> _missStamps = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private bool _scanned;
        private Action<string> _log;

        public LyricLibrary(string folder)
            : this(folder, null, null)
        {
        }

        public LyricLibrary(string folder, string extraFolder)
            : this(folder, extraFolder, null)
        {
        }

        public LyricLibrary(string folder, string extraFolder, Action<string> log)
        {
            Folder = folder ?? string.Empty;
            _log = log;
            AddFolder(folder);
            AddFolder(extraFolder);
        }

        public string LastProblem { get; private set; }

        /// <summary>Optional one-line logger for bad files and folders.</summary>
        public Action<string> Log
        {
            get { return _log; }
            set { _log = value; }
        }

        private void AddFolder(string folder)
        {
            if (string.IsNullOrEmpty(folder))
            {
                return;
            }

            for (var i = 0; i < _folders.Count; i++)
            {
                if (FolderRules.Same(_folders[i], folder))
                {
                    return;
                }
            }

            _folders.Add(folder);
        }

        /// <summary>
        /// 1.156.25: the lyric file name to look for when no file matched.
        /// </summary>
        public static string SuggestedFile(string artist, string title)
        {
            var cleanTitle = SafeFileName(title);
            var cleanArtist = SafeFileName(artist);
            if (cleanArtist.Length > 0 && cleanTitle.Length > 0)
            {
                return cleanArtist + " - " + cleanTitle + ".lrc";
            }

            var one = cleanTitle.Length > 0 ? cleanTitle : cleanArtist;
            return one.Length > 0 ? one + ".lrc" : string.Empty;
        }

        /// <summary>The title-only lyric file name the mod also tries.</summary>
        public static string TitleFile(string title)
        {
            var cleanTitle = SafeFileName(title);
            return cleanTitle.Length > 0 ? cleanTitle + ".lrc" : string.Empty;
        }

        /// <summary>"'Artist - Title.lrc' or 'Title.lrc'" for the log and status text.</summary>
        public static string LookedForText(string artist, string title)
        {
            var full = SuggestedFile(artist, title);
            var shortName = TitleFile(title);
            if (full.Length == 0)
            {
                return shortName.Length == 0 ? "a lyric file" : "'" + shortName + "'";
            }

            if (shortName.Length == 0 || string.Equals(full, shortName, StringComparison.OrdinalIgnoreCase))
            {
                return "'" + full + "'";
            }

            return "'" + full + "' or '" + shortName + "'";
        }

        private static string SafeFileName(string text)
        {
            var clean = (text ?? string.Empty).Trim();
            if (clean.Length == 0)
            {
                return string.Empty;
            }

            var invalid = Path.GetInvalidFileNameChars();
            var sb = new StringBuilder(clean.Length);
            for (var i = 0; i < clean.Length; i++)
            {
                var c = clean[i];
                var bad = false;
                for (var x = 0; x < invalid.Length; x++)
                {
                    if (c == invalid[x])
                    {
                        bad = true;
                        break;
                    }
                }

                sb.Append(bad ? ' ' : c);
            }

            return sb.ToString().Trim().TrimEnd('.');
        }

        /// <summary>
        /// 1.156.25: the closest lyric file names for a song with no match, best first.
        /// This is only a report; it never chooses a file to load.
        /// </summary>
        public string Closest(string artist, string title, int max)
        {
            if (_files.Count == 0)
            {
                Refresh();
            }

            var limit = max < 1 ? 3 : max;
            var ranked = new List<KeyValuePair<double, string>>();
            for (var i = 0; i < _files.Count; i++)
            {
                var name = Path.GetFileNameWithoutExtension(_files[i]) ?? string.Empty;
                var score = LyricMatch.ClosestScore(name, artist, title);
                ranked.Add(new KeyValuePair<double, string>(score, Path.GetFileName(_files[i])));
            }

            ranked.Sort(delegate(KeyValuePair<double, string> a, KeyValuePair<double, string> b)
            {
                var byScore = b.Key.CompareTo(a.Key);
                return byScore != 0 ? byScore : StringComparer.OrdinalIgnoreCase.Compare(a.Value, b.Value);
            });
            var names = new List<string>(limit);
            for (var i = 0; i < ranked.Count && i < limit; i++)
            {
                names.Add(ranked[i].Value);
            }

            return string.Join(", ", names.ToArray());
        }

        public string Folder { get; private set; }

        public IList<string> Files
        {
            get { return _files; }
        }

        public double PlainLineSeconds { get; set; }

        /// <summary>
        /// Rescan the folder. Cached miss notes (a short .lrc with [ll-miss:]) are skipped,
        /// so they never appear as lyric files or jam the Numpad 6 file cycle.
        /// </summary>
        public IList<string> Refresh()
        {
            // 1.156.38: a folder stamp cache skips the full folder scan when nothing changed.
            // A changed folder is rescanned, and a .lrc file is reread only when its own
            // stamp changed, so song start no longer reads every lyric file again.
            // Windows can keep the same folder time for a delete and a new file inside one
            // clock tick, so the cached file names are checked too before skipping the scan.
            var stamps = new List<long>(_folders.Count);
            var listing = new List<string>(_folders.Count);
            for (var s = 0; s < _folders.Count; s++)
            {
                var stampFolder = _folders[s];
                var entry = stampFolder + "|<missing>";
                try
                {
                    if (!string.IsNullOrEmpty(stampFolder) && Directory.Exists(stampFolder))
                    {
                        stamps.Add(Directory.GetLastWriteTimeUtc(stampFolder).Ticks);
                        var raw = Directory.GetFiles(stampFolder);
                        Array.Sort(raw, StringComparer.OrdinalIgnoreCase);
                        entry = stampFolder + "|" + string.Join("\n", raw);
                    }
                    else
                    {
                        stamps.Add(long.MinValue);
                    }
                }
                catch (Exception)
                {
                    stamps.Add(0L);
                    entry = stampFolder + "|<error>";
                }

                listing.Add(entry);
            }

            if (_scanned && stamps.Count == _folderStamps.Count && listing.Count == _scanListing.Count)
            {
                var same = true;
                for (var s = 0; s < stamps.Count; s++)
                {
                    if (stamps[s] != _folderStamps[s] ||
                        !string.Equals(listing[s], _scanListing[s], StringComparison.Ordinal))
                    {
                        same = false;
                        break;
                    }
                }

                if (same)
                {
                    return _files;
                }
            }

            _scanned = true;
            _folderStamps.Clear();
            _folderStamps.AddRange(stamps);
            _scanListing.Clear();
            _scanListing.AddRange(listing);
            _files.Clear();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var liveLrc = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (var f = 0; f < _folders.Count; f++)
            {
                try
                {
                    var folder = _folders[f];
                    if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder))
                    {
                        NoteOnce("folder|" + folder,
                            "Lyrics: folder not found: " + folder + "; no lyric files yet.");
                        continue;
                    }

                    var paths = Directory.GetFiles(folder);
                    Array.Sort(paths, StringComparer.OrdinalIgnoreCase);
                    for (var i = 0; i < paths.Length; i++)
                    {
                        var fileName = Path.GetFileName(paths[i]) ?? string.Empty;
                        if (fileName.EndsWith(EmphasisFile.TxtSuffix, StringComparison.OrdinalIgnoreCase))
                        {
                            // 1.156.45: the human-readable emphasis export is not a lyric file.
                            continue;
                        }

                        var extension = (Path.GetExtension(paths[i]) ?? string.Empty).ToLowerInvariant();
                        if (extension == ".lrc")
                        {
                            liveLrc.Add(paths[i]);
                            var fileStamp = string.Empty;
                            try
                            {
                                fileStamp = File.GetLastWriteTimeUtc(paths[i]).Ticks.ToString() + "|" +
                                            new FileInfo(paths[i]).Length.ToString();
                            }
                            catch (Exception)
                            {
                                fileStamp = "0|0";
                            }

                            string known;
                            if (_missStamps.TryGetValue(paths[i], out known) && known == "miss|" + fileStamp)
                            {
                                continue;
                            }

                            if (!_missStamps.TryGetValue(paths[i], out known) || known != "ok|" + fileStamp)
                            {
                                var missRead = FileResilience.ReadText(paths[i]);
                                if (missRead.State == SafeFileState.Ok && LyricCache.IsMiss(missRead.Text))
                                {
                                    _missStamps[paths[i]] = "miss|" + fileStamp;
                                    continue;
                                }

                                _missStamps[paths[i]] = "ok|" + fileStamp;
                            }
                        }

                        if (extension == ".lrc" || extension == ".srt" || extension == ".vtt" || extension == ".txt")
                        {
                            string fullPath;
                            try
                            {
                                fullPath = Path.GetFullPath(paths[i]);
                            }
                            catch (Exception)
                            {
                                fullPath = paths[i];
                            }

                            if (seen.Add(fullPath))
                            {
                                _files.Add(paths[i]);
                            }
                        }
                    }
                }
                catch (Exception exception)
                {
                    // A locked or missing folder is not fatal: the mod just waits.
                    NoteOnce("folder|" + _folders[f],
                        "Lyrics: folder could not be read: " + exception.Message +
                        "; no lyric files from it yet.");
                }
            }

            // Drop stamp entries for .lrc paths that left the folders, so a long session
            // with files added and removed keeps this cache bounded by the live files.
            if (_missStamps.Count > 0)
            {
                var stale = new List<string>();
                foreach (var key in _missStamps.Keys)
                {
                    if (!liveLrc.Contains(key))
                    {
                        stale.Add(key);
                    }
                }

                for (var i = 0; i < stale.Count; i++)
                {
                    _missStamps.Remove(stale[i]);
                }
            }

            return _files;
        }

        /// <summary>
        /// 1.97.0: pick the best lyric file with a fixed order, then break an equal score by
        /// file name and full path. The result says what matched and how the tie was broken.
        /// </summary>
        public SongMatch FindSong(string artist, string title)
        {
            if (_files.Count == 0)
            {
                Refresh();
            }

            var matched = new List<KeyValuePair<string, NameMatch.Detail>>();
            for (var i = 0; i < _files.Count; i++)
            {
                var detail = NameMatch.Evaluate(_files[i], artist, title);
                if (detail.Found)
                {
                    matched.Add(new KeyValuePair<string, NameMatch.Detail>(_files[i], detail));
                }
            }

            var result = new SongMatch();
            if (matched.Count == 0)
            {
                return result;
            }

            if (matched.Count == 1)
            {
                ApplyMatch(result, matched[0].Key, matched[0].Value);
                return result;
            }

            // 1.161.87: two matched files need more than the name. A file with no cues
            // loses to a file with cues, and on an equal name score a full file beats a
            // short cut copy. The cues still come from the one picked file.
            var counts = new int[matched.Count];
            for (var i = 0; i < matched.Count; i++)
            {
                counts[i] = CueCount(matched[i].Key);
            }

            var best = 0;
            for (var i = 1; i < matched.Count; i++)
            {
                if (BetterCandidate(matched[i].Key, matched[i].Value, counts[i],
                        matched[best].Key, matched[best].Value, counts[best]))
                {
                    best = i;
                }
            }

            ApplyMatch(result, matched[best].Key, matched[best].Value);
            var runnerIndex = -1;
            for (var i = 0; i < matched.Count; i++)
            {
                if (i == best)
                {
                    continue;
                }

                if (matched[i].Value.Score == matched[best].Value.Score)
                {
                    result.TieCount++;
                }

                if (runnerIndex < 0 ||
                    BetterCandidate(matched[i].Key, matched[i].Value, counts[i],
                        matched[runnerIndex].Key, matched[runnerIndex].Value, counts[runnerIndex]))
                {
                    runnerIndex = i;
                    result.RunnerUp = Path.GetFileName(matched[i].Key);
                }
            }

            if (result.TieCount > 1 && counts[best] > 0)
            {
                var moreCues = true;
                for (var i = 0; i < matched.Count; i++)
                {
                    if (i != best && matched[i].Value.Score == matched[best].Value.Score &&
                        counts[i] >= counts[best])
                    {
                        moreCues = false;
                    }
                }

                if (moreCues)
                {
                    result.TieReason = " by more cues";
                }
            }

            return result;
        }

        private static void ApplyMatch(SongMatch result, string path, NameMatch.Detail detail)
        {
            result.Found = true;
            result.Path = path;
            result.FileName = Path.GetFileName(path);
            result.Kind = detail.Kind;
            result.Rank = detail.Rank;
            result.Score = detail.Score;
            result.TieCount = 1;
            result.RunnerUp = string.Empty;
        }

        private static bool BetterCandidate(string pathA, NameMatch.Detail detailA, int cuesA,
            string pathB, NameMatch.Detail detailB, int cuesB)
        {
            if ((cuesA > 0) != (cuesB > 0))
            {
                return cuesA > 0;
            }

            if (detailA.Score != detailB.Score)
            {
                return detailA.Score > detailB.Score;
            }

            if (cuesA != cuesB)
            {
                return cuesA > cuesB;
            }

            return ComparePaths(pathA, pathB) < 0;
        }

        private int CueCount(string path)
        {
            try
            {
                var read = FileResilience.ReadTextWithLatin1Fallback(path, 512 * 1024);
                if (read.State != SafeFileState.Ok || string.IsNullOrEmpty(read.Text))
                {
                    return 0;
                }

                var track = LyricFormat.Parse(read.Text, path, PlainLineSeconds);
                return track != null ? track.Count : 0;
            }
            catch (Exception)
            {
                return 0;
            }
        }

        private string FindPathByName(string fileName) // kept for the old tie helpers
        {
            for (var i = 0; i < _files.Count; i++)
            {
                if (string.Equals(Path.GetFileName(_files[i]), fileName, StringComparison.Ordinal))
                {
                    return _files[i];
                }
            }

            return fileName;
        }

        private static int ComparePaths(string left, string right)
        {
            var lf = Path.GetFileName(left) ?? string.Empty;
            var rf = Path.GetFileName(right) ?? string.Empty;
            var byName = StringComparer.OrdinalIgnoreCase.Compare(lf, rf);
            if (byName != 0)
            {
                return byName;
            }

            return StringComparer.Ordinal.Compare(left ?? string.Empty, right ?? string.Empty);
        }

        public string Match(string artist, string title)
        {
            var match = FindSong(artist, title);
            return match.Found ? match.Path : null;
        }

        /// <summary>Next file in the list, wrapping around. Returns null when the folder is empty.</summary>
        public string Next(string current)
        {
            if (_files.Count == 0)
            {
                Refresh();
            }

            if (_files.Count == 0)
            {
                return null;
            }

            if (string.IsNullOrEmpty(current))
            {
                return _files[0];
            }

            var index = _files.FindIndex(delegate(string path) { return string.Equals(path, current, StringComparison.OrdinalIgnoreCase); });
            if (index < 0)
            {
                return _files[0];
            }

            return _files[(index + 1) % _files.Count];
        }

        public LyricTrack Load(string path, double plainLineSeconds)
        {
            LastProblem = string.Empty;
            if (string.IsNullOrEmpty(path))
            {
                LastProblem = "Lyric file path is empty; skipped.";
                return null;
            }

            try
            {
                var read = FileResilience.ReadTextWithLatin1Fallback(path);
                if (read.State == SafeFileState.Missing)
                {
                    LastProblem = "Lyric file not found: " + Path.GetFileName(path) + "; skipped.";
                    NoteOnce("file|" + path, "Lyrics: " + LastProblem);
                    return null;
                }

                if (read.State == SafeFileState.Empty)
                {
                    LastProblem = "Lyric file is empty: " + Path.GetFileName(path) + "; skipped.";
                    NoteOnce("file|" + path, "Lyrics: " + LastProblem);
                    return null;
                }

                if (read.State != SafeFileState.Ok)
                {
                    // 1.161.87: a locked or unreadable file gets its own plain refusal, so it
                    // is never called corrupt and the OS path text is not logged.
                    if (read.State == SafeFileState.Busy || read.State == SafeFileState.Unreadable)
                    {
                        LastProblem = read.State == SafeFileState.Busy
                            ? "Lyric file is busy or locked: " + Path.GetFileName(path) + "; skipped."
                            : "Lyric file could not be read: " + Path.GetFileName(path) + "; skipped.";
                        NoteOnce("file|" + path, "Lyrics: " + LastProblem);
                        return null;
                    }

                    LastProblem = "Lyric file is corrupt: " + Path.GetFileName(path) +
                                  " (" + read.Message + "); skipped.";
                    NoteOnce("file|" + path, "Lyrics: " + LastProblem);
                    return null;
                }

                if (!string.IsNullOrEmpty(read.Message))
                {
                    LastProblem = "Lyric file " + Path.GetFileName(path) + ": " + read.Message + ".";
                    NoteOnce("encoding|" + path, "Lyrics: " + LastProblem);
                }

                var track = LyricFormat.Parse(read.Text, path, plainLineSeconds);
                if (track != null)
                {
                    track.SourcePath = path;
                    var emphasis = EmphasisFile.LoadForTrack(track, path);
                    if (emphasis.Found)
                    {
                        NoteOnce("emph|" + path, "Lyrics: " + emphasis.Message);
                    }

                    if (string.IsNullOrEmpty(track.Title))
                    {
                        track.Title = Path.GetFileNameWithoutExtension(path);
                    }

                    if (!string.IsNullOrEmpty(track.LoadNote))
                    {
                        var note = "Lyric file " + Path.GetFileName(path) + ": " + track.LoadNote + ".";
                        LastProblem = string.IsNullOrEmpty(LastProblem)
                            ? note
                            : LastProblem.TrimEnd('.') + "; " + track.LoadNote + ".";
                        NoteOnce("parse|" + path, "Lyrics: " + LastProblem);
                    }
                }

                return track;
            }
            catch (Exception exception)
            {
                LastProblem = "Lyric file could not be read: " + Path.GetFileName(path) +
                              " (" + exception.Message + "); skipped.";
                NoteOnce("file|" + path, "Lyrics: " + LastProblem);
                return null;
            }
        }

        private void NoteOnce(string key, string message)
        {
            if (_log == null || !_noted.Add(key))
            {
                return;
            }

            if (_noted.Count > 256)
            {
                _noted.Clear();
                _noted.Add(key);
            }

            try
            {
                _log(message);
            }
            catch (Exception)
            {
                // A logger that fails must not stop the lyric library.
            }
        }
    }
}
