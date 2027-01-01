using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.161.82 check for the song list picked from the song folder. The player
    /// (LocalPlayback + TitleClean) reads the artist and title of a local file with a
    /// leading track number ("01 - Daft Punk - Get Lucky") and with no artist ("Loose
    /// Track"). SongName.Parse did not: it gave artist "01" and title "Daft Punk - Get
    /// Lucky", and it kept the display placeholder "Unknown artist" in the song info.
    /// The picker showed the wrong artist and title and built a different song key for
    /// the list prune, so a saved look keyed by the played song's names was marked
    /// unused when the picker opened.
    /// </summary>
    internal static class RoundFortyTwoSongListNameCheck
    {
        private static string PlayerKey(string rawTrackName)
        {
            var snapshot = LocalPlayback.Snapshot(rawTrackName, 0.0, 200.0, true, 1.0, 1000.0);
            string cleanArtist;
            string cleanTitle;
            TitleClean.ArtistAndTitle(snapshot.Artist, snapshot.Title, snapshot.SourceLabel,
                out cleanArtist, out cleanTitle);
            return TitleClean.Key(cleanArtist, cleanTitle);
        }

        private static string PickerKey(SongInfo song)
        {
            var method = typeof(SongName).GetMethod("SongKey", BindingFlags.Public | BindingFlags.Static);
            if (method == null || method.GetParameters().Length != 1 ||
                method.GetParameters()[0].ParameterType != typeof(SongInfo))
            {
                return string.Empty;
            }

            return (string)method.Invoke(null, new object[] { song });
        }

        public static void Run()
        {
            Program.Section("round 42 song list names agree with the played song (1.161.82)");

            string title;
            string artist;
            SongName.Parse("01 - Daft Punk - Get Lucky", out title, out artist);
            Program.Check(artist == "Daft Punk" && title == "Get Lucky",
                "a leading track number is not the artist in the song list (got artist '" + artist +
                "', title '" + title + "')");

            SongName.Parse("01 Daft Punk - Get Lucky", out title, out artist);
            Program.Check(artist == "Daft Punk" && title == "Get Lucky",
                "a track number left on the artist side is not part of the artist (got artist '" +
                artist + "', title '" + title + "')");

            SongName.Parse("Loose Track", out title, out artist);
            Program.Check(title == "Loose Track" && artist == SongName.UnknownArtist,
                "a file with no artist keeps its title and the Unknown artist display name");

            // The player's own names for the same file names.
            var numberOf = LocalPlayback.Snapshot("01 - Daft Punk - Get Lucky", 0.0, 200.0, true, 1.0, 1000.0);
            var numberOnArtist = LocalPlayback.Snapshot("01 Daft Punk - Get Lucky", 0.0, 200.0, true, 1.0, 1000.0);
            Program.Check(numberOf.Artist == "Daft Punk" && numberOf.Title == "Get Lucky" &&
                          numberOnArtist.Artist == "Daft Punk" && numberOnArtist.Title == "Get Lucky",
                "the player names the numbered file Daft Punk / Get Lucky");

            var root = Path.Combine(Path.GetTempPath(), "ll-round42-song-list-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            var marked = -1;
            var bothSaved = false;
            var rowsOk = false;
            var keysOk = false;
            var keyHelper = false;
            try
            {
                File.WriteAllBytes(Path.Combine(root, "01 - Daft Punk - Get Lucky.wav"), new byte[64]);
                File.WriteAllBytes(Path.Combine(root, "Loose Track.mp3"), new byte[64]);
                var songs = SongCatalog.ScanFolder(root);
                SongInfo numbered = null;
                SongInfo loose = null;
                for (var i = 0; i < songs.Count; i++)
                {
                    if (songs[i].FileName == "01 - Daft Punk - Get Lucky.wav")
                    {
                        numbered = songs[i];
                    }
                    else if (songs[i].FileName == "Loose Track.mp3")
                    {
                        loose = songs[i];
                    }
                }

                rowsOk = songs.Count == 2 && numbered != null && loose != null &&
                         numbered.Artist == "Daft Punk" && numbered.Title == "Get Lucky" &&
                         loose.Artist == SongName.UnknownArtist && loose.Title == "Loose Track" &&
                         SongPickerFormat.RowLabel(loose, false, false, false).Contains("Unknown artist") &&
                         !SongPickerFormat.RowLabel(numbered, false, false, false).Contains("Daft Punk - Get Lucky");
                Program.Check(rowsOk,
                    "the scanned song list shows the real artist and title for the numbered file and keeps Unknown artist for the loose file");

                if (numbered != null && loose != null)
                {
                    var live = new HashSet<string>(StringComparer.Ordinal);
                    var numberedPickerKey = PickerKey(numbered);
                    var loosePickerKey = PickerKey(loose);
                    keyHelper = numberedPickerKey.Length > 0 && loosePickerKey.Length > 0;
                    if (keyHelper)
                    {
                        live.Add(numberedPickerKey);
                        live.Add(loosePickerKey);
                    }

                    keysOk = keyHelper &&
                             numberedPickerKey == PlayerKey("01 - Daft Punk - Get Lucky") &&
                             loosePickerKey == PlayerKey("Loose Track");
                    Program.Check(keysOk,
                        "the song list key for each file is the played song key (numbered: '" + numberedPickerKey +
                        "' vs '" + PlayerKey("01 - Daft Punk - Get Lucky") + "', loose: '" + loosePickerKey +
                        "' vs '" + PlayerKey("Loose Track") + "')");

                    var storePath = Path.Combine(root, "Songs.txt");
                    var store = new SongStore(storePath);
                    store.SetLook("Daft Punk", "Get Lucky", "Neon", "ff8a3d", string.Empty, true, true, 3.6, true);
                    store.SetLook(string.Empty, "Loose Track", "LED", "7ee787", string.Empty, true, true, 3.6, true);
                    marked = store.MarkUnusedForMissing(live);
                    bothSaved = store.Get("Daft Punk", "Get Lucky").HasSavedLook &&
                                store.Get(string.Empty, "Loose Track").HasSavedLook;
                    Program.Check(keyHelper && marked == 0 && bothSaved,
                        "opening the picker with these songs keeps both saved looks in use (marked " + marked + " unused)");
                }
            }
            finally
            {
                try
                {
                    if (Directory.Exists(root))
                    {
                        Directory.Delete(root, true);
                    }
                }
                catch (Exception)
                {
                    // Cleanup is best effort.
                }
            }

            var runtime = File.ReadAllText(Path.Combine("src", "LiftoffLyrics", "LyricRuntime.cs"));
            var pruneStart = runtime.IndexOf("private void PruneUnusedSongLooks(List<SongInfo> songs)",
                StringComparison.Ordinal);
            var pruneEnd = pruneStart >= 0
                ? runtime.IndexOf("private void OpenSongPicker()", pruneStart, StringComparison.Ordinal)
                : -1;
            var pruneBody = pruneStart >= 0 && pruneEnd > pruneStart
                ? runtime.Substring(pruneStart, pruneEnd - pruneStart)
                : string.Empty;
            var catalog = File.ReadAllText(Path.Combine("src", "LiftoffLyrics.Core", "SongCatalog.cs"));
            Program.Check(keyHelper &&
                          pruneBody.IndexOf("SongName.SongKey(song)", StringComparison.Ordinal) >= 0 &&
                          catalog.IndexOf("public static string SongKey(SongInfo song)", StringComparison.Ordinal) >= 0,
                "the picker prune builds the live song key with SongName.SongKey, the same rule as the player");
        }
    }
}
