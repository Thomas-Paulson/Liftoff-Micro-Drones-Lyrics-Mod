using System;
using System.IO;
using System.Text;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.131.0 round 19 bug hunt 6 fixes. One offline check for each finding:
    /// old-timing notice with a stale state file and failed save, real Edge titles
    /// with a zero-width space and InPrivate, smooth HUD trim of the first survivor,
    /// and removal of the leading "(n)" tab counter from artist and title.
    /// </summary>
    internal static class Round19Check
    {
        public static void Run()
        {
            Program.Section("round 19 bug hunt 6 fixes (1.131.0)");
            CheckStaleNoticeOnce();
            CheckRealEdgeTitles();
            CheckHudTrimFirstSlides();
            CheckTabCounterStripped();
        }

        private static void CheckStaleNoticeOnce()
        {
            var root = Path.Combine("testout", "round19-notice");
            if (Directory.Exists(root))
            {
                Directory.Delete(root, true);
            }

            Directory.CreateDirectory(root);
            File.WriteAllText(Path.Combine(root, NudgeFile.FileName), "artist|song\t4.00\n");
            File.WriteAllText(Path.Combine(root, SongStore.FileName), "artist|song\ttap=2.00\ttaps=2\tstyle=Neon\n");
            var signature = LegacyNoticeGate.Signature(root);

            var staleDir = Path.Combine(root, "stale");
            Directory.CreateDirectory(staleDir);
            var stalePath = LegacyNoticeGate.StatePath(staleDir);
            File.WriteAllText(stalePath, "old-signature");
            var staleSaved = LegacyNoticeGate.ReadSaved(stalePath);

            var blocker = Path.Combine(root, "blocker");
            File.WriteAllText(blocker, "not a folder");
            var failingPath = LegacyNoticeGate.StatePath(blocker);

            var notice = "Saved timing is from an older version.";
            var shown = string.Empty;
            var shows = 0;
            for (var poll = 0; poll < 8; poll++)
            {
                var disk = LegacyNoticeGate.ReadSaved(stalePath);
                if (LegacyNoticeGate.ShouldShowOnce(notice, signature, disk, shown))
                {
                    shown = signature;
                    LegacyNoticeGate.Save(failingPath, signature);
                    shows++;
                }
            }

            var timingChanged = LegacyNoticeGate.ShouldShowOnce(notice, signature + "x",
                LegacyNoticeGate.ReadSaved(stalePath), shown);
            var form = Read("app", "LiftoffLyricsControl", "MainForm.cs");
            var ok = staleSaved == "old-signature" &&
                     LegacyNoticeGate.ReadSaved(failingPath) == string.Empty &&
                     shows == 1 && timingChanged &&
                     form.Contains("var noticeSaved = LegacyNoticeGate.ReadSaved(noticeStatePath);") &&
                     form.Contains("LegacyNoticeGate.ShouldShowOnce(status.OffsetNotice, noticeSignature,") &&
                     form.Contains("noticeSaved, _noticeShownSignature)") &&
                     form.Contains("_noticeShownSignature = noticeSignature;") &&
                     form.Contains("LegacyNoticeGate.Save(noticeStatePath, noticeSignature);");
            Program.Check(ok,
                "M1: with a stale notice file and a failed save, the old-timing notice shows once per app run and shows once more when a timing file changes");
        }

        private static void CheckRealEdgeTitles()
        {
            string artist, title, site;
            var normal = BrowserTitle.TryParse(
                "Daft Punk - Get Lucky - YouTube - Microsoft\u200b Edge",
                out artist, out title, out site) &&
                artist == "Daft Punk" && title == "Get Lucky" && site == "youtube";
            var profile = BrowserTitle.TryParse(
                "Daft Punk - Get Lucky - YouTube - Profile 1 - Microsoft\u200b Edge",
                out artist, out title, out site) &&
                artist == "Daft Punk" && title == "Get Lucky" && site == "youtube";
            var inPrivate = BrowserTitle.TryParse(
                "Daft Punk - Get Lucky - YouTube - InPrivate - Microsoft\u200b Edge",
                out artist, out title, out site) &&
                artist == "Daft Punk" && title == "Get Lucky" && site == "youtube";
            var music = BrowserTitle.TryParse(
                "Get Lucky - Daft Punk - YouTube Music - InPrivate - Microsoft\u200b Edge",
                out artist, out title, out site) &&
                artist == "Daft Punk" && title == "Get Lucky" && site == "youtube music";

            var normalPlay = "\u25b6 Daft Punk - Get Lucky - YouTube - Microsoft\u200b Edge";
            var profilePlay = "\u25b6 Daft Punk - Get Lucky - YouTube - Profile 1 - Microsoft\u200b Edge";
            var privatePlay = "\u25b6 Daft Punk - Get Lucky - YouTube - InPrivate - Microsoft\u200b Edge";
            var privatePaused = "Daft Punk - Get Lucky - YouTube - InPrivate - Microsoft\u200b Edge";
            var ok = normal && profile && inPrivate && music &&
                     BrowserTitle.LooksLikeMusicTab("Daft Punk - Get Lucky - YouTube - Microsoft\u200b Edge") &&
                     BrowserTitle.LooksLikeMusicTab("Daft Punk - Get Lucky - YouTube - Profile 1 - Microsoft\u200b Edge") &&
                     BrowserTitle.LooksLikeMusicTab("Daft Punk - Get Lucky - YouTube - InPrivate - Microsoft\u200b Edge") &&
                     BrowserTitle.IsPlayingTitle(normalPlay, "youtube") &&
                     !BrowserTitle.IsPlayingTitle("Daft Punk - Get Lucky - YouTube - Microsoft\u200b Edge", "youtube") &&
                     BrowserTitle.IsPlayingTitle(profilePlay, "youtube") &&
                     !BrowserTitle.IsPlayingTitle("Daft Punk - Get Lucky - YouTube - Profile 1 - Microsoft\u200b Edge", "youtube") &&
                     BrowserTitle.IsPlayingTitle(privatePlay, "youtube") &&
                     !BrowserTitle.IsPlayingTitle(privatePaused, "youtube") &&
                     !BrowserTitle.LooksLikeMusicTab("Why Spotify stock fell - The Verge - InPrivate - Microsoft\u200b Edge") &&
                     BrowserTitle.StripZeroWidth("Microsoft\u200b\u200c\u200d\ufeff Edge") == "Microsoft Edge";
            Program.Check(ok,
                "M2: real Edge titles with the zero-width space (normal, profile and InPrivate) count as music tabs and play, paused ones do not, and zero-width characters are stripped from suffixes");
        }

        private static void CheckHudTrimFirstSlides()
        {
            var painter = Read("src", "LiftoffLyrics", "SurfacePainter.cs");
            var trimAt = painter.IndexOf("private void TrimDocked(int line, double songTime, Camera cam, double now)", StringComparison.Ordinal);
            var trimEnd = trimAt >= 0 ? painter.IndexOf("private bool TextOccluded", trimAt, StringComparison.Ordinal) : -1;
            var trim = trimAt >= 0 && trimEnd > trimAt ? painter.Substring(trimAt, trimEnd - trimAt) : string.Empty;
            var beginAt = trim.IndexOf("first.BeginDock();", StringComparison.Ordinal);
            var assignAt = trim.IndexOf("AssignHudPlacement(cam, first);", StringComparison.Ordinal);
            var patch = Read("src", "LiftoffLyrics", "PaintPatch.cs");
            var dockAt = patch.IndexOf("public void BeginDock()", StringComparison.Ordinal);
            var dockEnd = dockAt >= 0 ? patch.IndexOf("public void BeginDock(Vector3 fromPosition", dockAt, StringComparison.Ordinal) : -1;
            var begin = dockAt >= 0 && dockEnd > dockAt ? patch.Substring(dockAt, dockEnd - dockAt) : string.Empty;
            var resetAt = patch.IndexOf("public void BeginDock(Vector3 fromPosition", StringComparison.Ordinal);
            var resetEnd = resetAt >= 0 ? patch.IndexOf("public void UpdateDock(", resetAt, StringComparison.Ordinal) : -1;
            var reset = resetAt >= 0 && resetEnd > resetAt ? patch.Substring(resetAt, resetEnd - resetAt) : string.Empty;
            var ok = trim.Length > 0 && beginAt >= 0 && assignAt > beginAt &&
                     !trim.Contains("first.HudPlaced = false;") &&
                     begin.Contains("BeginDock(_root.transform.position, _root.transform.rotation,") &&
                     reset.Contains("HudPlaced = false;") && reset.Contains("DockProgress = 0f;") &&
                     reset.Contains("_dockFromPosition = fromPosition;");
            Program.Check(ok,
                "M3: after a HUD trim the first surviving word calls BeginDock before its new placement, so a landed word slides from its pose instead of snapping");
        }

        private static void CheckTabCounterStripped()
        {
            string artist, title, site;
            var youtube = BrowserTitle.TryParse("(1) \u25b6 Artist - Song - YouTube",
                out artist, out title, out site) &&
                artist == "Artist" && title == "Song" && site == "youtube";
            var music = BrowserTitle.TryParse("(12) \u25b6 Song - YouTube Music",
                out artist, out title, out site) &&
                title == "Song" && artist == string.Empty && site == "youtube music";
            var marked = BrowserTitle.TryParse("(1) \u25b6 Daft Punk - Get Lucky - YouTube - Google Chrome",
                out artist, out title, out site) &&
                artist == "Daft Punk" && title == "Get Lucky" && site == "youtube";
            var plain = BrowserTitle.TryParse("Daft Punk - Get Lucky - YouTube",
                out artist, out title, out site) &&
                artist == "Daft Punk" && title == "Get Lucky";
            var player = PlayerTitle.TryParse("(1) \u25b6 Artist - Song - VLC media player", "vlc",
                out artist, out title) && artist == "Artist" && title == "Song";
            var ok = youtube && music && marked && plain && player &&
                     BrowserTitle.StripTitleCounter("(12)Song") == "Song" &&
                     BrowserTitle.StripTitleCounter("Song (1)") == "Song (1)";
            Program.Check(ok,
                "M4: a leading \"(n)\" tab counter is removed from the parsed artist and title before lookup and display, for browser and player titles");
        }

        private static string Read(params string[] parts)
        {
            var path = Path.Combine(parts);
            return File.ReadAllText(path, Encoding.UTF8);
        }
    }
}
