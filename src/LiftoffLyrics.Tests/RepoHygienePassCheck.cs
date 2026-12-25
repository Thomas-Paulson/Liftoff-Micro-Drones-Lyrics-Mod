using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.156.45 docs and repo hygiene pass. Guards the short clean README,
    /// removed generated and duplicate files, ignored output, no full lyrics,
    /// no machine or cloud paths, and current install and release docs.
    /// </summary>
    internal static class RepoHygienePassCheck
    {
        public static void Run()
        {
            Program.Section("1.156.45 docs and repo hygiene pass");

            var readme = Read("README.md");
            var readmeOk = readme.Length > 0 && readme.Length < 2000 &&
                           readme.Contains("# Liftoff Lyrics 1.161.26") &&
                           readme.Contains("LiftoffLyrics-1.161.26.zip") &&
                           readme.Contains("[Controls](docs/CONTROLS.md)") &&
                           !readme.Contains("VR") && !readme.Contains("1.156.25") &&
                           !readme.Contains("Round 29") && !readme.Contains("Full offline suite prints") &&
                           !readme.Contains("## 1.15");
            Program.Check(readmeOk,
                "1.156.45: README is a short current player page with no VR mention or changelog text");

            var gone = new[]
            {
                "fixtures/lrclib-pumped-up-kicks.json", "docs/preview", "docs/previews",
                "PROOF.md", "PERFORMANCE.md", "perf-before-1.7.0.txt",
                "USAGE.md", "TEST-SHEET.md", "READY_TO_TEST.md", "REPORT.md", "SHIP.md",
                "docs/WORD-TIMED-SONGS.md", "docs/WORD-TIMED-AMLL.txt",
                "docs/branch-review-1.151.md", "docs/audit-1to1.md", "docs/RULES-AUDIT.md",
                "docs/hooks.md", "docs/look-parity.md", "docs/placement-parity.md",
                "docs/placement.md", "docs/reference-lyrical.md", "docs/safety.md",
                "docs/scene-change.md", "docs/neon-vr-settings.md",
                "docs/install-history", "docs/renders", "docs/QUALITY.md",
                "docs/INTRO-SYNC-DESIGN.md", "docs/emphasis-design.md"
            };
            var removedOk = true;
            for (var i = 0; i < gone.Length; i++)
            {
                if (File.Exists(gone[i]) || Directory.Exists(gone[i]))
                {
                    removedOk = false;
                }
            }

            if (Directory.Exists("docs") && Directory.GetFiles("docs", "bug-hunt-*.md").Length > 0)
            {
                removedOk = false;
            }

            Program.Check(removedOk,
                "1.156.45: generated previews, old duplicated guides, old audit reports, big reference lists and the full-lyrics fixture are out of the repo");

            var ignore = Read(".gitignore");
            var ignoreOk = Has(ignore, "docs/preview/", "docs/previews/", "PROOF.md", "PERFORMANCE.md",
                "perf-before-*.txt", "*.dll", "*.pdb", "*.zip", "testout/",
                "fixtures/lrclib-live-*.json", "tools/refs/lib/", "tools/refs/tmpro-real/*.dll");
            var binaryOk = true;
            var badBinary = string.Empty;
            var files = Walk(".");
            for (var i = 0; i < files.Count; i++)
            {
                var ext = Path.GetExtension(files[i]);
                if (ext.Equals(".dll", StringComparison.OrdinalIgnoreCase) ||
                    ext.Equals(".pdb", StringComparison.OrdinalIgnoreCase) ||
                    ext.Equals(".zip", StringComparison.OrdinalIgnoreCase))
                {
                    binaryOk = false;
                    badBinary = files[i];
                    break;
                }
            }

            Program.Check(ignoreOk && binaryOk,
                "1.156.45: .gitignore covers generated output and binaries, and no DLL, PDB or ZIP is tracked outside ignored folders" +
                (badBinary.Length > 0 ? " (found " + badBinary + ")" : string.Empty));

            var machineSlash = "T:" + "\\" + "Steam" + "Library";
            var machineForward = "T:" + "/" + "Steam" + "Library";
            var userPath = "C:" + "\\" + "Us" + "ers" + "\\";
            var cloudPath = "/" + "works" + "pace/";
            var tempPath = "/" + "tmp" + "/";
            var tempSite = "tmp" + "files" + ".org";
            var fakeToken = "tok" + "en=" + "sec" + "ret";
            var tokenPrefix = "gh" + "p_";
            var scanBad = string.Empty;
            for (var i = 0; i < files.Count && scanBad.Length == 0; i++)
            {
                var path = files[i];
                if (!IsText(path))
                {
                    continue;
                }

                var info = new FileInfo(path);
                if (info.Length > 3000000)
                {
                    continue;
                }

                var text = File.ReadAllText(path);
                if (text.Contains(machineSlash) || text.Contains(machineForward) ||
                    text.Contains(userPath) || text.Contains(cloudPath) ||
                    text.Contains(tempPath) || text.Contains(tempSite) ||
                    text.Contains(fakeToken) || text.Contains(tokenPrefix))
                {
                    scanBad = path;
                }
            }

            Program.Check(scanBad.Length == 0,
                "1.156.45: no repo text file references a machine path, cloud or sandbox path, temp URL or token" +
                (scanBad.Length > 0 ? " (found in " + scanBad + ")" : string.Empty));

            var sample = Read("samples/example.lrc");
            var timed = 0;
            var sampleLines = sample.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            for (var i = 0; i < sampleLines.Length; i++)
            {
                if (sampleLines[i].StartsWith("[00:", StringComparison.Ordinal))
                {
                    timed++;
                }
            }

            var fixtureLyricsOk = true;
            if (Directory.Exists("fixtures"))
            {
                var fixtureFiles = Directory.GetFiles("fixtures", "*", SearchOption.AllDirectories);
                for (var i = 0; i < fixtureFiles.Length; i++)
                {
                    var text = File.Exists(fixtureFiles[i]) ? File.ReadAllText(fixtureFiles[i]) : string.Empty;
                    var count = 0;
                    var lines = text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                    for (var j = 0; j < lines.Length; j++)
                    {
                        if (lines[j].StartsWith("[00:", StringComparison.Ordinal))
                        {
                            count++;
                        }
                    }

                    if (count > 4)
                    {
                        fixtureLyricsOk = false;
                    }
                }
            }

            var sampleOk = timed > 0 && timed <= 12 &&
                           sample.Contains("press f three") &&
                           sample.Contains("numpad seven or numpad eight") &&
                           !sample.Contains("f ten") && !sample.Contains("f five") && !sample.Contains("f six");
            Program.Check(fixtureLyricsOk && sampleOk,
                "1.156.45: no full song lyrics file is in fixtures or samples, and the short sample lyric names only current keys");

            var controls = Read("docs", "CONTROLS.md");
            var trouble = Read("docs", "TROUBLESHOOTING.md");
            var routes = Read("docs", "source-routes.md");
            var manifest = Read("RELEASE-FILES.txt");
            var manifestLines = manifest.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            var docsOk = File.Exists("INSTALL_1.161.26.md") &&
                         !Directory.Exists(Path.Combine("docs", "install-history")) &&
                         Has(Read("INSTALL_1.161.26.md"), "# Liftoff Lyrics 1.161.26 - install and quick try",
                             "LiftoffLyrics-1.161.26.zip", "## What changed in 1.161.26", "## What changed in 1.161.16", "## What changed in 1.161.3", "## What changed in 1.161.2", "## What changed in 1.161.1",
                             "## What changed in 1.156.45", "INSTALL_1.161.1.md",
                             "FlatGameplayPassCheck", "HitchPassCheck", "5096 checks, 0 failed.", "INSTALL_1.161.16.md", "INSTALL_1.156.25.md") &&
                         Has(controls, "The current release is 1.161.26.", "Unzip `LiftoffLyrics-1.161.26.zip`") &&
                         Has(trouble, "installed plugin and control app are 1.161.26", "installed plugin is 1.161.26") &&
                         Has(routes, "SourceCheck 1.161.26") &&
                         manifestLines.Length == 29 && Has(manifest, "INSTALL_1.161.26.md") &&
                         !manifest.Contains("INSTALL_1.156.25.md") &&
                         !manifest.Contains("docs/TESTING.md") && !manifest.Contains("unity-shader");
            Program.Check(docsOk,
                "1.161.26: current docs, the one install note and the 29-entry release list name 1.161.26, and old duplicate install notes are out of the tree");

            // Public repo docs check: no doc names a removed folder or file as a live path,
            // and every local Markdown link in a repo doc points at a file that exists now.
            var docList = new List<string>();
            var rootMd = Directory.GetFiles(".", "*.md", SearchOption.TopDirectoryOnly);
            for (var i = 0; i < rootMd.Length; i++)
            {
                docList.Add(Path.GetFileName(rootMd[i]));
            }

            var rootTxt = Directory.GetFiles(".", "*.txt", SearchOption.TopDirectoryOnly);
            for (var i = 0; i < rootTxt.Length; i++)
            {
                docList.Add(Path.GetFileName(rootTxt[i]));
            }

            if (Directory.Exists("docs"))
            {
                var docsHere = Directory.GetFiles("docs", "*.md", SearchOption.TopDirectoryOnly);
                for (var i = 0; i < docsHere.Length; i++)
                {
                    docList.Add("docs/" + Path.GetFileName(docsHere[i]));
                }
            }

            docList.Add("src/LiftoffLyrics.LoadCheck/README.md");
            docList.Add("tools/refs/README.md");
            docList.Add("tools/refs/tmpro-real/README.md");
            docList.Add("tools/refs/tmpro-real/members.txt");
            docList.Add("unity-shader/README.md");

            var removedNames = new[]
            {
                "docs/install-history", "docs/INTRO-SYNC-DESIGN.md", "docs/QUALITY.md",
                "docs/emphasis-design.md", "docs/RULES-AUDIT.md", "docs/previews",
                "docs/renders", "docs/bug-hunt-", "tmpro-stub"
            };
            var docLink = new Regex(@"\]\(([^)\s]+)\)");
            var docProblems = new List<string>();
            var docCount = 0;
            for (var i = 0; i < docList.Count; i++)
            {
                var docPath = docList[i];
                if (!File.Exists(docPath))
                {
                    continue;
                }

                docCount++;
                var docText = File.ReadAllText(docPath);
                for (var n = 0; n < removedNames.Length; n++)
                {
                    if (docText.IndexOf(removedNames[n], StringComparison.Ordinal) >= 0)
                    {
                        docProblems.Add(docPath + " names " + removedNames[n]);
                    }
                }

                var dir = Path.GetDirectoryName(docPath.Replace('\\', '/')) ?? string.Empty;
                var docLines = docText.Split(new[] { '\r', '\n' }, StringSplitOptions.None);
                for (var n = 0; n < docLines.Length; n++)
                {
                    foreach (Match m in docLink.Matches(docLines[n]))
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

                        var resolved = Path.GetFullPath(Path.Combine(
                            dir.Replace('/', Path.DirectorySeparatorChar),
                            target.Replace('/', Path.DirectorySeparatorChar)));
                        if (!File.Exists(resolved))
                        {
                            docProblems.Add(docPath + " has dead link " + target);
                        }
                    }
                }
            }

            Program.Check(docCount >= 20 && docProblems.Count == 0,
                "public docs: no doc names a removed folder or file as a live path, and every local Markdown link resolves" +
                (docProblems.Count > 0 ? ": " + string.Join(", ", docProblems.ToArray()) : string.Empty));
        }

        private static List<string> Walk(string root)
        {
            var result = new List<string>();
            WalkInto(root, result);
            return result;
        }

        private static void WalkInto(string dir, List<string> result)
        {
            if (!Directory.Exists(dir))
            {
                return;
            }

            var files = Directory.GetFiles(dir);
            for (var i = 0; i < files.Length; i++)
            {
                result.Add(files[i]);
            }

            var dirs = Directory.GetDirectories(dir);
            for (var i = 0; i < dirs.Length; i++)
            {
                var name = Path.GetFileName(dirs[i]);
                if (name.Equals(".git", StringComparison.OrdinalIgnoreCase) ||
                    name.Equals("bin", StringComparison.OrdinalIgnoreCase) ||
                    name.Equals("obj", StringComparison.OrdinalIgnoreCase) ||
                    name.Equals("testout", StringComparison.OrdinalIgnoreCase) ||
                    name.Equals("dist", StringComparison.OrdinalIgnoreCase) ||
                    name.Equals(".vs", StringComparison.OrdinalIgnoreCase) ||
                    name.Equals(".dotnet-home", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var full = dirs[i].Replace('\\', '/');
                if (full.Equals("./tools/refs/lib", StringComparison.OrdinalIgnoreCase) ||
                    full.Equals("./tools/refs/tmpro-real", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                WalkInto(dirs[i], result);
            }
        }

        private static bool IsText(string path)
        {
            var ext = Path.GetExtension(path).ToLowerInvariant();
            return ext == ".md" || ext == ".txt" || ext == ".cs" || ext == ".csproj" ||
                   ext == ".ps1" || ext == ".sh" || ext == ".py" || ext == ".bat" ||
                   ext == ".json" || ext == ".lrc" || ext == ".yml" || ext == ".yaml" ||
                   ext == ".props" || ext == ".sln" || ext == ".bat";
        }

        private static bool Has(string text, params string[] needles)
        {
            if (text == null)
            {
                return false;
            }

            for (var i = 0; i < needles.Length; i++)
            {
                if (text.IndexOf(needles[i], StringComparison.Ordinal) < 0)
                {
                    return false;
                }
            }

            return true;
        }

        private static string Read(params string[] parts)
        {
            var path = Path.Combine(parts);
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }
    }
}
