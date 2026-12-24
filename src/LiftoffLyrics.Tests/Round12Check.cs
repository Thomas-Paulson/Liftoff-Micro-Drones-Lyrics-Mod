using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using LiftoffLyrics.Core;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.124.0 round 12 end-to-end checks: offset wording across plugin, app, config
    /// and docs; old saved offsets left unchanged with a clear release note; 3-word
    /// cue layout on wall and HUD for a long line, a one-word line and a long gap; a
    /// fresh unzip dry run with installer coverage; and no shipped doc tells the
    /// player to open a file that is not in the zip.
    /// </summary>
    internal static class Round12Check
    {
        public static void Run()
        {
            Program.Section("round 12 end-to-end checks (1.124.0)");
            CheckOffsetWording();
            CheckOldSavedOffsets();
            CheckThreeWordLayout();
            CheckFreshInstall();
            CheckShippedDocReferences();
        }

        private static void CheckOffsetWording()
        {
            var clock = new LyricClock();
            clock.Start(10.0);
            clock.Nudge(0.5);
            var later = clock.Time;
            var labelLater = clock.OffsetLabel();
            clock.Nudge(-1.0);
            var earlier = clock.Time;
            var lrc = LyricFormat.Parse("[offset:+500]\n[00:01.00]one two\n", "offset12.lrc", 3.4);
            var alignTrack = LyricFormat.Parse("[00:08.00]first line\n", "align12.lrc", 3.4);
            double aligned;
            string alignReason;

            var runtime = Norm(Read("src", "LiftoffLyrics", "LyricRuntime.cs"));
            var clockSource = Norm(Read("src", "LiftoffLyrics.Core", "LyricClock.cs"));
            var conductor = Norm(Read("src", "LiftoffLyrics.Core", "LyricConductor.cs"));
            var mainForm = Read("app", "LiftoffLyricsControl", "MainForm.cs");
            var mouse = Read("src", "LiftoffLyrics", "MouseWindow.cs");
            var settings = Read("src", "LiftoffLyrics", "Settings.cs");
            var nudge = Read("src", "LiftoffLyrics.Core", "NudgeStore.cs");
            var songs = Read("src", "LiftoffLyrics.Core", "SongStore.cs");
            var testsOk = Math.Abs(later - 9.5) < 1e-9 && labelLater == "+0.5 s" &&
                          Math.Abs(earlier - 10.5) < 1e-9 &&
                          Math.Abs(lrc.Lines[0].Start - 1.5) < 1e-9 &&
                          IntroAlign.TryCompute(alignTrack, 38.0, true, out aligned, out alignReason) &&
                          Math.Abs(aligned - 30.0) < 1e-9;
            var nudgeEarlierAt = runtime.IndexOf("Nudge(-0.1, now);", StringComparison.Ordinal);
            var nudgeLaterAt = runtime.IndexOf("Nudge(0.1, now);", StringComparison.Ordinal);
            var nudgeEarlierBlock = nudgeEarlierAt >= 120
                ? runtime.Substring(nudgeEarlierAt - 120, 120) : string.Empty;
            var nudgeLaterBlock = nudgeLaterAt >= 120
                ? runtime.Substring(nudgeLaterAt - 120, 120) : string.Empty;
            var pluginOk = clockSource.Contains("get { return Position - AppliedShift; }") &&
                           nudgeEarlierBlock.Contains("KeyEarlier.Value") &&
                           nudgeLaterBlock.Contains("KeyLater.Value") &&
                           conductor.Contains("ShiftOffset(_clock.Position - _clock.Offset)");
            var appOk =                         mainForm.Contains("1.0 s earlier") &&
                        mainForm.Contains("SendNudge(-1.0)") && mainForm.Contains("SendNudge(-0.1)") &&
                        mainForm.Contains("SendNudge(0.1)") && mainForm.Contains("SendNudge(1.0)") &&
                        mainForm.Contains("Positive = words later.") &&
                        mouse.Contains("Positive = words later, negative = earlier.") &&
                        mouse.Contains("1.0 s earlier") && mouse.Contains("WindowNudge(-1.0)") &&
                        mouse.Contains("WindowNudge(-0.1)") && mouse.Contains("WindowNudge(0.1)") &&
                        mouse.Contains("WindowNudge(1.0)");
            var configOk = settings.Contains("KeyEarlier = config.Bind(keys, \"Words 100 ms earlier\", KeyCode.Keypad7") &&
                           settings.Contains("KeyLater = config.Bind(keys, \"Words 100 ms later\", KeyCode.Keypad8") &&
                           settings.Contains("KeyStartNow = config.Bind(keys, \"This song starts now\", KeyCode.KeypadPlus") &&
                           nudge.Contains("Positive = words later") &&
                           songs.Contains("Positive tap = words later");

            var readme = Read("README.md");
            var controls = Read("docs", "CONTROLS.md");
            var setDoc = Read("SETTINGS.md");
            var trouble = Read("docs", "TROUBLESHOOTING.md");
            var extra = Read("docs", "EXTRA-BEGINNING-SYNC.md");
            var shipped = readme + controls + setDoc + trouble + extra + Read("QUICKSTART.md") +
                          Read("START-HERE.txt") + Read("INSTALL.txt");
            var forbidden = new[]
            {
                "positive = earlier", "positive means earlier", "positive offset shows words earlier",
                "positive offsets show words earlier", "positive = words before", "positive means before",
                "Numpad 8` | Move the words 100 ms earlier", "Numpad 7` | Move the words 100 ms later"
            };
            var noOldDirection = true;
            for (var i = 0; i < forbidden.Length; i++)
            {
                if (shipped.IndexOf(forbidden[i], StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    noOldDirection = false;
                }
            }

            var docsOk = noOldDirection &&
                         readme.Contains("docs/CONTROLS.md") &&
                         controls.Contains("`[offset:+500]`") && controls.Contains("Numpad 8") &&
                         controls.Contains("move words later") &&
                         setDoc.Contains("Words 100 ms earlier") && setDoc.Contains("Words 100 ms later") &&
                         trouble.Contains("Positive is later") && trouble.Contains("Positive means later") &&
                         extra.Contains("positive offset shows words later");

            Program.Check(testsOk && pluginOk && appOk && configOk && docsOk,
                "offset wording agrees everywhere: positive, [offset:+500], Numpad 8 and later move words later; Numpad 7 and earlier move words earlier; align saves positive");
        }

        private static void CheckOldSavedOffsets()
        {
            var root = Path.Combine("testout", "round12-old-offset");
            if (Directory.Exists(root))
            {
                Directory.Delete(root, true);
            }

            Directory.CreateDirectory(root);
            var path = Path.Combine(root, "LyricOffsets.txt");
            File.WriteAllText(path,
                "# Liftoff Lyrics - your timing shift per recording, in seconds.\n" +
                "# Positive = words later. One line: song key or song key|length <tab> seconds. Safe to delete.\n" +
                "artist|old song\t30.00\nartist|old song|240\t-12.50\n");
            var store = new NudgeFile(path);
            var kept = Math.Abs(store.Get("Artist", "Old Song", 240.0) + 12.5) < 1e-9 &&
                       Math.Abs(store.Get("Artist", "Old Song") - 30.0) < 1e-9 &&
                       File.ReadAllText(path).Contains("artist|old song\t30.00") &&
                       File.ReadAllText(path).Contains("artist|old song|240\t-12.50");

            var docs = Read("README.md") + Read("CHANGELOG.md") + Read("docs", "CONTROLS.md") +
                       Read("docs", "TROUBLESHOOTING.md") + Read("INSTALL_1.161.19.md");
            var explained = docs.Contains("1.122.0 and earlier") && docs.Contains("opposite") &&
                            docs.Contains("left unchanged") && docs.Contains("Numpad 9") &&
                            docs.Contains("1.123.0 or newer");
            Program.Check(kept && explained,
                "old saved offsets are left unchanged and the release note says a 1.122.0 or earlier value now moves words later, opposite of before, with Numpad 9 or align to reset");
        }

        private static void CheckThreeWordLayout()
        {
            var font = TrueTypeFont.Load(Path.Combine("tools", "fonts", "ArchivoBlack-Regular.ttf"));
            if (font == null)
            {
                Program.Check(false, "the real font loads for the round 12 cue layout check");
                return;
            }

            var measure = new FontWordMeasure(font, 0.35);
            var track = LyricFormat.Parse(
                "[00:10.00]one two three four five six red sky up ten\n" +
                "[00:14.00]alone\n" +
                "[00:40.00]after a long gap now\n", "round12-cues.lrc", 3.4).Finish();
            var tokens = track.BuildWindow(0, 3);
            var rules = CueRules.For(3, 15);
            var sheet = CueSheet.Build(tokens, 0, tokens.Count, track, rules);

            var groups = new List<int>();
            var cueOrderOk = true;
            var previous = 0;
            var previousLine = -1;
            for (var i = 0; i < sheet.Count; i++)
            {
                var bound = sheet.Bounds[i];
                groups.Add(bound - previous);
                if (bound <= previous || bound > tokens.Count)
                {
                    cueOrderOk = false;
                    break;
                }

                var line = tokens[previous].Line;
                for (var k = previous; k < bound; k++)
                {
                    if (tokens[k].Line != line)
                    {
                        cueOrderOk = false;
                    }
                }

                if (previousLine >= 0 && line < previousLine)
                {
                    cueOrderOk = false;
                }

                previousLine = line;
                previous = bound;
            }

            var cueOk = cueOrderOk && previous == tokens.Count &&
                        string.Join(",", groups.ConvertAll(g => g.ToString()).ToArray()) == "3,3,3,1,1,3,2" &&
                        sheet.Times[4] >= 14.0 - 1e-9 && sheet.Times[5] >= 40.0 - 1e-9 &&
                        Math.Abs(sheet.Times[5] - sheet.Times[4]) > 20.0;

            var line0Words = new List<string>();
            for (var i = 0; i < 10; i++)
            {
                line0Words.Add(tokens[i].Text);
            }

            var wrap = LineWrap.Plan(tokens, 0, 0, measure, 0.35, 0.40, 4.0, 6, 0.35);
            var wallOrder = wrap.PlacedCount == 10 && wrap.Remaining == 0 && wrap.Rows >= 2;
            var placedText = new StringBuilder();
            for (var i = 0; i < wrap.Words.Count; i++)
            {
                var word = wrap.Words[i];
                if (i > 0)
                {
                    var prev = wrap.Words[i - 1];
                    if (word.Row < prev.Row || (word.Row == prev.Row && word.X <= prev.X))
                    {
                        wallOrder = false;
                    }

                    if (word.Row > prev.Row && (word.Row != prev.Row + 1 || Math.Abs(word.X) > 1e-6))
                    {
                        wallOrder = false;
                    }
                }

                placedText.Append(word.Text);
                if (i + 1 < wrap.Words.Count)
                {
                    placedText.Append(' ');
                }
            }

            wallOrder = wallOrder &&
                        placedText.ToString() == string.Join(" ", line0Words.ToArray());

            var fit = SurfaceFitter.Fit(tokens, 0, new SurfaceCapacity(4.0, 2.0, 0.40, 5), measure);
            var wallPageOk = fit.WordCount == 10 && fit.Rows.Count >= 1 &&
                             fit.AllText == string.Join(" ", line0Words.ToArray());

            var oneFit = SurfaceFitter.Fit(tokens, 10, new SurfaceCapacity(4.0, 0.40, 0.40, 1), measure);
            var oneOk = oneFit.WordCount == 1 && oneFit.Rows.Count == 1 && oneFit.Rows[0] == "alone";

            var viewHeight = 2.0 * HudDockRules.DistanceMetres * 0.5773502691896257;
            var hud = HudLineLayout.PlanWords(line0Words, measure, 0.35, viewHeight, 16.0 / 9.0);
            var hudOrder = hud.Count == 10 && hud.Valid && hud.Rows >= 2;
            for (var i = 0; i < hud.Count; i++)
            {
                if (hud.Items[i].Text != line0Words[i])
                {
                    hudOrder = false;
                }
            }

            var cueItems = new List<HudLineItem>();
            previous = 0;
            for (var i = 0; i < sheet.Count; i++)
            {
                var bound = sheet.Bounds[i];
                var text = new StringBuilder();
                for (var k = previous; k < bound; k++)
                {
                    if (k > previous)
                    {
                        text.Append(' ');
                    }

                    text.Append(tokens[k].Text);
                }

                cueItems.Add(new HudLineItem
                {
                    Text = text.ToString(),
                    WidthPerCap = measure.Measure(text.ToString()) / 0.35,
                    WordCount = bound - previous
                });
                previous = bound;
            }

            var grouped = HudLineLayout.PlanGroups(cueItems, viewHeight, 16.0 / 9.0);
            var groupedOk = grouped.Count == sheet.Count && grouped.Valid;

            var items = new List<HudDockItem>();
            for (var i = 0; i < 10; i++)
            {
                items.Add(new HudDockItem
                {
                    Line = 0, WordStart = i, WordEnd = i, FirstWord = i,
                    Active = true, ShowAt = 10.0 + i * 0.4
                });
            }

            items[0].Docked = true;
            items[1].Docked = true;
            items[2].Docked = true;
            var docked = new List<HudDockItem>();
            HudDockBoard.DockOccurrence(items, items[9], 13.6, docked);
            items[7].ShowAt = 99.0;
            items[7].Docked = false;
            var gapItems = new List<HudDockItem>();
            var gapEarly = HudDockBoard.FillGaps(items, 0, 13.6, gapItems);
            var word7Early = items[7].Docked;
            var gapLateItems = new List<HudDockItem>();
            var gapLate = HudDockBoard.FillGaps(items, 0, 99.0, gapLateItems);
            var allHud = HudDockBoard.HudWords(items, 0);
            var noGap = HudDockBoard.IsGapFree(items, 0);
            var gapOk = !gapEarly && !word7Early && gapLate && gapLateItems.Count == 1 &&
                        ReferenceEquals(gapLateItems[0], items[7]) && items[7].Docked &&
                        allHud.Count == 10 && noGap;
            for (var i = 0; i < allHud.Count; i++)
            {
                if (allHud[i] != i)
                {
                    gapOk = false;
                }
            }

            var dockedWords = new List<string>();
            for (var i = 0; i < tokens.Count; i++)
            {
                if (tokens[i].Line == 0)
                {
                    dockedWords.Add(tokens[i].Text);
                }
            }

            var hudAfterGap = HudLineLayout.PlanWords(dockedWords, measure, 0.35, viewHeight, 16.0 / 9.0);
            var hudAfterOk = hudAfterGap.Count == 10 && hudAfterGap.Valid && hudAfterGap.Rows >= 2;

            Program.Check(cueOk && wallOrder && wallPageOk && oneOk && hudOrder && groupedOk && gapOk && hudAfterOk,
                "3-word cues play through a 10-word line, a one-word line and a long gap: groups 3+3+3+1, 1, 3+2; wall rows and HUD wrap keep all words in order inside margins with no overlap; gap fill docks the late word on time with no missing word");
        }

        private static void CheckFreshInstall()
        {
                         var zipPath = Path.Combine("dist", "LiftoffLyrics-1.161.19.zip");
            if (!File.Exists(zipPath))
            {
                                 Program.Skip("fresh-install dry run: dist/LiftoffLyrics-1.161.19.zip is not present in " +
                             "this workspace; skipped");
                return;
            }

            var manifest = Read("RELEASE-FILES.txt");
            var entries = new List<string>();
            var lines = manifest.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            for (var i = 0; i < lines.Length; i++)
            {
                entries.Add(lines[i].Trim());
            }

            var root = Path.Combine("testout", "round12-fresh-install");
            if (Directory.Exists(root))
            {
                Directory.Delete(root, true);
            }

            Directory.CreateDirectory(root);
            var zipOk = File.Exists(zipPath);
            if (zipOk)
            {
                using (var archive = ZipFile.OpenRead(zipPath))
                {
                    var names = new List<string>();
                    for (var i = 0; i < archive.Entries.Count; i++)
                    {
                        var entry = archive.Entries[i];
                        if (string.IsNullOrEmpty(entry.Name))
                        {
                            continue;
                        }

                        var name = entry.FullName.Replace('\\', '/');
                        names.Add(name);
                        var dest = Path.Combine(root, name.Replace('/', Path.DirectorySeparatorChar));
                        var parent = Path.GetDirectoryName(dest);
                        if (!string.IsNullOrEmpty(parent))
                        {
                            Directory.CreateDirectory(parent);
                        }

                        entry.ExtractToFile(dest, true);
                        if (!File.Exists(dest) || new FileInfo(dest).Length != entry.Length)
                        {
                            zipOk = false;
                        }
                    }

                    names.Sort(StringComparer.Ordinal);
                    var wanted = new List<string>(entries);
                    wanted.Sort(StringComparer.Ordinal);
                    zipOk = zipOk && names.Count == 29 && string.Join("|", names.ToArray()) ==
                             string.Join("|", wanted.ToArray());
                }
            }

            var install = Read("Install.ps1");
            var uninstall = Read("Uninstall.ps1");
            var verify = Read("Verify.ps1");
            var payload = new[]
            {
                "LiftoffLyrics.dll", "LiftoffLyricsControl.exe", "ArchivoBlack-Regular.ttf",
                "NeonGlyphs.txt", "MediaWatcher.ps1", "SourceCheck.exe"
            };
            var rootDocs = new[] { "START-HERE.txt", "README.md", "SETTINGS.md", "QUICKSTART.md" };
            var packageOnly = new HashSet<string>(StringComparer.Ordinal)
            {
                "CHANGELOG.md", "Collect.bat", "Collect.ps1", "FindGame.ps1", "INSTALL.bat",
                "INSTALL.txt", "INSTALL_1.161.19.md", "Install.ps1", "SourceCheck.exe",
                "UNINSTALL.bat", "Uninstall.ps1", "Verify.bat", "Verify.ps1"
            };
            var installOk = install.Contains("$rootDocs = @(\"START-HERE.txt\", \"README.md\", \"SETTINGS.md\", \"QUICKSTART.md\")") &&
                            install.Contains("$docsFolder = Join-Path $scriptDir \"docs\"") &&
                            install.Contains("Get-ChildItem -LiteralPath $docsFolder -File -Filter \"*.md\"") &&
                            install.Contains("$samplePayload = Join-Path (Join-Path $payload \"lyrics\") \"example.lrc\"") &&
                            install.Contains("Where-Object { $_.Extension -in \".lrc\", \".srt\", \".vtt\", \".txt\" }");
            for (var i = 0; i < payload.Length; i++)
            {
                if (!install.Contains("Add-InstallFile (Join-Path $payload \"" + payload[i] + "\")") ||
                    !verify.Contains(payload[i]))
                {
                    installOk = false;
                }
            }

            for (var i = 0; i < rootDocs.Length; i++)
            {
                if (!install.Contains(rootDocs[i]))
                {
                    installOk = false;
                }
            }

            var coverageOk = true;
            for (var i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                if (e.StartsWith("BepInEx/plugins/LiftoffLyrics/lyrics/example.lrc", StringComparison.Ordinal))
                {
                    continue;
                }

                if (e.StartsWith("BepInEx/plugins/LiftoffLyrics/", StringComparison.Ordinal))
                {
                    var baseName = e.Substring(e.LastIndexOf('/') + 1);
                    if (Array.IndexOf(payload, baseName) < 0)
                    {
                        coverageOk = false;
                    }

                    continue;
                }

                if (e.StartsWith("docs/", StringComparison.Ordinal) && e.EndsWith(".md", StringComparison.Ordinal))
                {
                    continue;
                }

                if (Array.IndexOf(rootDocs, e) >= 0)
                {
                    continue;
                }

                if (!packageOnly.Contains(e))
                {
                    coverageOk = false;
                }
            }

            var uninstallOk = uninstall.Contains("LiftoffLyrics-backup-v1") &&
                              uninstall.Contains("manifest.txt") &&
                              uninstall.Contains("$entry.Kind -eq \"new\"") &&
                              uninstall.Contains("Remove-Item -LiteralPath $dest -Force") &&
                              uninstall.Contains("Get-ChildItem -LiteralPath $full -Force");
            Program.Check(zipOk && installOk && coverageOk && uninstallOk,
                "fresh-install dry run: the 29 zip entries unpack into a clean folder; Install.ps1 copies the six plugin files, docs and sample lyric; every manifest file is covered by the installer or is a package-only script/readme; Uninstall.ps1 removes installed files through the backup manifest");
        }

        private static void CheckShippedDocReferences()
        {
            var manifestLines = Read("RELEASE-FILES.txt").Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            var shipped = new HashSet<string>(StringComparer.Ordinal);
            for (var i = 0; i < manifestLines.Length; i++)
            {
                shipped.Add(manifestLines[i].Trim().Replace('\\', '/'));
            }

            var bad = new List<string>();
            var action = new Regex(@"\b(see|open|read)\b", RegexOptions.IgnoreCase);
            var token = new Regex(@"(?:docs[/\\])?[A-Za-z0-9_.-]+\.(?:md|txt|html|zip)|docs[/\\][A-Za-z0-9_.-]+");
            var link = new Regex(@"\]\(([^)]+)\)");
            for (var i = 0; i < manifestLines.Length; i++)
            {
                var file = manifestLines[i].Trim();
                if (!file.EndsWith(".md", StringComparison.Ordinal) && !file.EndsWith(".txt", StringComparison.Ordinal))
                {
                    continue;
                }

                if (!File.Exists(file))
                {
                    continue;
                }

                var fileLines = File.ReadAllLines(file);
                for (var n = 0; n < fileLines.Length; n++)
                {
                    var line = fileLines[n];
                    var clauses = Regex.Split(line, @"(?<=[.!?])\s+");
                    var flagged = false;
                    for (var c = 0; c < clauses.Length && !flagged; c++)
                    {
                        var clause = clauses[c];
                        var mentions = new List<string>();
                        foreach (Match m in token.Matches(clause))
                        {
                            var name = m.Value.Replace('\\', '/');
                            if (name.StartsWith("docs/", StringComparison.Ordinal) ||
                                name.StartsWith("INSTALL_1.", StringComparison.Ordinal))
                            {
                                mentions.Add(name);
                            }
                        }

                        foreach (Match m in link.Matches(clause))
                        {
                            var target = m.Groups[1].Value.Replace('\\', '/');
                            if (target.StartsWith("docs/", StringComparison.Ordinal))
                            {
                                mentions.Add(target);
                            }
                        }

                        var missing = false;
                        for (var m = 0; m < mentions.Count; m++)
                        {
                            if (!shipped.Contains(mentions[m]))
                            {
                                missing = true;
                            }
                        }

                        if (missing && action.IsMatch(clause))
                        {
                            flagged = true;
                        }
                    }

                    if (flagged)
                    {
                        bad.Add(file + ":" + (n + 1).ToString());
                    }
                }
            }

            Program.Check(bad.Count == 0,
                "no shipped doc tells the player to open or read a file that is not in the zip" +
                (bad.Count > 0 ? ": " + string.Join(", ", bad.ToArray()) : string.Empty));

            // 1.161.19 fresh-install check: every local Markdown link in a shipped doc must
            // point at a file that is inside the zip, resolved from the doc's own folder.
            var badLinks = new List<string>();
            var markdownLink = new Regex(@"\]\(([^)\s]+)\)");
            var rootFull = Path.GetFullPath(".").Replace('\\', '/').TrimEnd('/') + "/";
            for (var i = 0; i < manifestLines.Length; i++)
            {
                var file = manifestLines[i].Trim();
                if (!file.EndsWith(".md", StringComparison.Ordinal) || !File.Exists(file))
                {
                    continue;
                }

                var fileLines = File.ReadAllLines(file);
                for (var n = 0; n < fileLines.Length; n++)
                {
                    foreach (Match m in markdownLink.Matches(fileLines[n]))
                    {
                        var target = m.Groups[1].Value.Trim();
                        if (target.Length == 0 || target.StartsWith("#", StringComparison.Ordinal) ||
                            target.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                            target.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
                            target.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }

                        var cut = target.IndexOfAny(new[] { '#', '?' });
                        if (cut >= 0)
                        {
                            target = target.Substring(0, cut);
                        }

                        if (target.Length == 0)
                        {
                            continue;
                        }

                        string resolved;
                        try
                        {
                            var baseDir = Path.GetDirectoryName(file.Replace('\\', '/')) ?? string.Empty;
                            resolved = Path.GetFullPath(Path.Combine(baseDir, target.Replace('/', Path.DirectorySeparatorChar)))
                                .Replace('\\', '/');
                        }
                        catch (Exception)
                        {
                            resolved = target;
                        }

                        var relative = resolved.StartsWith(rootFull, StringComparison.OrdinalIgnoreCase)
                            ? resolved.Substring(rootFull.Length)
                            : resolved;
                        if (!shipped.Contains(relative))
                        {
                            badLinks.Add(file + ":" + (n + 1).ToString() + " -> " + target);
                        }
                    }
                }
            }

            Program.Check(badLinks.Count == 0,
                "every local Markdown link in a shipped doc points at a file in the zip" +
                (badLinks.Count > 0 ? ": " + string.Join(", ", badLinks.ToArray()) : string.Empty));
        }

        private static string Norm(string text)
        {
            return (text ?? string.Empty).Replace("\r\n", "\n");
        }

        private static string Read(params string[] parts)
        {
            var path = Path.Combine(parts);
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }
    }
}
