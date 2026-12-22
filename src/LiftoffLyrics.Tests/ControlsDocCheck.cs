using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace LiftoffLyrics.Tests
{
    /// <summary>
    /// 1.79.0 documentation check: the key table in docs/CONTROLS.md must list
    /// exactly the keys the code binds and reads, so the page cannot drift.
    /// </summary>
    internal static class ControlsDocCheck
    {
        public static void Run()
        {
            Program.Section("controls doc: key list matches the code");

            var settings = Read("src", "LiftoffLyrics", "Settings.cs");
            var runtime = Read("src", "LiftoffLyrics", "LyricRuntime.cs");
            var doc = Read("docs", "CONTROLS.md");
            var readme = Read("README.md");

            var codeKeys = new HashSet<string>(StringComparer.Ordinal);

            // Default keys bound in section 9 - Keys. A key bound to a local variable is
            // accepted too when that variable starts as a KeyCode literal (word style).
            var bind = new Regex(@"config\.Bind\(keys,\s*""[^""]*"",\s*(?:KeyCode\.(\w+)|(\w+))");
            foreach (Match match in bind.Matches(settings))
            {
                if (match.Groups[1].Success)
                {
                    codeKeys.Add(Label(match.Groups[1].Value));
                    continue;
                }

                var variable = Regex.Escape(match.Groups[2].Value);
                var start = Regex.Match(settings,
                    @"\b" + variable + @"\s*=\s*KeyCode\.(\w+)");
                if (start.Success)
                {
                    codeKeys.Add(Label(start.Groups[1].Value));
                }
            }

            // F6 keeps the style when the saved style key is the number pad.
            var fallback = new Regex(@"StyleFallbackKey\s*=\s*KeyCode\.(\w+)");
            foreach (Match match in fallback.Matches(settings))
            {
                codeKeys.Add(Label(match.Groups[1].Value));
            }

            // Keys read directly by the runtime: Numpad Enter, Enter, Esc, list keys and modifiers.
            var literal = new Regex(@"Input\.GetKey(?:Down|Up)?\(KeyCode\.(\w+)\)");
            foreach (Match match in literal.Matches(runtime))
            {
                codeKeys.Add(Label(match.Groups[1].Value));
            }

            // Key rows are Markdown table rows whose first cell holds a key in backticks.
            var docKeys = new HashSet<string>(StringComparer.Ordinal);
            var duplicates = new List<string>();
            var lines = doc.Replace("\r\n", "\n").Split('\n');
            for (var i = 0; i < lines.Length; i++)
            {
                var line = lines[i].Trim();
                if (!line.StartsWith("|", StringComparison.Ordinal))
                {
                    continue;
                }

                var cells = line.Split('|');
                if (cells.Length < 3)
                {
                    continue;
                }

                var first = cells[1];
                var tokens = Regex.Matches(first, "`([^`]+)`");
                for (var t = 0; t < tokens.Count; t++)
                {
                    var key = tokens[t].Groups[1].Value.Trim();
                    if (key.Length == 0)
                    {
                        continue;
                    }

                    if (!docKeys.Add(key))
                    {
                        duplicates.Add(key);
                    }
                }
            }

            var missing = new List<string>();
            foreach (var key in codeKeys)
            {
                if (!docKeys.Contains(key))
                {
                    missing.Add(key);
                }
            }

            var extra = new List<string>();
            foreach (var key in docKeys)
            {
                if (!codeKeys.Contains(key))
                {
                    extra.Add(key);
                }
            }

            missing.Sort(StringComparer.Ordinal);
            extra.Sort(StringComparer.Ordinal);
            duplicates.Sort(StringComparer.Ordinal);

            Program.Check(codeKeys.Count > 0 && missing.Count == 0,
                "every key the code binds is in docs/CONTROLS.md" +
                (missing.Count == 0 ? string.Empty : " (missing: " + string.Join(", ", missing) + ")"));
            Program.Check(docKeys.Count > 0 && extra.Count == 0,
                "docs/CONTROLS.md lists no key that the code does not bind" +
                (extra.Count == 0 ? string.Empty : " (extra: " + string.Join(", ", extra) + ")"));
            Program.Check(duplicates.Count == 0,
                "docs/CONTROLS.md lists each key once" +
                (duplicates.Count == 0 ? string.Empty : " (repeat: " + string.Join(", ", duplicates) + ")"));
            Program.Check(readme.Contains("docs/CONTROLS.md"),
                "README.md links docs/CONTROLS.md");
        }

        private static string Label(string keyCode)
        {
            switch (keyCode)
            {
                case "KeypadEnter":
                    return "Numpad Enter";
                case "Return":
                    return "Enter";
                case "Escape":
                    return "Esc";
                case "UpArrow":
                    return "Up";
                case "DownArrow":
                    return "Down";
                case "PageUp":
                    return "Page Up";
                case "PageDown":
                    return "Page Down";
                case "LeftShift":
                case "RightShift":
                    return "Shift";
                case "LeftControl":
                case "RightControl":
                    return "Ctrl";
                case "LeftBracket":
                    return "[";
                case "RightBracket":
                    return "]";
                case "Semicolon":
                    return ";";
                case "Quote":
                    return "'";
                case "BackQuote":
                    return "~";
            }

            if (!keyCode.StartsWith("Keypad", StringComparison.Ordinal))
            {
                return keyCode;
            }

            var part = keyCode.Substring(6);
            switch (part)
            {
                case "Plus":
                    part = "+";
                    break;
                case "Minus":
                    part = "-";
                    break;
                case "Multiply":
                    part = "*";
                    break;
                case "Divide":
                    part = "/";
                    break;
                case "Period":
                    part = ".";
                    break;
                case "Equals":
                    part = "=";
                    break;
            }

            return "Numpad " + part;
        }

        private static string Read(params string[] parts)
        {
            var path = Path.Combine(parts);
            return File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        }
    }
}
