using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// Geometry check for the companion app Look tab at the smallest supported window
    /// size. It reads the real layout numbers from MainForm.cs, proves that every control
    /// stays inside its group with no overlap and that every group is reachable by the
    /// page scroll, and checks that CHECKS_TODAY.md names the current Look tab controls
    /// in the same top-to-bottom order.
    /// </summary>
    internal static class LookLayoutCheck
    {
        private sealed class Rect
        {
            public string Name = string.Empty;
            public string Text = string.Empty;
            public string Parent = string.Empty;
            public int X;
            public int Y;
            public int W;
            public int H;
        }

        public static void Run()
        {
            Program.Section("Look tab layout at the smallest window and today's check sheet");

            var form = Norm(Read("app", "LiftoffLyricsControl", "MainForm.cs"));
            var layout = Between(form, "private void BuildLayout()", "private void BuildSongTab");
            var look = Between(form, "private void BuildLookTab(TabControl tabs)",
                "private static Button FindClearAllButton");
            var sheet = Norm(Read("CHECKS_TODAY.md"));

            var clientW = IntAfter(form, @"ClientSize = new Size\((\d+), (\d+)\)", 1);
            var clientH = IntAfter(form, @"ClientSize = new Size\((\d+), (\d+)\)", 2);
            var minW = IntAfter(form, @"MinimumSize = new Size\((\d+), (\d+)\)", 1);
            var minH = IntAfter(form, @"MinimumSize = new Size\((\d+), (\d+)\)", 2);
            var tabsMatch = Regex.Match(layout,
                @"var tabs = new TabControl\s*\{\s*Location = new Point\((\d+), (\d+)\),\s*Size = new Size\((\d+), (\d+)\)\s*\};");
            var tabsX = MatchInt(tabsMatch, 1);
            var tabsY = MatchInt(tabsMatch, 2);
            var tabsW = MatchInt(tabsMatch, 3);
            var tabsH = MatchInt(tabsMatch, 4);
            var pageWidth = tabsW - 8;
            var pageHeight = tabsH - 30;
            var autoScroll = look.Contains("page.AutoScroll = true;");

            var groups = ReadGroups(look);
            var controls = ReadControls(look);
            var byName = new Dictionary<string, Rect>(StringComparer.Ordinal);
            for (var i = 0; i < groups.Count; i++)
            {
                byName[groups[i].Name] = groups[i];
            }

            var geometryOk = clientW == 780 && clientH == 716 && minW == 804 && minH == 768 &&
                             tabsX == 12 && tabsY == 232 && tabsW == 756 && tabsH == 448 &&
                             autoScroll && pageWidth > 0 && pageHeight > 0 &&
                             tabsX + tabsW <= clientW && tabsY + tabsH <= clientH;
            Program.Check(geometryOk,
                "smallest window size: client 780x716, minimum 804x768, fixed tabs 756x448 at (12,232), " +
                "Look page width " + pageWidth + " and height " + pageHeight + " with AutoScroll on");

            var groupsOk = groups.Count == 5;
            var controlsOk = controls.Count >= 45;
            Program.Note("Look tab parsed: " + groups.Count + " groups, " + controls.Count + " controls");

            var insideProblems = new List<string>();
            var overlapProblems = new List<string>();
            for (var i = 0; i < controls.Count; i++)
            {
                var c = controls[i];
                Rect parent;
                if (!byName.TryGetValue(c.Parent, out parent))
                {
                    insideProblems.Add(c.Name + " has no group " + c.Parent);
                    continue;
                }

                if (c.X < 0 || c.Y < 0 || c.X + c.W > parent.W || c.Y + c.H > parent.H)
                {
                    insideProblems.Add(c.Name + " at (" + c.X + "," + c.Y + ") " + c.W + "x" + c.H +
                                       " is outside " + parent.Name + " " + parent.W + "x" + parent.H);
                }
            }

            for (var i = 0; i < controls.Count; i++)
            {
                for (var j = i + 1; j < controls.Count; j++)
                {
                    var a = controls[i];
                    var b = controls[j];
                    if (!string.Equals(a.Parent, b.Parent, StringComparison.Ordinal))
                    {
                        continue;
                    }

                    if (Overlap(a.X, a.Y, a.W, a.H, b.X, b.Y, b.W, b.H))
                    {
                        overlapProblems.Add(a.Name + " overlaps " + b.Name + " in " + a.Parent);
                    }
                }
            }

            var pickerProblems = new List<string>();
            var emphasisPicker = FindControl(controls, "Emphasis colour");
            var recentPicker = FindControl(controls, "Most recent colour");
            if (emphasisPicker == null || recentPicker == null)
            {
                pickerProblems.Add("a colour picker button is missing");
            }
            else
            {
                if (emphasisPicker.Parent != "look" || recentPicker.Parent != "look")
                {
                    pickerProblems.Add("a colour picker is not in the Word look group");
                }

                if (emphasisPicker.Y != recentPicker.Y || emphasisPicker.H != 24 || recentPicker.H != 24)
                {
                    pickerProblems.Add("the colour pickers are not on one 24 pixel row");
                }

                var horizontalGap = recentPicker.X - (emphasisPicker.X + emphasisPicker.W);
                if (horizontalGap < 4)
                {
                    pickerProblems.Add("the colour pickers overlap or touch (gap " + horizontalGap + ")");
                }
            }

            Program.Check(groupsOk && controlsOk && insideProblems.Count == 0 && overlapProblems.Count == 0 &&
                          pickerProblems.Count == 0,
                "Look tab rows fit: " + controls.Count + " controls parsed in 5 groups, every control lies inside its " +
                "group, no controls overlap, and the two colour pickers sit side by side on one row" +
                FirstProblem(insideProblems, overlapProblems, pickerProblems));

            var groupProblems = new List<string>();
            var ordered = new List<Rect>(groups);
            ordered.Sort(delegate(Rect a, Rect b)
            {
                var byY = a.Y.CompareTo(b.Y);
                return byY != 0 ? byY : a.X.CompareTo(b.X);
            });
            for (var i = 0; i < ordered.Count; i++)
            {
                var g = ordered[i];
                if (g.X < 0 || g.Y < 0 || g.X + g.W > pageWidth)
                {
                    groupProblems.Add(g.Name + " does not fit the Look page width " + pageWidth);
                }

                if (i > 0)
                {
                    var previous = ordered[i - 1];
                    if (g.Y < previous.Y + previous.H)
                    {
                        groupProblems.Add(previous.Name + " overlaps " + g.Name + " by " +
                                          ((previous.Y + previous.H) - g.Y) + " px");
                    }
                }
            }

            for (var i = 0; i < controls.Count; i++)
            {
                var c = controls[i];
                Rect parent;
                if (!byName.TryGetValue(c.Parent, out parent))
                {
                    continue;
                }

                for (var j = 0; j < groups.Count; j++)
                {
                    var g = groups[j];
                    if (ReferenceEquals(g, parent))
                    {
                        continue;
                    }

                    if (Overlap(parent.X + c.X, parent.Y + c.Y, c.W, c.H, g.X, g.Y, g.W, g.H))
                    {
                        groupProblems.Add(c.Name + " overlaps the " + g.Name + " group");
                    }
                }
            }

            var reachable = autoScroll && groups.Count > 0 && groupProblems.Count == 0;
            Program.Check(reachable,
                "Look tab at the smallest window: all 5 groups are within the page width, none overlap vertically, " +
                "no control is covered by another group, and AutoScroll reaches the bottom" +
                FirstProblem(groupProblems, null, null));

            var titles = new[]
            {
                "Install the new build and play once",
                "Words on a wall object",
                "Both colours on",
                "Chosen emphasis colour",
                "Echo copies on an emphasised word",
                "Automatic AI emphasis and lyric refresh",
                "Real bloom",
                "Game neon material",
                "Steep walls in a tight area"
            };
            var matches = Regex.Matches(sheet, @"(?m)^(\d+)\. \*\*(.+?)\*\*");
            var sheetProblems = new List<string>();
            if (matches.Count != titles.Length)
            {
                sheetProblems.Add("found " + matches.Count + " numbered steps, want " + titles.Length);
            }
            else
            {
                for (var i = 0; i < matches.Count; i++)
                {
                    var number = matches[i].Groups[1].Value;
                    var title = matches[i].Groups[2].Value;
                    if (number != (i + 1).ToString(CultureInfo.InvariantCulture))
                    {
                        sheetProblems.Add("step " + (i + 1) + " is numbered " + number);
                    }

                    if (!string.Equals(title, titles[i], StringComparison.Ordinal))
                    {
                        sheetProblems.Add("step " + (i + 1) + " is '" + title + "', want '" + titles[i] + "'");
                    }
                }
            }

            var labels = new[]
            {
                "Word look",
                "Both colours on",
                "Emphasis colour, gold (default on)",
                "Most recent word colour (default off)",
                "Emphasis colour",
                "Most recent colour",
                "AI emphasis (uses Groq) (default off)",
                "Groq API key (AI emphasis)",
                "Add AI emphasis automatically (default off)",
                "Real bloom (HDR emissive) (default on)",
                "Use game neon material (default off)",
                "Steep wall words in tight areas (default off)"
            };
            for (var i = 0; i < labels.Length; i++)
            {
                if (!sheet.Contains("`" + labels[i] + "`"))
                {
                    sheetProblems.Add("CHECKS_TODAY is missing `" + labels[i] + "`");
                }

                if (!form.Contains("\"" + labels[i] + "\""))
                {
                    sheetProblems.Add("MainForm is missing the label \"" + labels[i] + "\"");
                }
            }

            var bothAt = sheet.IndexOf("3. **Both colours on**", StringComparison.Ordinal);
            var pickerAt = sheet.IndexOf("4. **Chosen emphasis colour**", StringComparison.Ordinal);
            var echoAt = sheet.IndexOf("5. **Echo copies on an emphasised word**", StringComparison.Ordinal);
            if (!(bothAt >= 0 && bothAt < pickerAt && pickerAt < echoAt))
            {
                sheetProblems.Add("the picker step is not after Both colours on and before Echo copies");
            }

            Program.Check(sheetProblems.Count == 0,
                "CHECKS_TODAY.md has 9 ordered steps, the two pickers as step 4 after Both colours on, and every " +
                "Look tab name it quotes matches MainForm.cs and the current top-to-bottom order" +
                FirstProblem(sheetProblems, null, null));
        }

        private static List<Rect> ReadGroups(string look)
        {
            var groups = new List<Rect>();
            var rx = new Regex(
                @"var (?<name>\w+) = new GroupBox\s*\{\s*Text = ""(?<text>[^""]*)""\s*,\s*" +
                @"Location = new Point\((?<x>\d+), (?<y>\d+)\)\s*,\s*Size = new Size\((?<w>\d+), (?<h>\d+)\)\s*\};");
            foreach (Match m in rx.Matches(look))
            {
                groups.Add(new Rect
                {
                    Name = m.Groups["name"].Value,
                    Text = m.Groups["text"].Value,
                    X = Parse(m.Groups["x"].Value),
                    Y = Parse(m.Groups["y"].Value),
                    W = Parse(m.Groups["w"].Value),
                    H = Parse(m.Groups["h"].Value)
                });
            }

            return groups;
        }

        private static List<Rect> ReadControls(string look)
        {
            var controls = new List<Rect>();
            var textAtom = @"""(?<label>(?:[^""\\]|\\.)*)""";

            AddMatches(controls, look,
                @"MakeLabel\(\s*(?<parent>\w+),\s*" + textAtom + @"\s*,\s*(?<x>\d+),\s*(?<y>\d+),\s*(?<w>\d+),\s*(?<h>\d+),\s*(?:true|false)\s*\)");
            AddMatches(controls, look,
                @"MakeCheck\(\s*(?<parent>\w+),\s*" + textAtom + @"\s*,\s*(?<x>\d+),\s*(?<y>\d+),\s*(?<w>\d+),\s*(?<h>\d+),\s*");
            AddMatches(controls, look,
                @"MakeColourButton\(\s*(?<parent>\w+),\s*" + textAtom + @"\s*,\s*(?<x>\d+),\s*(?<y>\d+),\s*(?<w>\d+),\s*(?<h>\d+),\s*");
            AddMatches(controls, look,
                @"(?:AddLocalButton|AddButton)\(\s*(?<parent>\w+),\s*" + textAtom + @"\s*,\s*(?<x>\d+),\s*(?<y>\d+),\s*(?<w>\d+),\s*(?<h>\d+),\s*");
            AddMatches(controls, look,
                @"MakeNumber\(\s*(?<parent>\w+),\s*(?<x>\d+),\s*(?<y>\d+),\s*(?<w>\d+),\s*(?<dec>\d+),\s*");

            var parents = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (Match m in Regex.Matches(look, @"Register\(\s*(?<parent>\w+),\s*(?<name>_\w+)\s*\)"))
            {
                parents[m.Groups["name"].Value] = m.Groups["parent"].Value;
            }

            foreach (Match m in Regex.Matches(look, @"(?<parent>\w+)\.Controls\.Add\(\s*(?<name>_\w+)\s*\)"))
            {
                parents[m.Groups["name"].Value] = m.Groups["parent"].Value;
            }

            var init = new Regex(
                @"(?<name>_\w+)\s*=\s*new\s+(?:ComboBox|TextBox|DataGridView|CheckBox)\s*\{(?<body>[\s\S]*?)\n\s*\};");
            foreach (Match m in init.Matches(look))
            {
                var body = m.Groups["body"].Value;
                var loc = Regex.Match(body, @"Location = new Point\((?<x>\d+), (?<y>\d+)\)");
                var size = Regex.Match(body, @"Size = new Size\((?<w>\d+), (?<h>\d+)\)");
                string parent;
                var name = m.Groups["name"].Value;
                if (!loc.Success || !size.Success || !parents.TryGetValue(name, out parent))
                {
                    continue;
                }

                controls.Add(new Rect
                {
                    Parent = parent,
                    Name = name,
                    X = Parse(loc.Groups["x"].Value),
                    Y = Parse(loc.Groups["y"].Value),
                    W = Parse(size.Groups["w"].Value),
                    H = Parse(size.Groups["h"].Value)
                });
            }

            return controls;
        }

        private static void AddMatches(List<Rect> controls, string look, string pattern)
        {
            foreach (Match m in Regex.Matches(look, pattern))
            {
                var name = m.Groups["label"].Success ? m.Groups["label"].Value : "control";
                var height = m.Groups["h"].Success ? Parse(m.Groups["h"].Value) : 24;
                controls.Add(new Rect
                {
                    Parent = m.Groups["parent"].Value,
                    Name = name,
                    X = Parse(m.Groups["x"].Value),
                    Y = Parse(m.Groups["y"].Value),
                    W = Parse(m.Groups["w"].Value),
                    H = height
                });
            }
        }

        private static Rect FindControl(List<Rect> controls, string name)
        {
            for (var i = 0; i < controls.Count; i++)
            {
                if (string.Equals(controls[i].Name, name, StringComparison.Ordinal))
                {
                    return controls[i];
                }
            }

            return null;
        }

        private static bool Overlap(int x1, int y1, int w1, int h1, int x2, int y2, int w2, int h2)
        {
            return x1 < x2 + w2 && x2 < x1 + w1 && y1 < y2 + h2 && y2 < y1 + h1;
        }

        private static string FirstProblem(List<string> first, List<string> second, List<string> third)
        {
            var all = new List<string>();
            if (first != null) all.AddRange(first);
            if (second != null) all.AddRange(second);
            if (third != null) all.AddRange(third);
            if (all.Count == 0)
            {
                return string.Empty;
            }

            var text = new StringBuilder(" [");
            for (var i = 0; i < all.Count && i < 4; i++)
            {
                if (i > 0) text.Append("; ");
                text.Append(all[i]);
            }

            if (all.Count > 4)
            {
                text.Append("; +").Append(all.Count - 4).Append(" more");
            }

            text.Append("]");
            return text.ToString();
        }

        private static int IntAfter(string text, string pattern, int group)
        {
            return MatchInt(Regex.Match(text, pattern), group);
        }

        private static int MatchInt(Match match, int group)
        {
            return match.Success && match.Groups[group].Success
                ? Parse(match.Groups[group].Value)
                : -1;
        }

        private static int Parse(string text)
        {
            int value;
            return int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out value) ? value : -1;
        }

        private static string Between(string text, string start, string end)
        {
            var at = text.IndexOf(start, StringComparison.Ordinal);
            if (at < 0)
            {
                return string.Empty;
            }

            var from = at + start.Length;
            var to = text.IndexOf(end, from, StringComparison.Ordinal);
            return to < 0 ? text.Substring(from) : text.Substring(from, to - from);
        }

        private static string Read(params string[] parts)
        {
            var path = Path.Combine(parts);
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }

        private static string Norm(string text)
        {
            return (text ?? string.Empty).Replace("\r\n", "\n").Replace('\r', '\n');
        }
    }
}
